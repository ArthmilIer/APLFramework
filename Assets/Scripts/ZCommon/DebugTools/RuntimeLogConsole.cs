using System;
using System.Collections.Generic;
using UnityEngine;
using Entry = APLFramework.Common.DebugTools.ConsoleLogBuffer.Entry;

namespace APLFramework.Common.DebugTools
{
    public sealed class RuntimeLogConsole : MonoBehaviour
    {
        #region Variable

        private enum Gesture { None, Ball, Resize, List, Detail }
        private const float RowHeight = 26;
        private const float BallSize = 82;
        private const float GripHeight = 28;
        private const float ToolbarHeight = 60;
        private static RuntimeLogConsole instance;
        private readonly ConsoleLogBuffer buffer = new();
        private readonly List<Entry> snapshot = new();
        private readonly List<Entry> rows = new();
        private readonly List<int> counts = new();
        private readonly Dictionary<(int, string, string), int> groups = new();
        private readonly bool[] levels = { true, true, true };
        private readonly Color[] colors = { Color.white, new Color(1f,.82f,.35f), new Color(1f,.5f,.48f) };
        private static readonly Color FrameColor = new(.45f, .38f, .24f, 1f);
        private long seen = -1;
        private bool dirty = true, merge, compact, subscribed, follow = true, dragged;
        private string query = "";
        private Entry selected;
        private float height;
        private Vector2 ball, pointerStart, origin, listScroll, detailScroll;
        private bool ballPlaced;
        private Gesture gesture;
        private int control;
        private GUIStyle detailStyle, rowStyle, badgeStyle, gripStyle;
        private Texture2D disk;
        private Texture2D panelTexture;

        #endregion

        #region Lifecycle

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void ApplyStartupDefaults()
        {
#if UNITY_EDITOR
            SetCaptureEnabled(true);
#elif !JENKINS_ANDROID_RELEASE
#if !JENKINS_ANDROID_DEBUG
            if (!Debug.isDebugBuild)
            {
                return;
            }
#endif
            SetCaptureEnabled(true);
            OpenFloatingBall();
#endif
        }

        private void OnDisable()
        {
            buffer.SetState(subscribed, false);
            gesture = Gesture.None;
            if (GUIUtility.hotControl == control) { GUIUtility.hotControl = 0; }
        }

        private void OnDestroy()
        {
            UpdateCapture(false);
            if (disk != null) { Destroy(disk); }
            if (panelTexture != null) { Destroy(panelTexture); }
            if (instance == this) { instance = null; }
        }

        private void OnGUI()
        {
            GUI.depth = -10000;
            EnsureStyles();
            Rect area = Bounds();
            control = GUIUtility.GetControlID(FocusType.Passive);
            if (compact)
            {
                HandleGesture(area, Gesture.Ball);
                if (!compact) { return; }
                GUI.DrawTexture(area, disk);
                for (int i = 0; i < 3; i++)
                {
                    badgeStyle.normal.textColor = colors[i];
                    GUI.Label(new Rect(area.x, area.y + 12 + i * 19, area.width, 20),
                        $"{ConsoleLogBuffer.Labels[i]} {buffer.Unread(i)}", badgeStyle);
                }
                return;
            }

            GUI.DrawTexture(area, panelTexture);
            DrawFrame(area, FrameColor);
            Rect grip = new(area.x, area.y, area.width, GripHeight);
            HandleGesture(grip, Gesture.Resize);
            DrawFrame(grip, FrameColor);
            GUI.color = new Color(.65f, .53f, .28f, 1f);
            GUI.DrawTexture(new Rect(area.x, area.y, area.width, 2), Texture2D.whiteTexture);
            GUI.color = Color.white;
            GUI.Label(grip, "≡   拖动调整高度   ≡", gripStyle);

            float toolbarY = area.y + GripHeight;
            DrawFrame(new Rect(2, toolbarY, area.width - 4, ToolbarHeight), FrameColor);
            GUILayout.BeginArea(new Rect(6, toolbarY + 3, area.width - 12, ToolbarHeight - 6));
            GUILayout.BeginHorizontal();
            GUILayout.Label("搜索", GUILayout.ExpandWidth(false));
            string next = GUILayout.TextField(query, GUILayout.MinWidth(25));
            if (next != query) { query = next; dirty = true; }
            bool minimize = GUILayout.Button("收起", GUILayout.Width(48));
            bool close = GUILayout.Button("关闭", GUILayout.Width(48));
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            for (int i = 0; i < levels.Length; i++)
            {
                bool value = GUILayout.Toggle(levels[i], ConsoleLogBuffer.Labels[i], GUI.skin.button);
                if (value != levels[i]) { levels[i] = value; dirty = true; }
            }
            bool nextMerge = GUILayout.Toggle(merge, "合并", GUI.skin.button);
            if (nextMerge != merge) { merge = nextMerge; dirty = true; }
            if (GUILayout.Button("清空"))
            {
                buffer.Clear(); selected = null; listScroll = detailScroll = Vector2.zero; follow = true;
            }
            GUI.enabled = selected != null;
            if (GUILayout.Button("复制")) { GUIUtility.systemCopyBuffer = selected.Details; }
            GUI.enabled = true;
            GUILayout.EndHorizontal();
            GUILayout.EndArea();
            if (close) { gameObject.SetActive(false); return; }
            if (minimize) { SetMode(true); return; }

            RefreshRows();
            float top = toolbarY + ToolbarHeight + 6;
            float usable = Mathf.Max(2, area.yMax - top);
            Rect list = new(4, top, area.width - 8, usable * .55f);
            Rect detail = new(4, list.yMax + 4, list.width, Mathf.Max(2, usable - list.height - 4));
            // 先画分区边框，再在边框内绘制内容，避免默认 Box 背景盖住列表/详情。
            DrawFrame(list, FrameColor);
            DrawFrame(detail, FrameColor);
            Rect listContent = new(list.x + 2, list.y + 2, list.width - 4, list.height - 4);
            Rect detailContent = new(detail.x + 2, detail.y + 2, detail.width - 4, detail.height - 4);
            DrawList(listContent);
            DrawDetail(detailContent);
        }

        #endregion

        #region Private Function

        private static RuntimeLogConsole FindExistingInstance()
        {
            RuntimeLogConsole[] existing = FindObjectsOfType<RuntimeLogConsole>(true);
            if (existing.Length == 0)
            {
                return null;
            }

            RuntimeLogConsole keep = existing[0];
            for (int i = 1; i < existing.Length; i++)
            {
                if (!keep.gameObject.activeSelf && existing[i].gameObject.activeSelf)
                {
                    keep = existing[i];
                }
            }

            foreach (RuntimeLogConsole item in existing)
            {
                if (item != keep)
                {
                    UnityEngine.Object.Destroy(item.gameObject);
                }
            }

            return keep;
        }

        private void SetMode(bool small)
        {
            compact = small;
            gesture = Gesture.None;
            buffer.SetState(subscribed, small);
        }

        private void UpdateCapture(bool enabled)
        {
            if (subscribed == enabled)
            {
                return;
            }

            subscribed = enabled;
            buffer.SetState(enabled, enabled && compact && isActiveAndEnabled);
            if (enabled)
            {
                Application.logMessageReceivedThreaded += buffer.Receive;
            }
            else
            {
                Application.logMessageReceivedThreaded -= buffer.Receive;
            }
        }

        private Rect Bounds()
        {
            if (!compact)
            {
                if (height <= 0) { height = Screen.height * .55f; }
                height = Mathf.Clamp(height, Mathf.Min(200, Screen.height), Screen.height);
                return new Rect(0, Screen.height - height, Screen.width, height);
            }
            if (!ballPlaced)
            {
                ball = new Vector2(Screen.width - BallSize, (Screen.height - BallSize) / 2);
                ballPlaced = true;
            }
            ball.x = Mathf.Clamp(ball.x, 0, Mathf.Max(0, Screen.width - BallSize));
            ball.y = Mathf.Clamp(ball.y, 0, Mathf.Max(0, Screen.height - BallSize));
            return new Rect(ball, Vector2.one * BallSize);
        }

        private void DrawFrame(Rect rect, Color color)
        {
            GUI.color = color;
            GUI.DrawTexture(new Rect(rect.x, rect.y, rect.width, 1), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(rect.x, rect.yMax - 1, rect.width, 1), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(rect.x, rect.y, 1, rect.height), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(rect.xMax - 1, rect.y, 1, rect.height), Texture2D.whiteTexture);
            GUI.color = Color.white;
        }

        private void EnsureStyles()
        {
            if (rowStyle != null) { return; }            rowStyle = new GUIStyle(GUI.skin.label) { clipping = TextClipping.Clip, richText = false, wordWrap = false };
            detailStyle = new GUIStyle(GUI.skin.label) { wordWrap = true, richText = false };
            badgeStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter };
            gripStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
            gripStyle.normal.textColor = new Color(.88f, .80f, .56f, 1f);
            disk = new Texture2D(64, 64, TextureFormat.RGBA32, false);
            for (int y = 0; y < 64; y++)
            {
                for (int x = 0; x < 64; x++)
                {
                    float alpha = Mathf.Clamp01(32 - Vector2.Distance(new Vector2(x,y), new Vector2(31.5f,31.5f)));
                    disk.SetPixel(x,y,new Color(.11f,.13f,.16f,alpha));
                }
            }
            disk.Apply(false,true);
            // grayTexture 的 alpha 只有 0.5，直接铺满会让下层游戏 UI 透出来。
            panelTexture = new Texture2D(1, 1, TextureFormat.RGBA32, false);
            panelTexture.SetPixel(0, 0, new Color(.06f, .07f, .09f, 1f));
            panelTexture.Apply(false, true);
        }

        private void RefreshRows()
        {
            if (!buffer.Snapshot(snapshot, ref seen) && !dirty) { return; }
            dirty = false;
            rows.Clear(); counts.Clear(); groups.Clear();
            Entry nextSelection = null;
            foreach (Entry entry in snapshot)
            {
                if (!levels[entry.Level] || (entry.Text.IndexOf(query, StringComparison.OrdinalIgnoreCase) < 0 &&
                    entry.Stack.IndexOf(query, StringComparison.OrdinalIgnoreCase) < 0)) { continue; }
                var key = (entry.Level, entry.Text, entry.Stack);
                if (merge && groups.TryGetValue(key, out int index))
                {
                    rows[index] = entry;
                    counts[index]++;
                }
                else
                {
                    if (merge) { groups.Add(key, rows.Count); }
                    rows.Add(entry); counts.Add(1);
                }
                if (entry == selected || (merge && selected != null &&
                    key == (selected.Level, selected.Text, selected.Stack))) { nextSelection = entry; }
            }
            selected = nextSelection;
        }

        private void HandleGesture(Rect rect, Gesture kind)
        {
            UnityEngine.Event ev = UnityEngine.Event.current;
            var pos = ev.mousePosition;
            // 滚动条由 IMGUI 自身接管。
            bool scrollbar = (kind == Gesture.List || kind == Gesture.Detail) && pos.x >= rect.xMax - 18;
            if (ev.type == EventType.MouseDown && ev.button == 0 && rect.Contains(pos) && !scrollbar)
            {
                gesture = kind; pointerStart = pos; dragged = false;
                origin = kind switch { Gesture.Ball => ball, Gesture.Resize => new Vector2(0,height),
                    Gesture.List => listScroll, _ => detailScroll };
                GUIUtility.hotControl = control;
                ev.Use();
            }
            else if (gesture == kind && ev.type == EventType.MouseDrag)
            {
                Vector2 delta = pos - pointerStart;
                dragged |= delta.sqrMagnitude > 16;
                if (dragged)
                {
                    switch (kind)
                    {
                        case Gesture.Ball: ball = origin + delta; break;
                        case Gesture.Resize: height = Mathf.Max(1, origin.y - delta.y); break;
                        case Gesture.List: listScroll.y = Mathf.Max(0, origin.y - delta.y); follow = false; break;
                        case Gesture.Detail: detailScroll.y = Mathf.Max(0, origin.y - delta.y); break;
                    }
                }
                ev.Use();
            }
            else if (gesture == kind && ev.type == EventType.MouseUp)
            {
                gesture = Gesture.None; GUIUtility.hotControl = 0;
                if (!dragged && rect.Contains(pos))
                {
                    if (kind == Gesture.Ball) { SetMode(false); }
                    if (kind == Gesture.List)
                    {
                        int index = Mathf.FloorToInt((pos.y - rect.y + listScroll.y) / RowHeight);
                        if (index >= 0 && index < rows.Count) { selected = rows[index]; detailScroll = Vector2.zero; }
                    }
                }
                ev.Use();
            }
        }

        private void DrawList(Rect rect)
        {
            HandleGesture(rect, Gesture.List);
            float content = rows.Count * RowHeight;
            float bottom = Mathf.Max(0, content - rect.height);
            // 明确处理滚轮，防止自动跟随立即把向上翻阅的视图拉回底部。
            UnityEngine.Event wheel = UnityEngine.Event.current;
            if (wheel.type == EventType.ScrollWheel && rect.Contains(wheel.mousePosition))
            {
                listScroll.y = Mathf.Clamp(listScroll.y + wheel.delta.y * RowHeight, 0, bottom);
                follow = listScroll.y >= bottom - 1;
                wheel.Use();
            }
            if (follow) { listScroll.y = bottom; }
            listScroll.y = Mathf.Clamp(listScroll.y, 0, bottom);
            float width = Mathf.Max(1, rect.width - 18);
            var previous = listScroll;
            listScroll = GUI.BeginScrollView(rect, listScroll, new Rect(0,0,width,Mathf.Max(content,rect.height)));
            int start = Mathf.Max(0, Mathf.FloorToInt(listScroll.y / RowHeight));
            for (int i = start; i < rows.Count && i <= start + rect.height / RowHeight + 1; i++)
            {
                Entry item = rows[i];
                Rect row = new(0, i * RowHeight, width, RowHeight - 2);
                Color rowColor = item == selected
                    ? new Color(.30f, .25f, .14f, 1f)
                    : (i % 2 == 0 ? new Color(.12f, .14f, .17f, 1f) : new Color(.08f, .10f, .13f, 1f));
                GUI.color = rowColor;
                GUI.DrawTexture(row, Texture2D.whiteTexture);
                GUI.color = item == selected ? new Color(1f, .82f, .32f, 1f) : new Color(.28f, .25f, .19f, 1f);
                GUI.DrawTexture(new Rect(row.x, row.y, row.width, 1), Texture2D.whiteTexture);
                GUI.DrawTexture(new Rect(row.x, row.yMax - 1, row.width, 1), Texture2D.whiteTexture);
                GUI.DrawTexture(new Rect(row.xMax - 1, row.y, 1, row.height), Texture2D.whiteTexture);
                GUI.color = Color.white;
                // 左侧等级色条 + 行号，让每条日志都有独立条目感。
                GUI.color = colors[item.Level];
                GUI.DrawTexture(new Rect(row.x + 1, row.y + 1, 4, row.height - 2), Texture2D.whiteTexture);
                GUI.color = Color.white;
                rowStyle.normal.textColor = colors[item.Level];
                string times = counts[i] > 1 ? $" (×{counts[i]})" : "";
                GUI.Label(new Rect(row.x + 9, row.y, row.width - 13, row.height),
                    $"#{i + 1}  {item.Time}  {ConsoleLogBuffer.Labels[item.Level]}{times}  {item.Summary}", rowStyle);
            }
            GUI.EndScrollView();
            if (listScroll != previous || gesture == Gesture.List) { follow = listScroll.y >= bottom - 1; }
        }

        private void DrawDetail(Rect rect)
        {
            HandleGesture(rect, Gesture.Detail);
            float width = Mathf.Max(1, rect.width - 18);
            string value = selected?.Details ?? "";
            float heightNeeded = Mathf.Max(rect.height, detailStyle.CalcHeight(new GUIContent(value),width));
            detailScroll = GUI.BeginScrollView(rect,detailScroll,new Rect(0,0,width,heightNeeded));
            GUI.Label(new Rect(0,0,width,heightNeeded),value,detailStyle);
            GUI.EndScrollView();
        }

        #endregion

        #region Public Function

        public static bool IsOpen => instance != null && instance.gameObject.activeSelf;

        public static bool IsCompact => instance != null && instance.gameObject.activeSelf && instance.compact;

        public static bool IsCaptureEnabled => instance != null && instance.subscribed;

        /// <summary>控制控制台日志订阅，独立于面板和悬浮球的显示状态。</summary>
        public static void SetCaptureEnabled(bool enabled)
        {
            if (!Application.isPlaying) { return; }
            if (enabled) { EnsureInstance(); }
            if (instance != null) { instance.UpdateCapture(enabled); }
        }

        /// <summary>
        /// 返回当前日志台（展开面板或紧凑悬浮球）在 Unity 屏幕坐标系（左下角为原点）下的占用矩形，供世界输入防点穿判定。
        /// </summary>
        public static Rect GetScreenTouchRect()
        {
            if (!IsOpen)
            {
                return Rect.zero;
            }

            Rect guiRect = instance.Bounds();
            return new Rect(guiRect.x, Screen.height - guiRect.yMax, guiRect.width, guiRect.height);
        }

        /// <summary>
        /// 判断 Unity 屏幕坐标（左下角为原点）是否落在日志台或悬浮球的实际触控区域内。
        /// </summary>
        public static bool ContainsScreenPoint(Vector2 screenPosition)
        {
            if (!IsOpen)
            {
                return false;
            }

            Vector2 guiPos = new Vector2(screenPosition.x, Screen.height - screenPosition.y);
            return instance.Bounds().Contains(guiPos);
        }

        public static void Open()
        {
            OpenInternal(false);
        }

        /// <summary>
        /// 以紧凑悬浮球形态打开日志控制台（默认供线上开发者面板调用，点击悬浮球可展开详情）。
        /// </summary>
        public static void OpenFloatingBall()
        {
            OpenInternal(true);
        }

        public static void Close()
        {
            if (instance != null && instance.gameObject.activeSelf)
            {
                instance.gameObject.SetActive(false);
            }
        }

        private static void OpenInternal(bool startCompact)
        {
            if (!Application.isPlaying) { return; }
            EnsureInstance();
            instance.gameObject.SetActive(true);
            instance.SetMode(startCompact);
        }

        private static void EnsureInstance()
        {
            if (instance == null)
            {
                // 脚本热重载后静态字段会清空，但 DontDestroyOnLoad 根仍可能存在。
                instance = FindExistingInstance();
            }
            if (instance == null)
            {
                var root = new GameObject("运行时日志控制台");
                DontDestroyOnLoad(root);
                instance = root.AddComponent<RuntimeLogConsole>();
                root.SetActive(false);
            }
        }

        /// <summary>
        /// 显示状态切换：关闭时打开，悬浮球时展开，展开时关闭。
        /// </summary>
        public static void Toggle()
        {
            if (!Application.isPlaying) { return; }
            if (instance == null || !instance.gameObject.activeSelf)
            {
                Open();
                return;
            }

            if (instance.compact)
            {
                instance.SetMode(false);
                return;
            }

            instance.gameObject.SetActive(false);
        }

        #endregion
    }

}

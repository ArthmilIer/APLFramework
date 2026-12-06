using System.Linq;
using UnityEditor;
using UnityEngine;
using APLFramework.Common.Define;
using APLFramework.Common.Manager;
using System.IO;
using APLFramework.Common.Utils;

namespace APLFramework.Common.ZEditor
{
    public class AssetsLibraryWindow : EditorWindow
    {
        private AssetsLibraryData data;
        private Vector2 scrollPos;
        private bool foldSetUp = false;
        private bool foldNormal = false;
        private bool foldLow = false;

        [MenuItem("Tools/Assets Library")]
        static void Open()
        {
            GetWindow<AssetsLibraryWindow>();
        }

        /// <summary>无窗口构建入口，便于 MCP/CI 直接调用。</summary>
        [MenuItem("Tools/Assets Library/Build From Config")]
        public static void BuildFromConfig()
        {
            AssetsLibraryData data = AssetsLibraryConfig.Load();
            AssetsLibraryBuilder.Build(data);
        }

        private void OnEnable()
        {
            data = AssetsLibraryConfig.Load();
            foldSetUp = PlayerPrefs.GetInt(CommonPrefs.FoldSetUp, 0) == 1 ? true : false;
            foldNormal = PlayerPrefs.GetInt(CommonPrefs.FoldNormal, 0) == 1 ? true : false;
            foldLow = PlayerPrefs.GetInt(CommonPrefs.FoldLow, 0) == 1 ? true : false;
        }

        private void OnGUI()
        {
            DrawOnTop();
            DrawOutputPath();
            scrollPos = EditorGUILayout.BeginScrollView(scrollPos);
            DrawGroupItems();
            EditorGUILayout.EndScrollView();
            DrawButtons();
        }

        void DrawOnTop()
        {
            // 在窗口顶部添加模式切换
            AssetsLoadMode currentMode = AssetsManager.Instance.CurrentLoadMode;
            AssetsLoadMode newMode = (AssetsLoadMode)EditorGUILayout.EnumPopup("编辑器加载模式", currentMode);
            if (newMode != currentMode)
            {
                AssetsManager.Instance.SetLoadMode(newMode);
            }
        }

        void DrawOutputPath()
        {
            GUILayout.Label("Output Path（工程相对路径或绝对路径）");
            data.OutputPath = EditorGUILayout.TextField(data.OutputPath);
            string resolved = AssetsLibraryConfig.ResolveOutputPath(data.OutputPath);
            EditorGUILayout.LabelField("Resolved", resolved);
            if (!Path.IsPathRooted(data.OutputPath))
            {
                EditorGUILayout.HelpBox($"相对路径按工程根目录解析：{AssetsLibraryConfig.ProjectRoot}", MessageType.None);
            }
        }

        void DrawGroupItems()
        {
            GUILayout.Space(10);
            if (GUILayout.Button("Add Item"))
            {
                data.Items.Add(new AssetsLibraryItem());
            }
            foldSetUp = DrawPriorityGroup("SetUp", BundlePriority.SetUpLevel, foldSetUp);
            foldNormal = DrawPriorityGroup("Normal", BundlePriority.NormalLevel, foldNormal);
            foldLow = DrawPriorityGroup("Low", BundlePriority.LowLevel, foldLow);

            PlayerPrefs.SetInt(CommonPrefs.FoldSetUp, foldSetUp ? 1 : 0);
            PlayerPrefs.SetInt(CommonPrefs.FoldNormal, foldNormal ? 1 : 0);
            PlayerPrefs.SetInt(CommonPrefs.FoldLow, foldLow ? 1 : 0);

        }

        bool DrawPriorityGroup(string label, BundlePriority priority, bool foldout)
        {
            var groupItems = data.Items.Where(item => item.Priority == priority).ToList();

            foldout = EditorGUILayout.Foldout(foldout, $"{label} ({groupItems.Count})");

            if (!foldout)
                return foldout;

            EditorGUI.indentLevel++;

            for (int i = 0; i < groupItems.Count; i++)
            {
                var item = groupItems[i];
                GUILayout.BeginVertical("box");

                Object obj = AssetDatabase.LoadAssetAtPath<Object>(item.AssetPath);
                Object newObj = EditorGUILayout.ObjectField("Asset", obj, typeof(Object), false);

                if (newObj != obj)
                {
                    item.AssetPath = AssetDatabase.GetAssetPath(newObj);
                    item.IsFolder = AssetDatabase.IsValidFolder(item.AssetPath);
                }

                EditorGUILayout.LabelField("Path", item.AssetPath);

                item.BundleName = EditorGUILayout.TextField("Bundle Name (optional)", item.BundleName ?? string.Empty);

                string bundleKey = string.IsNullOrWhiteSpace(item.BundleName) ? item.AssetPath : item.BundleName.Trim();
                EditorGUILayout.LabelField("BundleName", AssetsLibraryUtility.GetBundleName(bundleKey));

                using (new EditorGUI.DisabledScope(AssetDatabase.IsValidFolder(item.AssetPath)))
                {
                    item.IsFolder = EditorGUILayout.Toggle("Is Folder", item.IsFolder || AssetDatabase.IsValidFolder(item.AssetPath));
                }

                item.Priority = (BundlePriority)EditorGUILayout.EnumPopup("Priority", item.Priority);

                if (GUILayout.Button("Remove"))
                {
                    data.Items.Remove(item);
                    GUIUtility.ExitGUI();
                }

                GUILayout.EndVertical();
            }

            EditorGUI.indentLevel--;

            return foldout;
        }

        void DrawButtons()
        {
            GUILayout.Space(20);

            if (GUILayout.Button("Save Config"))
            {
                AssetsLibraryConfig.Save(data);
            }

            if (GUILayout.Button("Build"))
            {
                AssetsLibraryBuilder.Build(data);
            }

            if (GUILayout.Button("Save and build"))
            {
                AssetsLibraryConfig.Save(data);
                AssetsLibraryBuilder.Build(data);
            }

            // 添加拷贝到 StreamingAssets 按钮
            if (GUILayout.Button("Copy to StreamingAssets"))
            {
                string source = AssetsLibraryConfig.ResolveOutputPath(data.OutputPath);
                string dest = Path.Combine(Application.streamingAssetsPath, "AssetsBundles");

                if (string.Equals(
                        Path.GetFullPath(source).TrimEnd('/', '\\'),
                        Path.GetFullPath(dest).TrimEnd('/', '\\'),
                        System.StringComparison.OrdinalIgnoreCase))
                {
                    ULogger.Instance?.LogInfo($"输出目录与 StreamingAssets 目标相同，跳过拷贝: {dest}");
                    return;
                }

                if (!Directory.Exists(source))
                {
                    ULogger.Instance?.LogError($"AssetBundle 输出目录不存在: {source}");
                    return;
                }

                if (Directory.Exists(dest))
                {
                    Directory.Delete(dest, true);
                }
                AssetsLibraryBuilder.CopyDirectory(source, dest);
                AssetDatabase.Refresh();
                ULogger.Instance?.LogInfo($"已拷贝到 {dest}");
            }
        }
    }
}

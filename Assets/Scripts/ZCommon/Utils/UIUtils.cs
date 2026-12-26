using APLFramework.Common.Assets;
#if DOTWEEN
using DG.Tweening;
#endif
using System;
using System.Collections;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Text;
#if TEXTMESH_PRO_PRESENT
using TMPro;
#endif
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

using Image = UnityEngine.UI.Image;

namespace APLFramework.Common.Utils
{
    public delegate bool TryParseValue<T>(string rawValue, out T value);
    public delegate bool TryParseSpanValue<T>(ReadOnlySpan<char> rawValue, out T value);

    public static class UIUtils
    {
        public static float TryParse_Float(string s, float num = 0)
        {
            if (s.IsNullOrEmpty())
            {
                return num;
            }

            float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out num);
            return num;
        }

        public static bool IsNullOrEmpty(this string s)
        {
            return string.IsNullOrEmpty(s);
        }

        public const float DefaultUIOpenDuration = 0.24f;
        public const float DefaultUIOpenStartScale = 0.82f;
        public const float DefaultUIOpenOvershoot = 1.45f;
        public const float DefaultUICloseDuration = 0.16f;
        public const float DefaultUICloseEndScale = 0.82f;
        public const float DefaultUICloseOvershoot = 1.25f;

#if DOTWEEN
        /// <summary>通用 UI 打开弹跳动效（缩放弹入，不受 Time.timeScale 影响）。</summary>
        public static Tween PlayUIOpenBounce(
            Transform target,
            float duration = DefaultUIOpenDuration,
            float startScale = DefaultUIOpenStartScale,
            float overshoot = DefaultUIOpenOvershoot,
            Action onComplete = null)
        {
            if (target == null)
            {
                onComplete?.Invoke();
                return null;
            }

            target.DOKill(false);
            if (duration <= 0f)
            {
                target.localScale = Vector3.one;
                onComplete?.Invoke();
                return null;
            }

            target.localScale = Vector3.one * startScale;
            Tween tween = target.DOScale(Vector3.one, duration)
                .SetEase(Ease.OutBack, overshoot)
                .SetUpdate(true)
                .SetLink(target.gameObject, LinkBehaviour.KillOnDestroy);
            if (onComplete != null)
            {
                tween.OnComplete(() => onComplete());
            }

            return tween;
        }

        /// <summary>通用 UI 关闭收缩动效（缩放收起，完成后恢复局部缩放并回调）。</summary>
        public static Tween PlayUICloseShrink(
            Transform target,
            float duration = DefaultUICloseDuration,
            float endScale = DefaultUICloseEndScale,
            float overshoot = DefaultUICloseOvershoot,
            Action onComplete = null)
        {
            if (target == null)
            {
                onComplete?.Invoke();
                return null;
            }

            target.DOKill(false);
            if (duration <= 0f)
            {
                target.localScale = Vector3.one;
                onComplete?.Invoke();
                return null;
            }

            Tween tween = target.DOScale(Vector3.one * endScale, duration)
                .SetEase(Ease.InBack, overshoot)
                .SetUpdate(true)
                .SetLink(target.gameObject, LinkBehaviour.KillOnDestroy)
                .OnComplete(() =>
                {
                    if (target != null)
                    {
                        target.localScale = Vector3.one;
                    }

                    onComplete?.Invoke();
                });

            return tween;
        }
#else
        private const string DoTweenMissingWarning = "[APLFramework]: this function depends on DoTween";

        /// <summary>无 DOTween 时的打开无效果降级逻辑：提示警告、重置缩放并回调。</summary>
        public static void PlayUIOpenBounce(
            Transform target,
            float duration = DefaultUIOpenDuration,
            float startScale = DefaultUIOpenStartScale,
            float overshoot = DefaultUIOpenOvershoot,
            Action onComplete = null)
        {
            ULogger.Instance?.LogWarning(DoTweenMissingWarning);
            if (target != null)
            {
                target.localScale = Vector3.one;
            }

            onComplete?.Invoke();
        }

        /// <summary>无 DOTween 时的关闭无效果降级逻辑：提示警告、重置缩放并回调。</summary>
        public static void PlayUICloseShrink(
            Transform target,
            float duration = DefaultUICloseDuration,
            float endScale = DefaultUICloseEndScale,
            float overshoot = DefaultUICloseOvershoot,
            Action onComplete = null)
        {
            ULogger.Instance?.LogWarning(DoTweenMissingWarning);
            if (target != null)
            {
                target.localScale = Vector3.one;
            }

            onComplete?.Invoke();
        }
#endif

        public static Button Scale(this Button button, float downScale = 0.9f, float normalScale = 1f, float duration = 0.08f)
        {
            if (button == null)
            {
                return null;
            }

#if !DOTWEEN
            ULogger.Instance?.LogWarning(DoTweenMissingWarning);
            return button;
#else
            EnsureRaycastTarget(button);

            ButtonScaleEffect btnEffect = button.gameObject.AddMissingComponentBack<ButtonScaleEffect>();
            btnEffect.Init(button, normalScale, downScale, duration);
            return button;
#endif
        }

        private static void EnsureRaycastTarget(Button button)
        {
            Graphic graphic = button.GetComponent<Graphic>();
            if (graphic == null)
            {
                graphic = button.gameObject.AddMissingComponentBack<EmptyRaycastGraphic>();
            }
            graphic.raycastTarget = true;
        }


        public static void _SetText(this Text text, string value)
        {
            if (text == null)
                return;
            if (value == null)
                return;
            text.text = value;
        }

        public static void _SetColor<T>(this T obj, string colorValue) where T : UnityEngine.Object
        {
            if (obj == null)
                return;
            if (colorValue.IsNullOrEmpty())
                return;
            ColorUtility.TryParseHtmlString(colorValue, out var color);
            if (obj as Text)
            {
                (obj as Text).color = color;
            }
            if (obj as Image)
            {
                (obj as Image).color = color;
            }
#if TEXTMESH_PRO_PRESENT
            if (obj as TextMeshPro)
            {
                (obj as TextMeshPro).color = color;
            }
#endif
        }

        public static void _SetAlpha<T>(this T obj, float alpha) where T : UnityEngine.Object
        {
            if (obj == null)
                return;
            if (obj as Text)
            {
                (obj as Text).color = new UnityEngine.Color((obj as Text).color.r, (obj as Text).color.g, (obj as Text).color.b, alpha);
            }
            if (obj as Image)
            {
                (obj as Image).color = new UnityEngine.Color((obj as Image).color.r, (obj as Image).color.g, (obj as Image).color.b, alpha);
            }
#if TEXTMESH_PRO_PRESENT
            if (obj as TextMeshPro)
            {
                (obj as TextMeshPro).color = new UnityEngine.Color((obj as TextMeshPro).color.r, (obj as TextMeshPro).color.g, (obj as TextMeshPro).color.b, alpha);
            }
#endif
        }

        public static void _SetIcon(this Image image, string iconName)
        {
            if (image == null || string.IsNullOrWhiteSpace(iconName))
            {
                return;
            }

            Sprite sprite = AssetsLoader.LoadIconByName(iconName);
            if (sprite != null)
            {
                image.sprite = sprite;
            }
        }

        public readonly struct CompactNumberRule
        {
            #region Variable

            public double Threshold { get; }
            public double Divisor { get; }
            public string Suffix { get; }
            public string Format { get; }

            #endregion

            #region Public Function

            public CompactNumberRule(double threshold, double divisor, string suffix, string format = "0.##")
            {
                Threshold = threshold;
                Divisor = divisor;
                Suffix = suffix ?? string.Empty;
                Format = string.IsNullOrWhiteSpace(format) ? "0.##" : format;
            }

            #endregion
        }

        public static void ResetInstantiatedTransform(Transform target)
        {
            if (target == null)
            {
                return;
            }

            target.localPosition = Vector3.zero;
            target.localRotation = Quaternion.identity;
            target.localScale = Vector3.one;

            if (target is RectTransform rectTransform)
            {
                rectTransform.anchoredPosition3D = Vector3.zero;
            }
        }

        public static void ScrollContentToBottom(Transform content)
        {
            if (content == null)
            {
                return;
            }

            ScrollRect scrollRect = content.GetComponentInParent<ScrollRect>();
            if (scrollRect == null)
            {
                return;
            }

            Canvas.ForceUpdateCanvases();
            if (content is RectTransform rectTransform)
            {
                LayoutRebuilder.ForceRebuildLayoutImmediate(rectTransform);
            }

            scrollRect.verticalNormalizedPosition = 0f;
            Canvas.ForceUpdateCanvases();
        }

        public static bool IsContentNearBottom(Transform content, float threshold = 0.02f)
        {
            if (content == null)
            {
                return false;
            }

            ScrollRect scrollRect = content.GetComponentInParent<ScrollRect>();
            if (scrollRect == null || !scrollRect.vertical)
            {
                return true;
            }

            Canvas.ForceUpdateCanvases();
            return scrollRect.verticalNormalizedPosition <= Mathf.Max(0f, threshold);
        }

        public static void ScrollContentToBottomIfAllowed(Transform content, bool allowScroll)
        {
            if (allowScroll)
            {
                ScrollContentToBottom(content);
            }
        }

        /// <summary>按分隔符取指定位置的字符串切片，保留空项和末尾空项。</summary>
        public static bool TryGetDelimitedItem(
            ReadOnlySpan<char> source, char separator, int index, out ReadOnlySpan<char> item)
        {
            while (index > 0)
            {
                TakeDelimitedItem(ref source, separator, out bool hasMore);
                if (!hasMore)
                {
                    item = default;
                    return false;
                }
                index--;
            }

            if (index < 0)
            {
                item = default;
                return false;
            }

            item = TakeDelimitedItem(ref source, separator, out _);
            return true;
        }

        private static ReadOnlySpan<char> TakeDelimitedItem(
            ref ReadOnlySpan<char> source, char separator, out bool hasMore)
        {
            int end = source.IndexOf(separator);
            hasMore = end >= 0;
            if (!hasMore)
            {
                return source;
            }

            ReadOnlySpan<char> item = source.Slice(0, end);
            source = source.Slice(end + 1);
            return item;
        }

        /// <summary>原地解析并写入调用方集合。复用容量和解析委托可避免稳态分配。</summary>
        public static void DeserializeSetNoGC<T>(
            string rawValue, ISet<T> target, TryParseSpanValue<T> tryParse,
            char itemSeparator = '|', bool clearTarget = true)
        {
            if (target == null) throw new ArgumentNullException(nameof(target));
            if (tryParse == null) throw new ArgumentNullException(nameof(tryParse));

            if (clearTarget) target.Clear();
            if (string.IsNullOrWhiteSpace(rawValue)) return;

            ReadOnlySpan<char> remaining = rawValue.AsSpan();
            bool hasMore;
            do
            {
                ReadOnlySpan<char> item = TakeDelimitedItem(ref remaining, itemSeparator, out hasMore);
                if (tryParse(item, out T value))
                {
                    target.Add(value);
                }
            } while (hasMore);
        }

        public static void DeserializeSet<T>(
            string rawValue,
            ISet<T> target,
            TryParseValue<T> tryParse,
            char itemSeparator = '|',
            bool clearTarget = true)
        {
            if (target == null)
            {
                throw new ArgumentNullException(nameof(target));
            }

            if (tryParse == null)
            {
                throw new ArgumentNullException(nameof(tryParse));
            }

            if (clearTarget)
            {
                target.Clear();
            }

            if (string.IsNullOrWhiteSpace(rawValue))
            {
                return;
            }

            string[] items = rawValue.Split(itemSeparator);
            for (int i = 0; i < items.Length; i++)
            {
                if (tryParse(items[i], out T value))
                {
                    target.Add(value);
                }
            }
        }

        public static string SerializeValues<T>(
            IEnumerable<T> source,
            Func<T, string> serialize,
            char itemSeparator = '|',
            Predicate<T> include = null)
        {
            if (source == null)
            {
                return string.Empty;
            }

            if (serialize == null)
            {
                throw new ArgumentNullException(nameof(serialize));
            }

            List<string> values = new List<string>();
            foreach (T item in source)
            {
                if (include == null || include(item))
                {
                    values.Add(serialize(item) ?? string.Empty);
                }
            }

            return string.Join(itemSeparator.ToString(), values);
        }

        /// <summary>将列表序列化并追加到调用方的缓冲区。格式化委托负责直接追加内容。</summary>
        /// <remarks>分隔符仅写在本次追加的有效项之间。调用方可在下一次使用前清空缓冲区。</remarks>
        public static void AppendSerializedValues<T>(
            StringBuilder destination, IReadOnlyList<T> source, Action<StringBuilder, T> append,
            char itemSeparator = '|', Predicate<T> include = null)
        {
            if (destination == null) throw new ArgumentNullException(nameof(destination));
            if (source == null) return;
            if (append == null) throw new ArgumentNullException(nameof(append));

            bool hasValue = false;
            for (int i = 0; i < source.Count; i++)
            {
                T item = source[i];
                if (include != null && !include(item))
                {
                    continue;
                }

                if (hasValue)
                {
                    destination.Append(itemSeparator);
                }
                append(destination, item);
                hasValue = true;
            }
        }

        /// <summary>原地解析键值对并写入调用方字典。复用容量和解析委托可避免稳态分配。</summary>
        public static void DeserializeDictionaryNoGC<TKey, TValue>(
            string rawValue, IDictionary<TKey, TValue> target,
            TryParseSpanValue<TKey> tryParseKey, TryParseSpanValue<TValue> tryParseValue,
            char itemSeparator = '|', char pairSeparator = ':', bool clearTarget = true)
        {
            if (target == null) throw new ArgumentNullException(nameof(target));
            if (tryParseKey == null) throw new ArgumentNullException(nameof(tryParseKey));
            if (tryParseValue == null) throw new ArgumentNullException(nameof(tryParseValue));

            if (clearTarget) target.Clear();
            if (string.IsNullOrWhiteSpace(rawValue)) return;

            ReadOnlySpan<char> remaining = rawValue.AsSpan();
            bool hasMore;
            do
            {
                ReadOnlySpan<char> item = TakeDelimitedItem(ref remaining, itemSeparator, out hasMore);
                int separator = item.IndexOf(pairSeparator);
                if (separator > 0 && separator < item.Length - 1
                    && tryParseKey(item.Slice(0, separator), out TKey key)
                    && tryParseValue(item.Slice(separator + 1), out TValue value))
                {
                    target[key] = value;
                }
            } while (hasMore);
        }

        public static void DeserializeDictionary<TKey, TValue>(
            string rawValue,
            IDictionary<TKey, TValue> target,
            TryParseValue<TKey> tryParseKey,
            TryParseValue<TValue> tryParseValue,
            char itemSeparator = '|',
            char pairSeparator = ':',
            bool clearTarget = true)
        {
            if (target == null)
            {
                throw new ArgumentNullException(nameof(target));
            }

            if (tryParseKey == null)
            {
                throw new ArgumentNullException(nameof(tryParseKey));
            }

            if (tryParseValue == null)
            {
                throw new ArgumentNullException(nameof(tryParseValue));
            }

            if (clearTarget)
            {
                target.Clear();
            }

            if (string.IsNullOrWhiteSpace(rawValue))
            {
                return;
            }

            string[] items = rawValue.Split(itemSeparator);
            for (int i = 0; i < items.Length; i++)
            {
                int separatorIndex = items[i].IndexOf(pairSeparator);
                if (separatorIndex <= 0 || separatorIndex >= items[i].Length - 1)
                {
                    continue;
                }

                string keyText = items[i].Substring(0, separatorIndex);
                string valueText = items[i].Substring(separatorIndex + 1);
                if (tryParseKey(keyText, out TKey key) && tryParseValue(valueText, out TValue value))
                {
                    target[key] = value;
                }
            }
        }

        public static string SerializeDictionary<TKey, TValue>(
            IEnumerable<KeyValuePair<TKey, TValue>> source,
            Func<TKey, string> serializeKey,
            Func<TValue, string> serializeValue,
            char itemSeparator = '|',
            char pairSeparator = ':',
            Predicate<KeyValuePair<TKey, TValue>> include = null)
        {
            if (source == null)
            {
                return string.Empty;
            }

            if (serializeKey == null)
            {
                throw new ArgumentNullException(nameof(serializeKey));
            }

            if (serializeValue == null)
            {
                throw new ArgumentNullException(nameof(serializeValue));
            }

            List<string> values = new List<string>();
            foreach (KeyValuePair<TKey, TValue> pair in source)
            {
                if (include == null || include(pair))
                {
                    values.Add($"{serializeKey(pair.Key)}{pairSeparator}{serializeValue(pair.Value)}");
                }
            }

            return string.Join(itemSeparator.ToString(), values);
        }

        public static long GetUtcTicksAfter(double seconds, DateTime? utcNow = null)
        {
            DateTime currentUtc = NormalizeUtc(utcNow ?? DateTime.UtcNow);
            if (double.IsNaN(seconds) || seconds <= 0d)
            {
                return currentUtc.Ticks;
            }

            if (double.IsPositiveInfinity(seconds))
            {
                return DateTime.MaxValue.Ticks;
            }

            double maxSeconds = (DateTime.MaxValue - currentUtc).TotalSeconds;
            return currentUtc.AddSeconds(Math.Min(seconds, maxSeconds)).Ticks;
        }

        public static double GetRemainingSeconds(long endUtcTicks, DateTime? utcNow = null)
        {
            if (endUtcTicks <= 0)
            {
                return 0d;
            }

            DateTime currentUtc = NormalizeUtc(utcNow ?? DateTime.UtcNow);
            long safeTicks = Math.Min(endUtcTicks, DateTime.MaxValue.Ticks);
            DateTime endUtc = new DateTime(safeTicks, DateTimeKind.Utc);
            return Math.Max(0d, (endUtc - currentUtc).TotalSeconds);
        }

        public static double GetElapsedSeconds(long startUtcTicks, DateTime? utcNow = null)
        {
            if (startUtcTicks <= 0)
            {
                return 0d;
            }

            DateTime currentUtc = NormalizeUtc(utcNow ?? DateTime.UtcNow);
            long safeTicks = Math.Min(startUtcTicks, DateTime.MaxValue.Ticks);
            DateTime startUtc = new DateTime(safeTicks, DateTimeKind.Utc);
            return Math.Max(0d, (currentUtc - startUtc).TotalSeconds);
        }

        public static float CalculateLinearLevelValue(
            float baseValue,
            float growthRate,
            uint currentLevel,
            uint minimumLevel)
        {
            uint levelDelta = currentLevel > minimumLevel ? currentLevel - minimumLevel : 0;
            return baseValue * (1f + levelDelta * growthRate);
        }

        public static string FormatCompactNumber(
            double value,
            IReadOnlyList<CompactNumberRule> rules,
            string defaultFormat = "0.##",
            IFormatProvider formatProvider = null)
        {
            IFormatProvider provider = formatProvider ?? CultureInfo.InvariantCulture;
            if (TrySelectCompactNumberRule(value, rules, out CompactNumberRule rule))
            {
                return (value / rule.Divisor).ToString(rule.Format, provider) + rule.Suffix;
            }

            string format = string.IsNullOrWhiteSpace(defaultFormat) ? "0.##" : defaultFormat;
            return value.ToString(format, provider);
        }

        /// <summary>将数字及单位写入调用方缓冲区。空间不足时返回 false，charsWritten 为 0。</summary>
        public static bool TryFormatCompactNumber(
            double value,
            IReadOnlyList<CompactNumberRule> rules,
            Span<char> destination,
            out int charsWritten,
            string defaultFormat = "0.##",
            IFormatProvider formatProvider = null)
        {
            string suffix = string.Empty;
            string format = string.IsNullOrWhiteSpace(defaultFormat) ? "0.##" : defaultFormat;
            if (TrySelectCompactNumberRule(value, rules, out CompactNumberRule rule))
            {
                value /= rule.Divisor;
                suffix = rule.Suffix;
                format = rule.Format;
            }

            charsWritten = 0;
            IFormatProvider provider = formatProvider ?? CultureInfo.InvariantCulture;
            if (destination.Length < suffix.Length
                || !value.TryFormat(destination.Slice(0, destination.Length - suffix.Length),
                    out int numberLength, format.AsSpan(), provider))
            {
                return false;
            }

            suffix.AsSpan().CopyTo(destination.Slice(numberLength));
            charsWritten = numberLength + suffix.Length;
            return true;
        }

        private static bool TrySelectCompactNumberRule(
            double value, IReadOnlyList<CompactNumberRule> rules, out CompactNumberRule matchedRule)
        {
            matchedRule = default;
            if (rules != null)
            {
                double absoluteValue = Math.Abs(value);
                // 选择满足条件的最大阈值，因此调用方不需要预先对规则排序。
                for (int i = 0; i < rules.Count; i++)
                {
                    CompactNumberRule rule = rules[i];
                    if (rule.Threshold > matchedRule.Threshold
                        && rule.Divisor != 0d
                        && absoluteValue >= rule.Threshold)
                    {
                        matchedRule = rule;
                    }
                }
            }

            return matchedRule.Threshold > 0d;
        }

        public static DateTime NormalizeUtc(DateTime value)
        {
            if (value.Kind == DateTimeKind.Utc)
            {
                return value;
            }

            if (value.Kind == DateTimeKind.Local)
            {
                return value.ToUniversalTime();
            }

            return DateTime.SpecifyKind(value, DateTimeKind.Utc);
        }
    }

    public sealed class ButtonScaleEffect : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
    {
        #region Variable

        private Button button;
        private float normalScale = 1f;
        private float downScale = 0.9f;
        private float duration = 0.08f;
#if DOTWEEN
        private Tween tween;
#endif
        private bool isPointerDown;
        private int pointerId = int.MinValue;

        #endregion

        #region Lifecycle

        private void OnDisable()
        {
            isPointerDown = false;
            pointerId = int.MinValue;
            KillTween();
            transform.localScale = Vector3.one * normalScale;
        }

        private void OnDestroy()
        {
            KillTween();
        }

        #endregion

        #region Private Function

        private void PlayScale(float scale)
        {
#if DOTWEEN
            KillTween();
            tween = transform.DOScale(Vector3.one * scale, duration).SetEase(Ease.OutQuad);
#else
            ULogger.Instance?.LogWarning("[APLFramework]: this function depends on DoTween");
            transform.localScale = Vector3.one * normalScale;
#endif
        }

        private void KillTween()
        {
#if DOTWEEN
            if (tween != null)
            {
                tween.Kill();
                tween = null;
            }
#endif
        }

        #endregion

        #region Public Function

        public void Init(Button targetButton, float targetNormalScale, float targetDownScale, float targetDuration)
        {
            button = targetButton;
            normalScale = targetNormalScale;
            downScale = targetDownScale;
            duration = Mathf.Max(0f, targetDuration);
            transform.localScale = Vector3.one * normalScale;
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (button == null || !button.interactable)
            {
                return;
            }
            isPointerDown = true;
            pointerId = eventData.pointerId;
            PlayScale(downScale);
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            if (!isPointerDown || eventData.pointerId != pointerId)
            {
                return;
            }

            // 如果这次不是由当前按钮发起的有效点击结束，不当作真正抬起。
            if (eventData.pointerPress != gameObject && eventData.rawPointerPress != gameObject)
            {
                return;
            }

            isPointerDown = false;
            pointerId = int.MinValue;
            PlayScale(normalScale);
        }

        #endregion
    }

    public sealed class EmptyRaycastGraphic : Graphic
    {
        #region Public Function

        public override void SetMaterialDirty()
        {
        }

        public override void SetVerticesDirty()
        {
        }

        #endregion

        #region Private Function

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
        }

        #endregion
    }

}

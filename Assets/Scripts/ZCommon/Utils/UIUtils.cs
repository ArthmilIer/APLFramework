using APLFramework.Common.Assets;
using DG.Tweening;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

using Image = UnityEngine.UI.Image;

namespace APLFramework.Common.Utils
{
    public delegate bool TryParseValue<T>(string rawValue, out T value);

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

        public static Button Scale(this Button button, float downScale = 0.9f, float normalScale = 1f, float duration = 0.08f)
        {
            if (button == null)
            {
                return null;
            }

            EnsureRaycastTarget(button);

            ButtonScaleEffect btnEffect = button.gameObject.AddMissingComponentBack<ButtonScaleEffect>();
            btnEffect.Init(button, normalScale, downScale, duration);
            return button;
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
            if (obj as TextMeshPro)
            {
                (obj as TextMeshPro).color = color;
            }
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
            if (obj as TextMeshPro)
            {
                (obj as TextMeshPro).color = new UnityEngine.Color((obj as TextMeshPro).color.r, (obj as TextMeshPro).color.g, (obj as TextMeshPro).color.b, alpha);
            }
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
            if (rules != null)
            {
                double absoluteValue = Math.Abs(value);
                bool hasMatchedRule = false;
                CompactNumberRule matchedRule = default;
                for (int i = 0; i < rules.Count; i++)
                {
                    CompactNumberRule rule = rules[i];
                    if (rule.Threshold > 0d
                        && rule.Divisor != 0d
                        && absoluteValue >= rule.Threshold
                        && (!hasMatchedRule || rule.Threshold > matchedRule.Threshold))
                    {
                        hasMatchedRule = true;
                        matchedRule = rule;
                    }
                }

                // 选择满足条件的最大阈值，因此调用方不需要预先对规则排序。
                if (hasMatchedRule)
                {
                    return $"{(value / matchedRule.Divisor).ToString(matchedRule.Format, provider)}{matchedRule.Suffix}";
                }
            }

            string format = string.IsNullOrWhiteSpace(defaultFormat) ? "0.##" : defaultFormat;
            return value.ToString(format, provider);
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
        private Tween tween;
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
            KillTween();
            tween = transform.DOScale(Vector3.one * scale, duration).SetEase(Ease.OutQuad);
        }

        private void KillTween()
        {
            if (tween != null)
            {
                tween.Kill();
                tween = null;
            }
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

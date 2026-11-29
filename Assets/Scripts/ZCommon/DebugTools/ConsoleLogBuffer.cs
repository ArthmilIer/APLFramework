#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;

namespace APLFramework.Common.DebugTools
{
    internal sealed class ConsoleLogBuffer
    {
        #region Variable

        internal sealed class Entry
        {
            internal string Time, Text, Stack, Summary;
            internal int Level;
            internal int Size => Text.Length + Stack.Length;
            internal string Details => string.IsNullOrEmpty(Stack)
                ? $"{Time} [{Labels[Level]}] {Text}"
                : $"{Time} [{Labels[Level]}] {Text}\n{Stack}";
        }

        internal static readonly string[] Labels = { "信息", "警告", "错误" };
        private static readonly Regex ColorTag = new("</?color(?:=[^>]*)?>", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        private const int MaxEntries = 2000;
        private const int MaxChars = 1024 * 1024;
        private readonly Queue<Entry> entries = new();
        private readonly object gate = new();
        private readonly long[] unread = new long[3];
        private int chars;
        private long revision;
        private bool collecting, collapsed;

        #endregion

        #region Private Function

        private static string Limit(string value, int max) =>
            value.Length <= max ? value : value.Substring(0, max - 1) + "…";

        #endregion

        #region Public Function

        internal void SetState(bool active, bool compact)
        {
            lock (gate)
            {
                collecting = active;
                collapsed = compact;
                Array.Clear(unread, 0, unread.Length);
            }
        }

        internal void Receive(string text, string stack, LogType type)
        {
            lock (gate)
            {
                if (!collecting) { return; }
                text ??= string.Empty;
                stack ??= string.Empty;
                // ULogger 使用 <color> 包裹正文；显示和复制保留纯文本，等级颜色由控制台负责。
                text = ColorTag.Replace(text, string.Empty);
                stack = ColorTag.Replace(stack, string.Empty);
                // 单条超大日志也不能突破总容量，截取时保留标记。
                text = Limit(text, MaxChars / 2);
                stack = Limit(stack, MaxChars / 2);
                int level = type == LogType.Log ? 0 : type == LogType.Warning ? 1 : 2;
                int line = text.IndexOf('\n');
                var entry = new Entry
                {
                    Time = DateTime.Now.ToString("HH:mm:ss.fff"), Text = text, Stack = stack,
                    Level = level, Summary = text.Substring(0, Math.Min(line < 0 ? text.Length : line, 180)).TrimEnd('\r')
                };
                entries.Enqueue(entry);
                chars += entry.Size;
                while (entries.Count > MaxEntries || chars > MaxChars)
                {
                    chars -= entries.Dequeue().Size;
                }
                if (collapsed) { unread[level]++; }
                revision++;
            }
        }

        internal long Unread(int level) { lock (gate) { return unread[level]; } }

        internal bool Snapshot(List<Entry> target, ref long seen)
        {
            lock (gate)
            {
                if (seen == revision) { return false; }
                target.Clear();
                target.AddRange(entries);
                seen = revision;
                return true;
            }
        }

        internal void Clear()
        {
            lock (gate)
            {
                entries.Clear();
                chars = 0;
                Array.Clear(unread, 0, unread.Length);
                revision++;
            }
        }

        #endregion
    }
}
#endif

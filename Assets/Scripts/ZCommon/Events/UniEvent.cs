using System;
using System.Collections.Generic;
using APLFramework.Common.Utils;
using UnityEngine;

namespace APLFramework.Common.Event
{
    /// <summary>主线程事件总线。类型与显式整数使用独立通道。</summary>
    public static class UniEvent
    {
        #region Variable

        internal sealed class Registration : IDisposable
        {
            internal Action<IEventMessage> Handler;
            internal Channel Owner;
            internal bool Legacy;

            public void Dispose()
            {
                if (Owner == null)
                {
                    return;
                }

                Channel channel = Owner;
                Handler = null;
                Owner = null;
                channel.Prune();
            }
        }

        internal sealed class Channel
        {
            internal readonly List<Registration> Items = new();
            internal readonly object Key;
            internal int Depth;
            internal bool Dirty;

            internal Channel(object key) => Key = key;

            internal void Prune()
            {
                if (Depth > 0)
                {
                    Dirty = true;
                    return;
                }

                Items.RemoveAll(item => item.Owner == null);
                Dirty = false;
                if (Items.Count == 0 && channels.TryGetValue(Key, out Channel current) && current == this)
                {
                    channels.Remove(Key);
                }
            }
        }

        private static readonly Dictionary<object, Channel> channels = new();
        private static readonly Queue<(int Frame, object Key, IEventMessage Message)> pending = new();
        private static GameObject driver;

        public static bool IsInitialized => driver != null;
        public static int PendingCount => pending.Count;
        public static int ExceptionCount { get; private set; }

        #endregion

        #region Private Function

        private static Registration Register(object key, Action<IEventMessage> listener, bool legacy)
        {
            if (listener == null)
            {
                throw new ArgumentNullException(nameof(listener));
            }

            if (!channels.TryGetValue(key, out Channel channel))
            {
                channels.Add(key, channel = new Channel(key));
            }

            if (legacy)
            {
                foreach (Registration item in channel.Items)
                {
                    if (item.Legacy && item.Handler == listener)
                    {
                        return item;
                    }
                }
            }

            Registration registration = new() { Owner = channel, Handler = listener, Legacy = legacy };
            channel.Items.Add(registration);
            return registration;
        }

        private static void Remove(object key, Action<IEventMessage> listener)
        {
            if (!channels.TryGetValue(key, out Channel channel) || listener == null)
            {
                return;
            }

            foreach (Registration item in channel.Items)
            {
                if (item.Legacy && item.Handler == listener)
                {
                    item.Dispose();
                    return;
                }
            }
        }

        private static void Dispatch(object key, IEventMessage message)
        {
            if (!channels.TryGetValue(key, out Channel channel))
            {
                return;
            }

            channel.Depth++;
            try
            {
                // 逆序起点固定；在最外层返回前保留退订占位，嵌套调用可见最新注册。
                for (int i = channel.Items.Count - 1; i >= 0; i--)
                {
                    Action<IEventMessage> handler = channel.Items[i].Handler;
                    if (handler == null)
                    {
                        continue;
                    }

                    try
                    {
                        handler(message);
                    }
                    catch (Exception error)
                    {
                        ExceptionCount++;
                        ULogger.Instance?.LogError($"[UniEvent] {key} / {handler.Method.DeclaringType}.{handler.Method.Name}\n{error}");
                    }
                }
            }
            finally
            {
                channel.Depth--;
                if (channel.Depth == 0 && channel.Dirty)
                {
                    channel.Prune();
                }
            }
        }

        private static int Count(object key)
        {
            return channels.TryGetValue(key, out Channel channel)
                ? channel.Items.FindAll(item => item.Owner != null).Count : 0;
        }

        #endregion

        #region Public Function

        public static void Initialize()
        {
            if (IsInitialized)
            {
                return;
            }

            driver = new GameObject($"[{nameof(UniEvent)}]");
            driver.AddComponent<UniEventDriver>();
            UnityEngine.Object.DontDestroyOnLoad(driver);
        }

        public static void Initalize() => Initialize();

        public static void Destroy()
        {
            ClearAll();
            if (driver != null)
            {
                driver.SetActive(false);
                UnityEngine.Object.Destroy(driver);
                driver = null;
            }
        }

        public static void ClearAll()
        {
            foreach (Channel channel in channels.Values)
            {
                foreach (Registration item in channel.Items)
                {
                    item.Handler = null;
                    item.Owner = null;
                }
                channel.Dirty = true;
            }
            channels.Clear();
            pending.Clear();
            ExceptionCount = 0;
        }

        internal static void Update()
        {
            while (pending.Count > 0 && pending.Peek().Frame != Time.frameCount)
            {
                var item = pending.Dequeue();
                Dispatch(item.Key, item.Message);
            }
        }

        internal static Registration SubscribeOwned(Type type, Action<IEventMessage> listener) => Register(type, listener, false);

        public static IDisposable Subscribe<T>(Action<T> handler) where T : IEventMessage
        {
            if (handler == null)
            {
                throw new ArgumentNullException(nameof(handler));
            }
            return SubscribeOwned(typeof(T), message => handler((T)message));
        }

        public static int GetListenerCount<T>() where T : IEventMessage => Count(typeof(T));
        public static int GetListenerCount(int eventId) => Count(eventId);
        public static void AddListener<TEvent>(Action<IEventMessage> listener) where TEvent : IEventMessage => AddListener(typeof(TEvent), listener);
        public static void AddListener(Type eventType, Action<IEventMessage> listener) => Register(eventType, listener, true);
        public static void AddListener(int eventId, Action<IEventMessage> listener) => Register(eventId, listener, true);
        public static void AddListener<TEvent>(int eventId, Action<IEventMessage> listener) where TEvent : IEventMessage => AddListener(eventId, listener);
        public static void RemoveListener<TEvent>(Action<IEventMessage> listener) where TEvent : IEventMessage => Remove(typeof(TEvent), listener);
        public static void RemoveListener(Type eventType, Action<IEventMessage> listener) => Remove(eventType, listener);
        public static void RemoveListener(int eventId, Action<IEventMessage> listener) => Remove(eventId, listener);
        public static void RemoveListener<TEvent>(int eventId, Action<IEventMessage> listener) where TEvent : IEventMessage => Remove(eventId, listener);
        public static void SendMessage(IEventMessage message) => Dispatch(message.GetType(), message);
        public static void SendMessage(int eventId, IEventMessage message) => Dispatch(eventId, message);
        public static void PostMessage(IEventMessage message) => pending.Enqueue((Time.frameCount, message.GetType(), message));
        public static void PostMessage(int eventId, IEventMessage message) => pending.Enqueue((Time.frameCount, eventId, message));

        #endregion
    }
}

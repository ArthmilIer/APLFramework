using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace APLFramework.Common.Pool
{
    /// <summary>引用类型对象池。非线程安全；回调中禁止重入本池。</summary>
    public sealed class BasePool<T> : IDisposable where T : class
    {
        #region Variable

        private sealed class ReferenceComparer : IEqualityComparer<T>
        {
            #region Public Function

            public bool Equals(T x, T y) { return ReferenceEquals(x, y); }
            public int GetHashCode(T obj) { return RuntimeHelpers.GetHashCode(obj); }

            #endregion
        }

        private readonly Stack<T> inactive = new Stack<T>();
        private readonly HashSet<T> owned = new HashSet<T>(new ReferenceComparer());
        private readonly HashSet<T> active = new HashSet<T>(new ReferenceComparer());
        private readonly Func<T> factory;
        private readonly Action<T> onGet;
        private readonly Action<T> onReturn;
        private readonly Action<T> onDestroy;
        private readonly Predicate<T> isValid;
        private bool busy;
        private bool disposed;

        public int MaxInactive { get; }
        public int CountActive => active.Count;
        public int CountInactive => inactive.Count;
        public int CountAll => owned.Count;
        public bool IsDisposed => disposed;

        #endregion

        #region Private Function

        private void Enter()
        {
            if (disposed)
            {
                throw new ObjectDisposedException(nameof(BasePool<T>));
            }

            if (busy)
            {
                throw new InvalidOperationException("对象池回调中不可重入同一个池。");
            }

            busy = true;
        }

        private bool Valid(T item)
        {
            return !ReferenceEquals(item, null) && (isValid == null || isValid(item));
        }

        private T Create()
        {
            T item = factory();
            if (!Valid(item))
            {
                throw new InvalidOperationException("对象池工厂返回了无效对象。");
            }

            if (!owned.Add(item))
            {
                throw new InvalidOperationException("对象池工厂重复返回了已有对象。");
            }

            return item;
        }

        private void DestroyItem(T item)
        {
            owned.Remove(item);
            active.Remove(item);
            if (Valid(item))
            {
                onDestroy?.Invoke(item);
            }
        }

        #endregion

        #region Public Function

        public BasePool(Func<T> factory, int maxInactive = 64, Action<T> onGet = null,
            Action<T> onReturn = null, Action<T> onDestroy = null, Predicate<T> isValid = null)
        {
            this.factory = factory ?? throw new ArgumentNullException(nameof(factory));
            if (maxInactive < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(maxInactive));
            }

            MaxInactive = maxInactive;
            this.onGet = onGet;
            this.onReturn = onReturn;
            this.onDestroy = onDestroy;
            this.isValid = isValid;
        }

        public T Get()
        {
            Enter();
            try
            {
                T item = null;
                while (inactive.Count > 0)
                {
                    T candidate = inactive.Pop();
                    if (Valid(candidate))
                    {
                        item = candidate;
                        break;
                    }

                    owned.Remove(candidate);
                }

                item ??= Create();
                active.Add(item);
                try
                {
                    onGet?.Invoke(item);
                    return item;
                }
                catch
                {
                    DestroyItem(item);
                    throw;
                }
            }
            finally { busy = false; }
        }

        /// <summary>不属于本池或已归还时返回 false，不执行回调。</summary>
        public bool Return(T item)
        {
            Enter();
            try
            {
                if (ReferenceEquals(item, null) || !active.Remove(item))
                {
                    return false;
                }

                if (!Valid(item))
                {
                    owned.Remove(item);
                    return false;
                }

                try { onReturn?.Invoke(item); }
                catch
                {
                    DestroyItem(item);
                    throw;
                }

                if (!Valid(item) || inactive.Count >= MaxInactive)
                {
                    DestroyItem(item);
                }
                else
                {
                    inactive.Push(item);
                }

                return true;
            }
            finally { busy = false; }
        }

        /// <summary>预热到指定空闲数量，不触发获取和归还回调。</summary>
        public void Prewarm(int count)
        {
            if (count < 0 || count > MaxInactive)
            {
                throw new ArgumentOutOfRangeException(nameof(count));
            }

            Prune();
            Enter();
            try
            {
                while (inactive.Count < count)
                {
                    inactive.Push(Create());
                }
            }
            finally { busy = false; }
        }

        public bool IsActive(T item)
        {
            return !ReferenceEquals(item, null) && active.Contains(item);
        }

        /// <summary>丢弃借出对象，不触发归还回调；适用于初始化失败或不再适合复用的对象。</summary>
        public bool Discard(T item)
        {
            Enter();
            try
            {
                if (ReferenceEquals(item, null) || !active.Contains(item))
                {
                    return false;
                }

                DestroyItem(item);
                return true;
            }
            finally { busy = false; }
        }

        /// <summary>外部销毁对象后调用以更新统计；Get 也会跳过失效缓存。</summary>
        public void Prune()
        {
            Enter();
            try
            {
                active.RemoveWhere(item => !Valid(item));
                owned.RemoveWhere(item => !Valid(item));
                T[] snapshot = inactive.ToArray();
                inactive.Clear();
                for (int i = snapshot.Length - 1; i >= 0; i--)
                {
                    if (Valid(snapshot[i]))
                    {
                        inactive.Push(snapshot[i]);
                    }
                }
            }
            finally { busy = false; }
        }

        /// <summary>仅销毁空闲对象，正在使用的对象仍可归还。</summary>
        public void Clear()
        {
            Enter();
            try
            {
                while (inactive.Count > 0)
                {
                    DestroyItem(inactive.Pop());
                }
            }
            finally { busy = false; }
        }

        /// <summary>销毁全部对象，包括借出对象。调用方必须停止使用借出的引用。</summary>
        public void Dispose()
        {
            if (disposed)
            {
                return;
            }

            Enter();
            disposed = true;
            T[] snapshot = new T[owned.Count];
            owned.CopyTo(snapshot);
            owned.Clear();
            active.Clear();
            inactive.Clear();
            List<Exception> errors = new List<Exception>();
            try
            {
                foreach (T item in snapshot)
                {
                    try
                    {
                        if (Valid(item))
                        {
                            onDestroy?.Invoke(item);
                        }
                    }
                    catch (Exception error) { errors.Add(error); }
                }
            }
            finally { busy = false; }

            if (errors.Count > 0)
            {
                throw new AggregateException(errors);
            }
        }

        #endregion
    }
}

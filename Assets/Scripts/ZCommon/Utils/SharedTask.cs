#if UNITASK_2_0_OR_NEWER
using System;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;

namespace APLFramework.Common.Utils
{
    /// <summary>
    /// 允许同一操作被多个调用方同时等待。每个等待者使用独立完成源，
    /// 避免 UniTask 的原任务源在挂起期间只能登记一个 continuation。
    /// </summary>
    public sealed class SharedTask
    {
        #region Variable

        private readonly List<UniTaskCompletionSource> waiters = new();
        private bool completed;
        private Exception exception;

        #endregion

        #region Public Function

        public bool IsCompleted => completed;

        public UniTask WaitAsync()
        {
            if (completed)
            {
                return exception == null ? UniTask.CompletedTask : UniTask.FromException(exception);
            }

            UniTaskCompletionSource waiter = new();
            waiters.Add(waiter);
            return waiter.Task;
        }

        public void SetResult()
        {
            if (completed)
            {
                return;
            }

            completed = true;
            UniTaskCompletionSource[] snapshot = waiters.ToArray();
            waiters.Clear();
            foreach (UniTaskCompletionSource waiter in snapshot)
            {
                waiter.TrySetResult();
            }
        }

        public void SetException(Exception error)
        {
            if (completed)
            {
                return;
            }

            completed = true;
            exception = error ?? new InvalidOperationException("Shared task failed without an exception.");
            UniTaskCompletionSource[] snapshot = waiters.ToArray();
            waiters.Clear();
            foreach (UniTaskCompletionSource waiter in snapshot)
            {
                waiter.TrySetException(exception);
            }
        }

        #endregion
    }

    /// <summary>
    /// 带返回值的多等待者完成源。
    /// </summary>
    public sealed class SharedTask<T>
    {
        #region Variable

        private readonly List<UniTaskCompletionSource<T>> waiters = new();
        private bool completed;
        private T result;
        private Exception exception;

        #endregion

        #region Public Function

        public bool IsCompleted => completed;

        public UniTask<T> WaitAsync()
        {
            if (completed)
            {
                return exception == null ? UniTask.FromResult(result) : UniTask.FromException<T>(exception);
            }

            UniTaskCompletionSource<T> waiter = new();
            waiters.Add(waiter);
            return waiter.Task;
        }

        public void SetResult(T value)
        {
            if (completed)
            {
                return;
            }

            completed = true;
            result = value;
            UniTaskCompletionSource<T>[] snapshot = waiters.ToArray();
            waiters.Clear();
            foreach (UniTaskCompletionSource<T> waiter in snapshot)
            {
                waiter.TrySetResult(value);
            }
        }

        public void SetException(Exception error)
        {
            if (completed)
            {
                return;
            }

            completed = true;
            exception = error ?? new InvalidOperationException("Shared task failed without an exception.");
            UniTaskCompletionSource<T>[] snapshot = waiters.ToArray();
            waiters.Clear();
            foreach (UniTaskCompletionSource<T> waiter in snapshot)
            {
                waiter.TrySetException(exception);
            }
        }

        #endregion
    }
}

#endif

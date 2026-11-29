using System;
using UnityEngine;
using Object = UnityEngine.Object;

namespace APLFramework.Common.Pool
{
    /// <summary>Unity 主线程使用；池拥有创建出的全部实例，不负责加载或卸载 prefab 资源。</summary>
    public sealed class GameObjectPool : IDisposable
    {
        #region Variable

        private readonly GameObject prefab;
        private readonly GameObject root;
        private readonly BasePool<GameObject> pool;
        private bool busy;

        public int CountActive => pool.CountActive;
        public int CountInactive => pool.CountInactive;
        public bool IsDisposed => pool.IsDisposed;

        #endregion

        #region Private Function

        private GameObject Create()
        {
            if (prefab == null || root == null)
            {
                throw new InvalidOperationException("预制体或对象池根节点已被销毁。");
            }

            // 在失活父节点下实例化，避免预热或重置前提前触发 OnEnable。
            GameObject instance = Object.Instantiate(prefab, root.transform, false);
            instance.SetActive(false);
            return instance;
        }

        private void OnReturn(GameObject instance)
        {
            foreach (MonoBehaviour component in instance.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (component is IPoolable callback)
                {
                    callback.OnPoolReturn();
                }
            }

            instance.SetActive(false);
            instance.transform.SetParent(root.transform, false);
        }

        private void Enter()
        {
            if (busy)
            {
                throw new InvalidOperationException("对象池生命周期回调中不可重入同一个池。");
            }

            if (pool.IsDisposed)
            {
                throw new ObjectDisposedException(nameof(GameObjectPool));
            }

            busy = true;
        }

        #endregion

        #region Public Function

        public GameObjectPool(GameObject prefab, Transform storageParent, int maxInactive = 64)
        {
            if (prefab == null) { throw new ArgumentNullException(nameof(prefab)); }
            if (maxInactive < 0) { throw new ArgumentOutOfRangeException(nameof(maxInactive)); }
            this.prefab = prefab;
            root = new GameObject($"Pool [{prefab.name}]");
            root.SetActive(false);
            root.transform.SetParent(storageParent, false);
            pool = new BasePool<GameObject>(Create, maxInactive, onReturn: OnReturn,
                onDestroy: instance => Object.Destroy(instance), isValid: instance => instance != null);
        }

        /// <summary>重置位置、旋转和预制体缩放；其他状态由 IPoolable 重置。</summary>
        public GameObject Get(Transform parent = null)
        {
            Enter();
            try
            {
                GameObject instance = pool.Get();
                try
                {
                    instance.transform.SetParent(parent, false);
                    instance.transform.localPosition = Vector3.zero;
                    instance.transform.localRotation = Quaternion.identity;
                    instance.transform.localScale = prefab.transform.localScale;
                    foreach (MonoBehaviour component in instance.GetComponentsInChildren<MonoBehaviour>(true))
                    {
                        if (component is IPoolable callback)
                        {
                            callback.OnPoolGet();
                        }
                    }

                    instance.SetActive(true);
                    return instance;
                }
                catch
                {
                    // Destroy 在帧末才生效，先从池中移除，不能依赖 Unity 假空来清账。
                    pool.Discard(instance);
                    throw;
                }
            }
            finally { busy = false; }
        }

        public bool Return(GameObject instance)
        {
            Enter();
            try { return pool.Return(instance); }
            finally { busy = false; }
        }

        public bool IsActive(GameObject instance) { return pool.IsActive(instance); }
        public void Prewarm(int count) { Enter(); try { pool.Prewarm(count); } finally { busy = false; } }
        public void Prune() { Enter(); try { pool.Prune(); } finally { busy = false; } }
        public void Clear() { Enter(); try { pool.Clear(); } finally { busy = false; } }

        public void Dispose()
        {
            if (pool.IsDisposed) { return; }
            Enter();
            try { pool.Dispose(); }
            finally
            {
                Object.Destroy(root);
                busy = false;
            }
        }

        #endregion
    }
}

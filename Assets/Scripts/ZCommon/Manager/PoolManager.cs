using System;
using System.Collections.Generic;
using APLFramework.Common.Pool;
using APLFramework.Common.Utils;
using UnityEngine;

namespace APLFramework.Common.Manager
{
    /// <summary>按名称管理预制体池。通过 EnsureRuntime 创建，或在场景挂载并开启 global。</summary>
    public sealed class PoolManager : MonoSingleton<PoolManager>
    {
        #region Variable

        private readonly Dictionary<string, GameObjectPool> pools = new Dictionary<string, GameObjectPool>(StringComparer.Ordinal);

        #endregion

        #region Lifecycle

        private void OnDestroy()
        {
            ClearAll();
        }

        #endregion

        #region Public Function

        public static PoolManager EnsureRuntime()
        {
            if (Instance != null) { return Instance; }
            GameObject root = new GameObject(nameof(PoolManager));
            root.SetActive(false);
            PoolManager manager = root.AddComponent<PoolManager>();
            manager.global = true;
            root.SetActive(true);
            return manager;
        }

        public GameObjectPool CreatePool(string key, GameObject prefab, int prewarm = 0, int maxInactive = 64)
        {
            if (string.IsNullOrWhiteSpace(key)) { throw new ArgumentException("对象池名称不能为空。", nameof(key)); }
            if (pools.ContainsKey(key)) { throw new InvalidOperationException($"对象池已存在：{key}"); }
            if (prewarm < 0 || maxInactive < 0 || prewarm > maxInactive) { throw new ArgumentOutOfRangeException(nameof(prewarm)); }
            GameObjectPool pool = new GameObjectPool(prefab, transform, maxInactive);
            try { pool.Prewarm(prewarm); }
            catch { pool.Dispose(); throw; }
            pools.Add(key, pool);
            return pool;
        }

        public bool TryGetPool(string key, out GameObjectPool pool)
        {
            pool = null;
            return key != null && pools.TryGetValue(key, out pool) && !pool.IsDisposed;
        }

        public GameObject Get(string key, Transform parent = null)
        {
            if (!TryGetPool(key, out GameObjectPool pool)) { throw new KeyNotFoundException($"对象池不存在：{key}"); }
            return pool.Get(parent);
        }

        public bool Return(string key, GameObject instance)
        {
            return TryGetPool(key, out GameObjectPool pool) && pool.Return(instance);
        }

        public bool Return(GameObject instance)
        {
            // 不保存实例ID映射，避免外部销毁及ID复用导致归还到错误的池。
            foreach (GameObjectPool pool in pools.Values)
            {
                if (!pool.IsDisposed && pool.IsActive(instance)) { return pool.Return(instance); }
            }

            return false;
        }

        /// <summary>移除池并销毁包括借出对象在内的所有实例。</summary>
        public bool RemovePool(string key)
        {
            if (key == null || !pools.TryGetValue(key, out GameObjectPool pool)) { return false; }
            pools.Remove(key);
            pool.Dispose();
            return true;
        }

        /// <summary>销毁所有池及借出对象；切场景前请确认借出引用已停止使用。</summary>
        public void ClearAll()
        {
            var snapshot = new List<GameObjectPool>(pools.Values);
            pools.Clear();
            foreach (GameObjectPool pool in snapshot)
            {
                try { pool.Dispose(); }
                catch (Exception error) { Debug.LogException(error); }
            }
        }

        #endregion
    }
}

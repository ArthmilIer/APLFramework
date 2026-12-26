using System;
using System.Collections.Generic;
using System.IO;
using APLFramework.Common.Define;
using APLFramework.Common.Utils;
#if UNITASK_2_0_OR_NEWER
using Cysharp.Threading.Tasks;
#endif
using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace APLFramework.Common.Manager
{
    public partial class AssetsManager : Singleton<AssetsManager>
    {
        #region Variable

        public readonly string MainfestFileName = "AssetsMainfest.json";

        private BundleManifestData mainfest;

        // Unity 生成的 AssetBundle 依赖清单
        private AssetBundleManifest bundleManifest;

        private string bundleBasePath;
        private bool initialized;
#if UNITASK_2_0_OR_NEWER
        private bool initializing;
        private SharedTask initializationOperation;
#endif

        private BundleInitializationProgress bundleInitializationProgress;

        /// <summary>
        /// Startup resource progress in [0, 1]. Null while the manifest is being read
        /// and the total number of bundle requests is still unknown.
        /// </summary>
        public float? InitializationProgress => initialized ? 1f : bundleInitializationProgress?.Value;

        // AssetPath(精确) -> ManifestEntry
        private readonly Dictionary<string, BundleManifestEntry> pathToEntry =
            new(StringComparer.OrdinalIgnoreCase);

        // 从已加载 bundle 中发现的实际资源路径 -> FullBundleName
        private readonly Dictionary<string, string> discoveredAssetToBundle =
            new(StringComparer.OrdinalIgnoreCase);

        // FullBundleName -> 已加载的 AssetBundle
        private readonly Dictionary<string, AssetBundle> loadedBundles = new();

        // FullBundleName -> 在途加载。多个调用方共享同一次加载，但各自持有等待任务。
#if UNITASK_2_0_OR_NEWER
        private readonly Dictionary<string, SharedTask<bool>> loadingBundles = new();
#endif

        // 按优先级分组
        private readonly Dictionary<BundleLoadPriority, List<BundleManifestEntry>> priorityGroups = new();

        // 仅用于测试和诊断：同一完整包名实际打开文件的次数。
        private readonly Dictionary<string, int> bundleLoadCounts = new(StringComparer.OrdinalIgnoreCase);

        // 整体失效：UnloadAll/Reset 使用，阻止旧异步任务写回缓存。
        private int globalLoadGeneration;

        // 单包失效：Unload 只递增目标包，避免中断无关包的加载。
        private readonly Dictionary<string, int> bundleGenerations = new(StringComparer.OrdinalIgnoreCase);

        public AssetsLoadMode CurrentLoadMode
        {
            get
            {
#if UNITY_EDITOR
                return (AssetsLoadMode)EditorPrefs.GetInt(
                    CommonPrefs.EditorLoadModeKey,
                    (int)AssetsLoadMode.LocalAssets);
#else
                return AssetsLoadMode.AssetBundle;
#endif
            }
        }

#if UNITY_EDITOR
        // 本地模式：资源名(无扩展名) -> 完整路径
        private readonly Dictionary<string, string> localNameToPath = new();

        // 本地模式：完整路径集合（用于快速判断路径是否存在）
        private readonly HashSet<string> localPathSet = new();
#endif

        #endregion

        #region Private Function

#if UNITASK_2_0_OR_NEWER
        private async UniTaskVoid RunInitializeAsync(SharedTask operation, string overrideBundlePath)
        {
            try
            {
                await InitializeAsync(overrideBundlePath);
                initializationOperation = null;
                initializing = false;
                operation.SetResult();
            }
            catch (Exception error)
            {
                initializationOperation = null;
                initializing = false;
                ResetInitialization();
                operation.SetException(error);
            }
        }

        private async UniTask InitializeAsync(string overrideBundlePath)
        {
            bundleBasePath = ResolveBundleBasePath(overrideBundlePath);
            if (CurrentLoadMode == AssetsLoadMode.AssetBundle)
            {
                await InitBundleModeAsync();
            }
            else
            {
                InitLocalMode();
            }

            initialized = true;
            ULogger.Instance?.LogInfo($"[AssetsManager] 初始化完成, 模式: {CurrentLoadMode}");
        }
#endif

        private string ResolveBundleBasePath(string overridePath)
        {
            if (!overridePath.IsNullOrEmpty())
            {
                return overridePath;
            }

#if UNITY_EDITOR
            string editorPath = EditorPrefs.GetString(CommonPrefs.EditorBundlePathKey, string.Empty);
            if (!editorPath.IsNullOrEmpty())
            {
                return editorPath;
            }
#endif

            return CombineBundlePath(Application.streamingAssetsPath, "AssetsBundles");
        }

        private string ResolveFullAssetPath(string assetPath, string fullBundleName)
        {
            string normalizedPath = NormalizeAssetPath(assetPath);
            bool shortNameRequest = !normalizedPath.Contains('/');
            string requestedDirectory = shortNameRequest
                ? string.Empty
                : GetDirectoryPath(normalizedPath);
            string requestedExtension = Path.GetExtension(normalizedPath);
            bool requireExtension = !string.IsNullOrEmpty(requestedExtension);
            string queryName = Path.GetFileNameWithoutExtension(normalizedPath).ToLowerInvariant();
            string bestPath = null;

            foreach (KeyValuePair<string, string> pair in discoveredAssetToBundle)
            {
                if (!pair.Value.Equals(fullBundleName, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                // 完整路径请求只允许在同一目录内按资源名补全，避免相邻目录的同名文件被误命中。
                if (!shortNameRequest
                    && !GetDirectoryPath(pair.Key).Equals(requestedDirectory, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                string discoveredName = Path.GetFileNameWithoutExtension(pair.Key).ToLowerInvariant();
                if (!discoveredName.Equals(queryName))
                {
                    continue;
                }

                // 显式带扩展名的请求必须保留扩展名条件，避免 Icon.jpg 命中 Icon.png。
                if (requireExtension
                    && !Path.GetExtension(pair.Key).Equals(requestedExtension, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                // 同名资源可能来自不同目录，选择最短路径保证结果稳定，并记录诊断。
                if (bestPath == null || pair.Key.Length < bestPath.Length)
                {
                    bestPath = pair.Key;
                }
            }

            return bestPath;
        }

        private static string GetDirectoryPath(string path)
        {
            int index = path.LastIndexOf('/');
            return index >= 0 ? path.Substring(0, index) : string.Empty;
        }

        private void RecordBundleOpen(string fullBundleName)
        {
            bundleLoadCounts.TryGetValue(fullBundleName, out int count);
            bundleLoadCounts[fullBundleName] = count + 1;
        }

        private int GetBundleGeneration(string fullBundleName)
        {
            return bundleGenerations.TryGetValue(fullBundleName, out int generation) ? generation : 0;
        }

        private void IncrementBundleGeneration(string fullBundleName)
        {
            bundleGenerations[fullBundleName] = GetBundleGeneration(fullBundleName) + 1;
        }

        private bool IsLoadInvalidated(int globalGeneration, int bundleGeneration, string fullBundleName)
        {
            return globalGeneration != globalLoadGeneration
                || bundleGeneration != GetBundleGeneration(fullBundleName);
        }

        #endregion

        #region Public Function

#if UNITY_EDITOR

        public void SetLoadMode(AssetsLoadMode mode)
        {
            EditorPrefs.SetInt(CommonPrefs.EditorLoadModeKey, (int)mode);
            ULogger.Instance?.LogInfo($"[AssetsManager] 加载模式切换为: {mode}");
        }

        public void SetEditorBundlePath(string path)
        {
            EditorPrefs.SetString(CommonPrefs.EditorBundlePathKey, path);
        }


#endif

#if UNITASK_2_0_OR_NEWER
        public UniTask InitAsync(string overrideBundlePath = null)
        {
            if (initialized)
            {
                return UniTask.CompletedTask;
            }

            initializationOperation ??= new SharedTask();
            SharedTask operation = initializationOperation;
            if (!initializing)
            {
                initializing = true;
                RunInitializeAsync(operation, overrideBundlePath).Forget();
            }

            return operation.WaitAsync();
        }
#endif

        internal void ResetInitialization()
        {
            // 仅启动失败回滚使用，框架尚未就绪时还没有业务资源消费者。
            initialized = false;
            bundleInitializationProgress = null;
            globalLoadGeneration++;
#if UNITASK_2_0_OR_NEWER
            loadingBundles.Clear();
#endif
            bundleGenerations.Clear();
            bundleLoadCounts.Clear();
            UnloadAll();
            mainfest = null;
            bundleManifest = null;
            pathToEntry.Clear();
            priorityGroups.Clear();
#if UNITY_EDITOR
            localNameToPath.Clear();
            localPathSet.Clear();
#endif
        }

        /// <summary>
        /// 同步加载（仅适用于已预加载的 SetUp 级 bundle 或本地模式）
        /// </summary>
        public T Load<T>(string assetPath) where T : UnityEngine.Object
        {
            if (!initialized)
            {
                ULogger.Instance?.LogError("[AssetsManager] 未初始化就调用 Load");
                return null;
            }

            if (CurrentLoadMode == AssetsLoadMode.LocalAssets)
            {
                return LoadFromLocal<T>(assetPath);
            }

            return LoadFromBundle<T>(assetPath);
        }

#if UNITASK_2_0_OR_NEWER
        /// <summary>
        /// 异步加载（支持按需加载 Normal/Low 级 bundle）
        /// </summary>
        public async UniTask<T> LoadAsync<T>(string assetPath) where T : UnityEngine.Object
        {
            if (!initialized)
            {
                ULogger.Instance?.LogError("[AssetsManager] 未初始化就调用 LoadAsync");
                return null;
            }

            if (CurrentLoadMode == AssetsLoadMode.LocalAssets)
            {
                return LoadFromLocal<T>(assetPath);
            }

            return await LoadFromBundleAsync<T>(assetPath);
        }

        internal async UniTask<T> LoadByFileNameAsync<T>(string directoryPath, string fileName) where T : UnityEngine.Object
        {
            if (!initialized)
            {
                return null;
            }

            if (CurrentLoadMode == AssetsLoadMode.LocalAssets)
            {
#if UNITY_EDITOR
                var name = Path.GetFileNameWithoutExtension(fileName);
                foreach (string guid in AssetDatabase.FindAssets(name + " t:Prefab", new[] { directoryPath }))
                {
                    string path = AssetDatabase.GUIDToAssetPath(guid);
                    if (string.Equals(Path.GetFileName(path), fileName, StringComparison.OrdinalIgnoreCase))
                    {
                        return AssetDatabase.LoadAssetAtPath<T>(path);
                    }
                }
#endif
                return null;
            }

            return await LoadByFileNameFromBundlesAsync<T>(directoryPath, fileName);
        }
#endif

        /// <summary>
        /// 加载目录/bundle 下所有指定类型的资源
        /// </summary>
        public T[] LoadAll<T>(string directoryPath) where T : UnityEngine.Object
        {
            if (!initialized)
            {
                ULogger.Instance?.LogError("[AssetsManager] 未初始化就调用 LoadAll");
                return Array.Empty<T>();
            }

            if (CurrentLoadMode == AssetsLoadMode.LocalAssets)
            {
                return LoadAllFromLocal<T>(directoryPath);
            }

            return LoadAllFromBundles<T>(directoryPath);
        }

#if UNITASK_2_0_OR_NEWER
        public async UniTask<T[]> LoadAllAsync<T>(string directoryPath) where T : UnityEngine.Object
        {
            if (!initialized)
            {
                ULogger.Instance?.LogError("[AssetsManager] 未初始化就调用 LoadAllAsync");
                return Array.Empty<T>();
            }

            if (CurrentLoadMode == AssetsLoadMode.LocalAssets)
            {
                return LoadAllFromLocal<T>(directoryPath);
            }

            return await LoadAllFromBundlesAsync<T>(directoryPath);
        }
#endif

        /// <summary>
        /// 卸载指定资源对应的 bundle（主要用于 LowLevel）
        /// </summary>
        public void Unload(string assetPath, bool unloadAllLoadedObjects = false)
        {
            BundleManifestEntry entry = FindEntry(assetPath);
            if (entry == null)
            {
                return;
            }

            IncrementBundleGeneration(entry.FullBundleName);
#if UNITASK_2_0_OR_NEWER
            loadingBundles.Remove(entry.FullBundleName);
#endif
            if (loadedBundles.TryGetValue(entry.FullBundleName, out AssetBundle bundle))
            {
                bundle.Unload(unloadAllLoadedObjects);
                loadedBundles.Remove(entry.FullBundleName);
                RemoveDiscoveredAssets(entry.FullBundleName);
                ULogger.Instance?.LogInfo($"[AssetsManager] 已卸载 bundle: {entry.FullBundleName}");
            }
        }

        /// <summary>
        /// 卸载所有已加载的 bundle
        /// </summary>
        public void UnloadAll(bool unloadAllLoadedObjects = true)
        {
            globalLoadGeneration++;
#if UNITASK_2_0_OR_NEWER
            loadingBundles.Clear();
#endif
            bundleGenerations.Clear();
            foreach (KeyValuePair<string, AssetBundle> pair in loadedBundles)
            {
                pair.Value.Unload(unloadAllLoadedObjects);
            }

            loadedBundles.Clear();
            discoveredAssetToBundle.Clear();
            ULogger.Instance?.LogInfo("[AssetsManager] 已卸载全部 bundle");
        }

        /// <summary>
        /// 判断指定资源是否已经可以同步加载（bundle 已在内存中）
        /// </summary>
        public bool IsReady(string assetPath)
        {
            if (CurrentLoadMode == AssetsLoadMode.LocalAssets)
            {
                return true;
            }

            BundleManifestEntry entry = FindEntry(assetPath);
            return entry != null && loadedBundles.ContainsKey(entry.FullBundleName);
        }

        #endregion
    }
}

using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.ExceptionServices;
using APLFramework.Common.Define;
using APLFramework.Common.Utils;
#if UNITASK_2_0_OR_NEWER
using Cysharp.Threading.Tasks;
#endif
using UnityEngine;

namespace APLFramework.Common.Manager
{
    public partial class AssetsManager
    {
        #region Private Function

        private sealed class BundleInitializationProgress : IProgress<float>
        {
            private readonly int totalBundles;
            private int completedBundles;
            private float requestProgress;

            public BundleInitializationProgress(int totalBundles)
            {
                this.totalBundles = totalBundles;
            }

            // The two manifests are already loaded when the dependency count becomes known.
            public float Value => (2 + completedBundles + requestProgress) / (2 + totalBundles);

            public void Report(float value) => requestProgress = Mathf.Clamp01(value);

            public void CompleteBundle()
            {
                completedBundles++;
                requestProgress = 0f;
            }
        }

#if UNITASK_2_0_OR_NEWER
        private async UniTask InitBundleModeAsync()
        {
            // 先加载 Unity 生成的主 manifest bundle（用于查询依赖关系）。
            string mainfestBundlePath = CombineBundlePath(bundleBasePath, GetMainfestBundleName());
            if (!RequiresWebRequest && !File.Exists(mainfestBundlePath))
            {
                ULogger.Instance?.LogError($"[AssetsManager] Unity manifest bundle 不存在: {mainfestBundlePath}");
                throw new FileNotFoundException("Unity manifest bundle 不存在。", mainfestBundlePath);
            }

            AssetBundle mainfestBundle = await LoadBundleFromSourceAsync(mainfestBundlePath);
            try
            {
                bundleManifest = (AssetBundleManifest)await mainfestBundle.LoadAssetAsync<AssetBundleManifest>(CommonDefine.MainfestName);
            }
            finally
            {
                mainfestBundle.Unload(false);
            }

            if (bundleManifest == null)
            {
                ULogger.Instance?.LogError($"[AssetsManager] Unity manifest 内容无效: {mainfestBundlePath}");
                throw new InvalidDataException($"Unity manifest 内容无效: {mainfestBundlePath}");
            }

            // 读取并解析业务 Manifest。
            string mainfestPath = CombineBundlePath(bundleBasePath, MainfestFileName);
            string json = await ReadAllTextAsync(mainfestPath);
            mainfest = JsonUtility.FromJson<BundleManifestData>(json);
            if (mainfest?.Bundles == null || mainfest.Bundles.Count == 0)
            {
                ULogger.Instance?.LogError($"[AssetsManager] 资源 Manifest 内容无效: {mainfestPath}");
                throw new InvalidDataException($"资源 Manifest 内容无效: {mainfestPath}");
            }

            // 构建索引。
            foreach (BundleManifestEntry entry in mainfest.Bundles)
            {
                if (entry == null
                    || string.IsNullOrWhiteSpace(entry.AssetPath)
                    || string.IsNullOrWhiteSpace(entry.FullBundleName))
                {
                    ULogger.Instance?.LogError($"[AssetsManager] 资源 Manifest 条目无效: {mainfestPath}");
                    throw new InvalidDataException($"资源 Manifest 条目无效: {mainfestPath}");
                }

                pathToEntry[NormalizeAssetPath(entry.AssetPath)] = entry;

                if (Enum.TryParse(entry.Priority, out BundleLoadPriority priority)
                    && Enum.IsDefined(typeof(BundleLoadPriority), priority))
                {
                    if (!priorityGroups.ContainsKey(priority))
                    {
                        priorityGroups[priority] = new List<BundleManifestEntry>();
                    }

                    priorityGroups[priority].Add(entry);
                }
                else
                {
                    ULogger.Instance?.LogError($"[AssetsManager] 资源优先级无效: {entry.Priority}");
                    throw new InvalidDataException($"资源优先级无效: {entry.Priority}");
                }
            }

            // 预加载 SetUpLevel。
            if (priorityGroups.TryGetValue(BundleLoadPriority.SetUpLevel, out List<BundleManifestEntry> setupEntries))
            {
                var startupBundles = new HashSet<string>();
                foreach (BundleManifestEntry entry in setupEntries)
                {
                    startupBundles.Add(entry.FullBundleName);
                    startupBundles.UnionWith(bundleManifest.GetAllDependencies(entry.FullBundleName));
                }

                bundleInitializationProgress = new BundleInitializationProgress(startupBundles.Count);
                foreach (BundleManifestEntry entry in setupEntries)
                {
                    string setupPath = CombineBundlePath(bundleBasePath, entry.FullBundleName);
                    if (!RequiresWebRequest && !File.Exists(setupPath))
                    {
                        ULogger.Instance?.LogError($"[AssetsManager] 预加载 Bundle 不存在: {setupPath}");
                        throw new FileNotFoundException("预加载 Bundle 不存在。", setupPath);
                    }

                    if (!await EnsureBundleLoadedAsync(entry.FullBundleName, bundleInitializationProgress))
                    {
                        ULogger.Instance?.LogError($"[AssetsManager] 预加载失败: {entry.FullBundleName}");
                        throw new IOException($"预加载失败: {entry.FullBundleName}");
                    }

                    foreach (string dependency in bundleManifest.GetAllDependencies(entry.FullBundleName))
                    {
                        if (!loadedBundles.ContainsKey(dependency))
                        {
                            ULogger.Instance?.LogError($"[AssetsManager] 预加载依赖失败: {dependency}");
                            throw new IOException($"预加载依赖失败: {dependency}");
                        }
                    }
                }
            }

            int setupCount = priorityGroups.TryGetValue(BundleLoadPriority.SetUpLevel, out List<BundleManifestEntry> s)
                ? s.Count
                : 0;
            int normalCount = priorityGroups.TryGetValue(BundleLoadPriority.NormalLevel, out List<BundleManifestEntry> n)
                ? n.Count
                : 0;
            int lowCount = priorityGroups.TryGetValue(BundleLoadPriority.LowLevel, out List<BundleManifestEntry> l)
                ? l.Count
                : 0;

            ULogger.Instance?.LogInfo(
                $"[AssetsManager] AB 模式就绪 - SetUp:{setupCount}, Normal:{normalCount}, Low:{lowCount}");
        }
#endif

        private string GetMainfestBundleName()
        {
            string normalizedBase = NormalizeAssetPath(bundleBasePath);
            int index = normalizedBase.LastIndexOf('/');
            return index >= 0 ? normalizedBase.Substring(index + 1) : normalizedBase;
        }

        private bool IsDirectoryRequest(string assetPath, BundleManifestEntry entry)
        {
            string normalizedPath = NormalizeAssetPath(assetPath);
            if (IsConcreteFileRequest(normalizedPath))
            {
                return false;
            }

            if (discoveredAssetToBundle.ContainsKey(normalizedPath))
            {
                return false;
            }

            return NormalizeAssetPath(entry.AssetPath)
                .Equals(normalizedPath, StringComparison.OrdinalIgnoreCase);
        }

        private T LoadFromBundle<T>(string assetPath) where T : UnityEngine.Object
        {
            BundleManifestEntry entry = FindEntry(assetPath);
            if (entry == null)
            {
                ULogger.Instance?.LogError($"[AssetsManager] LoadFromBundle 找不到资源映射: {assetPath}");
                return null;
            }

            if (!EnsureBundleLoaded(entry.FullBundleName))
            {
                return null;
            }

            if (!loadedBundles.TryGetValue(entry.FullBundleName, out AssetBundle bundle))
            {
                return null;
            }

            if (IsDirectoryRequest(assetPath, entry))
            {
                T[] directoryAssets = bundle.LoadAllAssets<T>();
                if (directoryAssets.Length == 0)
                {
                    ULogger.Instance?.LogError(
                        $"[AssetsManager] 目录中没有请求类型: {assetPath}, 请求类型: {typeof(T).Name}, bundle: {entry.FullBundleName}");
                    return null;
                }

                return directoryAssets[0];
            }

            T asset = bundle.LoadAsset<T>(assetPath);
            if (asset != null)
            {
                return asset;
            }

            string resolvedPath = ResolveFullAssetPath(assetPath, entry.FullBundleName);
            if (!string.IsNullOrEmpty(resolvedPath)
                && !NormalizeAssetPath(resolvedPath)
                    .Equals(NormalizeAssetPath(assetPath), StringComparison.OrdinalIgnoreCase))
            {
                asset = bundle.LoadAsset<T>(resolvedPath);
                if (asset != null)
                {
                    return asset;
                }
            }

            LogAssetLoadFailure(bundle, assetPath, resolvedPath, typeof(T), entry);
            return null;
        }

#if UNITASK_2_0_OR_NEWER
        private async UniTask<T> LoadFromBundleAsync<T>(string assetPath) where T : UnityEngine.Object
        {
            BundleManifestEntry entry = FindEntry(assetPath);
            if (entry == null)
            {
                ULogger.Instance?.LogError($"[AssetsManager] LoadFromBundleAsync 找不到资源映射: {assetPath}");
                return null;
            }

            if (!await EnsureBundleLoadedAsync(entry.FullBundleName))
            {
                return null;
            }

            if (!loadedBundles.TryGetValue(entry.FullBundleName, out AssetBundle bundle))
            {
                return null;
            }

            if (IsDirectoryRequest(assetPath, entry))
            {
                AssetBundleRequest directoryRequest = bundle.LoadAllAssetsAsync<T>();
                await directoryRequest.ToUniTask();
                UnityEngine.Object[] directoryAssets = directoryRequest.allAssets;
                if (directoryAssets.Length == 0)
                {
                    ULogger.Instance?.LogError(
                        $"[AssetsManager] 目录中没有请求类型: {assetPath}, 请求类型: {typeof(T).Name}, bundle: {entry.FullBundleName}");
                    return null;
                }

                return directoryAssets[0] as T;
            }

            AssetBundleRequest request = bundle.LoadAssetAsync<T>(assetPath);
            await request.ToUniTask();
            T asset = request.asset as T;
            if (asset != null)
            {
                return asset;
            }

            string resolvedPath = ResolveFullAssetPath(assetPath, entry.FullBundleName);
            if (!string.IsNullOrEmpty(resolvedPath)
                && !NormalizeAssetPath(resolvedPath)
                    .Equals(NormalizeAssetPath(assetPath), StringComparison.OrdinalIgnoreCase))
            {
                UnityEngine.Object resolvedAsset = await bundle.LoadAssetAsync<T>(resolvedPath);
                asset = resolvedAsset as T;
                if (asset != null)
                {
                    return asset;
                }
            }

            LogAssetLoadFailure(bundle, assetPath, resolvedPath, typeof(T), entry);
            return null;
        }

        private async UniTask<T> LoadByFileNameFromBundlesAsync<T>(string directoryPath, string fileName) where T : UnityEngine.Object
        {
            string path = FindDiscoveredFile(directoryPath, fileName);
            if (path != null)
            {
                return await LoadFromBundleAsync<T>(path);
            }

            // A manifest may list a folder instead of individual assets. Open candidate
            // bundles only when the file was not discovered in a bundle already loaded.
            foreach (BundleManifestEntry entry in mainfest.Bundles)
            {
                if (!IsPathPrefix(entry.AssetPath, directoryPath) || loadedBundles.ContainsKey(entry.FullBundleName))
                {
                    continue;
                }

                if (await EnsureBundleLoadedAsync(entry.FullBundleName))
                {
                    path = FindDiscoveredFile(directoryPath, fileName);
                    if (path != null)
                    {
                        return await LoadFromBundleAsync<T>(path);
                    }
                }
            }

            return null;
        }
#endif

        private string FindDiscoveredFile(string directoryPath, string fileName)
        {
            foreach (KeyValuePair<string, string> asset in discoveredAssetToBundle)
            {
                if (asset.Key.AsSpan(asset.Key.LastIndexOf('/') + 1).Equals(fileName.AsSpan(), StringComparison.OrdinalIgnoreCase)
                    && IsPathPrefix(asset.Key, directoryPath))
                {
                    return asset.Key;
                }
            }

            return null;
        }

        private void LogAssetLoadFailure(
            AssetBundle bundle,
            string assetPath,
            string resolvedPath,
            Type requestedType,
            BundleManifestEntry entry)
        {
            bool exists = bundle.Contains(assetPath)
                || (!string.IsNullOrEmpty(resolvedPath) && bundle.Contains(resolvedPath));

            if (exists)
            {
                ULogger.Instance?.LogError(
                    $"[AssetsManager] 资源类型不匹配: {assetPath}, 请求类型: {requestedType.Name}, bundle: {entry.FullBundleName}");
            }
            else
            {
                ULogger.Instance?.LogError(
                    $"[AssetsManager] 资源不存在: {assetPath}, 请求类型: {requestedType.Name}, bundle: {entry.FullBundleName}");
            }
        }

        private T[] LoadAllFromBundles<T>(string directoryPath) where T : UnityEngine.Object
        {
            List<T> result = new();
            if (mainfest?.Bundles == null)
            {
                ULogger.Instance?.LogError("[AssetsManager] LoadAllFromBundles 时 Manifest 未就绪");
                return result.ToArray();
            }

            foreach (BundleManifestEntry entry in mainfest.Bundles)
            {
                if (!IsPathPrefix(entry.AssetPath, directoryPath))
                {
                    continue;
                }

                if (!EnsureBundleLoaded(entry.FullBundleName))
                {
                    continue;
                }

                if (loadedBundles.TryGetValue(entry.FullBundleName, out AssetBundle bundle))
                {
                    result.AddRange(bundle.LoadAllAssets<T>());
                }
            }

            return result.ToArray();
        }

#if UNITASK_2_0_OR_NEWER
        private async UniTask<T[]> LoadAllFromBundlesAsync<T>(string directoryPath) where T : UnityEngine.Object
        {
            List<T> result = new();
            if (mainfest?.Bundles == null)
            {
                ULogger.Instance?.LogError("[AssetsManager] LoadAllFromBundlesAsync 时 Manifest 未就绪");
                return result.ToArray();
            }

            foreach (BundleManifestEntry entry in mainfest.Bundles)
            {
                if (!IsPathPrefix(entry.AssetPath, directoryPath))
                {
                    continue;
                }

                if (!await EnsureBundleLoadedAsync(entry.FullBundleName))
                {
                    continue;
                }

                if (loadedBundles.TryGetValue(entry.FullBundleName, out AssetBundle bundle))
                {
                    AssetBundleRequest request = bundle.LoadAllAssetsAsync<T>();
                    await request.ToUniTask();
                    foreach (UnityEngine.Object asset in request.allAssets)
                    {
                        if (asset is T typedAsset)
                        {
                            result.Add(typedAsset);
                        }
                    }
                }
            }

            return result.ToArray();
        }
#endif

        /// <summary>
        /// 查找 Manifest 条目：精确匹配 → 已发现资源 → 路径前缀 → 短名称。
        /// </summary>
        private BundleManifestEntry FindEntry(string assetPath)
        {
            if (mainfest?.Bundles == null)
            {
                return null;
            }

            string normalizedPath = NormalizeAssetPath(assetPath);

            // 1. 精确匹配。
            if (pathToEntry.TryGetValue(normalizedPath, out BundleManifestEntry exactEntry))
            {
                return exactEntry;
            }

            // 2. 已加载 bundle 中发现的完整资源路径。
            if (discoveredAssetToBundle.TryGetValue(normalizedPath, out string discoveredBundleName))
            {
                return FindEntryByBundleName(discoveredBundleName);
            }

            // 3. 最长路径前缀匹配，必须位于目录边界。
            BundleManifestEntry bestMatch = null;
            int bestLength = 0;
            foreach (KeyValuePair<string, BundleManifestEntry> pair in pathToEntry)
            {
                if (IsPathPrefix(normalizedPath, pair.Key) && pair.Key.Length > bestLength)
                {
                    bestMatch = pair.Value;
                    bestLength = pair.Key.Length;
                }
            }

            if (bestMatch != null)
            {
                return bestMatch;
            }

            // 4. 资源短名称，仅在已发现资源中查找。
            string queryName = Path.GetFileNameWithoutExtension(normalizedPath).ToLowerInvariant();
            foreach (KeyValuePair<string, string> pair in discoveredAssetToBundle)
            {
                string discoveredName = Path.GetFileNameWithoutExtension(pair.Key).ToLowerInvariant();
                if (!discoveredName.Equals(queryName))
                {
                    continue;
                }

                return FindEntryByBundleName(pair.Value);
            }

            return null;
        }

        private BundleManifestEntry FindEntryByBundleName(string fullBundleName)
        {
            foreach (BundleManifestEntry entry in mainfest.Bundles)
            {
                if (entry.FullBundleName.Equals(fullBundleName, StringComparison.OrdinalIgnoreCase))
                {
                    return entry;
                }
            }

            return null;
        }

        private bool EnsureBundleLoaded(string fullBundleName)
        {
            if (loadedBundles.ContainsKey(fullBundleName))
            {
                return true;
            }

#if UNITASK_2_0_OR_NEWER
            if (loadingBundles.ContainsKey(fullBundleName))
            {
                ULogger.Instance?.LogError(
                    $"[AssetsManager] Bundle 正在异步加载，同步入口不可用: {fullBundleName}");
                return false;
            }
#endif

            string path = CombineBundlePath(bundleBasePath, fullBundleName);
            if (RequiresWebRequest && IsStreamingAssetsPath(path))
            {
                ULogger.Instance?.LogError(
                    $"[AssetsManager] Android StreamingAssets 资源必须使用 LoadAsync: {fullBundleName}");
                return false;
            }

            if (bundleManifest != null)
            {
                foreach (string dependency in bundleManifest.GetAllDependencies(fullBundleName))
                {
                    if (!EnsureBundleLoaded(dependency))
                    {
                        return false;
                    }
                }
            }

            if (!File.Exists(path))
            {
                ULogger.Instance?.LogError($"[AssetsManager] Bundle 不存在: {path}");
                return false;
            }

            AssetBundle bundle = AssetBundle.LoadFromFile(path);
            if (bundle == null)
            {
                ULogger.Instance?.LogError($"[AssetsManager] EnsureBundleLoaded Bundle 加载失败: {path}");
                return false;
            }

            loadedBundles[fullBundleName] = bundle;
            RecordBundleOpen(fullBundleName);
            DiscoverBundleAssets(bundle, fullBundleName);
            return true;
        }

#if UNITASK_2_0_OR_NEWER
        private async UniTask<bool> EnsureBundleLoadedAsync(string fullBundleName, BundleInitializationProgress startupProgress = null)
        {
            if (loadedBundles.ContainsKey(fullBundleName))
            {
                return true;
            }

            if (loadingBundles.TryGetValue(fullBundleName, out SharedTask<bool> existingOperation))
            {
                return await existingOperation.WaitAsync();
            }

            SharedTask<bool> operation = new();
            loadingBundles[fullBundleName] = operation;
            int globalGeneration = globalLoadGeneration;
            int bundleGeneration = GetBundleGeneration(fullBundleName);
            bool success = false;
            Exception error = null;

            try
            {
                if (bundleManifest != null)
                {
                    foreach (string dependency in bundleManifest.GetAllDependencies(fullBundleName))
                    {
                        // 目标包已被卸载/整体重置时，不再继续启动新的依赖加载。
                        if (IsLoadInvalidated(globalGeneration, bundleGeneration, fullBundleName))
                        {
                            success = false;
                            break;
                        }

                        if (!await EnsureBundleLoadedAsync(dependency, startupProgress))
                        {
                            // 目标包自身被卸载/整体重置时，依赖失败是取消的一部分，不当作依赖损坏。
                            if (!IsLoadInvalidated(globalGeneration, bundleGeneration, fullBundleName))
                            {
                                throw new IOException($"依赖 bundle 加载失败: {dependency}");
                            }

                            success = false;
                            break;
                        }
                    }
                }

                if (IsLoadInvalidated(globalGeneration, bundleGeneration, fullBundleName))
                {
                    ULogger.Instance?.LogWarning(
                        $"[AssetsManager] 加载期间目标包被卸载，放弃写入缓存: {fullBundleName}");
                    success = false;
                }
                else
                {
                    string path = CombineBundlePath(bundleBasePath, fullBundleName);
                    AssetBundle bundle = await LoadBundleFromSourceAsync(path, startupProgress);
                    if (IsLoadInvalidated(globalGeneration, bundleGeneration, fullBundleName))
                    {
                        bundle.Unload(false);
                        ULogger.Instance?.LogWarning(
                            $"[AssetsManager] 加载完成后目标包被卸载，丢弃新 bundle: {fullBundleName}");
                        success = false;
                    }
                    else
                    {
                        loadedBundles[fullBundleName] = bundle;
                        RecordBundleOpen(fullBundleName);
                        DiscoverBundleAssets(bundle, fullBundleName);
                        startupProgress?.CompleteBundle();
                        success = true;
                    }
                }
            }
            catch (Exception exception)
            {
                error = exception;
            }
            finally
            {
                if (loadingBundles.TryGetValue(fullBundleName, out SharedTask<bool> currentOperation)
                    && ReferenceEquals(currentOperation, operation))
                {
                    loadingBundles.Remove(fullBundleName);
                }

                if (error != null)
                {
                    operation.SetException(error);
                }
                else
                {
                    operation.SetResult(success);
                }
            }

            if (error != null)
            {
                ExceptionDispatchInfo.Capture(error).Throw();
            }

            return success;
        }
#endif

        /// <summary>
        /// 加载 bundle 后，提取其中所有实际资源路径加入发现表。
        /// 解决 Manifest 只记录目录路径而调用方需要精确文件路径的问题。
        /// </summary>
        private void DiscoverBundleAssets(AssetBundle bundle, string fullBundleName)
        {
            foreach (string assetName in bundle.GetAllAssetNames())
            {
                discoveredAssetToBundle[assetName] = fullBundleName;
            }
        }

        private void RemoveDiscoveredAssets(string fullBundleName)
        {
            List<string> toRemove = new();
            foreach (KeyValuePair<string, string> pair in discoveredAssetToBundle)
            {
                if (pair.Value.Equals(fullBundleName, StringComparison.OrdinalIgnoreCase))
                {
                    toRemove.Add(pair.Key);
                }
            }

            foreach (string key in toRemove)
            {
                discoveredAssetToBundle.Remove(key);
            }
        }

        #endregion
    }
}

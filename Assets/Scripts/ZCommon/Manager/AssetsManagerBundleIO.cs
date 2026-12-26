using System;
using System.IO;
using APLFramework.Common.Utils;
#if UNITASK_2_0_OR_NEWER
using Cysharp.Threading.Tasks;
#endif
using UnityEngine;
using UnityEngine.Networking;

namespace APLFramework.Common.Manager
{
    public partial class AssetsManager
    {
        #region Private Function

        private static bool RequiresWebRequest
        {
            get
            {
#if UNITY_ANDROID && !UNITY_EDITOR
                return true;
#else
                return false;
#endif
            }
        }

        private static string NormalizeAssetPath(string path)
        {
            return string.IsNullOrEmpty(path)
                ? string.Empty
                : path.Replace('\\', '/').TrimEnd('/');
        }

        private static string CombineBundlePath(string basePath, string fileName)
        {
            string normalizedBase = NormalizeAssetPath(basePath);
            string normalizedFile = NormalizeAssetPath(fileName).TrimStart('/');
            return $"{normalizedBase}/{normalizedFile}";
        }

        private static bool IsPathPrefix(string path, string prefix)
        {
            string normalizedPath = NormalizeAssetPath(path);
            string normalizedPrefix = NormalizeAssetPath(prefix);
            if (normalizedPath.Length == 0 || normalizedPrefix.Length == 0)
            {
                return false;
            }

            return normalizedPath.Equals(normalizedPrefix, StringComparison.OrdinalIgnoreCase)
                || normalizedPath.StartsWith($"{normalizedPrefix}/", StringComparison.OrdinalIgnoreCase);
        }

        private static bool IsConcreteFileRequest(string assetPath)
        {
            return Path.HasExtension(assetPath);
        }

        private static bool IsStreamingAssetsPath(string path)
        {
            string streamingPath = NormalizeAssetPath(Application.streamingAssetsPath);
            return NormalizeAssetPath(path).StartsWith(streamingPath, StringComparison.OrdinalIgnoreCase);
        }

        private static void LogIoFailure(string operation, string path, Exception error)
        {
            // 记录完整异常类型、消息和堆栈，保留原始异常继续向上抛出。
            string detail = $"{error.GetType().FullName}: {error.Message}";
            if (!string.IsNullOrEmpty(error.StackTrace))
            {
                detail = $"{detail}\n{error.StackTrace}";
            }

            ULogger.Instance?.LogError($"[AssetsManager] {operation}失败: {path}\n{detail}");
        }

#if UNITASK_2_0_OR_NEWER
        private async UniTask<string> ReadAllTextAsync(string path)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            if (IsStreamingAssetsPath(path))
            {
                return await ReadWebTextAsync(path);
            }
#endif
            try
            {
                if (!File.Exists(path))
                {
                    throw new FileNotFoundException("资源 Manifest 不存在。", path);
                }

                return await File.ReadAllTextAsync(path);
            }
            catch (Exception error)
            {
                LogIoFailure("读取 Manifest", path, error);
                throw;
            }
        }
#endif

#if UNITY_ANDROID && !UNITY_EDITOR
#if UNITASK_2_0_OR_NEWER
        private async UniTask<string> ReadWebTextAsync(string path)
        {
            try
            {
                using UnityWebRequest request = UnityWebRequest.Get(path);
                await request.SendWebRequest().ToUniTask();
                if (request.result != UnityWebRequest.Result.Success)
                {
                    throw new IOException(
                        $"读取资源 Manifest 失败: {path}, result={request.result}, error={request.error}");
                }

                return request.downloadHandler.text;
            }
            catch (Exception error)
            {
                LogIoFailure("读取 Manifest", path, error);
                throw;
            }
        }
#endif

#endif

#if UNITASK_2_0_OR_NEWER
        private async UniTask<AssetBundle> LoadBundleFromSourceAsync(string path, IProgress<float> progress = null)
        {
            try
            {
#if UNITY_ANDROID && !UNITY_EDITOR
                if (IsStreamingAssetsPath(path))
                {
                    using UnityWebRequest request = UnityWebRequestAssetBundle.GetAssetBundle(path);
                    await request.SendWebRequest().ToUniTask(progress);
                    if (request.result != UnityWebRequest.Result.Success)
                    {
                        throw new IOException(
                            $"Bundle 加载失败: {path}, result={request.result}, error={request.error}");
                    }

                    AssetBundle bundle = DownloadHandlerAssetBundle.GetContent(request);
                    if (bundle == null)
                    {
                        throw new InvalidDataException($"Bundle 内容无效: {path}");
                    }

                    return bundle;
                }
#endif
                if (!File.Exists(path))
                {
                    throw new FileNotFoundException("Bundle 不存在。", path);
                }

                AssetBundleCreateRequest requestAsync = AssetBundle.LoadFromFileAsync(path);
                await requestAsync.ToUniTask(progress);
                if (requestAsync.assetBundle == null)
                {
                    throw new InvalidDataException($"Bundle 加载失败: {path}");
                }

                return requestAsync.assetBundle;
            }
            catch (Exception error)
            {
                LogIoFailure("加载 Bundle", path, error);
                throw;
            }
        }
#endif

        #endregion
    }
}

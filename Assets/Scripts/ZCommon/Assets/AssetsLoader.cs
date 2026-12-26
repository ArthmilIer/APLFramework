using APLFramework.Common.Manager;
using APLFramework.Common.Utils;
#if UNITASK_2_0_OR_NEWER
using Cysharp.Threading.Tasks;
#endif
using System.Collections.Generic;
using System;
using UnityEngine;
using UnityEngine.Internal;
using UnityEngine.SceneManagement;

namespace APLFramework.Common.Assets
{
    public static class AssetsLoader
    {
        #region variable

        private const string IconRootPath = "Assets/Arts/Img";
        private static readonly Dictionary<string, Sprite> IconCache = new(StringComparer.OrdinalIgnoreCase);

        #endregion

        #region public

        /// <summary>
        /// 返回资源是否准备完成
        /// </summary>
        public static bool IsReady(string assetPath)
        {
            return AssetsManager.Instance.IsReady(assetPath);
        }

        /// <summary>
        /// 同步加载资源（SetUp 级或已加载的 bundle 可用）
        /// </summary>
        public static T Load<T>(string assetPath) where T : UnityEngine.Object
        {
            return AssetsManager.Instance.Load<T>(assetPath);
        }

        /// <summary>
        /// 同步加载资源（SetUp 级或已加载的 bundle 可用）
        /// </summary>
        public static T Load<T>(T asset) where T : UnityEngine.Object
        {
            return AssetsManager.Instance.Load<T>(asset.name.ToLower());
        }

#if UNITASK_2_0_OR_NEWER
        /// <summary>
        /// 异步加载资源（所有优先级均可）
        /// </summary>
        public static async UniTask<T> LoadAsync<T>(string assetPath) where T : UnityEngine.Object
        {
            return await AssetsManager.Instance.LoadAsync<T>(assetPath);
        }

        /// <summary>
        /// 异步加载资源（所有优先级均可）
        /// </summary>
        public static async UniTask<T> LoadAsync<T>(T asset) where T : UnityEngine.Object
        {
            return await AssetsManager.Instance.LoadAsync<T>(asset.name.ToLower());
        }
#endif

        /// <summary>
        /// 加载目录下所有指定类型资源
        /// </summary>
        public static T[] LoadAll<T>(string directoryPath) where T : UnityEngine.Object
        {
            return AssetsManager.Instance.LoadAll<T>(directoryPath);
        }

#if UNITASK_2_0_OR_NEWER
        /// <summary>
        /// 异步加载目录下所有指定类型资源
        /// </summary>
        public static async UniTask<T[]> LoadAllAsync<T>(string directoryPath) where T : UnityEngine.Object
        {
            return await AssetsManager.Instance.LoadAllAsync<T>(directoryPath);
        }
#endif

        /// <summary>
        /// 卸载指定资源并决定是否卸载已加载资源
        /// </summary>
        public static void Unload(string assetPath, bool unloadAllLoadedObjects = false)
        {
            AssetsManager.Instance.Unload(assetPath, unloadAllLoadedObjects);
        }

        /// <summary>
        /// 卸载所有资源并决定是否卸载已加载资源
        /// </summary>
        public static void UnloadAll(bool unloadAllLoadedObjects = true)
        {
            AssetsManager.Instance.UnloadAll(unloadAllLoadedObjects);
        }

        #region Image

        public static Sprite LoadIconByName(string iconName)
        {
            string cleanName = iconName.Trim();
            if (IconCache.TryGetValue(cleanName, out Sprite cachedSprite))
            {
                return cachedSprite;
            }

            Sprite[] sprites = LoadAll<Sprite>(IconRootPath);
            foreach (Sprite sprite in sprites)
            {
                if (sprite == null || IconCache.ContainsKey(sprite.name))
                {
                    continue;
                }

                IconCache.Add(sprite.name, sprite);
            }

            if (IconCache.TryGetValue(cleanName, out Sprite loadedSprite))
            {
                return loadedSprite;
            }

            ULogger.Instance?.LogError($"[AssetsLoader]: Icon not found: {cleanName}");
            return null;
        }

        public static void OnAssetsClear()
        {
            IconCache.Clear();
        }

        #endregion

        #endregion
    }


    public static class SceneTool
    {
        public static AsyncOperation LoadSceneAsync(int sceneBuildIndex)
        {
            return SceneManager.LoadSceneAsync(sceneBuildIndex);
        }

        public static AsyncOperation LoadSceneAsync(string sceneName)
        {
            return SceneManager.LoadSceneAsync(sceneName);
        }

        public static void LoadScene(string sceneName)
        {
            SceneManager.LoadScene(sceneName);
        }
    }
}

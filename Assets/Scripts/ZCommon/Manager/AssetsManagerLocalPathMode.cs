using APLFramework.Common.Define;
using APLFramework.Common.Utils;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Cysharp.Threading.Tasks;
using System.IO;
using System;
using System.Security.Cryptography;
using System.Text;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace APLFramework.Common.Manager
{
    public partial class AssetsManager
    {
        #region private

        #region LocalAssetsMode

        private void InitLocalMode()
        {
#if UNITY_EDITOR
            // 扫描 Arts 目录，建立名称到路径的映射
            string[] guids = AssetDatabase.FindAssets("t:object", new[] { CommonDefine.EditorLoaclAssetsPath });

            foreach (var guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);

                // 跳过目录本身
                if (AssetDatabase.IsValidFolder(path))
                {
                    continue;
                }

                localPathSet.Add(path);

                // 用无扩展名文件名做 key（方便按名称查找）
                string fileName = Path.GetFileNameWithoutExtension(path);
                // 如果重名，保留第一个（也可改为 List 支持同名）
                localNameToPath.TryAdd(fileName, path);
            }

            ULogger.Instance?.LogInfo($"[AssetsManager] 本地模式就绪，扫描到 {localPathSet.Count} 个资源");
#endif
        }

        private T LoadFromLocal<T>(string assetPath) where T : UnityEngine.Object
        {
#if UNITY_EDITOR
            // 1. 尝试直接作为完整路径加载
            T asset = AssetDatabase.LoadAssetAtPath<T>(assetPath);
            if (asset != null)
            {
                return asset;
            }

            // 2. 尝试作为资源名查找
            string fileName = Path.GetFileNameWithoutExtension(assetPath);
            if (localNameToPath.TryGetValue(fileName, out string fullPath))
            {
                asset = AssetDatabase.LoadAssetAtPath<T>(fullPath);
                if (asset != null)
                {
                    return asset;
                }
            }

            // 3. 如果是目录，加载目录下第一个匹配资源
            if (AssetDatabase.IsValidFolder(assetPath))
            {
                string typeFilter = GetAssetDatabaseTypeFilter<T>();
                string[] guids = AssetDatabase.FindAssets(typeFilter, new[] { assetPath });
                if (guids.Length > 0)
                {
                    string foundPath = AssetDatabase.GUIDToAssetPath(guids[0]);
                    return AssetDatabase.LoadAssetAtPath<T>(foundPath);
                }
            }

            ULogger.Instance?.LogError($"[AssetsManager] 本地资源未找到: {assetPath}");
            return null;
#else
            return null;
#endif
        }

        private T[] LoadAllFromLocal<T>(string directoryPath) where T : UnityEngine.Object
        {
#if UNITY_EDITOR
            string typeFilter = GetAssetDatabaseTypeFilter<T>();
            string[] guids = AssetDatabase.FindAssets(typeFilter, new[] { directoryPath });
            List<T> results = new List<T>();

            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                T asset = AssetDatabase.LoadAssetAtPath<T>(path);
                if (asset != null)
                {
                    results.Add(asset);
                }
            }
            return results.ToArray();
#else
            return Array.Empty<T>();
#endif
        }

#if UNITY_EDITOR
        private static string GetAssetDatabaseTypeFilter<T>() where T : UnityEngine.Object
        {
            if (typeof(T) == typeof(GameObject))
            {
                return "t:Prefab";
            }
            if (typeof(T) == typeof(Texture2D) || typeof(T) == typeof(Sprite))
            {
                return "t:Texture2D";
            }
            if (typeof(T) == typeof(TextAsset))
            {
                return "t:TextAsset";
            }
            if (typeof(T) == typeof(Material))
            {
                return "t:Material";
            }
            return $"t:{typeof(T).Name}";
        }
#endif

        #endregion

        #endregion
    }
}

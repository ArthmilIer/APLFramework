using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using APLFramework.Common.Utils;
using System.IO;
using System;

namespace APLFramework.Common.ZEditor
{
    public static class AssetsLibraryBuilder
    {
        public static void Build(AssetsLibraryData data)
        {
            string outputPath = AssetsLibraryConfig.ResolveOutputPath(data.OutputPath);
            if (!Directory.Exists(outputPath))
            {
                Directory.CreateDirectory(outputPath);
                ULogger.Instance?.LogInfo($"AssetBundle output folder created: {outputPath}");
            }

            List<AssetBundleBuild> builds = new();
            List<AssetsLibraryItem> buildItems = new();
            HashSet<string> bundleNames = new(StringComparer.OrdinalIgnoreCase);

            AssetDatabase.Refresh();

            foreach (AssetsLibraryItem item in data.Items)
            {
                string bundleKey = GetBundleKey(item);
                if (string.IsNullOrWhiteSpace(bundleKey))
                {
                    ULogger.Instance?.LogWarning($"AssetBundle item has no name or path: {item.AssetPath}");
                    continue;
                }

                if (bundleKey.Contains("/") || bundleKey.Contains("\\"))
                {
                    ULogger.Instance?.LogError($"AssetBundle BundleName must not contain path separators: {bundleKey}");
                    continue;
                }

                AssetBundleBuild build = new();

                build.assetBundleName = $"{AssetsLibraryUtility.GetBundleName(bundleKey)}.ab";

                if (!bundleNames.Add(build.assetBundleName))
                {
                    ULogger.Instance?.LogError($"Duplicate AssetBundle name, item skipped: {build.assetBundleName} ({item.AssetPath})");
                    continue;
                }

                if (item.IsFolder || AssetDatabase.IsValidFolder(item.AssetPath))
                {
                    build.assetNames = GetAllAssetsPathsInFolder(item.AssetPath);
                }
                else
                {
                    build.assetNames = IsPackableAsset(item.AssetPath) ? new[] { item.AssetPath } : Array.Empty<string>();
                }

                if (build.assetNames == null || build.assetNames.Length == 0)
                {
                    ULogger.Instance?.LogWarning($"AssetBundle item has no assets: {item.AssetPath}");
                    continue;
                }

                ULogger.Instance?.LogInfo($"AssetBundle item ready: {item.AssetPath}, asset count: {build.assetNames.Length}, bundle: {build.assetBundleName}");

                builds.Add(build);
                buildItems.Add(item);
            }

            if (builds.Count == 0)
            {
                ULogger.Instance?.LogError("AssetBundle build cancelled: no valid assets were collected.");
                BuildMainfast(data, buildItems, outputPath);
                return;
            }

            AssetBundleManifest assetBundleManifest = BuildPipeline.BuildAssetBundles(
                outputPath,
                builds.ToArray(),
                BuildAssetBundleOptions.None,
                EditorUserBuildSettings.activeBuildTarget);

            if (assetBundleManifest == null)
            {
                ULogger.Instance?.LogError("AssetBundle build failed: Unity returned null manifest. Check Console or Editor.log for script compile errors before this line.");
                return;
            }

            string[] bundleNamesResult = assetBundleManifest.GetAllAssetBundles();
            ULogger.Instance?.LogInfo($"AssetBundle build output count: {bundleNamesResult.Length} -> {outputPath}");

            BuildMainfast(data, buildItems, outputPath);

            ULogger.Instance?.LogInfo("AssetBundle Build Finished");
        }

        /// <summary>
        /// 包名来源：优先使用配置里的稳定 BundleName，否则回退到资源路径。
        /// 这样工具复制到其他工程时不需要改包名规则。
        /// </summary>
        private static string GetBundleKey(AssetsLibraryItem item)
        {
            if (item == null)
            {
                return string.Empty;
            }

            return string.IsNullOrWhiteSpace(item.BundleName)
                ? item.AssetPath
                : item.BundleName.Trim();
        }

        /// <summary>
        /// 递归获取目录下所有资源文件路径（排除 .meta 和子目录本身）。
        /// </summary>
        public static string[] GetAllAssetsPathsInFolder(string folderPath)
        {
            List<string> paths = new();
            if (!AssetDatabase.IsValidFolder(folderPath))
            {
                return paths.ToArray();
            }

            string fullFolderPath = GetFullPathByAssetPath(folderPath);
            if (!Directory.Exists(fullFolderPath))
            {
                ULogger.Instance?.LogWarning($"AssetBundle folder path does not exist: {folderPath}, full path: {fullFolderPath}");
                return paths.ToArray();
            }

            string[] files = Directory.GetFiles(fullFolderPath, "*", SearchOption.AllDirectories);
            foreach (string file in files)
            {
                string assetPath = NormalizeAssetPath(file);
                if (!IsPackableAsset(assetPath))
                {
                    continue;
                }

                paths.Add(assetPath);
            }

            return paths.ToArray();
        }

        private static string GetFullPathByAssetPath(string assetPath)
        {
            string relativePath = assetPath.Replace("\\", "/");
            if (relativePath.StartsWith("Assets/", StringComparison.OrdinalIgnoreCase))
            {
                relativePath = relativePath.Substring("Assets/".Length);
            }
            else if (relativePath.Equals("Assets", StringComparison.OrdinalIgnoreCase))
            {
                relativePath = string.Empty;
            }

            return Path.GetFullPath(Path.Combine(Application.dataPath, relativePath));
        }

        private static string NormalizeAssetPath(string fullPath)
        {
            string assetPath = fullPath.Replace("\\", "/");
            int assetsIndex = assetPath.IndexOf("Assets/", StringComparison.OrdinalIgnoreCase);
            return assetsIndex >= 0 ? assetPath.Substring(assetsIndex) : assetPath;
        }

        private static bool IsPackableAsset(string assetPath)
        {
            if (assetPath.EndsWith(".meta", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            if (assetPath.EndsWith(".cs", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            if (AssetDatabase.IsValidFolder(assetPath))
            {
                return false;
            }

            return AssetDatabase.LoadMainAssetAtPath(assetPath) != null;
        }

        public static void BuildMainfast(AssetsLibraryData data)
        {
            BuildMainfast(data, data.Items, AssetsLibraryConfig.ResolveOutputPath(data.OutputPath));
        }

        private static void BuildMainfast(AssetsLibraryData data, List<AssetsLibraryItem> items, string outputPath)
        {
            BundleMainfest mainfest = new();

            foreach (AssetsLibraryItem item in items)
            {
                string bundleKey = GetBundleKey(item);
                mainfest.Bundles.Add(new BundleMainfestEntry
                {
                    BundleName = AssetsLibraryUtility.GetBundleNameWithOutMD5(bundleKey),
                    FullBundleName = $"{AssetsLibraryUtility.GetBundleName(bundleKey)}.ab",
                    Priority = item.Priority.ToString(),
                    AssetPath = item.AssetPath, // 可能不需要
                });
            }

            Directory.CreateDirectory(outputPath);
            var json = JsonUtility.ToJson(mainfest, true);
            var mainfestPath = Path.Combine(outputPath, "AssetsMainfest.json");

            File.WriteAllText(mainfestPath, json);

            ULogger.Instance?.LogInfo($"Mainfest saved path: {mainfestPath}");
        }

        public static void CopyDirectory(string sourceDir, string destDir)
        {
            Directory.CreateDirectory(destDir);

            foreach (string file in Directory.GetFiles(sourceDir))
            {
                string destFile = Path.Combine(destDir, Path.GetFileName(file));
                File.Copy(file, destFile, true);
            }

            foreach (string subDir in Directory.GetDirectories(sourceDir))
            {
                string desSubFile = Path.Combine(destDir, Path.GetFileName(subDir));
                CopyDirectory(subDir, desSubFile);
            }
        }
    }
}

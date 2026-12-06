using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace APLFramework.Common.ZEditor
{

    public enum BundlePriority
    {
        NormalLevel,  // 常规：进入相关场景/模块时加载
        SetUpLevel,   // 预加载：应用启动时就载入
        LowLevel,      // 懒加载：实际用到时才加载
    }

    [Serializable]
    public class AssetsLibraryItem
    {
        public string AssetPath;
        public bool IsFolder;
        // 可选：稳定的 AssetBundle 名。填写后不再依赖资源路径生成包名。
        public string BundleName;
        public BundlePriority Priority = BundlePriority.NormalLevel;
    }

    [Serializable]
    public class BundleMainfestEntry
    {
        public string BundleName;
        public string FullBundleName;
        public string Priority;
        public string AssetPath;
    }

    public class BundleMainfest
    {
        public List<BundleMainfestEntry> Bundles = new();
    }

    [Serializable]
    public class AssetsLibraryData
    {
        public string OutputPath = "AssetsBundles";
        public List<AssetsLibraryItem> Items = new();
    }

    public static class AssetsLibraryConfig
    {
        private const string DefaultOutputPath = "AssetsBundles";

        private static string ConfigPath =>
            "Assets/Editor/AssetBundleEditor/AssetsLibraryConfig.json";

        /// <summary>工程根目录（Assets 的上一级）。</summary>
        public static string ProjectRoot =>
            Directory.GetParent(Application.dataPath)?.FullName ?? Application.dataPath;

        public static AssetsLibraryData Load()
        {
            if (!File.Exists(ConfigPath))
            {
                return new AssetsLibraryData();
            }

            string json = File.ReadAllText(ConfigPath);
            AssetsLibraryData data = JsonUtility.FromJson<AssetsLibraryData>(json);
            if (data == null)
            {
                return new AssetsLibraryData();
            }

            if (string.IsNullOrWhiteSpace(data.OutputPath))
            {
                data.OutputPath = DefaultOutputPath;
            }

            return data;
        }

        public static void Save(AssetsLibraryData data)
        {
            string json = JsonUtility.ToJson(data, true);
            File.WriteAllText(ConfigPath, json);
            AssetDatabase.Refresh();
        }

        /// <summary>
        /// 将输出路径解析为绝对路径：
        /// - 绝对路径原样返回；
        /// - 相对路径按工程根目录解析，默认 AssetsBundles。
        /// </summary>
        public static string ResolveOutputPath(string outputPath)
        {
            string path = string.IsNullOrWhiteSpace(outputPath) ? DefaultOutputPath : outputPath.Trim();
            path = path.Replace('\\', '/');

            if (Path.IsPathRooted(path))
            {
                return Path.GetFullPath(path);
            }

            return Path.GetFullPath(Path.Combine(ProjectRoot, path));
        }

        /// <summary>把绝对路径转成便于显示的工程相对路径。</summary>
        public static string ToProjectRelativePath(string fullPath)
        {
            if (string.IsNullOrWhiteSpace(fullPath))
            {
                return string.Empty;
            }

            string root = ProjectRoot.Replace('\\', '/').TrimEnd('/');
            string normalized = Path.GetFullPath(fullPath).Replace('\\', '/').TrimEnd('/');
            if (normalized.StartsWith(root + "/", StringComparison.OrdinalIgnoreCase))
            {
                return normalized.Substring(root.Length + 1);
            }

            return normalized;
        }
    }
}

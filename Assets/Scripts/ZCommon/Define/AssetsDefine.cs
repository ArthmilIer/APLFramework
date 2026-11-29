using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace APLFramework.Common.Define
{
    public enum AssetsLoadMode
    {
        LocalAssets,    //编辑器资源
        AssetBundle     //ab资源
    }

    public enum BundleLoadPriority
    {
        NormalLevel,
        SetUpLevel,
        LowLevel,
    }

    [System.Serializable]
    public class BundleManifestEntry
    {
        public string BundleName;
        public string FullBundleName;
        public string Priority;
        public string AssetPath;
    }

    [System.Serializable]
    public class BundleManifestData
    {
        public List<BundleManifestEntry> Bundles = new();
    }
}


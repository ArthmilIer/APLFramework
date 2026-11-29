using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace APLFramework.Common.Define
{
    public static class CommonDefine
    {
        public const bool LOGONCONSOLE = true;

        #region Name

        public static readonly string MainfestName = "AssetBundleManifest";

        #endregion

        #region Path

        public static readonly string EditorLoaclAssetsPath = "Assets/Arts";    //本地资源guid加载路径
        public static readonly string EditorLoaclPrefabPath = "Assets/Arts/Bundle/";    //本地预制体路径
        public static readonly string AssetBundlePath = "AssetsBundles"; //ab资源存储路径 路径为 Assets/AssetsBundles/
        public static readonly string AssetBundleKey = "Assets/Arts/Bundle/Prefabs";  //ab存储键
        public static readonly string ProtoByteAssetPath = "Assets/Arts/Bundle/ProtoBytes"; //本地配置路径

        #endregion

    }
    #region Enum

    public class EnumSettings
    {
        public enum UILayerSetting
        {
            BaseUI,
            SecondUI,
            MainUI,
            MainGameUI,
            TipsUI,
            BannerUI,
        }

        public enum LogLevel
        {
            Error = 0,
            Warning = 1,
            Info = 2,
        }

        public enum BaseColor
        {
            Red = 0,
            Yellow = 1,
            Green = 2,
            Blue = 3,
            White = 9999
        }

        /// <summary>
        /// 占用表
        /// 玩家操作相关 0-99
        /// </summary>
        public enum UEventType
        {
            PlayerUp = 0,
            PlayerDown = 1,
            PlayerLeft = 2,
            PlayerRight = 3,
            PlayerMove = 10,
        }

    }

    #endregion
}

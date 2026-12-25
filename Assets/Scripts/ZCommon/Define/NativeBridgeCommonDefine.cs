namespace APLFramework.Common.Define
{
    /// <summary>
    /// 框架层原生双工通信可选常量（仅包含跨项目通用的默认桥接标识与底座方法名，不含具体游戏业务）。
    /// 具体项目的白名单注册与业务常量请定义在业务层。
    /// </summary>
    public static class NativeBridgeCommonDefine
    {
        #region Android Bridge Identity

        public const string AndroidBridgeClass = "com.apl.plugin.NativeBridge";
        public const string AndroidReceiverGameObject = "AndroidBridgeReceiver";
        public const string AndroidReceiverMethod = "OnAndroidMessage";

        #endregion

        #region Optional Base Module: Bugly

        public const string MethodSetBuglyPrivacyConsent = "setBuglyPrivacyConsent";
        public const string MethodIsBuglyReporting = "isBuglyReporting";
        public const string EventBuglyConsentApplied = "BuglyConsentApplied";

        #endregion
    }
}

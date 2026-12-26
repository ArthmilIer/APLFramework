using System;
using APLFramework.Common.Event;
using APLFramework.Common.Helper;
using APLFramework.Common.Utils;
#if UNITASK_2_0_OR_NEWER
using Cysharp.Threading.Tasks;
#endif
using UnityEngine;

namespace APLFramework.Common.Manager
{
    /// <summary>
    /// 框架初始化入口，失败后可重新调用 InitializeAsync。
    /// </summary>
    public class ScriptInitManager : MonoSingleton<ScriptInitManager>
    {
        #region Variable

#if UNITASK_2_0_OR_NEWER
        private static bool runtimeInitializing;
        private static SharedTask initializationOperation;
#endif

        public static bool IsInitialized { get; private set; }

        #endregion

        #region Lifecycle

        private void Awake()
        {
            OnScriptsInit();
            OnUpdateInit();
        }

        #endregion

        #region Private Function

#if UNITASK_2_0_OR_NEWER
        private async UniTaskVoid RunCommonManagerInitAsync(SharedTask operation)
        {
            try
            {
                await OnCommonManagerInit();
                IsInitialized = true;
                initializationOperation = null;
                runtimeInitializing = false;
                operation.SetResult();
            }
            catch (Exception error)
            {
                initializationOperation = null;
                runtimeInitializing = false;
                // 配置失败时资源可能已经初始化完成，统一回滚，保证下一次调用能重新读取。
                AssetsManager.Instance.ResetInitialization();
                operation.SetException(error);
            }
        }

        private async UniTask OnCommonManagerInit()
        {
            if (UpdateManager.Instance == null)
            {
                gameObject.AddMissingComponent<UpdateManager>();
            }

            //Android通信
            var helper = AndroidCallHelper.Instance;
            helper.Intialized();

            // 资源或配置失败后保留已有事件驱动，重试不会重复初始化事件系统。
            if (!UniEvent.IsInitialized)
            {
                UniEvent.Initialize();
            }

            await AssetsManager.Instance.InitAsync();
            ConfigManager.Instance.Init();
        }
#endif

        #endregion

        #region Public Function

        public void OnScriptsInit()
        {
#if UNITASK_2_0_OR_NEWER
            InitializeAsync().Forget();
#else
            // 不依赖 UniTask 的基础服务仍可启动；资源和配置初始化需要安装 UniTask。
            if (UpdateManager.Instance == null)
            {
                gameObject.AddMissingComponent<UpdateManager>();
            }
            AndroidCallHelper.Instance.Intialized();
            if (!UniEvent.IsInitialized)
            {
                UniEvent.Initialize();
            }
            Debug.LogWarning("[APLFramework] 未安装 UniTask，已跳过资源和配置的异步初始化。");
#endif
        }

#if UNITASK_2_0_OR_NEWER
        public UniTask InitializeAsync()
        {
            if (IsInitialized)
            {
                return UniTask.CompletedTask;
            }

            initializationOperation ??= new SharedTask();
            SharedTask operation = initializationOperation;
            if (!runtimeInitializing)
            {
                runtimeInitializing = true;
                RunCommonManagerInitAsync(operation).Forget();
            }

            return operation.WaitAsync();
        }
#endif

        public void OnUpdateInit()
        {
        }

        #endregion
    }
}

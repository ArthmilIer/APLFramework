using System;
using System.Collections.Generic;
using APLFramework.Common.Utils;

namespace APLFramework.Common.Helper
{
    public abstract class BaseHelper<T> : Singleton<T>, IDisposable where T : BaseHelper<T>
    {
        private readonly Dictionary<string, Action<string>> callBacks = new(StringComparer.Ordinal);
        private readonly Dictionary<string, string> whiteList = new(StringComparer.Ordinal);

        public bool IsIntialized { get; private set; }
        public bool HasWhiteList => whiteList.Count > 0;
        public int WhiteListCount => whiteList.Count;

        public void Intialized()
        {
            if (IsIntialized)
                return;
            OnInit();
            IsIntialized = true;
        }

        protected abstract void OnInit();

        /// <summary>
        /// 注册同名直通白名单方法（methodName 直接作为底层方法名透传）。
        /// </summary>
        public void RegisterMethod(string methodName)
        {
            RegisterMethod(methodName, methodName);
        }

        /// <summary>
        /// 注册映射型白名单方法（methodKey -> nativeMethod）。
        /// </summary>
        public void RegisterMethod(string methodKey, string nativeMethod)
        {
            if (string.IsNullOrEmpty(methodKey) || string.IsNullOrEmpty(nativeMethod))
            {
                ULogger.Instance?.LogWarning($"[{GetType().Name}] RegisterMethod ignored empty key or nativeMethod.");
                return;
            }

            whiteList[methodKey] = nativeMethod;
        }

        /// <summary>
        /// 批量注册同名直通白名单方法。
        /// </summary>
        public void RegisterMethods(IEnumerable<string> methodNames)
        {
            if (methodNames == null)
            {
                return;
            }

            foreach (var methodName in methodNames)
            {
                RegisterMethod(methodName);
            }
        }

        /// <summary>
        /// 批量注册映射型白名单方法。
        /// </summary>
        public void RegisterMethods(IReadOnlyDictionary<string, string> methods)
        {
            if (methods == null)
            {
                return;
            }

            foreach (var pair in methods)
            {
                RegisterMethod(pair.Key, pair.Value);
            }
        }

        public bool UnregisterMethod(string methodKey)
        {
            return !string.IsNullOrEmpty(methodKey) && whiteList.Remove(methodKey);
        }

        public void ClearWhiteList()
        {
            whiteList.Clear();
        }

        public bool IsMethodRegistered(string methodKey)
        {
            return !string.IsNullOrEmpty(methodKey) && whiteList.ContainsKey(methodKey);
        }

        /// <summary>
        /// 校验并解析底层目标方法名：
        /// - 已注册白名单：严格按表校验并解析目标名，未命中直接抛错拦截；
        /// - 未注册白名单：默认 ULogger 告警并直接透传 methodName；若定义了 APL_STRICT_NATIVE_WHITELIST 宏则强制拦截。
        /// </summary>
        protected string ResolveTargetMethod(string methodName)
        {
            if (whiteList.Count == 0)
            {
#if APL_STRICT_NATIVE_WHITELIST
                ULogger.Instance?.LogError($"[{GetType().Name}] APL_STRICT_NATIVE_WHITELIST enabled, but whitelist is empty. Blocked call: {methodName}");
                throw new InvalidOperationException($"[{GetType().Name}] Strict whitelist enabled, call blocked: {methodName}");
#else
                ULogger.Instance?.LogWarning($"[{GetType().Name}] WhiteList not registered; bypassing check and calling '{methodName}' directly.");
                return methodName;
#endif
            }

            if (!whiteList.TryGetValue(methodName, out var targetMethod) || string.IsNullOrEmpty(targetMethod))
            {
                ULogger.Instance?.LogError($"[{GetType().Name}] Method '{methodName}' is not registered in whitelist.");
                throw new ArgumentException($"[{GetType().Name}] Method '{methodName}' is not registered in whitelist.", nameof(methodName));
            }

            return targetMethod;
        }

        public void Call(string methodName, params object[] args)
        {
            ValidateCallPreconditions(methodName);
            var callArgs = args ?? Array.Empty<object>();
            ExcuteCall(methodName, callArgs);
        }

        public TResult Call<TResult>(string methodName, params object[] args)
        {
            ValidateCallPreconditions(methodName);
            var callArgs = args ?? Array.Empty<object>();
            return ExcuteCall<TResult>(methodName, callArgs);
        }

        private void ValidateCallPreconditions(string methodName)
        {
            if (!IsIntialized)
            {
                ULogger.Instance?.LogError($"[BaseHelper]: {GetType().Name} is not intialized");
                throw new InvalidOperationException($"[BaseHelper]: {GetType().Name} is not intialized");
            }

            if (string.IsNullOrEmpty(methodName))
            {
                ULogger.Instance?.LogError($"[BaseHelper]: {GetType().Name} methodName is null or empty");
                throw new ArgumentException($"[BaseHelper]: {GetType().Name} methodName is null or empty", nameof(methodName));
            }
        }

        protected abstract void ExcuteCall(string methodName, object[] args);

        protected abstract TResult ExcuteCall<TResult>(string methodName, object[] args);

        public void RegisterCallBack(string eventName, Action<string> handler)
        {
            if (string.IsNullOrEmpty(eventName))
            {
                ULogger.Instance?.LogWarning($"[BaseHelper]: RegisterCallBack {GetType().Name} eventName is null or empty");
                return;
            }

            if (handler == null)
            {
                ULogger.Instance?.LogWarning($"[BaseHelper]: RegisterCallBack {GetType().Name} {eventName} handler is null");
                return;
            }

            if (callBacks.TryGetValue(eventName, out var exsiting))
            {
                callBacks[eventName] = exsiting + handler;
            }
            else
            {
                callBacks[eventName] = handler;
            }
        }

        public void UnRegisterCallBack(string eventName, Action<string> handler, bool clearAll = false)
        {
            if (string.IsNullOrEmpty(eventName))
            {
                ULogger.Instance?.LogWarning($"[BaseHelper]: UnRegisterCallBack {GetType().Name} eventName is null or empty");
                return;
            }

            if (handler == null && !clearAll)
            {
                ULogger.Instance?.LogWarning($"[BaseHelper]: UnRegisterCallBack {GetType().Name} {eventName} handler is null");
                return;
            }

            if (!callBacks.TryGetValue(eventName, out var exsiting))
            {
                ULogger.Instance?.LogWarning($"[BaseHelper]: UnRegisterCallBack {GetType().Name} dosen't has {eventName}");
                return;
            }

            if (handler == null && clearAll)
            {
                callBacks.Remove(eventName);
                ULogger.Instance?.LogWarning($"[BaseHelper]: UnRegisterCallBack remove {eventName} all function");
                return;
            }

            exsiting -= handler;

            if (exsiting == null)
            {
                callBacks.Remove(eventName);
            }
            else
            {
                callBacks[eventName] = exsiting;
            }
        }

        protected void DispatchCallBack(string eventName, string payload)
        {
            if (string.IsNullOrEmpty(eventName))
            {
                ULogger.Instance?.LogWarning($"[BaseHelper]: DispatchCallBack {GetType().Name} eventName is null or empty");
                return;
            }

            if (!callBacks.TryGetValue(eventName, out var handler))
            {
                ULogger.Instance?.LogWarning($"[BaseHelper]: DispatchCallBack {GetType().Name} dosen't has {eventName}");
                return;
            }

            handler?.Invoke(payload);
        }

        protected virtual void OnDispose() { }

        public void Dispose()
        {
            OnDispose();
            callBacks.Clear();
            whiteList.Clear();
            IsIntialized = false;
            Release();
        }
    }
}

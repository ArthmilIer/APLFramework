using System;
using System.Collections.Generic;
using APLFramework.Common.Define;
using APLFramework.Common.Utils;
using UnityEngine;

namespace APLFramework.Common.Helper
{
    public class AndroidCallHelper : BaseHelper<AndroidCallHelper>
    {
        private AndroidJavaClass unityPlayer;
        private AndroidJavaClass bridgePlayer;
        private AndroidJavaObject currentActivity;

        private readonly Dictionary<string, AndroidJavaProxy> proxies = new(StringComparer.Ordinal);

        public string BridgeClassName { get; set; } = NativeBridgeCommonDefine.AndroidBridgeClass;
        public string ReceiverGameObjectName { get; set; } = NativeBridgeCommonDefine.AndroidReceiverGameObject;

        protected override void OnInit()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            unityPlayer = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
            currentActivity = unityPlayer.GetStatic<AndroidJavaObject>("currentActivity");
            bridgePlayer = new AndroidJavaClass(BridgeClassName);
            EnsureReceiver();
#else
            ULogger.Instance?.LogWarning("[AndroidCallHelper] OnInit skipped JNI setup (not Android runtime).");
#endif
        }

        protected override void ExcuteCall(string methodName, object[] args)
        {
            string javaMethod = ResolveTargetMethod(methodName);

#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                bridgePlayer.CallStatic(javaMethod, args);
            }
            catch (Exception e)
            {
                ULogger.Instance?.LogError($"[AndroidCallHelper] Call '{methodName}' -> '{javaMethod}' failed: {e}");
                throw;
            }
#else
            ULogger.Instance?.LogWarning($"[AndroidCallHelper] ExcuteCall '{methodName}' -> '{javaMethod}' skipped (not Android runtime).");
#endif
        }

        protected override TResult ExcuteCall<TResult>(string methodName, object[] args)
        {
            string javaMethod = ResolveTargetMethod(methodName);

#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                return bridgePlayer.CallStatic<TResult>(javaMethod, args);
            }
            catch (Exception e)
            {
                ULogger.Instance?.LogError($"[AndroidCallHelper] Call<{typeof(TResult).Name}> '{methodName}' -> '{javaMethod}' failed: {e}");
                throw;
            }
#else
            ULogger.Instance?.LogWarning($"[AndroidCallHelper] ExcuteCall<{typeof(TResult).Name}> '{methodName}' -> '{javaMethod}' skipped (not Android runtime).");
            return default;
#endif
        }

        public void OnNativeMessage(string json)
        {
            if (string.IsNullOrEmpty(json))
            {
                return;
            }

            var envelope = JsonUtility.FromJson<MessageEnvelope>(json);

            if (envelope == null || string.IsNullOrEmpty(envelope.eventName))
            {
                return;
            }

            DispatchNativeEvent(envelope.eventName, envelope.payload);
        }

        public void DispatchNativeEvent(string eventName, string payload)
        {
            DispatchCallBack(eventName, payload);
        }

        private void EnsureReceiver()
        {
            if (AndroidCallbackReceiver.Instance != null)
            {
                if (AndroidCallbackReceiver.Instance.gameObject.name != ReceiverGameObjectName)
                {
                    AndroidCallbackReceiver.Instance.gameObject.name = ReceiverGameObjectName;
                }
                return;
            }

            var go = new GameObject(ReceiverGameObjectName);
            go.AddMissingComponent<AndroidCallbackReceiver>();
        }

        protected override void OnDispose()
        {
            proxies.Clear();
#if UNITY_ANDROID && !UNITY_EDITOR
            currentActivity?.Dispose();
            currentActivity = null;
            bridgePlayer?.Dispose();
            bridgePlayer = null;
            unityPlayer?.Dispose();
            unityPlayer = null;
#endif
        }
    }

    [Serializable]
    public class MessageEnvelope
    {
        public string eventName;
        public string payload;
    }
}

using APLFramework.Common.Utils;
using UnityEngine;

namespace APLFramework.Common.Helper
{
    public class AndroidCallbackReceiver : MonoSingleton<AndroidCallbackReceiver>
    {
        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            DontDestroyOnLoad(gameObject);
        }

        public void OnAndroidMessage(string json)
        {
            AndroidCallHelper.Instance?.OnNativeMessage(json);
        }
    }
}

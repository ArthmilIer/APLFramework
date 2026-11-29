using UnityEngine;
using Object = UnityEngine.Object;

namespace APLFramework.Common.Utils
{
    public abstract class MonoSingleton<T> : MonoBehaviour where T : MonoBehaviour
    {
        public bool global;
        private static T instance;
        public static T Instance
        {
            get
            {
                if (instance == null)
                    instance = (T)FindFirstObjectByType<T>();
                return instance;
            }
        }

        void Awake()
        {
            if (global)
            {
                // 保证单例唯一性，如果场景里有其他挂载的，销毁掉
                if (instance != null && instance != this.gameObject.GetComponent<T>())
                {
                    Destroy(this.gameObject);
                    return;
                }
                DontDestroyOnLoad(this.gameObject);
                instance = this.gameObject.GetComponent<T>();
            }
            this.OnStart();
        }

        protected virtual void OnStart()
        {

        }
    }
}

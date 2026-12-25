using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace APLFramework.Common.Utils
{
    public abstract class Singleton<T> where T : Singleton<T>
    {
        private static T instance;
        
        public static T Instance
        {
            get
            {
                if (instance == null)
                {
                    instance = (T)Activator.CreateInstance(typeof(T), true); // true 允许非 public 构造
                }
                return instance;
            }
        }

        // 释放静态引用，供 IDisposable 调用
        public static void Release()
        {
            instance = null;
        }

        protected Singleton() { }
    }
}

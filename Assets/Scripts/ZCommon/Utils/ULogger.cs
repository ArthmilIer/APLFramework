using APLFramework.Common.Define;
using UnityEngine;
using static APLFramework.Common.Define.CommonDefine;
using static APLFramework.Common.Define.EnumSettings;

namespace APLFramework.Common.Utils
{
    public class ULogger
    {
        #region Variable

        private static ULogger _instance;

        public static ULogger Instance
        {
            get
            {
                if (!LOGONCONSOLE)
                {
                    return null;
                }

                return _instance ??= new ULogger();
            }
        }

        #endregion

        #region Private Function

        private ULogger()
        {
            _instance = this;
        }

        private string OnSetLogColor(BaseColor logLevel = BaseColor.Green)
        {
            return logLevel switch
            {
                BaseColor.Red => "red",
                BaseColor.Yellow => "yellow",
                BaseColor.Green => "green",
                BaseColor.Blue => "blue",
                _ => "white",
            };
        }

        private void Log(object message, BaseColor logLevel = BaseColor.Green)
        {
            if (message == null)
            {
                Debug.LogError("message is null");
                return;
            }

            string color = OnSetLogColor(logLevel);
            string content = $"<color={color}>{message}</color>";
            try
            {
                switch (logLevel)
                {
                    case BaseColor.Red:
                        Debug.LogError(content);
                        break;
                    case BaseColor.Yellow:
                        Debug.LogWarning(content);
                        break;
                    default:
                        Debug.Log(content);
                        break;
                }
            }
            catch (System.Exception exception)
            {
                Debug.LogError($"Log has error, message: {exception.Message}");
            }
        }

        #endregion

        #region Public Function

        public void LogInfo(string message)
        {
            Log(message, BaseColor.Green);
        }

        public void LogInfo(object message)
        {
            Log(message, BaseColor.Green);
        }

        public void LogWarning(string message)
        {
            Log(message, BaseColor.Yellow);
        }

        public void LogWarning(object message)
        {
            Log(message, BaseColor.Yellow);
        }

        public void LogError(string message)
        {
            Log(message, BaseColor.Red);
        }

        public void LogError(object message)
        {
            Log(message, BaseColor.Red);
        }

        #endregion
    }
}

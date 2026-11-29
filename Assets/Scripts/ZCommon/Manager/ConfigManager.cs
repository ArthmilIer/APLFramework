using System;
using System.Collections.Generic;
using System.Reflection;
using APLFramework.Common.Assets;
using APLFramework.Common.Define;
using APLFramework.Common.Utils;
using Google.Protobuf;
using Google.Protobuf.Reflection;
using UnityEngine;

namespace APLFramework.Common.Manager
{
    public class ConfigManager : Singleton<ConfigManager>
    {
        #region Variable

        private static readonly Dictionary<Type, IMessage> _configs = new();

        #endregion

        #region Private Function

        private static IEnumerable<(Type, TextAsset)> GetAllConfigTypesByBytesPath(string resourcesPath)
        {
            // 加载该路径下所有 bytes（TextAsset）。
            TextAsset[] assets = AssetsLoader.LoadAll<TextAsset>(resourcesPath);

            foreach (TextAsset asset in assets)
            {
                if (asset == null)
                {
                    continue;
                }

                // Building.bytes -> BuildingConfig。
                string typeName = $"{asset.name}Config";
                Type type = FindConfigType(typeName);
                if (type != null)
                {
                    yield return (type, asset);
                }
                else
                {
                    ULogger.Instance?.LogWarning($"找不到配置类型: {typeName}");
                }
            }
        }

        private static Type FindConfigType(string typeName)
        {
            foreach (Assembly asm in AppDomain.CurrentDomain.GetAssemblies())
            {
                if (asm.FullName.StartsWith("System"))
                {
                    continue;
                }

                if (asm.FullName.StartsWith("Unity"))
                {
                    continue;
                }

                Type type = asm.GetType(typeName);
                if (type != null && typeof(IMessage).IsAssignableFrom(type))
                {
                    return type;
                }
            }

            return null;
        }

        /// <summary>
        /// 只写入临时字典；解析或 BuildIndex 失败时不会污染已发布配置。
        /// </summary>
        private static void LoadInto(Dictionary<Type, IMessage> target, Type type, TextAsset asset)
        {
            if (target.ContainsKey(type) || asset == null)
            {
                return;
            }

            PropertyInfo parserProperty = type.GetProperty(
                "Parser",
                BindingFlags.Public | BindingFlags.Static);
            if (parserProperty == null)
            {
                return;
            }

            if (parserProperty.GetValue(null) is not MessageParser parser)
            {
                return;
            }

            IMessage message = parser.ParseFrom(asset.bytes);
            MethodInfo buildIndexMethod = type.GetMethod("BuildIndex");
            buildIndexMethod?.Invoke(message, null);
            target[type] = message;

            ULogger.Instance?.LogInfo($"[Config] Loaded {type.Name}");
        }

        #endregion

        #region Public Function

        public void Init()
        {
            Dictionary<Type, IMessage> parsed = new();
            foreach ((Type type, TextAsset asset) in GetAllConfigTypesByBytesPath(CommonDefine.ProtoByteAssetPath))
            {
                LoadInto(parsed, type, asset);
            }

            // 全部表解析成功后再统一发布，避免失败时暴露半套配置。
            _configs.Clear();
            foreach (KeyValuePair<Type, IMessage> pair in parsed)
            {
                _configs[pair.Key] = pair.Value;
            }
        }

        public static T Get<T>() where T : class, IMessage
        {
            return _configs.TryGetValue(typeof(T), out IMessage config) ? (T)config : null;
        }

        #endregion
    }
}

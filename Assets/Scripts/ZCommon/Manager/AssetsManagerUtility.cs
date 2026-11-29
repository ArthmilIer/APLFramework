using APLFramework.Common.Define;
using APLFramework.Common.Utils;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Cysharp.Threading.Tasks;
using System.IO;
using System;
using System.Security.Cryptography;
using System.Text;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace APLFramework.Common.Manager
{
    public partial class AssetsManager
    {
        #region private

        #region Utility

        /// <summary>
        /// 复制 Editor 侧的 bundle 命名逻辑，运行时不依赖 Editor 命名空间
        /// 规则: lowercase(fileName) + "_" + md5(assetPath)[0:8] + ".ab"
        /// </summary>
        private static string ComputeFullBundleName(string assetPath)
        {
            string name = Path.GetFileNameWithoutExtension(assetPath).ToLower();
            string md5 = ComputeMD5(assetPath).Substring(0, 8);
            return $"{name}_{md5}.ab";
        }

        private static string ComputeMD5(string text)
        {
            using var md5 = MD5.Create();
            byte[] bytes = Encoding.UTF8.GetBytes(text);
            byte[] hash = md5.ComputeHash(bytes);
            StringBuilder sb = new();
            foreach (byte b in hash)
            {
                sb.Append(b.ToString("x2"));
            }
            return sb.ToString();
        }

        #endregion

        #endregion
    }
}

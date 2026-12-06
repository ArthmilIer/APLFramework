using System.IO;
using System.Security.Cryptography;
using System.Text;
using APLFramework.Common.Utils;

namespace APLFramework.Common.ZEditor
{
    public static class AssetsLibraryUtility
    {
        public static string NormalizeBundleName(string path)
        {
            string name = Path.GetFileNameWithoutExtension(path);
            return name.ToLower();
        }

        public static string GetMD5(string text)
        {
            using var md5 = MD5.Create();

            byte[] bytes = Encoding.UTF8.GetBytes(text);
            byte[] hash = md5.ComputeHash(bytes);

            StringBuilder sb = new();

            foreach (byte b in hash)
                sb.Append(b.ToString("x2"));

            return sb.ToString();
        }

        public static string GetBundleName(string assetPath)
        {
            if (assetPath.IsNullOrEmpty())
                return "";
            string name = GetBundleNameWithOutMD5(assetPath);

            string md5 = GetMD5(assetPath).Substring(0, 8);

            return $"{name}_{md5}";
        }

        public static string GetBundleNameWithOutMD5(string assetPath)
        {
            if (assetPath.IsNullOrEmpty())
                return "";
            string name = NormalizeBundleName(assetPath);
            return name;
        }
    }
}

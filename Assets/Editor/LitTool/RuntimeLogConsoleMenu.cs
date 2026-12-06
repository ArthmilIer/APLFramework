using APLFramework.Common.DebugTools;
using UnityEditor;

namespace AIAgent.EditorTools
{
    internal static class RuntimeLogConsoleMenu
    {
        #region Private Function

        private const string Path = "Tools/打开运行时日志控制台";

        [MenuItem(Path, true)]
        private static bool Available() => EditorApplication.isPlaying;

        [MenuItem(Path)]
        private static void Open()
        {
            if (Available()) { RuntimeLogConsole.Open(); }
        }

        #endregion
    }
}

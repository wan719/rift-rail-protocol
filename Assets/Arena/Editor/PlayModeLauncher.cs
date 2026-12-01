using UnityEditor;

namespace RiftRail.EditorTools
{
    /// <summary>命令行演示/截图用：进入 Play 模式（配合 -autostart -startat）。</summary>
    public static class PlayModeLauncher
    {
        public static void Play() => EditorApplication.EnterPlaymode();
    }
}

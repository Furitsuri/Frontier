using Frontier.DebugTools.DebugMenu;

#if UNITY_EDITOR

namespace Frontier.DebugTools.General
{
    /// <summary>
    /// デバッグメニューの、全般(GENERAL)カテゴリのページです
    /// </summary>
    public static class GeneralDebugMenuPages
    {
        // 画面表示の切り替え
        public static readonly DebugMenuPage DISPLAY = new DebugMenuPage( DebugMenuCategory.GENERAL, "DISPLAY" );
    }
}

#endif // UNITY_EDITOR

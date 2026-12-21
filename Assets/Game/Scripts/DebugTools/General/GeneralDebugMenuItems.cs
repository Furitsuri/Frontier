using Frontier.DebugTools.DebugMenu;
using Zenject;

#if UNITY_EDITOR

namespace Frontier.DebugTools.General
{
    /// <summary>
    /// 特定の機能に属さない、デバッグ機能自体の設定等の項目をデバッグメニューへ登録します
    /// </summary>
    public class GeneralDebugMenuItems
    {
        [Inject] private DebugMenuItemRegistry _registry    = null;
        [Inject] private DebugSettings _settings            = null;

        /// <summary>
        /// 項目を登録します
        /// </summary>
        public void Register()
        {
            _registry.UnregisterAll( this );    // 再初期化された場合に二重登録しないよう、一度解除する

            _registry.Register( this, new DebugToggleItem( GeneralDebugMenuPages.DISPLAY, "DEBUG KEY GUIDE", () => _settings.ShowDebugKeyGuide, v => _settings.ShowDebugKeyGuide = v ) );
        }
    }
}

#endif // UNITY_EDITOR

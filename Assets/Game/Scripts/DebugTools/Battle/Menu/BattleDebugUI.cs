using Frontier.DebugTools.DebugMenu;
using UnityEngine;

#if UNITY_EDITOR

namespace Frontier.DebugTools.Battle
{
    /// <summary>
    /// 戦闘デバッグのUIの各表示への参照をまとめたものです。
    /// メニューの一覧の表示はデバッグメニュー(F12)と同じ DebugMenuUI、注意書きのダイアログは確認ウィンドウと同じ ConfirmUI を使います
    /// </summary>
    public class BattleDebugUI : MonoBehaviour
    {
        [Header( "最初のメニュー(画面左上)" )]
        [SerializeField] private DebugMenuUI _menuView;

        [Header( "注意書きのダイアログ" )]
        [SerializeField] private ConfirmUI _noticeView;

        public DebugMenuUI MenuView     => _menuView;
        public ConfirmUI NoticeView     => _noticeView;
    }
}

#endif // UNITY_EDITOR

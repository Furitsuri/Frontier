using Frontier.DebugTools.DebugMenu;
using UnityEngine;

#if UNITY_EDITOR

namespace Frontier.DebugTools.Battle
{
    /// <summary>
    /// 戦闘デバッグのUIの各表示への参照をまとめたものです。
    /// メニュー・ファイル一覧の表示はデバッグメニュー(F12)と同じ DebugMenuUI、注意書き・確認のダイアログは確認ウィンドウと同じ ConfirmUI、
    /// ファイル名の入力はステージエディタと同じ StageEditorEditFileNameUI を使います
    /// </summary>
    public class BattleDebugUI : MonoBehaviour
    {
        [Header( "最初のメニュー・ファイルの一覧(画面左上)" )]
        [SerializeField] private DebugMenuUI _menuView;

        [Header( "注意書き・確認のダイアログ" )]
        [SerializeField] private ConfirmUI _noticeView;

        [Header( "ファイル名の入力" )]
        [SerializeField] private StageEditorEditFileNameUI _fileNameView;

        public DebugMenuUI MenuView                     => _menuView;
        public ConfirmUI NoticeView                     => _noticeView;
        public StageEditorEditFileNameUI FileNameView   => _fileNameView;
    }
}

#endif // UNITY_EDITOR

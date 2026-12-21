using Frontier.DebugTools.DebugMenu;
using Frontier.DebugTools.StageEditor;
using UnityEngine;

#if UNITY_EDITOR

namespace Frontier.DebugTools.Battle
{
    /// <summary>
    /// 戦闘デバッグのUIの各表示への参照をまとめたものです。
    /// メニュー・ファイル一覧の表示はデバッグメニュー(F12)と同じ DebugMenuUI、注意書き・確認のダイアログは確認ウィンドウと同じ ConfirmUI、
    /// ファイル名の入力・ステージ編集の表示はステージエディタと同じ StageEditorEditFileNameUI・StageEditorUI を使います
    /// </summary>
    public class BattleDebugUI : MonoBehaviour
    {
        [Header( "最初のメニュー・ファイルの一覧(画面左上)" )]
        [SerializeField] private DebugMenuUI _menuView;

        [Header( "注意書き・確認のダイアログ" )]
        [SerializeField] private ConfirmUI _noticeView;

        [Header( "ファイル名の入力" )]
        [SerializeField] private StageEditorEditFileNameUI _fileNameView;

        [Header( "ステージ編集の編集モード・パラメータ(ステージエディタの表示から、ファイル名・保存の確認を除いたもの)" )]
        [SerializeField] private StageEditorUI _stageEditView;

        public DebugMenuUI MenuView                     => _menuView;
        public ConfirmUI NoticeView                     => _noticeView;
        public StageEditorEditFileNameUI FileNameView   => _fileNameView;
        public StageEditorUI StageEditView              => _stageEditView;

        /// <summary>
        /// UI全体の描画の有無を切り替えます。各表示の表示状態・入力途中の内容は変わりません
        /// </summary>
        public void SetVisible( bool isVisible )
        {
            GetComponent<Canvas>().enabled = isVisible;
        }
    }
}

#endif // UNITY_EDITOR

using Frontier.StateMachine;
using System.Collections.Generic;

#if UNITY_EDITOR

namespace Frontier.DebugTools.Battle
{
    /// <summary>
    /// 戦闘デバッグの最初のメニューと、注意書きのダイアログの表示を担います。
    /// 表示物(BattleDebugUI)は戦闘デバッグの開始時にBattleScene側へ生成されるため、Init()で受け取ります
    /// </summary>
    public class BattleDebugMenuPresenter : PhasePresenterBase
    {
        private BattleDebugUI _view = null;

        // メニューの各項目の表示名(BattleDebugMenuItemの並び順)
        private static readonly string[] ItemNames =
        {
            "START BATTLE",
            "EDIT ALLIES",
            "EDIT ENEMIES",
            "EDIT STAGE",
            "LOAD FILE",
            "SAVE FILE",
        };

        public void Init( BattleDebugUI view )
        {
            _view = view;
            _view.MenuView.gameObject.SetActive( false );
            _view.NoticeView.gameObject.SetActive( false );
            _view.MenuView.SetRows( ItemNames );
        }

        /// <summary>
        /// メニューの表示・非表示を切り替えます
        /// </summary>
        public void SetActiveMenu( bool isActive )
        {
            _view.MenuView.gameObject.SetActive( isActive );
        }

        /// <summary>
        /// メニューの見出しに、読み込んでいるファイル名を表示します
        /// </summary>
        public void SetFileName( string fileName )
        {
            _view.MenuView.SetHeadline( $"BATTLE DEBUG : {fileName}" );
        }

        /// <summary>
        /// 選択中の項目と、選択できない項目の表示を反映します
        /// </summary>
        /// <param name="selectedItem">選択中の項目</param>
        /// <param name="disabledItems">選択できない項目(暗く表示する)</param>
        public void RefreshItems( BattleDebugMenuItem selectedItem, IReadOnlyList<bool> disabledItems )
        {
            _view.MenuView.SetRowColors( ( int ) selectedItem, disabledItems );
        }

        /// <summary>
        /// 注意書きのダイアログを表示します
        /// </summary>
        public void ShowNotice( string message )
        {
            _view.NoticeView.gameObject.SetActive( true );
            _view.NoticeView.SetActiveAlternativeText( false );    // 選択肢(YES/NO)は持たず、確認の入力で閉じる
            _view.NoticeView.SetMessageText( message );
        }

        public void HideNotice()
        {
            _view.NoticeView.gameObject.SetActive( false );
        }
    }
}

#endif // UNITY_EDITOR

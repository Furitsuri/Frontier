using Frontier.StateMachine;
using System;
using System.Collections.Generic;
using UnityEngine;

#if UNITY_EDITOR

namespace Frontier.DebugTools.Battle
{
    /// <summary>
    /// 戦闘デバッグの最初のメニュー、一覧(ファイル・新規配置する陣営)、注意書き・確認のダイアログ、ファイル名の入力の表示を担います。
    /// メニューと一覧は同じ表示(画面左上の一覧)を切り替えて使います。
    /// 表示物(BattleDebugUI)は戦闘デバッグの開始時にBattleScene側へ生成されるため、Init()で受け取ります
    /// </summary>
    public class BattleDebugMenuPresenter : PhasePresenterBase, INoticePresenter
    {
        // 一覧に一度に表示する行数。これを超える場合は、選択中の行が見えるよう表示する範囲をずらす
        private const int MaxVisibleRows = 6;

        // メニューの各項目の表示名(BattleDebugMenuItemの並び順)
        private static readonly string[] ItemNames =
        {
            "START BATTLE",
            "EDIT CHARACTERS",
            "EDIT STAGE",
            "LOAD FILE",
            "SAVE FILE",
        };

        private BattleDebugUI _view             = null;

        /// <summary>
        /// ステージ編集の表示
        /// </summary>
        public BattleDebugStageEditPresenter StageEdit { get; } = new BattleDebugStageEditPresenter();

        private int _listTopIndex               = 0;    // 一覧で、表示している範囲の先頭の行
        private readonly List<string> _visibleRows = new List<string>( MaxVisibleRows );

        public void Init( BattleDebugUI view )
        {
            _view = view;
            _view.MenuView.gameObject.SetActive( false );
            _view.NoticeView.gameObject.SetActive( false );
            _view.FileNameView.Init();
            StageEdit.Init( _view.StageEditView );
        }

        /// <summary>
        /// 戦闘デバッグのUI全体の描画の有無を切り替えます(各表示の表示状態は変わりません)
        /// </summary>
        public void SetVisible( bool isVisible )
        {
            _view.SetVisible( isVisible );
        }

        public void HideMenu()
        {
            _view.MenuView.gameObject.SetActive( false );
        }

        /// <summary>
        /// メニュー・一覧が操作対象でなくなった際に、選択中の行の表示を控えめにします(ShowCommandMenu・ShowListで元に戻ります)
        /// </summary>
        public void DeactivateMenuSelectMarker()
        {
            _view.MenuView.DeactivateSelectMarker();
        }

        /// <summary>
        /// 最初のメニューを表示します
        /// </summary>
        /// <param name="fileName">読み込んでいるファイル名(見出しに表示する)</param>
        /// <param name="hasUnsavedChanges">未保存の変更があるか(見出しのファイル名に印を付ける)</param>
        /// <param name="selectedItem">選択中の項目</param>
        /// <param name="disabledItems">選択できない項目(暗く表示する)</param>
        public void ShowCommandMenu( string fileName, bool hasUnsavedChanges, BattleDebugMenuItem selectedItem, IReadOnlyList<bool> disabledItems )
        {
            _view.MenuView.gameObject.SetActive( true );
            _view.MenuView.SetHeadline( $"BATTLE DEBUG : {fileName}{( hasUnsavedChanges ? " *" : string.Empty )}" );
            _view.MenuView.SetRows( ItemNames );
            _view.MenuView.SetSelectedRow( ( int ) selectedItem, disabledItems );
        }

        /// <summary>
        /// 一覧を表示します。行数が多い場合は、選択中の行を含む範囲のみ表示します
        /// </summary>
        /// <param name="title">見出し</param>
        /// <param name="rows">各行の文字列</param>
        /// <param name="selectedIndex">選択中の行</param>
        public void ShowList( string title, IReadOnlyList<string> rows, int selectedIndex )
        {
            // 選択中の行が表示する範囲に収まるよう、範囲の先頭をずらす
            if( selectedIndex < _listTopIndex )                     { _listTopIndex = selectedIndex; }
            if( _listTopIndex + MaxVisibleRows <= selectedIndex )   { _listTopIndex = selectedIndex - MaxVisibleRows + 1; }
            _listTopIndex = Mathf.Clamp( _listTopIndex, 0, Mathf.Max( 0, rows.Count - MaxVisibleRows ) );

            _visibleRows.Clear();
            for( int i = _listTopIndex; i < rows.Count && _visibleRows.Count < MaxVisibleRows; ++i )
            {
                _visibleRows.Add( rows[i] );
            }

            // 表示しきれない場合は、見出しに選択中の位置を示す
            string position = ( MaxVisibleRows < rows.Count ) ? $" ({selectedIndex + 1}/{rows.Count})" : string.Empty;

            _view.MenuView.gameObject.SetActive( true );
            _view.MenuView.SetHeadline( title + position );
            _view.MenuView.SetRows( _visibleRows );
            _view.MenuView.SetSelectedRow( selectedIndex - _listTopIndex, null );
        }

        /// <summary>
        /// 一覧の表示する範囲を、先頭に戻します(一覧を開き直す際に呼び出します)
        /// </summary>
        public void ResetListScroll()
        {
            _listTopIndex = 0;
        }

        /// <summary>
        /// 注意書きのダイアログを表示します(選択肢は持たず、確認の入力で閉じる)
        /// </summary>
        public void ShowNotice( string message )
        {
            _view.NoticeView.gameObject.SetActive( true );
            _view.NoticeView.SetActiveAlternativeText( false );
            _view.NoticeView.SetMessageText( message );
        }

        public void HideNotice() => HideDialog();

        /// <summary>
        /// YES/NOを選ぶ確認のダイアログを表示します
        /// </summary>
        public void ShowConfirm( string message )
        {
            _view.NoticeView.gameObject.SetActive( true );
            _view.NoticeView.SetActiveAlternativeText( true );
            _view.NoticeView.SetMessageText( message );
        }

        /// <summary>
        /// 確認のダイアログの選択中の選択肢を反映します
        /// </summary>
        /// <param name="selectIndex">0:YES 1:NO</param>
        public void SetConfirmSelection( int selectIndex )
        {
            _view.NoticeView.SetSelectedIndex( selectIndex );
        }

        /// <summary>
        /// 注意書き・確認のダイアログを閉じます
        /// </summary>
        public void HideDialog()
        {
            _view.NoticeView.gameObject.SetActive( false );
        }

        /// <summary>
        /// ファイル名の入力欄を開きます。入力欄は確定・中断のいずれでも自動で閉じます
        /// </summary>
        /// <param name="onEnter">入力が確定した(Enterキーで決定した)際に、入力された文字列を受け取る</param>
        /// <param name="onComplete">入力を終えた(確定・中断のいずれも)際に呼ばれる</param>
        public void OpenFileNameInput( Action<string> onEnter, Action onComplete )
        {
            _view.FileNameView.Open( string.Empty, onEnter, onComplete );
        }

        public void CloseFileNameInput()
        {
            _view.FileNameView.gameObject.SetActive( false );
        }
    }
}

#endif // UNITY_EDITOR

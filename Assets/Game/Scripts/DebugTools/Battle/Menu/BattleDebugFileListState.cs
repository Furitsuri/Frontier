using Frontier.StateMachine;
using System;
using System.Collections.Generic;
using Zenject;
using static Constants;

#if UNITY_EDITOR

namespace Frontier.DebugTools.Battle
{
    /// <summary>
    /// ファイルの一覧に渡す情報です
    /// </summary>
    public sealed class BattleDebugFileListContext
    {
        public enum Mode
        {
            LOAD,   // ファイル読込
            SAVE,   // ファイル保存
        }

        public Mode ListMode { get; }

        public BattleDebugFileListContext( Mode mode )
        {
            ListMode = mode;
        }
    }

    /// <summary>
    /// 戦闘デバッグ用のデータファイルの一覧から、読み込む・保存するファイルを選ぶステートです。
    /// ・読込: ファイルを選ぶと読み込み、戦闘を組み立て直す。未保存の変更がある場合は、破棄してよいかを確認する
    /// ・保存: 先頭の「新規作成」で名前を入力して保存、既存のファイルを選ぶと上書きしてよいかを確認して保存する
    /// 確認・名前の入力の結果は、子のステートから戻った際(RestartState)に処理します
    /// </summary>
    public class BattleDebugFileListState : BattleDebugMenuStateBase
    {
        private enum TransitTag
        {
            NOTICE = 0,
            CONFIRM,
            FILE_NAME,
        }

        [Inject] private BattleDebugSetupSource _setupSource = null;

        private const string NewFileRow = "+ NEW FILE";

        private BattleDebugFileListContext.Mode _mode;
        private List<string> _fileNames     = new List<string>();
        private readonly List<string> _rows = new List<string>();
        private int _selectedIndex          = 0;
        private Action _onRestart           = null;     // 子のステートから戻った際に行う処理(確認・名前の入力の結果)

        // 保存の一覧では、先頭の行が「新規作成」になるため、ファイル名の行は1つずれる
        private int FileRowOffset => ( _mode == BattleDebugFileListContext.Mode.SAVE ) ? 1 : 0;

        public override void Init( object context )
        {
            base.Init( context );

            BattleDebugFileListContext listContext = null;
            ReceiveContext( ref listContext, context );
            NullCheck.AssertNotNull( listContext, nameof( listContext ) );

            _mode       = listContext.ListMode;
            _onRestart  = null;

            _presenter.ResetListScroll();
            RefreshRows();

            // 読込は読み込んでいるファイル、保存は「新規作成」を選択した状態で開く
            _selectedIndex = 0;
            if( _mode == BattleDebugFileListContext.Mode.LOAD )
            {
                _selectedIndex = Math.Max( 0, _fileNames.IndexOf( _setupSource.FileName ) );
            }

            ShowList();
        }

        public override void RestartState()
        {
            base.RestartState();

            RefreshRows();
            ShowList();

            var onRestart = _onRestart;
            _onRestart = null;
            onRestart?.Invoke();
        }

        public override void RegisterInputCodes()
        {
            int hashCode = GetInputCodeHash();

            _inputFcd.RegisterInputCodes(
               (GuideIcon.VERTICAL_CURSOR, "SELECT",  CanAcceptConfirm, new AcceptContextInput( AcceptDirection ), MENU_DIRECTION_INPUT_INTERVAL, hashCode),
               (GuideIcon.CONFIRM,         "CONFIRM", CanAcceptConfirm, new AcceptContextInput( AcceptConfirm ), 0.0f, hashCode),
               (GuideIcon.CANCEL,          "BACK",    CanAcceptDefault, new AcceptContextInput( AcceptCancel ), 0.0f, hashCode)
            );
        }

        protected override bool CanAcceptConfirm()
        {
            return CanAcceptDefault() && 0 < _rows.Count;
        }

        protected override bool AcceptDirection( InputContext context )
        {
            switch( context.Cursor )
            {
                case Direction.FORWARD:
                    _selectedIndex = ( _selectedIndex - 1 + _rows.Count ) % _rows.Count;
                    break;
                case Direction.BACK:
                    _selectedIndex = ( _selectedIndex + 1 ) % _rows.Count;
                    break;
                default:
                    return false;
            }

            ShowList();

            return true;
        }

        protected override bool AcceptConfirm( InputContext context )
        {
            if( !base.AcceptConfirm( context ) ) { return false; }

            if( _mode == BattleDebugFileListContext.Mode.LOAD )
            {
                ConfirmLoad( _fileNames[_selectedIndex] );
            }
            else if( _selectedIndex < FileRowOffset )
            {
                // 新規作成: 名前を入力させる
                SetSendTransitionContext( new BattleDebugFileNameContext( name => _onRestart = () => SaveAsNewFile( name ) ) );
                TransitState( ( int ) TransitTag.FILE_NAME );
            }
            else
            {
                ConfirmOverwrite( _fileNames[_selectedIndex - FileRowOffset] );
            }

            return true;
        }

        protected override bool AcceptCancel( InputContext context )
        {
            if( !base.AcceptCancel( context ) ) { return false; }

            Back();

            return true;
        }

        /// <summary>
        /// ファイルを読み込みます。未保存の変更がある場合は、破棄してよいかを確認してから読み込みます
        /// </summary>
        private void ConfirmLoad( string fileName )
        {
            if( !_setupSource.HasUnsavedChanges )
            {
                Load( fileName );
                return;
            }

            OpenConfirm( $"Discard unsaved changes\nand load \"{fileName}\"?", () => Load( fileName ) );
        }

        private void Load( string fileName )
        {
            if( !_setupSource.LoadFrom( fileName ) )
            {
                OpenNotice( $"Failed to load \"{fileName}\"." );
                return;
            }

            // 読み込んだデータから、戦闘(ステージ・キャラクター)を組み立て直す
            FinishMenu( BattleDebugMenuResult.REBUILD );
        }

        /// <summary>
        /// 入力された名前で新規に保存します。同名のファイルがある場合は、上書きしてよいかを確認します
        /// </summary>
        private void SaveAsNewFile( string fileName )
        {
            fileName = fileName.Trim();
            if( !BattleDebugDataStorage.IsValidFileName( fileName ) )
            {
                OpenNotice( "Invalid file name." );
                return;
            }

            if( BattleDebugDataStorage.Exists( fileName ) )
            {
                ConfirmOverwrite( fileName );
                return;
            }

            Save( fileName );
        }

        private void ConfirmOverwrite( string fileName )
        {
            OpenConfirm( $"Overwrite \"{fileName}\"?", () => Save( fileName ) );
        }

        private void Save( string fileName )
        {
            bool isSucceeded = _setupSource.SaveAs( fileName );

            // 保存したファイルを選択した状態にする
            RefreshRows();
            int index = _fileNames.IndexOf( fileName );
            if( 0 <= index ) { _selectedIndex = index + FileRowOffset; }
            ShowList();

            OpenNotice( isSucceeded ? $"Saved to \"{fileName}\"." : $"Failed to save \"{fileName}\"." );
        }

        private void OpenNotice( string message )
        {
            SetSendTransitionContext( new NoticeContext( message ) );
            TransitState( ( int ) TransitTag.NOTICE );
        }

        /// <summary>
        /// 確認のダイアログを開きます。YESが選ばれた場合、ダイアログから戻った際にonYesを行います
        /// </summary>
        private void OpenConfirm( string message, Action onYes )
        {
            SetSendTransitionContext( new BattleDebugConfirmContext( message, () => _onRestart = onYes ) );
            TransitState( ( int ) TransitTag.CONFIRM );
        }

        /// <summary>
        /// 保存されているファイルから、一覧の各行を作り直します
        /// </summary>
        private void RefreshRows()
        {
            _fileNames = BattleDebugDataStorage.GetFileNames();

            _rows.Clear();
            if( _mode == BattleDebugFileListContext.Mode.SAVE ) { _rows.Add( NewFileRow ); }
            _rows.AddRange( _fileNames );

            _selectedIndex = Math.Clamp( _selectedIndex, 0, Math.Max( 0, _rows.Count - 1 ) );
        }

        private void ShowList()
        {
            string title = ( _mode == BattleDebugFileListContext.Mode.LOAD ) ? "LOAD FILE" : "SAVE FILE";

            _presenter.ShowList( title, _rows, _selectedIndex );
        }
    }
}

#endif // UNITY_EDITOR

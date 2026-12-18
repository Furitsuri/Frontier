using Zenject;
using static Constants;

#if UNITY_EDITOR

namespace Frontier.DebugTools.Battle
{
    /// <summary>
    /// 戦闘デバッグの最初のメニューで、項目の選択を受け付けるステートです
    /// </summary>
    public class BattleDebugMenuRootState : BattleDebugMenuStateBase
    {
        private enum TransitTag
        {
            NOTICE = 0,
            FILE_LIST,
            STAGE_EDIT,
            PLAYER_EDIT,
            ENEMY_EDIT,
        }

        [Inject] private BattleDebugSetupSource _setupSource = null;

        private BattleDebugMenuItem _selectedItem   = BattleDebugMenuItem.START_BATTLE;
        private readonly bool[] _disabledItems      = new bool[( int ) BattleDebugMenuItem.NUM];

        private const string CannotStartBattleMessage = "At least one ally and one enemy\nare required to start the battle.";

        public override void Init( object context )
        {
            base.Init( context );

            ShowMenu();
        }

        public override void RestartState()
        {
            base.RestartState();

            // ファイルの一覧から戻った場合は、一覧の表示をメニューに戻す(読み込んでいるファイル名・未保存の印も更新する)
            ShowMenu();
        }

        public override object ExitState()
        {
            _presenter.HideMenu();

            return base.ExitState();
        }

        public override void RegisterInputCodes()
        {
            int hashCode = GetInputCodeHash();

            _inputFcd.RegisterInputCodes(
               (GuideIcon.VERTICAL_CURSOR, "SELECT",  CanAcceptDefault, new AcceptContextInput( AcceptDirection ), MENU_DIRECTION_INPUT_INTERVAL, hashCode),
               (GuideIcon.CONFIRM,         "CONFIRM", CanAcceptDefault, new AcceptContextInput( AcceptConfirm ), 0.0f, hashCode)
            );
        }

        protected override bool AcceptDirection( InputContext context )
        {
            int count = ( int ) BattleDebugMenuItem.NUM;

            switch( context.Cursor )
            {
                case Direction.FORWARD:
                    _selectedItem = ( BattleDebugMenuItem ) ( ( ( int ) _selectedItem - 1 + count ) % count );
                    break;
                case Direction.BACK:
                    _selectedItem = ( BattleDebugMenuItem ) ( ( ( int ) _selectedItem + 1 ) % count );
                    break;
                default:
                    return false;
            }

            ShowMenu();

            return true;
        }

        protected override bool AcceptConfirm( InputContext context )
        {
            if( !base.AcceptConfirm( context ) ) { return false; }

            switch( _selectedItem )
            {
                case BattleDebugMenuItem.START_BATTLE:
                    if( !CanStartBattle() )
                    {
                        OpenNotice( CannotStartBattleMessage );
                        break;
                    }

                    FinishMenu( BattleDebugMenuResult.START_BATTLE );
                    break;

                case BattleDebugMenuItem.EDIT_PLAYERS:
                    TransitState( ( int ) TransitTag.PLAYER_EDIT );
                    break;

                case BattleDebugMenuItem.EDIT_ENEMIES:
                    TransitState( ( int ) TransitTag.ENEMY_EDIT );
                    break;

                case BattleDebugMenuItem.EDIT_STAGE:
                    TransitState( ( int ) TransitTag.STAGE_EDIT );
                    break;

                case BattleDebugMenuItem.LOAD_FILE:
                    OpenFileList( BattleDebugFileListContext.Mode.LOAD );
                    break;

                case BattleDebugMenuItem.SAVE_FILE:
                    OpenFileList( BattleDebugFileListContext.Mode.SAVE );
                    break;
            }

            return true;
        }

        /// <summary>
        /// 戦闘を開始できるか(味方・敵がそれぞれ1体以上配置されているか)を取得します
        /// </summary>
        private bool CanStartBattle()
        {
            return 0 < _setupSource.PlayerCount && 0 < _setupSource.EnemyCount;
        }

        private void OpenNotice( string message )
        {
            SetSendTransitionContext( new BattleDebugNoticeContext( message ) );
            TransitState( ( int ) TransitTag.NOTICE );
        }

        private void OpenFileList( BattleDebugFileListContext.Mode mode )
        {
            SetSendTransitionContext( new BattleDebugFileListContext( mode ) );
            TransitState( ( int ) TransitTag.FILE_LIST );
        }

        private void ShowMenu()
        {
            _disabledItems[( int ) BattleDebugMenuItem.START_BATTLE] = !CanStartBattle();

            _presenter.ShowCommandMenu( _setupSource.FileName, _setupSource.HasUnsavedChanges, _selectedItem, _disabledItems );
        }
    }
}

#endif // UNITY_EDITOR

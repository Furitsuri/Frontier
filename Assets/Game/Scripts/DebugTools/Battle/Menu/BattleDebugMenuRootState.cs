using Frontier.StateMachine;
using Frontier.Battle;
using Frontier.Stage;
using UnityEngine;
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
            CHARACTER_EDIT,
        }

        [Inject] private BattleDebugSetupSource _setupSource = null;
        [Inject] private BattleRoutineController _battle     = null;

        private Vector3 _lookAtPos                  = Vector3.zero;     // メニューの間にカメラで注視する位置
        private BattleDebugMenuItem _selectedItem   = BattleDebugMenuItem.START_BATTLE;
        private readonly bool[] _disabledItems      = new bool[( int ) BattleDebugMenuItem.NUM];

        private const string CannotStartBattleMessage = "At least one ally and one enemy\nare required to start the battle.";

        public override void Init( object context )
        {
            base.Init( context );

            _lookAtPos = GetStageCenterPos( _battle.StageCtrl );
            ShowMenu();
        }

        public override bool Update()
        {
            // 編集等から戻った直後はカメラの左右回転中で注視点の変更を受け付けないことがあるため、向くまで指定し続ける
            var btlCameraCtrl = _battle.GetBtlCameraCtrl;
            if( btlCameraCtrl.LookAtPosition != _lookAtPos ) { btlCameraCtrl.SetLookAtBasedOnSelectCursor( _lookAtPos ); }

            return base.Update();
        }

        public override void RestartState()
        {
            base.RestartState();

            // ステージの編集で大きさ・高さが変わっている場合があるため、注視する位置も求め直す
            _lookAtPos = GetStageCenterPos( _battle.StageCtrl );

            // 編集やファイルの一覧から戻った場合は、メニューの表示に戻す(読み込んでいるファイル名・未保存の印も更新する)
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

                case BattleDebugMenuItem.EDIT_CHARACTERS:
                    TransitState( ( int ) TransitTag.CHARACTER_EDIT );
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

        /// <summary>
        /// メニューの間にカメラで注視する、ステージ中央のタイル上面の位置を取得します。
        /// GetCentralPos()の高さは0でタイルに埋まるため、そのまま注視すると、
        /// 手前のタイルが注視点を遮っていると判定されて透けてしまう(TileOcclusionFader)
        /// </summary>
        private Vector3 GetStageCenterPos( StageController stgCtrl )
        {
            Vector3 pos             = stgCtrl.GetCentralPos();
            var ( rowNum, colNum )  = stgCtrl.GetGridNumsXZ();

            // 行数・列数が偶数の場合、中央は複数のタイルの境目になるため、接するタイルのうち最も高い上面に合わせる
            for( int y = ( rowNum - 1 ) / 2; y <= rowNum / 2; ++y )
            {
                for( int x = ( colNum - 1 ) / 2; x <= colNum / 2; ++x )
                {
                    pos.y = Mathf.Max( pos.y, stgCtrl.GetTileStaticData( x + y * colNum ).Height );
                }
            }

            return pos;
        }

        private void OpenNotice( string message )
        {
            SetSendTransitionContext( new NoticeContext( message ) );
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

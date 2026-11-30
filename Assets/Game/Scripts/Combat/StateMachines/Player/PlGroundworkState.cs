using Frontier.Combat;
using Frontier.Stage;
using System.Collections.Generic;
using Zenject;
using static InputCode;

namespace Frontier.Battle
{
    /// <summary>
    /// 布石(ActionType.GROUNDWORK)のスキルを使用するステートです。
    /// 術者に付く布石は効果の範囲を確認した上で決定し、タイルに付く布石(罠)は仕掛けるタイルをグリッドカーソルで選んで決定します。
    /// 使用した時点でコストを消費し、行動を終了します。
    /// </summary>
    public class PlGroundworkState : PlSkillUseStateBase
    {
        [Inject] private GroundworkRegistry _groundworkRegistry = null;
        [Inject] private GroundworkDisplay _groundworkDisplay   = null;

        private bool _isSelectTile                  = false;
        private HashSet<int> _placeableTileIndices  = null;

        public override void Init( object context )
        {
            base.Init( context );

            _isSelectTile           = GroundworkRegistry.IsPlacedOnTile( _useSkillID );
            _placeableTileIndices   = _isSelectTile ? _groundworkRegistry.CollectPlaceableTiles( _plOwner, _useSkillID ) : null;

            _groundworkDisplay.ShowPreview( _plOwner, _useSkillID );
        }

        public override object ExitState()
        {
            _groundworkDisplay.ClearPreview();
            CleanupTargetSelectionState( _plOwner, null );

            return base.ExitState();
        }

        public override void RegisterInputCodes()
        {
            int hashCode = GetInputCodeHash();

            _inputFcd.RegisterInputCodes(
                GridCursorInputCode.Create( "SELECT\nTILE", CanAcceptDirection, AcceptDirection, hashCode ),
                (GuideIcon.CONFIRM, "CONFIRM", CanAcceptConfirm, new AcceptContextInput( AcceptConfirm ), 0.0f, hashCode),
                (GuideIcon.CANCEL,  "BACK",    CanAcceptCancel,  new AcceptContextInput( AcceptCancel ),  0.0f, hashCode)
            );
        }

        protected override bool CanAcceptDirection() => _isSelectTile && CanAcceptDefault();

        protected override bool CanAcceptConfirm()
        {
            if( !CanAcceptDefault() ) { return false; }

            return !_isSelectTile || _placeableTileIndices.Contains( _stageCtrl.GetCurrentGridIndex() );
        }

        protected override bool CanAcceptCancel() => CanAcceptDefault();

        protected override bool AcceptDirection( InputContext context )
        {
            return _stageCtrl.OperateGridCursor( _stageCtrl.ConvertDirectionDependOnCameraAngle( context.Cursor ) );
        }

        protected override bool AcceptConfirm( InputContext context )
        {
            if( !base.AcceptConfirm( context ) ) { return false; }

            int originTileIndex = _isSelectTile ? _stageCtrl.GetCurrentGridIndex() : _plOwner.BattleParams.TmpParam.CurrentTileIndex;

            CommitSkillUse();
            _groundworkRegistry.Place( _plOwner, _useSkillID, originTileIndex );
            _plOwner.FinalizeCommand( COMMAND_TAG.SKILL );

            Back();

            return true;
        }
    }
}

using Frontier.Combat;
using Frontier.Entities;
using Frontier.Sequences;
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
    /// タイルに付く布石(罠)は、スキルのシーケンス(TrapSA)で使用者のモーション・エフェクトを再生した上で設置し、その終了を待って行動を終了します。
    /// </summary>
    public class PlGroundworkState : PlSkillUseStateBase
    {
        private enum Phase
        {
            SELECT,     // 効果の範囲の確認・仕掛けるタイルの選択中
            EXECUTE,    // スキルのシーケンスを登録した
            END,        // スキルのシーケンスが終了した
        }

        [Inject] private GroundworkRegistry _groundworkRegistry = null;
        [Inject] private GroundworkDisplay _groundworkDisplay   = null;
        [Inject] private SequenceFacade _sequenceFcd            = null;

        private bool _isSelectTile                  = false;
        private HashSet<int> _placeableTileIndices  = null;
        private Phase _phase                        = Phase.SELECT;

        public override void Init( object context )
        {
            base.Init( context );

            _isSelectTile           = GroundworkRegistry.IsPlacedOnTile( _useSkillID );
            _placeableTileIndices   = _isSelectTile ? _groundworkRegistry.CollectPlaceableTiles( _plOwner, _useSkillID ) : null;

            _groundworkDisplay.ShowPreview( _plOwner, _useSkillID );
            // 士気が変動するのは、スキルのシーケンスで使用する、タイルに付く布石(罠)のみ
            if( _isSelectTile ) { _presenter.MoraleView.ShowPredictedChange( _plOwner.GetStatusRef.characterTag, new[] { _useSkillID } ); }

            _phase = Phase.SELECT;
        }

        public override bool Update()
        {
            if( base.Update() ) { return true; }

            switch( _phase )
            {
                case Phase.EXECUTE:
                    _phase = Phase.END;
                    break;
                case Phase.END:
                    // スキルのシーケンスが終了したため、行動を終了する
                    _plOwner.FinalizeCommand( COMMAND_TAG.SKILL );
                    Back();
                    return true;
                default:
                    break;
            }

            return false;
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

        protected override bool CanAcceptDirection() => _isSelectTile && CanAcceptSelect();

        protected override bool CanAcceptConfirm()
        {
            if( !CanAcceptSelect() ) { return false; }

            return !_isSelectTile || _placeableTileIndices.Contains( _stageCtrl.GetCurrentGridIndex() );
        }

        protected override bool CanAcceptCancel() => CanAcceptSelect();

        /// <summary>
        /// 範囲の確認・タイルの選択中の入力を受け付けるかを返します(スキルのシーケンスの登録後は受け付けない)
        /// </summary>
        private bool CanAcceptSelect() => Phase.SELECT == _phase && CanAcceptDefault();

        protected override bool AcceptDirection( InputContext context )
        {
            return _stageCtrl.OperateGridCursor( _stageCtrl.ConvertDirectionDependOnCameraAngle( context.Cursor ) );
        }

        protected override bool AcceptConfirm( InputContext context )
        {
            if( !base.AcceptConfirm( context ) ) { return false; }

            int originTileIndex = _isSelectTile ? _stageCtrl.GetCurrentGridIndex() : _plOwner.BattleParams.TmpParam.CurrentTileIndex;

            CommitSkillUse();

            // タイルに付く布石(罠)は、スキルのシーケンスの中で設置する(行動の終了はシーケンスの終了後にUpdateで行う)
            if( _isSelectTile )
            {
                _groundworkDisplay.ClearPreview();
                _presenter.ClearAllPredictions();
                _sequenceFcd.RegistSkillAction( _plOwner, null, _useSkillID, new List<CharacterKey>(), originTileIndex );
                _phase = Phase.EXECUTE;

                return true;
            }

            _groundworkRegistry.Place( _plOwner, _useSkillID, originTileIndex );
            _plOwner.FinalizeCommand( COMMAND_TAG.SKILL );

            Back();

            return true;
        }
    }
}

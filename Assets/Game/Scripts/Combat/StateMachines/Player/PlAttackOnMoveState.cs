using Frontier.Combat;
using Frontier.Entities;
using Frontier.Sequences;
using Frontier.Stage;
using Frontier.StateMachine;
using Frontier.UI;
using System;
using System.Collections.Generic;

namespace Frontier.Battle
{
    /// <summary>
    /// 移動ステート中に直接攻撃へと遷移した際の攻撃選択ステートです
    /// </summary>
    public class PlAttackOnMoveState : PlAttackState
    {
        public override void Init( object context )
        {
            PlPhaseStateInit(); // base.Init()は呼ばない(PlAttackState.Init()が呼ばれてしまうため)

            Character targetChara = _btlRtnCtrl.BtlCharaCdr.GetSelectCharacter();
            NullCheck.AssertNotNull( targetChara, nameof( targetChara ) );

            _stageCtrl.UnbindGridCursor();                          // 念のためバインドを解除
            _stageCtrl.ApplyGridCursor2CharacterTile( _plOwner );  // グリッドカーソル位置を元に戻す

            _playerSkillNames   = _plOwner.GetStatusRef.GetEquipSkillNames();
            _phase              = PlAttackPhase.PL_ATTACK_SELECT_GRID;
            _curentGridIndex    = _plOwner.BattleParams.TmpParam.CurrentTileIndex;
            _targetCharacter    = null;
            _isWaitingForKillConfirmResult = false;
            _isWaitingForCancelReservationConfirmResult = false;
            AccespuSubs         = new Func<InputContext, bool>[]
            {
                ( context ) => AcceptSub1Core( context ),
                ( context ) => AcceptSub2Core( context ),
                ( context ) => AcceptSub3Core( context ),
                ( context ) => AcceptSub4Core( context )
            };

            // 現在選択中のキャラクター情報を取得して攻撃範囲を表示
            _plOwner.BattleLogic.ActionRangeCtrl.SetupAttackableRangeData( _curentGridIndex );
            _plOwner.BattleLogic.ActionRangeCtrl.DrawAttackableRange();

            // アタッカーキャラクターの設定
            _stageCtrl.BindGridCursor( GridCursorState.ATTACK, _plOwner );
            // 使用可能スキルを更新
            _plOwner.RefreshUseableSkillFlags( SituationType.OWN_PHASE, UseableSkillScope.COMBAT_MODIFIER );
            // 対象選択中はカメラを少しだけ近づける(対象の有無によらず、この場面に入った時点でON)
            _btlRtnCtrl.GetBtlCameraCtrl.SetTargetSelectZoomActive( true );
            // 攻撃対象キャラクターの情報を更新
            RefreshTargetCharacter( true, targetChara );
        }

        public override object ExitState()
        {
            CleanupTargetSelectionState(_plOwner, _targetCharacter );

            return base.ExitState();
        }

        /// <summary>
        /// 操作対象のプレイヤーを設定します
        /// </summary>
        protected override void AdaptSelectPlayer()
        {
            var selectCharacter = _stageCtrl.GetBindCharacterFromGridCursor();
            _plOwner            = _btlRtnCtrl.BtlCharaCdr.GetPlayer( selectCharacter.GetCharacterKey() );
            NullCheck.AssertNotNull( _plOwner, nameof( _plOwner ) );
        }
    }
}
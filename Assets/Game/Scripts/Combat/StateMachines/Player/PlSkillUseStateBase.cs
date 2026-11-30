using Frontier.Combat;
using Frontier.Stage;
using Frontier.UI;

namespace Frontier.Battle
{
    /// <summary>
    /// スキル選択(PlSelectSkillState)で選ばれたスキルの、使用先を決定するステートの基底クラスです。
    /// 使用先の選び方や、決定後にスキルをどのように実行するかは派生クラスが担います。
    /// </summary>
    public abstract class PlSkillUseStateBase : PlPhaseStateBase
    {
        protected ActiveSkillID _useSkillID = ActiveSkillID.NONE;

        public override void Init( object context )
        {
            base.Init( context );

            ReceiveContext( ref _useSkillID, context );

            _stageCtrl.BindGridCursor( GridCursorState.ATTACK, _plOwner );

            // 対象選択中はカメラを少しだけ近づける(対象の有無によらず、この場面に入った時点でON)
            _btlRtnCtrl.GetBtlCameraCtrl.SetTargetSelectZoomActive( true );
        }

        protected override void AdaptSelectPlayer()
        {
            var selectCharacter = _btlRtnCtrl.BtlCharaCdr.GetSelectCharacter();
            _plOwner            = _btlRtnCtrl.BtlCharaCdr.GetPlayer( selectCharacter.GetCharacterKey() );
            NullCheck.AssertNotNull( _plOwner, nameof( _plOwner ) );
        }

        /// <summary>
        /// スキルの使用が確定した際の共通処理を行います。
        /// MEMO : 予約・連携攻撃では、SkillBoxUIの復元をPlSkillUseOptionStateが行うため、この処理は用いません。
        /// </summary>
        protected void CommitSkillUse()
        {
            // スキルの使用が確定した時点で移動前へは戻せなくなるため、演出の完了(FinalizeCommand)を待たずに行動履歴をクリアする
            // (暫定移動の表示がスキル演出中も残り続けないようにするため)
            _plOwner.ClearCommandHistory();

            // SkillBoxUIを元の位置に戻し、カーソルハイライト(黄色の外枠フレーム)を解除する(元の位置に戻った後も枠が残ったままにならないようにするため)
            _presenter.RevertSkillBoxesFromSelection( ParameterWindowType.Left );
            _presenter.SetSkillBoxCursorIndex( ParameterWindowType.Left, -1 );

            _plOwner.BattleLogic.ConsumeSkillGaugeForSkill();
        }
    }
}

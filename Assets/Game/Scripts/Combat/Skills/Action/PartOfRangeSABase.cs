using Frontier.Battle;
using Frontier.Entities;
using Frontier.Stage;
using Frontier.UI;
using System.Collections.Generic;
using Zenject;

namespace Frontier.Combat
{
    /// <summary>
    /// 範囲内の対象全員に1回攻撃を行うスキルの処理です。
    /// 通常攻撃と同様に、攻撃アニメーションのイベントのタイミングでダメージを与えます。
    /// MEMO : 攻撃回数を増やすスキル(ダブルストライク等)は通常攻撃のシーケンスで実行するため(ActiveSkillsData.IsNormalAttackSkill)、
    ///        ここでは攻撃回数加算値(AddAtkNum)を扱いません
    /// </summary>
    public class PartOfRangeSABase : SkillActionBase
    {
        private enum PartOfRangeSAState
        {
            START,
            WAIT_ATTACK,
            END
        }

        private const float ATTACK_ANIM_BLEND_TIME = 0.1f;  // 攻撃アニメーションの開始・終了時のブレンド時間(秒)

        private PartOfRangeSAState _state;

        public override int HitNumPerTarget => 1;

        [Inject]
        public PartOfRangeSABase( Character owner, List<CharacterKey> targetCharaKeys, BattleRoutineController btlRtnCtrl, StageController stageCtrl )
            : base( owner, targetCharaKeys, btlRtnCtrl, stageCtrl )
        {
        }

        protected override void StartAction()
        {
            base.StartAction();

            SetupDamage( _btlCharaCdr, _targetCharacters );

            _state = PartOfRangeSAState.START;

            _owner.BattleLogic.SetAttackTargets( _targetCharacters, GetHpChange, DAMAGE_DISPLAY_TIME );
        }

        protected override void UpdateAction()
        {
            base.UpdateAction();

            switch( _state )
            {
                case PartOfRangeSAState.START:
                    _owner.BtlAnimReceiver.IsAttacked = false;
                    _owner.AnimCtrl.PlayFromStart( AnimDatas.AnimeConditionsTag.SINGLE_ATTACK, ATTACK_ANIM_BLEND_TIME );
                    _state = PartOfRangeSAState.WAIT_ATTACK;
                    break;
                case PartOfRangeSAState.WAIT_ATTACK:
                    if( !_owner.AnimCtrl.IsInTransition() && _owner.AnimCtrl.IsEndAnimationOnConditionTag( AnimDatas.AnimeConditionsTag.SINGLE_ATTACK ) )
                    {
                        // 当たるタイミングのイベントを持たないアニメーション(弾を撃つモーション等)の場合は、終了時にダメージを与える
                        if( !_owner.BtlAnimReceiver.IsAttacked ) { _owner.BattleLogic.HitAttackTargets(); }

                        foreach( var target in _targetCharacters ) { WaitForDeathIfDefeated( target ); }

                        _owner.AnimCtrl.PlayFromStart( AnimDatas.AnimeConditionsTag.WAIT, ATTACK_ANIM_BLEND_TIME );
                        _state = PartOfRangeSAState.END;
                    }
                    break;
                case PartOfRangeSAState.END:
                    break;
            }
        }

        protected override void EndAction()
        {
            base.EndAction();

            ReturnGridCursorToOwner();
        }

        protected override bool IsFinished()
        {
            return _state == PartOfRangeSAState.END;
        }
    }
}

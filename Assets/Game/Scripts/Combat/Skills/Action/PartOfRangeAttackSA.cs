using Frontier.Battle;
using Frontier.Entities;
using Frontier.Stage;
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
    public class PartOfRangeAttackSA : PartOfRangeSABase
    {
        public override int HitNumPerTarget => 1;

        protected override AnimDatas.AnimeConditionsTag UseMotionTag => AnimDatas.AnimeConditionsTag.SINGLE_ATTACK;

        [Inject]
        public PartOfRangeAttackSA( Character owner, List<CharacterKey> targetCharaKeys, BattleRoutineController btlRtnCtrl, StageController stageCtrl )
            : base( owner, targetCharaKeys, btlRtnCtrl, stageCtrl )
        {
        }

        protected override void BeginEffect()
        {
            SetupDamage( _btlCharaCdr, _targetCharacters );

            // ダメージは攻撃アニメーションのイベント(BattleAnimationEventReceiver.AttackOpponentOnAnimEvent)のタイミングで与える
            _owner.BattleLogic.SetAttackTargets( _targetCharacters, GetHpChange, DAMAGE_DISPLAY_TIME );
            _owner.BtlAnimReceiver.IsAttacked = false;
        }

        protected override void OnMotionEnded()
        {
            // 当たるタイミングのイベントを持たないアニメーション(弾を撃つモーション等)の場合は、終了時にダメージを与える
            if( !_owner.BtlAnimReceiver.IsAttacked ) { _owner.BattleLogic.HitAttackTargets(); }

            foreach( var target in _targetCharacters ) { WaitForDeathIfDefeated( target ); }
        }
    }
}

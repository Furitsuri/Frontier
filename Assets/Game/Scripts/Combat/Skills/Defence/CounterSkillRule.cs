using Frontier.Entities;

namespace Frontier.Combat
{
    /// <summary>
    /// カウンターを、NPCが使用する条件です。
    /// 攻撃に耐えられ、かつ反撃でダメージを与えられる場合に使用します
    /// </summary>
    public sealed class CounterSkillRule : DefenceSkillRule
    {
        private const int PRIORITY = 50;

        public override int EvaluatePriority( ActiveSkillID skillID, in DefenceSkillContext context )
        {
            if( !CanReach( context.Attacker, context.Defender ) ) { return NOT_USE; }
            if( context.IsLethal( context.ForecastDamage() ) )    { return NOT_USE; }
            if( context.ForecastCounterDamage() <= 0 )            { return NOT_USE; }

            return PRIORITY;
        }

        /// <summary>
        /// 反撃が攻撃者に届くかを判定します。
        /// 受けた攻撃と等しいレンジ(攻撃者との距離)の通常攻撃を、反撃する側も行える場合のみ反撃出来ます
        /// </summary>
        static public bool CanReach( Character attacker, Character defender )
        {
            return defender.BattleLogic.ActionRangeCtrl.CanReachByNormalAttack( attacker );
        }
    }
}

namespace Frontier.Combat
{
    /// <summary>
    /// ガード(防御力を上げてダメージを減らすスキル)を、NPCが使用する条件です。
    /// 使用すれば耐えられる場合を最優先とし、使用してもダメージが減らない場合や、使用しても倒れる場合は使用しません
    /// </summary>
    public sealed class GuardSkillRule : DefenceSkillRule
    {
        private const int PRIORITY_SURVIVE  = 100;  // 使用しなければ倒れ、使用すれば耐えられる場合
        private const int PRIORITY_REDUCE   = 10;   // 使用しなくても耐えられる場合

        public override int EvaluatePriority( ActiveSkillID skillID, in DefenceSkillContext context )
        {
            int damage          = context.ForecastDamage();
            int guardedDamage   = context.ForecastDamage( skillID );

            if( damage <= guardedDamage || context.IsLethal( guardedDamage ) ) { return NOT_USE; }

            return context.IsLethal( damage ) ? PRIORITY_SURVIVE : PRIORITY_REDUCE;
        }
    }
}

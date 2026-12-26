using System.Collections.Generic;

namespace Frontier.Combat
{
    /// <summary>
    /// NPCが攻撃を受ける際に、防御スキルを使用する条件を、スキルごとに定めるための基底クラスです。
    /// 選択する側(EnemyBattleLogic.SelectDefenceSkills)はスキルを区別せず、ここで返す優先度のみを参照します。
    /// NPCに使用させる防御スキルを増やす場合は、派生クラスを作成し、_rulesに登録してください
    /// (登録の無いスキル(パリィ等)は、NPCは装備していても使用しません)。
    /// スキルゲージが足りるか等の全スキル共通の条件は、選択する側が判定するため、ここでは扱いません
    /// </summary>
    public abstract class DefenceSkillRule
    {
        /// <summary>
        /// 使用しないことを示す優先度です
        /// </summary>
        public const int NOT_USE = 0;

        static private readonly Dictionary<ActiveSkillID, DefenceSkillRule> _rules = new Dictionary<ActiveSkillID, DefenceSkillRule>
        {
            { ActiveSkillID.GUARD,      new GuardSkillRule() },
            { ActiveSkillID.COUNTER,    new CounterSkillRule() },
        };

        /// <summary>
        /// 指定のスキルの使用条件を取得します
        /// </summary>
        /// <returns>使用条件が登録されているか(登録が無い場合、NPCは使用しない)</returns>
        static public bool TryGet( ActiveSkillID skillID, out DefenceSkillRule rule ) => _rules.TryGetValue( skillID, out rule );

        /// <summary>
        /// 指定の状況で使用する優先度を求めます。スキルゲージが足りる限り、優先度の高いものから順に使用されます
        /// </summary>
        /// <param name="skillID">判定するスキル</param>
        /// <param name="context">攻撃を受ける状況</param>
        /// <returns>優先度。使用しない場合はNOT_USE</returns>
        public abstract int EvaluatePriority( ActiveSkillID skillID, in DefenceSkillContext context );
    }
}

using Frontier.Entities.Ai;
using System.Collections.Generic;

namespace Frontier.Combat
{
    /// <summary>
    /// NPCがスキルを使用する条件です。このクラス自体は、固有の条件を持たないスキルに共通の、既定の条件を表します。
    ///   ・攻撃を受ける時        : EvaluateDefencePriority (既定では使用しない)
    ///   ・自フェーズで行動する時 : CanUseInOwnPhase / CanUseOption (既定では常に使用出来る)
    /// 固有の条件が必要なスキルのみ、派生クラスで必要な関数を上書きし、_rulesに追加してください。
    /// 防御スキルは既定では使用しないため、NPCに使用させる場合は必ず派生クラスが必要です(パリィはNPCが使用しないスキルのため、追加していません)。
    /// 使用するスキルを選択する側はスキルを区別せず、ここで返す結果のみを参照します。
    /// スキルゲージが足りるか等の全スキル共通の条件は、選択する側が判定するため、ここでは扱いません
    /// </summary>
    public class SkillUsageRule
    {
        /// <summary>
        /// 使用しないことを示す優先度です
        /// </summary>
        public const int NOT_USE = 0;

        static private readonly SkillUsageRule _default = new SkillUsageRule();

        // 固有の条件を持つスキル
        static private readonly Dictionary<ActiveSkillID, SkillUsageRule> _rules = new Dictionary<ActiveSkillID, SkillUsageRule>
        {
            { ActiveSkillID.GUARD,      new GuardUsageRule() },
            { ActiveSkillID.COUNTER,    new CounterUsageRule() },
            { ActiveSkillID.HEAL,       new HealUsageRule() },
        };

        /// <summary>
        /// 指定のスキルの使用条件を取得します。固有の条件を持たないスキルの場合は、既定の条件を返します
        /// </summary>
        static public SkillUsageRule Get( ActiveSkillID skillID ) => _rules.TryGetValue( skillID, out var rule ) ? rule : _default;

        /// <summary>
        /// 攻撃を受ける際に使用する優先度を求めます。スキルゲージが足りる限り、優先度の高いものから順に使用されます
        /// </summary>
        /// <param name="context">攻撃を受ける状況</param>
        /// <returns>優先度。使用しない場合はNOT_USE</returns>
        public virtual int EvaluateDefencePriority( in DefenceSkillContext context ) => NOT_USE;

        /// <summary>
        /// 自フェーズで使用出来る状況かを判定します(自身のHPが一定以下の場合のみ使用する等)。
        /// 攻撃範囲の計算より前に判定されるため、位置や対象によらない条件はこちらに記述してください
        /// </summary>
        /// <param name="context">スキルを使用する状況</param>
        public virtual bool CanUseInOwnPhase( in OwnPhaseSkillContext context ) => true;

        /// <summary>
        /// 自フェーズで使用する候補(使用する位置・向き・対象の組み合わせ)ごとに、使用出来るかを判定します(対象が2体以上の場合のみ使用する等)。
        /// 予兆を伴うスキルでは予約する時点でのみ判定し、予約した後の実行時には判定しません
        /// </summary>
        /// <param name="context">スキルを使用する状況</param>
        /// <param name="option">判定する候補</param>
        public virtual bool CanUseOption( in OwnPhaseSkillContext context, in AttackOption option ) => true;
    }
}

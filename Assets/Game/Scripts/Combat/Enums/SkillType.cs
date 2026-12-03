namespace Frontier.Combat
{
    public enum ActionType : int
    {
        NONE = -1,

        BUFF,       // 自軍(使用者自身を含む)の強化
        ATTACK,     // 対象への攻撃
        HEAL,       // 自軍(使用者自身を含む)の回復
        SPECIAL,    // 上記に該当しない特殊(固有)処理
        GROUNDWORK, // 布石(自フェーズで使用し、相手のフェーズで効果を発揮する)
        DEBUFF,     // 対象への弱体化・状態異常の付与(ダメージは与えない)

        NUM,
    }

    /// <summary>
    /// スキルの使用可否を更新する際(Character.RefreshUseableSkillFlags)に、使用可能とするスキルの範囲です。
    /// ActionType(効果の種類)とは別に、その場面で使用出来るスキルの使い方を絞り込みます
    /// </summary>
    public enum UseableSkillScope : int
    {
        ALL,                    // 全てのスキル
        COMBAT_MODIFIER,        // 攻撃・防御の最中に使用をONにし、その戦闘に補正を加えるスキル(ActiveSkillsData.IsCombatModifierSkill)
        SKILL_ATTACK_DEFENCE,   // COMBAT_MODIFIERのうち、スキルによる攻撃を受ける場合にも効果を持つスキル(通常攻撃専用のパリィ・カウンター等を除く)
    }
}
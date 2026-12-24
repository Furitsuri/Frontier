namespace Frontier.Combat
{
    /// <summary>
    /// 常時効果の種類です。パッシブスキル・固有スキル・士気レベルの効果で共通です。効果量は強化段階ごとにPassiveEffect.GradeData.Valueで指定します(士気レベルの効果はMoraleEffectsDataで指定します)。
    /// 各データのjson(PassiveSkillData.json等)にはint値で記載するため、途中に挿入せず末尾に追加してください。
    /// </summary>
    public enum PassiveEffectType : int
    {
        NONE = -1,

        ATK_MAGNIFICATION,  // 攻撃力倍率の加算(Value: 加算する倍率。0.2で+20%)
        DEF_MAGNIFICATION,  // 防御力倍率の加算(Value: 加算する倍率。0.2で+20%)
        SKILL_GAUGE_RECOVERY,   // スキルゲージ回復量の加算(Value: 加算する量。1で+1)。現在は士気レベルの効果でのみ有効

        NUM,
    }
}

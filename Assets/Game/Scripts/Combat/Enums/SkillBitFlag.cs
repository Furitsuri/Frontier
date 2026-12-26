namespace Frontier.Combat
{
    [System.Flags]
    public enum SkillBitFlag : int
    {
        NONE = 0,
        ABLE_TO_COOPERATE   = 1 << 0,   // 連携可能
        ADJUSTABLE_COST     = 1 << 1,   // コスト調節可能
        LIFE_DRAIN          = 1 << 2,   // 使用者以外の自陣営のHPを吸い取り、その合計を攻撃力に変換する(LifeDrainForecaster参照)
        PIERCE_FALLOFF      = 1 << 3,   // 直線状の攻撃が相手を貫通する度に、攻撃力倍率が下がる(BattleCharacterCoordinator.ForecastAttack参照)
    }
}
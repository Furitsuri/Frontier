namespace Frontier.Entities
{
    /// <summary>
    /// 味方の種別(ジョブ)です。1種別=1ジョブとして扱います。
    /// 値はStatus.PrefabIndexに対応するため、PrefabRegistryのPlayerPrefabsの並び順と一致させてください
    /// </summary>
    public enum PLAYERS
    {
        DOG_KNIGHT = 0, // 剣士
        TIGER_ARCHER,   // 弓兵
        CAT_MAGE,       // 猫魔術師
        BIRD_BARD,      // 鳥の吟遊詩人

        NUM,
    }
}

namespace Frontier.Entities
{
    /// <summary>
    /// 敵の種別(ジョブ)です。1種別=1ジョブとして扱います。
    /// 値はStatus.PrefabIndexに対応するため、PrefabRegistryのEnemyPrefabsの並び順と一致させてください
    /// </summary>
    public enum ENEMIES
    {
        SLIME = 0,
        TURTLE,

        NUM,
    }
}
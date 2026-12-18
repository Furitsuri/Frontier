#if UNITY_EDITOR

namespace Frontier.DebugTools.Battle
{
    /// <summary>
    /// 戦闘デバッグの最初のメニューを終えた理由です
    /// </summary>
    public enum BattleDebugMenuResult
    {
        START_BATTLE,   // 戦闘を開始する
        REBUILD,        // データが変わったため、戦闘(ステージ・キャラクター)を組み立て直す(ファイル読込等)
    }
}

#endif // UNITY_EDITOR

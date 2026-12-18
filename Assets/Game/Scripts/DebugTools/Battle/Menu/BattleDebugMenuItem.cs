#if UNITY_EDITOR

namespace Frontier.DebugTools.Battle
{
    /// <summary>
    /// 戦闘デバッグの最初のメニュー(コマンドメニュー)の項目です。並び順がメニューの表示順になります
    /// </summary>
    public enum BattleDebugMenuItem
    {
        START_BATTLE = 0,   // 戦闘開始
        EDIT_PLAYERS,       // 味方編集
        EDIT_ENEMIES,       // 敵編集
        EDIT_STAGE,         // ステージ編集
        LOAD_FILE,          // ファイル読込
        SAVE_FILE,          // ファイル保存

        NUM,
    }
}

#endif // UNITY_EDITOR

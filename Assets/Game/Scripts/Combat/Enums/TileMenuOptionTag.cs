
namespace Frontier.Combat
{
    public enum TILE_MENU_OPTION_TAG : int
    {
        NONE = -1,

        OPTION,     // オプション画面を開く
        TURN_END,   // 確認画面を介さずにターンを終了する
#if UNITY_EDITOR
        QUIT_BATTLE_DEBUG,  // 戦闘を途中でやめ、戦闘デバッグの最初のメニューへ戻る(戦闘デバッグ中のみ表示する)
#endif // UNITY_EDITOR

        NUM,
    }
}

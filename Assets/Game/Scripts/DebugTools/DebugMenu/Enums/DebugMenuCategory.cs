namespace Frontier.DebugTools.DebugMenu
{
    /// <summary>
    /// デバッグメニューの最上位の区分けです。
    /// 各カテゴリの中に1つ以上のページ(DebugMenuPage)があり、ページの中に項目が並びます
    /// </summary>
    public enum DebugMenuCategory
    {
        BATTLE = 0,     // 戦闘。戦闘の実行中に、動作中のものへ直接干渉するための項目
        TUTORIAL,       // チュートリアル
        GENERAL,        // 全般。特定の機能に属さない、デバッグ機能自体の設定等の項目

        NUM,
    }
}

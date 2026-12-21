namespace Frontier.UI
{
    /// <summary>
    /// 選択中のメニュー項目を浮かせて見せる帯を、横方向のどこまで敷くか
    /// </summary>
    public enum MenuSelectBandRange
    {
        ROW,    // 項目の親(ウィンドウ・行)の幅いっぱい。項目を縦に並べるメニュー向け
        ITEM,   // マークと文字列の範囲のみ。項目を横に並べる確認画面や、項目を囲むウィンドウが無いメニュー向け
    }
}

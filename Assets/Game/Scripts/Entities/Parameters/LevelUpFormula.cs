namespace Frontier.Entities
{
    /// <summary>
    /// レベルアップ時のステータス上昇量の計算式です。
    /// 計算に用いる値(最大レベルまでの合計上昇量)は、キャラクターの種別ごとにCharacterTypesDataが持ちます。
    /// </summary>
    static public class LevelUpFormula
    {
        /// <summary>
        /// 指定レベルから次のレベルへ上がる際の、ステータスの上昇量を求めます。
        /// 合計上昇量を各レベルアップへ均等に割り振り、端数は積み立てて整数になった時点で加算します。
        /// そのため、レベル1から最大レベルまでの上昇量の合計は、totalGainと必ず一致します。
        /// MEMO : 端数はレベルから毎回求まるため、Statusへ保持する必要はありません。ステータスの上限(StatusGrowthData)は考慮しないため、適用する側で制限してください。
        /// </summary>
        /// <param name="totalGain">最大レベルまでの合計上昇量(CharacterTypesData.MaxLevelGainの各値)</param>
        /// <param name="level">レベルアップ前のレベル</param>
        /// <returns>上昇量(レベルが範囲外、または既に最大レベルの場合は0)</returns>
        static public int CalcGain( int totalGain, int level )
        {
            if ( level < 1 || LevelExpData.IsMaxLevel( level ) ) { return 0; }

            const int levelUpCount = Constants.MAX_LEVEL - 1;   // レベル1から最大レベルまでのレベルアップ回数

            return totalGain * level / levelUpCount - totalGain * ( level - 1 ) / levelUpCount;
        }
    }
}

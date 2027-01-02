using UnityEngine;

namespace Frontier.Entities
{
    /// <summary>
    /// レベル毎の必要累計量のテーブルです。Resources/LevelExpData/LevelExpData.json から読み込みます。
    /// ステージクリア時に配分される経験値によるレベルアップ(Status.AddExp)と、敵の撃破報酬の算出(Status.TotalAnima)で用います。
    /// 現状のJSONの中身は仮のデータ(RequiredTotalExp = 50 × Level × (Level - 1)。
    /// レベルが上がるほど1レベルあたりの必要量も増えていく単純な二次式)です。今後バランス調整時に差し替えてください。
    /// </summary>
    static public class LevelExpData
    {
        [System.Serializable]
        public struct Data
        {
            public int RequiredTotalExp;  // このレベルに到達するために必要な累計経験値
        }

        // JsonUtility.FromJson()によるJSONデシリアライズでのみ値が設定されるフィールドのため、
        // C#コード上では代入箇所が無くCS0649(未割り当て)警告が出る。意図的なものとして抑制する。
#pragma warning disable 0649
        [System.Serializable]
        private class LevelExpDataContainer
        {
            public Data[] Levels;
        }
#pragma warning restore 0649

        private const string ResourcesPath = "LevelExpData/LevelExpData";

        // インデックス0は未使用(レベルは1始まりのため)。1 〜 Constants.MAX_LEVEL まで使用します
        static public Data[] data = new Data[Constants.MAX_LEVEL + 1];

        static LevelExpData()
        {
            Load();
        }

        /// <summary>
        /// Resources/LevelExpData/LevelExpData.json からテーブルを読み込みます。
        /// </summary>
        static private void Load()
        {
            var asset = Resources.Load<TextAsset>( ResourcesPath );
            if ( asset == null )
            {
                Debug.LogWarning( $"[LevelExpData] レベル経験値テーブルが見つかりません: Resources/{ResourcesPath}.json" );
                return;
            }

            var container = JsonUtility.FromJson<LevelExpDataContainer>( asset.text );
            if ( container == null || container.Levels == null )
            {
                Debug.LogWarning( "[LevelExpData] レベル経験値テーブルの読み込みに失敗しました" );
                return;
            }

            int count = Mathf.Min( container.Levels.Length, data.Length );
            for ( int i = 0; i < count; ++i )
            {
                data[i] = container.Levels[i];
            }
        }

        /// <summary>
        /// 既に最大レベルに到達しているかどうかを返します
        /// </summary>
        static public bool IsMaxLevel( int level )
        {
            return Constants.MAX_LEVEL <= level;
        }

        /// <summary>
        /// 指定レベルから次のレベルへ上がるために必要な経験値を返します。
        /// 既に最大レベルに到達している場合は0を返します。
        /// </summary>
        /// <param name="level">レベルアップ前のレベル</param>
        static public int GetRequiredExp( int level )
        {
            if ( IsMaxLevel( level ) ) { return 0; }

            return data[level + 1].RequiredTotalExp - data[level].RequiredTotalExp;
        }

        /// <summary>
        /// 現在のレベル・そのレベル内での取得経験値を基に、次のレベルまでに必要な残り経験値を返します。
        /// 既に最大レベルに到達している場合は0を返します。
        /// </summary>
        /// <param name="level">現在のレベル</param>
        /// <param name="currentExp">現在のレベル内で取得済みの経験値(Status.Exp)</param>
        static public int GetExpToNextLevel( int level, int currentExp )
        {
            if ( IsMaxLevel( level ) ) { return 0; }

            return Mathf.Max( 0, GetRequiredExp( level ) - currentExp );
        }
    }
}

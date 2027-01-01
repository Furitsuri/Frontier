using UnityEngine;

namespace Frontier.Entities
{
    /// <summary>
    /// 敵種別ごとの、倒れた際に必ず落とす固定のアニマ量のテーブルです。Resources/EnemyRewardData/EnemyRewardData.json から読み込みます。
    /// 配列のインデックスは PrefabRegistry.EnemyPrefabs の並びと対応する敵種別を表します
    /// (Status.PrefabIndexは CHARACTER_TAG.ENEMY の場合にこの敵種別を指します)。
    /// 実際に落とす量は、獲得したアニマの総量に応じた分を加えて、AnimaDropFormulaが求めます。
    /// </summary>
    static public class EnemyRewardData
    {
        [System.Serializable]
        public struct Data
        {
            public int BaseAnima;        // レベルによらず必ず落とす固定のアニマ量
        }

        // JsonUtility.FromJson()によるJSONデシリアライズでのみ値が設定されるフィールドのため、
        // C#コード上では代入箇所が無くCS0649(未割り当て)警告が出る。意図的なものとして抑制する。
#pragma warning disable 0649
        [System.Serializable]
        private class EnemyRewardDataContainer
        {
            public Data[] Enemies;
        }
#pragma warning restore 0649

        private const string ResourcesPath = "EnemyRewardData/EnemyRewardData";

        static public Data[] data = null;

        static EnemyRewardData()
        {
            Load();
        }

        /// <summary>
        /// Resources/EnemyRewardData/EnemyRewardData.json からテーブルを読み込みます。
        /// </summary>
        static private void Load()
        {
            var asset = Resources.Load<TextAsset>( ResourcesPath );
            if ( asset == null )
            {
                Debug.LogWarning( $"[EnemyRewardData] 敵報酬データが見つかりません: Resources/{ResourcesPath}.json" );
                return;
            }

            var container = JsonUtility.FromJson<EnemyRewardDataContainer>( asset.text );
            if ( container == null || container.Enemies == null )
            {
                Debug.LogWarning( "[EnemyRewardData] 敵報酬データの読み込みに失敗しました" );
                return;
            }

            data = container.Enemies;
        }

        /// <summary>
        /// 指定した敵種別の、レベルによらず必ず落とす固定のアニマ量を取得します。
        /// </summary>
        /// <param name="enemyPrefabIndex">敵のプレハブインデックス(Status.PrefabIndex)</param>
        static public int GetBaseAnima( int enemyPrefabIndex )
        {
            if ( !IsValidIndex( enemyPrefabIndex ) ) { return 0; }

            return data[enemyPrefabIndex].BaseAnima;
        }

        static private bool IsValidIndex( int enemyPrefabIndex )
        {
            if ( data == null || enemyPrefabIndex < 0 || data.Length <= enemyPrefabIndex )
            {
                Debug.LogWarning( $"[EnemyRewardData] 不正な敵プレハブインデックスです: {enemyPrefabIndex}" );
                return false;
            }

            return true;
        }
    }
}

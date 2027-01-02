using UnityEngine;

namespace Frontier.Entities
{
    /// <summary>
    /// 敵種別ごとの、撃破した際に獲得するアニマのテーブルです。Resources/EnemyRewardData/EnemyRewardData.json から読み込みます。
    /// 配列のインデックスは PrefabRegistry.EnemyPrefabs の並びと対応する敵種別を表します
    /// (Status.PrefabIndexは CHARACTER_TAG.ENEMY の場合にこの敵種別を指します)。
    /// 実際の獲得量は、敵のレベルに応じた分を加えて、CalcAnima()で求めます。
    /// </summary>
    static public class EnemyRewardData
    {
        [System.Serializable]
        public struct Data
        {
            public int BaseAnima;        // レベルによらず必ず獲得する固定のアニマ量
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
        /// 指定した敵を撃破した際に獲得するアニマ量を求めます(端数は切り捨て)。
        /// 種別ごとの固定量 + アニマの総量(Status.TotalAnima) × Constants.ENEMY_ANIMA_REWARD_RATE
        /// </summary>
        /// <param name="enemyStatus">撃破した敵のステータス</param>
        static public int CalcAnima( in Status enemyStatus )
        {
            if ( !IsValidIndex( enemyStatus.PrefabIndex ) ) { return 0; }

            return data[enemyStatus.PrefabIndex].BaseAnima + Mathf.FloorToInt( enemyStatus.TotalAnima * Constants.ENEMY_ANIMA_REWARD_RATE );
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

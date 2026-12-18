using Frontier.Entities;
using Frontier.Stage;
using UnityEngine;
using static Frontier.Loaders.BattleFileLoader;

#if UNITY_EDITOR

namespace Frontier.DebugTools.Battle
{
    /// <summary>
    /// 戦闘デバッグ用のデータが1つも無い場合に作成する、既定のデータです。
    /// 平坦な小さいステージに、味方1体と敵1体を、すぐに戦闘になる近い距離で向かい合わせに配置します
    /// </summary>
    public static class BattleDebugDefaultData
    {
        private const int   TileRowNum      = 8;
        private const int   TileColNum      = 8;
        private const float TileHeight      = 0.5f;
        private const TileType Tile         = TileType.Grass;

        // 味方と敵の配置位置(グリッド座標)。敵は1回の移動で味方へ届く距離に置く
        private static readonly Vector2Int PlayerPosition = new Vector2Int( 3, 2 );
        private static readonly Vector2Int EnemyPosition  = new Vector2Int( 3, 5 );

        public static BattleDebugData Create()
        {
            var data = new BattleDebugData { Stage = CreateStage() };

            // 味方・敵とも、雇用無しで戦闘へ遷移した場合の保険と同じ既定のステータスを使う
            data.Players.Add( CreateDeployData( CHARACTER_TAG.PLAYER, "Player", PlayerPosition, Direction.FORWARD, ThinkingType.BASE ) );
            data.Enemies.Add( CreateDeployData( CHARACTER_TAG.ENEMY,  "Enemy",  EnemyPosition,  Direction.BACK,    ThinkingType.AGGERESSIVE ) );

            return data;
        }

        private static StageData CreateStage()
        {
            var stage = new StageData();
            stage.Init( 0, TileRowNum, TileColNum );    // 配置フェーズを行わないため、出撃可能数は使わない

            for( int x = 0; x < TileColNum; ++x )
            {
                for( int y = 0; y < TileRowNum; ++y )
                {
                    stage.SetSaveData( x, y, new TileSaveData { IsDeployable = false, Height = TileHeight, TileType = Tile } );
                }
            }

            return stage;
        }

        private static CharacterDeployData CreateDeployData( CHARACTER_TAG tag, string name, Vector2Int position, Direction dir, ThinkingType thinkType )
        {
            var status          = DefaultCharacterStatus.CreatePlayerStatus();
            status.characterTag = tag;
            status.Name         = name;

            return new CharacterDeployData
            {
                status          = status,
                InitGridIndex   = position.x + ( position.y * TileColNum ),
                InitDir         = ( int ) dir,
                ThinkType       = ( int ) thinkType,
            };
        }
    }
}

#endif // UNITY_EDITOR

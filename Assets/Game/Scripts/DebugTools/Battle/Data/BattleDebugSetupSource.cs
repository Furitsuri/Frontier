using Frontier.Battle;
using Frontier.Entities;
using Frontier.Loaders;
using Frontier.Stage;
using System.Collections.Generic;
using static Frontier.Loaders.BattleFileLoader;

#if UNITY_EDITOR

namespace Frontier.DebugTools.Battle
{
    /// <summary>
    /// 戦闘デバッグ用のデータ(BattleDebugData)から戦闘を組み立てます
    /// </summary>
    public class BattleDebugSetupSource : IBattleSetupSource
    {
        private BattleDebugData _data = null;

        /// <summary>
        /// 現在読み込んでいるデータのファイル名
        /// </summary>
        public string FileName { get; private set; } = string.Empty;

        /// <summary>
        /// 現在のデータに配置されている味方の数
        /// </summary>
        public int PlayerCount => _data.Players.Count;

        /// <summary>
        /// 現在のデータに配置されている敵の数
        /// </summary>
        public int EnemyCount => _data.Enemies.Count;

        // 味方の配置もデータで決めているため、配置フェーズは行わない
        public bool PlacesPlayers => true;

        /// <summary>
        /// 戦闘の組み立てに使うデータを設定します
        /// </summary>
        public void SetData( BattleDebugData data, string fileName )
        {
            _data    = data;
            FileName = fileName;
        }

        public bool LoadStage( StageFileLoader stageFileLoader )
        {
            // 戦闘でステージの状態が書き換えられても元のデータが変わらないよう、複製から構築する
            var data = _data.Clone();
            stageFileLoader.Load( data.Stage, data.StageProps );

            return true;
        }

        public void LoadCharacters( BattleFileLoader btlFileLoader )
        {
            var data = _data.Clone();
            btlFileLoader.PlaceCharacters( CHARACTER_TAG.PLAYER, AssignCharacterIndices( data.Players, CHARACTER_TAG.PLAYER ) );
            btlFileLoader.PlaceCharacters( CHARACTER_TAG.ENEMY,  AssignCharacterIndices( data.Enemies, CHARACTER_TAG.ENEMY ) );
        }

        /// <summary>
        /// 陣営・キャラクター番号を、リストの並び順に振り直します。
        /// キャラクター番号は戦闘中のキャラクターの識別(CharacterKey)に使われるため、陣営内で重複しないようにする
        /// </summary>
        private static List<CharacterDeployData> AssignCharacterIndices( List<CharacterDeployData> deployDatas, CHARACTER_TAG tag )
        {
            for( int i = 0; i < deployDatas.Count; ++i )
            {
                var deployData = deployDatas[i];
                deployData.status.characterTag   = tag;
                deployData.status.characterIndex = i;
                deployDatas[i] = deployData;
            }

            return deployDatas;
        }
    }
}

#endif // UNITY_EDITOR

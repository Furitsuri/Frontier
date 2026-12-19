using Frontier.Battle;
using Frontier.DebugTools.StageEditor;
using Frontier.Entities;
using Frontier.Loaders;
using Frontier.Stage;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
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
        /// 読込・保存の後にデータが変更されているか(未保存の変更があるか)
        /// </summary>
        public bool HasUnsavedChanges { get; private set; } = false;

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
            _data               = data;
            FileName            = fileName;
            HasUnsavedChanges   = false;
        }

        /// <summary>
        /// データを変更したことを記録します(ステージ・味方・敵の編集で呼び出します)
        /// </summary>
        public void MarkDirty()
        {
            HasUnsavedChanges = true;
        }

        /// <summary>
        /// 指定のファイルを読み込み、戦闘の組み立てに使うデータとします
        /// </summary>
        /// <returns>読込の成否。失敗した場合は現在のデータのまま</returns>
        public bool LoadFrom( string fileName )
        {
            var data = BattleDebugDataStorage.Load( fileName );
            if( data == null ) { return false; }

            SetData( data, fileName );
            return true;
        }

        /// <summary>
        /// 現在のデータを指定のファイル名で保存し、以降はそのファイルを読み込んでいるものとして扱います
        /// </summary>
        /// <returns>保存の成否</returns>
        public bool SaveAs( string fileName )
        {
            if( !BattleDebugDataStorage.Save( _data, fileName ) ) { return false; }

            FileName            = fileName;
            HasUnsavedChanges   = false;
            return true;
        }

        /// <summary>
        /// 配置する StageProp のデータの複製を取得します
        /// </summary>
        public List<StagePropDataSerializer.StagePropStatusData> CloneStageProps()
        {
            return _data.Clone().StageProps;
        }

        /// <summary>
        /// 指定の陣営のキャラクターのリストを取得します
        /// </summary>
        private List<CharacterDeployData> GetCharacters( BattleDebugData data, CHARACTER_TAG tag )
        {
            return tag == CHARACTER_TAG.PLAYER ? data.Players : data.Enemies;
        }

        /// <summary>
        /// 配置する全キャラクターのデータの複製を、味方・敵の順で取得します
        /// </summary>
        public List<CharacterDeployData> CloneCharacters()
        {
            var data = _data.Clone();

            return data.Players.Concat( data.Enemies ).ToList();
        }

        /// <summary>
        /// キャラクター編集の結果をデータへ反映します
        /// </summary>
        /// <param name="characters">編集後の全キャラクター(陣営は各データの characterTag で判別します)</param>
        public void ApplyCharacterEdit( IEnumerable<CharacterDeployData> characters )
        {
            _data.Players.Clear();
            _data.Enemies.Clear();
            foreach( var character in characters )
            {
                GetCharacters( _data, character.status.characterTag ).Add( character );
            }

            // 編集側と装備スキルの配列を共有しないよう、シリアライズを経由して複製しておく
            _data = _data.Clone();
            MarkDirty();
        }

        /// <summary>
        /// ステージ編集の結果をデータへ反映します。
        /// 列数・行数の変更に伴うキャラクターの置き直しは編集側で行われるため、ApplyCharacterEdit で反映してください
        /// </summary>
        /// <param name="editedStage">編集したステージ</param>
        /// <param name="stageProps">編集後の StageProp</param>
        public void ApplyStageEdit( StageData editedStage, IEnumerable<StagePropDataSerializer.StagePropStatusData> stageProps )
        {
            editedStage.SetupSaveData();
            _data.Stage         = JsonUtility.FromJson<StageData>( JsonUtility.ToJson( editedStage ) );
            _data.StageProps    = new List<StagePropDataSerializer.StagePropStatusData>( stageProps );

            MarkDirty();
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

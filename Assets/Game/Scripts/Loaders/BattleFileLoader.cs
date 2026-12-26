using Frontier.Battle;
using Frontier.Combat;
using Frontier.Combat.Skill;
using Frontier.Entities;
using Frontier.Registries;
using UnityEngine;
using UnityEngine.Serialization;
using System;
using System.IO;
using System.Collections.Generic;
using Newtonsoft.Json;
using Zenject;

namespace Frontier.Loaders
{
    public class BattleFileLoader : MonoBehaviour
    {
        [Header( "各味方キャラクターのパラメータ参照先" )]
        [FormerlySerializedAs( "PlayerParamFilePath" )]
        [SerializeField] public string[] AllyParamFilePath;

        [Header( "近接攻撃時のカメラパラメータの参照先" )]
        [SerializeField] public string CloseAtkCameraParamFilePath;

        [Header( "遠隔攻撃時のカメラパラメータの参照先" )]
        [SerializeField] public string RangedAtkCameraParamFilePath;

        [Inject] private BattleRoutineController _btlRtnCtrl = null;
        [Inject] private CharacterFactory _characterFactory = null;
        [Inject] private FilePathRegistry _filePathReg      = null;

        /// <summary>
        /// キャラクターの配置データです。基礎パラメータは Status に集約し、
        /// 配置時にのみ必要となる要素(初期座標・向き・思考タイプ)だけをここに追加します。
        /// InterceptType・InterceptGroupId は、思考タイプがINTERCEPTである場合にのみ参照されます。
        /// </summary>
        [Serializable]
        public struct CharacterDeployData
        {
            public Status status;
            public int InitGridIndex;
            public int InitDir;
            public int ThinkType;
            public int InterceptType;
            public int InterceptGroupId;
        }

        [System.Serializable]
        public class AllyParamContainer
        {
            public CharacterDeployData[] CharacterStatus;
        }

        [System.Serializable]
        public class CharacterStatusContainer
        {
            public CharacterDeployData[] CharacterStatuses;
        }

        [System.Serializable]
        public class CameraParamContainer
        {
            public List<BattleCameraController.CameraParamData[]> CameraParams;
        }

        /// <summary>
        /// 該当ステージの全キャラクター情報をロードし、バトルマネージャ上に設置します
        /// </summary>
        /// <param name="stageName">ステージ名(FilePathRegistry.StageNamesの要素)</param>
        public void CharacterLoad( string stageName )
        {
            List<string>[] ParamFilePaths = new List<string>[]
            {
                new List<string>(AllyParamFilePath),
                new List<string> { _filePathReg.GetEnemyParamFilePath( stageName ) },
                new List<string> { _filePathReg.GetOtherParamFilePath( stageName ) },
            };

            // 味方は既に生成されているためスキップ
            for( int i = ( int ) CHARACTER_TAG.ALLY + 1; i < ( int ) CHARACTER_TAG.NUM; ++i )
            {
                if( ParamFilePaths[i].Count <= 0 ) continue;
                // そのステージに該当陣営のキャラクターが配置されていない場合はスキップ
                if( !File.Exists( ParamFilePaths[i][0] ) ) continue;

                // JSONファイルの読み込み
                string json = File.ReadAllText( ParamFilePaths[i][0] );
                // JSONデータのデシリアライズ
                var dataContainer = JsonUtility.FromJson<CharacterStatusContainer>( json );
                if( dataContainer == null ) { return; }

                PlaceCharacters( ( CHARACTER_TAG ) i, dataContainer.CharacterStatuses );
            }
        }

        /// <summary>
        /// 配置データからキャラクターを生成し、戦闘に配置します
        /// </summary>
        /// <param name="tag">生成するキャラクターの陣営</param>
        /// <param name="deployDatas">配置データ</param>
        public void PlaceCharacters( CHARACTER_TAG tag, IEnumerable<CharacterDeployData> deployDatas )
        {
            foreach( var deployData in deployDatas )
            {
                int prefabIndex = deployData.status.PrefabIndex;
                Character chara = _characterFactory.CreateCharacter( tag, prefabIndex, deployData );
                if( null == chara ) { continue; }

                WarnUnequipableSkills( chara.GetStatusRef );

                _btlRtnCtrl.BtlCharaCdr.AddCharacterToList( chara, deployData.InitGridIndex, ( Direction ) deployData.InitDir );
            }
        }

        /// <summary>
        /// 種別(ジョブ)の条件に合わないスキルが配置データに設定されている場合に、警告を出力します(装備は変更しません)
        /// </summary>
        private void WarnUnequipableSkills( in Status status )
        {
            var activeSkills  = new List<ActiveSkillID>();
            var passiveSkills = new List<PassiveSkillID>();
            status.CollectUnequipableSkills( activeSkills, passiveSkills );
            if( activeSkills.Count + passiveSkills.Count <= 0 ) { return; }

            Debug.LogWarning( $"[BattleFileLoader] 種別の条件では装備出来ないスキルが設定されています: Tag={status.characterTag} PrefabIndex={status.PrefabIndex} CharacterIndex={status.characterIndex} " +
                $"スキル=[{string.Join( ", ", activeSkills )}] パッシブ=[{string.Join( ", ", passiveSkills )}]" );
        }

        /// <summary>
        /// カメラのパラメータを読み込みます
        /// </summary>
        public void LoadCameraParams( BattleCameraController cameraController )
        {
            string json = File.ReadAllText( CloseAtkCameraParamFilePath );
            var dataContainer = JsonConvert.DeserializeObject<CameraParamContainer>( json );
            if( dataContainer == null ) return;
            List<BattleCameraController.CameraParamData[]> closeParams = dataContainer.CameraParams;

            json = File.ReadAllText( RangedAtkCameraParamFilePath );
            dataContainer = JsonConvert.DeserializeObject<CameraParamContainer>( json );
            if( dataContainer == null ) return;
            List<BattleCameraController.CameraParamData[]> rangedParams = dataContainer.CameraParams;

            cameraController.SetCameraParamDatas( closeParams, rangedParams );
        }

        /// <summary>
        /// 指定スキルのカメラパラメータを読み込みます。データファイルが存在しない場合は null を返します
        /// (＝そのスキルにはまだカメラ演出用データが用意されていない、という扱いになります)。
        /// </summary>
        public List<BattleCameraController.CameraParamData[]> LoadSkillCameraParams( ActiveSkillID skillID )
        {
            string path = _filePathReg.GetSkillCameraParamFilePath( skillID );
            if( !File.Exists( path ) ) { return null; }

            string json = File.ReadAllText( path );
            var dataContainer = JsonConvert.DeserializeObject<CameraParamContainer>( json );
            return dataContainer?.CameraParams;
        }

#if DEVELOPMENT_BUILD || UNITY_EDITOR
        /// <summary>
        /// デバッグ用にユニットを生成します
        /// </summary>
        public void DebugBattleLoadUnit( int prefabIndex, ref Status param )
        {
            if( param.characterTag == CHARACTER_TAG.ALLY )
            {
                Ally ally = _characterFactory.CreateCharacter( CHARACTER_TAG.ALLY, prefabIndex ) as Ally;
                if( ally == null ) { return; }

                ally.Init();
                ally.GetStatusRef = param;

                _btlRtnCtrl.BtlCharaCdr.AddCharacterToList( ally, 0, Direction.NONE );
            }
            else
            {
                Enemy enemy = _characterFactory.CreateCharacter( CHARACTER_TAG.ENEMY, prefabIndex ) as Enemy;
                if( enemy == null ) { return; }

                enemy.Init();
                enemy.GetStatusRef = param;

                _btlRtnCtrl.BtlCharaCdr.AddCharacterToList( enemy, 0, Direction.NONE );
            }
        }
#endif  // DEVELOPMENT_BUILD || UNITY_EDITOR
    }
}
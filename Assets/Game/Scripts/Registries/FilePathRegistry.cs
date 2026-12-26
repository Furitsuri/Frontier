using Frontier.Combat;
using System.IO;
using UnityEngine;
using UnityEngine.Serialization;

namespace Frontier.Registries
{
    public class FilePathRegistry : MonoBehaviour
    {
        [Header( "各ステージデータの参照先" )]
        [SerializeField] private string[] _stageNames;

        [Header( "各味方キャラクターのパラメータ参照先" )]
        [FormerlySerializedAs( "_playerParamFilePath" )]
        [SerializeField] private string[] _allyParamFilePath;

        [Header( "フィールドデータのID一覧" )]
        [SerializeField] private string[] _fieldIds;

        [Header( "近接攻撃時のカメラパラメータの参照先" )]
        [SerializeField] private string _closeAtkCameraParamFilePath;

        [Header( "遠隔攻撃時のカメラパラメータの参照先" )]
        [SerializeField] private string _rangedAtkCameraParamFilePath;

        public string[] StageNames  => _stageNames;
        public string[] FieldIds    => _fieldIds;
        public string[] AllyParamFilePath => _allyParamFilePath;
        public string CloseAtkCameraParamFilePath => _closeAtkCameraParamFilePath;
        public string RangedAtkCameraParamFilePath => _rangedAtkCameraParamFilePath;

        /// <summary>
        /// 指定ステージの敵キャラクターパラメータファイルのパスを、ステージ名から導出して取得します
        /// </summary>
        public string GetEnemyParamFilePath( string stageName ) => BuildCharacterDataPath( stageName, "Enemy" );

        /// <summary>
        /// 指定ステージの第三軍勢キャラクターパラメータファイルのパスを、ステージ名から導出して取得します
        /// </summary>
        public string GetOtherParamFilePath( string stageName ) => BuildCharacterDataPath( stageName, "Other" );

        /// <summary>
        /// 指定スキルのカメラパラメータファイルのパスを、SkillIDから導出して取得します。
        /// スキルごとにInspectorへ個別のパスを設定する必要がないよう、SkillID名から一意に導出する方式にしています。
        /// </summary>
        public string GetSkillCameraParamFilePath( ActiveSkillID skillID ) =>
            Path.Combine( "Assets", "Resources", "CameraData", "Skills", $"Frontier_Skill_CameraParam_{skillID}.json" );

        // ステージ名を冠にしたディレクトリ・ファイル名を組み立てる。
        // _enemyParamFilePath/_otherParamFilePath を個別配列として持つと、_stageNamesとのインデックス対応が崩れるため、
        // ステージ名から一意に導出する方式に統一している。
        private string BuildCharacterDataPath( string stageName, string characterTagName )
        {
            return Path.Combine(
                "Assets", "Resources", "CharactersData", stageName,
                $"Frontier_{stageName}_CharacterData_{characterTagName}.json" );
        }
    }
}
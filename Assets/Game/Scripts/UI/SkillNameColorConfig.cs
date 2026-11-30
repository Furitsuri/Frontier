using Frontier.Combat;
using UnityEngine;
using UnityEngine.Serialization;

namespace Frontier.UI
{
    /// <summary>
    /// スキル名の表示色の設定です(デザイナーがInspector上で調整するためのアセット)。
    /// スキル名を表示する全ての枠(SkillBoxUI)から、Resources.Load で読み込んで参照されます。
    /// 回復系・布石のスキルは、使用出来る場面に関わらずそれぞれの色で表示します。
    /// </summary>
    [CreateAssetMenu( fileName = "SkillNameColorConfig", menuName = "Frontier/UI/SkillNameColorConfig" )]
    public class SkillNameColorConfig : ScriptableObject
    {
        // Resources配下からの読み込みパス
        public const string RESOURCE_PATH = "Config/SkillNameColorConfig";

        [Header( "使用出来る場面ごとの色" )]
        [FormerlySerializedAs( "_attackColor" )]
        [SerializeField] private Color _ownPhaseColor   = Color.red;                        // 自フェーズ
        [FormerlySerializedAs( "_defenceColor" )]
        [SerializeField] private Color _otherPhaseColor = new Color( 0.1f, 0.6f, 1.0f );    // 自フェーズ以外
        [SerializeField] private Color _passiveColor    = Color.yellow;                     // パッシブスキル

        [Header( "スキルの種類ごとの色(使用出来る場面よりも優先)" )]
        [SerializeField] private Color _healColor       = Color.green;                      // 回復系
        [SerializeField] private Color _groundworkColor = new Color( 0.75f, 0.4f, 1.0f );   // 布石

        /// <summary>
        /// 指定のスキルのスキル名の色を取得します
        /// </summary>
        public Color GetColor( in ActiveSkillsData.Data skillData )
        {
            if( ActionType.HEAL == skillData.ActionType ) { return _healColor; }
            if( ActionType.GROUNDWORK == skillData.ActionType ) { return _groundworkColor; }

            return GetColor( skillData.SituationType );
        }

        /// <summary>
        /// 使用出来る場面に対応するスキル名の色を取得します
        /// </summary>
        public Color GetColor( SituationType situationType )
        {
            switch( situationType )
            {
                case SituationType.OTHER_PHASE: return _otherPhaseColor;
                default:                    return _ownPhaseColor;
            }
        }

        /// <summary>
        /// パッシブスキルのスキル名の色を取得します
        /// </summary>
        public Color GetPassiveColor() => _passiveColor;
    }
}

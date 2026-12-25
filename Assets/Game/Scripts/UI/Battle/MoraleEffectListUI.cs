using System;
using TMPro;
using UnityEngine;

namespace Frontier.UI
{
    /// <summary>
    /// 1つの陣営に士気レベルによって生じている効果を、アイコンと値の行で縦に並べて表示します。
    /// 並び順・アイコン・大きさはプレハブ側で設定し、表示しない行の分は、親のLayoutGroupによって上に詰められます。
    /// </summary>
    public class MoraleEffectListUI : MonoBehaviour
    {
        /// <summary>
        /// 1つの効果の行です
        /// </summary>
        [Serializable]
        private struct Row
        {
            public MoraleEffectRowType Type;
            [Tooltip( "行のルート。効果が無い間は非表示になります" )]
            public GameObject Root;
            [Tooltip( "効果の値" )]
            public TextMeshProUGUI ValueText;
        }

        [SerializeField] private Row[] _rows = Array.Empty<Row>();

        /// <summary>
        /// 指定した種類の効果を表示します
        /// </summary>
        public void Show( MoraleEffectRowType type, string text, Color color )
        {
            var row = GetRow( type );
            row.ValueText.text  = text;
            row.ValueText.color = color;
            row.Root.SetActive( true );
        }

        /// <summary>
        /// 指定した種類の効果を非表示にします
        /// </summary>
        public void Hide( MoraleEffectRowType type ) => GetRow( type ).Root.SetActive( false );

        private Row GetRow( MoraleEffectRowType type ) => Array.Find( _rows, row => row.Type == type );
    }

    /// <summary>
    /// 士気レベルの効果の一覧(MoraleEffectListUI)に表示する行の種類です
    /// </summary>
    public enum MoraleEffectRowType
    {
        ATK = 0,                // 攻撃力の倍率
        DEF,                    // 防御力の倍率
        SKILL_GAUGE_RECOVERY,   // スキルゲージ回復量の増減
        COOPERATIVE,            // 1回の連携に参加出来る人数
    }
}

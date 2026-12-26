using Frontier.Combat;
using Frontier.Combat.Skill;
using Frontier.Entities;
using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Zenject;

namespace Frontier.UI
{
    public class CharacterParameterUI : UiMonoBehaviour
    {
        [SerializeField] public int _layerMaskIndex = 0;
        [SerializeField] public float _cameraAngleY;
        [SerializeField] public float BlinkingDuration;
        [Tooltip( "レベルの表示。未設定のウィンドウでは何も表示しません" )]
        [SerializeField] public TextMeshProUGUI TMPLevelValue;
        [SerializeField] public TextMeshProUGUI TMPMaxHPValue;
        [SerializeField] public TextMeshProUGUI TMPCurHPValue;
        [SerializeField] public TextMeshProUGUI TMPAtkValue;
        [SerializeField] public TextMeshProUGUI TMPDefValue;
        [SerializeField] public TextMeshProUGUI TMPMovValue;
        [SerializeField] public TextMeshProUGUI TMPJmpValue;
        [SerializeField] public TextMeshProUGUI TMPAddAtkValue;
        [SerializeField] public TextMeshProUGUI TMPAddDefValue;
        [SerializeField] public TextMeshProUGUI TMPDiffHPValue;
        [SerializeField] public TextMeshProUGUI TMPSkillGaugeRecoveryValue;
        [SerializeField] public TextMeshProUGUI TMPExpValue;
        [SerializeField] public TextMeshProUGUI TMPStatusPointValue;
        [SerializeField] public RawImage TargetImage;
        [Header( "TargetImageと同サイズのマスク内に配置する、キャラクター切替スライド演出専用のRawImage(未使用のシーンではnullで構いません)" )]
        [SerializeField] public RawImage IncomingTargetImage;
        [SerializeField] public RawImage SkillGaugeElemImage;
        [SerializeField] public RectTransform PanelTransform;
        [SerializeField] public SkillBoxUI[] SkillBoxes;

        [Header( "攻撃力・防御力の文字色(通常/パッシブスキルによる補正がかかっている場合)" )]
        [Tooltip( "予測ダメージで倒される場合に、ウィンドウ全体を覆って色味を変える表示(ウィンドウの最前面に置く子オブジェクト)。" +
                  "色・不透明度はオブジェクト側で設定します。未設定のウィンドウでは何も表示しません" )]
        [SerializeField] public GameObject DefeatPreviewOverlay;
        [SerializeField] public Color NormalValueColor          = Color.white;
        [SerializeField] public Color PassiveBuffedValueColor   = Color.yellow;

        [Header( "士気やスキル等による補正がかかっている値の文字色(補正値がプラス/マイナスの場合)" )]
        [SerializeField] public Color PlusModifierColor         = new Color( 0.125f, 1f, 0f );
        [SerializeField] public Color MinusModifierColor        = new Color( 1f, 0.35f, 0.3f );

        private Color? _skillGaugeRecoveryNormalColor = null;   // スキルゲージ回復量の、補正が無い場合の文字色(プレハブで設定した色)

        /// <summary>
        /// このUIのルートに付いている背景Image。勢力に応じた色はBattleRoutinePresenter側で決定し、
        /// このプロパティ経由でscriptから適用する(Hierarchy側では色を設定しない)
        /// </summary>
        public Image Background { get; private set; }

        /// <summary>
        /// 攻撃力の値を表示します。isPassiveBuffedがtrueの場合は、パッシブスキルによる補正がかかっていることを文字色で示します。
        /// 士気による補正(modifier)がある場合は、「15(+5)」の形式と補正の文字色を優先します。
        /// </summary>
        public void SetAtkValue( int value, int modifier, bool isPassiveBuffed ) => SetStatValue( TMPAtkValue, value, modifier, isPassiveBuffed );

        /// <summary>
        /// 防御力の値を表示します(SetAtkValueと同様)。
        /// </summary>
        public void SetDefValue( int value, int modifier, bool isPassiveBuffed ) => SetStatValue( TMPDefValue, value, modifier, isPassiveBuffed );

        /// <summary>
        /// スキルゲージの回復量を表示します。補正(modifier)がある場合は「4(+1)」の形式と補正の文字色で示します。
        /// </summary>
        public void SetSkillGaugeRecoveryValue( int value, int modifier )
        {
            _skillGaugeRecoveryNormalColor ??= TMPSkillGaugeRecoveryValue.color;

            SetModifiableValue( TMPSkillGaugeRecoveryValue, value, modifier, $"+ {value}", _skillGaugeRecoveryNormalColor.Value );
        }

        /// <summary>
        /// 補正値の符号に応じた文字色を取得します
        /// </summary>
        public Color GetModifierColor( int modifier ) => ( modifier < 0 ) ? MinusModifierColor : PlusModifierColor;

        private void SetStatValue( TextMeshProUGUI text, int value, int modifier, bool isPassiveBuffed )
        {
            SetModifiableValue( text, value, modifier, $"{value}", isPassiveBuffed ? PassiveBuffedValueColor : NormalValueColor );
        }

        /// <summary>
        /// 補正がかかり得る値を表示します。補正がある場合は「補正後の値(補正値)」の形式で、補正値の符号に応じた文字色にします。
        /// </summary>
        /// <param name="value">補正前の値</param>
        /// <param name="modifier">補正値(0の場合は補正無し)</param>
        /// <param name="unmodifiedText">補正が無い場合の表記</param>
        /// <param name="unmodifiedColor">補正が無い場合の文字色</param>
        private void SetModifiableValue( TextMeshProUGUI text, int value, int modifier, string unmodifiedText, Color unmodifiedColor )
        {
            bool isModified = modifier != 0;
            text.text  = isModified ? $"{value + modifier}({modifier:+0;-0})" : unmodifiedText;
            text.color = isModified ? GetModifierColor( modifier ) : unmodifiedColor;
        }

        /// <summary>
        /// 予測ダメージで倒される場合の、ウィンドウ全体の色味の表示・非表示を切り替えます
        /// </summary>
        public void SetDefeatPreviewActive( bool isActive )
        {
            if( null == DefeatPreviewOverlay || DefeatPreviewOverlay.activeSelf == isActive ) { return; }

            DefeatPreviewOverlay.SetActive( isActive );
        }

        /// <summary>
        /// テキストの色を反映します
        /// </summary>
        /// <param name="changeHP">HPの変動量</param>
        public void ApplyTextColor( int changeHP )
        {
            if( changeHP < 0 )
            {
                TMPDiffHPValue.color = Color.red;
            }
            else if( 0 < changeHP )
            {
                TMPDiffHPValue.color = Color.green;
            }
        }

        public override void Setup()
        {
            base.Setup();

            Background = GetComponent<Image>();

            foreach( var item in SkillBoxes )
            {
                item.Setup();
            }
        }
    }
}
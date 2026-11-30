using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Frontier.Combat;
using Frontier.Entities;
using Frontier.UI;

namespace Frontier
{
    public sealed class SkillBoxUI : UIMonoBehaviourIncludingText, ITooltipContent
    {
        [SerializeField] private TextMeshProUGUI TMPSkillName;
        [SerializeField] private RectTransform PanelTransform;
        [SerializeField] private RawImage SkillGaugeElemImage;
        [SerializeField] private Image CurtainImage;
        [SerializeField] private GameObject CursorFrame;

        private string _tooltipText;
        private ColorFlicker<ImageColorAdapter> _imageFlicker;
        private List<RawImage> _skillGaugeElems;
        private Image _uiImage;
        private Color _initialColor;

        /// <summary>
        /// OnEnableでEnableRefreshText()を呼び出さないため、空実装にしています。
        /// </summary>
        void OnEnable() { }

        public void UpdateImageFlick()
        {
            _imageFlicker.UpdateFlick();
        }

        public void ApplySkill( Character chara, int skillIdx )
        {
            ApplySkill( chara.GetEquipSkillID( skillIdx ) );
        }

        /// <summary>
        /// 指定したSkillIDの内容を表示します。無効なSkillIDの場合はゲームオブジェクト自体を非表示にします
        /// (戦闘中のパラメータ表示等、未装備のスキル枠を詰めて表示したい場面向け)。
        /// 装備スキル設定画面のように、空枠であっても選択できるよう表示を維持したい場合はApplySkillForEditingを使用してください。
        /// </summary>
        public void ApplySkill( ActiveSkillID skillID )
        {
            bool isValid = ActiveSkillsData.IsValidSkill( skillID );
            gameObject.SetActive( isValid );
            if( !isValid ) { return; }

            ApplySkillContent( skillID );
        }

        /// <summary>
        /// 指定したSkillIDの内容を表示します。ApplySkillと異なり、無効なSkillID(未装備枠)の場合も
        /// ゲームオブジェクトは非表示にせず、空枠として表示します(装備スキル設定画面で、
        /// 未装備の枠にもカーソルを合わせて新しくスキルを装備できるようにするため)。
        /// </summary>
        public void ApplySkillForEditing( ActiveSkillID skillID )
        {
            gameObject.SetActive( true );

            if( !ActiveSkillsData.IsValidSkill( skillID ) )
            {
                ApplyEmptyContent();
                return;
            }

            ApplySkillContent( skillID );
        }

        /// <summary>
        /// ApplySkillのパッシブスキル版です。無効なPassiveSkillID(未装備枠)の場合はゲームオブジェクトを非表示にします。
        /// </summary>
        public void ApplyPassiveSkill( PassiveSkillID skillID )
        {
            bool isValid = PassiveSkillsData.IsValidSkill( skillID );
            gameObject.SetActive( isValid );
            if( !isValid ) { return; }

            ApplyPassiveSkillContent( skillID );
        }

        /// <summary>
        /// ApplySkillForEditingのパッシブスキル版です。コスト表示には装備コストを表示します。
        /// </summary>
        public void ApplyPassiveSkillForEditing( PassiveSkillID skillID )
        {
            gameObject.SetActive( true );

            if( !PassiveSkillsData.IsValidSkill( skillID ) )
            {
                ApplyEmptyContent();
                return;
            }

            ApplyPassiveSkillContent( skillID );
        }

        private void ApplyPassiveSkillContent( PassiveSkillID skillID )
        {
            var skillData   = PassiveSkillsData.data[( int ) skillID];
            _textKey        = skillData.ExplainTextKey;
            SetSkillName( skillData.Name, GetSkillNameColorConfig()?.GetPassiveColor() ?? Color.white );
            SetTooltipText( _textKey );
            ShowSkillCostImage( skillData.Cost );

            EnableRefreshText();
        }

        /// <summary>
        /// 固有スキルの内容を表示します。無効なUniqueSkillID(固有スキルが無い種別)の場合はゲームオブジェクトを非表示にします。
        /// 固有スキルはコストを一切持たないため、コストがあるかのように見えないよう、コスト表示の枠ごと非表示にします。
        /// </summary>
        public void ApplyUniqueSkill( UniqueSkillID skillID )
        {
            bool isValid = UniqueSkillsData.IsValidSkill( skillID );
            gameObject.SetActive( isValid );
            if( !isValid ) { return; }

            var skillData   = UniqueSkillsData.data[( int ) skillID];
            _textKey        = skillData.ExplainTextKey;
            // 性質は常時効果のため、スキル名の色はパッシブスキルと同じにする
            SetSkillName( skillData.Name, GetSkillNameColorConfig()?.GetPassiveColor() ?? Color.white );
            SetTooltipText( _textKey );
            ShowSkillCostImage( 0 );
            SetCostPanelVisible( false );

            EnableRefreshText();
        }

        /// <summary>
        /// 未装備の空枠として表示します。
        /// </summary>
        private void ApplyEmptyContent()
        {
            // _textKeyも明示的にクリアする。ApplySkillForEditingは同一インスタンスが枠の使い回しで
            // 再利用されるため、ここを省略すると直後のEnableRefreshText()が古い_textKeyを読み直し、
            // 前に表示していたスキルの説明文でツールチップを上書きしてしまう。
            _textKey = LocKey.None;
            SetSkillName( "", GetSkillNameColorConfig()?.GetColor( SituationType.OWN_PHASE ) ?? Color.white );
            SetTooltipText( LocKey.None );
            ShowSkillCostImage( 0 );
            EnableRefreshText();
        }

        private void ApplySkillContent( ActiveSkillID skillID )
        {
            var skillData      = ActiveSkillsData.data[( int ) skillID];
            string skillName   = skillData.Name;
            _textKey           = skillData.ExplainTextKey;
            SetSkillName( skillName, ResolveSkillNameColor( skillData ) );
            SetTooltipText( _textKey );
            ShowSkillCostImage( skillData.Cost );

            EnableRefreshText();
        }

        public void SetUsing()
        {
            _uiImage.color = Color.white;
        }

        /// <summary>
        /// この枠の背景色(基準色)を設定します。SetFlickEnabled(false)等での復帰先にもなるため、
        /// _initialColorも合わせて更新します。
        /// </summary>
        public void SetBaseColor( Color color )
        {
            _uiImage.color = color;
            _initialColor  = color;
        }

        private static readonly Vector3 CURSOR_HIGHLIGHT_SCALE = new Vector3( 1.1f, 1.1f, 1.1f );

        /// <summary>
        /// カーソルが現在この項目を指しているかどうかを見た目(外枠、及び任意で拡大表示)で示します。
        /// scaleUpをfalseにすると拡大表示を行わず、外枠のみで示します(装備スキル設定画面のように、
        /// 枠のサイズを他の要因(初期スケール等)で固定しておきたい場面向け)。
        /// </summary>
        public void SetCursorHighlighted( bool isHighlighted, bool scaleUp = true )
        {
            if( scaleUp )
            {
                transform.localScale = isHighlighted ? CURSOR_HIGHLIGHT_SCALE : Vector3.one;
            }

            // CursorFrameは未アサインの場合があり、その際はUnityの「フェイクnull」参照になるため、
            // ?.(null条件演算子)ではなく!=nullで判定する(?.は生のC#参照比較になり、
            // 未アサイン状態を正しくnull扱いできずSetActive呼び出しで例外になるため)。
            if( CursorFrame != null ) { CursorFrame.SetActive( isHighlighted ); }
        }

        /// <summary>
        /// 拝啓イメージのカラーをフリックするか否かを設定します
        /// </summary>
        /// <param name="enabled">フリックのON・OFF</param>
        public void SetFlickEnabled( bool enabled )
        {
            _imageFlicker.setEnabled( enabled );

            // 選択から外された場合は色を元に戻す
            if( !enabled )
            {
                _uiImage.color = _initialColor;
            }
        }

        /// <summary>
        /// スキル使用の可否を示します
        /// </summary>
        /// <param name="useable">使用の可否</param>
        public void SetUseableOrNot( bool useable )
        {
            if( useable )
            {
                CurtainImage.color = new Color( 0, 0, 0, 0 );
            }
            else
            {
                CurtainImage.color = new Color( 0, 0, 0, 0.75f );
            }
        }

        /// <summary>
        /// フリック描画を停止します
        /// </summary>
        public void StopFlick()
        {
            _imageFlicker.StopFlickOnStart();
        }

        // スキル名の表示色の設定(全ての枠で共有するため、初回の参照時に一度だけ読み込む)
        private static SkillNameColorConfig _skillNameColorConfig = null;
        private static bool _isSkillNameColorConfigLoaded         = false;

        /// <summary>
        /// スキル名の表示色の設定を取得します。設定アセットが見つからない場合はnullを返します
        /// </summary>
        private static SkillNameColorConfig GetSkillNameColorConfig()
        {
            if( !_isSkillNameColorConfigLoaded )
            {
                _isSkillNameColorConfigLoaded   = true;
                _skillNameColorConfig           = Resources.Load<SkillNameColorConfig>( SkillNameColorConfig.RESOURCE_PATH );
                if( null == _skillNameColorConfig )
                {
                    Debug.LogError( $"[SkillBoxUI] スキル名の表示色の設定が見つかりません: Resources/{SkillNameColorConfig.RESOURCE_PATH}" );
                }
            }

            return _skillNameColorConfig;
        }

        /// <summary>
        /// スキルの種類と使用出来る場面から、スキル名の色を決定します(色の値は設定アセットで調整します)。
        /// 設定アセットが見つからない場合は白で表示します
        /// </summary>
        private static Color ResolveSkillNameColor( in ActiveSkillsData.Data skillData )
        {
            var config = GetSkillNameColorConfig();
            return ( null != config ) ? config.GetColor( skillData ) : Color.white;
        }

        /// <summary>
        /// スキル名テキストを設定します
        /// </summary>
        /// <param name="name">設定するスキル名</param>
        /// <param name="color">スキル名の色</param>
        private void SetSkillName( string name, Color color )
        {
            // SkillsData側で名前が未設定(null)のスキルでも表示自体はクラッシュさせない
            TMPSkillName.text = name?.Replace( "_", Environment.NewLine ) ?? "";
            TMPSkillName.color = color;
        }

        /// <summary>
        /// スキルのコストをUIで表示します
        /// </summary>
        /// <param name="cost">スキルコスト</param>
        private void ShowSkillCostImage( int cost )
        {
            // 固有スキル表示(ApplyUniqueSkill)で非表示にした枠も、コストを持つスキルの表示時は元に戻す
            SetCostPanelVisible( true );

            // スキルゲージの表示
            for( int i = 0; i < Constants.SKILL_GAUGE_MAX; ++i )
            {
                var elem = _skillGaugeElems[i];

                elem.gameObject.SetActive( i < cost );
                elem.color = Color.green;
            }
        }

        /// <summary>
        /// コスト表示の枠(ゲージの目盛りを並べるパネル)の表示・非表示を切り替えます。
        /// </summary>
        private void SetCostPanelVisible( bool visible )
        {
            if( PanelTransform != null ) { PanelTransform.gameObject.SetActive( visible ); }
        }

        public override void Setup()
        {
            LazyInject.GetOrCreate( ref _skillGaugeElems, () => new List<RawImage>( Constants.SKILL_GAUGE_MAX ) );
            LazyInject.GetOrCreate( ref _uiImage, () => GetComponent<Image>() );
            LazyInject.GetOrCreate( ref _imageFlicker, () => new ColorFlicker<ImageColorAdapter>( new ImageColorAdapter( _uiImage ) ) );

            _initialColor = _uiImage.color;

            if( 0 < _skillGaugeElems.Count ) { return; }

            for( int i = 0; i < Constants.SKILL_GAUGE_MAX; ++i )
            {
                var elem = Instantiate( SkillGaugeElemImage );
                _skillGaugeElems.Add( elem );
                elem.gameObject.SetActive( false );
                elem.transform.SetParent( PanelTransform, false );
            }
        }

        #region ITooltipContent implementation

        public void SetTooltipText( LocKey textKey )
        {
            // SkillsData側で説明文キーが未設定(None)のスキルでも表示自体はクラッシュさせない
            _tooltipText = textKey == LocKey.None ? "" : _localization.Get( textKey );
        }

        public string GetTooltipText()
        {
            return _tooltipText;
        }

        public RectTransform GetRectTransform()
        {
            return this.GetComponent<RectTransform>();
        }

        #endregion  // ITooltipContent implementation

        #region ILocalizedText implementation

        public override void RefreshText()
        {
            // スキル名はローカライズ対象外のため、何もしない

            SetTooltipText( _textKey );
        }

        #endregion  // ILocalizedText implementation
    }
}
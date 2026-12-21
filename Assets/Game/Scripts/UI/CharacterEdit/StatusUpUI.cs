using TMPro;
using UnityEngine;
using Zenject;

namespace Frontier.UI
{
    /// <summary>
    /// キャラクター編集画面から遷移するステータス上昇画面の見た目のみを担当するView。
    /// LevelUpUIを踏襲しつつ、レベル・所持ポイント・次のレベルに必要なポイントの表示は
    /// 現在/割り振り後のStatusPoint表示に置き換え、能力値もMaxHP/Atk/Defに加えて
    /// MoveRange/JumpForce/MaxSkillGaugeの6種を対象とする(各行に1ポイント上げるために
    /// 必要なStatusPointの表示を追加する)。
    /// 開閉・選択状態・割り振りの判断はStatusUpPresenterが行い、このクラスは表示指示を
    /// 受けて反映するだけに留める。
    /// </summary>
    public class StatusUpUI : UiMonoBehaviour
    {
        [Header( "SP(現在/仮)" )]
        [SerializeField] private TextMeshProUGUI _spCurrentText;
        [SerializeField] private TextMeshProUGUI _spTentativeText;

        [Header( "MaxHP行(ラベル/現在値/仮の値/必要SP)" )]
        [SerializeField] private TextMeshProUGUI _maxHpLabelText;
        [SerializeField] private TextMeshProUGUI _maxHpCurrentText;
        [SerializeField] private TextMeshProUGUI _maxHpTentativeText;
        [SerializeField] private TextMeshProUGUI _maxHpCostText;

        [Header( "Atk行(ラベル/現在値/仮の値/必要SP)" )]
        [SerializeField] private TextMeshProUGUI _atkLabelText;
        [SerializeField] private TextMeshProUGUI _atkCurrentText;
        [SerializeField] private TextMeshProUGUI _atkTentativeText;
        [SerializeField] private TextMeshProUGUI _atkCostText;

        [Header( "Def行(ラベル/現在値/仮の値/必要SP)" )]
        [SerializeField] private TextMeshProUGUI _defLabelText;
        [SerializeField] private TextMeshProUGUI _defCurrentText;
        [SerializeField] private TextMeshProUGUI _defTentativeText;
        [SerializeField] private TextMeshProUGUI _defCostText;

        [Header( "MoveRange行(ラベル/現在値/仮の値/必要SP)" )]
        [SerializeField] private TextMeshProUGUI _moveRangeLabelText;
        [SerializeField] private TextMeshProUGUI _moveRangeCurrentText;
        [SerializeField] private TextMeshProUGUI _moveRangeTentativeText;
        [SerializeField] private TextMeshProUGUI _moveRangeCostText;

        [Header( "JumpForce行(ラベル/現在値/仮の値/必要SP)" )]
        [SerializeField] private TextMeshProUGUI _jumpForceLabelText;
        [SerializeField] private TextMeshProUGUI _jumpForceCurrentText;
        [SerializeField] private TextMeshProUGUI _jumpForceTentativeText;
        [SerializeField] private TextMeshProUGUI _jumpForceCostText;

        [Header( "MaxSkillGauge行(ラベル/現在値/仮の値/必要SP)" )]
        [SerializeField] private TextMeshProUGUI _maxSkillGaugeLabelText;
        [SerializeField] private TextMeshProUGUI _maxSkillGaugeCurrentText;
        [SerializeField] private TextMeshProUGUI _maxSkillGaugeTentativeText;
        [SerializeField] private TextMeshProUGUI _maxSkillGaugeCostText;

        [Header( "RecoverySkillGauge行(ラベル/現在値/仮の値/必要SP)" )]
        [SerializeField] private TextMeshProUGUI _recoverySkillGaugeLabelText;
        [SerializeField] private TextMeshProUGUI _recoverySkillGaugeCurrentText;
        [SerializeField] private TextMeshProUGUI _recoverySkillGaugeTentativeText;
        [SerializeField] private TextMeshProUGUI _recoverySkillGaugeCostText;

        [Header( "決定(OK)項目" )]
        [SerializeField] private TextMeshProUGUI _okLabelText;

        [SerializeField] private Color _normalColor       = Color.white;
        [SerializeField] private Color _selectedColor     = Color.red;
        [SerializeField] private Color _insufficientColor = Color.red;

        [Inject] private HierarchyBuilderBase _hierarchyBld = null;

        private TextMeshProUGUI[] _rowLabelTexts = null;        // 行番号順に並べた各行のラベル
        private MenuSelectMarkerHandle _selectMarker = null;    // 選択中の項目を示すマーク
        private MenuSelectMarkerHandle SelectMarker => LazyInject.GetOrCreate( ref _selectMarker, () => _hierarchyBld.InstantiateWithDiContainer<MenuSelectMarkerHandle>( false ) );

        public void Show() => gameObject.SetActive( true );

        public void Hide() => gameObject.SetActive( false );

        public void SetSpValues( int current, int tentative )
        {
            _spCurrentText.text   = current.ToString();
            _spTentativeText.text = tentative.ToString();
        }

        public void SetMaxHpValues( int current, int tentative, int cost, bool insufficient, bool isMaxed )
            => SetRow( _maxHpCurrentText, _maxHpTentativeText, _maxHpCostText, current, tentative, cost, insufficient, isMaxed );

        public void SetAtkValues( int current, int tentative, int cost, bool insufficient, bool isMaxed )
            => SetRow( _atkCurrentText, _atkTentativeText, _atkCostText, current, tentative, cost, insufficient, isMaxed );

        public void SetDefValues( int current, int tentative, int cost, bool insufficient, bool isMaxed )
            => SetRow( _defCurrentText, _defTentativeText, _defCostText, current, tentative, cost, insufficient, isMaxed );

        public void SetMoveRangeValues( int current, int tentative, int cost, bool insufficient, bool isMaxed )
            => SetRow( _moveRangeCurrentText, _moveRangeTentativeText, _moveRangeCostText, current, tentative, cost, insufficient, isMaxed );

        public void SetJumpForceValues( int current, int tentative, int cost, bool insufficient, bool isMaxed )
            => SetRow( _jumpForceCurrentText, _jumpForceTentativeText, _jumpForceCostText, current, tentative, cost, insufficient, isMaxed );

        public void SetMaxSkillGaugeValues( int current, int tentative, int cost, bool insufficient, bool isMaxed )
            => SetRow( _maxSkillGaugeCurrentText, _maxSkillGaugeTentativeText, _maxSkillGaugeCostText, current, tentative, cost, insufficient, isMaxed );

        public void SetRecoverySkillGaugeValues( int current, int tentative, int cost, bool insufficient, bool isMaxed )
            => SetRow( _recoverySkillGaugeCurrentText, _recoverySkillGaugeTentativeText, _recoverySkillGaugeCostText, current, tentative, cost, insufficient, isMaxed );

        /// <summary>
        /// isMaxedがtrueの場合、既に最大値に達しているものとして必要SPの代わりに"(-)"を表示します。
        /// </summary>
        private void SetRow( TextMeshProUGUI currentText, TextMeshProUGUI tentativeText, TextMeshProUGUI costText, int current, int tentative, int cost, bool insufficient, bool isMaxed )
        {
            currentText.text   = current.ToString();
            tentativeText.text = tentative.ToString();
            costText.text      = isMaxed ? "(-)" : $"({cost})";
            costText.color     = ( !isMaxed && insufficient ) ? _insufficientColor : _normalColor;
        }

        /// <summary>
        /// 選択中の行を表示(ラベルの色・マーク)に反映します
        /// (0:MaxHP, 1:Atk, 2:Def, 3:MoveRange, 4:JumpForce, 5:MaxSkillGauge, 6:RecoverySkillGauge, 7:OK)。
        /// </summary>
        public void SetSelectedRow( int rowIndex )
        {
            _rowLabelTexts ??= new[]
            {
                _maxHpLabelText, _atkLabelText, _defLabelText, _moveRangeLabelText, _jumpForceLabelText,
                _maxSkillGaugeLabelText, _recoverySkillGaugeLabelText, _okLabelText,
            };

            for ( int i = 0; i < _rowLabelTexts.Length; ++i )
            {
                _rowLabelTexts[i].color = ( i == rowIndex ) ? _selectedColor : _normalColor;
            }

            SelectMarker.PointTo( _rowLabelTexts, rowIndex );
        }
    }
}

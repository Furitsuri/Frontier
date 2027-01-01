using Frontier.UI;
using TMPro;
using UnityEngine;
using Zenject;

namespace Frontier
{
    public class ConfirmUI : UiMonoBehaviour
    {
        [SerializeField] private TextMeshProUGUI _messageText;
        [SerializeField] private TextMeshProUGUI[] _confirmTMPTexts;

        [Header( "ウィンドウサイズ自動調整(高さは選択肢を表示しない場合のみ調整する)" )]
        [SerializeField] private float _horizontalPadding = 40f;
        [SerializeField] private float _verticalPadding   = 40f;
        [SerializeField] private float _minWidth          = 200f;

        [Inject] private HierarchyBuilderBase _hierarchyBld = null;

        private MenuSelectMarkerHandle _selectMarker = null;    // 選択中の項目を示すマーク
        private MenuSelectMarkerHandle SelectMarker => LazyInject.GetOrCreate( ref _selectMarker, () => _hierarchyBld.InstantiateWithDiContainer<MenuSelectMarkerHandle>( false ) );

        private string[] _defaultOptionTexts = null;    // 選択肢の既定の文字列(Inspectorでの設定値)。変更する際に控える

        private bool _isFitToMessage = false;   // 選択肢を表示せず、ウィンドウの高さをメッセージに合わせている状態か

        // 選択肢を表示する場合の配置(Inspectorでの設定値)。選択肢を隠す際に控え、再び表示する際に戻す
        private float _defaultWindowHeight;
        private Vector2 _defaultMessageAnchorMin;
        private Vector2 _defaultMessageAnchorMax;
        private Vector2 _defaultMessagePosition;
        private Vector2 _defaultMessageSizeDelta;

        public void Init()
        {
            SetActiveAlternativeText( true );
        }

        /// <summary>
        /// メッセージを設定し、テキストが収まるようにウィンドウの大きさを自動調整します。
        /// </summary>
        public void SetMessageText( string message )
        {
            _messageText.text = message;
            AdjustWindowSize();
        }

        /// <summary>
        /// 選択肢に表示する文字列を設定します。ウィンドウの幅は選択肢も含めて決まるため、SetMessageText()より先に呼び出してください
        /// </summary>
        public void SetOptionTexts( string yesText, string noText )
        {
            _defaultOptionTexts ??= new string[] { _confirmTMPTexts[0].text, _confirmTMPTexts[1].text };

            _confirmTMPTexts[0].text = yesText;
            _confirmTMPTexts[1].text = noText;
        }

        /// <summary>
        /// SetOptionTexts()で変更した選択肢の文字列を、既定(Inspectorでの設定値)へ戻します
        /// </summary>
        public void ResetOptionTexts()
        {
            if( null == _defaultOptionTexts ) { return; }

            SetOptionTexts( _defaultOptionTexts[0], _defaultOptionTexts[1] );
        }

        /// <summary>
        /// 選択肢(YES/NO等)の表示・非表示を切り替えます。
        /// 非表示にした場合は、選択肢のための余白を無くし、ウィンドウの高さもメッセージに合わせます
        /// </summary>
        public void SetActiveAlternativeText( bool isActive )
        {
            foreach( var tmpText in _confirmTMPTexts )
            {
                tmpText.gameObject.SetActive( isActive );
            }

            SetFitToMessage( !isActive );
        }

        /// <summary>
        /// ウィンドウの高さをメッセージに合わせる状態と、選択肢を含む既定の配置とを切り替えます
        /// </summary>
        private void SetFitToMessage( bool isFit )
        {
            if( _isFitToMessage == isFit ) { return; }

            _isFitToMessage = isFit;

            var windowRect  = GetComponent<RectTransform>();
            var messageRect = _messageText.rectTransform;

            if( isFit )
            {
                _defaultWindowHeight     = windowRect.sizeDelta.y;
                _defaultMessageAnchorMin = messageRect.anchorMin;
                _defaultMessageAnchorMax = messageRect.anchorMax;
                _defaultMessagePosition  = messageRect.anchoredPosition;
                _defaultMessageSizeDelta = messageRect.sizeDelta;

                // メッセージをウィンドウ全体に広げ、中央に表示する
                messageRect.anchorMin        = Vector2.zero;
                messageRect.anchorMax        = Vector2.one;
                messageRect.anchoredPosition = Vector2.zero;
                messageRect.sizeDelta        = Vector2.zero;

                AdjustWindowSize();
            }
            else
            {
                messageRect.anchorMin        = _defaultMessageAnchorMin;
                messageRect.anchorMax        = _defaultMessageAnchorMax;
                messageRect.anchoredPosition = _defaultMessagePosition;
                messageRect.sizeDelta        = _defaultMessageSizeDelta;
                windowRect.sizeDelta         = new Vector2( windowRect.sizeDelta.x, _defaultWindowHeight );
            }
        }

        /// <summary>
        /// 指定のインデックスの選択肢を、選択中として表示します
        /// </summary>
        /// <param name="selectIndex">選択中のインデックス値</param>
        public void SetSelectedIndex( int selectIndex )
        {
            SelectMarker.PointToConfirmOption( _confirmTMPTexts, selectIndex );
        }

        /// <summary>
        /// メッセージテキストの最長行幅をもとにウィンドウ幅を調整します。
        /// 選択肢を表示している場合は、選択中を示すマークを含めた選択肢も収まる幅にし、
        /// 表示していない場合は、行数に応じて高さも調整します。
        /// _windowRect が未設定の場合は何もしません。
        /// </summary>
        private void AdjustWindowSize()
        {
            var windowRect = GetComponent<RectTransform>();
            if( null == windowRect ) { return; }

            // 制約なし（幅・高さとも無制限）で最長行の表示幅と、全行の高さを取得
            var   textSize   = _messageText.GetPreferredValues( _messageText.text, float.PositiveInfinity, float.PositiveInfinity );
            var   sizeDelta  = windowRect.sizeDelta;
            sizeDelta.x      = Mathf.Max( textSize.x + _horizontalPadding, _minWidth );
            if( _isFitToMessage ) { sizeDelta.y = textSize.y + _verticalPadding; }
            else                  { sizeDelta.x = Mathf.Max( sizeDelta.x, GetAlternativesWidth() + _horizontalPadding ); }
            windowRect.sizeDelta = sizeDelta;
        }

        /// <summary>
        /// ウィンドウの中央を基準に左右へ並ぶ選択肢が、選択中を示すマークを含めて収まる幅を取得します
        /// </summary>
        private float GetAlternativesWidth()
        {
            float halfWidth = 0f;
            foreach( var tmpText in _confirmTMPTexts )
            {
                // 非表示の間はpreferredWidthが得られないため、文字列を渡して計測する
                float textWidth = tmpText.GetPreferredValues( tmpText.text, float.PositiveInfinity, float.PositiveInfinity ).x;
                float extent    = Mathf.Abs( tmpText.rectTransform.anchoredPosition.x ) + textWidth * 0.5f + SelectMarker.GetRequiredWidth( tmpText.fontSize );
                halfWidth       = Mathf.Max( halfWidth, extent );
            }

            return halfWidth * 2f;
        }
    }
}

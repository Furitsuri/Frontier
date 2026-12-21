using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Zenject;

namespace Frontier.UI
{
    /// <summary>
    /// オプション画面の最小限のView。
    /// 個々の設定項目UIを並べるコンテナと閉じるボタンの参照を公開するのみで、
    /// 項目の生成・操作はOptionPresenterが担います。
    /// </summary>
    public class OptionUI : UiMonoBehaviour
    {
        [SerializeField] private Transform _contentRoot;
        [SerializeField] private Button _closeButton;
        [SerializeField] private TextMeshProUGUI _closeButtonText;

        [Inject] private HierarchyBuilderBase _hierarchyBld = null;

        private MenuSelectMarkerHandle _selectMarker = null;    // 選択中の項目を示すマーク
        private MenuSelectMarkerHandle SelectMarker => LazyInject.GetOrCreate( ref _selectMarker, () => _hierarchyBld.InstantiateWithDiContainer<MenuSelectMarkerHandle>( false ) );

        public Transform ContentRoot => _contentRoot;
        public Button CloseButton => _closeButton;

        /// <summary>
        /// カーソルによる選択状態を閉じるボタンの表示に反映します
        /// </summary>
        public void SetCloseSelected( bool isSelected )
        {
            _closeButtonText.color = isSelected ? Color.red : Color.white;
            SelectMarker.PointTo( isSelected ? _closeButtonText : null );
        }
    }
}

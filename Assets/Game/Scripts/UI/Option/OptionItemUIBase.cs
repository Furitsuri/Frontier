using TMPro;
using UnityEngine;
using Zenject;

namespace Frontier.UI
{
    /// <summary>
    /// オプション項目UIの最小限の共通基底クラス。
    /// ラベル表示のみを共通機能として持ち、値の種類ごとの表示・操作は派生クラスが担います。
    /// </summary>
    public abstract class OptionItemUIBase : UiMonoBehaviour
    {
        [SerializeField] protected TextMeshProUGUI _label;

        [Inject] private HierarchyBuilderBase _hierarchyBld = null;

        private MenuSelectMarkerHandle _selectMarker = null;    // 選択中の項目を示すマーク
        private MenuSelectMarkerHandle SelectMarker => LazyInject.GetOrCreate( ref _selectMarker, () => _hierarchyBld.InstantiateWithDiContainer<MenuSelectMarkerHandle>( false ) );

        public void SetLabel( string text )
        {
            _label.text = text;
        }

        /// <summary>
        /// カーソルによる選択状態を表示に反映します
        /// </summary>
        public void SetSelected( bool isSelected )
        {
            _label.color = isSelected ? Color.red : Color.white;
            SelectMarker.PointTo( isSelected ? _label : null );
        }
    }
}

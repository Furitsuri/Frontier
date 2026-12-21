using Frontier.Registries;
using System.Collections.Generic;
using TMPro;
using Zenject;

namespace Frontier.UI
{
    /// <summary>
    /// メニュー1つにつき1つ持つ、選択中の項目を示すマーク(MenuSelectMarker)の操作窓口です。
    /// マークの生成と、どの項目を指すかの切り替えを各メニューのViewに代わって行います。
    /// 生成はHierarchyBuilderBase.InstantiateWithDiContainer経由で行ってください。
    /// </summary>
    public class MenuSelectMarkerHandle
    {
        [Inject] private HierarchyBuilderBase _hierarchyBld = null;
        [Inject] private PrefabRegistry _prefabReg          = null;

        private MenuSelectMarker _marker = null;

        /// <summary>
        /// itemsのうちindex番目の項目を指します。該当する項目が無い場合(-1等)は非表示にします
        /// </summary>
        public void PointTo( IReadOnlyList<TextMeshProUGUI> items, int index )
        {
            PointTo( ( 0 <= index && index < items.Count ) ? items[index] : null );
        }

        /// <summary>
        /// 指定の項目を指します。nullの場合は非表示にします
        /// </summary>
        public void PointTo( TextMeshProUGUI item )
        {
            if( item == null )
            {
                Hide();
                return;
            }

            // マークは項目の子になるため、項目ごと破棄されている場合がある(コマンドメニューの項目の入れ替え等)。その際は作り直す
            if( _marker == null )
            {
                _marker = _hierarchyBld.CreateComponentWithNestedParent<MenuSelectMarker>( _prefabReg.MenuSelectMarkerPrefab, item.gameObject, false );
            }

            _marker.PointTo( item );
        }

        public void Hide()
        {
            if( _marker != null ) { _marker.gameObject.SetActive( false ); }
        }

        /// <summary>
        /// 指定の文字サイズの項目に対し、マークの表示のために文字列の左側に確保すべき幅を取得します
        /// </summary>
        public float GetRequiredWidth( float fontSize )
        {
            return _prefabReg.MenuSelectMarkerPrefab.GetComponent<MenuSelectMarker>().GetRequiredWidth( fontSize );
        }
    }
}

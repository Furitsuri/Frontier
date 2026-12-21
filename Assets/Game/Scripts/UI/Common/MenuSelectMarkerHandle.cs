using Frontier.Registries;
using System.Collections.Generic;
using TMPro;
using Zenject;

namespace Frontier.UI
{
    /// <summary>
    /// メニュー1つにつき1つ持つ、選択中の項目を示す表示(MenuSelectMarker。項目の背後の帯と左側のマーク)の操作窓口です。
    /// 生成と、どの項目を指すかの切り替えを各メニューのViewに代わって行います。
    /// 選択中であることはこの表示で示すため、各メニューは選択によって文字色を変えないでください(文字色は選択不可等の状態を示すために使う)。
    /// 例外はYES/NO等の確認画面(ConfirmUI、TalkWindowConfirmUI)で、PointToConfirmOption()により、帯を敷かず選択していない方の文字色をグレーにして示します。
    /// 生成はHierarchyBuilderBase.InstantiateWithDiContainer経由で行ってください。
    /// </summary>
    public class MenuSelectMarkerHandle
    {
        [Inject] private HierarchyBuilderBase _hierarchyBld = null;
        [Inject] private PrefabRegistry _prefabReg          = null;

        private MenuSelectMarker _marker = null;

        /// <summary>
        /// itemsのうちindex番目の項目を選択中として表示します。該当する項目が無い場合(-1等)は非表示にします
        /// </summary>
        public void PointTo( IReadOnlyList<TextMeshProUGUI> items, int index, MenuSelectBandRange bandRange = MenuSelectBandRange.ROW, bool isOperable = true )
        {
            PointTo( ( 0 <= index && index < items.Count ) ? items[index] : null, bandRange, isOperable );
        }

        /// <summary>
        /// YES/NO等の確認画面の選択肢のうち、index番目を選択中として表示します。
        /// 他のメニューとは異なり帯は敷かず、マークと、選択していない方の文字色を変えることで示します。
        /// 文字色はMenuSelectMarkerのPrefabで設定します(全ての確認画面で共通)
        /// </summary>
        public void PointToConfirmOption( IReadOnlyList<TextMeshProUGUI> options, int index )
        {
            var prefab = _prefabReg.MenuSelectMarkerPrefab.GetComponent<MenuSelectMarker>();
            for( int i = 0; i < options.Count; ++i )
            {
                options[i].color = ( i == index ) ? prefab.SelectedOptionColor : prefab.UnselectedOptionColor;
            }

            PointTo( options, index, MenuSelectBandRange.NONE );
        }

        /// <summary>
        /// 指定の項目を選択中として表示します。nullの場合は非表示にします
        /// </summary>
        /// <param name="bandRange">帯を敷く範囲</param>
        /// <param name="isOperable">メニューが操作対象であるか(falseの場合はマークを隠し、帯を薄くする)</param>
        public void PointTo( TextMeshProUGUI item, MenuSelectBandRange bandRange = MenuSelectBandRange.ROW, bool isOperable = true )
        {
            if( item == null )
            {
                Hide();
                return;
            }

            // マークは項目と同じ親に置くため、親ごと破棄されている場合がある。その際は作り直す
            if( _marker == null )
            {
                _marker = _hierarchyBld.CreateComponentWithNestedParent<MenuSelectMarker>( _prefabReg.MenuSelectMarkerPrefab, item.transform.parent.gameObject, false );
            }

            _marker.SetOperable( isOperable );
            _marker.PointTo( item, bandRange );
        }

        /// <summary>
        /// メニューを表示したまま、操作対象が他へ移る際に呼び出します。
        /// マークを隠して帯を薄くし、どの項目を選んでいたかのみを示します。PointTo()で元に戻ります
        /// </summary>
        public void Deactivate()
        {
            if( _marker != null ) { _marker.SetOperable( false ); }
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

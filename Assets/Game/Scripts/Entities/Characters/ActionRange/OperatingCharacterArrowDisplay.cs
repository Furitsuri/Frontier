using Frontier.Registries;
using Zenject;

namespace Frontier.Entities
{
    /// <summary>
    /// 移動操作中のキャラクターの頭上に矢印(OperatingCharacterArrow)を表示するための共有シングルトンです。
    /// 移動の操作中(PlMoveState)は、この矢印で操作対象を示します。
    /// 矢印は初回の表示時に1つだけ生成し、以降は使い回します。
    /// </summary>
    public class OperatingCharacterArrowDisplay
    {
        [Inject] private HierarchyBuilderBase _hierarchyBld = null;
        [Inject] private PrefabRegistry _prefabReg          = null;

        private OperatingCharacterArrow _arrow = null;

        [Inject]
        public OperatingCharacterArrowDisplay() { }

        /// <summary>
        /// 指定キャラクターの頭上に矢印を表示します
        /// </summary>
        public void Show( Character character )
        {
            if( null == character ) { Hide(); return; }

            LazyInject.GetOrCreate( ref _arrow, () => _hierarchyBld.CreateComponentAndOrganize<OperatingCharacterArrow>( _prefabReg.OperatingCharacterArrowPrefab, false ) );
            _arrow.Show( character );
        }

        /// <summary>
        /// 矢印を非表示にします
        /// </summary>
        public void Hide()
        {
            _arrow?.Hide();
        }
    }
}

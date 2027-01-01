using Frontier.Registries;
using Frontier.Stage;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Zenject;

namespace Frontier.Battle
{
    /// <summary>
    /// 落ちているアニマ(AnimaDropRegistry)をステージ上に表示するPresenterです。
    /// 内容が変化する度に、タイル毎の表示物(AnimaDropView)を過不足の無いよう揃えます。
    /// </summary>
    public class AnimaDropPresenter
    {
        [Inject] private HierarchyBuilderBase _hierarchyBld     = null;
        [Inject] private PrefabRegistry _prefabReg              = null;
        [Inject] private IStageDataProvider _stageDataProvider  = null;
        [Inject] private AnimaDropRegistry _animaDropReg        = null;

        private readonly Dictionary<int, AnimaDropView> _views  = new Dictionary<int, AnimaDropView>();  // キー : タイルのインデックス

        public void Setup()
        {
            _animaDropReg.OnChanged += Refresh;
        }

        /// <summary>
        /// 落ちているアニマの内容に合わせて、表示を更新します。
        /// 表示中のものは作り直さず数字のみを更新します(上下の動きが途中で最初に戻らないようにするため)
        /// </summary>
        private void Refresh()
        {
            foreach( int tileIndex in _views.Keys.Where( index => !_animaDropReg.Drops.ContainsKey( index ) ).ToList() )
            {
                if( _views[tileIndex] != null ) { Object.Destroy( _views[tileIndex].gameObject ); }
                _views.Remove( tileIndex );
            }

            foreach( var drop in _animaDropReg.Drops )
            {
                if( !_views.TryGetValue( drop.Key, out var view ) )
                {
                    view = _hierarchyBld.CreateComponentAndOrganize<AnimaDropView>( _prefabReg.AnimaDropPrefab, false );
                    _views.Add( drop.Key, view );
                }

                view.Show( _stageDataProvider.CurrentData.GetTileStaticData( drop.Key ).CharaStandPos, drop.Value );
            }
        }
    }
}

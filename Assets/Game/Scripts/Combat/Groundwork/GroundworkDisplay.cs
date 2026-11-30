using Frontier.Combat;
using Frontier.Entities;
using Frontier.Registries;
using Frontier.Stage;
using System.Collections.Generic;
using UnityEngine;
using Zenject;

namespace Frontier.Battle
{
    /// <summary>
    /// 布石をステージ上に表示します。使用中の布石(GroundworkRegistry)の表示と、使用する前の予告の表示を担います。
    /// 見た目は全てプレハブ(PrefabRegistryの布石関連)側で設定します。
    /// </summary>
    public class GroundworkDisplay
    {
        private readonly HierarchyBuilderBase _hierarchyBld;
        private readonly PrefabRegistry _prefabReg;
        private readonly IStageDataProvider _stageDataProvider;
        private readonly GroundworkRegistry _registry;

        private readonly List<AttackTelegraphAreaView> _areaViews       = new List<AttackTelegraphAreaView>();
        private readonly List<GameObject> _trapObjects                  = new List<GameObject>();
        private readonly List<AttackTelegraphAreaView> _previewViews    = new List<AttackTelegraphAreaView>();

        [Inject]
        public GroundworkDisplay( HierarchyBuilderBase hierarchyBld, PrefabRegistry prefabReg, IStageDataProvider stageDataProvider, GroundworkRegistry registry )
        {
            _hierarchyBld       = hierarchyBld;
            _prefabReg          = prefabReg;
            _stageDataProvider  = stageDataProvider;
            _registry           = registry;

            _registry.OnChanged += Refresh;
        }

        /// <summary>
        /// 布石を使用する前の予告を表示します。
        /// 術者に付く布石は効果の範囲(防衛線は進入不可となるタイルも区別)を、タイルに付く布石は仕掛けられるタイルを示します
        /// </summary>
        public void ShowPreview( Character owner, ActiveSkillID skillID )
        {
            ClearPreview();

            if( GroundworkRegistry.IsPlacedOnTile( skillID ) )
            {
                AddArea( _previewViews, _prefabReg.GroundworkTrapAreaPrefab, _registry.CollectPlaceableTiles( owner, skillID ) );
                return;
            }

            var tiles = _registry.CollectEffectTiles( skillID, owner.BattleParams.TmpParam.CurrentTileIndex );
            AddArea( _previewViews, GetAreaPrefab( skillID ), tiles );
            if( ActiveSkillID.HOLD_LINE == skillID )
            {
                AddArea( _previewViews, _prefabReg.GroundworkBlockedAreaPrefab, _registry.CollectOverlappedHoldLineTiles( owner, tiles ) );
            }
        }

        /// <summary>
        /// 予告の表示を消去します
        /// </summary>
        public void ClearPreview()
        {
            RemoveAreas( _previewViews );
        }

        /// <summary>
        /// 使用中の布石の表示を更新します
        /// </summary>
        private void Refresh()
        {
            RemoveAreas( _areaViews );
            foreach( var trap in _trapObjects )
            {
                if( trap != null ) { Object.Destroy( trap ); }
            }
            _trapObjects.Clear();

            foreach( var entry in _registry.Entries )
            {
                if( GroundworkRegistry.IsPlacedOnTile( entry.SkillID ) ) { AddTrap( entry.OriginTileIndex ); }
                else { AddArea( _areaViews, GetAreaPrefab( entry.SkillID ), entry.TileIndices ); }
            }

            AddArea( _areaViews, _prefabReg.GroundworkBlockedAreaPrefab, _registry.CollectBlockedTiles() );
        }

        private GameObject GetAreaPrefab( ActiveSkillID skillID )
        {
            return ( ActiveSkillID.TAUNT == skillID ) ? _prefabReg.GroundworkTauntAreaPrefab : _prefabReg.GroundworkHoldLineAreaPrefab;
        }

        private void AddArea( List<AttackTelegraphAreaView> views, GameObject prefab, IReadOnlyCollection<int> tileIndices )
        {
            if( prefab == null || tileIndices.Count <= 0 ) { return; }

            var view = _hierarchyBld.CreateComponentAndOrganize<AttackTelegraphAreaView>( prefab, true );
            view.Show( _stageDataProvider.CurrentData, tileIndices );
            views.Add( view );
        }

        private void AddTrap( int tileIndex )
        {
            if( _prefabReg.GroundworkTrapPrefab == null ) { return; }

            var trap = _hierarchyBld.CreateGameObject( _prefabReg.GroundworkTrapPrefab, true, "GroundworkTrap" );
            trap.transform.position = _stageDataProvider.CurrentData.GetTile( tileIndex ).StaticData().CursorStandPos;
            _trapObjects.Add( trap );
        }

        private static void RemoveAreas( List<AttackTelegraphAreaView> views )
        {
            foreach( var view in views )
            {
                if( view != null ) { view.Remove(); }
            }
            views.Clear();
        }
    }
}

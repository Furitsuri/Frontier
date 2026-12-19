using Frontier.DebugTools.StageEditor;
using Frontier.Entities;
using Frontier.Registries;
using System.Collections.Generic;
using UnityEngine;
using Zenject;

namespace Frontier.Stage
{
    public sealed class StageFileLoader : MonoBehaviour
    {
        [Inject] private IStageDataProvider _stageDataProvider  = null;
        [Inject] private HierarchyBuilderBase _hierarchyBld     = null;
        [Inject] private PrefabRegistry _prefabReg              = null;

        private GameObject[] _tilePrefabs;

        /// <summary>直近のロードで生成した StageProp データ一覧。StageController が占有タイル登録に使用します。</summary>
        public IReadOnlyList<StagePropDataSerializer.StagePropStatusData> LastLoadedStagePropData => _lastLoadedStagePropData;
        private List<StagePropDataSerializer.StagePropStatusData> _lastLoadedStagePropData = null;

        /// <summary>直近のロードで生成した StageProp モデル一覧。エディタが独自モデルを管理する場合はこれを破棄して重複を防ぎます。</summary>
        public IReadOnlyList<StageProp> SpawnedStagePropVisuals => _spawnedStagePropVisuals;
        private List<StageProp> _spawnedStagePropVisuals = new List<StageProp>();

        /// <summary>
        /// 初期化します
        /// </summary>
        /// <param name="tilePregabs">ステージのタイルを配置する際に参照するタイルデータのプレハブ群</param>
        public void Init( GameObject[] tilePregabs )
        {
            NullCheck.AssertNotNull( _stageDataProvider , nameof( _stageDataProvider ) );
            NullCheck.AssertNotNull( _hierarchyBld , nameof( _hierarchyBld ) );

            _tilePrefabs = tilePregabs;
        }

        /// <summary>
        /// ステージデータをファイル名を指定することで読み込みます
        /// </summary>
        /// <param name="fileName">指定するファイル名</param>
        /// <returns>読込の成否</returns>
        public bool Load( string fileName )
        {
            var loadData = StageDataSerializer.Load( fileName );
            if( loadData == null ) { return false; }

            Load( loadData, StagePropDataSerializer.Load( fileName ) );

            return true;
        }

        /// <summary>
        /// 読込済みのステージデータから、ステージ(タイル・StageProp・背景色)を構築します
        /// </summary>
        /// <param name="loadData">ステージデータ(保存用データを持つもの)</param>
        /// <param name="stageProps">配置するStageProp。無い場合はnull</param>
        public void Load( StageData loadData, List<StagePropDataSerializer.StagePropStatusData> stageProps )
        {
            // 既存のステージデータが存在する場合は破棄
            if( null != _stageDataProvider.CurrentData )
            {
                _stageDataProvider.CurrentData.Dispose();
            }
            // 存在しない場合は作成
            else
            {
                _stageDataProvider.CurrentData = _hierarchyBld.InstantiateWithDiContainer<StageData>( false );
            }

            var deployableNum   = loadData.MaxDeployableUnits;
            var row             = loadData.TileRowNum;
            var col             = loadData.TileColNum;
            _stageDataProvider.CurrentData.Init( deployableNum, row, col ); // 新しいステージデータを初期化
            _stageDataProvider.CurrentData.SetBackgroundGradient( loadData.BgTopColor, loadData.BgMiddleColor, loadData.BgBottomColor ); // 背景色を復元(未対応の古いデータの場合はalpha=0のまま=未設定として扱われる)

            for( int x = 0; x < col; x++ )
            {
                for( int y = 0; y < row; y++ )
                {
                    var stgData     = _stageDataProvider.CurrentData;
                    var saveData    = loadData.GetSaveData( x, y );
                    stgData.SetTile( x, y, _hierarchyBld.CreateComponentAndOrganizeWithDiContainer<Tile>( _tilePrefabs[0], true, false, $"Tile_X{x}_Y{y}" ) );
                    stgData.GetTile( x, y ).Init( x, y, saveData.IsDeployable, saveData.Height, saveData.TileType );
                }
            }

            // 全タイルのタイプが確定したので、側面マスク（面カリング）を適用する
            _stageDataProvider.CurrentData.ApplyTileSideFaceMasks();

            // StageProp を配置し、占有タイルを移動不可にする
            _lastLoadedStagePropData = stageProps;
            if ( _lastLoadedStagePropData != null )
            {
                foreach ( var prop in _lastLoadedStagePropData )
                {
                    SetStagePropTilesImpassable( prop );
                    SpawnStageProp( prop );
                }
            }
        }

        /// <summary>
        /// ロード時に生成した StageProp モデルをすべて破棄します。
        /// エディタが独自の管理用モデルを使用する場合に呼び出してください。
        /// </summary>
        public void DestroySpawnedStagePropVisuals()
        {
            foreach ( var prop in _spawnedStagePropVisuals )
            {
                if ( prop != null ) UnityEngine.Object.Destroy( prop.gameObject );
            }
            _spawnedStagePropVisuals.Clear();
        }

        /// <summary>
        /// ロード時に生成した StageProp モデルの表示を切り替えます
        /// </summary>
        public void SetActiveSpawnedStagePropVisuals( bool isActive )
        {
            foreach ( var prop in _spawnedStagePropVisuals )
            {
                if ( prop != null ) prop.gameObject.SetActive( isActive );
            }
        }

        /// <summary>
        /// StageProp が占有する全タイル(TileIndex を左上とした Size×Size の範囲)を侵入不可にします。
        /// 基準タイルのみを侵入不可にすると、Size が2以上の StageProp(家など)の残りのタイルへ侵入出来てしまうため
        /// </summary>
        private void SetStagePropTilesImpassable( StagePropDataSerializer.StagePropStatusData data )
        {
            var stgData = _stageDataProvider.CurrentData;
            int colNum  = stgData.TileColNum;
            int baseX   = data.TileIndex % colNum;

            for ( int dy = 0; dy < data.Size; ++dy )
            {
                for ( int dx = 0; dx < data.Size; ++dx )
                {
                    int idx = data.TileIndex + dx + dy * colNum;
                    // ステージ外(右端の折り返し・奥側の範囲外)のタイルは対象外
                    if ( colNum <= baseX + dx || stgData.Tiles.Length <= idx ) { continue; }

                    stgData.Tiles[idx].SetImpassable();
                }
            }
        }

        private void SpawnStageProp( StagePropDataSerializer.StagePropStatusData data )
        {
            if ( _prefabReg?.StagePropPrefabs == null ) return;
            if ( data.Prefab < 0 || _prefabReg.StagePropPrefabs.Length <= data.Prefab ) return;

            var prop = _hierarchyBld.CreateComponentAndOrganizeWithDiContainer<StageProp>(
                _prefabReg.StagePropPrefabs[data.Prefab], true, true, $"[StageProp_{data.TileIndex}]" );
            if ( prop == null ) return;

            prop.SetSize( data.Size );
            var pos = GridPositionUtility.CalcSizeAwareCenter( data.TileIndex, data.Size, _stageDataProvider );
            prop.SetPosition( pos );
            prop.SetRotation( ( Direction ) data.Direction );
            _spawnedStagePropVisuals.Add( prop );
        }
    }
}
#if UNITY_EDITOR

using Frontier.Entities;
using Frontier.Registries;
using Frontier.Stage;
using System.Collections.Generic;
using UnityEngine;
using Zenject;
using static Frontier.DebugTools.StageEditor.StageEditorController;
using static Frontier.DebugTools.StageEditor.StagePropDataSerializer;

namespace Frontier.DebugTools.StageEditor
{
    /// <summary>
    /// ステージの地形(タイル・行列数)・StageProp・背景色の編集処理です。
    /// 編集の対象は IStageDataProvider が保持する現在のステージで、ステージエディタと戦闘デバッグのステージ編集の両方から使います
    /// </summary>
    public class StageEditOperations
    {
        [Inject] private IStageDataProvider _stageDataProvider  = null;
        [Inject] private HierarchyBuilderBase _hierarchyBld     = null;
        [Inject] private PrefabRegistry _prefabReg              = null;

        private GameObject[] _tilePrefabs                           = null;
        private StageEditRefParams _refParams                       = null;
        private GridCursorController _gridCursorCtrl                = null;
        private GridCursorSizeAdjuster _sizeAdjuster                = null;
        private StageBackgroundGradientController _bgGradientCtrl   = null;

        private readonly List<StagePropStatusData> _stagePropList   = new List<StagePropStatusData>();
        private readonly List<StageProp> _stagePropVisuals          = new List<StageProp>();

        /// <summary>
        /// 配置中の StageProp のデータ
        /// </summary>
        public IReadOnlyList<StagePropStatusData> StageProps => _stagePropList;

        /// <summary>
        /// ステージに変更を加えたか(ResetModified で戻す)
        /// </summary>
        public bool IsModified { get; private set; } = false;

        /// <summary>
        /// 配置不可タイルをグレーで表示するか(キャラクターの配置可能タイルを編集するモードでのみ true にする)
        /// </summary>
        public bool ShowsDeployableColor { get; set; } = false;

        public void Setup( GameObject[] tilePrefabs, StageEditRefParams refParams, GridCursorController gridCursorCtrl, GridCursorSizeAdjuster sizeAdjuster, StageBackgroundGradientController bgGradientCtrl )
        {
            _tilePrefabs    = tilePrefabs;
            _refParams      = refParams;
            _gridCursorCtrl = gridCursorCtrl;
            _sizeAdjuster   = sizeAdjuster;
            _bgGradientCtrl = bgGradientCtrl;

            _sizeAdjuster.SetGridCursorController( _gridCursorCtrl );
            _gridCursorCtrl.OnGridCursorMoved = AutoAdjustCursorSizeForTile;

            _refParams.TryLoadStagePropAtGridIndex  = TryLoadStagePropAtGridIndex;
            _refParams.UnregisterStagePropOccupied  = ( anchor, size ) => _sizeAdjuster.UnregisterStagePropOccupied( anchor, size );
            _refParams.RestoreStagePropOccupied     = ( anchor, size ) => _sizeAdjuster.RegisterStagePropOccupied( anchor, size );
            _refParams.SetGridCursorSize            = size => _gridCursorCtrl.SetGridCursorSize( size );
        }

        /// <summary>
        /// 地形・StageProp・背景色の編集処理を設定した編集処理の一覧を作成します(敵・配置可能タイルの編集処理は呼び出し元で設定すること)
        /// </summary>
        public StageEditCallbacks CreateCallbacks()
        {
            return new StageEditCallbacks
            {
                PlaceTile               = PlaceTile,
                ResizeTileGrid          = ResizeTileGrid,
                PlaceStageProp          = PlaceStageProp,
                EditStageProp           = EditStageProp,
                DeleteStageProp         = DeleteStageProp,
                ApplyBackgroundColor    = ApplyBackgroundColor,
            };
        }

        public void ResetModified()
        {
            IsModified = false;
        }

        /// <summary>
        /// 現在のステージデータの背景色を編集用パラメータと背景へ反映します。
        /// 本項目に未対応の古いステージデータの場合は既定配色にフォールバックし、ステージデータにも設定します
        /// </summary>
        public void ApplyStageBackground()
        {
            var stageData = _stageDataProvider.CurrentData;
            if( stageData.HasBackgroundGradient )
            {
                _refParams.AdaptBackgroundGradient( stageData.BgTopColor, stageData.BgMiddleColor, stageData.BgBottomColor );
            }
            else
            {
                _refParams.AdaptBackgroundGradient( StageBackgroundGradientController.DefaultTopColor, StageBackgroundGradientController.DefaultMiddleColor, StageBackgroundGradientController.DefaultBottomColor );
                stageData.SetBackgroundGradient( _refParams.BgTopColor, _refParams.BgMiddleColor, _refParams.BgBottomColor );
            }
            _bgGradientCtrl.ApplyGradient( _refParams.BgTopColor, _refParams.BgMiddleColor, _refParams.BgBottomColor );
        }

        /// <summary>
        /// 全タイルについて、ShowsDeployableColor に応じた配置可否カラーを適用します
        /// </summary>
        public void ApplyDeployableColoring()
        {
            var data = _stageDataProvider.CurrentData;
            if( data == null ) { return; }

            for( int i = 0; i < data.GetTileTotalNum(); ++i )
            {
                ApplyDeployableColoring( data.GetTile( i ) );
            }
        }

        /// <summary>
        /// 配置する StageProp を差し替えます(モデルも作り直します)
        /// </summary>
        /// <param name="stageProps">配置する StageProp のデータ</param>
        public void SetStageProps( IEnumerable<StagePropStatusData> stageProps )
        {
            DestroyStagePropVisuals();
            _stagePropList.Clear();
            _refParams.GridIndexToStagePropListIndex.Clear();
            _sizeAdjuster.ClearStagePropOccupied();

            foreach( var prop in stageProps )
            {
                _refParams.GridIndexToStagePropListIndex[prop.TileIndex] = _stagePropList.Count;
                _stagePropList.Add( prop );
            }

            SpawnStagePropVisuals();
        }

        /// <summary>
        /// 列数・行数の変更後も同じ位置を指すよう、グリッドインデックスを変換します
        /// </summary>
        /// <param name="gridIndex">変更前のグリッドインデックス(左上の基準タイル)</param>
        /// <param name="oldCol">変更前の列数</param>
        /// <param name="newCol">変更後の列数</param>
        /// <param name="newRow">変更後の行数</param>
        /// <param name="size">占有するタイルの一辺の数</param>
        /// <param name="newGridIndex">変更後のグリッドインデックス</param>
        /// <returns>変更後のステージに収まるか</returns>
        public static bool TryRemapGridIndex( int gridIndex, int oldCol, int newCol, int newRow, int size, out int newGridIndex )
        {
            int x = gridIndex % oldCol;
            int y = gridIndex / oldCol;

            newGridIndex = x + y * newCol;

            return x + size <= newCol && y + size <= newRow;
        }

        /// <summary>
        /// 指定された位置にタイルを設置します
        /// </summary>
        private void PlaceTile( EditActionContext context )
        {
            var data = _stageDataProvider.CurrentData;

            bool isDeployable   = data.GetTile( context.X, context.Y ).StaticData().IsDeployable;   // 以前の配置可能状態を取得
            data.GetTile( context.X, context.Y ).Dispose();
            data.SetTile( context.X, context.Y, _hierarchyBld.CreateComponentAndOrganizeWithDiContainer<Tile>( _tilePrefabs[0], true, false, $"Tile_X{context.X}_Y{context.Y}" ) );
            data.GetTile( context.X, context.Y ).Init( context.X, context.Y, isDeployable, _refParams.SelectedHeight, ( TileType ) _refParams.SelectedType );

            // タイルの追加・変更で隣接関係が変わるため、側面マスク（面カリング）を再計算する
            data.ApplyTileSideFaceMasks();

            // Init で配置可否カラーが付くため、現在モードに応じた色味へ補正する
            ApplyDeployableColoring( data.GetTile( context.X, context.Y ) );

            IsModified = true;
        }

        /// <summary>
        /// タイルの行数、列数を編集します
        /// </summary>
        private void ResizeTileGrid( EditActionContext context )
        {
            StageData resizeStageData = _hierarchyBld.InstantiateWithDiContainer<StageData>(false);
            resizeStageData.Init( _stageDataProvider.CurrentData.MaxDeployableUnits, context.Y, context.X );

            int oldCol = _stageDataProvider.CurrentData.TileColNum;
            int minRow = Mathf.Min( context.Y, _stageDataProvider.CurrentData.TileRowNum );
            int minCol = Mathf.Min( context.X, oldCol );

            for ( int i = 0; i < context.X; ++i )
            {
                for ( int j = 0; j < context.Y; ++j )
                {
                    // 変更前のステージデータと重複するタイルは変更前のものを複製する
                    if ( i < minCol && j < minRow )
                    {
                        resizeStageData.SetTile( i, j, _stageDataProvider.CurrentData.GetTile( i, j ).Clone( i, j, _tilePrefabs ) );
                    }
                    else
                    {
                        // 追加で生成するタイルは、端のタイルを参照して作成する
                        if( minCol <= i && minRow <= j )
                        {
                            resizeStageData.SetTile( i, j, _stageDataProvider.CurrentData.GetTile( minCol - 1, minRow - 1 ).Clone( i, j, _tilePrefabs ) );
                        }
                        else if( minCol <= i )
                        {
                            resizeStageData.SetTile( i, j, _stageDataProvider.CurrentData.GetTile( minCol - 1, j ).Clone( i, j, _tilePrefabs ) );
                        }
                        else if( minRow <= j )
                        {
                            resizeStageData.SetTile( i, j, _stageDataProvider.CurrentData.GetTile( i, minRow - 1 ).Clone( i, j, _tilePrefabs ) );
                        }
                    }
                }
            }

            _stageDataProvider.CurrentData.Dispose();
            _stageDataProvider.CurrentData = resizeStageData;      // 作成したデータを保持

            _gridCursorCtrl.Init( 0 );  // グリッドカーソル位置を初期化
            ApplyDeployableColoring();  // 再生成したタイルへ現在モードの色味を反映

            // グリッドインデックスは列数に依存するため、StageProp を同じ位置へ置き直す(収まらなくなったものは取り除く)
            var remappedProps = new List<StagePropStatusData>();
            foreach( var prop in _stagePropList )
            {
                if( !TryRemapGridIndex( prop.TileIndex, oldCol, context.X, context.Y, prop.Size, out int newIndex ) ) { continue; }

                var remapped        = prop;
                remapped.TileIndex  = newIndex;
                remappedProps.Add( remapped );
            }
            SetStageProps( remappedProps );

            IsModified = true;
        }

        /// <summary>
        /// 現在の _refParams の背景色を Skybox とステージデータへ即座に反映します。
        /// EDIT_BACKGROUND_COLOR モードで値を変更するたびに呼ばれ、リアルタイムプレビューを実現します。
        /// </summary>
        private void ApplyBackgroundColor( EditActionContext context )
        {
            _bgGradientCtrl.ApplyGradient( _refParams.BgTopColor, _refParams.BgMiddleColor, _refParams.BgBottomColor );
            _stageDataProvider.CurrentData.SetBackgroundGradient( _refParams.BgTopColor, _refParams.BgMiddleColor, _refParams.BgBottomColor );

            IsModified = true;
        }

        /// <summary>
        /// 指定タイル1枚について、ShowsDeployableColor に応じた配置可否カラーを適用します。
        /// </summary>
        private void ApplyDeployableColoring( Tile tile )
        {
            if( ShowsDeployableColor )
            {
                tile.ApplyDeployableColor();    // 配置不可タイルをグレーにする
            }
            else
            {
                tile.ClearUndeployableColor();  // 他モードでは本来の色味に戻す
            }
        }

        /// <summary>
        /// StageProp データをテンプレートから生成してリストに登録します。
        /// </summary>
        private void PlaceStageProp( EditActionContext context )
        {
            var data = new StagePropStatusData
            {
                Prefab    = _refParams.StagePropPrefab,
                Size      = _refParams.StagePropSize,
                TileIndex = _refParams.StagePropTileIndex,
                Direction = _refParams.StagePropDirection,
            };

            _stagePropList.Add( data );
            _refParams.GridIndexToStagePropListIndex[data.TileIndex] = _stagePropList.Count - 1;
            _sizeAdjuster.RegisterStagePropOccupied( data.TileIndex, data.Size );
            Debug.Log( $"[StageEditor] StageProp を登録しました (TileIndex={data.TileIndex} Prefab={(STAGE_PROPS)data.Prefab})" );

            IsModified = true;
        }

        /// <summary>
        /// 配置済み StageProp データを現在の _refParams 値で更新します。
        /// context.ExtraIntValues[0] に旧グリッドインデックス、[1] に新グリッドインデックスが格納されていることを前提とします。
        /// </summary>
        private void EditStageProp( EditActionContext context )
        {
            if ( context.ExtraIntValues.Count == 0 ) return;

            int oldGridIndex = context.ExtraIntValues[0];
            int newGridIndex = context.ExtraIntValues.Count >= 2 ? context.ExtraIntValues[1] : oldGridIndex;

            if ( !_refParams.GridIndexToStagePropListIndex.TryGetValue( oldGridIndex, out int listIndex ) ) return;

            int oldSize = _stagePropList[listIndex].Size;
            _sizeAdjuster.UnregisterStagePropOccupied( oldGridIndex, oldSize );

            if ( newGridIndex != oldGridIndex )
            {
                _refParams.GridIndexToStagePropListIndex.Remove( oldGridIndex );
                _refParams.GridIndexToStagePropListIndex[newGridIndex] = listIndex;
            }

            var data = _stagePropList[listIndex];
            data.TileIndex = newGridIndex;
            data.Direction = _refParams.StagePropDirection;
            data.Size      = _refParams.StagePropSize;
            data.Prefab    = _refParams.StagePropPrefab;   // プレハブ変更を反映
            _stagePropList[listIndex] = data;

            _sizeAdjuster.RegisterStagePropOccupied( newGridIndex, data.Size );
            if ( _refParams.GridIndexToStageProp.TryGetValue( newGridIndex, out var editedProp ) )
                editedProp.RefreshOccupiedTileIndices( newGridIndex, _stageDataProvider.CurrentData.TileColNum );

            Debug.Log( $"[StageEditor] StageProp を更新しました (ListIndex={listIndex} GridIndex={oldGridIndex}→{newGridIndex})" );

            IsModified = true;
        }

        /// <summary>
        /// 配置済み StageProp を削除します。
        /// context.ExtraIntValues[0] に対象プロップのグリッドインデックスが格納されていることを前提とします。
        /// リストを詰めたうえで、グリッド→リストインデックスのマップを再構築します。
        /// </summary>
        private void DeleteStageProp( EditActionContext context )
        {
            if ( context.ExtraIntValues.Count == 0 ) return;

            int gridIndex = context.ExtraIntValues[0];
            if ( !_refParams.GridIndexToStagePropListIndex.TryGetValue( gridIndex, out int listIndex ) ) return;

            // ビジュアル（モデル）を破棄
            if ( _refParams.GridIndexToStageProp.TryGetValue( gridIndex, out var prop ) )
            {
                if ( prop != null )
                {
                    _stagePropVisuals.Remove( prop );
                    GameObject.Destroy( prop.gameObject );
                }
                _refParams.GridIndexToStageProp.Remove( gridIndex );
            }

            // 占有タイル登録を解除
            _sizeAdjuster.UnregisterStagePropOccupied( gridIndex, _stagePropList[listIndex].Size );

            // データ本体をリストから削除（以降の要素が前へ詰まる）
            _stagePropList.RemoveAt( listIndex );

            // リストを詰めたことでインデックスがずれるため、グリッド→リストインデックスを再構築する
            _refParams.GridIndexToStagePropListIndex.Clear();
            for ( int i = 0; i < _stagePropList.Count; ++i )
            {
                _refParams.GridIndexToStagePropListIndex[_stagePropList[i].TileIndex] = i;
            }

            Debug.Log( $"[StageEditor] StageProp を削除しました (GridIndex={gridIndex})" );

            IsModified = true;
        }

        /// <summary>
        /// 指定グリッドインデックスに配置されている StageProp データを _refParams に読み込みます。
        /// </summary>
        private bool TryLoadStagePropAtGridIndex( int gridIndex )
        {
            if ( !_refParams.GridIndexToStagePropListIndex.TryGetValue( gridIndex, out int listIndex ) ) return false;

            var data = _stagePropList[listIndex];
            _refParams.StagePropPrefab    = data.Prefab;
            _refParams.StagePropSize      = data.Size;
            _refParams.StagePropTileIndex = data.TileIndex;
            _refParams.StagePropDirection = data.Direction;
            return true;
        }

        /// <summary>サブモード中はスキップし、それ以外は adjuster にサイズ調整を委譲します。</summary>
        private void AutoAdjustCursorSizeForTile( int tileIndex )
        {
            if ( _refParams.StagePropSubModeActive || _refParams.CharacterSubModeActive ) return;
            _sizeAdjuster.AdjustCursorSizeForTile( tileIndex );
        }

        /// <summary>StageProp データに対応するモデルを生成してシーンに配置します。</summary>
        private void SpawnStagePropVisuals()
        {
            if ( _prefabReg?.StagePropPrefabs == null ) return;

            foreach ( var data in _stagePropList )
            {
                if ( data.Prefab < 0 || _prefabReg.StagePropPrefabs.Length <= data.Prefab ) continue;

                var prop = _hierarchyBld.CreateComponentAndOrganizeWithDiContainer<StageProp>(
                    _prefabReg.StagePropPrefabs[data.Prefab], true, true, $"[StagePropLoaded_{data.TileIndex}]" );
                if ( prop == null ) continue;

                prop.SetSize( data.Size );
                var pos = GridPositionUtility.CalcSizeAwareCenter( data.TileIndex, data.Size, _stageDataProvider );
                prop.SetPosition( pos );
                prop.SetRotation( ( Direction ) data.Direction );
                prop.RefreshOccupiedTileIndices( data.TileIndex, _stageDataProvider.CurrentData.TileColNum );

                _stagePropVisuals.Add( prop );
                _refParams.GridIndexToStageProp[data.TileIndex] = prop;
                _sizeAdjuster.RegisterStagePropOccupied( data.TileIndex, data.Size );
            }
        }

        /// <summary>
        /// 配置中の StageProp モデルをすべて破棄します。
        /// 編集中に新たに配置したモデル(_stagePropVisuals に含まれず、マップにのみ登録されている)も対象とします
        /// </summary>
        private void DestroyStagePropVisuals()
        {
            foreach ( var p in _stagePropVisuals )
            {
                if ( p != null ) GameObject.Destroy( p.gameObject );
            }
            _stagePropVisuals.Clear();

            // Destroy はフレームの終わりまで遅延され、直後に null 判定しても破棄済みと分からないため、マップは丸ごと空にする
            foreach ( var p in _refParams.GridIndexToStageProp.Values )
            {
                if ( p != null ) GameObject.Destroy( p.gameObject );
            }
            _refParams.GridIndexToStageProp.Clear();
        }
    }
}

#endif // UNITY_EDITOR

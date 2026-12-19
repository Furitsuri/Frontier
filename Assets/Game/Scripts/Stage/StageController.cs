using Frontier.Registries;
using Frontier.Entities;
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Zenject;
using static Constants;

namespace Frontier.Stage
{
    public sealed class StageController
    {
        [Inject] private IStageDataProvider _stageDataProvider  = null;
        [Inject] private HierarchyBuilderBase _hierarchyBld     = null;
        [Inject] private PrefabRegistry _prefabReg              = null;

        private GridCursorController _gridCursorCtrl;
        private GridCursorSizeAdjuster _sizeAdjuster;
        private StageFileLoader _stageFileLoader;
        private StageDirectionConverter _directionConverter;
        private TileDataHandler _tileDataHdlr;
        private StageBackgroundGradientController _bgGradientCtrl;

		public TileDataHandler TileDataHdlr() => _tileDataHdlr;

        public void Setup()
        {
            TileMaterialLibrary.Init(); // タイルマテリアルの初期化

            LazyInject.GetOrCreate( ref _gridCursorCtrl,   () => _hierarchyBld.InstantiateWithDiContainer<GridCursorController>( false ) );
            LazyInject.GetOrCreate( ref _sizeAdjuster,     () => _hierarchyBld.InstantiateWithDiContainer<GridCursorSizeAdjuster>( false ) );
            LazyInject.GetOrCreate( ref _stageFileLoader,  () => _hierarchyBld.CreateComponentAndOrganizeWithDiContainer<StageFileLoader>( _prefabReg.StageFileLoaderPrefab, true, false, "StageFileLoader" ) );
            LazyInject.GetOrCreate( ref _directionConverter, () => _hierarchyBld.InstantiateWithDiContainer<StageDirectionConverter>( false ) );
            LazyInject.GetOrCreate( ref _tileDataHdlr,    () => _hierarchyBld.InstantiateWithDiContainer<TileDataHandler>( false ) );
            LazyInject.GetOrCreate( ref _bgGradientCtrl,  () => _hierarchyBld.InstantiateWithDiContainer<StageBackgroundGradientController>( false ) );

            _bgGradientCtrl.Setup();
        }

        #region PUBLIC_METHOD

        /// <summary>
        /// 読込時に生成した StageProp のモデルの表示を切り替えます。
        /// デバッグのステージ編集等、編集側が独自に管理するモデルへ一時的に置き換える場合に呼び出してください
        /// </summary>
        public void SetActiveSpawnedStagePropVisuals( bool isActive )
        {
            _stageFileLoader.SetActiveSpawnedStagePropVisuals( isActive );
        }

        /// <summary>
        /// 初期化を行います
        /// </summary>
        /// <param name="btlCameraCtrl">戦闘用のカメラ</param>
        /// <param name="setupSource">戦闘の組み立て元(キャラクターの読み込みと同じものを指定すること)</param>
        public void Init( BattleCameraController btlCameraCtrl, Frontier.Battle.IBattleSetupSource setupSource )
        {
            _stageFileLoader.Init( _prefabReg.TilePrefabs );
            setupSource.LoadStage( _stageFileLoader );

            // 背景色を適用。本項目に未対応の古いステージデータの場合は既定配色にフォールバックする
            var stageData = _stageDataProvider.CurrentData;
            if( stageData.HasBackgroundGradient )
            {
                _bgGradientCtrl.ApplyGradient( stageData.BgTopColor, stageData.BgMiddleColor, stageData.BgBottomColor );
            }
            else
            {
                _bgGradientCtrl.ApplyDefaultGradient();
            }

            _sizeAdjuster.SetGridCursorController( _gridCursorCtrl );
            _gridCursorCtrl.OnGridCursorMoved = ( idx ) => _sizeAdjuster.AdjustCursorSizeForTile( idx );
            if ( _stageFileLoader.LastLoadedStagePropData != null )
            {
                foreach ( var prop in _stageFileLoader.LastLoadedStagePropData )
                {
                    _sizeAdjuster.RegisterStagePropOccupied( prop.TileIndex, prop.Size );
                }
            }
            _gridCursorCtrl.Init( 0 );
            _tileDataHdlr.Init();
            _directionConverter.Regist( btlCameraCtrl );
        }

        /// <summary>
        /// 選択グリッドを指定のキャラクターのタイルに合わせます
        /// </summary>
        /// <param name="character">指定キャラクター</param>
        public void ApplyGridCursor2CharacterTile( Character character )
        {
            _gridCursorCtrl.ApplyGridCursor2CharacterTile( character, GridCursorController.CursorType.GRID_CURSOR, false );
        }

        public void ApplyGridCursor2CharacterTileWithFocusCamera( Character character )
        {
            _gridCursorCtrl.ApplyGridCursor2CharacterTile( character, GridCursorController.CursorType.GRID_CURSOR, true );
        }

        /// <summary>
        /// 巻き戻し後にタイル動的データとグリッドカーソルをキャラクターの位置へ同期します
        /// </summary>
        /// <param name="character">同期対象キャラクター</param>
        public void SyncGridCursorAfterRevert( Character character )
        {
            _tileDataHdlr.UpdateTileDynamicDatas();
            _gridCursorCtrl.ApplyGridCursor2CharacterTile( character, GridCursorController.CursorType.GRID_CURSOR, false );
        }

        /// <summary>
        /// ターゲットカーソルの位置を、攻撃可能キャラクターが存在するタイル位置に設定します
        /// </summary>
        /// <param name="isToggleCamera">カメラの切り替えフラグ</param>
        /// <param name="designatedTarget">指定ターゲットキャラクター</param>
        public void ApplyTargetCursor2CharacterTile( bool isToggleCamera, Character designatedTarget = null )
        {
            _gridCursorCtrl.ApplyTargetCursor2CharacterTile( isToggleCamera, designatedTarget );
        }

        /// <summary>
        /// グリッドカーソルにキャラクターをバインドします
        /// </summary>
        /// <param name="state">バインドタイプ</param>
        /// <param name="bindCharacter">バインド対象のキャラクター</param>
        public void BindGridCursor( GridCursorState state, Character character )
        {
            _gridCursorCtrl.BindGridCursor( state, character );
        }

        /// <summary>
        /// グリッドカーソルのキャラクターバインドを解除します
        /// </summary>
        public void UnbindGridCursor()
        {
            _gridCursorCtrl.UnbindGridCursor();
        }

        /// <summary>
        /// 選択グリッドのアクティブ状態を設定します
        /// </summary>
        /// <param name="isActive">設定するアクティブ状態</param>
        public void SetActiveGridCursor( bool isActive )
        {
            _gridCursorCtrl.SetActiveGridCursor( isActive, GridCursorController.CursorType.GRID_CURSOR );
        }

        /// <summary>
        /// 選択グリッドの描画のみを切り替えます。
        /// SetActiveGridCursor(false)とは異なり、非表示の間もカメラの注視点はグリッドの位置へ追従し続けます。
        /// 再び表示する際は、SetVisibleGridCursor(true)またはSetActiveGridCursor(true)を呼んでください。
        /// </summary>
        /// <param name="isVisible">描画するか</param>
        public void SetVisibleGridCursor( bool isVisible )
        {
            _gridCursorCtrl.SetVisibleGridCursor( isVisible, GridCursorController.CursorType.GRID_CURSOR );
        }

        /// <summary>
        /// 選択グリッドが表示中であるかを取得します
        /// </summary>
        public bool IsActiveGridCursor()
        {
            return _gridCursorCtrl.IsActiveGridCursor( GridCursorController.CursorType.GRID_CURSOR );
        }

        public void SetActiveTargetCursor( bool isActive )
        {
            _gridCursorCtrl.SetActiveGridCursor( isActive, GridCursorController.CursorType.TARGET_CURSOR );
        }

        public bool OperateGridCursor( Direction direction )
        {
            return _gridCursorCtrl.OperateGridCursor( direction );
        }

        /// <summary>
        /// 指定方向にグリッドを移動させます
        /// </summary>
        /// <param name="direction">グリッドの移動方向</param>
        /// /// <returns>グリッド移動の有無</returns>
        public bool OperateGridCursorBasedOnCamera( ref Direction direction )
        {
            if( direction == Direction.NONE ) { return false; }

            direction = ConvertDirectionDependOnCameraAngle( direction );
            _gridCursorCtrl.OperateGridCursor( direction );

            return true;
        }

        /// <summary>
        /// 攻撃対象を設定します
        /// </summary>
        /// <param name="direction">グリッドの移動方向</param>
        /// <returns>グリッド移動の有無</returns>
        public bool OperateTargetSelect( Direction direction )
        {
            return _gridCursorCtrl.OperateTargetSelect( direction );
        }

        /// <summary>
        /// グリッドカーソルのインデックス値を取得します
        /// </summary>
        /// <returns>現在の選択グリッドのインデックス値</returns>
        public int GetCurrentGridIndex()
        {
            return _gridCursorCtrl.GetCurrentGridIndex();
        }

        public int GetCurrentTargetIndex()
        {
            return _gridCursorCtrl.GetCurrentTargetIndex();
        }

        /// <summary>
        /// ステージ上の全てのタイルの数を取得します
        /// </summary>
        /// <returns>全てのタイルの数</returns>
        public int GetTileTotalNum()
        {
            return _stageDataProvider.CurrentData.GetTileTotalNum();
        }

        /// <summary>
        /// 2つのタイル間の総レンジ数を求めます
        /// </summary>
        /// <param name="tileIdxA"></param>
        /// <param name="tileIdxB"></param>
        /// <returns>タイルのrowとcolumnにおけるレンジ差の合計</returns>
        public int CalculateTotalRange( int tileIdxA, int tileIdxB )
        {
            (int, int) ranges = CalcurateRanges( tileIdxA, tileIdxB );

            return ranges.Item1 + ranges.Item2;
        }

        /// <summary>
        /// 縦軸と横軸のグリッド数を取得します
        /// </summary>
        /// <returns>縦軸と横軸のグリッド数</returns>
        public (int, int) GetGridNumsXZ()
        {
            return (_stageDataProvider.CurrentData.TileRowNum, _stageDataProvider.CurrentData.TileColNum);
        }

        /// <summary>
        /// 2つのタイル間のタイルレンジを求めます
        /// </summary>
        /// <param name="tileIdxA"></param>
        /// <param name="tileIdxB"></param>
        /// <returns>タイルのrowとcolumnにおけるレンジ差</returns>
        public (int, int) CalcurateRanges( int tileIdxA, int tileIdxB )
        {
            int colNum = _stageDataProvider.CurrentData.TileColNum;

            // タイルインデックスは「行 * 列数 + 列」で振られているため、それぞれを列・行へ分解した上で差を取る。
            // インデックスの差をそのまま列数で割ると、列の大小関係と行の大小関係が逆になる2タイル(右上と左下の関係)で
            // 誤った値になる(例: 列数10でインデックス10(列0,行1)と7(列7,行0)の差は、正しくは列7+行1だが、差3を割ると列3+行0になってしまう)
            int colRange = Math.Abs( ( tileIdxA % colNum ) - ( tileIdxB % colNum ) );
            int rowRange = Math.Abs( ( tileIdxA / colNum ) - ( tileIdxB / colNum ) );

            return (colRange, rowRange);
        }

        /// <summary>
        /// ステージの中心位置を取得します
        /// </summary>
        /// <returns>ステージの中心位置</returns>
        public Vector3 GetCentralPos()
        {
            Vector3 retCentralPos = new Vector3( 0.5f * _stageDataProvider.CurrentData.WidthX(), 0f, 0.5f * _stageDataProvider.CurrentData.WidthZ() );

            return retCentralPos;
        }

        public Vector3 GetCurrentGridPosition()
        {
            TileStaticData tileData = _stageDataProvider.CurrentData.GetTileStaticData( _gridCursorCtrl.GetCurrentGridIndex() );
            return tileData.CharaStandPos;
        }

        public Direction ConvertDirectionDependOnCameraAngle( Direction dir )
        {
            return _directionConverter.ConvertDirectionDependOnCameraAngle( dir );
        }

        /// <summary>
        /// グリッドカーソルの状態を取得します
        /// </summary>
        /// <returns>現在の選択グリッドの状態</returns>
        public GridCursorState GetGridCursorState()
        {
            return _gridCursorCtrl.GetGridCursorState();
        }

        /// <summary>
        /// グリッドカーソルがバインドしているキャラクターを取得します
        /// </summary>
        /// <returns>バインドしているキャラクター(存在しない場合はnull)</returns>
        public Character GetBindCharacterFromGridCursor()
        {
            return _gridCursorCtrl.GetBindCharacterFromGridCursor();
        }

        public void RegisterCharacterOccupied( int anchor, int size )
        {
            _sizeAdjuster.RegisterCharacterOccupied( anchor, size );
        }

        public void UnregisterCharacterOccupied( int anchor, int size )
        {
            _sizeAdjuster.UnregisterCharacterOccupied( anchor, size );
        }

        public void ClearCharacterOccupied()
        {
            _sizeAdjuster.ClearCharacterOccupied();
        }

        public TileStaticData GetTileStaticData( int index )
        {
            return _stageDataProvider.CurrentData.GetTile( index ).StaticData();
        }

        public TileDynamicData GetTileDynamicData( int index )
        {
            return _stageDataProvider.CurrentData.GetTile( index ).DynamicData();
        }

        /// <summary>
        /// 出発地点と目的地から移動経路となるグリッドのインデックスリストを取得します
        /// </summary>
        /// <param name="departGridIndex">出発地グリッドのインデックス</param>
        /// <param name="destGridIndex">目的地グリッドのインデックス</param>
        /// <param name="moverTag">移動を行うキャラクターの勢力</param>
        public List<WaypointInformation> ExtractShortestPath( int departGridIndex, int destGridIndex, int ownerJumpForce, in int[] ownerTileCosts, Dictionary<int, TileDynamicData> movaableTileMap, CHARACTER_TAG moverTag )
        {
            if( departGridIndex == destGridIndex ) { return null; } // 出発地と目的地が同じ場合は経路なし

            List<int> candidataPathIndices = movaableTileMap.Keys.ToList();
            Dijkstra dijkstra   = new Dijkstra( candidataPathIndices.Count );
            StageData stageData = _stageDataProvider.CurrentData;
            int colNum          = stageData.TileColNum;

            // 出発グリッドからのインデックスの差を取得
            for( int i = 0; i + 1 < candidataPathIndices.Count; ++i )
            {
                for( int j = i + 1; j < candidataPathIndices.Count; ++j )
                {
                    (int i2jCost, bool passablei2j ) = _tileDataHdlr.CalcurateTileCost( candidataPathIndices[i], candidataPathIndices[j], ownerJumpForce, in ownerTileCosts, moverTag );
                    (int j2iCost, bool passablej2i ) = _tileDataHdlr.CalcurateTileCost( candidataPathIndices[j], candidataPathIndices[i], ownerJumpForce, in ownerTileCosts, moverTag );

                    // 移動可能な隣接タイル情報をダイクストラに入れる
                    if( passablei2j )
                    {
                        dijkstra.Add( i, j, i2jCost );
                    }
                    if( passablej2i )
                    {
                        dijkstra.Add( j, i, j2iCost );
                    }
                }
            }

            // ダイクストラから出発グリッドから目的グリッドまでの最短経路を得る
            return dijkstra.GetMinRoute( candidataPathIndices.IndexOf( departGridIndex ), candidataPathIndices.IndexOf( destGridIndex ), candidataPathIndices );
        }

        /// <summary>
        /// 指定されたインデックス間のグリッド長を返します
        /// </summary>
        /// <param name="fromIndex">始点インデックス</param>
        /// <param name="toIndex">終点インデックス</param>
        /// <returns>グリッド長</returns>
        public float CalcurateGridLength( int fromIndex, int toIndex )
        {
            var from        = _stageDataProvider.CurrentData.GetTileStaticData( fromIndex ).CharaStandPos;
            var to          = _stageDataProvider.CurrentData.GetTileStaticData( toIndex ).CharaStandPos;
            var gridLength  = ( from - to ).magnitude / TILE_SIZE;

            return gridLength;
        }

        #endregion // PUBLIC_METHOD

        #region PRIVATE_METHOD

        /// <summary>
        /// 頂点配列データをすべて指定の方向へ回転移動させます
        /// </summary>
        /// <param name="vertices">回転させる頂点配列データ</param>
        /// <param name="rotDirection">回転方向</param>
        /// <returns>回転させた頂点配列データ</returns>
        Vector3[] RotationVertices( Vector3[] vertices, Vector3 rotDirection )
        {
            Vector3[] ret = new Vector3[vertices.Length];
            for( int i = 0; i < vertices.Length; i++ )
            {
                ret[i] = Quaternion.LookRotation( rotDirection ) * vertices[i];
            }
            return ret;
        }

        #endregion // PRIVATE_METHOD

        /*
#if UNITY_EDITOR
        [UnityEditor.CustomEditor(typeof(StageController))]
        public class StageControllerEditor : UnityEditor.Editor
        {
            public override void OnInspectorGUI()
            {
                StageController script = target as StageController;

                // ステージ情報からサイズを決める際はサイズ編集を不可にする
                EditorGUI.BeginDisabledGroup(script.isAdjustStageScale);
                script._stageDataProvider.CurrentData.SetTileRowNum( EditorGUILayout.IntField("X方向グリッド数", script._stageDataProvider.CurrentData.TileRowNum) );
                script._stageDataProvider.CurrentData.SetTileColNum( EditorGUILayout.IntField("Z方向グリッド数", script._stageDataProvider.CurrentData.TileColNum) );
                EditorGUI.EndDisabledGroup();

                base.OnInspectorGUI();
            }
        }
#endif // UNITY_EDITOR
        */
    }
}
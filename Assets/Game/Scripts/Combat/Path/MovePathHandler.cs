using Frontier.Entities;
using Frontier.Stage;
using System.Collections.Generic;
using UnityEngine;
using Zenject;

/// <summary>
/// タイル間を移動する際に求めるパスの作成・管理を行うハンドラです。
/// 複数キャラクター同時移動を行った際や突撃スキル使用時には各キャラクターでパスを計算、保持する必要があるため、
/// キャラクター1人1人が持つ設計となっています。
/// </summary>
public class MovePathHandler
{
    [Inject] private StageController _stageCtrl  = null;

    private int _focusedWaypointIndex                   = 0;                                // _proposedMovePathをトレースする際に用いるインデックス値
    private Character _owner = null;
    private List<WaypointInformation> _proposedMovePath = new List<WaypointInformation>();  // 計算から得られる移動パス
    public List<WaypointInformation> ProposedMovePath => _proposedMovePath;

    /// <summary>
    /// 初期化します
    /// </summary>
    public void Init( Character owner )
    {
        _focusedWaypointIndex   = 0;
        _owner = owner;
    }

    public void Dispose()
    {
        _proposedMovePath.Clear();
        _proposedMovePath = null;
        _owner = null;
        _stageCtrl = null;
    }

    /// <summary>
    /// 目標とするタイルを更新するため、インデックスをインクリメントします
    /// </summary>
    public void IncrementFocusedWaypointIndex() { ++_focusedWaypointIndex; }

    /// <summary>
    /// 取得したパス上から、インデックスから参照されるタイルのインデックス値を取得します
    /// </summary>
    /// <returns>参照されるタイルのインデックス値</returns>
    public int GetFocusedWaypointIndex()
    {
        return _proposedMovePath[_focusedWaypointIndex].TileIndex;
    }

    /// <summary>
    /// pathのトレースが終了しているかを取得します
    /// </summary>
    /// <returns>トレースが終了したか否か</returns>
    public bool IsEndPathTrace()
    {
        return _proposedMovePath.Count <= _focusedWaypointIndex;
    }

    /// <summary>
    /// 出発地点と目標地点を指定して、最短移動ルートを取得します
    /// </summary>
    /// <param name="dprtTileIndex">出発地点となるタイルのインデックス値</param>
    /// <param name="destTileIndex">目標地点となるタイルのインデックス値</param>
    /// <param name="ownerJumpForce">移動キャラクターのジャンプ力</param>
    /// <param name="ownerTileCosts">移動キャラクターの各タイルの移動コスト</param>
    public bool FindMovePath( int dprtTileIndex, int destTileIndex, int ownerJumpForce, in int[] ownerTileCosts, Dictionary<int, TileDynamicData> moveableTileMap )
    {
        if ( moveableTileMap.Count <= 0 )
        {
            Debug.LogError( "_candidatePathIndices is not set up. Please check." );
            return false;
        }

        _proposedMovePath.Clear();

        var route = _stageCtrl.ExtractShortestPath( dprtTileIndex, destTileIndex, ownerJumpForce, in ownerTileCosts, moveableTileMap, _owner.GetCharacterKey().CharacterTag );
        if( route == null ) { return false; }
        _proposedMovePath = route;

        if ( 0 < _proposedMovePath.Count )
        {
            _focusedWaypointIndex = 0;

            return true;
        }

        return false;
    }

    /// <summary>
    /// _ownerが移動可能、及び位置することが出来るタイルを考慮した上で、出発地点と目標地点を指定して最短移動ルートを取得します。
    /// 移動操作をしてる最中に移動ルートを探索するといった、動的な状況で使用します。
    /// </summary>
    /// <param name="departingTileIndex">出発地点のタイルインデックス</param>
    /// <param name="destinationlTileIndex">目標地点のタイルのインデックス</param>
    /// <returns>ルート取得の可否</returns>
    public bool FindActuallyMovePath( int departingTileIndex, int destinationlTileIndex, int ownerJumpForce, int[] ownerTileCosts, bool isEndPathTrace, ActionableTileData actionableTileMap )
    {
        if ( actionableTileMap.MoveableTileMap.Count <= 0 )
        {
            Debug.LogError( "_candidatePathIndices is not set up. Please check." );
            return false;
        }

        // 指定のインデックス位置にキャラクターが留まれない場合は失敗
        if( !CanStandOnTile( actionableTileMap.GetMoveableTile( destinationlTileIndex ) ) ) { return false; }

        var route = _stageCtrl.ExtractShortestPath( departingTileIndex, destinationlTileIndex, ownerJumpForce, in ownerTileCosts, actionableTileMap.MoveableTileMap, _owner.GetCharacterKey().CharacterTag );
        if ( route == null ) { return false; }
        // 現在のパストレースが終了していない場合は、直近のwaypointを移動対象として先頭に登録
        if ( !isEndPathTrace )
        {
            _proposedMovePath.Insert( 0, _proposedMovePath[_focusedWaypointIndex]);
            // 先頭要素以外は削除
            if ( 1 < _proposedMovePath.Count ) { _proposedMovePath.RemoveRange( 1, _proposedMovePath.Count - 1 ); }
        }
        else { _proposedMovePath.Clear(); }
        _proposedMovePath.AddRange( route );    // 連結させることで、パストレースの終了の有無に関わらず新しいパスを作成

        if ( 0 < _proposedMovePath.Count )
        {
            _focusedWaypointIndex = 0;

            return true;
        }

        return false;
    }

    /// <summary>
    /// 渡されたパスの長さを指定の長さに調整し、保持します。
    /// 移動レンジ内で最も先にある、立つことが出来るタイルを終点とします。
    /// avoidTilesが指定されている場合は、それらのタイルを避けて、移動レンジ内で最も先にある立てるタイルを終点とします
    /// (避けるべきタイル以外に立てるタイルが無い場合は、避けずに最も先のタイルとします)。
    /// </summary>
    /// <param name="range">移動可能レンジ</param>
    /// <param name="adjustTargetPath">調整対象のパス</param>
    /// <param name="avoidTiles">終点として避けるタイル(他の味方が攻撃を行う位置として必要としているタイル等)。nullの場合は避けない</param>
    public void AdjustPathToRangeAndSet(  int range, int jumpForce, in List<WaypointInformation> adjustTargetPath, IReadOnlyDictionary<int, float> avoidTiles = null )
    {
        _proposedMovePath.Clear();

        if( adjustTargetPath == null || adjustTargetPath.Count <= 0 ) { return; }

        int prevCost            = 0;   // 下記routeCostは各インデックスまでの合計値コストなので、差分を得る必要がある
        int reachableTileIndex  = -1;  // 未発見を示す無効値
        int unavoidedTileIndex  = -1;  // 避けるべきタイルではない、立てるタイル(未発見を示す無効値)

        // 得られたルートのうち、移動可能なインデックス値を辿る
        foreach ( WaypointInformation p in adjustTargetPath )
        {
            range -= ( p.MoveCost - prevCost );
            prevCost = p.MoveCost;

            // 移動レンジを超えれば終了
            if ( range < 0 ) { break; }
            // 立てるタイルであることを確認して更新
            var tileData = _stageCtrl.GetTileDynamicData( p.TileIndex );
            if ( !tileData.IsStandableBy( _owner.GetCharacterKey() ) ) { continue; }

            reachableTileIndex = p.TileIndex;
            if( avoidTiles == null || !avoidTiles.ContainsKey( p.TileIndex ) ) { unavoidedTileIndex = p.TileIndex; }
        }

        // 移動可能なタイルが1つも見つからなかった場合はパスを空のまま返す
        if( reachableTileIndex < 0 ) { return; }

        // 避けるべきタイル以外に立てるタイルがあれば、そちらを終点とする
        if( 0 <= unavoidedTileIndex ) { reachableTileIndex = unavoidedTileIndex; }

        // 目的地となるタイルのインデックス値より、後方のインデックス値のタイル情報をリストから削除
        int removeBaseIndex = adjustTargetPath.FindIndex(item => item.TileIndex == reachableTileIndex) + 1;
        int removeCount     = adjustTargetPath.Count - removeBaseIndex;
        adjustTargetPath.RemoveRange( removeBaseIndex, removeCount );

        _proposedMovePath = adjustTargetPath;
    }

    /// <summary>
    /// 指定のタイルの位置に留まることが出来るかを判定します
    /// </summary>
    /// <param name="tileIdx">指定のタイル位置のインデックス</param>
    /// <param name="moveableTileMap">移動可否を示すタイルマップ</param>
    /// <returns>留まることの可否</returns>
    public bool CanStandOnTile( TileDynamicData tileDynamicData )
    {
        return ( null != tileDynamicData ) && tileDynamicData.IsStandableBy( _owner.GetCharacterKey() );
    }

    public TileStaticData GetFocusedTileStaticData()
    {
        return _stageCtrl.GetTileStaticData( _proposedMovePath[_focusedWaypointIndex].TileIndex );
    }

    public void ClearMovePath()
    {
        _focusedWaypointIndex = 0;
        _proposedMovePath.Clear();
    }
}
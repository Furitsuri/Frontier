using Frontier.Registries;
using Frontier.Stage;
using System.Collections.Generic;
using UnityEngine;
using Zenject;

/// <summary>
/// 1キャラクター分の、空中を移動するスキルの移動経路の表示(AirMovePathView)を配置・管理します。
/// ActionRangeController が所有します。表示は初めて配置する際に生成し、以降は使い回します。
/// </summary>
public class AirMovePathPlacer
{
    [Inject] private HierarchyBuilderBase _hierarchyBld = null;
    [Inject] private PrefabRegistry       _prefabReg    = null;
    [Inject] private StageController      _stageCtrl    = null;

    private AirMovePathView _view = null;
    private readonly List<Vector3> _obstacleTops = new List<Vector3>();

    /// <summary>
    /// 出発タイルから着地タイルまで、直線上のタイルを飛び越える経路を表示します
    /// </summary>
    /// <param name="step">1タイル進む毎のタイルインデックスの増分</param>
    /// <param name="tileCount">出発タイルから着地タイルまでのタイル数</param>
    public void Place( int departureTileIndex, int destinationTileIndex, int step, int tileCount )
    {
        if( _view == null )
        {
            _view = _hierarchyBld.CreateComponentAndOrganize<AirMovePathView>( _prefabReg.AirMovePathPrefab, true );
        }

        // 途中の各タイルの上端(キャラクターが立っている場合はその頭上)を、軌道が越えるべき障害物とする
        _obstacleTops.Clear();
        for( int i = 1; i < tileCount; ++i )
        {
            int tileIndex   = departureTileIndex + step * i;
            var top         = _stageCtrl.GetTileStaticData( tileIndex ).CharaStandPos;
            if( _stageCtrl.GetTileDynamicData( tileIndex ).CharaKey.IsValid() ) { top.y += Constants.JUMP_SLASH_CHARACTER_HEIGHT; }
            _obstacleTops.Add( top );
        }

        _view.Show(
            _stageCtrl.GetTileStaticData( departureTileIndex ).CharaStandPos,
            _stageCtrl.GetTileStaticData( destinationTileIndex ).CharaStandPos,
            _obstacleTops );
    }

    /// <summary>
    /// 表示を消去します
    /// </summary>
    public void Clear()
    {
        if( _view != null ) { _view.Hide(); }
    }

    /// <summary>
    /// 表示のオブジェクトを破棄します
    /// </summary>
    public void Dispose()
    {
        if( _view != null ) { Object.Destroy( _view.gameObject ); }
        _view = null;
    }
}

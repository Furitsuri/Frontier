using Frontier.Combat;
using Frontier.Registries;
using Frontier.Stage;
using System;
using System.Collections.Generic;
using Zenject;

/// <summary>
/// 1キャラクター分の、移動を伴うスキル(ダッシュ斬り・ジャンプ斬り等)の移動経路の表示を配置・管理します。
/// 経路の示し方はスキルの移動経路の種別(MovePathStyle)で切り替えます。
///  ・地上(GROUND) : 経路上のタイルを、出発地点から着地点へ塗り進める軌跡で示す(敵の予兆と同じAttackTelegraphAreaViewを用いる)
///  ・空中(AIR)    : 出発地点から着地点までの山なりの軌道を、流れる点の軌跡で示す(AirMovePathView)
/// ActionRangeController が所有します。各表示は初めて配置する際に生成し、以降は使い回します。
/// </summary>
public class MovingSkillPathPlacer
{
    [Inject] private HierarchyBuilderBase _hierarchyBld        = null;
    [Inject] private PrefabRegistry       _prefabReg           = null;
    [Inject] private StageController      _stageCtrl           = null;
    [Inject] private IStageDataProvider   _stageDataProvider   = null;

    private AttackTelegraphAreaView _groundView = null;
    private AirMovePathView         _airView    = null;
    private readonly List<int>      _pathTileIndices = new List<int>();
    private readonly List<UnityEngine.Vector3> _obstacleTops = new List<UnityEngine.Vector3>();

    // 表示中の経路。同じ経路が指定された場合に、軌跡のアニメーションを途切れさせないよう表示を維持するために保持する
    private bool          _isShowing                  = false;
    private int           _shownDepartureTileIndex    = -1;
    private int           _shownDestinationTileIndex  = -1;
    private MovePathStyle _shownPathStyle             = MovePathStyle.GROUND;

    /// <summary>
    /// 出発タイルから着地タイルまでの直線の経路を表示します。
    /// 表示中と同じ経路が指定された場合は、軌跡のアニメーションを途切れさせないよう、表示を維持します
    /// </summary>
    public void Place( int departureTileIndex, int destinationTileIndex, MovePathStyle pathStyle )
    {
        if( _isShowing && departureTileIndex == _shownDepartureTileIndex && destinationTileIndex == _shownDestinationTileIndex && pathStyle == _shownPathStyle ) { return; }

        Clear();

        int colNum      = _stageCtrl.GetGridNumsXZ().Item2;
        int delta       = destinationTileIndex - departureTileIndex;
        int step        = ( delta % colNum == 0 ) ? colNum * Math.Sign( delta / colNum ) : Math.Sign( delta );
        int tileCount   = Math.Abs( delta / step );

        if( MovePathStyle.AIR == pathStyle ) { PlaceAir( departureTileIndex, destinationTileIndex, step, tileCount ); }
        else                                 { PlaceGround( departureTileIndex, destinationTileIndex, step, tileCount ); }

        _isShowing                 = true;
        _shownDepartureTileIndex   = departureTileIndex;
        _shownDestinationTileIndex = destinationTileIndex;
        _shownPathStyle            = pathStyle;
    }

    /// <summary>
    /// 表示を消去します
    /// </summary>
    public void Clear()
    {
        if( _groundView != null ) { _groundView.Hide(); }
        if( _airView != null )    { _airView.Hide(); }
        _isShowing = false;
    }

    /// <summary>
    /// 表示のオブジェクトを破棄します
    /// </summary>
    public void Dispose()
    {
        if( _groundView != null ) { _groundView.Remove(); }
        if( _airView != null )    { UnityEngine.Object.Destroy( _airView.gameObject ); }
        _groundView = null;
        _airView    = null;
        _isShowing  = false;
    }

    /// <summary>
    /// 地上の経路を、出発タイルの次のタイルから着地タイルまで(通過するタイルと着地先)の塗りの軌跡で示します
    /// </summary>
    private void PlaceGround( int departureTileIndex, int destinationTileIndex, int step, int tileCount )
    {
        if( _groundView == null )
        {
            _groundView = _hierarchyBld.CreateComponentAndOrganize<AttackTelegraphAreaView>( _prefabReg.GroundMovePathAreaPrefab, true );
        }

        _pathTileIndices.Clear();
        for( int i = 1; i <= tileCount; ++i )
        {
            _pathTileIndices.Add( departureTileIndex + step * i );
        }

        _groundView.Show( _stageDataProvider.CurrentData, _pathTileIndices );
        _groundView.PlaySweep( departureTileIndex, destinationTileIndex );
    }

    /// <summary>
    /// 空中の経路を、途中のタイル(及びそこに立つキャラクター)を飛び越える山なりの点の軌跡で示します
    /// </summary>
    private void PlaceAir( int departureTileIndex, int destinationTileIndex, int step, int tileCount )
    {
        if( _airView == null )
        {
            _airView = _hierarchyBld.CreateComponentAndOrganize<AirMovePathView>( _prefabReg.AirMovePathPrefab, true );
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

        _airView.Show(
            _stageCtrl.GetTileStaticData( departureTileIndex ).CharaStandPos,
            _stageCtrl.GetTileStaticData( destinationTileIndex ).CharaStandPos,
            _obstacleTops );
    }
}

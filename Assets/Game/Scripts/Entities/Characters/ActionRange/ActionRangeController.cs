using Frontier.Battle;
using Frontier.Combat;
using Frontier.Stage;
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Zenject;

namespace Frontier.Entities
{
    public class ActionRangeController
    {
        private BattleRoutineController  _btlRtnCtrl              = null;
        private StageController          _stageCtrl               = null;
        private Character                _owner                   = null;
        private MovePathHandler          _movePathHandler         = null;
        private ActionableTileData       _actionableTileData      = null;
        private ActionableRangeRenderer  _actionableRangeRdr     = null;
        private MoveDirectionArrowPlacer _moveDirectionArrowPlacer = null;
        private MovingSkillPathPlacer    _movingSkillPathPlacer   = null;
        private SkillRangeRules          _skillRangeRules         = SkillRangeRules.Default;
        private int                      _skillMaxRange           = 0;
        private Action<TargetingRangeContext, bool, bool, int, int, ActionableTileData>[] RefreshTargetableRangeCallbacks;

        /// <summary>
        /// 直近にSetupAttackableRangeData(int,ActiveSkillID)で設定したスキルの最大レンジ
        /// (移動を伴うスキルでは着地可能な最大距離。攻撃対象として含める先のタイル数は含まない)
        /// </summary>
        public int SkillMaxRange => _skillMaxRange;
        public MovePathHandler MovePathHdlr => _movePathHandler;
        public ActionableTileData ActionableTileData => _actionableTileData;
        public ActionableRangeRenderer ActionableRangeRdr => _actionableRangeRdr;

        [Inject] public ActionRangeController( HierarchyBuilderBase hierarchyBld, BattleRoutineController btlRtnCtrl, StageController stageCtrl )
        {
            _btlRtnCtrl = btlRtnCtrl;
            _stageCtrl  = stageCtrl;

            LazyInject.GetOrCreate( ref _actionableTileData,       () => hierarchyBld.InstantiateWithDiContainer<ActionableTileData>( false ) );
            LazyInject.GetOrCreate( ref _movePathHandler,          () => hierarchyBld.InstantiateWithDiContainer<MovePathHandler>( false ) );
            LazyInject.GetOrCreate( ref _actionableRangeRdr,       () => hierarchyBld.InstantiateWithDiContainer<ActionableRangeRenderer>( false ) );
            LazyInject.GetOrCreate( ref _moveDirectionArrowPlacer, () => hierarchyBld.InstantiateWithDiContainer<MoveDirectionArrowPlacer>( false ) );
            LazyInject.GetOrCreate( ref _movingSkillPathPlacer,    () => hierarchyBld.InstantiateWithDiContainer<MovingSkillPathPlacer>( false ) );

            RefreshTargetableRangeCallbacks = new Action<TargetingRangeContext, bool, bool, int, int, ActionableTileData>[( int ) TargetingMode.NUM]
            {
                NormalAttackTargetingRange.RefreshTargetableRange,    // TargetingMode.NORMAL_ATTACK
                PartOfRangeTargetingRange.RefreshTargetableRange,     // TargetingMode.PART_OF_RANGE
                DirectionalTargetingRange.RefreshTargetableRange,     // TargetingMode.DIRECTIONAL
                AllTargetingRange.RefreshTargetableRange,             // TargetingMode.ALL
            };
        }

        public void Init( Character owner )
        {
            _owner = owner;

            _actionableTileData.Init();
            _movePathHandler.Init( owner );
            _actionableRangeRdr.Init( owner, _actionableTileData );
            _moveDirectionArrowPlacer.Init( owner.GetCharacterKey() );
        }

        public void Dispose()
        {
            _actionableRangeRdr.Dispose();
            _actionableTileData.Dispose();
            _movePathHandler.Dispose();
            _moveDirectionArrowPlacer.ClearArrows();
            _movingSkillPathPlacer.Dispose();

            _owner                    = null;
            _actionableRangeRdr       = null;
            _actionableTileData       = null;
            _movePathHandler          = null;
            _moveDirectionArrowPlacer = null;
            _movingSkillPathPlacer    = null;
        }
        public void SetupActionableRangeData( int dprtTileIdx, float dprtTileHeight )
        {
            ExtractActionableRangeData( dprtTileIdx, dprtTileHeight, ref _actionableTileData );
        }

        /// <summary>
        /// 移動可能範囲、及びそこから攻撃可能な範囲を、渡されたActionableTileDataへ計算します
        /// (SetupActionableRangeDataと危険範囲表示の共通処理)
        /// </summary>
        private void ExtractActionableRangeData( int dprtTileIdx, float dprtTileHeight, ref ActionableTileData targetTileData, TileOccupancyOverride occupancyOverride = null )
        {
            targetTileData.Init();

            var charaParam  = _owner.GetStatusRef;
            var mvRng       = charaParam.moveRange;
            var jmp         = charaParam.jumpForce;
            var atkRng      = !_owner.BattleParams.TmpParam.IsEndCommand[( int ) COMMAND_TAG.ATTACK] ? _owner.GetStatusRef.maxAttackRange : 0;

            _stageCtrl.TileDataHdlr().ExtractActionableRangeData( dprtTileIdx, mvRng, jmp, atkRng, dprtTileHeight, _owner.BattleLogic.TileCostTable, _owner.GetCharacterKey(), ref targetTileData, occupancyOverride, charaParam.EffectiveMinAttackRange );
        }

        /// <summary>
        /// 通常攻撃用に攻撃可能な範囲を設定します
        /// </summary>
        /// <param name="dprtTileIdx"></param>
        public void SetupAttackableRangeData( int dprtTileIdx )
        {
            _actionableTileData.Init();
            _skillRangeRules = SkillRangeRules.Default;

            var atkRng = !_owner.BattleParams.TmpParam.IsEndCommand[( int ) COMMAND_TAG.ATTACK] ? _owner.GetStatusRef.maxAttackRange : 0;

            _stageCtrl.TileDataHdlr().ExtractAttackableData( dprtTileIdx, atkRng, RangeShape.FROM_MYSELF, _owner.GetCharacterKey(), ref _actionableTileData, minAtkRng: _owner.GetStatusRef.EffectiveMinAttackRange );
        }

        /// <summary>
        /// 表示用のActionableTileDataには影響を与えず、指定の出発タイルから通常攻撃を行った場合の攻撃可能範囲を、渡されたActionableTileDataへ計算します。
        /// 攻撃コマンドの実行済み状態は考慮しないため、必要に応じて呼び出し側で判定してください。
        /// </summary>
        public void ExtractAttackableRangeDataForNormalAttack( int dprtTileIdx, ActionableTileData targetTileData )
        {
            targetTileData.Init();
            _stageCtrl.TileDataHdlr().ExtractAttackableData( dprtTileIdx, _owner.GetStatusRef.maxAttackRange, RangeShape.FROM_MYSELF, _owner.GetCharacterKey(), ref targetTileData, minAtkRng: _owner.GetStatusRef.EffectiveMinAttackRange );
        }

        /// <summary>
        /// 現在の位置から、指定のキャラクターへ通常攻撃が届くかを取得します(距離に加え、高低差等も通常攻撃と同じ基準で判定します)。
        /// 表示用のActionableTileDataには影響を与えません
        /// </summary>
        public bool CanReachByNormalAttack( Character target )
        {
            var tileData = new ActionableTileData();
            ExtractAttackableRangeDataForNormalAttack( _owner.BattleParams.TmpParam.CurrentTileIndex, tileData );

            return tileData.AttackableTileMap.ContainsKey( target.BattleParams.TmpParam.CurrentTileIndex );
        }

        /// <summary>
        /// スキルによる攻撃用に攻撃可能な範囲を設定します
        /// </summary>
        /// <param name="dprtTileIdx"></param>
        /// <param name="useSkillID"></param>
        public void SetupAttackableRangeData( int dprtTileIdx, ActiveSkillID useSkillID )
        {
            if( !ActiveSkillsData.IsTransitionSkill( useSkillID ) )
            {
                Debug.LogError( "攻撃用のスキル以外のスキルが指定されています。" );

                return;
            }

            _skillRangeRules = SkillRangeRules.Get( useSkillID, _stageCtrl, _owner );
            _skillMaxRange   = ResolveSkillMaxRange( dprtTileIdx, useSkillID, _skillRangeRules );

            ExtractAttackableRangeDataForSkill( dprtTileIdx, useSkillID, _skillRangeRules, ref _actionableTileData );
        }

        /// <summary>
        /// 表示用のActionableTileData(及びゴースト表示関連のフィールド)には影響を与えず、
        /// 指定スキルが実行可能かどうかのみを判定します。
        /// 移動を伴うスキルは、攻撃対象の有無によらず着地可能なタイルが範囲内に存在すれば実行可能とします。
        /// それ以外のスキルは、攻撃範囲内に攻撃対象が存在する場合のみ実行可能とします。
        /// スキル選択画面などで、範囲プレビューを崩さずに使用可否を判定したい場合に使用します。
        /// </summary>
        public bool IsSkillExecutableAt( int dprtTileIdx, ActiveSkillID useSkillID )
        {
            if( !ActiveSkillsData.IsTransitionSkill( useSkillID ) ) { return false; }

            var rules        = SkillRangeRules.Get( useSkillID, _stageCtrl, _owner );
            var tempTileData = new ActionableTileData();
            ExtractAttackableRangeDataForSkill( dprtTileIdx, useSkillID, rules, ref tempTileData );

            if( ActiveSkillsData.data[( int ) useSkillID].IsMovingSkill )
            {
                // 対象選択時と同じ着地先の決定処理を用いて、いずれかの方向に着地先が存在するかを判定する
                return DirectionalTargetingRange.HasLandingTileInAnyDirection( dprtTileIdx, tempTileData, _stageCtrl, _owner.GetCharacterKey(), rules );
            }

            foreach( var data in tempTileData.AttackableTileMap )
            {
                if( Methods.HasAnyFlag( data.Value.Flag, TileBitFlag.ATTACKABLE_TARGET_EXIST ) ) { return true; }
            }

            return false;
        }

        /// <summary>
        /// 指定スキルの攻撃可能範囲を、渡されたActionableTileDataへ計算します
        /// (SetupAttackableRangeData(int,ActiveSkillID)とIsSkillExecutableAtの共通処理。表示用のActionableTileDataには影響を与えません)
        /// </summary>
        public void ExtractAttackableRangeDataForSkill( int dprtTileIdx, ActiveSkillID useSkillID, SkillRangeRules rules, ref ActionableTileData targetTileData )
        {
            ActiveSkillsData.Data skillData = ActiveSkillsData.data[( int ) useSkillID];

            // 着地タイルの先の相手を攻撃するスキル等のため、最大レンジに攻撃対象として含める分のタイル数を加える
            var atkRng = ResolveSkillMaxRange( dprtTileIdx, useSkillID, rules ) + rules.TargetableRangeMargin;

            targetTileData.Init();
            _stageCtrl.TileDataHdlr().ExtractAttackableData( dprtTileIdx, atkRng, skillData.RangeShape, _owner.GetCharacterKey(), ref targetTileData, rules.PostProcessor, rules.Reachability, rules.TargetFaction, ResolveSkillMinRange( useSkillID ) );

            // 自軍を対象とするスキル(回復等)は使用者自身も対象とするため、出発タイル(使用者自身が立っているタイル)も範囲に含める
            // (範囲の計算では出発タイルは登録されないため、ここで加える)
            if( TargetFaction.OWN_SIDE == rules.TargetFaction )
            {
                AddOriginTileAsTarget( dprtTileIdx, targetTileData );
            }
        }

        /// <summary>
        /// 出発タイルを、使用者自身が対象として存在するタイルとして範囲に加えます
        /// </summary>
        private void AddOriginTileAsTarget( int dprtTileIdx, ActionableTileData targetTileData )
        {
            // 基データを直接変更しないよう、クローンに対してフラグを設定する
            var originTileData = _stageCtrl.GetTileDynamicData( dprtTileIdx ).DeepClone();
            Methods.SetBitFlag( ref originTileData.Flag, TileBitFlag.ATTACKABLE | TileBitFlag.ATTACKABLE_TARGET_EXIST );

            targetTileData.AddAttackableTile( dprtTileIdx, originTileData );
        }

        /// <summary>
        /// 指定スキルの最大レンジを求めます。
        /// スキル固有の求め方が無い場合、スキルの効果範囲の値を用います(負の値の場合はキャラクターの攻撃レンジ)
        /// </summary>
        public int ResolveSkillMaxRange( int dprtTileIdx, ActiveSkillID useSkillID, SkillRangeRules rules )
        {
            if( rules.MaxRangeResolver != null ) { return rules.MaxRangeResolver( dprtTileIdx ); }

            ActiveSkillsData.Data skillData = ActiveSkillsData.data[( int ) useSkillID];
            return ( skillData.RangeValue < 0 ) ? _owner.GetStatusRef.maxAttackRange : skillData.RangeValue;
        }

        /// <summary>
        /// 指定スキルの最小レンジを求めます。キャラクターの攻撃レンジを用いるスキルは、最小攻撃レンジも適用されます
        /// </summary>
        private int ResolveSkillMinRange( ActiveSkillID useSkillID )
        {
            return ( ActiveSkillsData.data[( int ) useSkillID].RangeValue < 0 ) ? _owner.GetStatusRef.EffectiveMinAttackRange : 1;
        }

        public void ClearActionableRangeData()
        {
            _actionableTileData.Init();
        }

        /// <summary>
        /// 範囲データと、その描画を消去します
        /// </summary>
        /// <param name="isKeepDangerRange">危険範囲の表示を残すかどうか</param>
        public void ClearActionableRangeDataWithRender( bool isKeepDangerRange = false )
        {
            if( isKeepDangerRange )
            {
                _actionableRangeRdr.ClearTileMeshesByTypeKeepingDangerRange( TileMapType.MOVEABLE | TileMapType.ATTACKABLE | TileMapType.TARGETABLE | TileMapType.QUEUED );
            }
            else
            {
                _actionableRangeRdr.ClearTileMeshesAllType();
            }

            ClearActionableRangeData();
        }

        public void RefreshTargetableRange( TargetingMode targetingMode, bool isFirstRefresh, bool isWithMove, int tileIndex, int currentRange )
        {
            if( _actionableTileData.IsEmpty() )
            {
                Debug.LogError("アクション可能範囲が設定されていない状態で対象範囲指定の処理が呼び出されています。");
                return;
            }

            // 描画されている攻撃範囲のメッシュを一度全てクリアする
            _actionableRangeRdr.ClearTileMeshesAllType();
            // ターゲット対象タイルのインデックスを一度クリアする
            _actionableTileData.ClearAttackTargetTileIndicies();
            // ターゲット可能タイルのインデックスを一度クリアする
            _actionableTileData.ClearTargetableTile();
            // ターゲットモードに合ったコールバックを呼び出す
            var context = new TargetingRangeContext { BtlRtnCtrl = _btlRtnCtrl, Owner = _owner, StageCtrl = _stageCtrl, Rules = _skillRangeRules };
            RefreshTargetableRangeCallbacks[( int ) targetingMode]( context, isFirstRefresh, isWithMove, tileIndex, currentRange, _actionableTileData );
            // 攻撃範囲再描画も併せて行う
            DrawAttackableRange();
        }

        /// <summary>
        /// 条件を指定して移動可能範囲を設定します
        /// </summary>
        /// <param name="setup"></param>
        /// <param name="condition"></param>
        /// <param name="args"></param>
        public void SetupMoveableRangeDataFilterByCondition( Func<TileDynamicData[]> setup, Func<TileDynamicData, object[], bool> condition, params object[] args )
        {
            _actionableTileData.Init();

            _stageCtrl.TileDataHdlr().ExtractMoveableRangeDataFilterByCondition( ref _actionableTileData, setup, condition, args );
        }

        public void ToggleDisplayDangerRange( in Color color )
        {
            SetDisplayDangerRange( !_actionableRangeRdr.IsShowingAttackableRange, color );
        }

        public void SetDisplayDangerRange( bool isShow, in Color color )
        {
            if( !isShow )
            {
                _actionableRangeRdr.HideDangerRange();
                return;
            }

            if( _actionableRangeRdr.IsShowingAttackableRange ) { return; }

            _actionableRangeRdr.ShowDangerRange( ExtractDangerTileIndices(), color );
        }

        /// <summary>
        /// 危険範囲(現在の位置から移動した上で攻撃出来るタイル)のタイル番号を求めます。
        /// カーソルを合わせている間の範囲表示等で用いる_actionableTileDataを書き換えないよう、一時的なデータへ計算します
        /// </summary>
        /// <param name="occupancyOverride">計算上のキャラクター配置の差し替え(移動操作中のキャラクターの移動前の位置を空け、移動先に立たせるなど)。nullの場合は現在の配置のまま計算します</param>
        public ICollection<int> ExtractDangerTileIndices( TileOccupancyOverride occupancyOverride = null )
        {
            return ExtractDangerRangeTileIndices( occupancyOverride ).attackable;
        }

        /// <summary>
        /// 危険範囲(現在の位置から移動した上で攻撃出来るタイル)と、その際に通過・到達出来るタイルのタイル番号を求めます。
        /// 通過出来るタイルには、立ち止まれない(他のキャラクターがいる)タイルも含みます。
        /// 特定のタイルを塞いだ場合に危険範囲が変わり得るか(そのタイルを通過する経路があるか)の判定に用います
        /// </summary>
        /// <param name="occupancyOverride">計算上のキャラクター配置の差し替え。nullの場合は現在の配置のまま計算します</param>
        public (ICollection<int> attackable, ICollection<int> moveable) ExtractDangerRangeTileIndices( TileOccupancyOverride occupancyOverride = null )
        {
            int dprtTileIndex   = _owner.BattleParams.TmpParam.CurrentTileIndex;
            var data            = _stageCtrl.GetTileStaticData( dprtTileIndex );
            var dangerTileData  = new ActionableTileData();
            ExtractActionableRangeData( dprtTileIndex, data.Height, ref dangerTileData, occupancyOverride );

            return (dangerTileData.AttackableTileMap.Keys, dangerTileData.MoveableTileMap.Keys);
        }

        /// <summary>
        /// 移動可能範囲を描画します
        /// </summary>
        /// <param name="style">タイルメッシュの見せ方</param>
        public void DrawMoveableRange( TileMeshStyle style = TileMeshStyle.NORMAL )
        {
            _actionableRangeRdr.DrawRange( TileMapType.MOVEABLE, tileData => new (MeshType, bool)[]
            {
                ( MeshType.REACHABLE_ATTACK,        Methods.HasAnyFlag(tileData.Flag, TileBitFlag.REACHABLE_ATTACK) ),
                ( MeshType.MOVE,                    0 <= tileData.EstimatedMoveRange ),
            }, style );
        }

        /// <summary>
        /// 移動可能なタイルのみを描画します。DrawMoveableRangeと異なり、攻撃が到達可能な立ち位置(REACHABLE_ATTACK)も
        /// 移動可能タイルとして描画するため、攻撃に関する色が混ざりません(複数キャラクターの移動範囲を同時に示す場合など)
        /// </summary>
        public void DrawMoveOnlyRange()
        {
            _actionableRangeRdr.DrawRange( TileMapType.MOVEABLE, tileData => new (MeshType, bool)[]
            {
                ( MeshType.MOVE,                    0 <= tileData.EstimatedMoveRange ),
            } );
        }

        /// <summary>
        /// 攻撃可能範囲及びターゲット可能範囲を描画します。
        /// 移動を伴うスキルの対象選択中(着地先が定まっている間)は、以下の表示規格に従い、ターゲット可能範囲を内訳ごとに描き分けます。
        ///  ・赤(濃)   : 攻撃が及ぶタイル。この色のタイルにいる相手のみがダメージを受ける(赤はダメージの発生のみを表す)
        ///  ・黄       : 着地先のタイル
        ///  ・塗り無し : 移動で通過する、または飛び越えるだけのタイル。経路は別途示す(ShowMovingSkillPath参照。地上は経路上のタイルの塗りの軌跡、空中は山なりの点の軌跡で示す)
        ///  ・赤(薄)   : 向きを変えた場合に範囲となり得るタイル(現在の向きでは攻撃は及ばない)
        /// </summary>
        /// <param name="style">タイルメッシュの見せ方</param>
        public void DrawAttackableRange( TileMeshStyle style = TileMeshStyle.NORMAL )
        {
            bool isMovingSkillPreview = _actionableTileData.HasMovingSkillTiles;
            var  targetableMap        = _actionableTileData.TargetableTileMap;

            // メッシュタイプとそれに対応する描画条件( MEMO : 描画優先度の高い順に並べること )
            // 移動を伴うスキルの対象選択中は、濃い赤を攻撃が及ぶタイルのみに用いるため、現在の向き以外の相手のいるタイルも薄い赤とする。
            // また、ターゲット可能タイルは内訳ごとに描き分けるため(通過するだけのタイルは塗らないため)、ここでは描画しない
            _actionableRangeRdr.DrawRange( TileMapType.ATTACKABLE, ( tileIndex, tileData ) => new (MeshType, bool)[]
            {
                ( MeshType.ATTACKABLE_TARGET_EXIST, !isMovingSkillPreview && Methods.HasAnyFlag(tileData.Flag, TileBitFlag.ATTACKABLE_TARGET_EXIST) && tileData.EstimatedMoveRange < 0 ),
                ( MeshType.ATTACKABLE,              Methods.HasAnyFlag(tileData.Flag, TileBitFlag.ATTACKABLE) && tileData.EstimatedMoveRange < 0 && !( isMovingSkillPreview && targetableMap.ContainsKey( tileIndex ) ) )
            }, style );

            _actionableRangeRdr.DrawRange( TileMapType.TARGETABLE, ( tileIndex, _ ) => new (MeshType, bool)[]
            {
                ( MeshType.ATTACKABLE_TARGET_EXIST, isMovingSkillPreview && _actionableTileData.IsMovingSkillDamageTile( tileIndex ) ),
                ( MeshType.TARGETABLE,              !isMovingSkillPreview || _actionableTileData.MovingSkillLandingTileIndex == tileIndex ),
            }, style );
        }

        public void ReDrawAttackableRange()
        {
            _actionableRangeRdr.ClearTileMeshesAllType();
            DrawAttackableRange();
        }

        /// <summary>
        /// スキルキュー時の QUEUED 範囲を描画し、直線移動スキルの場合は移動経路を示します(ShowMovingSkillPath参照。経路の軌跡のアニメーションは予約中も続けます)。
        /// skillDestinationTileIndex に -1 を渡すと経路の表示はクリアされます（移動なしスキル）。
        /// </summary>
        public void DrawTargetableRangeAsQueued( int skillDestinationTileIndex = -1 )
        {
            _actionableTileData.ClearTileMap( TileMapType.QUEUED );
            _actionableTileData.AddQueuedTile( _owner.BattleParams.TmpParam.CurrentTileIndex );

            foreach( var data in _actionableTileData.GetTileMap( TileMapType.TARGETABLE ) )
            {
                _actionableTileData.AddQueuedTile( data.Key );
            }

            _actionableRangeRdr.DrawRange( TileMapType.QUEUED, _ => new (MeshType, bool)[]
            {
                ( MeshType.QUEUED, true ),
            } );

            ShowMovingSkillPath( _owner.BattleParams.TmpParam.CurrentTileIndex, skillDestinationTileIndex, _skillRangeRules.PathStyle );
        }

        /// <summary>
        /// 直線移動スキル用。出発タイルから目的タイルまでの直線経路を示します。
        /// 地上を移動するスキル(MovePathStyle.GROUND)は、経路上のタイルを出発地点から着地点へ塗り進める軌跡(敵の予兆と同じ表示)で示し(MovingSkillPathPlacer参照)、
        /// 空中を移動するスキル(MovePathStyle.AIR)は、出発地点から着地点までの山なりの軌道を点の軌跡で示します(MovingSkillPathPlacer参照)。
        /// destinationTileIndex が負の場合は表示をクリアします。
        /// </summary>
        public void ShowMovingSkillPath( int departureTileIndex, int destinationTileIndex, MovePathStyle pathStyle )
        {
            if ( destinationTileIndex < 0 || destinationTileIndex == departureTileIndex )
            {
                ClearMoveDirectionArrows();
                return;
            }

            _moveDirectionArrowPlacer.ClearArrows();
            _movingSkillPathPlacer.Place( departureTileIndex, destinationTileIndex, pathStyle );
        }

        /// <summary>
        /// NPC移動用。ProposedMovePath に沿って各タイルに進行方向矢印を配置します。
        /// </summary>
        public void PlaceMoveDirectionArrows( int currentTileIndex, List<WaypointInformation> proposedMovePath )
        {
            if ( proposedMovePath == null || proposedMovePath.Count == 0 )
            {
                _moveDirectionArrowPlacer.ClearArrows();
                return;
            }

            _moveDirectionArrowPlacer.PlaceArrows( BuildPathArrowEntries( currentTileIndex, proposedMovePath, _stageCtrl.GetGridNumsXZ().Item2 ) );
        }

        /// <summary>
        /// 出発タイルと経路から、経路に沿った各タイルの進行方向矢印の配置情報を作成します。
        /// 出発タイル・最終タイル(目的地)には矢印を配置しません。
        /// </summary>
        /// <param name="currentTileIndex">出発タイル</param>
        /// <param name="path">出発タイルを含まない、目的地までの経路</param>
        /// <param name="colNum">グリッドの列数</param>
        public static List<MoveDirectionArrowPlacer.Entry> BuildPathArrowEntries( int currentTileIndex, IReadOnlyList<WaypointInformation> path, int colNum )
        {
            int pathCount = path.Count;
            var entries   = new List<MoveDirectionArrowPlacer.Entry>( pathCount );

            // 移動目的地となる最終タイルには矢印を配置しないため、pathCount - 1 までを走査する
            for ( int i = 0; i < pathCount - 1; ++i )
            {
                int prevTileIndex = ( i == 0 ) ? currentTileIndex : path[i - 1].TileIndex;
                int thisTileIndex = path[i].TileIndex;
                int nextTileIndex = path[i + 1].TileIndex;

                ( int inDx, int inDz )   = IndexDeltaToXZ( thisTileIndex - prevTileIndex, colNum );
                ( int outDx, int outDz ) = IndexDeltaToXZ( nextTileIndex - thisTileIndex, colNum );
                int cross                = inDx * outDz - inDz * outDx;

                // 目的地直前のタイル(次で目的地に到達するタイル)は先端に矢印がある種別、
                // それより前のタイルは胴体の種別を用いる
                bool isTileBeforeDestination = ( i == pathCount - 2 );

                MoveDirectionType dirType;
                Quaternion        rotation = Quaternion.LookRotation( new Vector3( outDx, 0f, outDz ) );

                if ( cross == 0 )
                {
                    dirType = isTileBeforeDestination ? MoveDirectionType.ARROW_STRAIGHT : MoveDirectionType.ARROW_BODY;
                }
                else if ( cross > 0 )
                {
                    dirType = isTileBeforeDestination ? MoveDirectionType.ARROW_TURN_LEFT : MoveDirectionType.ARROW_BODY_TURN_LEFT;
                }
                else
                {
                    dirType = isTileBeforeDestination ? MoveDirectionType.ARROW_TURN_RIGHT : MoveDirectionType.ARROW_BODY_TURN_RIGHT;
                }

                entries.Add( new MoveDirectionArrowPlacer.Entry( thisTileIndex, dirType, rotation ) );
            }

            return entries;
        }

        /// <summary>
        /// このキャラクターの移動方向矢印(移動を伴うスキルの経路の表示(塗りの軌跡・点の軌跡)を含む)をすべて消去します。
        /// </summary>
        public void ClearMoveDirectionArrows()
        {
            _moveDirectionArrowPlacer.ClearArrows();
            _movingSkillPathPlacer.Clear();
        }

        /// <summary>
        /// ターゲット可能範囲(黄色)のみをクリアし、攻撃可能範囲(赤色)のみを再描画します。
        /// DIRECTIONALスキルのキャンセル時など、攻撃範囲を維持したままターゲット表示だけ消したい場合に使います。
        /// </summary>
        public void ClearTargetableAndReDrawAttackableRange()
        {
            _actionableTileData.ClearTargetableTile();
            _actionableTileData.ClearAttackTargetTileIndicies();
            DrawAttackableRange();
        }

        /// <summary>
        /// 移動可能範囲と攻撃可能範囲を描画します
        /// </summary>
        /// <param name="style">タイルメッシュの見せ方(カーソルを合わせているだけの参考表示か、移動操作中の表示か等)</param>
        public void DrawActionableRange( TileMeshStyle style = TileMeshStyle.NORMAL )
        {
            DrawMoveableRange( style );
            DrawAttackableRange( style );
        }

        public bool FindMovePath( int dprtTileIndex, int destTileIndex, int ownerJumpForce, in int[] ownerTileCosts )
        {
            Debug.Assert( null != _actionableTileData, "_actionableTileDataのセットアップが完了しているか確認してください。" );

            return _movePathHandler.FindMovePath( dprtTileIndex, destTileIndex, ownerJumpForce, ownerTileCosts, _actionableTileData.MoveableTileMap );
        }

        public bool FindActuallyMovePath( int departingTileIndex, int destinationTileIndex, int ownerJumpForce, int[] ownerTileCosts, bool isEndPathTrace )
        {
            Debug.Assert( null != _actionableTileData, "_actionableTileDataのセットアップが完了しているか確認してください。" );

            return _movePathHandler.FindActuallyMovePath( departingTileIndex, destinationTileIndex, ownerJumpForce, ownerTileCosts, isEndPathTrace, _actionableTileData );
        }

        public List<CharacterKey> GetAttackTargetCharacterKeys()
        {
            List<CharacterKey> targetKeys = new List<CharacterKey>( _actionableTileData.RefAttackTargetTileIndicies.Count );
            for( int i = 0; i < _actionableTileData.RefAttackTargetTileIndicies.Count; ++i )
            {
                var tileData = _stageCtrl.GetTileDynamicData( _actionableTileData.RefAttackTargetTileIndicies[i] );
                targetKeys.Add( tileData.CharaKey );
            }
            return targetKeys;
        }

        private static ( int dx, int dz ) IndexDeltaToXZ( int delta, int colNum )
        {
            if ( delta ==  colNum ) return ( 0,  1 );
            if ( delta == -colNum ) return ( 0, -1 );
            if ( delta ==  1      ) return ( 1,  0 );
            if ( delta == -1      ) return (-1,  0 );
            return ( 0, 0 );
        }

    }
}
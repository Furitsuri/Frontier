using Frontier.Battle;
using Frontier.Combat;
using Frontier.Entities;
using System;
using System.Collections.Generic;
using UnityEngine;
using Zenject;
using static Constants;
using static UnityEngine.GraphicsBuffer;

namespace Frontier.Stage
{
    /// <summary>
    /// タイル情報を管理します
    /// </summary>
    public class TileDataHandler
    {
        [Inject] private IStageDataProvider _stageDataProvider  = null;
        [Inject] private BattleRoutineController _btlRtnCtrl    = null;
        [Inject] private GroundworkRegistry _groundworkReg      = null;

        // 移動を伴うスキルの着地予定地として予約されているタイルインデックスと、予約したキャラクター(無効なキーの場合は特定しない)。
        // UpdateTileDynamicDatas() の毎フレーム再構築時に、この内容を RESERVED フラグとして反映し直す。
        private readonly Dictionary<int, CharacterKey> _reservedTiles = new Dictionary<int, CharacterKey>();

        private delegate void RegisterAttackableTileCallback( TileDynamicDataOverlay overlay, int l, int m, int n, Func<CHARACTER_TAG, bool> isTargetTag, ActionableTileData map, TileReachabilityPredicate reachability );

        public delegate void AttackableDataPostProcessor( int dprtIdx, int atkRng, int colNum, ActionableTileData actionableTileData );

        /// <summary>
        /// 攻撃範囲を直前のタイルから対象のタイルへ伸ばせるかどうかを判定するスキル固有デリゲート。
        /// 引数: dprtIdx=出発タイル, prevIdx=直前のタイル, tgtIdx=判定するタイル, remainingRange=tgtIdxの時点での残り射程
        /// 戻り値: true=到達可能 / false=到達不可(その方向への範囲の展開を打ち切る)
        /// nullの場合はデフォルト（出発タイルとの高低差が残り射程以下であれば到達可能）が適用されます。
        /// </summary>
        public delegate bool TileReachabilityPredicate( int dprtIdx, int prevIdx, int tgtIdx, int remainingRange );

        /// <summary>
        /// 移動を伴うスキルのゴースト（着地点）タイルインデックスを決定するスキル固有デリゲート。
        /// 着地可能なタイルが存在しない場合は-1を返してください。
        /// nullの場合は DirectionalTargetingRange のデフォルト（最遠の空きタイル）が使用されます。
        /// landingRange: 着地先として選べる最大の距離(現在のレンジ)
        /// </summary>
        public delegate int GhostTileResolver( int tileIndex, ActionableTileData actionableTileData, StageController stageCtrl, CharacterKey selfKey, int landingRange );

        /// <summary>
        /// ゴースト距離より遠いタイルを除外するかどうかをスキル固有に判定するデリゲート。
        /// 引数: candidateIdx=候補タイルインデックス, ghostRange=ゴーストの距離,
        ///       candidateDist=候補タイルの距離, candidateTileData=候補タイルの動的データ
        /// 戻り値: true=保持する / false=除外する
        /// nullの場合はデフォルト（ゴースト距離より遠いタイルをすべて除外）が適用されます。
        /// </summary>
        public delegate bool RangeAdjustmentFilter( int candidateIdx, int ghostRange, int candidateDist, TileDynamicData candidateTileData );

        /// <summary>
        /// 着地先(ゴースト)の決定後、ターゲット可能範囲に残ったタイルを攻撃対象として扱うかどうかをスキル固有に判定するデリゲート。
        /// 引数: candidateIdx=攻撃対象タイルインデックス, ghostRange=ゴーストの距離,
        ///       candidateDist=攻撃対象タイルの距離, candidateTileData=攻撃対象タイルの動的データ
        /// 戻り値: true=攻撃対象として残す / false=攻撃対象から外す(ターゲット可能範囲としては残る)
        /// nullの場合は、ターゲット可能範囲に残った攻撃対象をすべてそのまま残します。
        /// </summary>
        public delegate bool AttackTargetFilter( int candidateIdx, int ghostRange, int candidateDist, TileDynamicData candidateTileData );

        private int[] _directionOffsets;
        private RegisterAttackableTileCallback[] _registerAttackableTileCallbacks;
        // 攻撃可能範囲の登録中に、各タイルから展開し終えた際の残り射程の最大値(展開していないタイルはint.MinValue)。
        // 同じ以上の残り射程で展開し終えたタイルからは、再度展開しても新たに登録されるものが無いため、展開を省略するために用いる。
        // 到達判定が直前のタイルに依存し得るスキル固有の判定を用いる場合は使用しない(null)
        private int[] _completedAttackRanges        = null;
        private int[] _completedAttackRangesBuffer  = null;
        // 攻撃可能範囲の登録中の、最小攻撃レンジ。出発タイルからの距離がこれより近いタイルは登録しない(展開は続ける)
        private int _minAttackRange                 = 1;
        // 範囲の計算で用いる、タイルの動的データの書き換え用の層の使い回し(RentOverlay/ReturnOverlayを参照)
        private readonly Stack<TileDynamicDataOverlay> _overlayPool = new Stack<TileDynamicDataOverlay>();

        #region PUBLIC_METHOD

        [Inject]
        public TileDataHandler()
        {
            _registerAttackableTileCallbacks = new RegisterAttackableTileCallback[( int )RangeShape.NUM]
            {
                RegisterAttackableTilesAllSides,
                RegisterAttackableTilesAllSidesLinearly,
            };
        }

        public void Init()
        {
            _directionOffsets = new int[( int ) Direction.NUM]
            {
                _stageDataProvider.CurrentData.TileColNum,  // Direction.FORWARD
                1,                                          // Direction.RIGHT
                -_stageDataProvider.CurrentData.TileColNum, // Direction.BACK
                -1                                          // Direction.LEFT
            };
        }

        /// <summary>
        /// タイル情報を更新します
        /// </summary>
        public void UpdateTileDynamicDatas()
        {
            ResetTileDynamicDatas();    // 一度全てのタイル情報を元に戻す

            for( int i = 0; i < ( int ) CHARACTER_TAG.NUM; ++i )
            {
                foreach( var chara in _btlRtnCtrl.BtlCharaCdr.GetCharacterEnumerable( ( CHARACTER_TAG ) i ) )
                {
                    var tileIndex       = chara.BattleParams.TmpParam.CurrentTileIndex;
                    var tileData        = _stageDataProvider.CurrentData.GetTileDynamicData( tileIndex );
                    tileData.CharaKey   = new CharacterKey( chara.GetStatusRef.characterTag, chara.GetStatusRef.characterIndex );
                }
            }

            // 予約済みタイルにRESERVEDフラグを立て直す（ResetTileDynamicDatasで消えているため）
            foreach( var reserved in _reservedTiles )
            {
                ApplyReservedFlag( reserved.Key, reserved.Value );
            }
        }

        /// <summary>
        /// 移動を伴うスキルの着地予定地としてタイルを予約し、他キャラクターが留まれないようにします。
        /// </summary>
        /// <param name="tileIndex">予約するタイルインデックス（負の場合は何もしません）</param>
        public void ReserveTile( int tileIndex )
        {
            ReserveTile( tileIndex, CharacterKey.Invalid );
        }

        /// <summary>
        /// 移動を伴うスキルの着地予定地としてタイルを予約し、予約したキャラクター以外が留まれないようにします。
        /// 予約は直ちに(次のUpdateTileDynamicDatasを待たずに)タイル情報へ反映します。
        /// </summary>
        /// <param name="tileIndex">予約するタイルインデックス（負の場合は何もしません）</param>
        /// <param name="ownerKey">予約するキャラクター。このキャラクター自身はタイルに立てます(無効なキーの場合は誰も立てません)</param>
        public void ReserveTile( int tileIndex, CharacterKey ownerKey )
        {
            if( tileIndex < 0 ) { return; }

            _reservedTiles[tileIndex] = ownerKey;
            ApplyReservedFlag( tileIndex, ownerKey );
        }

        /// <summary>
        /// ReserveTileで行ったタイルの予約を解除します。
        /// </summary>
        /// <param name="tileIndex">解除するタイルインデックス（負の場合は何もしません）</param>
        public void ReleaseTile( int tileIndex )
        {
            if( tileIndex < 0 || !_reservedTiles.Remove( tileIndex ) ) { return; }

            // 予約の解除も直ちに反映する
            var stageData = _stageDataProvider.CurrentData;
            if( stageData == null || stageData.GetTileTotalNum() <= tileIndex ) { return; }

            var tileData = stageData.GetTileDynamicData( tileIndex );
            Methods.UnsetBitFlag( ref tileData.Flag, TileBitFlag.RESERVED );
            tileData.ReservedBy = CharacterKey.Invalid;
        }

        /// <summary>
        /// 指定のタイルが着地予約されている場合、予約したキャラクターを取得します
        /// </summary>
        /// <returns>予約されているか否か</returns>
        public bool TryGetReservedTileOwner( int tileIndex, out CharacterKey ownerKey )
        {
            return _reservedTiles.TryGetValue( tileIndex, out ownerKey );
        }

        private void ApplyReservedFlag( int tileIndex, CharacterKey ownerKey )
        {
            var stageData = _stageDataProvider.CurrentData;
            if( stageData == null || stageData.GetTileTotalNum() <= tileIndex ) { return; }

            var tileData = stageData.GetTileDynamicData( tileIndex );
            Methods.SetBitFlag( ref tileData.Flag, TileBitFlag.RESERVED );
            tileData.ReservedBy = ownerKey;
        }

        public void BeginExpandTargetableTilesWithPartOfRange( int baseTileIndex, int expandRange, CHARACTER_TAG ownerTag, ActionableTileData actionableTileData, TargetFaction targetFaction = TargetFaction.OPPONENT )
        {
            // 基データを直接変更しないよう、書き換え用の層を介して処理を行う(登録するタイルのみが複製される)
            var overlay = RentOverlay();
            try
            {
                ExpandTargetableTilesWithPartOfRange( overlay, baseTileIndex, expandRange, BattleLogicBase.GetTargetFactionPredicate( targetFaction, ownerTag ), actionableTileData );
            }
            finally
            {
                ReturnOverlay( overlay );
            }
        }

        /// <summary>
        /// 移動可能なタイルを登録します
        /// </summary>
        /// <param name="overlay">タイルの動的データの書き換え用の層</param>
        /// <param name="dprtIdx"></param>
        /// <param name="mvRng"></param>
        /// <param name="jmp"></param>
        /// <param name="atkRng"></param>
        /// <param name="height"></param>
        /// <param name="tileCosts"></param>
        /// <param name="charaKey"></param>
        /// <param name="actionableTileMap"></param>
        private void BeginRegisterMoveableTiles( TileDynamicDataOverlay overlay, int dprtIdx, int mvRng, int jmp, int atkRng, int minAtkRng, float height, in int[] tileCosts, in CharacterKey charaKey, ref ActionableTileData actionableTileMap )
        {
            Debug.Assert( dprtIdx.IsInHalfOpenRange( 0, overlay.Length ), "Irregular Index." );

            if( mvRng < 0 ) { return; }

            var dprtTileData = overlay.GetWritable( dprtIdx );
            dprtTileData.EstimatedMoveRange = mvRng;
            actionableTileMap.AddMoveableTile( dprtIdx, dprtTileData );
            RegisterMoveableTilesAllSides( overlay, dprtIdx, mvRng, jmp, atkRng, minAtkRng, height, in tileCosts, in charaKey, ref actionableTileMap );
        }

        /// <summary>
        /// タイルへの攻撃可能情報の登録を開始します
        /// </summary>
        /// <param name="overlay">タイルの動的データの書き換え用の層</param>
        /// <param name="dprtIdx"></param>
        /// <param name="atkRng"></param>
        /// <param name="charaTag"></param>
        /// <param name="isClearAttackableInfo"></param>
        /// <param name="actionableTileMap"></param>
        private void BeginRegisterAttackableTiles( TileDynamicDataOverlay overlay, int dprtIdx, int atkRng, RangeShape rangeType, CHARACTER_TAG charaTag, bool isClearAttackableInfo, ref ActionableTileData actionableTileMap, TileReachabilityPredicate reachability = null, TargetFaction targetFaction = TargetFaction.OPPONENT, int minAtkRng = 1 )
        {
            Debug.Assert( dprtIdx.IsInHalfOpenRange( 0, _stageDataProvider.CurrentData.GetTileTotalNum() ), "StageController : Irregular Index." );

            if( isClearAttackableInfo ) { ClearAttackableInformation(); }   // 全てのタイルの攻撃可否情報を初期化

            // 攻撃可否情報を各タイルに登録
            int targetTileIndex = dprtIdx;    // 開始時点では出発タイルと同じ
            // 攻撃対象(スキルの効果の対象)となる勢力の判定
            var isTargetTag     = BattleLogicBase.GetTargetFactionPredicate( targetFaction, charaTag );

            // デフォルトの到達判定は直前のタイルに依存せず、残り射程が多いほど到達しやすい判定であるため、
            // 同じタイルを同じ以上の残り射程で展開し終えていれば、それ以降の展開を省略しても結果は変わらない(RegisterAttackableTilesを参照)
            _completedAttackRanges = ( reachability == null ) ? PrepareCompletedAttackRanges( overlay.Length ) : null;
            _minAttackRange        = minAtkRng;
            try
            {
                _registerAttackableTileCallbacks[( int )rangeType]( overlay, dprtIdx, targetTileIndex, atkRng, isTargetTag, actionableTileMap, reachability ?? IsReachableByDefault );
            }
            finally
            {
                _completedAttackRanges = null;
                _minAttackRange        = 1;
            }
        }

        /// <summary>
        /// タイルの配置不可色を消去します
        /// </summary>
        public void ClearUndeployableColorOfTiles()
        {
            for( int i = 0; i < _stageDataProvider.CurrentData.GetTileTotalNum(); ++i )
            {
                _stageDataProvider.CurrentData.Tiles[i].ClearUndeployableColor();
            }
        }

        /// <summary>
        /// 攻撃可能情報を消去します
        /// </summary>
        public void ClearAttackableInformation()
        {
            UnsetAllTilesBitFlag( TileBitFlag.REACHABLE_ATTACK | TileBitFlag.ATTACKABLE | TileBitFlag.ATTACKABLE_TARGET_EXIST );
        }

        /// <summary>
        /// アクション(移動、攻撃)が可能な範囲を抽出します
        /// 攻撃の範囲を不要にしたい場合は、atkRngの値を0以下に指定してください
        /// </summary>
        /// <param name="dprtIdx"></param>
        /// <param name="mvRng"></param>
        /// <param name="jmp"></param>
        /// <param name="atkRng"></param>
        /// <param name="dprtHeight"></param>
        /// <param name="tileCosts"></param>
        /// <param name="charaKey"></param>
        /// <param name="occupancyOverride">計算上のキャラクター配置の差し替え(移動操作中のキャラクターの移動前の位置を空け、移動先に立たせるなど)。nullの場合は現在の配置のまま計算します</param>
        /// <returns></returns>
        public void ExtractActionableRangeData( int dprtIdx, int mvRng, int jmp, int atkRng, float dprtHeight, in int[] tileCosts, in CharacterKey charaKey, ref ActionableTileData actionableTileMap, TileOccupancyOverride occupancyOverride = null, int minAtkRng = 1 )
        {
            // 基データを直接変更しないよう、書き換え用の層を介して処理を行う(書き換えるタイルのみが複製される)
            var overlay = RentOverlay();
            try
            {
                // 配置の差し替えも書き換え用の層に対して適用するため、基データには影響しない
                occupancyOverride?.ApplyTo( overlay );

                BeginRegisterAttackableTiles( overlay, dprtIdx, atkRng, RangeShape.FROM_MYSELF, charaKey.CharacterTag, false, ref actionableTileMap, minAtkRng: minAtkRng );
                BeginRegisterMoveableTiles( overlay, dprtIdx, mvRng, jmp, atkRng, minAtkRng, dprtHeight, in tileCosts, in charaKey, ref actionableTileMap );
            }
            finally
            {
                ReturnOverlay( overlay );
            }
        }

        /// <summary>
        /// 指定のパラメータに対応する攻撃範囲をactionableTileMapに抽出します
        /// </summary>
        /// <param name="dprtIdx"></param>
        /// <param name="mvRng"></param>
        /// <param name="jmp"></param>
        /// <param name="atkRng"></param>
        /// <param name="dprtHeight"></param>
        /// <param name="tileCosts"></param>
        /// <param name="charaKey"></param>
        /// <returns></returns>
        public void ExtractAttackableData( int dprtIdx, int atkRng, RangeShape rangeType, in CharacterKey charaKey, ref ActionableTileData actionableTileMap, AttackableDataPostProcessor postProcessor = null, TileReachabilityPredicate reachability = null, TargetFaction targetFaction = TargetFaction.OPPONENT, int minAtkRng = 1 )
        {
            // 基データを直接変更しないよう、書き換え用の層を介して処理を行う(書き換えるタイルのみが複製される)
            var overlay = RentOverlay();
            try
            {
                BeginRegisterAttackableTiles( overlay, dprtIdx, atkRng, rangeType, charaKey.CharacterTag, false, ref actionableTileMap, reachability, targetFaction, minAtkRng );
            }
            finally
            {
                ReturnOverlay( overlay );
            }
            postProcessor?.Invoke( dprtIdx, atkRng, _stageDataProvider.CurrentData.TileColNum, actionableTileMap );
        }

        /// <summary>
        /// 指定する条件に合う移動可能タイルを抽出します
        /// </summary>
        /// <param name="actionableTileMap"></param>
        /// <param name="setup"></param>
        /// <param name="condition"></param>
        /// <param name="args"></param>
        public void ExtractMoveableRangeDataFilterByCondition( ref ActionableTileData actionableTileMap, Func<TileDynamicData[]> setup, Func<TileDynamicData, object[], bool> condition, params object[] args )
        {
            // 呼び出し側で設定されたセットアップ
            var moveableTileMap = setup();

            for( int i = 0; i < moveableTileMap.Length; ++i )
            {
                // 条件は呼び出し側で設定
                if( condition( moveableTileMap[i], args ) )
                {
                    actionableTileMap.AddMoveableTile( i, moveableTileMap[i] );
                }
            }
        }

        /// <summary>
        /// 2つのタイル間の、列と行それぞれの差を求めます
        /// </summary>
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
        /// 2つの指定のインデックスが隣り合う座標に存在しているかを判定します
        /// </summary>
        /// <param name="fstIndex">指定インデックスその1</param>
        /// <param name="scdIndex">指定インデックスその2</param>
        /// <returns>隣り合うか否か</returns>
        public bool IsTileNextToEacheOther( int fstIndex, int scdIndex )
        {
            var colNum = _stageDataProvider.CurrentData.TileColNum;

            bool updown = ( Math.Abs( fstIndex - scdIndex ) == colNum );

            int fstQuotient     = fstIndex / colNum;
            int scdQuotient     = scdIndex / colNum;
            var fstRemainder    = fstIndex % colNum;
            var scdRemainder    = scdIndex % colNum;
            bool leftright      = ( fstQuotient == scdQuotient ) && ( Math.Abs( fstRemainder - scdRemainder ) == 1 );

            return updown || leftright;
        }

        /// <summary>
        /// 隣接タイル間の移動コストを計算し、コストとタイル間を移動可能か否かを返します
        /// </summary>
        /// <param name="dprtIndex">基点となるタイルインデックス</param>
        /// <param name="destIndex">移動目標となるタイルインデックス</param>
        /// <param name="jumpForce">ジャンプ力</param>
        /// <param name="ownerTileCosts">移動を行うキャラクターのタイルコスト</param>
        /// <param name="moverTag">移動を行うキャラクターの勢力</param>
        /// <returns>タイル間のコスト及び移動可否</returns>
        public ( int cost, bool passable ) CalcurateTileCost( int dprtIndex, int destIndex, int jumpForce, in int[] ownerTileCosts, CHARACTER_TAG moverTag )
        {
            // 隣接していないタイル間の移動は不可
            if( !IsTileNextToEacheOther( dprtIndex, destIndex ) ) { return ( short.MaxValue, false ); }

            // 侵入不可のタイルへの移動は不可
            if( Methods.HasAnyFlag( _stageDataProvider.CurrentData.GetTileDynamicData( destIndex ).Flag, TileBitFlag.CANNOT_MOVE ) ) { return ( short.MaxValue, false ); }

            // 高低差がジャンプ力を超過している場合は移動不可(ジャンプ力以内であればコストには影響しない)
            if( !IsWithinJumpHeight( dprtIndex, destIndex, jumpForce ) ) { return ( short.MaxValue, false ); }

            // 敵対する防衛線によって進入出来ないタイルは、1ターンでは越えられない大きさのコストとする
            // (通行不可とすると、防衛線で道が塞がれた場合に遠方の目標への経路が失われ、敵が近づくことも止めてしまうため。
            //  移動可能範囲(RegisterMoveableTiles)には含まれないため、実際に進入することはない)
            if( _groundworkReg.IsMoveBlocked( destIndex, moverTag ) ) { return ( GROUNDWORK_BLOCKED_TILE_PATH_COST, true ); }

            return ( CalcurateEnterCost( destIndex, in ownerTileCosts, moverTag ), true );
        }

        /// <summary>
        /// 現在選択しているタイルの動的データを取得します
        /// 攻撃対象選択状態では選択している攻撃対象が存在するタイル情報を取得します
        /// </summary>
        /// /// <returns>タイル間のコスト及び移動可否</returns>
        public ( TileStaticData, TileDynamicData ) GetTileDatas( int index )
        {
            return ( _stageDataProvider.CurrentData.GetTileStaticData( index ), _stageDataProvider.CurrentData.GetTileDynamicData( index ) );
        }

        #endregion PUBLIC_METHOD

        #region PRIVATE_METHOD

        /// <summary>
        /// 指定のタイルへ進入する際の移動コストを計算します。
        /// 移動可能範囲の算出(RegisterMoveableTiles)と経路探索(CalcurateTileCost)で同じコストとなるよう、両者から用いられます
        /// </summary>
        /// <param name="tileIndex">進入するタイルのインデックス</param>
        /// <param name="ownerTileCosts">移動を行うキャラクターのタイルコスト</param>
        /// <param name="moverTag">移動を行うキャラクターの勢力</param>
        /// <returns>進入する際の移動コスト(タイプごとのコスト×移動阻害値+布石による追加コスト)</returns>
        private int CalcurateEnterCost( int tileIndex, in int[] ownerTileCosts, CHARACTER_TAG moverTag )
        {
            var staticData = _stageDataProvider.CurrentData.GetTileStaticData( tileIndex );

            return ownerTileCosts[( int ) staticData.TileType] * staticData.MoveResist + _groundworkReg.GetExtraMoveCost( tileIndex, moverTag );
        }

        private void ExpandTargetableTilesWithPartOfRange( TileDynamicDataOverlay overlay, int tileIndex, int expandRange, Func<CHARACTER_TAG, bool> isTargetTag, ActionableTileData actionableTileData )
        {
            // 範囲外のタイルは考慮しない
            if( tileIndex < 0 || overlay.Length <= tileIndex ) { return; }
            // 指定のタイル情報を取得
            var tileDynamicData = overlay.Peek( tileIndex );
            // 移動不可のグリッドに辿り着いた場合は終了
            if( Methods.HasAnyFlag( tileDynamicData.Flag, TileBitFlag.CANNOT_MOVE ) ) { return; }
            // 既にターゲット可能なグリッドであれば終了
            if( actionableTileData.TargetableTileMap.ContainsKey( tileIndex ) ) { return; }

            // ターゲット可能タイルとして登録(基データを直接変更されないよう、登録するデータは複製とする)
            actionableTileData.AddTargetableTile( tileIndex, overlay.GetWritable( tileIndex ) );

            // 敵対勢力のキャラクターが存在するタイルであれば、攻撃対象タイルとして登録
            if( isTargetTag( tileDynamicData.CharaKey.CharacterTag ) )   // 対象とする勢力(攻撃系のスキルであれば敵対勢力)か
            {
                actionableTileData.AddAttackTargetTileIndex( tileIndex );
            }

            // 次に展開する際の展開範囲が0以下であれば終了
            if( --expandRange <= 0 ) { return; }

            var tileColNum = _stageDataProvider.CurrentData.TileColNum;

            // 現在のタイルから更に四方に展開
            // (左右方向は、列の端から反対側の端(隣の行)へ回り込まないよう、端のタイルからは展開しない)
            if( tileIndex % tileColNum != 0 )
            {
                ExpandTargetableTilesWithPartOfRange( overlay, tileIndex - 1, expandRange, isTargetTag, actionableTileData );        // tileIndexからX軸方向へ-1
            }
            if( ( tileIndex + 1 ) % tileColNum != 0 )
            {
                ExpandTargetableTilesWithPartOfRange( overlay, tileIndex + 1, expandRange, isTargetTag, actionableTileData );        // tileIndexからX軸方向へ+1
            }
            ExpandTargetableTilesWithPartOfRange( overlay, tileIndex - tileColNum, expandRange, isTargetTag, actionableTileData );   // tileIndexからZ軸方向へ-1
            ExpandTargetableTilesWithPartOfRange( overlay, tileIndex + tileColNum, expandRange, isTargetTag, actionableTileData );   // tileIndexからZ軸方向へ+1
        }

        /// <summary>
        /// タイル情報を基の状態に戻します
        /// </summary>
        private void ResetTileDynamicDatas()
        {
            for( int i = 0; i < _stageDataProvider.CurrentData.Tiles.Length; ++i )
            {
                _stageDataProvider.CurrentData.Tiles[i].ApplyBaseTileDynamicData();
            }
        }

        /// <summary>
        /// 全てのタイルにおいて、指定のビットフラグの設定を解除します
        /// </summary>
        private void UnsetAllTilesBitFlag( TileBitFlag value )
        {
            // 全てのグリッドの移動・攻撃可否情報を初期化
            for( int i = 0; i < _stageDataProvider.CurrentData.GetTileTotalNum(); ++i )
            {
                Methods.UnsetBitFlag( ref _stageDataProvider.CurrentData.GetTileDynamicData( i ).Flag, value );
            }
        }

        private void RegisterMoveableTilesAllSides( TileDynamicDataOverlay overlay, int tileIdx, int mvRng, int jmp, int atkRng, int minAtkRng,  float height, in int[] tileCosts, in CharacterKey charaKey, ref ActionableTileData actionableTileMap )
        {
            int colNum = _stageDataProvider.CurrentData.TileColNum;

            // 左端を除外
            if( tileIdx % colNum != 0 )
            {
                RegisterMoveableTiles( overlay, tileIdx - 1, mvRng, jmp, atkRng, minAtkRng, height, in tileCosts, in charaKey, ref actionableTileMap );   // tileIndexからX軸方向へ-1
            }
            // 右端を除外
            if( ( tileIdx + 1 ) % colNum != 0 )
            {
                RegisterMoveableTiles( overlay, tileIdx + 1, mvRng, jmp, atkRng, minAtkRng, height, in tileCosts, in charaKey, ref actionableTileMap );   // tileIndexからX軸方向へ+1
            }
            // Z軸方向への加算と減算はそのまま
            RegisterMoveableTiles( overlay, tileIdx - colNum, mvRng, jmp, atkRng, minAtkRng, height, in tileCosts, in charaKey, ref actionableTileMap );  // tileIndexからZ軸方向へ-1
            RegisterMoveableTiles( overlay, tileIdx + colNum, mvRng, jmp, atkRng, minAtkRng, height, in tileCosts, in charaKey, ref actionableTileMap );  // tileIndexからZ軸方向へ+1
        }

        private void RegisterAttackableTilesAllSides( TileDynamicDataOverlay overlay, int dprtIdx, int tgtTileIdx, int atkRng, Func<CHARACTER_TAG, bool> isTargetTag, ActionableTileData actionableTileMap, TileReachabilityPredicate reachability )
        {
            int colNum = _stageDataProvider.CurrentData.TileColNum;

            // 左端を除外
            if( tgtTileIdx % colNum != 0 )
            {
                RegisterAttackableTiles( overlay, dprtIdx, tgtTileIdx, tgtTileIdx - 1, atkRng, isTargetTag, actionableTileMap, reachability );  // tgtTileIdxからX軸方向へ-1
            }
            // 右端を除外
            if( ( tgtTileIdx + 1 ) % colNum != 0 )
            {
                RegisterAttackableTiles( overlay, dprtIdx, tgtTileIdx, tgtTileIdx + 1, atkRng, isTargetTag, actionableTileMap, reachability );  // tgtTileIdxからX軸方向へ+1
            }
            // Z軸方向への加算と減算はそのまま
            RegisterAttackableTiles( overlay, dprtIdx, tgtTileIdx, tgtTileIdx - colNum, atkRng, isTargetTag, actionableTileMap, reachability ); // tgtTileIdxからZ軸方向へ-1
            RegisterAttackableTiles( overlay, dprtIdx, tgtTileIdx, tgtTileIdx + colNum, atkRng, isTargetTag, actionableTileMap, reachability ); // targetTileIndexからZ軸方向へ+1
        }

        private void RegisterAttackableTilesAllSidesLinearly( TileDynamicDataOverlay overlay, int dprtIdx, int tgtTileIdx, int atkRng, Func<CHARACTER_TAG, bool> isTargetTag, ActionableTileData actionableTileMap, TileReachabilityPredicate reachability )
        {
            int colNum = _stageDataProvider.CurrentData.TileColNum;

            // 左端を除外
            if( tgtTileIdx % colNum != 0 )
            {
                RegisterAttackableTilesLinearly( overlay, dprtIdx, tgtTileIdx, tgtTileIdx - 1, atkRng, Direction.LEFT, isTargetTag, actionableTileMap, reachability );  // tgtTileIdxからX軸方向へ-1
            }
            // 右端を除外
            if( ( tgtTileIdx + 1 ) % colNum != 0 )
            {
                RegisterAttackableTilesLinearly( overlay, dprtIdx, tgtTileIdx, tgtTileIdx + 1, atkRng, Direction.RIGHT, isTargetTag, actionableTileMap, reachability );  // tgtTileIdxからX軸方向へ+1
            }
            // Z軸方向への加算と減算はそのまま
            RegisterAttackableTilesLinearly( overlay, dprtIdx, tgtTileIdx, tgtTileIdx - colNum, atkRng, Direction.BACK, isTargetTag, actionableTileMap, reachability ); // tgtTileIdxからZ軸方向へ-1
            RegisterAttackableTilesLinearly( overlay, dprtIdx, tgtTileIdx, tgtTileIdx + colNum, atkRng, Direction.FORWARD, isTargetTag, actionableTileMap, reachability ); // targetTileIndexからZ軸方向へ+1
        }

        private void RegisterMoveableTiles( TileDynamicDataOverlay overlay, int tileIdx, int mvRng, int jmp, int atkRng, int minAtkRng, float prevHeight, in int[] tileCosts, in CharacterKey charaKey, ref ActionableTileData actionableTileMap )
        {
            // 範囲外のタイルは考慮しない
            if( tileIdx < 0 || overlay.Length <= tileIdx ) { return; }
            // 指定のタイル情報を取得(判定のみのため、まだ書き換え用に複製しない)
            var tileDynamicData = overlay.Peek( tileIdx );
            // 移動不可のグリッドに辿り着いた場合は終了
            if( Methods.HasAnyFlag( tileDynamicData.Flag, TileBitFlag.CANNOT_MOVE ) ) { return; }
            // 既に計算済みのグリッドであれば終了
            if( mvRng <= tileDynamicData.EstimatedMoveRange ) { return; }
            // 自身における敵対勢力キャラクターが存在すれば終了
            if( BattleLogicBase.IsOpponentFaction[Convert.ToInt32( charaKey.CharacterTag )]( tileDynamicData.CharaKey.CharacterTag ) ) { return; }

            // 敵対する防衛線によって進入出来ないタイルであれば終了
            if( _groundworkReg.IsMoveBlocked( tileIdx, charaKey.CharacterTag ) ) { return; }

            // 直前のタイルとの高さの差分を求め、ジャンプ値と比較して移動可能かを判定する(高低差は移動コストには影響しない)
            var staticData  = _stageDataProvider.CurrentData.GetTileStaticData( tileIdx );
            float curHeight = staticData.Height;
            if( !IsWithinJumpHeight( prevHeight, curHeight, jmp ) ) { return; }

            // 現在グリッドの移動抵抗値を更新( 出発グリッドではmoveRangeの値をそのまま適応する )
            int currentMoveRange        = mvRng - CalcurateEnterCost( tileIdx, in tileCosts, charaKey.CharacterTag );
            tileDynamicData             = overlay.GetWritable( tileIdx );
            tileDynamicData.EstimatedMoveRange = currentMoveRange;

            // 負の値であれば終了
            if( currentMoveRange < 0 ) { return; }
            // 0以上(通行可能)である場合は登録
            else { actionableTileMap.AddMoveableTile( tileIdx, tileDynamicData ); }

            // 攻撃範囲についても登録する
            if( ( 0 < atkRng ) && ( !tileDynamicData.CharaKey.IsValid() || tileDynamicData.CharaKey == charaKey ) )
            {
                BeginRegisterAttackableTiles( overlay, tileIdx, atkRng, RangeShape.FROM_MYSELF, charaKey.CharacterTag, false, ref actionableTileMap, minAtkRng: minAtkRng );
            }

            RegisterMoveableTilesAllSides( overlay, tileIdx, currentMoveRange, jmp, atkRng, minAtkRng, curHeight, in tileCosts, in charaKey, ref actionableTileMap );
        }

        private bool RegisterAttackableTile( TileDynamicDataOverlay overlay, int dprtIdx, int prevTileIdx, int tgtTileIdx, ref int atkRng, Func<CHARACTER_TAG, bool> isTargetTag, ActionableTileData actionableTileMap, TileReachabilityPredicate reachability )
        {
            // 範囲外のグリッドは考慮しない
            if( !tgtTileIdx.IsInHalfOpenRange( 0, overlay.Length ) ) { return false; }
            // 移動不可のグリッドには攻撃できない
            if( Methods.HasAnyFlag( overlay.Peek( tgtTileIdx ).Flag, TileBitFlag.CANNOT_MOVE ) ) { return false; }
            // 高低差などにより到達できない場合は攻撃できない(判定内容はスキルによって差し替えられる)
            if( !reachability( dprtIdx, prevTileIdx, tgtTileIdx, atkRng ) ) { return false; }

            // 出発地点でなく、最小攻撃レンジより近くなければ登録
            if( tgtTileIdx != dprtIdx && IsBeyondMinAttackRange( dprtIdx, tgtTileIdx ) )
            {
                var tgtTileData = overlay.GetWritable( tgtTileIdx );
                Methods.SetBitFlag( ref tgtTileData.Flag, TileBitFlag.ATTACKABLE ); // 攻撃可能地点であることをフラグに記述

                // tgtTileに攻撃対象となるキャラクターがいれば、そのこともフラグに記述
                if( isTargetTag( tgtTileData.CharaKey.CharacterTag ) )   // 攻撃対象(スキルの効果の対象)となる勢力か
                {
                    var dprtTileData = overlay.GetWritable( dprtIdx );
                    Methods.SetBitFlag( ref dprtTileData.Flag, TileBitFlag.REACHABLE_ATTACK );  // dprtIdxであれば攻撃対象へ攻撃可能であることを記述
                    Methods.SetBitFlag( ref tgtTileData.Flag, TileBitFlag.ATTACKABLE_TARGET_EXIST );    // tgtTileに攻撃可能な攻撃対象がいることを記述
                }

                actionableTileMap.AddAttackableTile( tgtTileIdx, tgtTileData ); // 登録
            }

            if( --atkRng <= 0 ) { return false; }   // 負の値であれば終了

            return true;
        }

        /// <summary>
        /// 出発タイルからの距離が、最小攻撃レンジ以上かを判定します
        /// </summary>
        private bool IsBeyondMinAttackRange( int dprtIdx, int tgtTileIdx )
        {
            if( _minAttackRange <= 1 ) { return true; }

            var ( colRange, rowRange ) = CalcurateRanges( dprtIdx, tgtTileIdx );
            return _minAttackRange <= colRange + rowRange;
        }

        /// <summary>
        /// 攻撃可能なタイルを登録します
        /// </summary>
        /// <param name="dprtIndex">出発タイルインデックス</param>
        /// <param name="targetTileIndex">対象のグリッドインデックス</param>
        /// <param name="atkRange">攻撃可能範囲値</param>
        /// <param name="isTargetTag">攻撃対象(スキルの効果の対象)となる勢力かを判定する処理</param>
        private void RegisterAttackableTiles( TileDynamicDataOverlay overlay, int dprtIdx, int prevTileIdx, int tgtTileIdx, int atkRng, Func<CHARACTER_TAG, bool> isTargetTag, ActionableTileData actionableTileMap, TileReachabilityPredicate reachability )
        {
            // 同じ以上の残り射程で既に展開し終えたタイルであれば、ここから展開しても新たに登録されるタイル・フラグは無いため終了する
            // (展開中のタイルへ戻ってきた場合は、展開し終えていないため省略しない。これにより登録の順序も変わらない)
            var completedRanges = _completedAttackRanges;
            bool isMemoTarget   = ( completedRanges != null ) && tgtTileIdx.IsInHalfOpenRange( 0, completedRanges.Length );
            if( isMemoTarget && atkRng <= completedRanges[tgtTileIdx] ) { return; }

            int enteredAtkRng = atkRng;
            if( RegisterAttackableTile( overlay, dprtIdx, prevTileIdx, tgtTileIdx, ref atkRng, isTargetTag, actionableTileMap, reachability ) )
            {
                RegisterAttackableTilesAllSides( overlay, dprtIdx, tgtTileIdx, atkRng, isTargetTag, actionableTileMap, reachability );  // 現在のtargetTileIndexの地点から更に四方に展開
            }

            if( isMemoTarget && completedRanges[tgtTileIdx] < enteredAtkRng ) { completedRanges[tgtTileIdx] = enteredAtkRng; }
        }

        /// <summary>
        /// 範囲の計算で用いる、タイルの動的データの書き換え用の層を、現在のステージを基データとして初期化した状態で取得します。
        /// 使い終えたらReturnOverlayで返却してください(計算中に別の計算が呼ばれても、別の層が渡されます)
        /// </summary>
        private TileDynamicDataOverlay RentOverlay()
        {
            var overlay = ( 0 < _overlayPool.Count ) ? _overlayPool.Pop() : new TileDynamicDataOverlay();
            overlay.Reset( _stageDataProvider.CurrentData );

            return overlay;
        }

        /// <summary>
        /// RentOverlayで取得した書き換え用の層を返却します。
        /// 計算結果(ActionableTileData等)に登録された複製は、返却後もそのまま有効です
        /// </summary>
        private void ReturnOverlay( TileDynamicDataOverlay overlay )
        {
            _overlayPool.Push( overlay );
        }

        /// <summary>
        /// 攻撃可能範囲の登録で用いる、各タイルから展開し終えた際の残り射程の記録を初期化して返します
        /// </summary>
        private int[] PrepareCompletedAttackRanges( int tileNum )
        {
            if( _completedAttackRangesBuffer == null || _completedAttackRangesBuffer.Length != tileNum )
            {
                _completedAttackRangesBuffer = new int[tileNum];
            }

            Array.Fill( _completedAttackRangesBuffer, int.MinValue );

            return _completedAttackRangesBuffer;
        }

        private void RegisterAttackableTilesLinearly( TileDynamicDataOverlay overlay, int dprtIdx, int prevTileIdx, int tgtTileIdx, int atkRng, Direction dir, Func<CHARACTER_TAG, bool> isTargetTag, ActionableTileData actionableTileMap, TileReachabilityPredicate reachability )
        {
            if( !RegisterAttackableTile( overlay, dprtIdx, prevTileIdx, tgtTileIdx, ref atkRng, isTargetTag, actionableTileMap, reachability ) ) { return; }

            // 左右方向の展開時のみ、列の左端・右端に達したら終了する
            // ( 前後方向の展開では列位置は無関係であり、範囲外への到達はRegisterAttackableTile内のインデックス範囲チェックでカバーされる )
            if( dir == Direction.LEFT || dir == Direction.RIGHT )
            {
                int colNum = _stageDataProvider.CurrentData.TileColNum;
                if( 0 == tgtTileIdx % colNum || colNum - 1 == tgtTileIdx % colNum ) { return; }
            }

            int nextTileIdx = tgtTileIdx + _directionOffsets[( int ) dir]; // 次のタイルインデックスを設定

            RegisterAttackableTilesLinearly( overlay, dprtIdx, tgtTileIdx, nextTileIdx, atkRng, dir, isTargetTag, actionableTileMap, reachability );  // 現在のtargetTileIndexの地点から更に同方向へ展開
        }

        /// <summary>
        /// 攻撃範囲の到達判定のデフォルトです。出発タイルとの高低差が残り射程以下であれば到達可能とします。
        /// </summary>
        private bool IsReachableByDefault( int dprtIdx, int prevTileIdx, int tgtTileIdx, int remainingRange )
        {
            var dprtTileData    = _stageDataProvider.CurrentData.GetTileStaticData( dprtIdx );
            var targetTileData  = _stageDataProvider.CurrentData.GetTileStaticData( tgtTileIdx );
            int diffHeight      = Convert.ToInt32( Mathf.Ceil( Mathf.Abs( targetTileData.Height - dprtTileData.Height ) ) );
            return diffHeight <= remainingRange;
        }

        /// <summary>
        /// 隣接タイル間を高低差の観点で移動可能かを判定します
        /// </summary>
        /// <param name="dprtIndex">移動元のタイルインデックス</param>
        /// <param name="destIndex">移動先のタイルインデックス</param>
        /// <param name="jumpForce">ジャンプ力</param>
        /// <returns>移動可能であればtrue</returns>
        private bool IsWithinJumpHeight( int dprtIndex, int destIndex, int jumpForce )
        {
            Debug.Assert( IsTileNextToEacheOther( dprtIndex, destIndex ), "" );

            float dprtHeight = _stageDataProvider.CurrentData.GetTile( dprtIndex ).StaticData().Height;
            float destHeight = _stageDataProvider.CurrentData.GetTile( destIndex ).StaticData().Height;

            return IsWithinJumpHeight( dprtHeight, destHeight, jumpForce );
        }

        /// <summary>
        /// 高低差がジャンプ力以内であるかを判定します。上り・下りともに同じ基準で判定します。
        /// 高低差は移動可否にのみ影響し、移動コストには影響しません。
        /// 通常の移動と、移動を伴うスキルの着地判定の双方で用います。
        /// </summary>
        /// <param name="dprtHeight">移動元のタイルの高さ</param>
        /// <param name="destHeight">移動先のタイルの高さ</param>
        /// <param name="jumpForce">ジャンプ力</param>
        /// <returns>移動可能であればtrue</returns>
        public static bool IsWithinJumpHeight( float dprtHeight, float destHeight, int jumpForce )
        {
            return Mathf.Abs( destHeight - dprtHeight ) <= jumpForce;
        }

        #endregion PRIVATE_METHOD
    }
}
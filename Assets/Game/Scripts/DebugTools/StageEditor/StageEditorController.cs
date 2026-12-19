using Frontier.Combat;
using Frontier.Entities;
using Frontier.Registries;
using Frontier.Stage;
using System;
using System.Collections.Generic;
using UnityEngine;
using Zenject;
using static Constants;

#if UNITY_EDITOR

namespace Frontier.DebugTools.StageEditor
{
    /// <summary>
    /// ステージエディターのコントローラー
    /// </summary>
    public class StageEditorController : FocusRoutineBase
    {
        public class StageEditRefParams
        {
            public StageEditMode EditMode   = StageEditMode.EDIT_TILE;      // 編集モード
            public int MaxDeployableUnits   = DEPLOYABLE_UNIT_DEFAULT_NUM;  // 配置可能ユニット数
            public int Row                  = 10;                           // タイルの行数
            public int Col                  = 10;                           // タイルの列数
            public int SelectedType         = 0;                            // 選択中のタイルタイプ
            public float SelectedHeight     = 0;                            // 選択中のタイル高さ

            /// <summary>
            /// 前/次モードへの切替コールバック。StageEditorEditingState が Init 時に設定します。
            /// ColorPickerWindow のような、Game View から OS キーボードフォーカスを奪う EditorWindow から、
            /// 通常の Tool/Info 入力(Game Viewフォーカス依存の旧Input Manager経由)を介さずに
            /// 直接モード切替を呼び出すための経路です。
            /// </summary>
            public Action GoToPreviousMode = null;
            public Action GoToNextMode     = null;

            // --- 敵配置テンプレート ---
            // 戦闘デバッグのキャラクター編集でも同じ項目・編集クラスを使う(EditingCharacterTag で陣営を切り替える)。
            // 名前の Enemy は「EDIT_ENEMY モードで編集するキャラクター」の意味で、味方の編集中は味方の値を表す

            /// <summary>EDIT_ENEMY モードで編集する陣営(ステージエディタでは常に ENEMY)</summary>
            public CHARACTER_TAG EditingCharacterTag = CHARACTER_TAG.ENEMY;

            /// <summary>新規配置で陣営を選べるか(ステージエディタは敵のみを配置するため false)</summary>
            public bool CanSelectCharacterTag = false;

            public int EnemyLevel         = 1;
            public int EnemyMaxHP         = 100;
            public int EnemyAtk           = 10;
            public int EnemyDef           = 5;
            public int EnemyMoveRange     = 4;
            public int EnemyJumpForce     = 2;
            public int EnemyAtkRange      = 1;
            public int EnemySkillGaugeMax   = 100;
            public int EnemySkillGaugeRecovery   = 10;
            public int EnemyPrefab        = 0;
            public int EnemyThinkType     = 0;
            public int EnemyInterceptType    = ( int ) InterceptType.SOLO;  // ThinkType が INTERCEPT の場合のみ有効
            public int EnemyInterceptGroupId = 0;                           // InterceptType が GROUP の場合のみ有効
            public int EnemyInitGridIndex = 0;
            public int EnemyInitDir       = ( int ) Direction.BACK;
            public int EnemySkill1        = ( int ) ActiveSkillID.NONE;
            public int EnemySkill2        = ( int ) ActiveSkillID.NONE;
            public int EnemySkill3        = ( int ) ActiveSkillID.NONE;
            public int EnemySkill4        = ( int ) ActiveSkillID.NONE;
            public int EnemyPassive1      = ( int ) PassiveSkillID.NONE;
            public int EnemyPassive2      = ( int ) PassiveSkillID.NONE;
            public int SelectedEnemyParamIndex = 0;

            /// <summary>
            /// キャラクターを置けないグリッドインデックスかを返します(他の陣営のキャラクター・StageProp の位置等)。
            /// null の場合は同じ陣営のキャラクターとの重なりのみ判定します
            /// </summary>
            public Func<int, bool> IsGridIndexBlocked = null;

            /// <summary>配置済み敵の (グリッドインデックス → _enemyStatusList インデックス) マップ</summary>
            public Dictionary<int, int> GridIndexToEnemyListIndex = new Dictionary<int, int>();

            /// <summary>配置済み・ロード済み敵の (グリッドインデックス → Character) マップ。ビジュアル管理に使用。</summary>
            public Dictionary<int, Character> GridIndexToCharacter = new Dictionary<int, Character>();

            /// <summary>現在編集中の既存敵のグリッドインデックス。EditExisting サブモードでのみ有効。</summary>
            public int EditingEnemyGridIndex = -1;

            /// <summary>グリッドインデックスから敵データを _refParams に読み込むコールバック。Controller が設定します。</summary>
            public Func<int, bool> TryLoadEnemyAtGridIndex = null;

            /// <summary>NewPlacement / EditExisting サブモード中は true。EditParam パネルの表示制御に使用。</summary>
            public bool EnemySubModeActive = false;

            /// <summary>カーソル下に配置済み敵がいる場合 true。EnemyParamList パネルの表示制御に使用。</summary>
            public bool EnemyAtCursor = false;

            // --- StageProp 配置テンプレート ---
            public int StagePropPrefab    = 0;
            public int StagePropSize      = Constants.GRID_SIZE_MIN;
            public int StagePropTileIndex = 0;
            public int StagePropDirection = ( int ) Direction.BACK;
            public int SelectedStagePropParamIndex = 0;

            /// <summary>配置済み StageProp の (グリッドインデックス → StageEditOperations.StageProps のインデックス) マップ</summary>
            public Dictionary<int, int> GridIndexToStagePropListIndex = new Dictionary<int, int>();

            /// <summary>配置済み・ロード済み StageProp の (グリッドインデックス → StageProp) マップ。ビジュアル管理に使用。</summary>
            public Dictionary<int, StageProp> GridIndexToStageProp = new Dictionary<int, StageProp>();

            /// <summary>現在編集中の既存 StageProp のグリッドインデックス。EditExisting サブモードでのみ有効。</summary>
            public int EditingStagePropGridIndex = -1;

            /// <summary>グリッドインデックスから StageProp データを _refParams に読み込むコールバック。Controller が設定します。</summary>
            public Func<int, bool> TryLoadStagePropAtGridIndex = null;

            /// <summary>編集開始時に StageProp の占有タイルをアジャスターから除去するコールバック。Controller が設定します。</summary>
            public Action<int, int> UnregisterStagePropOccupied = null;

            /// <summary>キャンセル時に StageProp の占有タイルをアジャスターへ復元するコールバック。Controller が設定します。</summary>
            public Action<int, int> RestoreStagePropOccupied = null;

            /// <summary>グリッドカーソルのサイズを変更するコールバック。Controller が設定します。</summary>
            public Action<int> SetGridCursorSize = null;

            /// <summary>NewPlacement / EditExisting サブモード中は true。EditParam パネルの表示制御に使用。</summary>
            public bool StagePropSubModeActive = false;

            /// <summary>カーソル下に配置済み StageProp がある場合 true。StagePropParamList パネルの表示制御に使用。</summary>
            public bool StagePropAtCursor = false;

            public static readonly string[] StagePropParamNames =
            {
                "Prefab", "Size", "TileIndex", "Direction"
            };

            public string GetStagePropParamDisplayString( int index )
            {
                return index switch
                {
                    0 => ( ( Frontier.Entities.STAGE_PROPS ) StagePropPrefab ).ToString(),
                    1 => StagePropSize.ToString(),
                    2 => StagePropTileIndex.ToString(),
                    3 => ( ( Direction ) StagePropDirection ).ToString(),
                    _ => "",
                };
            }

            // --- 背景(Skybox)グラデーション編集用(0-255) ---
            public int BgTopR    = Mathf.RoundToInt( StageBackgroundGradientController.DefaultTopColor.r    * 255f );
            public int BgTopG    = Mathf.RoundToInt( StageBackgroundGradientController.DefaultTopColor.g    * 255f );
            public int BgTopB    = Mathf.RoundToInt( StageBackgroundGradientController.DefaultTopColor.b    * 255f );
            public int BgMiddleR = Mathf.RoundToInt( StageBackgroundGradientController.DefaultMiddleColor.r * 255f );
            public int BgMiddleG = Mathf.RoundToInt( StageBackgroundGradientController.DefaultMiddleColor.g * 255f );
            public int BgMiddleB = Mathf.RoundToInt( StageBackgroundGradientController.DefaultMiddleColor.b * 255f );
            public int BgBottomR = Mathf.RoundToInt( StageBackgroundGradientController.DefaultBottomColor.r * 255f );
            public int BgBottomG = Mathf.RoundToInt( StageBackgroundGradientController.DefaultBottomColor.g * 255f );
            public int BgBottomB = Mathf.RoundToInt( StageBackgroundGradientController.DefaultBottomColor.b * 255f );
            public int SelectedBackgroundColorParamIndex = 0;

            public Color BgTopColor    => new Color( BgTopR    / 255f, BgTopG    / 255f, BgTopB    / 255f );
            public Color BgMiddleColor => new Color( BgMiddleR / 255f, BgMiddleG / 255f, BgMiddleB / 255f );
            public Color BgBottomColor => new Color( BgBottomR / 255f, BgBottomG / 255f, BgBottomB / 255f );

            /// <summary>
            /// ステージデータ(またはデフォルト値)から背景色編集用パラメータを同期します。
            /// </summary>
            public void AdaptBackgroundGradient( in Color topColor, in Color middleColor, in Color bottomColor )
            {
                BgTopR    = Mathf.RoundToInt( topColor.r    * 255f );
                BgTopG    = Mathf.RoundToInt( topColor.g    * 255f );
                BgTopB    = Mathf.RoundToInt( topColor.b    * 255f );
                BgMiddleR = Mathf.RoundToInt( middleColor.r * 255f );
                BgMiddleG = Mathf.RoundToInt( middleColor.g * 255f );
                BgMiddleB = Mathf.RoundToInt( middleColor.b * 255f );
                BgBottomR = Mathf.RoundToInt( bottomColor.r * 255f );
                BgBottomG = Mathf.RoundToInt( bottomColor.g * 255f );
                BgBottomB = Mathf.RoundToInt( bottomColor.b * 255f );
            }

            /// <summary>上段/中段/下段の3グループ。背景色編集は色ごとにまとめて行う(R/G/B個別ではない)。</summary>
            public static readonly string[] BackgroundColorParamNames = { "Top", "Middle", "Bottom" };

            /// <summary>指定グループの色を "(R, G, B)" 形式の文字列で返します。</summary>
            public string GetBackgroundColorParamDisplayString( int groupIndex )
            {
                return groupIndex switch
                {
                    0 => $"({BgTopR}, {BgTopG}, {BgTopB})",
                    1 => $"({BgMiddleR}, {BgMiddleG}, {BgMiddleB})",
                    _ => $"({BgBottomR}, {BgBottomG}, {BgBottomB})",
                };
            }

            /// <summary>
            /// 指定グループ(上段/中段/下段)へ、色をまとめて設定します。カラーピッカーでの一括編集用です。
            /// </summary>
            public void SetBackgroundColorGroup( int groupIndex, in Color color )
            {
                int r = Mathf.RoundToInt( color.r * 255f );
                int g = Mathf.RoundToInt( color.g * 255f );
                int b = Mathf.RoundToInt( color.b * 255f );

                switch( groupIndex )
                {
                    case 0: BgTopR    = r; BgTopG    = g; BgTopB    = b; break;
                    case 1: BgMiddleR = r; BgMiddleG = g; BgMiddleB = b; break;
                    case 2: BgBottomR = r; BgBottomG = g; BgBottomB = b; break;
                }
            }

            public static readonly string[] EnemyParamNames =
            {
                "Prefab", "Level", "MaxHP", "Atk", "Def", "MoveRange",
                "JumpForce", "AtkRange", "SkillGaugeMax", "SkillGaugeRecovery",
                "ThinkType", "InterceptType", "InterceptGroupId", "InitGridIndex", "InitDir",
                "Skill1", "Skill2", "Skill3", "Skill4",
                "Passive1", "Passive2"
            };

            /// <summary>
            /// 編集中の陣営のキャラクターのプレハブ一覧を取得します
            /// </summary>
            public GameObject[] GetCharacterPrefabs( PrefabRegistry prefabReg )
            {
                if( prefabReg == null ) { return null; }

                return EditingCharacterTag == CHARACTER_TAG.PLAYER ? prefabReg.PlayerPrefabs : prefabReg.EnemyPrefabs;
            }

            /// <summary>
            /// 新規配置の項目を作成します。
            /// 陣営を選べる場合は、Prefab の項目を味方・敵の順に続けて選べるようにし、選んだプレハブに応じて編集中の陣営も切り替えます
            /// </summary>
            public List<CharacterParamDescriptor> CreateNewCharacterParamDescriptors( PrefabRegistry prefabReg )
            {
                var descriptors = CreateCharacterParamDescriptors( prefabReg );
                if( !CanSelectCharacterTag || prefabReg == null ) { return descriptors; }

                int playerNum   = prefabReg.PlayerPrefabs.Length;
                int prefabIndex = ( int ) EditorEnemyParamTag.PREFAB;

                descriptors[prefabIndex] = new CharacterParamDescriptor(
                    EnemyParamNames[prefabIndex], 0, playerNum + prefabReg.EnemyPrefabs.Length - 1,
                    () => EditingCharacterTag == CHARACTER_TAG.PLAYER ? EnemyPrefab : playerNum + EnemyPrefab,
                    v =>
                    {
                        bool isPlayer       = v < playerNum;
                        EditingCharacterTag = isPlayer ? CHARACTER_TAG.PLAYER : CHARACTER_TAG.ENEMY;
                        EnemyPrefab         = isPlayer ? v : v - playerNum;
                    } );

                return descriptors;
            }

            /// <summary>
            /// 指定のグリッドインデックスへキャラクターを置けるかを返します
            /// </summary>
            /// <param name="gridIndex">置く位置</param>
            /// <param name="ownGridIndex">配置済みのキャラクターを動かす場合は、その元の位置(そこは自身が占めているため置ける)</param>
            public bool CanPlaceCharacterAt( int gridIndex, int ownGridIndex = -1 )
            {
                if( gridIndex == ownGridIndex ) { return true; }
                if( GridIndexToEnemyListIndex.ContainsKey( gridIndex ) ) { return false; }

                return !( IsGridIndexBlocked?.Invoke( gridIndex ) ?? false );
            }

            /// <summary>
            /// キャラクターの各パラメータの編集範囲と参照先を、EnemyParamNames と同じ順で作成します
            /// (新規配置・既存の編集で共有します)
            /// </summary>
            public List<CharacterParamDescriptor> CreateCharacterParamDescriptors( PrefabRegistry prefabReg )
            {
                var prefabs     = GetCharacterPrefabs( prefabReg );
                int maxPrefab   = prefabs != null ? Mathf.Max( 0, prefabs.Length - 1 ) : 0;
                int skillMin    = ( int ) ActiveSkillID.NONE;
                int skillMax    = ( int ) ActiveSkillID.NUM - 1;
                int passiveMin  = ( int ) PassiveSkillID.NONE;
                int passiveMax  = ( int ) PassiveSkillID.NUM - 1;

                return new List<CharacterParamDescriptor>
                {
                    new CharacterParamDescriptor( "Prefab",             0, maxPrefab,   () => EnemyPrefab,              v => EnemyPrefab              = v ),
                    new CharacterParamDescriptor( "Level",              1, 99,          () => EnemyLevel,               v => EnemyLevel               = v ),
                    new CharacterParamDescriptor( "MaxHP",              1, 9999,        () => EnemyMaxHP,               v => EnemyMaxHP               = v ),
                    new CharacterParamDescriptor( "Atk",                0, 999,         () => EnemyAtk,                 v => EnemyAtk                 = v ),
                    new CharacterParamDescriptor( "Def",                0, 999,         () => EnemyDef,                 v => EnemyDef                 = v ),
                    new CharacterParamDescriptor( "MoveRange",          1, 10,          () => EnemyMoveRange,           v => EnemyMoveRange           = v ),
                    new CharacterParamDescriptor( "JumpForce",          0, 10,          () => EnemyJumpForce,           v => EnemyJumpForce           = v ),
                    new CharacterParamDescriptor( "AtkRange",           1, 10,          () => EnemyAtkRange,            v => EnemyAtkRange            = v ),
                    new CharacterParamDescriptor( "SkillGaugeMax",      1, 9999,        () => EnemySkillGaugeMax,       v => EnemySkillGaugeMax       = v ),
                    new CharacterParamDescriptor( "SkillGaugeRecovery", 0, 999,         () => EnemySkillGaugeRecovery,  v => EnemySkillGaugeRecovery  = v ),
                    new CharacterParamDescriptor( "ThinkType",          0, ( int ) ThinkingType.NUM - 1,  () => EnemyThinkType,  v => EnemyThinkType  = v ),
                    // InterceptType / InterceptGroupId は ThinkType が INTERCEPT の場合のみ有効(無効な間は PREV/NEXT で読み飛ばされる)
                    new CharacterParamDescriptor( "InterceptType",      0, ( int ) InterceptType.NUM - 1, () => EnemyInterceptType, v => EnemyInterceptType = v ),
                    new CharacterParamDescriptor( "InterceptGroupId",   0, 99,          () => EnemyInterceptGroupId,    v => EnemyInterceptGroupId    = v ),
                    // InitGridIndex はカーソル位置から自動設定されるため読み取り専用(Sub3/Sub4 は無効)
                    new CharacterParamDescriptor( "InitGridIndex",      int.MaxValue, int.MinValue, () => EnemyInitGridIndex, v => { } ),
                    new CharacterParamDescriptor( "InitDir",            0, 3,           () => EnemyInitDir,             v => EnemyInitDir             = v ),
                    new CharacterParamDescriptor( "Skill1",             skillMin, skillMax, () => EnemySkill1,          v => EnemySkill1              = v ),
                    new CharacterParamDescriptor( "Skill2",             skillMin, skillMax, () => EnemySkill2,          v => EnemySkill2              = v ),
                    new CharacterParamDescriptor( "Skill3",             skillMin, skillMax, () => EnemySkill3,          v => EnemySkill3              = v ),
                    new CharacterParamDescriptor( "Skill4",             skillMin, skillMax, () => EnemySkill4,          v => EnemySkill4              = v ),
                    new CharacterParamDescriptor( "Passive1",           passiveMin, passiveMax, () => EnemyPassive1,    v => EnemyPassive1            = v ),
                    new CharacterParamDescriptor( "Passive2",           passiveMin, passiveMax, () => EnemyPassive2,    v => EnemyPassive2            = v ),
                };
            }

            public int GetEnemyParamValue( int index )
            {
                return index switch
                {
                    ( int ) EditorEnemyParamTag.PREFAB         => EnemyPrefab,
                    ( int ) EditorEnemyParamTag.LEVEL          => EnemyLevel,
                    ( int ) EditorEnemyParamTag.MAX_HP         => EnemyMaxHP,
                    ( int ) EditorEnemyParamTag.ATK            => EnemyAtk,
                    ( int ) EditorEnemyParamTag.DEF            => EnemyDef,
                    ( int ) EditorEnemyParamTag.MOVE_RANGE     => EnemyMoveRange,
                    ( int ) EditorEnemyParamTag.JUMP_FORCE     => EnemyJumpForce,
                    ( int ) EditorEnemyParamTag.ATK_RANGE      => EnemyAtkRange,
                    ( int ) EditorEnemyParamTag.SKILL_GAUGE_MAX  => EnemySkillGaugeMax,
                    ( int ) EditorEnemyParamTag.SKILL_GAUGE_RECOVERY   => EnemySkillGaugeRecovery,
                    ( int ) EditorEnemyParamTag.THINK_TYPE     => EnemyThinkType,
                    ( int ) EditorEnemyParamTag.INTERCEPT_TYPE => EnemyInterceptType,
                    ( int ) EditorEnemyParamTag.INTERCEPT_GROUP_ID => EnemyInterceptGroupId,
                    ( int ) EditorEnemyParamTag.INIT_GRID_INDEX => EnemyInitGridIndex,
                    ( int ) EditorEnemyParamTag.INIT_DIR       => EnemyInitDir,
                    ( int ) EditorEnemyParamTag.SKILL_1        => EnemySkill1,
                    ( int ) EditorEnemyParamTag.SKILL_2        => EnemySkill2,
                    ( int ) EditorEnemyParamTag.SKILL_3        => EnemySkill3,
                    ( int ) EditorEnemyParamTag.SKILL_4        => EnemySkill4,
                    ( int ) EditorEnemyParamTag.PASSIVE_1      => EnemyPassive1,
                    ( int ) EditorEnemyParamTag.PASSIVE_2      => EnemyPassive2,
                    _                                          => 0,
                };
            }

            /// <summary>
            /// パラメータの表示用文字列を返します。
            /// Prefab は ENEMIES の enum 名、InitDir は Direction の enum 名、Skill1~4 は ActiveSkillID の enum 名で返します。
            /// 現在の設定では無効なパラメータ(IsEnemyParamEnabled 参照)は "-" を返します。
            /// </summary>
            public string GetEnemyParamDisplayString( int index )
            {
                if ( !IsEnemyParamEnabled( index ) ) return "-";
                if ( index == ( int ) EditorEnemyParamTag.INTERCEPT_TYPE ) return ( ( InterceptType ) EnemyInterceptType ).ToString();
                if ( index == ( int ) EditorEnemyParamTag.PREFAB      ) return EditingCharacterTag == CHARACTER_TAG.ENEMY ? ( ( ENEMIES ) EnemyPrefab ).ToString() : $"ALLY_{EnemyPrefab}";
                if ( index == ( int ) EditorEnemyParamTag.THINK_TYPE  ) return ( ( ThinkingType ) EnemyThinkType ).ToString();
                if ( index == ( int ) EditorEnemyParamTag.INIT_DIR    ) return ( ( Direction ) EnemyInitDir ).ToString();
                if ( index == ( int ) EditorEnemyParamTag.SKILL_1  ) return ( ( ActiveSkillID ) EnemySkill1 ).ToString();
                if ( index == ( int ) EditorEnemyParamTag.SKILL_2  ) return ( ( ActiveSkillID ) EnemySkill2 ).ToString();
                if ( index == ( int ) EditorEnemyParamTag.SKILL_3  ) return ( ( ActiveSkillID ) EnemySkill3 ).ToString();
                if ( index == ( int ) EditorEnemyParamTag.SKILL_4  ) return ( ( ActiveSkillID ) EnemySkill4 ).ToString();
                if ( index == ( int ) EditorEnemyParamTag.PASSIVE_1 ) return ( ( PassiveSkillID ) EnemyPassive1 ).ToString();
                if ( index == ( int ) EditorEnemyParamTag.PASSIVE_2 ) return ( ( PassiveSkillID ) EnemyPassive2 ).ToString();
                return GetEnemyParamValue( index ).ToString();
            }

            /// <summary>
            /// 指定のパラメータを、編集中の陣営で扱うか(一覧に表示するか)を返します。
            /// 思考タイプ・迎撃の設定は敵の AI のための項目のため、味方では扱いません
            /// </summary>
            public bool IsEnemyParamShown( int index )
            {
                if ( EditingCharacterTag == CHARACTER_TAG.ENEMY ) return true;

                return index != ( int ) EditorEnemyParamTag.THINK_TYPE
                    && index != ( int ) EditorEnemyParamTag.INTERCEPT_TYPE
                    && index != ( int ) EditorEnemyParamTag.INTERCEPT_GROUP_ID;
            }

            /// <summary>
            /// 指定のパラメータが、現在の設定において有効(編集対象となる)かを返します。
            /// InterceptType は ThinkType が INTERCEPT の場合のみ、
            /// InterceptGroupId は更に InterceptType が GROUP の場合のみ有効です。
            /// </summary>
            public bool IsEnemyParamEnabled( int index )
            {
                if ( !IsEnemyParamShown( index ) ) return false;

                bool isIntercept = ( EnemyThinkType == ( int ) ThinkingType.INTERCEPT );

                if ( index == ( int ) EditorEnemyParamTag.INTERCEPT_TYPE )     return isIntercept;
                if ( index == ( int ) EditorEnemyParamTag.INTERCEPT_GROUP_ID ) return isIntercept && EnemyInterceptType == ( int ) InterceptType.GROUP;
                return true;
            }

            /// <summary>
            /// 指定のパラメータから direction(-1:前 / +1:次) の方向にある、最も近い有効なパラメータのインデックスを返します。
            /// 無効なパラメータは読み飛ばします。該当するものが無い場合は index をそのまま返します。
            /// </summary>
            public int FindEnabledEnemyParamIndex( int index, int direction )
            {
                for ( int i = index + direction; 0 <= i && i < ( int ) EditorEnemyParamTag.NUM; i += direction )
                {
                    if ( IsEnemyParamEnabled( i ) ) return i;
                }

                return index;
            }

            /// <summary>
            /// ステージデータの内容を適応させます
            /// </summary>
            /// <param name="stageData">参照するステージデータ</param>
            public void AdaptStageData( StageData stageData )
            {
                Row = stageData.TileRowNum;
                Col = stageData.TileColNum;
            }

            public void SetDeployableUnitsNum( int deployableUnitsNum )
            {
                MaxDeployableUnits = Math.Clamp( deployableUnitsNum, DEPLOYABLE_UNIT_MIN_NUM, DEPLOYABLE_UNIT_MAX_NUM );
            }
        }

        [Header("Prefabs")]
        [SerializeField]
        public GameObject[] tilePrefabs;
        [SerializeField]
        public GameObject cursorPrefab;
        [SerializeField]
        public GameObject stageFileLoaderPrefab;

        [Inject] private IUiSystem _uiSystem                    = null;
        [Inject] private IStageDataProvider _stageDataProvider  = null;
        [Inject] private InputFacade _inputFcd                  = null;
        [Inject] private HierarchyBuilderBase _hierarchyBld     = null;
        [Inject] private PrefabRegistry _prefabReg              = null;

        private BattleCameraController _btlCamCtrl          = null;
        private StageEditorHandler _stageEditorHandler      = null;
        private StageEditorUI _stageEditorView              = null;
        private StageFileLoader _stageFileLoader            = null;
        private GridCursorController _gridCursorCtrl        = null;
        private GridCursorSizeAdjuster _sizeAdjuster        = null;
        private StageEditRefParams _refParams               = null;
        private Holder<string> _editFileName                = null;
        private InputGuidePresenter _inputGuideView         = null;
        private StageBackgroundGradientController _bgGradientCtrl = null;
        private StageEditMode _editMode                     = StageEditMode.EDIT_TILE;

        // 地形・StageProp・背景色の編集処理(戦闘デバッグのステージ編集と共有)
        private StageEditOperations _editOps = null;

        // 敵の配置・編集・削除の処理(戦闘デバッグのキャラクター編集と共有)
        private StageEditCharacterOperations _charOps = null;

        public Holder<string> EditFileName => _editFileName;

        /// <summary>
        /// 初期化します
        /// </summary>
        public override void Init()
        {
            LazyInject.GetOrCreate( ref _stageEditorView, () => _uiSystem.DebugUi.StageEditorView );
            LazyInject.GetOrCreate( ref _stageEditorHandler, () => _hierarchyBld.InstantiateWithDiContainer<StageEditorHandler>( false ) );
            LazyInject.GetOrCreate( ref _stageFileLoader, () => _hierarchyBld.CreateComponentAndOrganizeWithDiContainer<StageFileLoader>( stageFileLoaderPrefab, true, false, "StageFileLoader" ) );
            LazyInject.GetOrCreate( ref _refParams, () => _hierarchyBld.InstantiateWithDiContainer<StageEditRefParams>( true ) );
            LazyInject.GetOrCreate( ref _editFileName, () => new Holder<string>( "NewStage" ) );
            LazyInject.GetOrCreate( ref _btlCamCtrl, () => _hierarchyBld.CreateComponentAndOrganizeWithDiContainer<BattleCameraController>( _prefabReg.BattleCameraPrefab, true, true, typeof( BattleCameraController ).Name ) );
            LazyInject.GetOrCreate( ref _gridCursorCtrl, () => _hierarchyBld.InstantiateWithDiContainer<GridCursorController>( true ) );
            LazyInject.GetOrCreate( ref _sizeAdjuster,  () => _hierarchyBld.InstantiateWithDiContainer<GridCursorSizeAdjuster>( false ) );
            LazyInject.GetOrCreate( ref _bgGradientCtrl, () => _hierarchyBld.InstantiateWithDiContainer<StageBackgroundGradientController>( false ) );

            LazyInject.GetOrCreate( ref _inputGuideView, () => _hierarchyBld.InstantiateWithDiContainer<InputGuidePresenter>( false ) );
            LazyInject.GetOrCreate( ref _editOps, () => _hierarchyBld.InstantiateWithDiContainer<StageEditOperations>( false ) );
            LazyInject.GetOrCreate( ref _charOps, () => _hierarchyBld.InstantiateWithDiContainer<StageEditCharacterOperations>( false ) );

            _btlCamCtrl.Setup( false );
            _bgGradientCtrl.Setup();
            // InputFacade はシーンを跨いで永続化されるシングルトン。入力ガイドUIはこのシーンの IUiSystem に紐づくため渡し直す
            _inputFcd.Setup( _inputGuideView );
            _inputFcd.Init();           // 入力ファサードの初期化
            TileMaterialLibrary.Init(); // タイルマテリアルの初期化

            _editOps.Setup( tilePrefabs, _refParams, _gridCursorCtrl, _sizeAdjuster, _bgGradientCtrl );
            _charOps.Setup( _refParams, _sizeAdjuster );
            // StageProp の上には敵を置けないようにする(StageProp 側もキャラクターの上には置けない)
            _refParams.IsGridIndexBlocked = _sizeAdjuster.IsStagePropOccupied;

            _stageDataProvider.CurrentData = CreateDefaultStage();         // プロバイダーに登録
            _refParams.AdaptStageData( _stageDataProvider.CurrentData );    // 作成したステージデータの内容を参照パラメータに適応
            _editOps.ApplyStageBackground();
            _editOps.ApplyDeployableColoring();                            // 初期モード(EDIT_TILE)では配置可否グレーを表示しない

            _gridCursorCtrl.Init( 0 );
            _stageEditorView.Init( EditFileName );
            _stageFileLoader.Init( tilePrefabs );

            var editCallbacks               = _editOps.CreateCallbacks();
            editCallbacks.ToggleDeployable  = ToggleDeployable;
            _charOps.FillCallbacks( editCallbacks );

            // 列数・行数を変えた際は、敵も同じ位置へ置き直す
            var resizeTileGrid              = editCallbacks.ResizeTileGrid;
            editCallbacks.ResizeTileGrid    = context =>
            {
                int oldCol = _stageDataProvider.CurrentData.TileColNum;
                resizeTileGrid( context );
                _charOps.RemapToResizedGrid( oldCol, _stageDataProvider.CurrentData.TileColNum, _stageDataProvider.CurrentData.TileRowNum );
            };
            _stageEditorHandler.Init( _stageEditorView, editCallbacks, _editMode, OnEditModeChanged, SaveStage, LoadStage );
            _stageEditorHandler.Enter();

            // StageEditor では独自のオービットカメラ（StageEditorEditingState）でカメラを制御するため、
            // BattleCameraController は無効化して制御の競合を防ぐ（Camera 自体はプレハブが提供し続ける）。
            _btlCamCtrl.enabled = false;
        }

        public override void UpdateRoutine()
        {
            _stageEditorHandler.Update();

            UpdateTileVisual( _gridCursorCtrl.GetGridCursorX(), _gridCursorCtrl.GetGridCursorY() );
            _stageEditorView.UpdateModeText( _editMode, _refParams );
        }

        public override void LateUpdateRoutine()
        {
            _stageEditorHandler.LateUpdate();
        }

        /// <summary>
        /// 指定された位置のタイルの配置可能状態を切り替えます
        /// </summary>
        private void ToggleDeployable( EditActionContext context )
        {
            var data = _stageDataProvider.CurrentData;

            // 配置可能ユニット数の更新
            if( 0 < context.ExtraIntValues.Count )
            {
                data.SetMaxDeployableUnits( context.ExtraIntValues[0] );
            }

            if( context.X < 0 || context.Y < 0 ) { return; }   // タイルの位置が不正な場合は処理しない

            data.GetTile( context.X, context.Y ).StaticData().IsDeployable = !data.GetTile( context.X, context.Y ).StaticData().IsDeployable;
            data.GetTile( context.X, context.Y ).ApplyDeployableColor();
        }

        private void UpdateTileVisual(int x, int y)
        {
            // 選択中タイルの見た目の強調表示など
        }

        /// <summary>
        /// ステージを作成します
        /// </summary>
        private StageData CreateDefaultStage()
        {
            StageData stageData = _hierarchyBld.InstantiateWithDiContainer<StageData>( false );
            NullCheck.AssertNotNull( stageData, nameof(stageData) );
            stageData.Init( _refParams.MaxDeployableUnits, _refParams.Row, _refParams.Col );
            stageData.CreateDefaultTiles( tilePrefabs );
            stageData.SetBackgroundGradient( _refParams.BgTopColor, _refParams.BgMiddleColor, _refParams.BgBottomColor );

            return stageData;
        }

        /// <summary>
        /// エディットモードが切り替わった際に、表示とタイルの色味を切り替えます
        /// </summary>
        private void OnEditModeChanged( StageEditMode mode )
        {
            _editMode = mode;

            _stageEditorView.SwitchEditParamView( _editMode );   // モードに応じたパラメータを表示

            // 配置可否のグレー表示はキャラクターの配置可能タイルを編集するモードのときだけにする
            _editOps.ShowsDeployableColor = _editMode == StageEditMode.EDIT_CHARACTER_DEPLOYMENT_TILE;
            _editOps.ApplyDeployableColoring();
        }

        /// <summary>
        /// 現在のステージデータを保存します
        /// </summary>
        /// <param name="fileName"></param>
        /// <returns></returns>
        private bool SaveStage( string fileName )
        {
            if( !StageDataSerializer.Save( _stageDataProvider.CurrentData, fileName ) )
            {
                return false;
            }

            // 敵キャラクターデータを保存
            if( !EnemyDataSerializer.Save( new List<Frontier.Loaders.BattleFileLoader.CharacterDeployData>( _charOps.Characters ), fileName ) )
            {
                return false;
            }

            // StageProp データを保存
            if( !StagePropDataSerializer.Save( new List<StagePropDataSerializer.StagePropStatusData>( _editOps.StageProps ), fileName ) )
            {
                return false;
            }

            return true;
        }

        /// <summary>
        /// ステージを読み込みます
        /// </summary>
        /// <param name="fileName">読み込むステージのファイル名</param>
        /// <returns>読込の成否</returns>
        private bool LoadStage( string fileName )
        {
            if( !_stageFileLoader.Load( fileName ) )
            {
                return false;
            }

            _refParams.AdaptStageData( _stageDataProvider.CurrentData );    // ロード後に列・行数を同期
            _gridCursorCtrl.Init( 0 );  // グリッドカーソルの位置をタイル番号0の地点に合わせる
            _editOps.ApplyDeployableColoring(); // ロードしたタイルへ現在モードの色味を反映
            _editOps.ApplyStageBackground();    // 背景色を同期(未対応の古いステージデータの場合は既定配色にフォールバック)

            // 敵キャラクターデータをロード
            var loadedEnemies = EnemyDataSerializer.Load( fileName );
            if ( loadedEnemies != null )
            {
                _charOps.SetCharacters( loadedEnemies );
            }

            // StageProp データをロード
            var loadedProps = StagePropDataSerializer.Load( fileName );
            if ( loadedProps != null )
            {
                // StageFileLoader が生成したモデルを破棄してエディタ管理モデルと重複しないようにする
                _stageFileLoader.DestroySpawnedStagePropVisuals();
                _editOps.SetStageProps( loadedProps );
            }

            return true;
        }
    }
} // namespace Frontier.DebugTools.StageEditor

#endif // UNITY_EDITOR
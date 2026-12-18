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
            public int SelectedEnemyParamIndex = 0;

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
                "Skill1", "Skill2", "Skill3", "Skill4"
            };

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
                if ( index == ( int ) EditorEnemyParamTag.PREFAB      ) return ( ( ENEMIES ) EnemyPrefab ).ToString();
                if ( index == ( int ) EditorEnemyParamTag.THINK_TYPE  ) return ( ( ThinkingType ) EnemyThinkType ).ToString();
                if ( index == ( int ) EditorEnemyParamTag.INIT_DIR    ) return ( ( Direction ) EnemyInitDir ).ToString();
                if ( index == ( int ) EditorEnemyParamTag.SKILL_1  ) return ( ( ActiveSkillID ) EnemySkill1 ).ToString();
                if ( index == ( int ) EditorEnemyParamTag.SKILL_2  ) return ( ( ActiveSkillID ) EnemySkill2 ).ToString();
                if ( index == ( int ) EditorEnemyParamTag.SKILL_3  ) return ( ( ActiveSkillID ) EnemySkill3 ).ToString();
                if ( index == ( int ) EditorEnemyParamTag.SKILL_4  ) return ( ( ActiveSkillID ) EnemySkill4 ).ToString();
                return GetEnemyParamValue( index ).ToString();
            }

            /// <summary>
            /// 指定のパラメータが、現在の設定において有効(編集対象となる)かを返します。
            /// InterceptType は ThinkType が INTERCEPT の場合のみ、
            /// InterceptGroupId は更に InterceptType が GROUP の場合のみ有効です。
            /// </summary>
            public bool IsEnemyParamEnabled( int index )
            {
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
        [Inject] private CharacterFactory _characterFactory     = null;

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

        // 登録済み敵ステータスデータ一覧
        private List<Frontier.Loaders.BattleFileLoader.CharacterDeployData> _enemyStatusList
            = new List<Frontier.Loaders.BattleFileLoader.CharacterDeployData>();

        // ロード時に生成した敵ビジュアル一覧（エディター終了・再ロード時に破棄）
        private List<Character> _loadedEnemyVisuals = new List<Character>();

        // 地形・StageProp・背景色の編集処理(戦闘デバッグのステージ編集と共有)
        private StageEditOperations _editOps = null;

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

            _btlCamCtrl.Setup( false );
            _bgGradientCtrl.Setup();
            // InputFacade はシーンを跨いで永続化されるシングルトン。入力ガイドUIはこのシーンの IUiSystem に紐づくため渡し直す
            _inputFcd.Setup( _inputGuideView );
            _inputFcd.Init();           // 入力ファサードの初期化
            TileMaterialLibrary.Init(); // タイルマテリアルの初期化

            _editOps.Setup( tilePrefabs, _refParams, _gridCursorCtrl, _sizeAdjuster, _bgGradientCtrl );

            _stageDataProvider.CurrentData = CreateDefaultStage();         // プロバイダーに登録
            _refParams.AdaptStageData( _stageDataProvider.CurrentData );    // 作成したステージデータの内容を参照パラメータに適応
            _editOps.ApplyStageBackground();
            _editOps.ApplyDeployableColoring();                            // 初期モード(EDIT_TILE)では配置可否グレーを表示しない

            _gridCursorCtrl.Init( 0 );
            _stageEditorView.Init( EditFileName );
            _stageFileLoader.Init( tilePrefabs );

            _refParams.TryLoadEnemyAtGridIndex        = TryLoadEnemyAtGridIndex;

            var editCallbacks               = _editOps.CreateCallbacks();
            editCallbacks.ToggleDeployable  = ToggleDeployable;
            editCallbacks.PlaceEnemy        = PlaceEnemy;
            editCallbacks.EditEnemy         = EditEnemy;
            editCallbacks.DeleteEnemy       = DeleteEnemy;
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

        /// <summary>
        /// 敵ステータスデータをテンプレートから生成してリストに登録します
        /// </summary>
        private void PlaceEnemy( EditActionContext context )
        {
            var status = new Frontier.Entities.Status();
            status.Setup();
            status.characterTag        = Frontier.Entities.CHARACTER_TAG.ENEMY;
            status.characterIndex      = _enemyStatusList.Count;
            status.Level                = _refParams.EnemyLevel;
            status.CurHP                = status.MaxHP = _refParams.EnemyMaxHP;
            status.Atk                  = _refParams.EnemyAtk;
            status.Def                  = _refParams.EnemyDef;
            status.moveRange            = _refParams.EnemyMoveRange;
            status.jumpForce            = _refParams.EnemyJumpForce;
            status.attackRange          = _refParams.EnemyAtkRange;
            status.CurSkillGauge       = status.maxSkillGauge = Math.Min( _refParams.EnemySkillGaugeMax, Constants.SKILL_GAUGE_MAX );
            status.recoverySkillGauge  = _refParams.EnemySkillGaugeRecovery;
            status.PrefabIndex          = _refParams.EnemyPrefab;
            status.EquipSkills          = new ActiveSkillID[] { ( ActiveSkillID ) _refParams.EnemySkill1, ( ActiveSkillID ) _refParams.EnemySkill2, ( ActiveSkillID ) _refParams.EnemySkill3, ( ActiveSkillID ) _refParams.EnemySkill4 };

            var data = new Frontier.Loaders.BattleFileLoader.CharacterDeployData
            {
                status        = status,
                ThinkType     = _refParams.EnemyThinkType,
                InterceptType    = _refParams.EnemyInterceptType,
                InterceptGroupId = _refParams.EnemyInterceptGroupId,
                InitGridIndex = _refParams.EnemyInitGridIndex,
                InitDir       = _refParams.EnemyInitDir,
            };

            _enemyStatusList.Add( data );
            _refParams.GridIndexToEnemyListIndex[data.InitGridIndex] = data.status.characterIndex;
            _sizeAdjuster.RegisterCharacterOccupied( data.InitGridIndex, Constants.GRID_SIZE_MIN );
            Debug.Log( $"[StageEditor] 敵を登録しました (Index={data.status.characterIndex} Prefab={data.status.PrefabIndex} Level={data.status.Level})" );
        }

        /// <summary>
        /// 配置済み敵のステータスデータを現在の _refParams 値で更新します。
        /// context.ExtraIntValues[0] に対象敵のグリッドインデックスが格納されていることを前提とします。
        /// </summary>
        private void EditEnemy( EditActionContext context )
        {
            if ( context.ExtraIntValues.Count == 0 ) return;

            int oldGridIndex = context.ExtraIntValues[0];
            int newGridIndex = context.ExtraIntValues.Count >= 2 ? context.ExtraIntValues[1] : oldGridIndex;

            if ( !_refParams.GridIndexToEnemyListIndex.TryGetValue( oldGridIndex, out int listIndex ) ) return;

            _sizeAdjuster.UnregisterCharacterOccupied( oldGridIndex, Constants.GRID_SIZE_MIN );

            // グリッドインデックスが変わった場合は辞書キーを更新
            if ( newGridIndex != oldGridIndex )
            {
                _refParams.GridIndexToEnemyListIndex.Remove( oldGridIndex );
                _refParams.GridIndexToEnemyListIndex[newGridIndex] = listIndex;
            }

            _sizeAdjuster.RegisterCharacterOccupied( newGridIndex, Constants.GRID_SIZE_MIN );

            var data = _enemyStatusList[listIndex];
            data.status.Level               = _refParams.EnemyLevel;
            data.status.CurHP               = data.status.MaxHP = _refParams.EnemyMaxHP;
            data.status.Atk                 = _refParams.EnemyAtk;
            data.status.Def                 = _refParams.EnemyDef;
            data.status.moveRange           = _refParams.EnemyMoveRange;
            data.status.jumpForce           = _refParams.EnemyJumpForce;
            data.status.attackRange         = _refParams.EnemyAtkRange;
            data.status.CurSkillGauge      = data.status.maxSkillGauge = Math.Min( _refParams.EnemySkillGaugeMax, Constants.SKILL_GAUGE_MAX );
            data.status.recoverySkillGauge = _refParams.EnemySkillGaugeRecovery;
            data.status.PrefabIndex         = _refParams.EnemyPrefab;
            data.ThinkType     = _refParams.EnemyThinkType;
            data.InterceptType    = _refParams.EnemyInterceptType;
            data.InterceptGroupId = _refParams.EnemyInterceptGroupId;
            data.InitGridIndex = newGridIndex;
            data.InitDir       = _refParams.EnemyInitDir;
            data.status.EquipSkills = new ActiveSkillID[] { ( ActiveSkillID ) _refParams.EnemySkill1, ( ActiveSkillID ) _refParams.EnemySkill2, ( ActiveSkillID ) _refParams.EnemySkill3, ( ActiveSkillID ) _refParams.EnemySkill4 };
            _enemyStatusList[listIndex] = data;

            Debug.Log( $"[StageEditor] 敵を更新しました (ListIndex={listIndex} GridIndex={oldGridIndex}→{newGridIndex})" );
        }

        /// <summary>
        /// 配置済みの敵を削除します。
        /// context.ExtraIntValues[0] に対象敵のグリッドインデックスが格納されていることを前提とします。
        /// リストを詰めたうえで、各マップと CharacterIndex を再構築します。
        /// </summary>
        private void DeleteEnemy( EditActionContext context )
        {
            if ( context.ExtraIntValues.Count == 0 ) return;

            int gridIndex = context.ExtraIntValues[0];
            if ( !_refParams.GridIndexToEnemyListIndex.TryGetValue( gridIndex, out int listIndex ) ) return;

            // ビジュアル（キャラクターモデル）を破棄
            if ( _refParams.GridIndexToCharacter.TryGetValue( gridIndex, out var chara ) )
            {
                if ( chara != null )
                {
                    _loadedEnemyVisuals.Remove( chara );
                    GameObject.Destroy( chara.gameObject );
                }
                _refParams.GridIndexToCharacter.Remove( gridIndex );
            }

            // 占有タイル登録を解除
            _sizeAdjuster.UnregisterCharacterOccupied( gridIndex, Constants.GRID_SIZE_MIN );

            // データ本体をリストから削除（以降の要素が前へ詰まる）
            _enemyStatusList.RemoveAt( listIndex );

            // リストを詰めたことでインデックスがずれるため、マップと CharacterIndex を再構築する
            _refParams.GridIndexToEnemyListIndex.Clear();
            for ( int i = 0; i < _enemyStatusList.Count; ++i )
            {
                var d = _enemyStatusList[i];
                d.status.characterIndex = i;        // CharacterDeployData は構造体のため書き戻す
                _enemyStatusList[i] = d;
                _refParams.GridIndexToEnemyListIndex[d.InitGridIndex] = i;
            }

            Debug.Log( $"[StageEditor] 敵を削除しました (GridIndex={gridIndex})" );
        }

        /// <summary>
        /// 指定グリッドインデックスに配置されている敵データを _refParams に読み込みます。
        /// </summary>
        private bool TryLoadEnemyAtGridIndex( int gridIndex )
        {
            if ( !_refParams.GridIndexToEnemyListIndex.TryGetValue( gridIndex, out int listIndex ) ) return false;

            var data = _enemyStatusList[listIndex];
            _refParams.EnemyLevel         = data.status.Level;
            _refParams.EnemyMaxHP         = data.status.MaxHP;
            _refParams.EnemyAtk           = data.status.Atk;
            _refParams.EnemyDef           = data.status.Def;
            _refParams.EnemyMoveRange     = data.status.moveRange;
            _refParams.EnemyJumpForce     = data.status.jumpForce;
            _refParams.EnemyAtkRange      = data.status.attackRange;
            _refParams.EnemySkillGaugeMax   = data.status.maxSkillGauge;
            _refParams.EnemySkillGaugeRecovery   = data.status.recoverySkillGauge;
            _refParams.EnemyPrefab        = data.status.PrefabIndex;
            _refParams.EnemyThinkType     = data.ThinkType;
            _refParams.EnemyInterceptType    = data.InterceptType;
            _refParams.EnemyInterceptGroupId = data.InterceptGroupId;
            _refParams.EnemyInitGridIndex = data.InitGridIndex;
            _refParams.EnemyInitDir       = data.InitDir;
            var skills = data.status.EquipSkills;
            _refParams.EnemySkill1        = skills != null && skills.Length > 0 ? ( int ) skills[0] : ( int ) ActiveSkillID.NONE;
            _refParams.EnemySkill2        = skills != null && skills.Length > 1 ? ( int ) skills[1] : ( int ) ActiveSkillID.NONE;
            _refParams.EnemySkill3        = skills != null && skills.Length > 2 ? ( int ) skills[2] : ( int ) ActiveSkillID.NONE;
            _refParams.EnemySkill4        = skills != null && skills.Length > 3 ? ( int ) skills[3] : ( int ) ActiveSkillID.NONE;
            return true;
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
            if( !EnemyDataSerializer.Save( _enemyStatusList, fileName ) )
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
                DestroyLoadedEnemyVisuals();
                _enemyStatusList.Clear();
                _refParams.GridIndexToEnemyListIndex.Clear();
                _sizeAdjuster.ClearCharacterOccupied();

                foreach ( var enemy in loadedEnemies )
                {
                    int listIndex = _enemyStatusList.Count;
                    _enemyStatusList.Add( enemy );
                    _refParams.GridIndexToEnemyListIndex[enemy.InitGridIndex] = listIndex;
                }

                SpawnLoadedEnemyVisuals();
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

        /// <summary>ロードした敵データに対応するモデルを生成してシーンに配置します。</summary>
        private void SpawnLoadedEnemyVisuals()
        {
            if ( _characterFactory == null ) return;

            foreach ( var data in _enemyStatusList )
            {
                var chara = _characterFactory.CreateCharacter( CHARACTER_TAG.ENEMY, data.status.PrefabIndex );
                if ( chara == null ) continue;

                chara.gameObject.name = $"[EnemyLoaded_{data.status.characterIndex}]";

                var pos = _stageDataProvider.CurrentData.GetTileStaticData( data.InitGridIndex ).CharaStandPos;

                chara.SetPosition( pos );
                chara.SetRotation( ( Direction ) data.InitDir );

                chara.RefreshOccupiedTileIndices( data.InitGridIndex, _stageDataProvider.CurrentData.TileColNum );

                _loadedEnemyVisuals.Add( chara );
                _refParams.GridIndexToCharacter[data.InitGridIndex] = chara;
                _sizeAdjuster.RegisterCharacterOccupied( data.InitGridIndex, Constants.GRID_SIZE_MIN );
            }
        }

        /// <summary>ロード時に生成した敵モデルをすべて破棄します。</summary>
        private void DestroyLoadedEnemyVisuals()
        {
            foreach ( var c in _loadedEnemyVisuals )
            {
                if ( c != null ) GameObject.Destroy( c.gameObject );
            }
            _loadedEnemyVisuals.Clear();

            // refParams マップからもロード分を除去（NewPlacement 分はそのまま）
            foreach ( var kvp in new Dictionary<int, Character>( _refParams.GridIndexToCharacter ) )
            {
                if ( !_loadedEnemyVisuals.Contains( kvp.Value ) )
                {
                    // ロード済みモデルは既にリストが空になっているので、
                    // 対応するキャラクターが Destroy されていれば除去する
                    if ( kvp.Value == null )
                    {
                        _refParams.GridIndexToCharacter.Remove( kvp.Key );
                    }
                }
            }
        }
    }
} // namespace Frontier.DebugTools.StageEditor

#endif // UNITY_EDITOR
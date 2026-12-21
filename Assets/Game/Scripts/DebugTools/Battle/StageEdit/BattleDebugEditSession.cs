#if UNITY_EDITOR

using Frontier.Battle;
using Frontier.DebugTools.StageEditor;
using Frontier.Entities;
using Frontier.Registries;
using Frontier.Stage;
using System;
using System.Collections.Generic;
using System.Linq;
using Zenject;
using static Frontier.DebugTools.StageEditor.StageEditorController;
using static Frontier.DebugTools.StageEditor.StagePropDataSerializer;
using static Frontier.Loaders.BattleFileLoader;

namespace Frontier.DebugTools.Battle
{
    /// <summary>
    /// 戦闘デバッグの編集(ステージ編集・キャラクター編集)で使う、編集用のカーソル・モデル・編集処理をまとめて管理します。
    /// 各編集とメニューの間で引き継ぐことで、編集を終えた後も、編集した見た目のままメニューを表示できるようにします。
    /// 
    /// ・編集の間は、戦闘の読込で生成したキャラクター・StageProp を隠し、編集用のモデルへ置き換えます
    /// ・編集を終えた際、BattleSceneを読み込んでから何も変更していなければ、戦闘用のモデルの表示へ戻します
    /// ・変更した場合は編集用のモデルを表示し続けます。戦闘側(キャラクター・タイルの情報)には反映していないため、
    ///   戦闘を始める前にBattleSceneを読み込み直してください(HasChanges で判定します)
    /// </summary>
    public class BattleDebugEditSession
    {
        [Inject] private HierarchyBuilderBase _hierarchyBld         = null;
        [Inject] private IStageDataProvider _stageDataProvider      = null;
        [Inject] private PrefabRegistry _prefabReg                  = null;
        [Inject] private BattleDebugSetupSource _setupSource        = null;
        [Inject] private BattleRoutineController _battle            = null;

        private GridCursorSizeAdjuster _sizeAdjuster                = null;
        private StageBackgroundGradientController _bgGradientCtrl   = null;
        private StageEditOperations _stageOps                       = null;
        private StageEditCharacterOperations _charOps               = null;
        private StageEditRefParams _refParams                       = null;
        private GridCursorController _gridCursorCtrl                = null;
        private bool _showsEditModels                               = false;    // 編集用のモデルを表示しているか(戦闘用のモデルは隠している)

        /// <summary>
        /// 編集用のパラメータ
        /// </summary>
        public StageEditRefParams RefParams => _refParams;

        /// <summary>
        /// BattleSceneを読み込んでから、編集で変更を加えたか(戦闘側にはまだ反映されていない)
        /// </summary>
        public bool HasChanges { get; private set; } = false;

        /// <summary>
        /// 編集を始めます
        /// </summary>
        /// <param name="initialCursorIndex">カーソルの最初の位置(グリッドインデックス)</param>
        /// <param name="adjustsCursorSize">カーソルの大きさを、その位置の StageProp 等に合わせて変えるか</param>
        public void Begin( int initialCursorIndex, bool adjustsCursorSize )
        {
            CreateEditors();

            _refParams.AdaptStageData( _stageDataProvider.CurrentData );
            _gridCursorCtrl.SetActiveGridCursor( true, GridCursorController.CursorType.GRID_CURSOR );
            _gridCursorCtrl.Init( initialCursorIndex );
            _gridCursorCtrl.SetGridCursorSize( Constants.GRID_SIZE_MIN );

            _stageOps.Setup( _prefabReg.TilePrefabs, _refParams, _gridCursorCtrl, _sizeAdjuster, _bgGradientCtrl );
            _stageOps.ApplyStageBackground();
            _stageOps.ApplyDeployableColoring();
            if( !adjustsCursorSize ) { _gridCursorCtrl.OnGridCursorMoved = null; }

            if( !_showsEditModels ) { ShowEditModels(); }
        }

        /// <summary>
        /// 編集を終えます。変更があればデバッグデータへ反映します
        /// </summary>
        public void Finish()
        {
            _gridCursorCtrl.SetActiveGridCursor( false, GridCursorController.CursorType.GRID_CURSOR );

            if( _stageOps.IsModified )
            {
                _setupSource.ApplyStageEdit( _stageDataProvider.CurrentData, _stageOps.StageProps );
                HasChanges = true;
            }
            if( _charOps.IsModified )
            {
                _setupSource.ApplyCharacterEdit( _charOps.Characters );
                HasChanges = true;
            }

            if( HasChanges )
            {
                // タイルの高さの変更等がモデルの位置に反映されるよう、データから作り直す
                SetEditModels( _setupSource.CloneStageProps(), _setupSource.CloneCharacters() );
            }
            else
            {
                ShowBattleModels();
            }
        }

        /// <summary>
        /// 各モードの編集クラスが確定時に呼び出す編集処理を作成します
        /// </summary>
        public StageEditCallbacks CreateCallbacks()
        {
            var callbacks = _stageOps.CreateCallbacks();
            _charOps.FillCallbacks( callbacks );
            _charOps.FollowTileGridResize( callbacks );

            return callbacks;
        }

        private void CreateEditors()
        {
            if( _refParams != null ) { return; }

            // 編集クラスは編集用のパラメータとカーソルを注入で参照するため、バインドして作成する(戦闘のカーソル(StageController)とは別のもの)
            _refParams      = _hierarchyBld.InstantiateWithDiContainer<StageEditRefParams>( true );
            _gridCursorCtrl = _hierarchyBld.InstantiateWithDiContainer<GridCursorController>( true );
            _sizeAdjuster   = _hierarchyBld.InstantiateWithDiContainer<GridCursorSizeAdjuster>( false );
            _bgGradientCtrl = _hierarchyBld.InstantiateWithDiContainer<StageBackgroundGradientController>( false );
            _stageOps       = _hierarchyBld.InstantiateWithDiContainer<StageEditOperations>( false );
            _charOps        = _hierarchyBld.InstantiateWithDiContainer<StageEditCharacterOperations>( false );

            _bgGradientCtrl.Setup();
            _charOps.Setup( _refParams, _sizeAdjuster );
            // StageProp の上にはキャラクターを置けないようにする(StageProp 側もキャラクターの上には置けない)
            _refParams.IsGridIndexBlocked = _sizeAdjuster.IsStagePropOccupied;
        }

        private void ShowEditModels()
        {
            _showsEditModels = true;
            SetActiveBattleModels( false );
            SetEditModels( _setupSource.CloneStageProps(), _setupSource.CloneCharacters() );
        }

        private void ShowBattleModels()
        {
            _showsEditModels = false;
            SetEditModels( Array.Empty<StagePropStatusData>(), Array.Empty<CharacterDeployData>() );
            SetActiveBattleModels( true );
        }

        private void SetEditModels( IEnumerable<StagePropStatusData> stageProps, IEnumerable<CharacterDeployData> characters )
        {
            _stageOps.SetStageProps( stageProps );
            _stageOps.ResetModified();
            _charOps.SetCharacters( characters );
            _charOps.ResetModified();
        }

        /// <summary>
        /// 戦闘の読込で生成したキャラクター・StageProp の表示を切り替えます
        /// </summary>
        private void SetActiveBattleModels( bool isActive )
        {
            foreach( var chara in _battle.BtlCharaCdr.GetCharacterEnumerable( CHARACTER_TAG.PLAYER, CHARACTER_TAG.ENEMY ).ToList() )
            {
                chara.gameObject.SetActive( isActive );
            }
            _battle.StageCtrl.SetActiveSpawnedStagePropVisuals( isActive );
        }
    }
}

#endif // UNITY_EDITOR

using Frontier.DebugTools.StageEditor;
using Frontier.Registries;
using Frontier.Stage;
using Zenject;
using static Frontier.DebugTools.StageEditor.StageEditorController;

#if UNITY_EDITOR

namespace Frontier.DebugTools.Battle
{
    /// <summary>
    /// 戦闘デバッグのステージ編集です。地形(タイル・行列数)・StageProp・背景色を、ステージエディタと同じ編集処理で編集します。
    /// 編集を終えると、変更があればデバッグデータへ反映したうえで、BattleSceneを読み込み直してメニューへ戻ります
    /// (編集用のカーソル等をメニュー・戦闘の状態へ戻す代わりに、データから組み立て直します)
    /// </summary>
    public class BattleDebugStageEditState : BattleDebugMenuStateBase
    {
        // 戦闘デバッグで編集するモード(配置可能タイルは配置フェーズを行わないため、敵は敵編集で扱うため除く)
        private static readonly StageEditMode[] EditModes =
        {
            StageEditMode.EDIT_TILE,
            StageEditMode.EDIT_TILE_COUNT,
            StageEditMode.EDIT_STAGE_PROP,
            StageEditMode.EDIT_BACKGROUND_COLOR,
        };

        [Inject] private BattleDebugSetupSource _setupSource        = null;
        [Inject] private StageController _stageCtrl                 = null;
        [Inject] private IStageDataProvider _stageDataProvider      = null;
        [Inject] private PrefabRegistry _prefabReg                  = null;

        private StageEditRefParams _refParams                       = null;
        private GridCursorController _gridCursorCtrl                = null;
        private GridCursorSizeAdjuster _sizeAdjuster                = null;
        private StageBackgroundGradientController _bgGradientCtrl   = null;
        private StageEditOperations _editOps                        = null;
        private StageEditModeController _modeCtrl                   = null;

        public override void Init( object context )
        {
            base.Init( context );

            // 編集クラスは編集用のパラメータとカーソルを注入で参照するため、バインドして作成する。
            // 編集を終えるとBattleSceneごと作り直すため、戦闘のカーソル(StageController)とは別に用意して構わない
            LazyInject.GetOrCreate( ref _refParams,       () => _hierarchyBld.InstantiateWithDiContainer<StageEditRefParams>( true ) );
            LazyInject.GetOrCreate( ref _gridCursorCtrl,  () => _hierarchyBld.InstantiateWithDiContainer<GridCursorController>( true ) );
            LazyInject.GetOrCreate( ref _sizeAdjuster,    () => _hierarchyBld.InstantiateWithDiContainer<GridCursorSizeAdjuster>( false ) );
            LazyInject.GetOrCreate( ref _bgGradientCtrl,  () => _hierarchyBld.InstantiateWithDiContainer<StageBackgroundGradientController>( false ) );
            LazyInject.GetOrCreate( ref _editOps,         () => _hierarchyBld.InstantiateWithDiContainer<StageEditOperations>( false ) );
            LazyInject.GetOrCreate( ref _modeCtrl,        () => _hierarchyBld.InstantiateWithDiContainer<StageEditModeController>( false ) );

            _bgGradientCtrl.Setup();
            _editOps.Setup( _prefabReg.TilePrefabs, _refParams, _gridCursorCtrl, _sizeAdjuster, _bgGradientCtrl );

            _refParams.AdaptStageData( _stageDataProvider.CurrentData );
            _editOps.ApplyStageBackground();
            _editOps.ApplyDeployableColoring();
            _gridCursorCtrl.Init( 0 );

            // キャラクターの上にStagePropを置けないよう、キャラクターの位置を占有済みにする
            foreach( var gridIndex in _setupSource.CharacterGridIndices )
            {
                _sizeAdjuster.RegisterCharacterOccupied( gridIndex, Constants.GRID_SIZE_MIN );
            }

            // 戦闘の読込で生成したStagePropは、編集側で管理するモデルへ置き換える
            _stageCtrl.DestroySpawnedStagePropVisuals();
            _editOps.SetStageProps( _setupSource.CloneStageProps() );
            _editOps.ResetModified();

            _presenter.HideMenu();
            _presenter.StageEdit.Show();
            _modeCtrl.Init( EditModes, EditModes[0], _editOps.CreateCallbacks(), _presenter.StageEdit.SwitchMode, RefreshInputCodes );
        }

        public override bool Update()
        {
            _modeCtrl.Update();
            _presenter.StageEdit.UpdateParams( _modeCtrl.CurrentMode, _refParams );

            return base.Update();
        }

        public override object ExitState()
        {
            _presenter.StageEdit.Hide();

            return base.ExitState();
        }

        public override void RegisterInputCodes()
        {
            int hashCode = GetInputCodeHash();

            // キャンセルは、サブモード中(StagePropの配置・編集中等)はカーソルの選択へ戻り、それ以外ではステージ編集を終える
            string cancelLabel = _modeCtrl.CanAcceptEditCancel() ? "BACK" : "FINISH\nEDIT";

            _inputFcd.RegisterInputCodes( _modeCtrl.CreateInputCodes( hashCode ) );
            _inputFcd.RegisterInputCodes(
                (GuideIcon.CANCEL, cancelLabel, CanAcceptDefault, new AcceptContextInput( AcceptCancel ), 0.0f, hashCode)
            );
        }

        protected override bool AcceptCancel( InputContext context )
        {
            if( _modeCtrl.CanAcceptEditCancel() )
            {
                return _modeCtrl.AcceptEditCancel( context );
            }

            if( !base.AcceptCancel( context ) ) { return false; }

            FinishEdit();
            return true;
        }

        /// <summary>
        /// ステージ編集を終えます。変更があればデバッグデータへ反映し、BattleSceneを読み込み直してメニューへ戻ります
        /// </summary>
        private void FinishEdit()
        {
            _modeCtrl.Exit();

            if( _editOps.IsModified )
            {
                _setupSource.ApplyStageEdit( _stageDataProvider.CurrentData, _editOps.StageProps );
            }

            FinishMenu( BattleDebugMenuResult.REBUILD );
        }

        /// <summary>
        /// 入力コードを登録し直します(モードの切り替え・サブモードの変更時に呼ばれる)
        /// </summary>
        private void RefreshInputCodes()
        {
            _inputFcd.UnregisterInputCodes( GetInputCodeHash() );
            RegisterInputCodes();
        }
    }
}

#endif // UNITY_EDITOR

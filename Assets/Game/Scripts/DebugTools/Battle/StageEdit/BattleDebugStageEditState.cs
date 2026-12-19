using Frontier.DebugTools.StageEditor;
using Frontier.Registries;
using Frontier.Stage;
using Zenject;
using static Frontier.DebugTools.StageEditor.StageEditorController;

#if UNITY_EDITOR

namespace Frontier.DebugTools.Battle
{
    /// <summary>
    /// 戦闘デバッグのステージ編集です。地形(タイル・行列数)・StageProp・背景色を、ステージエディタと同じ編集処理で編集します
    /// </summary>
    public class BattleDebugStageEditState : BattleDebugEditStateBase
    {
        // 戦闘デバッグで編集するモード(配置可能タイルは配置フェーズを行わないため、敵はキャラクター編集で扱うため除く)
        private static readonly StageEditMode[] StageEditModes =
        {
            StageEditMode.EDIT_TILE,
            StageEditMode.EDIT_TILE_COUNT,
            StageEditMode.EDIT_STAGE_PROP,
            StageEditMode.EDIT_BACKGROUND_COLOR,
        };

        [Inject] private StageController _stageCtrl                 = null;
        [Inject] private PrefabRegistry _prefabReg                  = null;

        private StageBackgroundGradientController _bgGradientCtrl   = null;
        private StageEditOperations _editOps                        = null;

        protected override StageEditMode[] EditModes => StageEditModes;

        protected override StageEditCallbacks SetupEdit()
        {
            LazyInject.GetOrCreate( ref _bgGradientCtrl,  () => _hierarchyBld.InstantiateWithDiContainer<StageBackgroundGradientController>( false ) );
            LazyInject.GetOrCreate( ref _editOps,         () => _hierarchyBld.InstantiateWithDiContainer<StageEditOperations>( false ) );

            _bgGradientCtrl.Setup();
            _editOps.Setup( _prefabReg.TilePrefabs, _refParams, _gridCursorCtrl, _sizeAdjuster, _bgGradientCtrl );
            _editOps.ApplyStageBackground();
            _editOps.ApplyDeployableColoring();

            // キャラクターの上にStagePropを置けないよう、キャラクターの位置を占有済みにする
            foreach( var gridIndex in _setupSource.CharacterGridIndices )
            {
                _sizeAdjuster.RegisterCharacterOccupied( gridIndex, Constants.GRID_SIZE_MIN );
            }

            // 戦闘の読込で生成したStagePropは、編集側で管理するモデルへ置き換える
            _stageCtrl.DestroySpawnedStagePropVisuals();
            _editOps.SetStageProps( _setupSource.CloneStageProps() );
            _editOps.ResetModified();

            return _editOps.CreateCallbacks();
        }

        protected override void ApplyEdit()
        {
            if( !_editOps.IsModified ) { return; }

            _setupSource.ApplyStageEdit( _stageDataProvider.CurrentData, _editOps.StageProps );
        }
    }
}

#endif // UNITY_EDITOR

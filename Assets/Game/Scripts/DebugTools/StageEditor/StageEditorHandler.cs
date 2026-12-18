using System;

#if UNITY_EDITOR

namespace Frontier.DebugTools.StageEditor
{
    public class StageEditorHandler : EditorHandlerBase
    {
        private StageEditCallbacks _editCallbacks           = null;
        private StageEditMode _initialEditMode              = StageEditMode.EDIT_TILE;
        private Action<StageEditMode> OnEditModeChanged     = null;
        private Func<string, bool> SaveStageCallback;
        private Func<string, bool> LoadStageCallback;

        private StageEditorUI _stageEditorView   = null;

        public void Init( StageEditorUI stageEditorView, StageEditCallbacks editCallbacks, StageEditMode initialEditMode, Action<StageEditMode> onEditModeChanged, Func<string, bool> saveStageCb, Func<string, bool> loadStageCb )
        {
            _stageEditorView    = stageEditorView;
            _editCallbacks      = editCallbacks;
            _initialEditMode    = initialEditMode;
            OnEditModeChanged   = onEditModeChanged;
            SaveStageCallback   = saveStageCb;
            LoadStageCallback   = loadStageCb;

            base.Init();
        }

        protected override void CreateTree()
        {
            /*
             *  親子図
             *
             *      StageEditorEditingState
             *                ｜
             *                ├─ StageEditorSaveState
             *                ｜
             *                └─ StageEditorLoadState
             *
             */

            var stageEditorEditingState = _hierarchyBld.InstantiateWithDiContainer<StageEditorEditingState>(false);
            stageEditorEditingState.SetCallbacks( _editCallbacks, _initialEditMode, OnEditModeChanged );

            var stageEditorSaveState = _hierarchyBld.InstantiateWithDiContainer<StageEditorSaveState>(false);
            stageEditorSaveState.SetCallbacks( SaveStageCallback, _stageEditorView.SetMessageWord );

            var stageEditorLoadState = _hierarchyBld.InstantiateWithDiContainer<StageEditorLoadState>(false);
            stageEditorLoadState.SetCallbacks( LoadStageCallback, _stageEditorView.SetMessageWord);

            var stageEditorEditFileNameState = _hierarchyBld.InstantiateWithDiContainer<StageEditorEditFileNameState>( false );

            // 遷移木の作成
            RootNode = stageEditorEditingState;
            RootNode.AddChild(stageEditorSaveState);
            RootNode.AddChild(stageEditorLoadState);
            RootNode.AddChild(stageEditorEditFileNameState);
            CurrentNode = RootNode;
        }
    }
}

#endif // UNITY_EDITOR
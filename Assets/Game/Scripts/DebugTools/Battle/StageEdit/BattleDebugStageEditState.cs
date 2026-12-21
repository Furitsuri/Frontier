#if UNITY_EDITOR

using Frontier.DebugTools.StageEditor;
using static Frontier.DebugTools.StageEditor.StageEditorController;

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

        protected override StageEditMode[] EditModes => StageEditModes;
        protected override bool AdjustsCursorSize => true;
    }
}

#endif // UNITY_EDITOR

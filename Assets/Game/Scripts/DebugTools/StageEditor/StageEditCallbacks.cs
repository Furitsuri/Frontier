using System;

#if UNITY_EDITOR

namespace Frontier.DebugTools.StageEditor
{
    /// <summary>
    /// 編集モードごとの編集クラスが、確定時に呼び出す編集処理をまとめたものです。
    /// 使わないモードの処理は null のままで構いません(StageEditModeController に渡すモードの一覧に含めないこと)
    /// </summary>
    public class StageEditCallbacks
    {
        public Action<EditActionContext> PlaceTile              = null;
        public Action<EditActionContext> ResizeTileGrid         = null;
        public Action<EditActionContext> ToggleDeployable       = null;
        public Action<EditActionContext> PlaceEnemy             = null;
        public Action<EditActionContext> EditEnemy              = null;
        public Action<EditActionContext> DeleteEnemy            = null;
        public Action<EditActionContext> PlaceStageProp         = null;
        public Action<EditActionContext> EditStageProp          = null;
        public Action<EditActionContext> DeleteStageProp        = null;
        public Action<EditActionContext> ApplyBackgroundColor   = null;
    }
}

#endif // UNITY_EDITOR

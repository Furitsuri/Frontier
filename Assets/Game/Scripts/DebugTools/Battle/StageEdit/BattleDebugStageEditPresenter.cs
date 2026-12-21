#if UNITY_EDITOR

using Frontier.DebugTools.StageEditor;
using static Frontier.DebugTools.StageEditor.StageEditorController;

namespace Frontier.DebugTools.Battle
{
    /// <summary>
    /// 戦闘デバッグの編集(ステージ編集・キャラクター編集)で、編集モードとパラメータの表示を担います。
    /// 表示はステージエディタと同じ StageEditorUI を使います(BattleDebugMenuPresenter が保持します)
    /// </summary>
    public class BattleDebugStageEditPresenter
    {
        private StageEditorUI _view = null;

        public void Init( StageEditorUI view )
        {
            _view = view;
            _view.gameObject.SetActive( false );
        }

        public void Show()
        {
            _view.gameObject.SetActive( true );
        }

        public void Hide()
        {
            _view.gameObject.SetActive( false );
        }

        /// <summary>
        /// 編集モードに応じたパラメータの表示に切り替えます
        /// </summary>
        public void SwitchMode( StageEditMode mode )
        {
            _view.SwitchEditParamView( mode );
        }

        /// <summary>
        /// 編集モード名と、選択中のパラメータの値を更新します
        /// </summary>
        public void UpdateParams( StageEditMode mode, StageEditRefParams refParams )
        {
            _view.UpdateModeText( mode, refParams );
        }
    }
}

#endif // UNITY_EDITOR

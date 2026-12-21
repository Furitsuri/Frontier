#if UNITY_EDITOR

using Frontier.DebugTools.StageEditor;
using Zenject;
using static Frontier.DebugTools.StageEditor.StageEditorController;

namespace Frontier.DebugTools.Battle
{
    /// <summary>
    /// 戦闘デバッグの編集(ステージ編集・キャラクター編集)の基底クラスです。
    /// ステージエディタと同じ編集クラスを StageEditModeController 経由で使い、表示も同じ StageEditorUI を使います。
    /// 編集用のカーソル・モデル・編集処理は BattleDebugEditSession が管理し、編集を終えると、編集した見た目のままメニューへ戻ります
    /// </summary>
    public abstract class BattleDebugEditStateBase : BattleDebugMenuStateBase
    {
        [Inject] protected BattleDebugSetupSource _setupSource      = null;
        [Inject] protected BattleDebugEditSession _session          = null;

        private StageEditModeController _modeCtrl                   = null;

        /// <summary>
        /// 編集するモード(この順に切り替わる)
        /// </summary>
        protected abstract StageEditMode[] EditModes { get; }

        /// <summary>
        /// カーソルの大きさを、その位置の StageProp 等に合わせて変えるか
        /// </summary>
        protected abstract bool AdjustsCursorSize { get; }

        public override void Init( object context )
        {
            base.Init( context );

            // 編集クラス(StageEditModeController等)は、ここで用意する編集用のパラメータとカーソルを注入で参照する
            _session.Begin( GetInitialCursorIndex(), AdjustsCursorSize );

            LazyInject.GetOrCreate( ref _modeCtrl, () => _hierarchyBld.InstantiateWithDiContainer<StageEditModeController>( false ) );

            _presenter.HideMenu();
            _presenter.StageEdit.Show();
            _modeCtrl.Init( EditModes, EditModes[0], _session.CreateCallbacks(), _presenter.StageEdit.SwitchMode, RefreshInputCodes );
        }

        public override bool Update()
        {
            _modeCtrl.Update();
            _presenter.StageEdit.UpdateParams( _modeCtrl.CurrentMode, _session.RefParams );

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

            // キャンセルは、サブモード中(配置・編集中等)はカーソルの選択へ戻り、それ以外では編集を終える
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
        /// 編集を始める際のカーソルの位置(グリッドインデックス)を取得します
        /// </summary>
        protected virtual int GetInitialCursorIndex() => 0;

        /// <summary>
        /// 編集を終え、メニューへ戻ります(変更があればデバッグデータへ反映する)
        /// </summary>
        private void FinishEdit()
        {
            _modeCtrl.Exit();
            _session.Finish();

            Back();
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

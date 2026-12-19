using Frontier.DebugTools.StageEditor;
using Frontier.Stage;
using Zenject;
using static Frontier.DebugTools.StageEditor.StageEditorController;

#if UNITY_EDITOR

namespace Frontier.DebugTools.Battle
{
    /// <summary>
    /// 戦闘デバッグの編集(ステージ編集・キャラクター編集)の基底クラスです。
    /// ステージエディタと同じ編集クラスを StageEditModeController 経由で使い、表示も同じ StageEditorUI を使います。
    /// 編集を終えると、変更があればデバッグデータへ反映したうえで、BattleSceneを読み込み直してメニューへ戻ります
    /// (編集用のカーソル等をメニュー・戦闘の状態へ戻す代わりに、データから組み立て直します)
    /// </summary>
    public abstract class BattleDebugEditStateBase : BattleDebugMenuStateBase
    {
        [Inject] protected BattleDebugSetupSource _setupSource      = null;
        [Inject] protected IStageDataProvider _stageDataProvider    = null;
        [Inject] private DiContainer _container                     = null;

        protected StageEditRefParams _refParams                     = null;
        protected GridCursorController _gridCursorCtrl              = null;
        protected GridCursorSizeAdjuster _sizeAdjuster              = null;
        private StageEditModeController _modeCtrl                   = null;

        /// <summary>
        /// 編集するモード(この順に切り替わる)
        /// </summary>
        protected abstract StageEditMode[] EditModes { get; }

        public override void Init( object context )
        {
            base.Init( context );

            // 編集クラスは編集用のパラメータとカーソルを注入で参照するため、バインドして作成する。
            // 編集を終えるとBattleSceneごと作り直すため、戦闘のカーソル(StageController)とは別に用意して構わない。
            // バインドは各編集で共有する(同じ型を重ねてバインドしない)
            LazyInject.GetOrCreate( ref _refParams,       () => _container.TryResolve<StageEditRefParams>() ?? _hierarchyBld.InstantiateWithDiContainer<StageEditRefParams>( true ) );
            LazyInject.GetOrCreate( ref _gridCursorCtrl,  () => _container.TryResolve<GridCursorController>() ?? _hierarchyBld.InstantiateWithDiContainer<GridCursorController>( true ) );
            LazyInject.GetOrCreate( ref _sizeAdjuster,    () => _hierarchyBld.InstantiateWithDiContainer<GridCursorSizeAdjuster>( false ) );
            LazyInject.GetOrCreate( ref _modeCtrl,        () => _hierarchyBld.InstantiateWithDiContainer<StageEditModeController>( false ) );

            _refParams.AdaptStageData( _stageDataProvider.CurrentData );
            _gridCursorCtrl.Init( GetInitialCursorIndex() );

            var callbacks = SetupEdit();

            _presenter.HideMenu();
            _presenter.StageEdit.Show();
            _modeCtrl.Init( EditModes, EditModes[0], callbacks, _presenter.StageEdit.SwitchMode, RefreshInputCodes );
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
        /// 編集の準備をし、各モードの編集クラスが確定時に呼び出す編集処理を返します
        /// </summary>
        protected abstract StageEditCallbacks SetupEdit();

        /// <summary>
        /// 編集の結果に変更があれば、デバッグデータへ反映します
        /// </summary>
        protected abstract void ApplyEdit();

        /// <summary>
        /// 編集を終えます。変更があればデバッグデータへ反映し、BattleSceneを読み込み直してメニューへ戻ります
        /// </summary>
        private void FinishEdit()
        {
            _modeCtrl.Exit();
            ApplyEdit();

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

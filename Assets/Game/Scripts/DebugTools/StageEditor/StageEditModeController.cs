#if UNITY_EDITOR

using System;
using System.Linq;
using Zenject;
using static Constants;
using static InputCode;
using static Frontier.DebugTools.StageEditor.StageEditorController;

namespace Frontier.DebugTools.StageEditor
{
    /// <summary>
    /// ステージの編集モードの切り替えと、モードごとの編集クラスへの入力の振り分けを行います。
    /// ステートの基底クラスに依らずに使えるよう、ステートからは入力コードの作成と各入力の受付を委譲して使います
    /// (ステージエディタの StageEditorEditingState と、戦闘デバッグのステージ編集で共有します)
    /// </summary>
    public class StageEditModeController
    {
        [Inject] private HierarchyBuilderBase _hierarchyBld     = null;
        [Inject] private StageEditRefParams _refParams          = null;

        private StageEditMode[] _modes                          = null;
        private StageEditorEditBase[] _editClasses              = null;
        private Action<EditActionContext>[] _editCallbacks      = null;
        private StageEditorEditBase _currentEdit                = null;
        private int _modeIndex                                  = 0;
        private Action<StageEditMode> _onModeChanged            = null;
        private Action _refreshInputCodes                       = null;

        /// <summary>
        /// 全ての編集モード
        /// </summary>
        public static StageEditMode[] AllModes => Enumerable.Range( 0, ( int ) StageEditMode.NUM ).Select( i => ( StageEditMode ) i ).ToArray();

        public StageEditMode CurrentMode => _modes[_modeIndex];

        /// <summary>
        /// 初期化します。各モードの編集クラスを作成し、指定のモードで編集を始めます
        /// </summary>
        /// <param name="modes">切り替えられる編集モード(この順に切り替わる)</param>
        /// <param name="initialMode">最初の編集モード</param>
        /// <param name="callbacks">各モードの編集クラスが確定時に呼び出す編集処理</param>
        /// <param name="onModeChanged">編集モードが切り替わった際の処理(表示の切り替え等)</param>
        /// <param name="refreshInputCodes">入力コードを登録し直す処理(モードの切り替え・サブモードの変更時に呼ばれる)</param>
        public void Init( StageEditMode[] modes, StageEditMode initialMode, StageEditCallbacks callbacks, Action<StageEditMode> onModeChanged, Action refreshInputCodes )
        {
            _modes              = modes;
            _onModeChanged      = onModeChanged;
            _refreshInputCodes  = refreshInputCodes;
            _editClasses        = new StageEditorEditBase[modes.Length];
            _editCallbacks      = new Action<EditActionContext>[modes.Length];

            for( int i = 0; i < modes.Length; ++i )
            {
                CreateEdit( modes[i], callbacks, out _editClasses[i], out _editCallbacks[i] );
            }

            // 前/次モードへの切替を公開する。ColorPickerWindow等、Game Viewのフォーカスに
            // 依存しない経路(EditorWindow自身のEvent.current等)からモード切替を呼べるようにするため。
            _refParams.GoToPreviousMode = GoToPreviousMode;
            _refParams.GoToNextMode     = GoToNextMode;

            _modeIndex = Math.Max( 0, Array.IndexOf( modes, initialMode ) );
            ActivateCurrentEdit();
            _onModeChanged?.Invoke( CurrentMode );
        }

        public void Update()
        {
            _currentEdit.Update();
        }

        /// <summary>
        /// 現在のモードの編集を終えます(編集を抜ける際に呼び出す)
        /// </summary>
        public void Exit()
        {
            _currentEdit?.Exit();
        }

        /// <summary>
        /// 編集モードの切り替え・カーソル操作・決定・値の変更の入力コードを作成します。
        /// キャンセルは、編集を抜ける操作との兼ね合いがステートごとに異なるため含めません(CanAcceptEditCancel / AcceptEditCancel を使うこと)
        /// </summary>
        /// <param name="hashCode">登録するステートの入力コードのハッシュ値</param>
        public InputCode[] CreateInputCodes( int hashCode )
        {
            string toolLabel  = _currentEdit.GetToolLabel();
            string sub12Label = _currentEdit.GetSub12Label();
            string sub34Label = _currentEdit.GetSub34Label();

            InputCode toolCode = toolLabel != null
                ? (InputCode)(GuideIcon.TOOL, toolLabel, _currentEdit.CanAcceptTool, new AcceptContextInput( AcceptTool ), 0.0f, hashCode)
                : null;

            InputCode sub12Code = sub12Label != null
                ? (InputCode)(new GuideIcon[] { GuideIcon.SUB1, GuideIcon.SUB2 }, sub12Label,
                    new EnableCallback[] { _currentEdit.CanAcceptSub1, _currentEdit.CanAcceptSub2 },
                    new IAcceptInputBase[] { new AcceptContextInput( AcceptSub1 ), new AcceptContextInput( AcceptSub2 ) },
                    0.0f, hashCode)
                : null;

            // 値の増減(Sub3/Sub4)は押しっぱなしでも受け付けられるよう、DownRepeatモード+インターバルで登録する
            InputCode sub34Code = sub34Label != null
                ? (InputCode)(new GuideIcon[] { GuideIcon.SUB3, GuideIcon.SUB4 }, sub34Label,
                    new EnableCallback[] { _currentEdit.CanAcceptSub3, _currentEdit.CanAcceptSub4 },
                    new IAcceptInputBase[] { new AcceptContextInput( AcceptSub3 ), new AcceptContextInput( AcceptSub4 ) },
                    STAGE_EDITOR_VALUE_REPEAT_INTERVAL, hashCode, InputTriggerMode.DownRepeat)
                : null;

            // 切り替える先のモードが無い場合(モードが1つだけの場合)と、Tool を編集の操作に使っている間は、モードの切り替えを表示しない
            InputCode modeChangeCode = 1 < _modes.Length && toolCode == null
                ? (InputCode)(new GuideIcon[] { GuideIcon.TOOL, GuideIcon.INFO }, "MODE\nCHANGE", new EnableCallback[] { CanGoToPreviousMode, CanGoToNextMode }, new IAcceptInputBase[] { new AcceptContextInput( AcceptPreviousMode ), new AcceptContextInput( AcceptNextMode ) }, 0.0f, hashCode)
                : null;

            return new InputCode[]
            {
                (_currentEdit.DirectionGuideIcon, "SELECT",    CanAcceptInputAlways, new AcceptContextInput( AcceptDirection ), 0.1f, hashCode),
                (GuideIcon.CONFIRM, "APPLY",        CanAcceptInputAlways, new AcceptContextInput( AcceptConfirm ), 0.0f, hashCode),
                modeChangeCode,
                toolCode,
                sub12Code,
                sub34Code,
            };
        }

        /// <summary>
        /// 現在のモードの編集がキャンセル(サブモードからカーソルモードへ戻る等)を受け付けるか
        /// </summary>
        public bool CanAcceptEditCancel() { return _currentEdit.CanAcceptCancel(); }

        public bool AcceptEditCancel( InputContext context ) { return _currentEdit.AcceptCancel( context ); }

        /// <summary>
        /// 編集モードを一つ前のモードに変更します。
        /// 入力コードの他、ColorPickerWindow等、Game Viewのフォーカスに依存しない経路からも直接呼び出されます。
        /// 境界(先頭モード)にいる場合は何もしません。
        /// </summary>
        public void GoToPreviousMode()
        {
            if( !CanGoToPreviousMode() ) { return; }

            ChangeMode( -1 );
        }

        /// <summary>
        /// 編集モードを一つ後ろのモードに変更します。GoToPreviousMode の逆方向版です。
        /// 境界(末尾モード)にいる場合は何もしません。
        /// </summary>
        public void GoToNextMode()
        {
            if( !CanGoToNextMode() ) { return; }

            ChangeMode( 1 );
        }

        private bool CanGoToPreviousMode() { return 0 < _modeIndex; }
        private bool CanGoToNextMode() { return _modeIndex < _modes.Length - 1; }

        private void ChangeMode( int add )
        {
            _currentEdit.Exit();
            _modeIndex += add;
            ActivateCurrentEdit();
            _onModeChanged?.Invoke( CurrentMode );
            _refreshInputCodes?.Invoke();
        }

        private void ActivateCurrentEdit()
        {
            _currentEdit                    = _editClasses[_modeIndex];
            _currentEdit.RefreshInputCodes  = _refreshInputCodes;
            _currentEdit.Init( _editCallbacks[_modeIndex] );
        }

        /// <summary>
        /// 指定の編集モードの編集クラスを作成します
        /// </summary>
        private void CreateEdit( StageEditMode mode, StageEditCallbacks callbacks, out StageEditorEditBase edit, out Action<EditActionContext> callback )
        {
            switch( mode )
            {
                case StageEditMode.EDIT_TILE:
                    edit        = _hierarchyBld.InstantiateWithDiContainer<StageEditorEditTileInformation>( false );
                    callback    = callbacks.PlaceTile;
                    break;

                case StageEditMode.EDIT_TILE_COUNT:
                    edit        = _hierarchyBld.InstantiateWithDiContainer<StageEditorEditRowAndColumn>( false );
                    callback    = callbacks.ResizeTileGrid;
                    break;

                case StageEditMode.EDIT_CHARACTER_DEPLOYMENT_TILE:
                    edit        = _hierarchyBld.InstantiateWithDiContainer<StageEditorEditDeployableTile>( false );
                    callback    = callbacks.ToggleDeployable;
                    break;

                case StageEditMode.EDIT_ENEMY:
                    var enemyCursor = _hierarchyBld.InstantiateWithDiContainer<StageEditorEditEnemyCursor>( false );
                    enemyCursor.SetEnemyCallbacks( callbacks.PlaceEnemy, callbacks.EditEnemy, callbacks.DeleteEnemy );
                    edit        = enemyCursor;
                    callback    = callbacks.PlaceEnemy;     // カーソルクラスは内部で使わないが、他のモードと揃えて渡す
                    break;

                case StageEditMode.EDIT_STAGE_PROP:
                    var stagePropCursor = _hierarchyBld.InstantiateWithDiContainer<StageEditorEditStagePropCursor>( false );
                    stagePropCursor.SetStagePropCallbacks( callbacks.PlaceStageProp, callbacks.EditStageProp, callbacks.DeleteStageProp );
                    edit        = stagePropCursor;
                    callback    = callbacks.PlaceStageProp; // カーソルクラスは内部で使わないが、他のモードと揃えて渡す
                    break;

                case StageEditMode.EDIT_BACKGROUND_COLOR:
                    edit        = _hierarchyBld.InstantiateWithDiContainer<StageEditorEditBackgroundColor>( false );
                    callback    = callbacks.ApplyBackgroundColor;
                    break;

                default:
                    throw new ArgumentOutOfRangeException( nameof( mode ), mode, null );
            }
        }

        private bool AcceptDirection( InputContext context ) { return _currentEdit.AcceptDirection( context ); }
        private bool AcceptConfirm( InputContext context ) { return _currentEdit.AcceptConfirm( context ); }
        private bool AcceptTool( InputContext context ) { return _currentEdit.AcceptTool( context ); }
        private bool AcceptSub1( InputContext context ) { return _currentEdit.AcceptSub1( context ); }
        private bool AcceptSub2( InputContext context ) { return _currentEdit.AcceptSub2( context ); }
        private bool AcceptSub3( InputContext context ) { return _currentEdit.AcceptSub3( context ); }
        private bool AcceptSub4( InputContext context ) { return _currentEdit.AcceptSub4( context ); }

        private bool AcceptPreviousMode( InputContext context )
        {
            if( !context.GetButton( GameButton.Tool ) ) { return false; }

            GoToPreviousMode();
            return true;
        }

        private bool AcceptNextMode( InputContext context )
        {
            if( !context.GetButton( GameButton.Info ) ) { return false; }

            GoToNextMode();
            return true;
        }
    }
}

#endif // UNITY_EDITOR

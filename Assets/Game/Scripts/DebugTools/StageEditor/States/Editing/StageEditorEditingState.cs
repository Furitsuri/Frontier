using Frontier.Stage;
using System;
using UnityEngine;
using Zenject;
using static Constants;
using static InputCode;

#if UNITY_EDITOR

namespace Frontier.DebugTools.StageEditor
{
    public class StageEditorEditingState : StackPhaseStateBase
    {
        /// <summary>
        /// 遷移先を示すタグ
        /// </summary>
        private enum TransitTag
        {
            Save = 0,
            Load,
            EditFileName,
        }

        [Inject] private HierarchyBuilderBase _hierarchyBld   = null;
        [Inject] private GridCursorController _gridCursorCtrl = null;

        private StageEditCallbacks _callbacks               = null;
        private Action<StageEditMode> _onModeChanged        = null;
        private StageEditModeController _modeCtrl           = null;
        private StageEditMode _editMode                     = StageEditMode.NONE;

        // オービットカメラ（注視点=グリッドカーソルを中心に回り込む）の状態
        private Camera _camera        = null;
        private float  _cameraYaw     = STAGE_EDITOR_CAMERA_YAW_DEFAULT;    // 水平角(Y軸回り)
        private float  _cameraPitch   = STAGE_EDITOR_CAMERA_PITCH_DEFAULT;  // 上下角(X軸回り)

        public GameObject[] tilePrefabs;

        /// <param name="callbacks">各モードの編集クラスが確定時に呼び出す編集処理</param>
        /// <param name="initialMode">最初の編集モード</param>
        /// <param name="onModeChanged">編集モードが切り替わった際の処理</param>
        public void SetCallbacks( StageEditCallbacks callbacks, StageEditMode initialMode, Action<StageEditMode> onModeChanged )
        {
            _callbacks      = callbacks;
            _editMode       = initialMode;
            _onModeChanged  = onModeChanged;
        }

        public override void Init( object context )
        {
            base.Init( context );

            // エディットモード毎に編集出来る内容を切り替える。
            // 保存・読込から戻った際にも Init が呼ばれるため、直前の編集モードから再開する
            LazyInject.GetOrCreate( ref _modeCtrl, () => _hierarchyBld.InstantiateWithDiContainer<StageEditModeController>( false ) );
            _modeCtrl.Init( StageEditModeController.AllModes, _editMode, _callbacks, OnModeChanged, RefreshInputCodes );

            // オービットカメラを初期化（カメラは BattleCameraController プレハブが提供する Camera.main）
            _camera      = Camera.main;
            _cameraYaw   = STAGE_EDITOR_CAMERA_YAW_DEFAULT;
            _cameraPitch = STAGE_EDITOR_CAMERA_PITCH_DEFAULT;
        }

        public override bool Update()
        {
            _modeCtrl.Update();

            UpdateCameraTransform();

            return (0 <= TransitIndex);
        }

        /// <summary>
        /// 注視点（グリッドカーソル）を中心に、現在の角度・距離でカメラを配置します。
        /// </summary>
        private void UpdateCameraTransform()
        {
            if( _camera == null ) { return; }

            Vector3 target = _gridCursorCtrl.GetGridCursorPosition();
            _camera.transform.position = Quaternion.Euler( _cameraPitch, _cameraYaw, 0f ) * Vector3.back * STAGE_EDITOR_CAMERA_DISTANCE + target;
            _camera.transform.LookAt( target );
        }

        /// <summary>カメラのオービット操作を受け付け可能かを返します。</summary>
        private bool CanAcceptCamera()
        {
            return _camera != null;
        }

        /// <summary>
        /// 右ポインタ入力で注視点を中心にカメラをオービットさせます。
        /// BattleCameraController.AcceptCameraInput を参考にした実装です。
        /// </summary>
        private bool AcceptCameraInput( InputContext context )
        {
            if( !context.GetButton( GameButton.PointerRight ) ) { return false; }
            if( context.Stick.SqrMagnitude() <= 0f )            { return false; }

            _cameraYaw   += context.Stick.x * STAGE_EDITOR_CAMERA_ROT_SPEED;
            _cameraPitch  = Mathf.Clamp( _cameraPitch - context.Stick.y * STAGE_EDITOR_CAMERA_ROT_SPEED,
                                         STAGE_EDITOR_CAMERA_PITCH_MIN, STAGE_EDITOR_CAMERA_PITCH_MAX );
            return true;
        }

        public override void RegisterInputCodes()
        {
            int hashCode = GetInputCodeHash();

            InputCode cancelCode = _modeCtrl.CanAcceptEditCancel()
                ? (InputCode)(GuideIcon.CANCEL, "BACK", CanAcceptCancel, new AcceptContextInput( AcceptCancel ), 0.0f, hashCode)
                : null;

            // 注視点中心のオービットカメラ操作（モード変更で入力コードが再登録されても維持されるようここで登録する）
            // マウスドラッグによる連続操作のため、押しっぱなし継続時もRepeatDelayによる待ちを発生させず即座に反映させる
            InputCode cameraCode = (InputCode)(new GuideIcon[] { GuideIcon.POINTER_MOVE, GuideIcon.POINTER_RIGHT }, "CAMERA\nMOVE", CanAcceptCamera, new AcceptContextInput( AcceptCameraInput ), 0.0f, hashCode);
            cameraCode.RepeatDelay = 0f;

            _inputFcd.RegisterInputCodes( _modeCtrl.CreateInputCodes( hashCode ) );
            _inputFcd.RegisterInputCodes(
                (GuideIcon.OPT1, "LOAD",            CanAcceptInputAlways, new AcceptContextInput( AcceptOptional1 ), 0.0f, hashCode),
                (GuideIcon.OPT2, "SAVE",            CanAcceptInputAlways, new AcceptContextInput( AcceptOptional2 ), 0.0f, hashCode),
                cancelCode,
                cameraCode,
                (GuideIcon.DEBUG_MENU, "FILE\nNAME", CanAcceptInputAlways, new AcceptContextInput( AcceptDebugTransition ), 0.0f, hashCode)
            );
        }

        protected override bool CanAcceptCancel() { return _modeCtrl.CanAcceptEditCancel(); }

        /// <summary>
        /// キャンセル入力を受け取った際の処理を行います（サブモードからカーソルモードへ戻ります）
        /// </summary>
        protected override bool AcceptCancel( InputContext context )
        {
            return _modeCtrl.AcceptEditCancel( context );
        }

        /// <summary>
        /// オプション入力1を受け取った際の処理を行います
        /// </summary>
        /// <param name="isInput">決定入力</param>
        /// <returns>入力実行の有無</returns>
        protected override bool AcceptOptional1( InputContext context )
        {
            if( !base.AcceptOptional1( context ) ) { return false; }

            TransitState( ( int ) TransitTag.Load );

            return true;
        }

        /// <summary>
        /// オプション入力2を受け取った際の処理を行います
        /// </summary>
        /// <param name="isInput">決定入力</param>
        /// <returns>入力実行の有無</returns>
        protected override bool AcceptOptional2(InputContext context)
        {
            if( !base.AcceptOptional2( context ) ) { return false; }

            TransitState( ( int ) TransitTag.Save );

            return true;
        }

        /// <summary>
        /// ファイルネーム編集へ遷移させます
        /// </summary>
        /// <param name="isInput"></param>
        /// <returns></returns>
        protected override bool AcceptDebugTransition( InputContext context )
        {
            if( !base.AcceptDebugTransition( context ) ) { return false; }

            TransitState( ( int ) TransitTag.EditFileName );
            return true;
        }

        /// <summary>
        /// 編集モードが切り替わった際に、再開時のためにモードを記録して通知します
        /// </summary>
        private void OnModeChanged( StageEditMode mode )
        {
            _editMode = mode;
            _onModeChanged?.Invoke( mode );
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

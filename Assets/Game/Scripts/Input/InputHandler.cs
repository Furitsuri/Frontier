using System.Collections.Generic;
using System.Collections.ObjectModel;
using UnityEngine;
using UnityEngine.InputSystem;

public class InputHandler : MonoBehaviour
{
    /// <summary>
    /// 入力元のデバイス
    /// </summary>
    private enum InputSource
    {
        None = -1,
        Keyboard,
        GamePad,
        TouchPanel,
    }

    private InputSource _inputSource = InputSource.None;    // 入力元デバイス
    private IInput _iInput = null;                          // 入力インターフェース
    private IGetInputBase[] _inputForIcons;                 // ガイドアイコン毎に対応した入力関数
    private InputGuidePresenter _inputGuideView = null;     // 入力ガイド表示
    private ReadOnlyCollection<InputCode> _inputCodes;      // InputFacade内のInputCodeの参照値
    // trueの間、CONFIRMが離されるまで(離した瞬間のフレームも含む)CONFIRM入力を「押されていない」ものとして扱う
    private bool _isConfirmSuppressed = false;
    private System.Action<InputCode, GuideIcon> _onInputAccepted = null; // 入力を受け付けた際の通知先

    /// <summary>
    /// セットアップします
    /// </summary>
    /// <param name="onInputAccepted">入力を受け付けた(受付処理がtrueを返した)際に、その入力コードと押されたガイドアイコンを通知する先</param>
    public void Setup( System.Action<InputCode, GuideIcon> onInputAccepted )
    {
        _onInputAccepted = onInputAccepted;
    }

    /// <summary>
    /// 初期化します
    /// </summary>
    /// <param name="inputGuidePresenter">入力ガイド表示クラス</param>
    /// <param name="inputCodes">入力情報コード</param>
    public void Init( InputGuidePresenter inputGuidePresenter, List<InputCode> inputCodes )
    {
        _inputGuideView = inputGuidePresenter;
        _inputCodes = inputCodes.AsReadOnly();

        InitializeInputSource();
        InitializeInputForGuideIcon();
    }

    /// <summary>
    /// 入力デバイスを切り替えます
    /// </summary>
    /// <param name="iInput">切替先の入力デバイス</param>
    private void SwitchInputDevice( IInput iInput )
    {
        _iInput = iInput;
    }

    // Update is called once per frame
    void Update()
    {
        UpdateInputDevice();
        UpdateConfirmSuppression();
        UpdateInputCodes();

        _inputGuideView?.Update();
    }

    /// <summary>
    /// CONFIRMが(入力コードの登録状況に関わらず)現在押しっぱなしになっているかを返します。
    /// CONFIRMの抑止中であっても、実際のボタンの状態を返します
    /// </summary>
    public bool IsConfirmHeld()
    {
        return _iInput != null && _iInput.IsConfirmPressed( InputTriggerMode.DownRepeat );
    }

    /// <summary>
    /// CONFIRMが一度離されるまでの間、CONFIRM入力を無効化します。
    /// 押しっぱなしのCONFIRMを別の用途(戦闘の早送り等)に使用していた場合に、
    /// 離した瞬間の入力が各入力コードへ決定入力として届いてしまうのを防ぐために使用します
    /// </summary>
    public void SuppressConfirmUntilReleased()
    {
        _isConfirmSuppressed = true;
    }

    /// <summary>
    /// CONFIRMの抑止中に、ボタンが完全に離された(離した瞬間のフレームも過ぎた)場合に抑止を解除します
    /// </summary>
    private void UpdateConfirmSuppression()
    {
        if( !_isConfirmSuppressed || _iInput == null ) { return; }

        if( !_iInput.IsConfirmPressed( InputTriggerMode.DownRepeat ) && !_iInput.IsConfirmPressed( InputTriggerMode.Up ) )
        {
            _isConfirmSuppressed = false;
        }
    }

    /// <summary>
    /// CONFIRMの入力判定です。抑止中は常に「押されていない」を返します
    /// </summary>
    private bool IsConfirmPressedUnlessSuppressed( InputTriggerMode mode )
    {
        if( _isConfirmSuppressed || _iInput == null ) { return false; }

        return _iInput.IsConfirmPressed( mode );
    }

    /// <summary>
    /// ガイドアイコン毎に対応する入力関数を初期化します
    /// </summary>
    private void InitializeInputForGuideIcon()
    {
        _inputForIcons = new IGetInputBase[( int ) GuideIcon.NUM_MAX];
        _inputForIcons[( int ) GuideIcon.ALL_CURSOR]        = new GetDirectionalInput( _iInput.GetDirectionalPress );
        _inputForIcons[( int ) GuideIcon.VERTICAL_CURSOR]   = new GetDirectionalInput( _iInput.GetDirectionalPress );
        _inputForIcons[( int ) GuideIcon.HORIZONTAL_CURSOR] = new GetDirectionalInput( _iInput.GetDirectionalPress );
        _inputForIcons[( int ) GuideIcon.CONFIRM]           = new GetBooleanInput( IsConfirmPressedUnlessSuppressed, GameButton.Confirm );
        _inputForIcons[( int ) GuideIcon.CANCEL]            = new GetBooleanInput( _iInput.IsCancelPressed, GameButton.Cancel );
        _inputForIcons[( int ) GuideIcon.TOOL]              = new GetBooleanInput( _iInput.IsToolPressed, GameButton.Tool );
        _inputForIcons[( int ) GuideIcon.INFO]              = new GetBooleanInput( _iInput.IsInfoPressed, GameButton.Info );
        _inputForIcons[( int ) GuideIcon.OPT1]              = new GetBooleanInput( _iInput.IsOptions1Pressed, GameButton.Opt1 );
        _inputForIcons[( int ) GuideIcon.OPT2]              = new GetBooleanInput( _iInput.IsOptions2Pressed, GameButton.Opt2 );
        _inputForIcons[( int ) GuideIcon.SUB1]              = new GetBooleanInput( _iInput.IsSub1Pressed, GameButton.Sub1 );
        _inputForIcons[( int ) GuideIcon.SUB2]              = new GetBooleanInput( _iInput.IsSub2Pressed, GameButton.Sub2 );
        _inputForIcons[( int ) GuideIcon.SUB3]              = new GetBooleanInput( _iInput.IsSub3Pressed, GameButton.Sub3 );
        _inputForIcons[( int ) GuideIcon.SUB4]              = new GetBooleanInput( _iInput.IsSub4Pressed, GameButton.Sub4 );
        _inputForIcons[( int ) GuideIcon.POINTER_MOVE]      = new GetVectorInput( _iInput.GetVectorPressed );
        _inputForIcons[( int ) GuideIcon.POINTER_LEFT]      = new GetBooleanInput( _iInput.IsPointerLeftPress, GameButton.PointerLeft );
        _inputForIcons[( int ) GuideIcon.POINTER_RIGHT]     = new GetBooleanInput( _iInput.IsPointerRightPress, GameButton.PointerRight );
        _inputForIcons[( int ) GuideIcon.POINTER_MIDDLE]    = new GetBooleanInput( _iInput.IsPointerMiddlePress, GameButton.PointerMiddle );
        _inputForIcons[( int ) GuideIcon.SCROLL]            = new GetScrollInput( _iInput.GetScrollPressed );
#if UNITY_EDITOR
        _inputForIcons[( int ) GuideIcon.DEBUG_MENU]        = new GetBooleanInput( _iInput.IsDebugMenuPressed, GameButton.Debug );
#endif  // UNITY_EDITOR
    }

    /// <summary>
    /// 入力対応するデバイス設定を初期化します
    /// </summary>
    private void InitializeInputSource()
    {
        if( Keyboard.current != null )
        {
            _inputSource = InputSource.Keyboard;
            _iInput = new KeyboardInput();
        }
        else if( Gamepad.current != null )
        {
            _inputSource = InputSource.GamePad;
            _iInput = new PadInput();
        }
        else if( Touchscreen.current != null )
        {
            _inputSource = InputSource.TouchPanel;
        }
        else
        {
            _inputSource = InputSource.None;
        }

        if( _iInput != null )
        {
            SwitchInputDevice( _iInput );
        }
    }

    /// <summary>
    /// 入力を検知して、使用するデバイスの設定を切り替えます
    /// </summary>
    private void UpdateInputDevice()
    {
        if( _inputSource != InputSource.Keyboard &&
            Keyboard.current != null &&
            Keyboard.current.anyKey.wasPressedThisFrame )
        {
            _inputSource = InputSource.Keyboard;
            _iInput = new KeyboardInput();
            SwitchInputDevice( _iInput );
        }
        else if( _inputSource != InputSource.GamePad &&
            Gamepad.current != null &&
            Gamepad.current.buttonSouth.wasPressedThisFrame )
        {
            _inputSource = InputSource.GamePad;
            _iInput = new PadInput();
            SwitchInputDevice( _iInput );
        }
        else if( _inputSource != InputSource.TouchPanel &&
            Touchscreen.current != null &&
            Touchscreen.current.primaryTouch.press.isPressed )
        {
            _inputSource = InputSource.TouchPanel;
            _iInput = new TouchInput();
            SwitchInputDevice( _iInput );
        }
    }

    /// <summary>
    /// 入力情報の判定・走査を更新します。
    /// インターバル・リピート遅延の判定はInputCode.UpdateHoldState()に委譲するため、ここでは
    /// インターバル未経過を理由にスキップしません(離した瞬間を毎フレーム検知する必要があるため)。
    /// </summary>
    private void UpdateInputCodes()
    {
        // コールバック関数が設定されている場合は動作させる
        foreach( var code in _inputCodes )
        {
            // 有効判定コールバックが登録されていない場合は無効
            if( code.EnableCbs == null ) { continue; }

            // 同時入力設定の場合は先頭のガイドアイコンに対応する入力可否関数、及び入力受付関数を参照する
            if( code.IsSimultaneousInput )
            {
                if( UpdateSimultaneousInput( code ) ) { break; }
            }
            // 単一入力設定
            else {
                if( UpdateSingleInput( code ) ) { break; }
            }
        }
    }

    private bool UpdateSingleInput( InputCode code )
    {
        for( int i = 0; i < code.Icons.Length; ++i )
        {
            bool enable = ( code.EnableCbs[i] != null && code.EnableCbs[i]() );

            var inputForIcon = _inputForIcons[( int ) code.Icons[i]];
            InputContext inputContext = new InputContext();
            inputForIcon.Apply( inputContext, code.TriggerMode );

            // 有効判定コールバックがfalseの場合は「押されていない」ものとして扱う
            // (再度有効になった際、押しっぱなし継続ではなく新規の押下として扱われるようにするため)
            bool isHeld = enable && inputForIcon.IsHeld( inputContext );
            if( !code.UpdateHoldState( isHeld, i ) ) { continue; }
            inputContext.IsNewPress = code.IsNewPress;

            if( code.ExecuteAcceptInputCallback( inputContext, i ) )    // 入力があった場合は必ずブレークする
            {
                _onInputAccepted?.Invoke( code, code.Icons[i] );
                return true;
            }
        }

        return false;
    }

    private bool UpdateSimultaneousInput( InputCode code )
    {
        bool enable = code.EnableCbs[0]();

        int iconNum = code.Icons.Length;
        InputContext inputContext = new InputContext();
        bool isHeld = enable;

        for( int i = 0; i < iconNum; ++i )
        {
            var inputForIcon = _inputForIcons[( int ) code.Icons[i]];
            inputForIcon.Apply( inputContext, code.TriggerMode );
            isHeld &= inputForIcon.IsHeld( inputContext );
        }

        if( !code.UpdateHoldState( isHeld ) ) { return false; }
        inputContext.IsNewPress = code.IsNewPress;

        if( code.ExecuteAcceptSimultaneousInputCallback( inputContext ) )
        {
            _onInputAccepted?.Invoke( code, code.Icons[0] );
            return true;
        }

        return false;
    }
}
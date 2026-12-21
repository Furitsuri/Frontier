using Frontier.Stage;
using System.Collections.Generic;
using Zenject;
using static Constants;

#if UNITY_EDITOR

/// <summary>
/// 二者択一項目の確認画面の基底クラス
/// </summary>
public class ConfirmStateBaseEditor : StackPhaseStateBase
{
    protected enum ConfirmTag
    {
        YES = 0,
        NO,

        NUM
    }

    protected CommandList _commandList = new CommandList();
    protected CommandList.CommandIndexedValue _cmdIdxVal;
    protected Frontier.ConfirmUI _confirmUi;

    public override void Init( object context )
    {
        base.Init( context );

        _cmdIdxVal = new CommandList.CommandIndexedValue( 1, 1 );

        List<int> commandIndices = new List<int>( ( int ) ConfirmTag.NUM );
        for( int i = 0; i < ( int ) ConfirmTag.NUM; ++i )
        {
            commandIndices.Add( i );
        }
        _commandList.Init( ref commandIndices, CommandList.CommandDirection.HORIZONTAL, true, _cmdIdxVal );

        _confirmUi = _uiSystem.DebugUi.StageEditorView.GetConfirmSaveLoadUI();
        _confirmUi.gameObject.SetActive( true );
    }

    public override bool Update()
    {
        if( base.Update() )
        {
            return true;
        }

        _confirmUi.SetSelectedIndex( _commandList.GetCurrentValue() );

        return IsBack();
    }

    public override object ExitState()
    {
        _confirmUi.gameObject.SetActive( false );

        return base.ExitState();
    }

    public override void RegisterInputCodes()
    {
        int hashCode = GetInputCodeHash();

        // 入力ガイドを登録
        _inputFcd.RegisterInputCodes(
           (GuideIcon.HORIZONTAL_CURSOR, "Select", CanAcceptDirection, new AcceptContextInput( AcceptDirection ), MENU_DIRECTION_INPUT_INTERVAL, hashCode),
           (GuideIcon.CONFIRM, "Confirm", CanAcceptDefault, new AcceptContextInput( AcceptConfirm ), 0.0f, hashCode),
           (GuideIcon.CANCEL, "Back", CanAcceptDefault, new AcceptContextInput( AcceptCancel ), 0.0f, hashCode)
        );
    }
}

#endif  // UNITY_EDITOR
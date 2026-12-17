using Frontier.Combat;
using Frontier.UI;
using System.Collections.Generic;
using System.Linq;
using static Constants;

namespace Frontier.Battle
{
    public class PlSkillUseOptionState : PlPhaseStateBase, ICommandCursorProvider
    {
        private CommandList _commandList = new CommandList();
        private CommandList.CommandIndexedValue _cmdIdxVal;
        private SkillUseOptionContext _context = null;

        public USE_SKILL_OPTION_TAG SelectedOption { get; private set; } = USE_SKILL_OPTION_TAG.NONE;

        public override void Init( object context )
        {
            base.Init( context );

            SelectedOption = USE_SKILL_OPTION_TAG.NONE;
            _context       = null;
            ReceiveContext( ref _context, context );

            _cmdIdxVal = new CommandList.CommandIndexedValue( 0, 0 );

            var options        = GetOptions();
            var commandIndices = new List<int>();
            foreach( var option in options )
            {
                commandIndices.Add( ( int ) option );
            }
            _commandList.Init( ref commandIndices, CommandList.CommandDirection.VERTICAL, false, _cmdIdxVal );

            // 選択不可の選択肢は表示したまま(理由をゲージ等で確認出来るよう、カーソルも合わせられる)とし、
            // 初期のカーソル位置のみ選択可能な先頭の選択肢とする
            int firstSelectableIdx = options.FindIndex( option => !IsDisabled( option ) );
            if( 0 <= firstSelectableIdx ) { _commandList.SetCurrentValue( ( int ) options[firstSelectableIdx] ); }

            _presenter.InitUseSkillOptionView( this, options, _context?.DisabledOptions );

            NotifyCursorOptionChanged();
        }

        public override bool Update()
        {
            if( base.Update() ) { return true; }

            return false;
        }

        public override object ExitState()
        {
            _presenter.ExitUseSkillOptionView();

            return base.ExitState();
        }

        public override void RegisterInputCodes()
        {
            int hashCode = GetInputCodeHash();

            _inputFcd.RegisterInputCodes(
                (GuideIcon.VERTICAL_CURSOR, "Select",  CanAcceptDefault, new AcceptContextInput( AcceptDirection ), MENU_DIRECTION_INPUT_INTERVAL, hashCode),
                (GuideIcon.CONFIRM,         "Confirm", CanAcceptConfirm, new AcceptContextInput( AcceptConfirm ),   0.0f, hashCode),
                (GuideIcon.CANCEL,          "Back",    CanAcceptDefault, new AcceptContextInput( AcceptCancel ),    0.0f, hashCode)
            );
        }

        public int GetCurrentIndex() => _cmdIdxVal.index;

        /// <summary>
        /// 選択不可の選択肢(スキルゲージの不足等)にカーソルが合っている間は決定出来ないようにします
        /// </summary>
        protected override bool CanAcceptConfirm()
        {
            if( !CanAcceptDefault() ) { return false; }

            return !IsDisabled( ( USE_SKILL_OPTION_TAG ) _cmdIdxVal.value );
        }

        protected override bool AcceptDirection( InputContext context )
        {
            if( !_commandList.OperateListCursor( context.Cursor ) ) { return false; }

            NotifyCursorOptionChanged();
            return true;
        }

        protected override bool AcceptConfirm( InputContext context )
        {
            if( !base.AcceptConfirm( context ) ) { return false; }

            SelectedOption = ( USE_SKILL_OPTION_TAG ) _cmdIdxVal.value;

            // 選択肢(EXECUTION/QUEUE/COOPERATIVE)を選んだ時点でSkillBoxUIを元の位置に戻す
            _presenter.RevertSkillBoxesFromSelection( ParameterWindowType.Left );

            Back();

            return true;
        }

        private bool IsDisabled( USE_SKILL_OPTION_TAG option )
        {
            return _context?.DisabledOptions?.Contains( option ) ?? false;
        }

        private void NotifyCursorOptionChanged()
        {
            _context?.OnCursorOptionChanged?.Invoke( ( USE_SKILL_OPTION_TAG ) _cmdIdxVal.value );
        }

        private List<USE_SKILL_OPTION_TAG> GetOptions()
        {
            if( _context?.Options != null ) { return _context.Options; }

            return new List<USE_SKILL_OPTION_TAG>
            {
                USE_SKILL_OPTION_TAG.EXECUTION,
                USE_SKILL_OPTION_TAG.QUEUE,
            };
        }
    }
}

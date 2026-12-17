using System;
using System.Collections.Generic;
using Frontier.Sound;
using Zenject;
using static Constants;

namespace Frontier.Option
{
    /// <summary>
    /// オプション画面の開閉と入力フォーカスの取得/解放を担うFocusRoutine。
    /// 呼び出しは常時有効なグローバルホットキーにはせず、各画面(タイトルのメニュー選択、
    /// PlSelectTileStateのOPT1入力など)が「安全なタイミングである」と判断した上で
    /// 明示的に ScheduleRun() を呼び出す形を想定しています。
    /// 実際のUI操作はOptionPresenterに委譲します。
    /// </summary>
    public class OptionHandler : BaseHandlerExtendedFocusRoutine
    {
        [Inject] private InputFacade _inputFcd = null;
        [Inject] private HierarchyBuilderBase _hierarchyBld = null;
        [Inject] private ISaveHandler<OptionSaveData> _saveHdlr = null;
        [Inject] private SoundEffectPlayer _sePlayer = null;

        private const float VOLUME_MAX = 100f;  // 音量の設定値の最大値

        private OptionPresenter _presenter = null;
        private OptionSaveData _saveData = null;

        /// <summary>攻撃時に戦闘フィールドへ遷移し、寄りのカメラワークで映すか</summary>
        public bool IsAttackCloseUpEnabled => _saveData?.IsAttackCloseUpEnabled ?? false;

        /// <summary>戦闘中、キャラクターを追従するUI(HPゲージ等)をカメラのズームに合わせて伸縮させるか</summary>
        public bool IsFollowUiZoomScalingEnabled => _saveData?.IsFollowUiZoomScalingEnabled ?? false;

        /// <summary>戦闘中にCONFIRMを押している間の早送り倍率</summary>
        public float BattleFastForwardRate => BATTLE_FAST_FORWARD_RATES[GetBattleFastForwardRateIndex()];

        void Start()
        {
            _saveData = _saveHdlr.Load();

            // 読み込んだ設定をすぐさま反映する(BGMは音響システム側の実装に合わせて別途対応する)
            _inputFcd.SetGuideVisible( _saveData.IsInputGuideVisible );
            ApplySeVolume();

            var items = new List<IOptionItem>
            {
                new SliderOptionItem( "BGM", 0f, VOLUME_MAX, _saveData.BgmVolume, value => _saveData.BgmVolume = value ),
                new SliderOptionItem( "SE",  0f, VOLUME_MAX, _saveData.SeVolume,  value =>
                {
                    _saveData.SeVolume = value;
                    ApplySeVolume();
                } ),
                new ToggleOptionItem( "INPUT GUIDE", _saveData.IsInputGuideVisible, value =>
                {
                    _saveData.IsInputGuideVisible = value;
                    _inputFcd.SetGuideVisible( value );
                } ),
                new ToggleOptionItem( "ATTACK CLOSE-UP", _saveData.IsAttackCloseUpEnabled, value => _saveData.IsAttackCloseUpEnabled = value ),
                new ToggleOptionItem( "ZOOM UI SCALING", _saveData.IsFollowUiZoomScalingEnabled, value => _saveData.IsFollowUiZoomScalingEnabled = value ),
                new ChoiceOptionItem( "FAST FORWARD",
                    Array.ConvertAll( BATTLE_FAST_FORWARD_RATES, rate => $"x{rate:0.0}" ),
                    GetBattleFastForwardRateIndex(),
                    index => _saveData.BattleFastForwardRate = BATTLE_FAST_FORWARD_RATES[index] ),
            };

            LazyInject.GetOrCreate( ref _presenter, () => _hierarchyBld.InstantiateWithDiContainer<OptionPresenter>( false ) );
            _presenter.Init( items );

            _presenter.OnCloseRequested += HandleCloseRequested;

            base.Init();
        }

        /// <summary>
        /// SE音量の設定を、効果音の再生へ反映します
        /// </summary>
        private void ApplySeVolume()
        {
            _sePlayer.MasterVolume = _saveData.SeVolume / VOLUME_MAX;
        }

        /// <summary>
        /// 保存されている早送り倍率に対応する、BATTLE_FAST_FORWARD_RATES上のインデックスを返します。
        /// 該当する値がない(未保存・不正値)場合は先頭の既定値を返します
        /// </summary>
        private int GetBattleFastForwardRateIndex()
        {
            if( _saveData == null ) { return 0; }

            int index = Array.IndexOf( BATTLE_FAST_FORWARD_RATES, _saveData.BattleFastForwardRate );
            return ( index < 0 ) ? 0 : index;
        }

        /// <summary>
        /// オプション画面操作中の入力コードを登録します
        /// </summary>
        private void RegisterActiveInputCode()
        {
            int hashCode = Hash.GetStableHash( GetType().Name );

            _inputFcd.RegisterInputCodes(
                (GuideIcon.VERTICAL_CURSOR,   "SELECT",  CanAcceptVertical,   new AcceptContextInput( AcceptVertical ),   MENU_DIRECTION_INPUT_INTERVAL, hashCode),
                (GuideIcon.HORIZONTAL_CURSOR, "ADJUST",  CanAcceptHorizontal, new AcceptContextInput( AcceptHorizontal ), 0.06f, hashCode),
                (GuideIcon.CONFIRM,           "CONFIRM", CanAcceptConfirm,    new AcceptContextInput( AcceptConfirm ),    0.0f, hashCode),
                (GuideIcon.CANCEL,            "CLOSE",   CanAcceptCancel,     new AcceptContextInput( AcceptCancel ),     0.0f, hashCode)
             );
        }

        private bool CanAcceptVertical()
        {
            return IsMatchFocusState( FocusState.RUN );
        }

        /// <summary>
        /// 現在選択中の項目が左右入力で値を調整できる項目(スライダー・選択肢)の場合のみ、左右入力を受け付けます
        /// </summary>
        private bool CanAcceptHorizontal()
        {
            return IsMatchFocusState( FocusState.RUN ) && _presenter.IsHorizontalAdjustableSelected();
        }

        private bool CanAcceptConfirm()
        {
            return IsMatchFocusState( FocusState.RUN );
        }

        private bool CanAcceptCancel()
        {
            return IsMatchFocusState( FocusState.RUN );
        }

        /// <summary>
        /// 上下入力を受け、選択中の項目を移動します(末尾・先頭で循環)
        /// </summary>
        private bool AcceptVertical( InputContext context )
        {
            switch( context.Cursor )
            {
                case Direction.FORWARD:
                    _presenter.MoveSelection( -1 );
                    return true;

                case Direction.BACK:
                    _presenter.MoveSelection( 1 );
                    return true;
            }

            return false;
        }

        /// <summary>
        /// 左右入力を受け、選択中のスライダー・選択肢の値を調整します
        /// </summary>
        private bool AcceptHorizontal( InputContext context )
        {
            switch( context.Cursor )
            {
                case Direction.LEFT:
                    _presenter.AdjustSelected( -1 );
                    return true;

                case Direction.RIGHT:
                    _presenter.AdjustSelected( 1 );
                    return true;
            }

            return false;
        }

        /// <summary>
        /// 決定入力を受け、選択中の項目を確定操作します(トグルの切替・選択肢の切替・閉じるボタンの実行)
        /// </summary>
        private bool AcceptConfirm( InputContext context )
        {
            if( !context.GetButton( GameButton.Confirm ) ) { return false; }

            _presenter.ConfirmSelection();

            return true;
        }

        private bool AcceptCancel( InputContext context )
        {
            if( !context.GetButton( GameButton.Cancel ) ) { return false; }

            ScheduleExit();

            return true;
        }

        private void HandleCloseRequested()
        {
            ScheduleExit();
        }

        // =========================================================
        // IFocusRoutine 実装
        // =========================================================
        #region IFocusRoutine Implementation

        public override void Run()
        {
            base.Run();

            _presenter.Show();

            RegisterActiveInputCode();
        }

        public override void Restart()
        {
            base.Restart();

            _presenter.Show();

            RegisterActiveInputCode();
        }

        /// <summary>
        /// IFocusRoutineの実装です
        /// 処理を中断します
        /// </summary>
        public override void Pause()
        {
            base.Pause();

            _inputFcd.UnregisterInputCodes( Hash.GetStableHash( GetType().Name ) );
        }

        /// <summary>
        /// IFocusRoutineの実装です
        /// 処理を停止します。この時点の設定内容を保存します
        /// </summary>
        public override void Exit()
        {
            base.Exit();

            _presenter.Hide();
            _saveHdlr.Save( _saveData );

            _inputFcd.UnregisterInputCodes( Hash.GetStableHash( GetType().Name ) );
        }

        public override int GetPriority() { return ( int ) FocusRoutinePriority.OPTIONS; }

        #endregion
    }
}

using Frontier.Combat;
using Frontier.Entities;
using Frontier.StateMachine;
using Frontier.UI;
using System;
using System.Collections.Generic;
using TMPro;
using Unity.VisualScripting;
using UnityEngine;
using Zenject;
using static Constants;

namespace Frontier.Battle
{
    public class BattleRoutinePresenter : PhasePresenterBase, IConfirmPresenter, INoticePresenter
    {
        [Inject] HierarchyBuilderBase _hierarchyBld = null;
        [Inject] private SkillActionReservationQueue _reservationQueue = null;
        [Inject] private Frontier.Sound.SoundEffectPlayer _sePlayer = null;
        [Inject] private Frontier.Registries.PrefabRegistry _prefabReg = null;

        private const float USE_SKILL_OPTION_MENU_MARGIN_X = 16.0f;  // スキル使用オプション選択時、縦一列に並んだSkillBoxUIとコマンドメニューの間隔

        private CharacterParameterPresenter[] _parameterPresenters;
        private TileHeightPresenter _tileHeightPresenter;
        private FollowUiScalePresenter _followUiScalePresenter;
        private StatusEffectIconPresenter _statusEffectIconPresenter;
        private SkillReservationPresenter _skillReservationPresenter;
        private MoralePresenter _moralePresenter;
        private AnimaDropPresenter _animaDropPresenter;
        private StageClearPresenter _stageClearPresenter;
        private PhaseAnimationPresenter _phaseAnimationPresenter;
        private SelectableCharaParamPresenter _selectableCharaParamPresenter;
        private Action<bool>[] SetActiveActionDirectionCallbacks;
        private Character _cooperativeSurchargePreviewCharacter = null;   // 連携の上乗せ分のゲージを点滅表示するキャラクター(SetCooperativeSurchargePreview)
        static private int[] _layerMaskIndecies;
        private SkillBoxLayoutAnimator _skillBoxLayoutAnimator = new SkillBoxLayoutAnimator();
        public CharacterParameterPresenter CharaParamView( ParameterWindowType winType ) => _parameterPresenters[( int ) winType];
        public TileHeightPresenter TileHeightView => _tileHeightPresenter;
        public MoralePresenter MoraleView => _moralePresenter;
        public AnimaDropPresenter AnimaDropView => _animaDropPresenter;
        public StageClearPresenter StageClearView => _stageClearPresenter;
        public PhaseAnimationPresenter PhaseAnimationView => _phaseAnimationPresenter;

        public void Setup()
        {
            _parameterPresenters = new CharacterParameterPresenter[( int ) ParameterWindowType.NUM]
            {
                _hierarchyBld.InstantiateWithDiContainer<CharacterParameterPresenter>( new object[] { _uiSystem.BattleUi.ParameterView.AllyParameter, true }, false ),
                _hierarchyBld.InstantiateWithDiContainer<CharacterParameterPresenter>( new object[] { _uiSystem.BattleUi.ParameterView.EnemyParameter, true }, false ),
            };

            _tileHeightPresenter        = _hierarchyBld.InstantiateWithDiContainer<TileHeightPresenter>( false );
            _followUiScalePresenter     = _hierarchyBld.InstantiateWithDiContainer<FollowUiScalePresenter>( false );
            _stageClearPresenter        = _hierarchyBld.InstantiateWithDiContainer<StageClearPresenter>( false );
            _phaseAnimationPresenter    = _hierarchyBld.InstantiateWithDiContainer<PhaseAnimationPresenter>( false );
            _statusEffectIconPresenter  = _hierarchyBld.InstantiateWithDiContainer<StatusEffectIconPresenter>( false );
            _statusEffectIconPresenter.Setup();
            _skillReservationPresenter  = _hierarchyBld.InstantiateWithDiContainer<SkillReservationPresenter>( false );
            _skillReservationPresenter.Setup();
            _moralePresenter            = _hierarchyBld.InstantiateWithDiContainer<MoralePresenter>( false );
            _moralePresenter.Setup();
            _animaDropPresenter         = _hierarchyBld.InstantiateWithDiContainer<AnimaDropPresenter>( false );
            _animaDropPresenter.Setup();

            // グラデーション用マテリアルを設定済みのAllyParameter/EnemyParameterにのみ、勢力に応じた背景色決定処理を差し込む
            foreach( var parameterPresenter in _parameterPresenters )
            {
                parameterPresenter.SetBackgroundColorResolver( c => GetParameterBackgroundColor( c.GetStatusRef.characterTag ) );
                parameterPresenter.SetSkillUsePlanResolver( GetSkillUsePlan );
            }

            SetActiveActionDirectionCallbacks = new Action<bool>[( int ) ParameterWindowType.NUM]
            {
                SetActiveParamWinDirectionLeft2Right,
                SetActiveParamWinDirectionRight2Left
            };

            _layerMaskIndecies = new int[]
            {
                LAYER_MASK_INDEX_ALLY,
                LAYER_MASK_INDEX_ENEMY
            };

            // LazyInject.GetOrCreate( ref _selectableCharaParamPresenter, () => _hierarchyBld.InstantiateWithDiContainer<SelectableCharaParamPresenter>( true ) );
        }

        /// <summary>
        /// パラメータウィンドウに表示するスキルの使用予定(使用ONのスキル、スキルゲージの消費予定量)を取得します。
        /// スキルを予約中のキャラクターは、使用ONのスキルを実データから取り除いているため(PlSkillActionToTargetState.CleanupEnqueuedAction)、予約データの値を返します。
        /// 連携予約は、連携として実行された場合のみ消費する上乗せ分(CooperativeSkillRules.GetSurcharge)を確保しているため、その分も返します。
        /// 予約中でないキャラクターは、使用方法の選択で連携・連携予約を指している間(SetCooperativeSurchargePreview)のみ上乗せ分を返します。
        /// </summary>
        private ( bool[] toggledOn, int gaugeConsumption, int cooperativeSurcharge ) GetSkillUsePlan( Character character )
        {
            var tmpParam = character.BattleParams.TmpParam;
            if( tmpParam.IsSkillQueued && _reservationQueue.TryPeekByAttackerKey( character.GetCharacterKey(), out var data ) )
            {
                return ( data.AttackerSkillsToggledON, data.SkillGaugeConsumption, CooperativeSkillRules.GetSurcharge() );
            }

            int surcharge = ( character == _cooperativeSurchargePreviewCharacter ) ? CooperativeSkillRules.GetSurcharge() : 0;
            return ( tmpParam.IsSkillsToggledON, tmpParam.SkillGaugeConsumption, surcharge );
        }

        /// <summary>
        /// 連携としての上乗せ分(CooperativeSkillRules.GetSurcharge)のスキルゲージを、通常の消費分とは別の色で点滅表示するキャラクターを設定します。
        /// nullを指定すると表示を止めます(予約中のキャラクターは、この設定に関わらず予約データから表示します)。
        /// </summary>
        public void SetCooperativeSurchargePreview( Character character )
        {
            _cooperativeSurchargePreviewCharacter = character;
        }

        public void Init()
        {
            foreach( var paramPresenter in _parameterPresenters )
            {
                paramPresenter.Init();
            }
        }

        /// <summary>
        /// 表示中のパラメータウィンドウを、現在の値で表示し直します。
        /// 士気の変化のように、表示中のキャラクターの操作とは無関係に能力値が変わる場合に呼び出してください
        /// </summary>
        public void RefreshParameterWindows()
        {
            foreach( var paramPresenter in _parameterPresenters )
            {
                paramPresenter.Refresh();
            }
        }

        /// <summary>
        /// 表示を更新します。TroopPhaseHandler.UpdatePresentation()から呼ばれるため、
        /// 攻撃・スキルシーケンス実行中(戦闘ルーチンの一時停止中)も毎フレーム呼ばれます。
        /// </summary>
        public void Update()
        {
            foreach( var paramPresenter in _parameterPresenters )
            {
                paramPresenter.Update();
            }

            _tileHeightPresenter.Update();
            _followUiScalePresenter.Update();
        }

        /// <summary>
        /// カメラのズーム操作による距離倍率を受け取ります(BattleCameraControllerから呼ばれます)
        /// </summary>
        public void SetCameraZoomScale( float zoomScale )
        {
            _followUiScalePresenter.SetCameraZoomScale( zoomScale );
        }

        public void SetActiveBattleUI( bool isActive )
        {
            _uiSystem.BattleUi.gameObject.SetActive( isActive );
        }

        /// <summary>
        /// 戦闘中に獲得したアニマの表示を更新します
        /// </summary>
        public void SetBattleAnimaDisplay( int anima )
        {
            _uiSystem.BattleUi.SetBattleAnima( anima );
        }

        /// <summary>
        /// 戦闘中アニマの加算(または将来の消費)値を、獲得アニマUIの右上にポップアップ表示します
        /// </summary>
        public void ShowBattleAnimaAddedValue( int amount )
        {
            _uiSystem.BattleUi.ShowBattleAnimaAddedValue( amount );
        }

        /// <summary>
        /// 指定の位置から獲得アニマUIへ、アニマが飛んでいく演出を効果音付きで再生します。演出がUIへ到達した時点でonArrivedが呼ばれます。
        /// </summary>
        public void PlayAnimaRewardEffect( Vector3 worldPosition, Action onArrived )
        {
            _uiSystem.BattleUi.AnimaRewardEffects.Play( worldPosition, _uiSystem.BattleUi.BattleAnima.RewardTargetLocalPosition, onArrived );
            _sePlayer.Play( _prefabReg.AnimaStoreSe );
        }

        /// <summary>
        /// アニマ獲得エフェクトのいずれかが再生中かどうかを取得します
        /// </summary>
        public bool IsAnyAnimaRewardEffectPlaying()
        {
            return _uiSystem.BattleUi.AnimaRewardEffects.IsAnyPlaying();
        }

        /// <summary>
        /// 獲得アニマUIの加算値ポップアップを表示中かどうかを取得します
        /// </summary>
        public bool IsShowingBattleAnimaAddedValue()
        {
            return _uiSystem.BattleUi.IsShowingBattleAnimaAddedValue();
        }

        public void SetActiveConfirmUI( bool isActive, Frontier.StateMachine.ConfirmUIType uiType )
        {
            _uiSystem.BattleUi.ConfirmTurnEnd.gameObject.SetActive( isActive );
        }

        public void SetActiveParamWinDirectionLeft2Right( bool isActive )
        {
            _uiSystem.BattleUi.SetActiveLeft2RightDirection( isActive );
            _uiSystem.BattleUi.SetActiveRightParameterWindow( isActive );
        }

        public void SetActiveParamWinDirectionRight2Left( bool isActive )
        {
            _uiSystem.BattleUi.SetActiveRight2LeftDirection( isActive );
            _uiSystem.BattleUi.SetActiveLeftParameterWindow( isActive );
        }

        /// <summary>
        /// 左右のパラメータウィンドウの表示・非表示をまとめて切り替えます。
        /// 表示する場合も、キャラクターが割り当てられていない(閉じている)ウィンドウは表示しません
        /// (シーケンスのカメラ演出が終了時に再表示する際、閉じていたウィンドウまで表示しないため)
        /// </summary>
        public void SetActiveParameterWindows( bool isActive )
        {
            foreach( var paramPresenter in _parameterPresenters )
            {
                paramPresenter.SetActive( isActive && paramPresenter.HasCharacter );
            }
        }

        /// <summary>
        /// アクション方向を示す矢印とダメージ予測表示UIのみを切り替えます。
        /// SetActiveActionResultExpectと異なり、パラメータウィンドウ自体の表示状態は変更しません。
        /// </summary>
        public void SetActiveActionDirectionAndResultExpect( bool isActive, ParameterWindowType fromWinType )
        {
            if( fromWinType == ParameterWindowType.Left )
            {
                _uiSystem.BattleUi.SetActiveLeft2RightDirection( isActive );
            }
            else
            {
                _uiSystem.BattleUi.SetActiveRight2LeftDirection( isActive );
            }

            _uiSystem.BattleUi.SetActiveActionResultExpect( isActive );
        }

        public void SetActiveActionResultExpect( bool isActive, ParameterWindowType fromWinType )
        {
            SetActiveActionDirectionCallbacks[( int ) fromWinType]( isActive ); // アクション対象指定UIの表示・非表示
            _uiSystem.BattleUi.SetActiveActionResultExpect( isActive );         // ダメージ予測表示UIの表示・非表示
        }

        /// <summary>
        /// 指定キャラクターのHPゲージに、予測ダメージ分の点滅表示を設定します。
        /// </summary>
        public void SetPredictedDamageOnCharacter( Character chara, int amount )
        {
            _uiSystem.BattleUi.HpGauges.SetPredictedDamage( chara, amount );
        }

        /// <summary>
        /// 行動の実行前に表示する予測(表示中の全キャラクターのHPゲージの予測ダメージと、士気ゲージの予測変動量)の点滅表示を解除します。
        /// </summary>
        public void ClearAllPredictions()
        {
            _uiSystem.BattleUi.HpGauges.ClearAllPredictedDamage();
            _moralePresenter.ClearPredictedChange();
        }

        /// <summary>
        /// 全キャラクター頭上のHPゲージの表示・非表示を切り替えます。
        /// </summary>
        public void SetHpGaugesActive( bool isActive )
        {
            _uiSystem.BattleUi.HpGauges.SetAllActive( isActive );
        }

        /// <summary>
        /// 暫定移動中のキャラクター頭上に表示するアイコンを、指定キャラクターに限り一時的に非表示にします。
        /// 他のキャラクターのアイコンは表示されたままとなります。nullを渡すと、非表示の指定を解除します。
        /// </summary>
        public void SuppressProvisionalMoveIcon( Character character )
        {
            _uiSystem.BattleUi.HpGauges.SuppressProvisionalMoveIcon( character );
        }

        /// <summary>
        /// 指定キャラクターのダメージ表記を非表示にします。
        /// </summary>
        public void HideDamageOnCharacter( Character chara )
        {
            _uiSystem.BattleUi.DamageValues.Hide( chara );
        }

        /// <summary>
        /// 指定キャラクターにダメージ表記を表示します。durationが負の値の場合は自動非表示を行いません。
        /// </summary>
        public void ShowDamageOnCharacter( Character chara, int hpChange, float duration = -1f )
        {
            _uiSystem.BattleUi.ShowDamageOnCharacter( chara, hpChange, duration );
        }

        /// <summary>
        /// 連携攻撃の1回分の命中のダメージ表記を、同じキャラクター上で表示中の他の表記と重ならない位置へ表示します
        /// </summary>
        public void ShowCooperativeDamageOnCharacter( Character chara, int hpChange, float duration )
        {
            _uiSystem.BattleUi.ShowCooperativeDamageOnCharacter( chara, hpChange, duration );
        }

        /// <summary>
        /// 連携攻撃の終了時に、指定キャラクターが受けた合計ダメージを表示します
        /// </summary>
        /// <param name="totalHpChange">連携攻撃で受けたHPの変動量の合計(負の値でダメージ)</param>
        public void ShowCooperativeDamageTotal( Character chara, int totalHpChange )
        {
            _uiSystem.BattleUi.CooperativeDamageValues?.ShowTotal( chara, totalHpChange );
        }

        /// <summary>
        /// 連携攻撃の合計ダメージを表示中かを返します
        /// </summary>
        public bool IsShowingCooperativeDamageTotal()
        {
            return _uiSystem.BattleUi.CooperativeDamageValues?.IsShowingTotal() ?? false;
        }

        /// <summary>
        /// 回復行動の結果として、指定キャラクターに回復量を表示します(回復量が0の場合は表示しません)。
        /// durationが負の値の場合は自動非表示を行いません。
        /// </summary>
        public void ShowHealOnCharacter( Character chara, float duration = -1f )
        {
            _uiSystem.BattleUi.ShowHealOnCharacter( chara, duration );
        }

        /// <summary>
        /// 連携演出用の渦巻きエフェクトを指定キャラクターの位置に表示します。
        /// </summary>
        public void ShowCooperativeVortex( Character chara, float duration, float initialScale )
        {
            _uiSystem.BattleUi.CooperativeVortices.Show( chara, duration, initialScale );
        }

        public void ApplyColor2Options( int selectIndex )
        {
            _uiSystem.BattleUi.ConfirmTurnEnd.SetSelectedIndex( selectIndex );
        }

        /// <summary>
        /// ゲームオーバー時のUIとアニメーションを表示します
        /// </summary>
        public void StartGameOverAnim()
        {
            _uiSystem.BattleUi.ToggleGameOverUI( true );
            _uiSystem.BattleUi.StartGameOverAnim();
        }

        public bool IsActiveGameOverAnimation()
        {
            return _uiSystem.BattleUi.GameOver.isActiveAndEnabled;
        }

        public void ShowCommandNameUI( ActiveSkillID skillId, float duration = 2.0f, Action onComplete = null )
        {
            _uiSystem.BattleUi.CommandNameView.Show( skillId, duration, onComplete );
        }

        /// <summary>
        /// スキルIDに対応しない任意のコマンド名(連携攻撃等)を表示します
        /// </summary>
        public void ShowCommandNameUI( string commandName, float duration = 2.0f, Action onComplete = null )
        {
            _uiSystem.BattleUi.CommandNameView.Show( commandName, duration, onComplete );
        }

        /// <summary>
        /// PlSelectSkillState中のスキル詳細情報パネルの表示・非表示を切り替えます
        /// </summary>
        public void SetActiveSkillDetail( bool isActive )
        {
            _uiSystem.BattleUi.SetSkillDetailActive( isActive );
        }

        /// <summary>
        /// 指定側パラメータパネルの全SkillBoxUIの明滅を停止します。
        /// スキルゲージ消費時(BattleLogicBase.ConsumeSkillGauge)に呼ばれます。
        /// </summary>
        public void StopAllSkillBoxFlick( ParameterWindowType winType )
        {
            foreach( var skillBox in _parameterPresenters[( int ) winType].GetSkillBoxes() )
            {
                skillBox.StopFlick();
            }
        }

        /// <summary>
        /// SkillBoxUIの並び替え・元位置への復帰アニメーションが再生中かどうかを取得します
        /// </summary>
        public bool IsSkillBoxLayoutAnimating => _skillBoxLayoutAnimator.IsAnimating;

        /// <summary>
        /// PlSelectSkillState遷移時、SkillBoxUIを選択用の縦一列レイアウトへアニメーション移動させます
        /// </summary>
        public void AnimateSkillBoxesForSelection( ParameterWindowType winType )
        {
            _skillBoxLayoutAnimator.AnimateToSelectionLayout( _parameterPresenters[( int ) winType].GetSkillBoxes() );
        }

        /// <summary>
        /// 指定インデックスのSkillBoxUIのみをカーソルハイライト状態にします(-1で全解除)
        /// </summary>
        public void SetSkillBoxCursorIndex( ParameterWindowType winType, int index )
        {
            _parameterPresenters[( int ) winType].SetSkillBoxCursorIndex( index );
        }

        /// <summary>
        /// AnimateSkillBoxesForSelectionで移動させたSkillBoxUIを元の位置へアニメーション移動させます
        /// </summary>
        public void RevertSkillBoxesFromSelection( ParameterWindowType winType )
        {
            _skillBoxLayoutAnimator.RevertToOriginalLayout( _parameterPresenters[( int ) winType].GetSkillBoxes() );
        }

        /// <summary>
        /// プレイヤーのコマンドメニューを表示します。
        /// executableCommandsのうち、選択不可として表示するコマンドをdisabledCommandsで指定します
        /// </summary>
        public void InitPLCommandView( PlSelectCommandState script, List<COMMAND_TAG> executableCommands, IReadOnlyCollection<COMMAND_TAG> disabledCommands )
        {
            _uiSystem.BattleUi.PlCommandWindow.RegistCommandScript( script );
            _uiSystem.BattleUi.PlCommandWindow.SetExecutableCommandList( executableCommands, disabledCommands: disabledCommands );
            _uiSystem.BattleUi.PlCommandWindow.SetHorizontalOffset( 0f );
            _uiSystem.BattleUi.SetPlayerCommandActive( true );
        }

        public void ExitPLCommandView()
        {
            _uiSystem.BattleUi.PlCommandWindow.RegistCommandScript( null );
            _uiSystem.BattleUi.SetPlayerCommandActive( false );
        }

        public void InitUseSkillOptionView( PlSkillUseOptionState script, List<USE_SKILL_OPTION_TAG> options, IReadOnlyCollection<USE_SKILL_OPTION_TAG> disabledOptions )
        {
            _uiSystem.BattleUi.PlCommandWindow.RegistCommandScript( script );
            _uiSystem.BattleUi.PlCommandWindow.SetUseSkillOptionList( options, disabledOptions );
            // この時点ではSkillBoxUIがステータスウィンドウの下に縦一列で並んだままであるため、重ならないようその右隣へずらす
            _uiSystem.BattleUi.PlCommandWindow.SetHorizontalOffset( GetSkillBoxColumnWidth( ParameterWindowType.Left ) + USE_SKILL_OPTION_MENU_MARGIN_X );
            _uiSystem.BattleUi.SetPlayerCommandActive( true );
        }

        public void ExitUseSkillOptionView()
        {
            _uiSystem.BattleUi.PlCommandWindow.RegistCommandScript( null );
            _uiSystem.BattleUi.SetPlayerCommandActive( false );
        }

        public void InitReservedActionOptionView( PlSelectReservedActionState script, List<RESERVED_ACTION_OPTION_TAG> options )
        {
            _uiSystem.BattleUi.PlCommandWindow.RegistCommandScript( script );
            _uiSystem.BattleUi.PlCommandWindow.SetReservedActionOptionList( options );
            _uiSystem.BattleUi.PlCommandWindow.SetHorizontalOffset( 0f );
            _uiSystem.BattleUi.SetPlayerCommandActive( true );
        }

        public void ExitReservedActionOptionView()
        {
            _uiSystem.BattleUi.PlCommandWindow.RegistCommandScript( null );
            _uiSystem.BattleUi.SetPlayerCommandActive( false );
        }

        public void InitTileMenuOptionView( PlSelectMenuState script, List<TILE_MENU_OPTION_TAG> options )
        {
            _uiSystem.BattleUi.TileMenuWindow.RegistCommandScript( script );
            _uiSystem.BattleUi.TileMenuWindow.SetTileMenuOptionList( options );
            _uiSystem.BattleUi.SetTileMenuActive( true );
        }

        public void ExitTileMenuOptionView()
        {
            _uiSystem.BattleUi.TileMenuWindow.RegistCommandScript( null );
            _uiSystem.BattleUi.SetTileMenuActive( false );
        }

        /// <summary>
        /// 縦一列に並べたSkillBoxUIの幅を取得します
        /// </summary>
        private float GetSkillBoxColumnWidth( ParameterWindowType winType )
        {
            var skillBoxes = _parameterPresenters[( int ) winType].GetSkillBoxes();
            if( skillBoxes == null || skillBoxes.Length == 0 ) { return 0f; }

            return ( ( RectTransform ) skillBoxes[0].transform ).rect.width;
        }

        /// <summary>
        /// 画面中央上部に操作状態の案内文言を表示します
        /// </summary>
        public void ShowGuideMessage( LocKey messageKey )
        {
            _uiSystem.BattleUi.GuideMessage.Show( messageKey );
        }

        /// <summary>
        /// 画面中央上部の操作状態の案内文言を非表示にします
        /// </summary>
        public void HideGuideMessage()
        {
            _uiSystem.BattleUi.GuideMessage.Hide();
        }

        public void SetConfirmMessage( string message )
        {
            _uiSystem.BattleUi.ConfirmTurnEnd.SetMessageText( message );
        }

        /// <summary>
        /// 確認ダイアログの選択肢の文字列を、既定(YES/NO)から変更します。SetConfirmMessage()より先に呼び出し、閉じる際にResetConfirmOptions()で戻してください
        /// </summary>
        public void SetConfirmOptions( string firstOption, string secondOption )
        {
            _uiSystem.BattleUi.ConfirmTurnEnd.SetOptionTexts( firstOption, secondOption );
        }

        /// <summary>
        /// 確認ダイアログの選択肢の文字列を、既定(YES/NO)へ戻します
        /// </summary>
        public void ResetConfirmOptions()
        {
            _uiSystem.BattleUi.ConfirmTurnEnd.ResetOptionTexts();
        }

        /// <summary>
        /// 通知のダイアログを表示します。確認ウィンドウを、選択肢(YES/NO)を隠した状態で使用します
        /// </summary>
        public void ShowNotice( string message )
        {
            _uiSystem.BattleUi.ConfirmTurnEnd.gameObject.SetActive( true );
            _uiSystem.BattleUi.ConfirmTurnEnd.SetActiveAlternativeText( false );
            _uiSystem.BattleUi.ConfirmTurnEnd.SetMessageText( message );
        }

        /// <summary>
        /// 通知のダイアログを閉じます。以降の確認画面のため、隠していた選択肢は元に戻します
        /// </summary>
        public void HideNotice()
        {
            _uiSystem.BattleUi.ConfirmTurnEnd.SetActiveAlternativeText( true );
            _uiSystem.BattleUi.ConfirmTurnEnd.gameObject.SetActive( false );
        }

        /// <summary>
        /// バトル終了時に戦闘関連UIのインスタンスをまとめて破棄・終了させます
        /// </summary>
        public void Exit()
        {
            CleanupDamageUIs();
        }

        private void CleanupDamageUIs()
        {
            _uiSystem.BattleUi.DamageValues.Cleanup();
            _uiSystem.BattleUi.CooperativeDamageValues?.Cleanup();
        }

        static public int GetLayerMaskIndexFromWinType( ParameterWindowType winType )
        {
            return _layerMaskIndecies[( int ) winType];
        }

        /// <summary>
        /// キャラクターパラメータUIの背景色を、キャラクターの勢力に応じて返します。
        /// アルファ値は従来ヒエラルキー側で設定していた値(221/255)を踏襲します。
        /// </summary>
        static public Color GetParameterBackgroundColor( CHARACTER_TAG characterTag )
        {
            const float alpha = 221f / 255f;

            switch( characterTag )
            {
                case CHARACTER_TAG.ALLY:
                    return new Color( 0.20f, 0.40f, 0.85f, alpha );
                case CHARACTER_TAG.ENEMY:
                    return new Color( 0.80f, 0.20f, 0.20f, alpha );
                default:
                    // OTHER(第三勢力)、および想定外のタグはデフォルトとして緑を用いる
                    return new Color( 0.20f, 0.70f, 0.30f, alpha );
            }
        }
    }
}
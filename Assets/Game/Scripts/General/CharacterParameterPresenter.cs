using Frontier;
using Frontier.Entities;
using Frontier.StateMachine;
using Frontier.UI;
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Zenject;

public class CharacterParameterPresenter : PhasePresenterBase
{
    [Inject] private HierarchyBuilderBase _hierarchyBld = null;

    private int _layerMaskIndex = 0;
    private float _cameraAngleY;
    private float _blinkingDuration;
    private Character _character;
    private CharacterCamera _characterCamera;
    private CharacterParameterUI _parameterUI;
    private RenderTexture _targetTexture;
    private List<RawImage> _skillGaugeElems = new List<RawImage>( Constants.SKILL_GAUGE_MAX );
    private float _alpha;
    private float _blinkingElapsedTime;

    // 背景色をキャラクターに応じて決定する処理。呼び出し元(戦闘画面ならBattleRoutinePresenter等)が
    // SetBackgroundColorResolverで差し込む。未設定(null)の画面ではHierarchy側の既定の背景色のまま変更しない。
    // CharacterParameterPresenterは配置画面のカルーセルや編成・キャラ編集画面など他の多くの画面でも
    // 使い回されているため、「勢力」や「戦闘」の概念をこのクラス自身は一切知らないようにする。
    private Func<Character, Color> _backgroundColorResolver = null;

    // 表示するスキルの使用予定(使用ONのスキル、スキルゲージの消費予定量、連携としての上乗せ分)を決定する処理。呼び出し元がSetSkillUsePlanResolverで差し込む。
    // 未設定(null)の画面では、キャラクター自身の値(TmpParam)を表示する(上乗せ分は無し)。
    // (戦闘画面では、スキルを予約中のキャラクターの使用予定は予約データ側にあるため、BattleRoutinePresenterが差し込む)
    private Func<Character, ( bool[] toggledOn, int gaugeConsumption, int cooperativeSurcharge )> _skillUsePlanResolver = null;

    // キャラクター切替スライド演出用(IncomingTargetImageが割り当てられている画面でのみ使用する)。
    // _characterCamera/TargetImageは「切替前」のキャラクターを表示し続け、
    // _incomingCharacterCamera/IncomingTargetImageが「切替後」のキャラクターを表示しながら、
    // 両者のRawImageをUI座標上でスライドさせる。完了後、_characterCamera側を切替後のキャラクターへ
    // retargetして定位置に戻すことで、常にTargetImage側が「静止状態の表示」であるようにしている。
    private CharacterCamera _incomingCharacterCamera;
    private Character _slideOutgoingCharacter;
    private bool _isPortraitSliding;
    private float _slideElapsed;
    private float _slideDuration;
    private SlideDirection _slideDirection;

    [Inject] public CharacterParameterPresenter( CharacterParameterUI parameterUI, bool isNeedCamera, HierarchyBuilderBase hierarchyBld )
    {
        _hierarchyBld       = hierarchyBld;
        _parameterUI        = parameterUI;
        _layerMaskIndex     = _parameterUI._layerMaskIndex;
        _cameraAngleY       = parameterUI._cameraAngleY;
        _blinkingDuration   = parameterUI.BlinkingDuration;

        if( isNeedCamera )
        {
            LazyInject.GetOrCreate( ref _characterCamera, () => _hierarchyBld.InstantiateWithDiContainer<CharacterCamera>( false ) );
            _characterCamera.Setup( _parameterUI.gameObject, "CharacterParameterCamera" );
        }

        if( null != _parameterUI.TargetImage )
        {
            LazyInject.GetOrCreate( ref _targetTexture, () => new RenderTexture( ( int ) _parameterUI.TargetImage.rectTransform.rect.width * 2, ( int ) _parameterUI.TargetImage.rectTransform.rect.height * 2, 16, RenderTextureFormat.ARGB32 ) );
        }
    }

    public void Init()
    {
        if( null != _parameterUI.TargetImage )
        {
            var layerToName = LayerMask.LayerToName( _layerMaskIndex );
            _parameterUI.TargetImage.texture = _targetTexture;
            _characterCamera?.Init( "CharaParamCamera_" + layerToName, _layerMaskIndex, _cameraAngleY, ref _parameterUI.TargetImage );
        }

        for( int i = 0; i < Constants.SKILL_GAUGE_MAX; ++i )
        {
            var elem = _hierarchyBld.CreateComponentAndOrganize<RawImage>( _parameterUI.SkillGaugeElemImage.gameObject, true );
            _skillGaugeElems.Add( elem );
            elem.gameObject.SetActive( false );
            elem.transform.SetParent( _parameterUI.PanelTransform, false );
        }
    }

    public void Update()
    {
        if( null == _character ) { return; }

        if( _isPortraitSliding )
        {
            UpdatePortraitSlide();
        }
        else
        {
            _characterCamera?.Update( _character.CameraParam );
        }

        UpdateParamRender( _character, _character.GetStatusRef, _character.BattleParams.ModifiedParam, _character.BattleParams.SkillModifiedParam );
    }

    public void SetActive( bool isActive )
    {
        _parameterUI.gameObject.SetActive( isActive );
    }

    /// <summary>
    /// 表示するキャラクターが割り当てられているかを取得します(ClearCharacterで閉じたウィンドウはfalse)
    /// </summary>
    public bool HasCharacter => null != _character;

    /// <summary>
    /// 指定のキャラクターを表示しているかを取得します
    /// </summary>
    public bool IsShowing( Character character ) => null != _character && _character == character;

    /// <summary>
    /// 背景色をキャラクターに応じて決定する処理を差し込みます。未設定(null)のままなら背景色は変更しません。
    /// 「勢力」や「戦闘」といった概念はこのクラスの外(呼び出し元)で完結させてください。
    /// </summary>
    public void SetBackgroundColorResolver( Func<Character, Color> resolver )
    {
        _backgroundColorResolver = resolver;
    }

    /// <summary>
    /// 表示するスキルの使用予定(使用ONのスキル、スキルゲージの消費予定量、連携としての上乗せ分)を決定する処理を差し込みます。
    /// 未設定(null)のままなら、キャラクター自身の値(TmpParam)を表示します。
    /// 上乗せ分は、通常の消費予定量の手前(残る側)のゲージを、別の色(連携のテーマカラー: CooperativeColorConfig.ThemeColor)で点滅させて示します。
    /// </summary>
    public void SetSkillUsePlanResolver( Func<Character, ( bool[] toggledOn, int gaugeConsumption, int cooperativeSurcharge )> resolver )
    {
        _skillUsePlanResolver = resolver;
    }

    /// <summary>
    /// 表示するスキルの使用予定を取得します
    /// </summary>
    private ( bool[] toggledOn, int gaugeConsumption, int cooperativeSurcharge ) GetSkillUsePlan( Character character )
    {
        if( null != _skillUsePlanResolver ) { return _skillUsePlanResolver( character ); }

        return ( character.BattleParams.TmpParam.IsSkillsToggledON, character.BattleParams.TmpParam.SkillGaugeConsumption, 0 );
    }

    public void AssignCharacter( Character character, int layerMaskIndex )
    {
        // 以前ディスプレイに設定していたキャラクターのレイヤーマスクを元に戻す
        if( null != _character && _character != character )
        {
            _character.gameObject.SetLayerRecursively( Constants.LAYER_MASK_INDEX_CHARACTER );
        }

        _character = character;
        _character.RegistParameterPresenter( this );

        _character.gameObject.SetActive( true );
        _characterCamera?.AssignCharacter( character, layerMaskIndex );

        // 背景色を反映(resolver未設定の画面では何もしない)
        ApplyBackgroundColor( character );

        // キャラクターのパラメータを反映
        Refresh();
    }

    /// <summary>
    /// 表示中のキャラクターのレイヤーを、このウィンドウのカメラに映るレイヤーへ再設定します。
    /// 他の処理(GridCursor.Unbind等)によってレイヤーが既定に戻された場合に使用します。
    /// AssignCharacterと異なり、キャラクターのアクティブ状態やパラメータ表示には触れません。
    /// </summary>
    public void RestoreCharacterLayer()
    {
        if( null == _character ) { return; }

        _characterCamera?.AssignCharacter( _character, _layerMaskIndex );
    }

    /// <summary>
    /// SetBackgroundColorResolverで差し込まれた処理を使って背景色を適用します。
    /// パネル本体だけでなく、各SkillBoxUIの背景にも同じ色を反映します。
    /// </summary>
    private void ApplyBackgroundColor( Character character )
    {
        if( null == _backgroundColorResolver ) { return; }

        var color = _backgroundColorResolver( character );

        if( null != _parameterUI.Background )
        {
            _parameterUI.Background.color = color;
        }

        foreach( var skillBox in _parameterUI.SkillBoxes )
        {
            skillBox.SetBaseColor( color );
        }
    }

    /// <summary>
    /// 表示中の3Dモデルをスライドさせながらキャラクターを切り替えます(数値パラメータは即時反映)。
    /// カメラ未使用(isNeedCamera:false)、またはIncomingTargetImage未設定の画面では
    /// AssignCharacterと同じ即時切替になります。
    /// </summary>
    /// <param name="direction">
    /// 切替前(fromCharacter)のモデルが移動していく向き。RIGHTなら現在のモデルが右へ、
    /// 次のモデルが左から入ってくる。LEFTならその逆。
    /// </param>
    public void AssignCharacterWithSlide( Character fromCharacter, Character toCharacter, int layerMaskIndex, SlideDirection direction )
    {
        if( null == _characterCamera || null == _parameterUI.IncomingTargetImage )
        {
            AssignCharacter( toCharacter, layerMaskIndex );
            return;
        }

        EnsureIncomingCharacterCamera();

        _slideOutgoingCharacter = fromCharacter;
        _isPortraitSliding      = true;
        _slideDirection         = direction;
        _slideElapsed           = 0f;
        _slideDuration          = Constants.CHARACTER_PARAM_PORTRAIT_SLIDE_DURATION;

        // 数値パラメータ・レイヤー・カーソル対象は即座に切り替える(3Dモデルの表示のみアニメーションさせる)
        if( null != _character && _character != toCharacter )
        {
            _character.gameObject.SetLayerRecursively( Constants.LAYER_MASK_INDEX_CHARACTER );
        }
        _character = toCharacter;
        _character.RegistParameterPresenter( this );
        _character.gameObject.SetActive( true );

        // 背景色を反映(resolver未設定の画面では何もしない)
        ApplyBackgroundColor( toCharacter );

        _incomingCharacterCamera.AssignCharacter( toCharacter, layerMaskIndex );

        float width = _parameterUI.TargetImage.rectTransform.rect.width;
        float sign  = ( direction == SlideDirection.RIGHT ) ? 1f : -1f;
        _parameterUI.TargetImage.rectTransform.anchoredPosition         = Vector2.zero;
        _parameterUI.IncomingTargetImage.gameObject.SetActive( true );
        _parameterUI.IncomingTargetImage.rectTransform.anchoredPosition = new Vector2( -sign * width, 0f );

        Refresh();
    }

    private void EnsureIncomingCharacterCamera()
    {
        if( null != _incomingCharacterCamera ) { return; }

        LazyInject.GetOrCreate( ref _incomingCharacterCamera, () => _hierarchyBld.InstantiateWithDiContainer<CharacterCamera>( false ) );
        _incomingCharacterCamera.Setup( _parameterUI.gameObject, "CharacterParameterCameraIncoming" );

        var layerToName = LayerMask.LayerToName( _layerMaskIndex );
        _incomingCharacterCamera.Init( "CharaParamCamera_" + layerToName + "_Incoming", _layerMaskIndex, _cameraAngleY, ref _parameterUI.IncomingTargetImage );
    }

    private void UpdatePortraitSlide()
    {
        _characterCamera.Update( _slideOutgoingCharacter.CameraParam );
        _incomingCharacterCamera.Update( _character.CameraParam );

        _slideElapsed += DeltaTimeProvider.DeltaTime;
        float rawT = Mathf.Clamp01( _slideElapsed / _slideDuration );
        float t    = rawT * rawT * ( 3f - 2f * rawT );    // smoothstep

        float width = _parameterUI.TargetImage.rectTransform.rect.width;
        float sign  = ( _slideDirection == SlideDirection.RIGHT ) ? 1f : -1f;

        _parameterUI.TargetImage.rectTransform.anchoredPosition         = new Vector2( sign * width * t, 0f );
        _parameterUI.IncomingTargetImage.rectTransform.anchoredPosition = new Vector2( -sign * width * ( 1f - t ), 0f );

        if( 1f <= rawT )
        {
            CompletePortraitSlide();
        }
    }

    private void CompletePortraitSlide()
    {
        _isPortraitSliding = false;

        // 主系統(TargetImage/_characterCamera)を切替後のキャラクターへretargetし、定位置に戻す
        _characterCamera.AssignCharacter( _character, _layerMaskIndex );
        _parameterUI.TargetImage.rectTransform.anchoredPosition = Vector2.zero;

        _slideOutgoingCharacter.gameObject.SetLayerRecursively( Constants.LAYER_MASK_INDEX_CHARACTER );
        _slideOutgoingCharacter = null;

        _parameterUI.IncomingTargetImage.gameObject.SetActive( false );
    }

    public void ClearCharacter()
    {
        if( _isPortraitSliding )
        {
            _isPortraitSliding = false;
            _slideOutgoingCharacter?.gameObject.SetLayerRecursively( Constants.LAYER_MASK_INDEX_CHARACTER );
            _slideOutgoingCharacter = null;
            _parameterUI.TargetImage.rectTransform.anchoredPosition = Vector2.zero;
            _parameterUI.IncomingTargetImage?.gameObject.SetActive( false );
        }

        if( null != _character )
        {
            _character.gameObject.SetLayerRecursively( Constants.LAYER_MASK_INDEX_CHARACTER );
            _character = null;
        }

        SetActive( false );
    }

    public void SetSkillBoxToUsing( int skillIndex )
    {
        _parameterUI.SkillBoxes[skillIndex].SetUsing();
    }

    public SkillBoxUI[] GetSkillBoxes()
    {
        return _parameterUI.SkillBoxes;
    }

    /// <summary>
    /// 指定インデックスのSkillBoxUIのみをカーソルハイライト状態にします(-1で全解除)
    /// 外枠表示のみで示すため、拡大表示は行いません
    /// </summary>
    public void SetSkillBoxCursorIndex( int index )
    {
        var skillBoxes = _parameterUI.SkillBoxes;
        for( int i = 0; i < skillBoxes.Length; ++i )
        {
            skillBoxes[i].SetCursorHighlighted( i == index, scaleUp: false );
        }
    }

    /// <summary>
    /// 行動による予測のHP変動量を表示します。
    /// 予測の変動量でHPが0以下になる(倒される)場合は、敵味方に依らずウィンドウ全体を撃破予告の色味にします
    /// </summary>
    private void RenderExpectedHpChange( Character selectCharacter, in Status status )
    {
        selectCharacter.BattleParams.TmpParam.AssignExpectedHpChange( out _, out int totalHpChange );

        totalHpChange = Mathf.Clamp( totalHpChange, -status.CurHP, status.MaxHP - status.CurHP );
        if( 0 < totalHpChange )
        {
            _parameterUI.TMPDiffHPValue.text = $"+{totalHpChange}";
        }
        else if( totalHpChange < 0 )
        {
            _parameterUI.TMPDiffHPValue.text = $"{totalHpChange}";
        }
        else
        {
            // ダメージが0の場合は表示しない
            _parameterUI.TMPDiffHPValue.text = "";
        }

        // テキストの色を反映
        _parameterUI.ApplyTextColor( totalHpChange );

        _parameterUI.SetDefeatPreviewActive( totalHpChange < 0 && status.CurHP + totalHpChange <= 0 );
    }

    /// <summary>
    /// 表示中のキャラクターのパラメータを、現在の値で表示し直します(表示中のキャラクターがいない場合は何もしません)
    /// </summary>
    public void Refresh()
    {
        if( null == _character ) { return; }

        RefreshParamRender( _character, _character.GetStatusRef, _character.BattleParams.ModifiedParam );
    }

    public void RefreshParamRender( Character selectCharacter, in Status status, in ModifiedParameter modifiedParam )
    {
        // 以前に表示していたキャラクターからの更新で、表示中の別のキャラクターの内容を書き換えない
        if( !IsShowing( selectCharacter ) ) { return; }

        var skillUsePlan = GetSkillUsePlan( selectCharacter );
        Debug.Assert( skillUsePlan.gaugeConsumption <= status.CurSkillGauge );

        _parameterUI.TMPMaxHPValue.text         = $"{status.MaxHP}";
        _parameterUI.TMPCurHPValue.text         = $"{status.CurHP}";
        RenderAtkDefValues( selectCharacter, status );
        _parameterUI.TMPMovValue.text           = $"{status.moveRange}";
        _parameterUI.TMPJmpValue.text           = $"{status.jumpForce}";

        if( null != _parameterUI.TMPLevelValue )
        {
            _parameterUI.TMPLevelValue.text = $"{status.Level}";
        }

        if( null != _parameterUI.TMPExpValue )
        {
            _parameterUI.TMPExpValue.text = LevelExpData.IsMaxLevel( status.Level )
                ? "MAX"
                : $"{LevelExpData.GetExpToNextLevel( status.Level, status.Exp )} Exp";
        }

        if( null != _parameterUI.TMPStatusPointValue )
        {
            _parameterUI.TMPStatusPointValue.text = $"{status.StatusPoint}";
        }

        // 一時的なスキル効果による補正のみを「+ X」で示す(パッシブスキルと士気による補正は、能力値側(RenderAtkDefValues)で示す)
        var battleParams = selectCharacter.BattleParams;
        int passiveAtk = BattleParameters.CalculatePassiveModifiedAtk( status );
        int passiveDef = BattleParameters.CalculatePassiveModifiedDef( status );
        RenderAddValue( _parameterUI.TMPAddAtkValue, modifiedParam.Atk - passiveAtk - battleParams.CalculateMoraleModifiedAtk( status ) );
        RenderAddValue( _parameterUI.TMPAddDefValue, modifiedParam.Def - passiveDef - battleParams.CalculateMoraleModifiedDef( status ) );

        _parameterUI.SetSkillGaugeRecoveryValue( status.recoverySkillGauge, modifiedParam.recoverySkillGauge );

        RenderExpectedHpChange( selectCharacter, status );

        // スキルゲージの表示
        for( int i = 0; i < Constants.SKILL_GAUGE_MAX; ++i )
        {
            var elem = _skillGaugeElems[i];

            if( i <= status.EffectiveMaxSkillGauge - 1 )
            {
                elem.gameObject.SetActive( true );

                if( i <= status.CurSkillGauge - 1 )
                {
                    elem.color = Color.green;

                    // スキルゲージ使用時の点滅開始(連携としての上乗せ分も含む)
                    if( IsValidBlinkGaugeElement( i, status.CurSkillGauge, skillUsePlan.gaugeConsumption + skillUsePlan.cooperativeSurcharge ) )
                    {
                        _blinkingElapsedTime = 0f;
                    }
                }
                else
                {
                    elem.color = Color.gray;
                }
            }
            else
            {
                elem.gameObject.SetActive( false );
            }
        }

        // スキルボックスUIの表示
        for( int i = 0; i < Constants.EQUIPABLE_ACTIVE_SKILL_MAX_NUM; ++i )
        {
            _parameterUI.SkillBoxes[i].ApplySkill( selectCharacter, i );
            _parameterUI.SkillBoxes[i].SetUseableOrNot( selectCharacter.BattleParams.TmpParam.IsUseableSkill[i] );
            _parameterUI.SkillBoxes[i].SetFlickEnabled( skillUsePlan.toggledOn[i] );
        }
    }

    private void UpdateParamRender( Character selectCharacter, in Status status, in ModifiedParameter modifiedParam, in SkillModifiedParameter skillParam )
    {
        var skillUsePlan = GetSkillUsePlan( selectCharacter );
        _parameterUI.TMPMaxHPValue.text = $"{status.MaxHP}";
        _parameterUI.TMPCurHPValue.text = $"{status.CurHP}";
        RenderAtkDefValues( selectCharacter, status );
        _parameterUI.TMPMovValue.text   = $"{status.moveRange}";
        _parameterUI.TMPJmpValue.text   = $"{status.jumpForce}";

        RenderExpectedHpChange( selectCharacter, status );

        // スキルゲージの点滅の経過時間は、点滅しているゲージの数によらず1フレームにつき1回だけ進める
        // (ゲージ1つごとに進めると、点滅するゲージが多いほど(連携の上乗せ分を含む場合等)点滅が速くなり、ゲージ間で明るさもずれるため)
        _blinkingElapsedTime += DeltaTimeProvider.DeltaTime;
        _alpha = Mathf.PingPong( _blinkingElapsedTime / _blinkingDuration, 1.0f );

        // スキルゲージの表示
        for( int i = 0; i < Constants.SKILL_GAUGE_MAX; ++i )
        {
            var elem = _skillGaugeElems[i];

            if( i <= status.EffectiveMaxSkillGauge - 1 )
            {
                if( i <= status.CurSkillGauge - 1 )
                {
                    // スキルゲージ使用時は点滅させる
                    if( IsValidBlinkGaugeElement( i, status.CurSkillGauge, skillUsePlan.gaugeConsumption ) )
                    {
                        elem.color  = new Color( 0, 1, 0, _alpha );
                    }
                    // 連携としての上乗せ分は、通常の消費分と見分けられるよう別の色で点滅させる
                    else if( IsValidBlinkGaugeElement( i, status.CurSkillGauge, skillUsePlan.gaugeConsumption + skillUsePlan.cooperativeSurcharge ) )
                    {
                        var color   = CooperativeColorConfig.Instance?.ThemeColor ?? Color.blue;
                        elem.color  = new Color( color.r, color.g, color.b, _alpha );
                    }
                    else
                    {
                        elem.color = Color.green;
                    }
                }
            }
        }

        // スキルボックスUIの表示
        for( int i = 0; i < Constants.EQUIPABLE_ACTIVE_SKILL_MAX_NUM; ++i )
        {
            _parameterUI.SkillBoxes[i].UpdateImageFlick();
        }
    }

    /// <summary>
    /// 攻撃力・防御力を表示します。装備中のパッシブスキルによる補正がかかっている場合は、補正込みの値を
    /// 補正がかかっていることを示す文字色で表示します(パッシブスキル分は「+ X」の表示には含めません)。
    /// 士気による補正がかかっている場合は、「補正後の値(補正値)」の形式で表示します。
    /// </summary>
    private void RenderAtkDefValues( Character selectCharacter, in Status status )
    {
        int passiveAtk = BattleParameters.CalculatePassiveModifiedAtk( status );
        int passiveDef = BattleParameters.CalculatePassiveModifiedDef( status );

        _parameterUI.SetAtkValue( status.Atk + passiveAtk, selectCharacter.BattleParams.CalculateMoraleModifiedAtk( status ), passiveAtk != 0 );
        _parameterUI.SetDefValue( status.Def + passiveDef, selectCharacter.BattleParams.CalculateMoraleModifiedDef( status ), passiveDef != 0 );
    }

    /// <summary>
    /// 補正値(一時的なスキル効果分)を「+ X」/「- X」の形式で表示します。補正が無い場合は非表示にします。
    /// </summary>
    private void RenderAddValue( TMPro.TextMeshProUGUI text, int addValue )
    {
        if( null == text ) { return; }

        text.text   = ( addValue < 0 ) ? $"- {-addValue}" : $"+ {addValue}";
        text.color  = _parameterUI.GetModifierColor( addValue );
        text.gameObject.SetActive( addValue != 0 );
    }

    private bool IsValidBlinkGaugeElement( int elemIndex, int currentSkillGauge, int skillGaugeConsumption )
    {
        return ( currentSkillGauge - skillGaugeConsumption ) <= elemIndex;
    }
}

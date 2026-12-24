using Frontier.Entities;
using Frontier.UI;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// キャラクター頭上に常時表示するHPゲージです。
/// 角丸の黒い下地(Background)の上に、キャラクタータグに応じた色のグラデーション付きゲージバー(Fill)を重ね、
/// Fillのwidthを現在HP割合に応じて変化させることでHPを表現します。
/// FillはBackgroundよりわずかに小さいサイズで生成するため、満タン時も下地の黒が縁に少しだけ見えます。
/// また、攻撃対象選択中はSetPredictedDamage()で予測ダメージ分の範囲を表示できます。
/// Fill自体は減少後のHP位置まで静的に縮め、その手前の「減少分」の範囲にはFillと同色の
/// 別Imageを重ねてアルファ値を点滅させることで、伸縮ではなくフェードで減少量を表現します。
/// 予測ダメージで対象のHPが0以下になる場合は、撃破確定アイコン(赤いバッジ+
/// ばってん目のドクロ、Assets/Game/Textures/UI/DefeatIcon.png)を表示します。
/// 加えて、対象が暫定的に移動している間は、ゲージの上部に暫定移動アイコン(丸いバッジ+折り返し矢印)を表示します。
/// こちらは生死に関わる情報ではないため、ゲージには連ねず離して配置します。
/// 撃破確定アイコンと状態異常のアイコンは、ゲージの左隣(ゲージに重ならない位置)の同じ枠(StatusEffectIconView)に表示し、
/// 複数ある場合は一定時間おきに切り替えます(撃破確定アイコンは先頭に置き、表示され始めた時点で最初に見せます)。
/// この枠は、他のキャラクターのHPゲージよりも手前に描画するため、HPゲージの子ではなく別の親に配置されたものを
/// AttachStatusEffectIcon()で受け取り、位置と表示・非表示をこのHPゲージに追従させます。
/// </summary>
public class CharacterHpGaugeUI : UiMonoBehaviour
{
    [Header( "撃破確定アイコン" )]
    [Tooltip( "予測ダメージで倒せる場合に、状態異常アイコンと同じ枠に表示するアイコン。赤い丸の下地を含む画像のため、共通の下地は重ねません" )]
    [SerializeField] private Sprite _defeatIconSprite;

    [Header( "暫定移動アイコン" )]
    [Tooltip( "移動が確定していない(キャンセルで移動前に戻せる)キャラクターの頭上に表示するアイコン。" +
              "HPゲージの子オブジェクトとして配置し、位置・大きさ・画像・明滅アニメーションはオブジェクト側で設定します" )]
    [SerializeField] private GameObject _provisionalMoveIcon;

    [Header( "予約の攻撃対象マーカー" )]
    [Tooltip( "味方が予約したスキル攻撃の攻撃対象となっているキャラクターに表示するマーカー。" +
              "HPゲージの子オブジェクトとして配置し、位置・大きさ・画像はオブジェクト側で設定します" )]
    [SerializeField] private GameObject _reservationTargetMarker;
    [Tooltip( "攻撃対象としている予約の件数を表示するテキスト(マーカーの子)。件数が2件以上の場合のみ表示します" )]
    [SerializeField] private TMPro.TMP_Text _reservationTargetCountText;
    [Tooltip( "件数の表示形式({0}に件数が入ります)" )]
    [SerializeField] private string _reservationTargetCountFormat = "×{0}";
    [Tooltip( "連携の予約が人数の上限に達した場合に、上記のマーカーの代わりに表示するマーカー(件数は表示しません)。" +
              "HPゲージの子オブジェクトとして配置し、位置・大きさ・画像はオブジェクト側で設定します" )]
    [SerializeField] private GameObject _reservationTargetMaxMarker;

    private CharacterFollowUiPlacer _placer;            // 戦闘UI上での位置・大きさを求める
    private RectTransform _selfRectTransform;
    private Image _fillImage;
    private Image _predictedDamageImage;
    private int _predictedDamageAmount;
    private StatusEffectIconView _statusEffectIcon;     // 付与されている状態異常・撃破確定のアイコンを表示する枠(別の親に配置される)
    private Vector3 _statusEffectIconOffset;            // このHPゲージのローカル座標系における、上記の枠の位置
    private Vector3 _statusEffectIconBaseScale;         // 上記の枠の等倍時の大きさ(カメラのズームに合わせた伸縮の基準)
    private bool _isProvisionalMoveIconVisible = true;  // 既定は表示可。操作中のキャラクターのみ一時的に不可とされる
    public Character TargetCharacter { get; private set; }

    /// <summary>
    /// 背景・前景バーの子Imageを生成します。
    /// 戦闘UI(BattleUI)自体が非アクティブな間はSetActive(true)を呼んでもAwake()が発火しないため、
    /// Awake()には頼らずShowFor()から明示的に呼び出します。
    /// </summary>
    private void EnsureBuilt()
    {
        if( _fillImage != null ) { return; }

        _selfRectTransform = GetComponent<RectTransform>();
        _selfRectTransform.sizeDelta = new Vector2( Constants.HP_GAUGE_WIDTH, Constants.HP_GAUGE_HEIGHT );

        // 下地(黒、角丸のみ。グラデーションなし)
        CreateBackgroundImage();

        // ゲージバー(角丸+グラデーション。下地に対してHP_GAUGE_FILL_SIZE_RATIO倍のサイズで中央に配置することで、
        // 満タン時も下地の黒縁がわずかに見えるようにする
        _fillImage = CreateFillImage();

        // 予測ダメージ表示(Fillの子とすることで、Fillの見た目上のサイズ=MaxHP幅を基準にした0〜1の割合で
        // そのままアンカーを指定できる。Image.Type.Filledによる描画クロップは子オブジェクトのRectTransform
        // 計算には影響しないため、Fillのfillamountを縮めた状態でもこの子は正しい位置に描画される)
        _predictedDamageImage = CreatePredictedDamageImage();
    }

    void Update()
    {
        if( TargetCharacter == null )
        {
            SetActive( false );
            return;
        }

        var worldPos = TargetCharacter.transform.position + Vector3.up * Constants.HP_GAUGE_WORLD_OFFSET_Y;
        _selfRectTransform.localPosition = _placer.WorldToLocal( worldPos );
        _selfRectTransform.localScale    = Vector3.one * _placer.FollowScale;   // 子(暫定移動アイコン・予約の攻撃対象マーカー)も合わせて伸縮する
        UpdateStatusEffectIconPosition();

        var status = TargetCharacter.GetStatusRef;
        float curRatio = ( status.MaxHP <= 0 ) ? 0f : ( float ) status.CurHP / status.MaxHP;

        UpdatePredictedDamageDisplay( curRatio, status.MaxHP );
        UpdateProvisionalMoveIcon();
    }

    /// <summary>
    /// 対象キャラクターが暫定的に移動している(移動が確定していない)間のみ、暫定移動アイコンを表示します。
    /// アイコンの見た目・位置・明滅はオブジェクト側の設定に委ね、ここでは表示・非表示の切り替えのみを行います。
    /// </summary>
    private void UpdateProvisionalMoveIcon()
    {
        if( null == _provisionalMoveIcon ) { return; }

        bool isShown = _isProvisionalMoveIconVisible && ( TargetCharacter is Player player ) && player.IsProvisionallyMoved();
        if( _provisionalMoveIcon.activeSelf != isShown )
        {
            _provisionalMoveIcon.SetActive( isShown );
        }
    }

    /// <summary>
    /// 暫定移動アイコンの表示可否を設定します。
    /// 許可されている間のみ、対象キャラクターが暫定移動中であればアイコンを表示します
    /// (このキャラクターをコマンド操作している間など、表示が操作の妨げになる場面で一時的に非表示にするために使用します)。
    /// </summary>
    public void SetProvisionalMoveIconVisible( bool isVisible )
    {
        _isProvisionalMoveIconVisible = isVisible;
    }

    /// <summary>
    /// 状態異常・撃破確定のアイコンを表示する枠を設定します。
    /// 枠は他のキャラクターのHPゲージよりも手前に描画するため別の親に配置されており、位置と表示・非表示をこのHPゲージに追従させます
    /// </summary>
    /// <param name="icon">アイコンを表示する枠</param>
    /// <param name="offset">このHPゲージのローカル座標系における枠の位置</param>
    public void AttachStatusEffectIcon( StatusEffectIconView icon, Vector3 offset )
    {
        _statusEffectIcon           = icon;
        _statusEffectIconOffset     = offset;
        _statusEffectIconBaseScale  = icon.transform.localScale;
        _statusEffectIcon.gameObject.SetActive( gameObject.activeSelf );
        UpdateStatusEffectIconPosition();
    }

    private void UpdateStatusEffectIconPosition()
    {
        if( _statusEffectIcon == null ) { return; }

        // 枠はHPゲージの子ではないため、位置(TransformPointによりHPゲージの伸縮も反映される)に加え、大きさも合わせる
        _statusEffectIcon.transform.position   = transform.TransformPoint( _statusEffectIconOffset );
        _statusEffectIcon.transform.localScale = _statusEffectIconBaseScale * _placer.FollowScale;
    }

    /// <summary>
    /// HPゲージの表示・非表示を切り替えます。状態異常アイコンの枠も合わせて切り替えます
    /// </summary>
    public void SetActive( bool isActive )
    {
        gameObject.SetActive( isActive );
        if( _statusEffectIcon != null ) { _statusEffectIcon.gameObject.SetActive( isActive ); }
    }

    /// <summary>
    /// 予測ダメージが設定されている場合、Fill自体は減少後のHP位置まで静的に縮め、
    /// その手前の「減少分」の範囲にFillと同色の別Imageを重ねてアルファ値を点滅させます。
    /// (伸縮ではなく、フェードで減少量を表現するため)
    /// </summary>
    private void UpdatePredictedDamageDisplay( float curRatio, int maxHp )
    {
        if( _predictedDamageAmount <= 0 || maxHp <= 0 )
        {
            _fillImage.fillAmount = curRatio;
            _predictedDamageImage.gameObject.SetActive( false );
            SetDefeatIconActive( false );
            return;
        }

        float lossRatio      = Mathf.Clamp01( ( float ) _predictedDamageAmount / maxHp );
        float retractedRatio = Mathf.Max( 0f, curRatio - lossRatio );

        _fillImage.fillAmount = retractedRatio;

        var rect = ( RectTransform ) _predictedDamageImage.transform;
        rect.anchorMin = new Vector2( retractedRatio, 0f );
        rect.anchorMax = new Vector2( curRatio, 1f );

        var color = _fillImage.color;
        color.a = Mathf.PingPong( Time.time * Constants.HP_GAUGE_PREDICTED_DAMAGE_BLINK_SPEED, 1f );
        _predictedDamageImage.color = color;

        _predictedDamageImage.gameObject.SetActive( true );

        // 予測ダメージで対象のHPが0以下になる(倒せる)場合は、撃破確定アイコンを表示する
        bool isLethal = TargetCharacter.GetStatusRef.CurHP <= _predictedDamageAmount;
        SetDefeatIconActive( isLethal );
    }

    /// <summary>
    /// 撃破確定アイコンの表示を切り替えます。状態異常のアイコンと同じ枠の先頭に加え、時間経過で交互に表示します
    /// </summary>
    private void SetDefeatIconActive( bool isActive )
    {
        if( _statusEffectIcon != null ) { _statusEffectIcon.SetLeadingIcon( isActive ? _defeatIconSprite : null ); }
    }

    /// <summary>
    /// 味方が予約したスキル攻撃のうち、このキャラクターを攻撃対象としている件数を設定します。
    /// 1件以上でマーカーを表示し、2件以上の場合は件数も表示します。連携の人数の上限に達している場合は、専用のマーカーを代わりに表示します
    /// </summary>
    /// <param name="count">攻撃対象としている予約の件数</param>
    /// <param name="isReachedMax">このキャラクターを攻撃対象とする連携の予約が、人数の上限に達しているか</param>
    public void SetReservationTargetCount( int count, bool isReachedMax )
    {
        if( null == _reservationTargetMarker ) { return; }

        bool isMaxShown = 0 < count && isReachedMax && null != _reservationTargetMaxMarker;
        if( null != _reservationTargetMaxMarker ) { _reservationTargetMaxMarker.SetActive( isMaxShown ); }

        bool isShown = 0 < count && !isMaxShown;
        if( _reservationTargetMarker.activeSelf != isShown ) { _reservationTargetMarker.SetActive( isShown ); }

        if( null == _reservationTargetCountText ) { return; }

        bool isCountShown = 2 <= count;
        _reservationTargetCountText.gameObject.SetActive( isCountShown );
        if( isCountShown ) { _reservationTargetCountText.text = string.Format( _reservationTargetCountFormat, count ); }
    }

    /// <summary>
    /// 表示する状態異常のアイコンを設定します。空の場合は表示しません
    /// </summary>
    /// <param name="icons">表示するアイコン(複数の場合はこの順に切り替えます)</param>
    /// <param name="switchInterval">アイコンを切り替える間隔(秒)</param>
    public void SetStatusEffectIcons( IReadOnlyList<Sprite> icons, float switchInterval )
    {
        if( _statusEffectIcon != null ) { _statusEffectIcon.SetIcons( icons, switchInterval ); }
    }

    private void CreateBackgroundImage()
    {
        var go = new GameObject( "Background", typeof( RectTransform ), typeof( Image ) );
        go.transform.SetParent( transform, false );

        var rect = ( RectTransform ) go.transform;
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;

        int w = Mathf.RoundToInt( Constants.HP_GAUGE_WIDTH );
        int h = Mathf.RoundToInt( Constants.HP_GAUGE_HEIGHT );

        var image = go.GetComponent<Image>();
        image.sprite         = CreateRoundedRectSprite( w, h, h * Constants.HP_GAUGE_CORNER_RADIUS_RATIO, false );
        image.color          = Color.black;
        image.raycastTarget  = false;
    }

    private Image CreateFillImage()
    {
        var go = new GameObject( "Fill", typeof( RectTransform ), typeof( Image ) );
        go.transform.SetParent( transform, false );

        int bgW = Mathf.RoundToInt( Constants.HP_GAUGE_WIDTH );
        int bgH = Mathf.RoundToInt( Constants.HP_GAUGE_HEIGHT );

        // 下地よりひと回り小さいサイズ(HP_GAUGE_FILL_SIZE_RATIO倍)で中央に配置する。
        // ゲージの高さは元々小さいため、比率通りの余白を四捨五入すると縦方向の差が0pxに潰れてしまう場合がある。
        // そのため、縦横それぞれ最低1pxの余白を保証した上で、その実ピクセル比率をそのままRectTransformのアンカーにも反映する
        // (テクスチャの見た目とRectTransformの実表示サイズを一致させ、引き伸ばしによる歪みを防ぐ)
        int marginW = Mathf.Max( 1, Mathf.RoundToInt( bgW * ( 1f - Constants.HP_GAUGE_FILL_SIZE_RATIO ) * 0.5f ) );
        int marginH = Mathf.Max( 1, Mathf.RoundToInt( bgH * ( 1f - Constants.HP_GAUGE_FILL_SIZE_RATIO ) * 0.5f ) );
        int w = Mathf.Max( 1, bgW - marginW * 2 );
        int h = Mathf.Max( 1, bgH - marginH * 2 );

        float insetX = ( float ) marginW / bgW;
        float insetY = ( float ) marginH / bgH;
        var rect = ( RectTransform ) go.transform;
        rect.anchorMin = new Vector2( insetX, insetY );
        rect.anchorMax = new Vector2( 1f - insetX, 1f - insetY );
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;

        var image = go.GetComponent<Image>();
        image.sprite         = CreateRoundedRectSprite( w, h, h * Constants.HP_GAUGE_CORNER_RADIUS_RATIO, true );
        image.type           = Image.Type.Filled;
        image.fillMethod     = Image.FillMethod.Horizontal;
        image.fillOrigin     = ( int ) Image.OriginHorizontal.Left;
        image.raycastTarget  = false;
        return image;
    }

    /// <summary>
    /// 予測ダメージ表示用のImageを、Fillの子として生成します。
    /// 角丸・グラデーションは付けず単色とし(狭い範囲に引き伸ばすと角丸が歪むため)、
    /// アンカーと色のアルファ値はUpdatePredictedDamageDisplay()で毎フレーム更新します。
    /// </summary>
    private Image CreatePredictedDamageImage()
    {
        var go = new GameObject( "PredictedDamage", typeof( RectTransform ), typeof( Image ) );
        go.transform.SetParent( _fillImage.transform, false );

        var rect = ( RectTransform ) go.transform;
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.zero;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;

        var image = go.GetComponent<Image>();
        image.raycastTarget  = false;
        image.gameObject.SetActive( false );
        return image;
    }

    /// <summary>
    /// 角丸矩形のアルファマスクを持つスプライトをランタイム生成します。
    /// gradientがtrueの場合、上を明るく下を暗くしたわずかなグラデーションもRGBに焼き込みます
    /// (Image.colorで色を乗算した際に、色付きのグラデーションとして見えるようにするため)。
    /// Image.Type.FilledはSpriteが未設定だとfillAmountを無視して全面描画されてしまうため必須。
    /// </summary>
    private static Sprite CreateRoundedRectSprite( int width, int height, float radius, bool gradient )
    {
        width  = Mathf.Max( width,  1 );
        height = Mathf.Max( height, 1 );

        var texture = new Texture2D( width, height, TextureFormat.RGBA32, false );
        texture.wrapMode   = TextureWrapMode.Clamp;
        texture.filterMode = FilterMode.Bilinear;

        var pixels = new Color32[width * height];
        for( int y = 0; y < height; ++y )
        {
            float t         = ( height <= 1 ) ? 1f : ( float ) y / ( height - 1 ); // 0=下端、1=上端
            float luminance = gradient ? Mathf.Lerp( 0.72f, 1f, t ) : 1f;
            byte  v         = ( byte ) Mathf.RoundToInt( luminance * 255f );

            for( int x = 0; x < width; ++x )
            {
                float px = x + 0.5f;
                float py = y + 0.5f;
                // 角丸矩形の符号付き距離場(コア矩形上の最近傍点との距離)を利用したアンチエイリアス付きマスク
                float cx   = Mathf.Clamp( px, radius, width  - radius );
                float cy   = Mathf.Clamp( py, radius, height - radius );
                float dist = Mathf.Sqrt( ( px - cx ) * ( px - cx ) + ( py - cy ) * ( py - cy ) );
                float alpha = Mathf.Clamp01( radius - dist + 0.5f );

                pixels[y * width + x] = new Color32( v, v, v, ( byte ) Mathf.RoundToInt( alpha * 255f ) );
            }
        }

        texture.SetPixels32( pixels );
        texture.Apply();

        return Sprite.Create( texture, new Rect( 0f, 0f, width, height ), new Vector2( 0.5f, 0.5f ) );
    }

    /// <summary>
    /// 初期化します
    /// </summary>
    /// <param name="placer">戦闘UI上での位置・大きさを求めるクラス</param>
    public void Init( CharacterFollowUiPlacer placer )
    {
        _placer = placer;
    }

    /// <summary>
    /// 対象キャラクターを設定し、キャラクタータグに応じたゲージ色を適用した上で表示します
    /// </summary>
    /// <param name="chara">表示対象のキャラクター</param>
    public void ShowFor( Character chara )
    {
        EnsureBuilt();

        TargetCharacter   = chara;
        _fillImage.color  = GetGaugeColor( chara.GetStatusRef.characterTag );
        SetActive( true );
    }

    /// <summary>
    /// HPゲージを明示的に非表示にします
    /// </summary>
    public void Hide()
    {
        TargetCharacter = null;
        SetActive( false );
    }

    /// <summary>
    /// 予測ダメージ分の点滅表示を設定します。攻撃対象選択中、対象キャラクターに対して呼び出してください。
    /// </summary>
    /// <param name="amount">予測ダメージ量(HP減少量)。0以下の場合は点滅を行いません</param>
    public void SetPredictedDamage( int amount )
    {
        _predictedDamageAmount = Mathf.Max( 0, amount );
    }

    /// <summary>
    /// 予測ダメージ分の点滅表示を解除します
    /// </summary>
    public void ClearPredictedDamage()
    {
        _predictedDamageAmount = 0;
    }

    /// <summary>
    /// キャラクタータグに応じたゲージの色を取得します
    /// </summary>
    private static Color GetGaugeColor( CHARACTER_TAG tag )
    {
        switch( tag )
        {
            case CHARACTER_TAG.PLAYER: return Constants.HP_GAUGE_COLOR_PLAYER;
            case CHARACTER_TAG.ENEMY:  return Constants.HP_GAUGE_COLOR_ENEMY;
            case CHARACTER_TAG.OTHER:  return Constants.HP_GAUGE_COLOR_OTHER;
            default:                   return Color.white;
        }
    }
}

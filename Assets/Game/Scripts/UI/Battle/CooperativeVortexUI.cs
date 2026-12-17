using Frontier.Entities;
using Frontier.UI;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 連携演出において、キャラクターの画面上の位置(2Dカメラ座標)に渦巻きエフェクトを表示するUIです。
/// Play() で表示を開始し、指定時間をかけて縮小しながら自動的に非表示になります。
/// 縮小の終盤(開始時の大きさに対する割合が指定値を下回ってから)は、徐々に透明にしながら消えます。
/// 表示位置はキャラクターのモデルの中心です。
/// </summary>
public class CooperativeVortexUI : UiMonoBehaviour
{
    [SerializeField] private float _rotationSpeed = 280f;   // 縮小中の回転速度(度/秒)
    [Tooltip( "開始時の大きさに対する割合がこの値を下回ったら、透明にし始めます(大きさが0になる時点で完全に透明になります)" )]
    [SerializeField, Range( 0.01f, 1f )] private float _fadeStartScaleRate = 0.2f;

    private CharacterFollowUiPlacer _placer;    // 戦闘UI上での位置・大きさを求める
    private RectTransform _selfRectTransform;
    private Graphic _graphic;                   // 透明度を変える対象
    private float _duration = -1f;
    private float _elapsed;
    private float _initialScale = 1f;
    public Character TargetCharacter { get; set; }

    void Update()
    {
        if( TargetCharacter == null ) { return; }

        _selfRectTransform.localPosition = _placer.WorldToLocal( TargetCharacter.GetModelCenterPosition() );

        if( _duration > 0f )
        {
            _elapsed += Time.deltaTime;
            float rate = Mathf.Clamp01( _elapsed / _duration );
            float scaleRate = 1f - rate;    // 開始時の大きさに対する割合
            _selfRectTransform.localScale = Vector3.one * ( _initialScale * scaleRate * _placer.FollowScale );
            SetAlpha( Mathf.Clamp01( scaleRate / _fadeStartScaleRate ) );
            _selfRectTransform.Rotate( 0f, 0f, _rotationSpeed * Time.deltaTime );

            if( rate >= 1f ) { Hide(); }
        }
    }

    /// <summary>
    /// 初期化します
    /// </summary>
    /// <param name="placer">戦闘UI上での位置・大きさを求めるクラス</param>
    public void Init( CharacterFollowUiPlacer placer )
    {
        _placer            = placer;
        _selfRectTransform = GetComponent<RectTransform>();
        _graphic           = GetComponent<Graphic>();
    }

    /// <summary>
    /// 渦巻きエフェクトを表示します。duration 秒かけて縮小しながら回転し、経過後に自動的に非表示になります。
    /// </summary>
    /// <param name="duration">縮小にかける秒数</param>
    /// <param name="initialScale">縮小開始時の拡大率(等倍=1)</param>
    public void Play( float duration, float initialScale = 1f )
    {
        _duration     = duration;
        _elapsed      = 0f;
        _initialScale = initialScale;
        _selfRectTransform.localScale    = Vector3.one * ( initialScale * _placer.FollowScale );
        _selfRectTransform.localRotation = Quaternion.identity;
        SetAlpha( 1f );
        gameObject.SetActive( true );
    }

    /// <summary>
    /// 渦巻きエフェクトの不透明度を設定します
    /// </summary>
    private void SetAlpha( float alpha )
    {
        if( null == _graphic ) { return; }

        var color   = _graphic.color;
        color.a     = alpha;
        _graphic.color = color;
    }

    /// <summary>
    /// 渦巻きエフェクトを明示的に非表示にします
    /// </summary>
    public void Hide()
    {
        _duration = -1f;
        gameObject.SetActive( false );
    }
}

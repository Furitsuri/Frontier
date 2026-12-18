using Frontier.Entities;
using Frontier.UI;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// 連携演出中、当事者(連携の攻撃者・攻撃対象)以外の画面(ステージ・背景・他のキャラクター)を、
/// 連携のテーマカラーの色味に染めて目立たなくするカメラのエフェクトです。メインカメラに付けて使います。
/// 当事者のメッシュを別のテクスチャへ塗った範囲を除いて、画面全体を染めます(当事者は手前の物に隠れていても染めません)。
/// 染め方(色を抜く割合・明るさ等)は _tintMaterial のマテリアルで、色は連携のテーマカラー(CooperativeColorConfig)で設定します。
/// UI(HPゲージ・連携の渦等)はUIカメラで描くため、染まりません。
/// </summary>
[RequireComponent( typeof( Camera ) )]
public class CooperativeFocusTintEffect : MonoBehaviour
{
    [Tooltip( "画面を染めるマテリアル(Hidden/Frontier/CooperativeFocusTint)。色を抜く割合・明るさ等はマテリアル側で設定します" )]
    [SerializeField] private Material _tintMaterial;
    [Tooltip( "当事者の映っている範囲を書き込むシェーダー(Hidden/Frontier/CooperativeFocusMask)" )]
    [SerializeField] private Shader _maskShader;
    [Tooltip( "染め始め・染め終わりに掛ける時間(秒)" )]
    [SerializeField] private float _fadeDuration = 0.25f;

    private static readonly int MASK_TEX_ID   = Shader.PropertyToID( "_MaskTex" );
    private static readonly int FADE_ID       = Shader.PropertyToID( "_Fade" );
    private const string TINT_COLOR_PROPERTY  = "_TintColor";

    private Camera _camera;
    private Material _themedTintMaterial;       // テーマカラーを設定した複製(元のマテリアルを書き換えないため)
    private Material _maskMaterial;
    private CommandBuffer _maskCommand;
    private readonly List<Character> _focusCharacters = new List<Character>();
    private float _fade;                        // 染める度合い(0～1)
    private bool _isActive;                     // 染める状態か(falseの場合は、染まっていれば戻していき、戻り終えたら止める)

    void Awake()
    {
        _camera      = GetComponent<Camera>();
        _maskCommand = new CommandBuffer { name = "CooperativeFocusMask" };
        enabled      = false;   // 演出中以外は画面の処理を行わない
    }

    void OnDestroy()
    {
        _maskCommand?.Release();
        if( null != _themedTintMaterial ) { Destroy( _themedTintMaterial ); }
        if( null != _maskMaterial ) { Destroy( _maskMaterial ); }
    }

    /// <summary>
    /// 指定のキャラクター以外を染め始めます
    /// </summary>
    /// <param name="focusCharacters">染めずに残すキャラクター(連携の当事者)</param>
    public void Begin( IEnumerable<Character> focusCharacters )
    {
        if( null == _tintMaterial || null == _maskShader ) { return; }

        if( null == _themedTintMaterial ) { _themedTintMaterial = CooperativeColorConfig.CreateThemedMaterial( _tintMaterial, TINT_COLOR_PROPERTY ); }
        if( null == _maskMaterial ) { _maskMaterial = new Material( _maskShader ); }

        _focusCharacters.Clear();
        foreach( var chara in focusCharacters )
        {
            if( null != chara && !_focusCharacters.Contains( chara ) ) { _focusCharacters.Add( chara ); }
        }

        _isActive = true;
        enabled   = true;
    }

    /// <summary>
    /// 染めるのを止めます(染まった状態から、元の色へ戻していきます)
    /// </summary>
    public void End()
    {
        _isActive = false;
    }

    void Update()
    {
        float step = ( _fadeDuration <= 0f ) ? 1f : Time.deltaTime / _fadeDuration;
        _fade = Mathf.Clamp01( _fade + ( _isActive ? step : -step ) );

        if( !_isActive && _fade <= 0f )
        {
            _focusCharacters.Clear();
            enabled = false;
        }
    }

    private void OnRenderImage( RenderTexture source, RenderTexture destination )
    {
        if( null == _themedTintMaterial || _fade <= 0f )
        {
            Graphics.Blit( source, destination );
            return;
        }

        var mask = RenderTexture.GetTemporary( source.width, source.height, 24, RenderTextureFormat.R8 );
        DrawFocusMask( mask );

        _themedTintMaterial.SetTexture( MASK_TEX_ID, mask );
        _themedTintMaterial.SetFloat( FADE_ID, _fade );
        Graphics.Blit( source, destination, _themedTintMaterial );

        RenderTexture.ReleaseTemporary( mask );
    }

    /// <summary>
    /// 当事者のメッシュが映る範囲を、指定のテクスチャへ白で塗ります
    /// </summary>
    private void DrawFocusMask( RenderTexture mask )
    {
        _maskCommand.Clear();
        _maskCommand.SetRenderTarget( mask );
        _maskCommand.ClearRenderTarget( true, true, Color.black );
        _maskCommand.SetViewProjectionMatrices( _camera.worldToCameraMatrix, _camera.projectionMatrix );

        foreach( var chara in _focusCharacters )
        {
            if( null == chara ) { continue; }   // 倒されて破棄されたキャラクター

            foreach( var renderer in chara.GetComponentsInChildren<Renderer>() )
            {
                if( !renderer.enabled || !renderer.gameObject.activeInHierarchy ) { continue; }
                if( !( renderer is SkinnedMeshRenderer || renderer is MeshRenderer ) ) { continue; }

                int subMeshCount = renderer.sharedMaterials.Length;
                for( int i = 0; i < subMeshCount; ++i )
                {
                    _maskCommand.DrawRenderer( renderer, _maskMaterial, i );
                }
            }
        }

        Graphics.ExecuteCommandBuffer( _maskCommand );
    }
}

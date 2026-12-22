// 連携演出中、当事者(連携の攻撃者・攻撃対象)以外の画面を、連携のテーマカラーの色味に染めて目立たなくするシェーダー(CooperativeFocusTintEffect用)。
// _MaskTex が1の範囲(当事者の映っている範囲)は元の色のまま残します
Shader "Hidden/Frontier/CooperativeFocusTint"
{
    Properties
    {
        [HideInInspector] _MainTex ("Source", 2D) = "white" {}
        [HideInInspector] _MaskTex ("Mask", 2D) = "black" {}
        // 染める色。実行時に連携のテーマカラー(CooperativeColorConfig)で上書きされます
        [HideInInspector] _TintColor ("Tint Color", Color) = (0.1, 0.22, 0.62, 1)
        _Desaturation ("Desaturation (元の色を抜く割合)", Range(0, 1)) = 0.8
        _TintStrength ("Tint Strength (テーマカラーに染める割合)", Range(0, 1)) = 0.75
        _TintBrightness ("Tint Brightness (染めた色の明るさ)", Range(0, 4)) = 2.2
        _Brightness ("Brightness (全体の明るさ)", Range(0, 2)) = 0.8
        [HideInInspector] _Fade ("Fade", Range(0, 1)) = 1
    }

    SubShader
    {
        Cull Off
        ZWrite Off
        ZTest Always

        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            sampler2D _MaskTex;
            fixed4 _TintColor;
            float _Desaturation;
            float _TintStrength;
            float _TintBrightness;
            float _Brightness;
            float _Fade;

            fixed4 frag( v2f_img i ) : SV_Target
            {
                fixed4 src = tex2D( _MainTex, i.uv );
                float mask = tex2D( _MaskTex, i.uv ).r;

                float lum      = dot( src.rgb, float3( 0.299, 0.587, 0.114 ) );
                float3 base    = lerp( src.rgb, lum.xxx, _Desaturation );
                float3 tinted  = lerp( base, lum * _TintColor.rgb * _TintBrightness, _TintStrength ) * _Brightness;

                float rate = ( 1.0 - mask ) * _Fade;
                return fixed4( lerp( src.rgb, tinted, rate ), src.a );
            }
            ENDCG
        }
    }
}

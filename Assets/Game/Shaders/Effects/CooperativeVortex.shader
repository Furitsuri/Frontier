// 連携候補キャラクターの足元に表示する、回転しながら中心に吸い込まれるような渦巻き(台風状)エフェクト用シェーダー
Shader "Frontier/CooperativeVortex"
{
    Properties
    {
        // UI(Canvas/CanvasRenderer)が描画時にメインテクスチャの割り当て先を要求するためのダミー宣言(未使用)
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Color", Color) = (0.4, 1, 1, 1)
        _BladeCount ("Blade Count", Range(1, 12)) = 6
        _RotationSpeed ("Rotation Speed", Float) = 3.0
        _SpiralTightness ("Spiral Tightness", Float) = 6.0
        _BladeSharpness ("Blade Sharpness", Range(1, 8)) = 3.0
        _InnerFadeRadius ("Inner Fade Radius", Range(0, 0.5)) = 0.05
        _OuterRadius ("Outer Radius", Range(0, 0.5)) = 0.5
        _EdgeSoftness ("Edge Softness", Range(0.001, 0.3)) = 0.08
        _Intensity ("Intensity", Range(0, 5)) = 1.5
    }

    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        LOD 100

        Cull Off
        ZWrite Off
        ZTest LEqual
        Blend One One

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct appdata
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct v2f
            {
                float4 vertex : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            fixed4 _Color;
            float _BladeCount;
            float _RotationSpeed;
            float _SpiralTightness;
            float _BladeSharpness;
            float _InnerFadeRadius;
            float _OuterRadius;
            float _EdgeSoftness;
            float _Intensity;

            v2f vert(appdata v)
            {
                v2f o;
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float2 p = i.uv - 0.5;
                float r = length(p);
                float a = atan2(p.y, p.x);

                // 角度と半径を合成した位相を時間で流すことで、回転しながら中心へ吸い込まれる渦を表現する
                float spiralPhase = a * _BladeCount + r * _SpiralTightness - _Time.y * _RotationSpeed;
                float blade = pow(saturate(cos(spiralPhase) * 0.5 + 0.5), _BladeSharpness);

                float outerMask = 1.0 - smoothstep(_OuterRadius - _EdgeSoftness, _OuterRadius, r);
                float innerMask = smoothstep(0.0, _InnerFadeRadius, r);

                float alpha = blade * outerMask * innerMask * _Intensity;

                return fixed4(_Color.rgb * alpha, alpha);
            }
            ENDCG
        }
    }
}

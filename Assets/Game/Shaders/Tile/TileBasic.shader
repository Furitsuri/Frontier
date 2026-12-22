// 上面/側面でテクスチャを切り替えない、単一テクスチャのタイル用シェーダー。
// Unity 標準の Standard シェーダーと同じプロパティ名（_MainTex / _Color / _Glossiness / _Metallic）を持つため、
// Standard を使っていたマテリアルのシェーダーを差し替えても見た目の設定値がそのまま引き継がれる。
// TileStandard と同様に、カメラの注視点を遮っている間は網点状に抜く（TileOcclusionDither.cginc）。
Shader "Frontier/TileBasic"
{
    Properties
    {
        _Color ("カラー", Color) = (1,1,1,1)
        _MainTex ("テクスチャ", 2D) = "white" {}
        _Glossiness ("滑らかさ", Range(0.0, 1.0)) = 0.5
        _Metallic ("金属感", Range(0.0, 1.0)) = 0.0

        // カメラの注視点を遮っている間の抜き具合。TileOcclusionFader から書き込まれる
        [HideInInspector] _OcclusionFade ("遮蔽時の抜き具合", Range(0.0, 1.0)) = 0.0
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" }
        LOD 200

        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows
        #pragma target 3.0

        #include "TileOcclusionDither.cginc"

        sampler2D _MainTex;
        fixed4    _Color;
        half      _Glossiness;
        half      _Metallic;

        struct Input
        {
            float2 uv_MainTex;
            float4 screenPos;   // 遮蔽時のディザ抜きに使う（Surface Shader が自動設定）
            float3 worldPos;    // 遮蔽時、地面より下へ抜ける視線を判定するのに使う（Surface Shader が自動設定）
        };

        void surf( Input IN, inout SurfaceOutputStandard o )
        {
            // カメラの注視点を遮っている場合、注視点周りのピクセルを網点状に抜く
            ClipTileOcclusion( IN.screenPos, IN.worldPos );

            fixed4 c = tex2D( _MainTex, IN.uv_MainTex ) * _Color;
            o.Albedo     = c.rgb;
            o.Metallic   = _Metallic;
            o.Smoothness = _Glossiness;
            o.Alpha      = c.a;
        }
        ENDCG

        // 影はそのまま落とし、カメラの深度だけ本体と同じ網点で抜く（詳細は TileStandard.shader を参照）
        UsePass "Frontier/TileStandard/SHADOWCASTER"
    }

    FallBack "Diffuse"
}

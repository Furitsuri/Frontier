// キャラクターのモデルに重ねて描画し、ふち(視線に対して横を向いている面)を指定の色で染めるシェーダーです。
// キャラクターのマテリアルを差し替えず、レンダラーのマテリアルの末尾に追加して重ね描きします(Character.AttachOverlayMaterial)。
// 加算ではなく半透明合成のため、暗い色を指定すればふちを暗く、明るい色を指定すればふちを明るくできます。
Shader "Frontier/Character/RimLightOverlay"
{
    Properties
    {
        _RimColor ("Rim Color (ふちの色)", Color) = (0.25, 0.25, 0.28, 1)
        _RimPower ("Rim Power (大きいほどふちが細くなる)", Range( 0.5, 8 )) = 2.5
        _RimIntensity ("Rim Intensity (ふちの色の濃さ)", Range( 0, 1 )) = 0.8

        // 描画には用いない。キャラクターのマテリアルを一括で色変更・複製する処理(ゴーストの生成等)が、
        // このマテリアルにも_Color・_MainTexを設定してエラーにならないよう、受け皿としてのみ定義する
        [HideInInspector] _Color ("Color", Color) = (1, 1, 1, 1)
        [HideInInspector] _MainTex ("Texture", 2D) = "white" {}
    }

    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" }

        Pass
        {
            // 元のモデルの上に、ふちほど濃くなるよう半透明で重ねる
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Back

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            fixed4 _RimColor;
            half _RimPower;
            half _RimIntensity;

            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
            };

            struct v2f
            {
                float4 pos          : SV_POSITION;
                float3 worldNormal  : TEXCOORD0;
                float3 worldViewDir : TEXCOORD1;
            };

            v2f vert( appdata v )
            {
                v2f o;
                o.pos           = UnityObjectToClipPos( v.vertex );
                o.worldNormal   = UnityObjectToWorldNormal( v.normal );
                o.worldViewDir  = WorldSpaceViewDir( v.vertex );
                return o;
            }

            fixed4 frag( v2f i ) : SV_Target
            {
                float3 n    = normalize( i.worldNormal );
                float3 v    = normalize( i.worldViewDir );
                half rim    = pow( 1.0 - saturate( dot( n, v ) ), _RimPower );
                return fixed4( _RimColor.rgb, saturate( rim * _RimIntensity * _RimColor.a ) );
            }
            ENDCG
        }
    }
}

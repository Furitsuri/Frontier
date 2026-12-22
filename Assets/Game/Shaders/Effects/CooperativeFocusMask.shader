// 連携演出で、当事者(連携の攻撃者・攻撃対象)の映っている範囲を書き込むためのシェーダー(CooperativeFocusTintEffect用)。
// 見た目は持たず、描いた範囲を1(白)で塗るだけです
Shader "Hidden/Frontier/CooperativeFocusMask"
{
    SubShader
    {
        Tags { "RenderType" = "Opaque" }
        Cull Off
        ZWrite On
        ZTest LEqual

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            float4 vert( float4 vertex : POSITION ) : SV_POSITION
            {
                return UnityObjectToClipPos( vertex );
            }

            fixed4 frag() : SV_Target
            {
                return fixed4( 1, 1, 1, 1 );
            }
            ENDCG
        }
    }
}

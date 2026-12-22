// UI shader that blurs everything rendered BEFORE the Image using it, and covers it with a flat tint.
// Put it on a full-screen Image inside a Canvas whose sorting order sits between the UI to be blurred
// and the UI to stay sharp. The Image's color is the cover: rgb = cover color, a = how strongly it covers.
//
// Requirements / limitations:
//   - Built-in render pipeline only (GrabPass). Canvas render mode must be Screen Space - Camera
//     (GrabPass does not capture anything for Screen Space - Overlay).
//   - The blur is a separable gaussian done with two GrabPass copies of the screen, so it costs two
//     full-screen copies per frame while the Image is active. Keep it active only while needed.
//   - Only one blurred Image should be visible at a time (each pass re-grabs the whole screen).
Shader "Frontier/UI/BlurBackground"
{
    Properties
    {
        // Not used for drawing; UI Image assigns its sprite texture to _MainTex and warns when the property is missing
        [HideInInspector] _MainTex ( "Sprite Texture", 2D ) = "white" {}

        // Distance between blur taps in pixels at 1080p height (scaled with the real screen height).
        // The blur radius is about 8 taps, so 1.5 is a radius of about 12 px at 1080p. 0 = no blur (cover only).
        _BlurSize ( "Blur Tap Spacing (px @1080p)", Range( 0, 4 ) ) = 1.5
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Transparent"
            "IgnoreProjector" = "True"
            "RenderType" = "Transparent"
            "PreviewType" = "Plane"
        }

        Cull Off
        Lighting Off
        ZWrite Off
        ZTest Always
        Blend Off

        CGINCLUDE
        #include "UnityCG.cginc"

        sampler2D _GrabTexture;
        float4 _GrabTexture_TexelSize;
        float _BlurSize;

        struct appdata
        {
            float4 vertex : POSITION;
            fixed4 color  : COLOR;
        };

        struct v2f
        {
            float4 pos     : SV_POSITION;
            float4 grabPos : TEXCOORD0;
            fixed4 color   : COLOR;
        };

        v2f vert( appdata v )
        {
            v2f o;
            o.pos     = UnityObjectToClipPos( v.vertex );
            o.grabPos = ComputeGrabScreenPos( o.pos );
            o.color   = v.color;
            return o;
        }

        // 17-tap gaussian along the given direction (sigma = 4 taps).
        fixed3 Blur( float4 grabPos, float2 texelDir )
        {
            float2 uv       = grabPos.xy / grabPos.w;
            float2 stepUv   = texelDir * ( _BlurSize * ( _ScreenParams.y / 1080.0 ) );
            fixed3 sum      = 0;
            float weightSum = 0;

            for ( int k = -8; k <= 8; ++k )
            {
                float weight = exp( -( k * k ) / 32.0 );
                sum       += tex2D( _GrabTexture, uv + stepUv * k ).rgb * weight;
                weightSum += weight;
            }

            return sum / weightSum;
        }
        ENDCG

        // Pass 1: horizontal blur of the grabbed screen
        GrabPass { }
        Pass
        {
            Name "BLUR_HORIZONTAL"

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment fragHorizontal

            fixed4 fragHorizontal( v2f i ) : SV_Target
            {
                return fixed4( Blur( i.grabPos, float2( _GrabTexture_TexelSize.x, 0 ) ), 1 );
            }
            ENDCG
        }

        // Pass 2: vertical blur of the result of pass 1, then the cover tint (Image color)
        GrabPass { }
        Pass
        {
            Name "BLUR_VERTICAL_TINT"

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment fragVertical

            fixed4 fragVertical( v2f i ) : SV_Target
            {
                fixed3 blurred = Blur( i.grabPos, float2( 0, _GrabTexture_TexelSize.y ) );

                return fixed4( lerp( blurred, i.color.rgb, i.color.a ), 1 );
            }
            ENDCG
        }
    }
}

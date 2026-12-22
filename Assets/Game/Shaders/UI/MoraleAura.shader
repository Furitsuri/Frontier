// 士気レベルを表示する枠の周囲に立ち上る、炎のようなオーラのシェーダー。
// 激しさ(広がり・速さ・明るさ・火の粉等)は士気レベルごとのマテリアルで、色は陣営ごとにImageのColorで設定する。
// 枠の左半分用のImageを基準とし、右半分用はImageを左右反転(ScaleのXを-1)して使用する。
Shader "Frontier/UI/MoraleAura"
{
    Properties
    {
        // UI(Canvas/CanvasRenderer)が描画時にメインテクスチャの割り当て先を要求するためのダミー宣言(未使用)
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}

        [Header(Shape)]
        // ImageのRectTransformの大きさ(xy)と、枠の半分の幅・高さの半分(zw)。いずれもUIの座標単位
        _Layout ("Rect Width, Rect Height, Frame Half Width, Frame Half Height", Vector) = (96, 114, 52, 23)
        // 左右のオーラが混ざり合う幅の半分。Imageは枠の中央からこの分だけ反対側へはみ出させる
        _CenterBlend ("Center Blend", Float) = 10

        [Header(Flame)]
        _Reach ("Reach", Range(0, 40)) = 12
        _Speed ("Rise Speed", Range(0, 120)) = 24
        _NoiseScale ("Noise Scale", Range(0.01, 0.3)) = 0.09
        _Raggedness ("Raggedness", Range(0, 1)) = 0.6
        _Intensity ("Intensity", Range(0, 3)) = 0.8
        _CoreHeat ("Core Heat", Range(0, 1)) = 0.3
        _Flicker ("Flicker", Range(0, 1)) = 0.15

        [Header(Spark)]
        _SparkAmount ("Spark Amount", Range(0, 1)) = 0
    }

    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" }

        Cull Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend One OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct appdata
            {
                float4 vertex : POSITION;
                fixed4 color  : COLOR;
                float2 uv     : TEXCOORD0;
            };

            struct v2f
            {
                float4 vertex    : SV_POSITION;
                fixed4 color     : COLOR;
                float2 uv        : TEXCOORD0;
                float2 canvasPos : TEXCOORD1;   // 左右で同じ模様にならないよう、ノイズにはCanvas上の位置を使用する
            };

            float4 _Layout;
            float _CenterBlend;
            float _Reach;
            float _Speed;
            float _NoiseScale;
            float _Raggedness;
            float _Intensity;
            float _CoreHeat;
            float _Flicker;
            float _SparkAmount;

            v2f vert(appdata v)
            {
                v2f o;
                o.vertex    = UnityObjectToClipPos(v.vertex);
                o.color     = v.color;
                o.uv        = v.uv;
                o.canvasPos = v.vertex.xy;
                return o;
            }

            float hash(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float noise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(hash(i), hash(i + float2(1, 0)), f.x),
                            lerp(hash(i + float2(0, 1)), hash(i + float2(1, 1)), f.x), f.y);
            }

            float fbm(float2 p)
            {
                return noise(p) * 0.55 + noise(p * 2.03 + 17.1) * 0.3 + noise(p * 4.1 + 5.7) * 0.15;
            }

            // 上昇しながら瞬く火の粉。升目ごとに1粒を置き、一部の升目のみ光らせる
            float sparks(float2 pos, float time)
            {
                float2 p    = (pos - float2(0, time * _Speed * 0.8)) / 9.0;
                float2 cell = floor(p);
                float  h    = hash(cell + 3.7);
                float2 center = 0.25 + 0.5 * float2(hash(cell + 11.3), hash(cell + 29.9));
                float  size = lerp(0.07, 0.16, hash(cell + 47.1));
                float  dot_ = 1.0 - smoothstep(size * 0.3, size, length(frac(p) - center));
                float  blink = 0.6 + 0.4 * sin(time * 14.0 + h * 40.0);
                return dot_ * blink * step(1.0 - _SparkAmount * 0.55, h);
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float time    = _Time.y;
                float2 pos    = i.uv * _Layout.xy;
                float centerX = _Layout.x - _CenterBlend;

                // 枠の外周までの距離(枠の内側は0)
                float2 q = abs(pos - float2(centerX, _Layout.y * 0.5)) - _Layout.zw;
                float dist = length(max(q, 0.0));

                // 上昇するノイズで揺らした位置から炎の形を求め、場所ごとに広がりを変える
                float2 np   = i.canvasPos * _NoiseScale;
                float  rise = time * _Speed * _NoiseScale;
                float  warp = noise(np * 0.8 + float2(4.2, -rise * 0.6)) - 0.5;
                float  n    = fbm(np * float2(1.25, 0.75) + float2(warp * 1.4, -rise));
                float  reach = max(_Reach * lerp(1.0, n * 2.0, _Raggedness), 0.001);

                float flame   = saturate(1.0 - dist / reach);
                flame         = flame * flame * (3.0 - 2.0 * flame);
                float flicker = 1.0 - _Flicker * noise(float2(time * 9.0, i.canvasPos.x * 0.01));
                float power   = flame * lerp(1.0, 0.45 + n * 1.1, _Raggedness) * flicker * _Intensity;

                // Imageの端で途切れて見えないよう、枠から離れるほど消す
                float margin = min(_Layout.x - _CenterBlend - _Layout.z, _Layout.y * 0.5 - _Layout.w);
                float edge   = 1.0 - smoothstep(margin * 0.7, margin, dist);
                float spark  = sparks(i.canvasPos, time) * edge * step(0.01, dist);

                float centerFade = 1.0 - smoothstep(-_CenterBlend, _CenterBlend, pos.x - centerX);
                float inner = lerp(0.6, 1.0, step(0.01, dist));     // 枠の内側は、ローマ数字が見やすいよう弱める
                float mask  = edge * centerFade * inner * i.color.a;
                float alpha = saturate(power + spark) * mask;

                // 枠に近く激しい部分ほど、陣営の色を明るく熱した色(赤は橙～黄、青は水色)へ寄せる
                float3 hot  = saturate(i.color.rgb + float3(0.22, 0.4, 0.02));
                // (熱の強さにもノイズを掛け、激しい時に一面同じ色へ潰れず、炎の筋が見えるようにする)
                float heat  = smoothstep(0.3, 1.2, power) * lerp(0.25, 1.4, smoothstep(0.3, 0.68, n)) * _CoreHeat;
                float3 rgb  = lerp(i.color.rgb, hot, saturate(heat + spark));

                // ほぼ通常合成とし、明るい背景の上でも陣営の色が分かるようにする(わずかに加算して発光感を出す)
                return fixed4(rgb * alpha, alpha * 0.85);
            }
            ENDCG
        }
    }
}

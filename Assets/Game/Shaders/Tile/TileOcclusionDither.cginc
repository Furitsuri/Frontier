// カメラの注視点を遮っているタイルを、網点（ディザ）状にピクセルを抜くことで透けさせる処理。
// 半透明（アルファブレンド）ではなく clip() で抜くため、不透明キューのまま描画でき、
// タイル同士の前後関係や影が崩れない。
// C# 側（TileOcclusionFader）が、遮蔽中のタイルの _OcclusionFade と、全タイル共通のグローバル変数を書き込む。
#ifndef FRONTIER_TILE_OCCLUSION_DITHER_INCLUDED
#define FRONTIER_TILE_OCCLUSION_DITHER_INCLUDED

// タイルごとの抜き具合（0=抜かない, 1=最大まで抜く）。遮蔽の開始/終了時に C# 側で補間される
float  _OcclusionFade;
// タイルの足元の範囲（ワールド空間。x=最小X, y=最小Z, z=最大X, w=最大Z）と、地面の高さ。C# 側（Tile）から書き込まれる
float4 _OcclusionFootprint;
float  _OcclusionGroundY;

// 全タイル共通（Shader.SetGlobalXxx で設定）
//   xy = 注視点のビューポート座標(0〜1)
//   z  = 抜く円の半径（画面の高さに対する割合）
//   w  = 円の縁をなだらかにする幅（画面の高さに対する割合）
float4 _TileOcclusionFocus;
// 円の中心で抜くピクセルの割合（0〜1）。1 にすると完全に穴が開く
float  _TileOcclusionMaxStrength;

// 4x4 の Bayer 行列から、ピクセル位置に応じた閾値（0〜1）を返す
float TileOcclusionBayer4x4( float2 pixelPos )
{
    static const float bayer[16] =
    {
         0.0,  8.0,  2.0, 10.0,
        12.0,  4.0, 14.0,  6.0,
         3.0, 11.0,  1.0,  9.0,
        15.0,  7.0, 13.0,  5.0
    };

    uint2 p = uint2( pixelPos ) % 4;
    return ( bayer[p.y * 4 + p.x] + 0.5 ) / 16.0;
}

// カメラからこのピクセルを通る視線が、タイルの真下（地面より下）へ抜けるかを返す。
// 柱のように高いタイルの真下には床が無いため、ここを抜くとステージの下の背景が見えてしまう。
// タイルは軸に沿った直方体なので、視線が地面の高さに達した位置が足元の範囲内にあれば、地面より上で背面から抜け出ていないと判断できる。
bool IsTileOcclusionBelowGround( float3 worldPos )
{
    if( worldPos.y <= _OcclusionGroundY ) { return true; }

    float3 dir = worldPos - _WorldSpaceCameraPos;
    if( 0.0 <= dir.y ) { return false; }   // 見上げる視線は地面に達しない

    float2 groundPos = worldPos.xz + dir.xz * ( ( _OcclusionGroundY - worldPos.y ) / dir.y );
    return all( _OcclusionFootprint.xy <= groundPos ) && all( groundPos <= _OcclusionFootprint.zw );
}

// screenPos は ComputeScreenPos() の結果（w 除算前）
void ClipTileOcclusion( float4 screenPos, float3 worldPos )
{
    if( _OcclusionFade <= 0.0 ) { return; }
    if( IsTileOcclusionBelowGround( worldPos ) ) { return; }

    float2 viewportPos = screenPos.xy / max( screenPos.w, 1e-5 );
    float2 pixelPos    = viewportPos * _ScreenParams.xy;

    // 縦横比を補正し、画面上で真円になるよう距離を測る
    float2 diff   = ( viewportPos - _TileOcclusionFocus.xy ) * float2( _ScreenParams.x / _ScreenParams.y, 1.0 );
    float  dist   = length( diff );
    float  circle = 1.0 - smoothstep( _TileOcclusionFocus.z - _TileOcclusionFocus.w, _TileOcclusionFocus.z, dist );

    float strength = _OcclusionFade * circle * _TileOcclusionMaxStrength;
    clip( TileOcclusionBayer4x4( pixelPos ) - strength );
}

#endif

using System.Collections.Generic;
using UnityEngine;

namespace Frontier
{
    /// <summary>
    /// カメラの向きを変えずに、複数のキャラクターを画面内に収めるための計算をまとめたものです
    /// </summary>
    static public class CameraFraming
    {
        // 収める位置は足元の座標で渡されるため、頭上までの高さを加えて収める
        private const float ACTOR_HEIGHT = 1.5f;

        /// <summary>
        /// 指定の位置が画面上で均等に収まる注視点を返します(カメラの向きを基準とした、全ての位置を囲む範囲の中心)
        /// </summary>
        static public Vector3 CalcCenter( in Quaternion rotation, IReadOnlyList<Vector3> positions )
        {
            Quaternion toCamera = Quaternion.Inverse( rotation );

            var bounds = new Bounds( toCamera * positions[0], Vector3.zero );
            foreach( var position in positions )
            {
                bounds.Encapsulate( toCamera * position );
                bounds.Encapsulate( toCamera * ( position + Vector3.up * ACTOR_HEIGHT ) );
            }

            return rotation * bounds.center;
        }

        /// <summary>
        /// 指定の注視点で、全ての位置を画面内に収めるために必要な、注視点からの距離を返します
        /// </summary>
        /// <param name="frameRate">画面の中央から端までのうち、キャラクターを収める範囲の割合</param>
        static public float CalcRequiredDistance( Camera camera, in Quaternion rotation, IReadOnlyList<Vector3> positions, in Vector3 lookAt, float frameRate )
        {
            float tanVertical   = Mathf.Tan( camera.fieldOfView * 0.5f * Mathf.Deg2Rad ) * frameRate;
            float tanHorizontal = tanVertical * camera.aspect;

            float required = 0f;
            foreach( var position in positions )
            {
                required = Mathf.Max( required, CalcRequiredDistance( rotation, position, lookAt, tanHorizontal, tanVertical ) );
                required = Mathf.Max( required, CalcRequiredDistance( rotation, position + Vector3.up * ACTOR_HEIGHT, lookAt, tanHorizontal, tanVertical ) );
            }
            return required;
        }

        static private float CalcRequiredDistance( in Quaternion rotation, in Vector3 position, in Vector3 lookAt, float tanHorizontal, float tanVertical )
        {
            Vector3 local = Quaternion.Inverse( rotation ) * ( position - lookAt );
            return Mathf.Max( Mathf.Abs( local.x ) / tanHorizontal, Mathf.Abs( local.y ) / tanVertical ) - local.z;
        }
    }
}

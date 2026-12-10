using UnityEngine;

namespace Frontier
{
    /// <summary>
    /// アタッチしたオブジェクトの向きを、毎フレーム、カメラ(Camera.main)の向きに揃えます。
    /// スプライト等の板状の表示物を、カメラの角度に依らず常に正面から見えるようにするために用います。
    /// </summary>
    public class CameraFacingBillboard : MonoBehaviour
    {
        private void LateUpdate()
        {
            var cam = Camera.main;
            if( cam == null ) { return; }

            transform.rotation = cam.transform.rotation;
        }
    }
}

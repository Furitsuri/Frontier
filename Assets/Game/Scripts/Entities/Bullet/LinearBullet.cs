using System.Collections;
using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// 発射地点から目標地点まで直線的に飛び、到達した時点でコールバックを呼ぶ弾です(太刀風(TachikazeSA)等)。
/// 見た目(パーティクル等)はプレハブ側で設定してください。1グリッドあたりの飛行時間はプレハブの _flightTimePerGrid で調整します
/// </summary>
public class LinearBullet : Bullet
{
    public override IEnumerator UpdateTransformCoroutine( UnityAction callback )
    {
        _isHit = false;

        var direction = _targetCoordinate - _firingPoint;
        if( direction.sqrMagnitude > 0f ) { transform.rotation = Quaternion.LookRotation( direction ); }

        for( float time = 0f; time < _flightTime; time += DeltaTimeProvider.DeltaTime )
        {
            transform.position = Vector3.Lerp( _firingPoint, _targetCoordinate, time / _flightTime );
            yield return null;
        }

        transform.position = _targetCoordinate;
        gameObject.SetActive( false );
        _isHit = true;

        callback();
    }
}

using UnityEngine;
using static Constants;

public class TransformHandler
{
    private ReadOnlyReference<Transform> _readOnlyTransform;
    private Vector3 _velocity;                              // 速度
    private Vector3 _accel;                                 // 加速度
    private Vector3 _prevPosition;                          // 1フレーム前の位置
    private Quaternion _prevRotation;                       // 1フレーム前の回転
    private Quaternion _baseRotation;                       // ターン開始時や移動完了時など、回転命令が発行されていない状態の回転量(キャラクターの向き)を保存する(回転命令が発行されたときに、回転命令実行前の回転量を保存するために用いる)
    private Quaternion? _orderdRotation         = null;     // 指示されている回転量(nullは指示がないことを示す)
    private Quaternion? _heldRotation           = null;     // 維持を指示されている向き(攻撃の予兆を示している間の向き等。nullは指示がないことを示す)
    private float _maxMoveDeltaTime             = float.MaxValue;   // 速度・位置の更新に用いる1フレームあたりの最大経過時間

    public void Init()
    {
        _velocity       = new Vector3( 0, 0, 0 );
        _accel          = new Vector3( 0, 0, 0 );
        _prevPosition   = _readOnlyTransform.Value.position;
        _prevRotation   = _readOnlyTransform.Value.rotation;
        _orderdRotation = null;
        _heldRotation   = null;
        _maxMoveDeltaTime = float.MaxValue;
    }

    public void Update( float deltaTime )
    {
        // 前フレームの位置・回転を保存
        _prevPosition   = _readOnlyTransform.Value.position;
        _prevRotation   = _readOnlyTransform.Value.rotation;

        // 速度・位置を更新
        float moveDeltaTime = Mathf.Min( deltaTime, _maxMoveDeltaTime );
        _readOnlyTransform.Value.position += ( _velocity * moveDeltaTime + 0.5f * _accel * moveDeltaTime * moveDeltaTime );
        _velocity += ( _accel * moveDeltaTime );

        AdjustRotationToXZPlane();  // キャラクターの角度をXZ平面に垂直となるように補正

        // 向き回転命令
        if( _orderdRotation != null )
        {
            _readOnlyTransform.Value.rotation = Quaternion.Slerp( _readOnlyTransform.Value.rotation, _orderdRotation.Value, Constants.CHARACTER_ROT_SPEED * DeltaTimeProvider.DeltaTime );

            float angleDiff = Quaternion.Angle( _readOnlyTransform.Value.rotation, _orderdRotation.Value );
            if( Mathf.Abs( angleDiff ) < CHARACTER_ROT_THRESHOLD )
            {
                _orderdRotation = null;
            }
        }
    }

    public void Regist( Transform transform )
    {
        _readOnlyTransform = new ReadOnlyReference<Transform>( transform );
    }

    /// <summary>
    /// 現在の向きを、回転命令が発行されていない状態の向きとして保存します。
    /// 維持を指示されている向きがある場合は、そちらを保存します(向き直りの途中で呼ばれても、維持する向きからずれないようにするため)
    /// </summary>
    public void EstablishBaseRotation()
    {
        _baseRotation = _heldRotation ?? _readOnlyTransform.Value.rotation;
    }

    /// <summary>
    /// 指定の向きへの向き直りを指示し、ReleaseHeldRotation() を呼ぶまでその向きを維持します。
    /// 他のキャラクターの方への向き直り等で一時的に向きが変わっても、ResetRotationOrder() / RestoreHeldRotation() でこの向きへ戻ります
    /// </summary>
    public void HoldRotation( in Quaternion rotation )
    {
        _heldRotation   = rotation;
        _baseRotation   = rotation;
        OrderRotate( rotation );
    }

    /// <summary>
    /// 向きの維持の指示を解除します(向きは変えません)
    /// </summary>
    public void ReleaseHeldRotation()
    {
        _heldRotation = null;
    }

    /// <summary>
    /// 維持を指示されている向きがある場合、その向きへの向き直りを指示します(無い場合は何もしません)
    /// </summary>
    public void RestoreHeldRotation()
    {
        if( _heldRotation == null ) { return; }

        OrderRotate( _heldRotation.Value );
    }

    public void SetVelocityAndAcceleration( in Vector3 velocity, in Vector3 accel )
    {
        _velocity   = velocity;
        _accel      = accel;
    }

    public void SetScale( float scale )
    {
        _readOnlyTransform.Value.localScale = Vector3.one * scale;
    }

    public void SetPosition( in Vector3 position )
    {
        _readOnlyTransform.Value.position = position;
    }

    public void SetPositionXZ( in Vector3 position )
    {
        _readOnlyTransform.Value.position = new Vector3( position.x, _readOnlyTransform.Value.position.y, position.z );
    }

    public void SetRotation( in Quaternion rotation )
    {
        _readOnlyTransform.Value.rotation = rotation;
    }

    /// <summary>
    /// Direction 値に対応した向き（Y軸 90°刻み）を即時設定します。
    /// FORWARD=0°, RIGHT=90°, BACK=180°, LEFT=270°
    /// </summary>
    public void SetRotation( Direction direction )
    {
        _readOnlyTransform.Value.rotation = Quaternion.AngleAxis( ( int ) direction * 90f, Vector3.up );
    }

    public void ResetVelocityAcceleration()
    {
        _velocity   = new Vector3( 0, 0, 0 );
        _accel      = new Vector3( 0, 0, 0 );
    }

    /// <summary>
    /// 速度・位置の更新に用いる1フレームあたりの経過時間に上限を設けます。
    /// フレームが飛んだ際に、放物運動などが軌道の途中まで一気に進むことを防ぎます(上限を超えた分の時間は運動が遅れます)。
    /// ResetMoveDeltaTimeLimit() を呼ぶまで有効です。
    /// </summary>
    public void LimitMoveDeltaTime( float maxDeltaTime )
    {
        _maxMoveDeltaTime = maxDeltaTime;
    }

    public void ResetMoveDeltaTimeLimit()
    {
        _maxMoveDeltaTime = float.MaxValue;
    }

    /// <summary>
    /// 回転命令(OrderRotate / RotateToPosition / ResetRotationOrder)による向き直りの途中であるかを取得します
    /// </summary>
    /// <returns>向き直りの途中であるか</returns>
    public bool IsRotationOrdered()
    {
        return _orderdRotation != null;
    }

    /// <summary>
    /// 向きがグリッドの縦軸・横軸のいずれにも沿っていない(斜めを向いている)場合に、最も少ない角度の変更で軸に沿う向きへの向き直りを指示します。
    /// 向き直りの途中である場合は、向き直り後の向きを基準に判定します
    /// </summary>
    public void OrderRotateToNearestAxis()
    {
        var baseRotation    = _orderdRotation ?? _readOnlyTransform.Value.rotation;
        float yaw           = baseRotation.eulerAngles.y;
        float snappedYaw    = Mathf.Round( yaw / 90f ) * 90f;

        // 既に軸に沿っている場合は何もしない
        if( Mathf.Abs( Mathf.DeltaAngle( yaw, snappedYaw ) ) < AXIS_ALIGNED_ANGLE_THRESHOLD ) { return; }

        OrderRotate( Quaternion.Euler( 0f, snappedYaw, 0f ) );
    }

    public void ResetRotationOrder()
    {
        _orderdRotation = _baseRotation;
    }

    /// <summary>
    /// 指定インデックスのグリッドにキャラクターの向きを合わせるように命令を発行します
    /// </summary>
    /// <param name="targetPos">向きを合わせる位置</param>
    public void RotateToPosition( in Vector3 targetPos )
    {
        var directionXZ = ( targetPos - _readOnlyTransform.Value.position ).XZ();
        OrderRotate( Quaternion.LookRotation( directionXZ ) );
    }

    public void AddVelocityAcceleration( in Vector3 velocity, in Vector3 accel )
    {
        _velocity   += velocity;
        _accel      += accel;
    }

    public void AddPosition( in Vector3 position )
    {
        _readOnlyTransform.Value.position += position;
    }

    public void AddRotation( in Quaternion rotation )
    {
        _readOnlyTransform.Value.rotation *= rotation;
    }

    public Vector3 GetPosition()
    {
        return _readOnlyTransform.Value.position;
    }

    public Vector3 GetPreviousPosition()
    {
        return _prevPosition;
    }

    public Quaternion GetRotation()
    {
        return _readOnlyTransform.Value.rotation;
    }

    public Quaternion GetPreviousRotation()
    {
        return _prevRotation;
    }

    public void OrderRotate( in Quaternion rotation )
    {
        _orderdRotation = rotation;
    }

    /// <summary>
    /// Direction 値に対応した向き（Y軸 90°刻み）への向き直りを指示します。
    /// FORWARD=0°, RIGHT=90°, BACK=180°, LEFT=270°
    /// </summary>
    public void OrderRotate( Direction direction )
    {
        OrderRotate( Quaternion.AngleAxis( ( int ) direction * 90f, Vector3.up ) );
    }

    /// <summary>
    /// 速度・加速度の Y 成分のみを設定します。XZ 成分は維持されます。
    /// ジャンプ計算など、Y 方向の運動のみを上書きしたい場合に使用します。
    /// </summary>
    public void SetVerticalMotion( float velocityY, float accelY )
    {
        _velocity.y = velocityY;
        _accel.y    = accelY;
    }

    public Direction GetDirection()
    {
        Vector3 forward;

        // 向きへの指示値がある場合はその値を用いる
        if( null != _orderdRotation )
        {
            forward = _orderdRotation.Value * Vector3.forward;
        }
        // それ以外は現在の向きを用いる
        else
        {
            forward = _readOnlyTransform.Value.forward;
            forward.y = 0;
            forward.Normalize();
        }

        return Methods.ConvertDirectionFromVector( forward );
    }

    public Vector3 GetOrderedForward()
    {
        if( null != _orderdRotation )
        {
            return _orderdRotation.Value * Vector3.forward;
        }
        else
        {
            return _readOnlyTransform.Value.forward;
        }
    }

    /// <summary>
    /// キャラクターの角度をXZ平面に垂直となるように補正します
    /// </summary>
    private void AdjustRotationToXZPlane()
    {
        // キャラクターの向きを保ったまま、常にXZ平面に対して垂直にする
        Vector3 forward = _readOnlyTransform.Value.forward.XZ();
        if( 0.0001f < forward.sqrMagnitude )
        {
            _readOnlyTransform.Value.rotation = Quaternion.LookRotation( forward, Vector3.up );
        }
    }
}

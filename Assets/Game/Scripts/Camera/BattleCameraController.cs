using Frontier.Battle;
using Frontier.Entities;
using Frontier.Stage;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Zenject;
using static Constants;

namespace Frontier
{
    public class BattleCameraController : MonoBehaviour
    {
        private enum CameraDirection { LEFT, RIGHT }

        [System.Serializable]
        public struct CameraParamData
        {
            // --- AttackSequenceCameraHandler方式(キャラクター自身の向き基準の球面座標)で使用 ---
            public string Phase;
            public float Length;
            public float Roll;
            public float Pitch;
            public float Yaw;

            // --- CooperativeSequenceCameraHandler方式(攻撃者→対象方向基準の固定オフセット)で使用 ---
            public float XZDistance;
            public float Height;

            // このフェーズへの遷移にかける秒数。0以下の場合は呼び出し側の既定値を使用する(既存のCloseAtk/RangedAtkデータとの後方互換のため)
            public float Duration;
        }

        // --- 連携攻撃用カメラパラメータ ---
        [Header("連携攻撃用カメラパラメータ(渦巻きエフェクトの演出から、通常のカメラへ戻るまで)")]
        [Tooltip( "遷移先へ到達するまでのおおよその秒数。大きいほどゆっくり動きます" )]
        [SerializeField] private float _coopCameraSmoothTime     = 0.2f;
        [Tooltip( "画面の中央から端までのうち、キャラクターを収める範囲の割合。小さいほど余白が広くなります" )]
        [SerializeField, Range( 0.3f, 1f )] private float _coopCameraFrameRate = 0.75f;
        [Tooltip( "連携の全員を一度に収めるために引いてよい距離の上限(通常のカメラ距離に対する倍率)。超える場合は、攻撃の組ごとに平行移動します" )]
        [SerializeField] private float _coopCameraMaxZoomOutRate = 1.6f;
        [Tooltip( "true: 渦巻きエフェクトの表示に合わせて、通常のカメラ距離のまま(ズームなしで)各キャラクターへ順に平行移動する / false: 画面内に収まっている限りカメラは動かさない" )]
        [SerializeField] private bool  _enableVortexCharacterFocus = true;
        [Tooltip( "true: 攻撃中の使用者を追従し続ける / false: 画面内に収まっている限りカメラは動かさない" )]
        [SerializeField] private bool  _enableCoopAttackerFollow = true;
        [Tooltip( "使用者を追従する際のカメラの距離(通常のカメラ距離に対する倍率)。小さいほど寄ります" )]
        [SerializeField] private float _coopFollowDistanceRate   = 0.65f;
        [Tooltip( "使用者を追従する際の遅れのおおよその秒数。小さいほどぴったり追います" )]
        [SerializeField] private float _coopFollowSmoothTime     = 0.2f;

        // --- プレイヤー以外(敵・第三勢力)のスキル用カメラパラメータ ---
        [Header("プレイヤー以外(敵・第三勢力)のスキル用カメラパラメータ")]
        [SerializeField] private float _npcSkillCameraDuration = 0.5f;  // 寄り切るまでにかける秒数(寄る距離は攻撃対象選択中と同じ)

        // --- 攻撃シーケンス用カメラパラメータ ---
        [Header("攻撃シーケンス用カメラパラメータ")]
        [SerializeField] private float _fadeDuration            = 0.4f;
        [SerializeField] private float _atkCameraLerpDuration   = 0.2f;
        [SerializeField] private float _mosaicStartFadeRate     = 0.0f;
        [SerializeField] private float _mosaicBlockSizeMaxRate  = 0.5f;

        // --- FOLLOWING モード用パラメータ ---
        [Header("左右のカメラ回転(1回の入力につき一定角度ずつ回転します)")]
        [SerializeField] private float _slideStepAngle = 30f;   // 1回の入力で回転する角度
        [SerializeField] private float _slideDuration  = 0.3f;  // 1回の回転にかける秒数
        [SerializeField] private float _inputThreshold = 0f;    // 左右回転の入力として扱う横方向の入力量の下限

        [Space(5)]
        [SerializeField] private float _inputCoefficientOnCameraSlide = 3f;   // 上下方向の入力量に対する回転量の係数
        [SerializeField] private float _angleYZMin                    = 30f;
        [SerializeField] private float _angleYZMax                    = 80f;
        [SerializeField] private float _followDuration                = 1f;
        [Tooltip( "FOLLOWINGモードの追従・左右回転に用いる、1フレームあたりの経過時間の上限(秒)。処理の重いフレームの直後に、カメラが一気に進んで飛んだように見えるのを防ぎます" )]
        [SerializeField] private float _maxFollowDeltaTime            = 1f / 30f;

        [Inject] private InputFacade _inputFcd  = null;
        [Inject] private HierarchyBuilderBase _hierarchyBld = null;

        private TileOcclusionFader _tileOcclusionFader; // 注視点を遮るタイルを透けさせる

        // --- FOLLOWING モード専用フィールド ---
        private bool  _cameraSliding      = false;
        private bool  _slideInputConsumed = false; // 現在の押下で左右回転を既に行ったか。入力を一度離して押し直すまで次の左右回転を受け付けない
        private float _slideElapsedTime   = 0f;
        private float _initialValueAngleXZ = 0f;
        private float _followElapsedTime   = 0.0f;
        private float _offsetLength        = 0.0f;
        private float _angleXZ             = 0.0f;
        private float _angleYZ             = 0.0f;
        private float _startAngleXZ        = 0.0f;
        private float _goalAngleXZ         = 0.0f;

        // --- 攻撃シーケンス用カメラデータ（BattleFileLoader から設定）---
        private List<CameraParamData[]> _closeAtkCameraParamDatas;
        private List<CameraParamData[]> _rangedAtkCameraParamDatas;

        // --- ハンドラ / 共有状態 ---
        private BattleCameraSharedState         _sharedState;
        private IBattleCameraSequence           _activeSequence;
        private AttackSequenceCameraHandler     _attackSeqHandler;
        private CooperativeSequenceCameraHandler _coopSeqHandler;

        // --- カメラ入力の一時無効化用フィールド ---
        private bool _inputEnabled = true; // ステータス画面表示中等、外部要因によりカメラ操作入力を一時的に無効化するためのフラグ

        // --- 攻撃対象選択時のズーム用フィールド ---
        private bool _targetSelectZoomActive = false; // 予測ダメージ表示中(攻撃対象選択中)にtrue。BattleRoutinePresenterのSetPredictedDamageOnCharacter/ClearAllPredictedDamageと連動する

        public float InitialAngleXZ => _initialValueAngleXZ;
        public float AngleXZ        => _angleXZ;

        // FOLLOWINGモードの各所で使うカメラ距離。攻撃対象選択中(_targetSelectZoomActive)は既定距離より少しだけ近づける
        private float CurrentOffsetLength => _targetSelectZoomActive ? TargetSelectOffsetLength : _offsetLength;
        // 攻撃対象選択中のカメラ距離。プレイヤー以外のスキル使用時のカメラ演出(ApproachCameraProcess)もこの距離まで寄る
        private float TargetSelectOffsetLength => _offsetLength * BATTLE_CAMERA_TARGET_SELECT_ZOOM_SCALE;

        /// <summary>
        /// 現在のカメラ角度(_angleYZ, _angleXZ)を保ったまま、注視点から指定の距離だけ離れたカメラ座標を求めます
        /// </summary>
        /// <param name="lookAt">注視点</param>
        /// <param name="offsetLength">注視点からカメラまでの距離</param>
        /// <returns>カメラ座標</returns>
        private Vector3 CalcFollowingPosition( in Vector3 lookAt, float offsetLength )
        {
            return Quaternion.Euler( _angleYZ, _angleXZ, 0 ) * Vector3.back * offsetLength + lookAt;
        }

        void Update()
        {
            if( _activeSequence != null )
            {
                _activeSequence.Update();
                return;
            }

            // FOLLOWING モード
            // 処理の重いフレーム(フェーズ開始時のAIの索敵等)があっても、その直後にカメラが一気に進まないよう、経過時間に上限を設ける
            // (上限を超えた分の時間は、カメラの動きが遅れる。TransformHandler.LimitMoveDeltaTimeと同様の考え方)
            float deltaTime = Mathf.Min( DeltaTimeProvider.DeltaTime, _maxFollowDeltaTime );

            if( _cameraSliding )
            {
                _slideElapsedTime += deltaTime;
                bool isSlideEnd    = ( _slideDuration <= _slideElapsedTime );
                // 終了時は誤差を残さないよう目標角度そのものに合わせる
                _angleXZ = isSlideEnd
                    ? ( _goalAngleXZ + 360f ) % 360f
                    : Mathf.Lerp( _startAngleXZ, _goalAngleXZ, _slideElapsedTime / _slideDuration );

                _sharedState.FollowingPosition =
                    _sharedState.PrevCameraPosition =
                    _sharedState.MainCamera.transform.position =
                        CalcFollowingPosition( _sharedState.LookAtPosition, CurrentOffsetLength );
                _sharedState.MainCamera.transform.rotation = Quaternion.Euler( _angleYZ, _angleXZ, 0f );

                _cameraSliding = !isSlideEnd;
            }
            else
            {
                // MEMO : position を決定してから LookAt を設定しないと画面にかくつきが発生する
                _followElapsedTime = Mathf.Clamp( _followElapsedTime + deltaTime, 0f, _followDuration );
                _sharedState.MainCamera.transform.position = Vector3.Lerp( _sharedState.PrevCameraPosition, _sharedState.FollowingPosition, _followElapsedTime / _followDuration );
                _sharedState.MainCamera.transform.rotation = Quaternion.Euler( _angleYZ, _angleXZ, 0f );
            }
        }

        void LateUpdate()
        {
            if( _sharedState == null ) { return; }

            // 攻撃演出等のシーケンス中はステージを俯瞰しないため、透けさせていたタイルを元に戻す
            _tileOcclusionFader.Update( _sharedState.MainCamera, _sharedState.LookAtPosition, _activeSequence == null );
        }

        public void Setup( bool createMosaicEff, BattleRoutinePresenter presenter = null )
        {
            LazyInject.GetOrCreate( ref _tileOcclusionFader, () => _hierarchyBld.InstantiateWithDiContainer<TileOcclusionFader>( false ) );

            _sharedState = new BattleCameraSharedState
            {
                MainCamera = Camera.main,
                Presenter  = presenter,
            };

            if( createMosaicEff )
            {
                LazyInject.GetOrCreate( ref _sharedState.MosaicEffect, () => _sharedState.MainCamera.GetComponent<CameraMosaicEffect>() );
            }
        }

        public void Init()
        {
            _sharedState.PrevCameraPosition = _sharedState.MainCamera.transform.position;
            _sharedState.LookAtPosition     = _sharedState.MainCamera.transform.position + _sharedState.MainCamera.transform.forward;
            _sharedState.FollowingPosition  = _sharedState.MainCamera.transform.position;

            var offset           = _sharedState.FollowingPosition - _sharedState.MainCamera.transform.forward;
            _offsetLength        = offset.magnitude;
            _initialValueAngleXZ = _angleXZ = Vector3.Angle( Vector3.back, new Vector3( offset.x, 0, offset.z ) );
            _angleYZ             = Vector3.Angle( Vector3.back, new Vector3( 0, offset.y, offset.z ) );

            _activeSequence   = null;
            _attackSeqHandler = null;
            _coopSeqHandler   = null;

            RegisterInputCodes();
        }

        /// <summary>選択カーソルに従うカメラ情報を設定します。</summary>
        public void SetLookAtBasedOnSelectCursor( in Vector3 pos )
        {
            if( _activeSequence != null ) { return; }
            if( _cameraSliding )          { return; }

            _sharedState.PrevCameraPosition = _sharedState.MainCamera.transform.position;
            _sharedState.LookAtPosition     = pos;
            _sharedState.FollowingPosition  = CalcFollowingPosition( _sharedState.LookAtPosition, CurrentOffsetLength );
            _followElapsedTime              = 0.0f;
        }

        /// <summary>
        /// 攻撃対象選択中(HPゲージへの予測ダメージ反映中)のカメラズームを切り替えます。
        /// BattleRoutinePresenterのSetPredictedDamageOnCharacter/ClearAllPredictedDamageと連動して呼び出されます。
        /// </summary>
        public void SetTargetSelectZoomActive( bool isActive )
        {
            if( _targetSelectZoomActive == isActive ) { return; }

            _targetSelectZoomActive = isActive;

            if( _activeSequence != null ) { return; } // 演出中はFOLLOWINGモードの位置を直接書き換えない

            _sharedState.PrevCameraPosition = _sharedState.MainCamera.transform.position;
            _sharedState.FollowingPosition  = CalcFollowingPosition( _sharedState.LookAtPosition, CurrentOffsetLength );
            _followElapsedTime              = 0f;
        }

        /// <summary>バトル時のカメラデータを設定します。</summary>
        public void SetCameraParamDatas( in List<CameraParamData[]> closeDatas, in List<CameraParamData[]> rangedDatas )
        {
            _closeAtkCameraParamDatas  = closeDatas;
            _rangedAtkCameraParamDatas = rangedDatas;
        }

        // -----------------------------------------------------------------------
        // 攻撃シーケンス API（CloseUpAttackSequence から呼ばれる）
        // -----------------------------------------------------------------------

        public void StartAttackSequenceMode( Character attacker, Character target )
        {
            if( attacker == null || target == null ) { return; }

            _attackSeqHandler ??= new AttackSequenceCameraHandler(
                _sharedState, OnSequenceFinished,
                _closeAtkCameraParamDatas, _rangedAtkCameraParamDatas,
                new AttackSequenceTransitionEffect( _sharedState, _fadeDuration, _mosaicStartFadeRate, _mosaicBlockSizeMaxRate ),
                _atkCameraLerpDuration );

            _attackSeqHandler.Init( attacker, target );
            _activeSequence = _attackSeqHandler;
        }

        public void AdaptBattleFieldSetting()          => _attackSeqHandler.AdaptBattleFieldSetting();

        public void EndAttackSequenceMode( Character attacker )
        {
            _sharedState.LookAtPosition    = attacker.transform.position;
            _sharedState.FollowingPosition = CalcFollowingPosition( _sharedState.LookAtPosition, CurrentOffsetLength );
            _attackSeqHandler.BeginEndPhase();
        }

        /// <summary>
        /// 攻撃シーケンス用カメラのパラメータを次に進めます。
        /// 遠隔攻撃の弾発射(BattleAnimationEventReceiver)からも呼ばれるため、
        /// 攻撃シーケンス用カメラが動作していない場合(ステージ上で攻撃が完結する InPlaceAttackSequence 等)は何もしません。
        /// </summary>
        public void TransitNextPhaseCameraParam( Transform nextBase = null, Transform nextLookAt = null )
        {
            if( _attackSeqHandler == null || _activeSequence != _attackSeqHandler ) { return; }

            _attackSeqHandler.TransitNextPhase( nextBase, nextLookAt );
        }

        /// <summary>攻撃フィールドのフェードインが完了したかを返します。</summary>
        public bool IsFadeAttack() => _attackSeqHandler?.IsInBattleFieldPhase ?? false;

        /// <summary>フェードアウトが完了し FOLLOWING モードに戻ったかを返します。</summary>
        public bool IsFadeEnd()    => _activeSequence == null;

        // -----------------------------------------------------------------------
        // 連携攻撃 API（CooperativeVortexIntroSequence / CooperativeSkillSequence から呼ばれる）
        // 連携の開始から終了まで、向きを固定した1つのハンドラで制御し続けます
        // -----------------------------------------------------------------------

        /// <summary>
        /// 連携攻撃用のカメラを開始し、連携に関わる全ての位置(使用者・攻撃対象・移動先)が収まるよう遷移させます。
        /// 離れすぎていて収まらない場合は、最初に注目する位置のみを収めます。
        /// _enableVortexCharacterFocus が true の場合は、続く FocusCharacterForCooperativeVortex が各キャラクターへ順に向けるため、ここでは遷移させません。
        /// </summary>
        public void StartCooperativeCamera( IReadOnlyList<Vector3> positions, IReadOnlyList<Vector3> firstFocusPositions )
        {
            _coopSeqHandler ??= new CooperativeSequenceCameraHandler( _sharedState, _coopCameraSmoothTime, _coopCameraFrameRate, _maxFollowDeltaTime );

            _coopSeqHandler.Begin( TargetSelectOffsetLength, _offsetLength * _coopCameraMaxZoomOutRate );
            if( !_enableVortexCharacterFocus ) { _coopSeqHandler.FrameAll( positions, firstFocusPositions ); }
            _activeSequence = _coopSeqHandler;
        }

        /// <summary>
        /// 渦巻きエフェクトを表示するキャラクターへカメラを向けます。
        /// 寄りは攻撃中の演出(FocusCooperativeAttackers)に限定してメリハリを付けるため、ここでは通常のカメラ距離のまま平行移動のみを行います。
        /// _enableVortexCharacterFocus が false の場合は、画面内に収まっていない場合のみ動かします。
        /// </summary>
        public void FocusCharacterForCooperativeVortex( Character chara )
        {
            if( chara == null || !IsCooperativeCameraActive ) { return; }

            if( _enableVortexCharacterFocus ) { _coopSeqHandler.PanTo( chara.transform.position, _offsetLength ); }
            else { _coopSeqHandler.Frame( new[] { chara.transform.position } ); }
        }

        /// <summary>
        /// これから攻撃する組の使用者たちを追従し始めます。
        /// _enableCoopAttackerFollow が false の場合は追従せず、連携に関わる全ての位置が収まるようにします(既に収まっている場合は動かしません)。
        /// 離れすぎていて収まらない場合は、次に注目する位置のみを収めます。
        /// </summary>
        public void FocusCooperativeAttackers( IEnumerable<Character> attackers, IReadOnlyList<Vector3> positions, IReadOnlyList<Vector3> nextFocusPositions )
        {
            if( !IsCooperativeCameraActive ) { return; }

            if( _enableCoopAttackerFollow )
            {
                _coopSeqHandler.Follow( attackers.Select( attacker => attacker.transform ), _offsetLength * _coopFollowDistanceRate, _coopFollowSmoothTime );
                return;
            }

            _coopSeqHandler.FrameAll( positions, nextFocusPositions );
        }

        /// <summary>
        /// 連携攻撃用のカメラを、最後の使用者を注視する通常のカメラの位置へ戻し始めます。
        /// 戻り終えたか(IsCooperativeCameraReturned)を待ってから、EndCooperativeCamera を呼び出してください。
        /// </summary>
        public void BeginReturnCooperativeCamera( Character lastAttacker )
        {
            if( !IsCooperativeCameraActive ) { return; }

            _coopSeqHandler.BeginReturn( lastAttacker != null ? lastAttacker.transform : null, CurrentOffsetLength );
        }

        public bool IsCooperativeCameraReturned() => !IsCooperativeCameraActive || _coopSeqHandler.IsSettled;

        public void EndCooperativeCamera()
        {
            if( !IsCooperativeCameraActive ) { return; }

            _coopSeqHandler.Conclude();

            _sharedState.FollowingPosition  = CalcFollowingPosition( _sharedState.LookAtPosition, CurrentOffsetLength );
            _sharedState.PrevCameraPosition = _sharedState.MainCamera.transform.position;
            _followElapsedTime              = 0f;
            _activeSequence                 = null;
        }

        private bool IsCooperativeCameraActive => _coopSeqHandler != null && _activeSequence == _coopSeqHandler;

        // -----------------------------------------------------------------------
        // スキル用カメラ処理 API（SkillActionBase から呼ばれる）
        // -----------------------------------------------------------------------

        /// <summary>
        /// スキル固有のカメラ処理を開始します。開始時点の実際のカメラ姿勢を渡すため、
        /// 直前に何が動かしていたか(前のスキル・連携演出・通常のFOLLOWINGモードなど)に関わらず、
        /// そこから連続的に繋がります。
        /// </summary>
        public void StartSkillCameraProcess( ISkillCameraProcess process )
        {
            if( process == null ) { return; }

            var fromPosition = _sharedState.MainCamera.transform.position;
            var fromRotation = _sharedState.MainCamera.transform.rotation;

            process.Begin( _sharedState, fromPosition, fromRotation );
            _activeSequence = process;
        }

        /// <summary>
        /// プレイヤー以外(敵・第三勢力)のスキル使用時に用いる、カメラの向きを保ったまま少しだけ寄るカメラ処理を生成します。
        /// 寄る距離は攻撃対象選択中のカメラ距離と同じとし、寄り切るまでの時間はInspectorで設定した値を用います。
        /// </summary>
        public ISkillCameraProcess CreateNpcSkillCameraProcess( Character attacker, Character target )
        {
            return new ApproachCameraProcess( attacker, target, lookAt => CalcFollowingPosition( lookAt, TargetSelectOffsetLength ), _npcSkillCameraDuration );
        }

        /// <summary>
        /// スキル固有のカメラ処理を終了します。連携などで続けて次のスキルのカメラ処理を開始する場合は、
        /// 同じフレーム内で StartSkillCameraProcess を呼べば、FOLLOWINGモードへ実際に戻ることなく
        /// 連続的に繋がります。
        /// </summary>
        public void EndSkillCameraProcess()
        {
            if( !( _activeSequence is ISkillCameraProcess process ) ) { return; }

            process.End();

            _sharedState.FollowingPosition  = CalcFollowingPosition( _sharedState.LookAtPosition, CurrentOffsetLength );
            _sharedState.PrevCameraPosition = _sharedState.MainCamera.transform.position;
            _followElapsedTime              = 0f;
            _activeSequence                 = null;
        }

        // -----------------------------------------------------------------------
        // 内部処理
        // -----------------------------------------------------------------------

        private void OnSequenceFinished()
        {
            _sharedState.PrevCameraPosition = _sharedState.MainCamera.transform.position;
            _followElapsedTime = _followDuration;
            _activeSequence = null;
        }

        private void StartSlide( CameraDirection dir )
        {
            _cameraSliding    = true;
            _slideElapsedTime = 0f;
            _angleXZ          = ( _angleXZ + 360f ) % 360f;
            _startAngleXZ     = _angleXZ;
            _goalAngleXZ      = ( dir == CameraDirection.LEFT ) ? _angleXZ - _slideStepAngle : _angleXZ + _slideStepAngle;
        }

        private void RegisterInputCodes()
        {
            int hashCode = Hash.GetStableHash( Constants.INPUT_CAMERA_STRING );
            // マウスドラッグによる連続操作(上下方向)のため、押しっぱなし継続時もRepeatDelayによる待ちを発生させず即座に反映させる
            InputCode cameraCode = ( new GuideIcon[] { GuideIcon.POINTER_MOVE, GuideIcon.POINTER_RIGHT }, "CAMERA\nMOVE", CanAcceptCamera, new AcceptContextInput( AcceptCameraInput ), 0.0f, hashCode );
            cameraCode.RepeatDelay = 0f;
            _inputFcd.RegisterInputCodes( cameraCode );
        }

        private bool CanAcceptCamera()
        {
            // MEMO : 回転中(_cameraSliding)の入力拒否はAcceptCameraInput側で行う。
            //        ここで無効にすると入力システム上「離された」扱いとなり、回転終了時に押しっぱなしのままでも
            //        新規の押下と判定されて、押し直し無しで次の左右回転が始まってしまうため
            return _inputEnabled && _activeSequence == null;
        }

        /// <summary>
        /// カメラの操作入力の受付可否を切り替えます。
        /// ステータス画面表示中等、他の操作と競合させたくない場面で呼び出してください。
        /// </summary>
        public void SetInputEnabled( bool enabled )
        {
            _inputEnabled = enabled;
        }

        private bool AcceptCameraInput( InputContext context )
        {
            if( !context.GetButton( GameButton.PointerRight ) ) { return false; }

            // 入力を一度離して押し直された場合のみ、次の左右回転を受け付けられるようにする(回転中に押し直された場合も有効)
            if( context.IsNewPress ) { _slideInputConsumed = false; }

            if( _cameraSliding )                     { return false; }  // 回転中は入力を受け付けない
            if( context.Stick.SqrMagnitude() <= 0f ) { return false; }

            // 左右は1回の押下につき1度だけ、一定角度の回転を行う。
            // 上下操作中のわずかな横ぶれで回転しないよう、横方向が主体の入力のみを対象とする
            float absX = Mathf.Abs( context.Stick.x );
            if( !_slideInputConsumed && 0f < absX && _inputThreshold <= absX && Mathf.Abs( context.Stick.y ) <= absX )
            {
                _slideInputConsumed = true;
                StartSlide( context.Stick.x < 0 ? CameraDirection.LEFT : CameraDirection.RIGHT );

                return true;
            }

            _angleYZ = Mathf.Clamp( _angleYZ - context.Stick.y * _inputCoefficientOnCameraSlide, _angleYZMin, _angleYZMax );
            _sharedState.FollowingPosition = _sharedState.PrevCameraPosition =
                CalcFollowingPosition( _sharedState.LookAtPosition, CurrentOffsetLength );

            return true;
        }
    }
}

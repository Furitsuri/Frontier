using Frontier.Battle;
using Frontier.Entities;
using Frontier.Stage;
using System.Collections.Generic;
using UnityEngine;
using Zenject;

namespace Frontier
{
    /// <summary>
    /// 戦闘中のカメラの窓口です。どの挙動がカメラを動かすかをここで一元管理し、実際の動きは各ハンドラに委譲します。
    /// 演出(IBattleCameraSequence)が動いている間はその演出が、それ以外は通常のカメラ(FollowingCameraHandler)がカメラを動かします。
    /// </summary>
    public class BattleCameraController : MonoBehaviour
    {
        [System.Serializable]
        public struct CameraParamData
        {
            // --- AttackSequenceCameraHandler方式(キャラクター自身の向き基準の球面座標)で使用 ---
            public string Phase;
            public float Length;
            public float Roll;
            public float Pitch;
            public float Yaw;

            // --- TargetOffsetCameraProcess方式(攻撃者→対象方向基準の固定オフセット)で使用 ---
            public float XZDistance;
            public float Height;

            // このフェーズへの遷移にかける秒数。0以下の場合は呼び出し側の既定値を使用する(既存のCloseAtk/RangedAtkデータとの後方互換のため)
            public float Duration;
        }

        [Header("カメラの設定値(各項目の説明は、項目名にカーソルを合わせると表示されます)")]
        [Tooltip( "通常のカメラ(カーソルの追従・回転操作)" )]
        [SerializeField] private FollowingCameraHandler.Settings _followingSettings = new FollowingCameraHandler.Settings();
        [Tooltip( "攻撃シーケンス用のカメラ" )]
        [SerializeField] private AttackSequenceCameraHandler.Settings _attackSettings = new AttackSequenceCameraHandler.Settings();
        [Tooltip( "連携攻撃用のカメラ(渦巻きエフェクトの演出から、通常のカメラへ戻るまで)" )]
        [SerializeField] private CooperativeSequenceCameraHandler.Settings _cooperativeSettings = new CooperativeSequenceCameraHandler.Settings();
        [Tooltip( "プレイヤー以外(敵・第三勢力)のスキル用のカメラが、寄り切るまでにかける秒数(寄る距離は攻撃対象選択中と同じ)" )]
        [SerializeField] private float _npcSkillCameraDuration = 0.5f;

        private CooperativeFocusTintEffect _cooperativeFocusTint;  // 連携演出中、当事者以外の画面を連携のテーマカラーに染めるエフェクト(メインカメラに付けたもの)

        [Inject] private InputFacade _inputFcd  = null;
        [Inject] private HierarchyBuilderBase _hierarchyBld = null;

        private TileOcclusionFader _tileOcclusionFader; // 注視点を遮るタイルを透けさせる

        // --- 攻撃シーケンス用カメラデータ（BattleFileLoader から設定）---
        private List<CameraParamData[]> _closeAtkCameraParamDatas;
        private List<CameraParamData[]> _rangedAtkCameraParamDatas;

        // --- ハンドラ / 共有状態 ---
        private BattleCameraSharedState         _sharedState;
        private IBattleCameraSequence           _activeSequence;    // 動作中の演出。nullの場合は通常のカメラ(_followingHandler)が動作する
        private FollowingCameraHandler          _followingHandler;
        private AttackSequenceCameraHandler     _attackSeqHandler;
        private CooperativeSequenceCameraHandler _coopSeqHandler;

        // --- カメラ入力の一時無効化用フィールド ---
        private bool _inputEnabled = true; // ステータス画面表示中等、外部要因によりカメラ操作入力を一時的に無効化するためのフラグ

        public float InitialAngleXZ => _followingHandler?.InitialAngleXZ ?? 0f;
        public float AngleXZ        => _followingHandler?.AngleXZ ?? 0f;

        void Update()
        {
            if( _activeSequence != null ) { _activeSequence.Update(); }
            else
            {
                _followingHandler.Update();
                _sharedState.Presenter?.SetCameraZoomScale( _followingHandler.ZoomScale );   // キャラクターを追従するUIをズームに合わせて伸縮させるため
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

            _cooperativeFocusTint = _sharedState.MainCamera.GetComponent<CooperativeFocusTintEffect>();

            if( createMosaicEff )
            {
                LazyInject.GetOrCreate( ref _sharedState.MosaicEffect, () => _sharedState.MainCamera.GetComponent<CameraMosaicEffect>() );
            }

            _followingHandler = new FollowingCameraHandler( _sharedState, _followingSettings );
        }

        public void Init()
        {
            _followingHandler.Init();

            _activeSequence   = null;
            _attackSeqHandler = null;
            _coopSeqHandler   = null;

            RegisterInputCodes();
        }

        /// <summary>現在の注視対象のワールド座標</summary>
        public Vector3 LookAtPosition => _sharedState.LookAtPosition;

        /// <summary>選択カーソルに従うカメラ情報を設定します。</summary>
        public void SetLookAtBasedOnSelectCursor( in Vector3 pos )
        {
            if( _activeSequence != null ) { return; }

            _followingHandler.SetLookAt( pos );
        }

        /// <summary>
        /// 攻撃対象選択中(HPゲージへの予測ダメージ反映中)のカメラズームを切り替えます。
        /// BattleRoutinePresenterのSetPredictedDamageOnCharacter/ClearAllPredictedDamageと連動して呼び出されます。
        /// </summary>
        public void SetTargetSelectZoomActive( bool isActive )
        {
            if( !_followingHandler.SetTargetSelectZoomActive( isActive ) ) { return; }
            if( _activeSequence != null ) { return; } // 演出中は通常のカメラの位置を直接書き換えない

            _followingHandler.RestartFollow();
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
                new AttackSequenceTransitionEffect( _sharedState, _attackSettings ),
                _attackSettings );

            _attackSeqHandler.Init( attacker, target );
            _activeSequence = _attackSeqHandler;
        }

        public void AdaptBattleFieldSetting()          => _attackSeqHandler.AdaptBattleFieldSetting();

        public void EndAttackSequenceMode( Character attacker )
        {
            _sharedState.LookAtPosition = attacker.transform.position;
            _followingHandler.RefreshFollowingPosition();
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

        /// <summary>連携攻撃用のカメラを開始します(CooperativeSequenceCameraHandler.Begin参照)</summary>
        public void StartCooperativeCamera( IReadOnlyList<Vector3> positions, IReadOnlyList<Vector3> firstFocusPositions )
        {
            _coopSeqHandler ??= new CooperativeSequenceCameraHandler( _sharedState, _followingHandler, _cooperativeSettings );

            _coopSeqHandler.Begin( positions, firstFocusPositions );
            _activeSequence = _coopSeqHandler;
        }

        /// <summary>渦巻きエフェクトを表示するキャラクターへカメラを向けます</summary>
        public void FocusCharacterForCooperativeVortex( Character chara )
        {
            if( chara == null || !IsCooperativeCameraActive ) { return; }

            _coopSeqHandler.FocusVortexCharacter( chara );
        }

        /// <summary>これから攻撃する組へカメラを注目させます(CooperativeSequenceCameraHandler.FocusAttackers参照)</summary>
        public void FocusCooperativeAttackers( IEnumerable<Character> attackers, IReadOnlyList<Vector3> positions, IReadOnlyList<Vector3> nextFocusPositions )
        {
            if( !IsCooperativeCameraActive ) { return; }

            _coopSeqHandler.FocusAttackers( attackers, positions, nextFocusPositions );
        }

        /// <summary>
        /// 連携攻撃用のカメラを、最後の使用者を注視する通常のカメラの位置へ戻し始めます。
        /// 戻り終えたか(IsCooperativeCameraReturned)を待ってから、EndCooperativeCamera を呼び出してください。
        /// </summary>
        public void BeginReturnCooperativeCamera( Character lastAttacker )
        {
            if( !IsCooperativeCameraActive ) { return; }

            _coopSeqHandler.BeginReturn( lastAttacker );
        }

        public bool IsCooperativeCameraReturned() => !IsCooperativeCameraActive || _coopSeqHandler.IsSettled;

        public void EndCooperativeCamera()
        {
            if( !IsCooperativeCameraActive ) { return; }

            _coopSeqHandler.Conclude();
            ReturnToFollowing();
        }

        private bool IsCooperativeCameraActive => _coopSeqHandler != null && _activeSequence == _coopSeqHandler;

        /// <summary>連携演出中、指定のキャラクター(連携の当事者)以外の画面を、連携のテーマカラーに染め始めます(CooperativeFocusTintEffect参照)</summary>
        public void BeginCooperativeFocusTint( IEnumerable<Character> participants )
        {
            if( null == _cooperativeFocusTint ) { return; }

            _cooperativeFocusTint.Begin( participants );
        }

        /// <summary>BeginCooperativeFocusTintで染めた画面を、元の色へ戻し始めます</summary>
        public void EndCooperativeFocusTint()
        {
            if( null == _cooperativeFocusTint ) { return; }

            _cooperativeFocusTint.End();
        }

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
            return new ApproachCameraProcess( attacker, target, lookAt => _followingHandler.CalcPosition( lookAt, _followingHandler.TargetSelectDistance ), _npcSkillCameraDuration );
        }

        /// <summary>
        /// カメラの向きを保ったまま、フェーズごとに指定した位置の全てが収まるよう引き・寄りを行うカメラ処理を生成します(FramingCameraProcess参照)。
        /// 寄る距離の下限は攻撃対象選択中のカメラ距離と同じとし、収める範囲の割合と引く距離の上限は、連携攻撃用のカメラと同じ設定を用います。
        /// </summary>
        /// <param name="phases">フェーズごとの、画面に収める位置</param>
        public ISkillCameraProcess CreateFramingSkillCameraProcess( params IReadOnlyList<Vector3>[] phases )
        {
            float minDistance = _followingHandler.TargetSelectDistance;
            float maxDistance = Mathf.Max( minDistance, _followingHandler.Distance * _cooperativeSettings.MaxZoomOutRate );

            return new FramingCameraProcess( phases, minDistance, maxDistance, _cooperativeSettings.FrameRate, _npcSkillCameraDuration );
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
            ReturnToFollowing();
        }

        // -----------------------------------------------------------------------
        // 内部処理
        // -----------------------------------------------------------------------

        /// <summary>
        /// 演出を終え、現在のカメラ位置から通常のカメラへ滑らかに戻します
        /// </summary>
        private void ReturnToFollowing()
        {
            _followingHandler.RestartFollow();
            _activeSequence = null;
        }

        private void OnSequenceFinished()
        {
            _followingHandler.CompleteFollow();
            _activeSequence = null;
        }

        private void RegisterInputCodes()
        {
            int hashCode = Hash.GetStableHash( Constants.INPUT_CAMERA_STRING );
            // マウスドラッグによる連続操作(上下方向)のため、押しっぱなし継続時もRepeatDelayによる待ちを発生させず即座に反映させる
            InputCode cameraCode = ( new GuideIcon[] { GuideIcon.POINTER_MOVE, GuideIcon.POINTER_RIGHT }, "CAMERA", CanAcceptCamera, new AcceptContextInput( _followingHandler.AcceptInput ), 0.0f, hashCode );
            cameraCode.RepeatDelay = 0f;
            // 入力ガイドの項目数を抑えるため、移動とズームは1つのガイドにまとめて表示する
            cameraCode.GuideIcons = new GuideIcon[] { GuideIcon.POINTER_MOVE, GuideIcon.POINTER_RIGHT, GuideIcon.SCROLL };
            // ホイールの連続回転・スティックの倒しっぱなしを、そのまま連続的なズームとして反映させるため、RepeatDelayによる待ちを発生させない
            InputCode zoomCode = ( GuideIcon.SCROLL, "CAMERA\nZOOM", CanAcceptCamera, new AcceptContextInput( _followingHandler.AcceptZoomInput ), 0.0f, hashCode );
            zoomCode.RepeatDelay = 0f;
            zoomCode.IsGuideVisible = false;
            _inputFcd.RegisterInputCodes( cameraCode, zoomCode );
        }

        private bool CanAcceptCamera()
        {
            // MEMO : 回転中の入力拒否はFollowingCameraHandler.AcceptInput側で行う。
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
    }
}

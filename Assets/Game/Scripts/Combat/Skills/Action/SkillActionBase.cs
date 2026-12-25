using Frontier.Battle;
using Frontier.Entities;
using Frontier.Loaders;
using Frontier.Sequences;
using Frontier.Sound;
using Frontier.Stage;
using Frontier.UI;
using System;
using System.Collections.Generic;
using UnityEngine;
using Zenject;

namespace Frontier.Combat
{
    public class SkillActionBase : ISequence
    {
        // スキル用カメラデータ(Assets/Resources/CameraData/Skills/)が未整備の場合に使う既定値。
        private const float DEFAULT_CAMERA_XZ_DISTANCE = 5.0f;
        private const float DEFAULT_CAMERA_HEIGHT      = 4.0f;
        private const float DEFAULT_CAMERA_DURATION    = 0.5f;

        protected const float DAMAGE_DISPLAY_TIME = 1f;     // スキルによるダメージの表示時間(秒)

        [Inject] private HierarchyBuilderBase _hierarchyBld = null;

        protected Character              _owner        = null;
        protected BattleRoutinePresenter _presenter    = null;
        protected BattleCameraController _btlCamCtrl   = null;
        protected BattleFileLoader       _btlFileLoader = null;
        protected BattleCharacterCoordinator _btlCharaCdr = null;
        protected StageController        _stageCtrl     = null;

        /// <summary>
        /// スキルの対象キャラクター(対象選択で決定された範囲内のキャラクター)
        /// </summary>
        protected List<Character> _targetCharacters = new List<Character>();

        /// <summary>
        /// このスキルのID。継承先のコンストラクタで設定してください(例: _skillID = ActiveSkillID.DASH_SLASH;)。
        /// ActiveSkillID.NONE のままであれば、カメラ演出の自動セットアップは行われません。
        /// </summary>
        protected ActiveSkillID _skillID = ActiveSkillID.NONE;

        /// <summary>
        /// このスキル実行中のカメラ演出。SetupCameraProcess() などで設定してください。
        /// null のままであれば、カメラ演出は行われず既定の挙動(FOLLOWINGモードなど)のままになります。
        /// </summary>
        protected ISkillCameraProcess _cameraProcess = null;

        // このスキルで倒した対象の死亡アニメーションの完了待ち
        private readonly DeathAnimationWaiter _deathWaiter = new DeathAnimationWaiter();
        // スキル自体の処理(UpdateAction)を終え、倒した対象の死亡アニメーションの完了を待っているか
        private bool _isWaitingForDeaths = false;
        // 再生したエフェクト(スキルの終了時に破棄する)
        private readonly List<TimelineEffectPlayer> _effects = new List<TimelineEffectPlayer>();
        // 対象ごとの、1回の攻撃によるHPの変動量。
        // 対象側の予測変動量は連携攻撃で他の参加者と共有されるため、ダメージを与える際はこちらを用いる
        private readonly Dictionary<Character, int> _hpChanges = new Dictionary<Character, int>();

        /// <summary>
        /// 連携攻撃の一部として使用されているか
        /// </summary>
        public bool IsCooperative { get; set; } = false;

        /// <summary>
        /// このスキルが、対象1体につき何回ダメージを与えるか(連携攻撃において、最後のヒットを判定するために使用します)
        /// </summary>
        public virtual int HitNumPerTarget => 0;

        // これまでに与えた命中の数
        private int _dealtHitNum    = 0;

        /// <summary>
        /// 最初の命中を与えたか(最初のダメージが表示されたか)。
        /// 連携攻撃において、次の攻撃者が発動するタイミングの判定に用います。命中を与えないスキルは常にfalseです
        /// </summary>
        public bool HasDealtFirstHit => 0 < _dealtHitNum;

        public SkillActionBase( Character owner )
        {
            _owner = owner;
        }

        public SkillActionBase( Character owner, BattleRoutinePresenter presenter, BattleCameraController btlCamCtrl, BattleFileLoader btlFileLoader )
        {
            _owner         = owner;
            _presenter     = presenter;
            _btlCamCtrl    = btlCamCtrl;
            _btlFileLoader = btlFileLoader;
        }

        /// <summary>
        /// 対象を持つスキルの共通の初期化を行います。
        /// 対象選択で決定された対象キャラクターのキーから、対象キャラクター(_targetCharacters)を集めます
        /// </summary>
        public SkillActionBase( Character owner, List<CharacterKey> targetCharaKeys, BattleRoutineController btlRtnCtrl, StageController stageCtrl )
            : this( owner, btlRtnCtrl.BtlPresenter, btlRtnCtrl.GetBtlCameraCtrl, btlRtnCtrl.GetBtlFileLoader )
        {
            _btlCharaCdr = btlRtnCtrl.BtlCharaCdr;
            _stageCtrl   = stageCtrl;

            foreach( var key in targetCharaKeys )
            {
                var targetCharacter = _btlCharaCdr.GetCharacter( key );
                if( null != targetCharacter )
                {
                    _targetCharacters.Add( targetCharacter );
                }
            }
        }

        public void Start()
        {
            _deathWaiter.Clear();
            _isWaitingForDeaths = false;

            // 命中は、スキル自身がダメージを与える場合(ApplyDamageToTarget)と、使用者の攻撃アニメーションのイベントで与える場合(BattleLogicBase.HitAttackTargets)の両方を数える
            _dealtHitNum    = 0;
            if( _owner?.BattleLogic != null ) { _owner.BattleLogic.OnAttackTargetsHit += CountDealtHits; }

            StartAction();
        }

        public void End()
        {
            if( _owner?.BattleLogic != null ) { _owner.BattleLogic.OnAttackTargetsHit -= CountDealtHits; }

            EndAction();

            foreach( var effect in _effects )
            {
                if( effect != null ) { UnityEngine.Object.Destroy( effect.gameObject ); }
            }
            _effects.Clear();

            if( _cameraProcess != null ) { _btlCamCtrl?.EndSkillCameraProcess(); }
        }

        /// <summary>
        /// スキル自体の処理を終えたか(倒した対象の死亡アニメーションの完了は問いません)
        /// </summary>
        public bool IsActionFinished => _isWaitingForDeaths;

        /// <summary>
        /// スキルを更新します。スキル自体の処理を終えた後も、倒した対象の死亡アニメーションが完了するまではシーケンスを終了しません。
        /// (待つ理由・待ち方はDeathAnimationWaiterを参照。通常の攻撃(NormalAttackSequenceBase)と共通)
        /// </summary>
        public bool Update()
        {
            if( !_isWaitingForDeaths )
            {
                UpdateAction();
                if( !IsFinished() ) { return false; }

                _isWaitingForDeaths = true;
            }

            return _deathWaiter.Update();
        }

        /// <summary>
        /// スキル名表示の直前に呼ばれます。デフォルトではゴーストを非表示にした上で、
        /// PrepareCameraProcess() が設定した _cameraProcess があればこの時点でカメラ演出を開始します。
        /// これにより、スキル名表示中からカメラが対象へ向き始めます。
        /// ゴーストの参照は保持されるため、サブクラスは StartAction() 内で引き続き参照できます。
        /// </summary>
        public virtual void OnBeforeNameDisplay()
        {
            _owner?.SetGhostActive( false );

            PrepareCameraProcess();

            if( _cameraProcess != null ) { _btlCamCtrl?.StartSkillCameraProcess( _cameraProcess ); }
        }

        /// <summary>
        /// OnBeforeNameDisplay() から呼ばれます。カメラ演出を使うスキルはここで SetupCameraProcess() を
        /// 呼び出し、_cameraProcess を設定してください(対象キャラクターの決定など、StartAction() を待たずに
        /// 行える処理はここで済ませます)。
        /// </summary>
        protected virtual void PrepareCameraProcess()
        {
        }

        /// <summary>
        /// このスキルの使用中にカメラへ収めるべき位置(使用者・攻撃対象の足元)を追加します。
        /// 移動を伴うスキル等、他にも収めるべき位置がある場合はサブクラスで追加してください
        /// </summary>
        public virtual void CollectFramingPositions( List<Vector3> positions )
        {
            if( null != _owner ) { positions.Add( _owner.transform.position ); }

            foreach( var target in _targetCharacters )
            {
                if( null != target ) { positions.Add( target.transform.position ); }
            }
        }

        protected virtual void StartAction()
        {
        }

        protected virtual void EndAction()
        {
        }

        protected virtual void UpdateAction()
        {
        }

        protected virtual bool IsFinished()
        {
            return true;
        }

        /// <summary>
        /// グリッドカーソルとスキルの使用者との紐づけを解除し、カーソルを使用者のタイルへ戻します(ターゲットカーソルは非表示)。
        /// スキルの終了時(EndAction)に呼び出してください
        /// </summary>
        protected void ReturnGridCursorToOwner()
        {
            _stageCtrl.UnbindGridCursor();
            _stageCtrl.ApplyGridCursor2CharacterTile( _owner );
            _stageCtrl.SetActiveGridCursor( true );
            _stageCtrl.SetActiveTargetCursor( false );
        }

        /// <summary>
        /// 対象全員へのダメージを算出します。対象の予測変動量(パラメータウィンドウの表示)にも反映しますが、
        /// 連携攻撃の場合は、確認画面で設定された全参加者の合計を個々の値で上書きしないよう、反映しません
        /// </summary>
        protected void SetupDamage( BattleCharacterCoordinator btlCharaCdr, IEnumerable<Character> targets )
        {
            _hpChanges.Clear();

            foreach( var target in targets )
            {
                var ( single, total ) = btlCharaCdr.CalculateExpectedHpChange( _owner, target );
                _hpChanges[target] = single;

                if( !IsCooperative ) { target.BattleParams.TmpParam.SetExpectedHpChange( single, total ); }
            }
        }

        /// <summary>
        /// 対象に1回の攻撃で与えるHPの変動量を取得します(SetupDamageで算出した値)
        /// </summary>
        protected int GetHpChange( Character target ) => _hpChanges[target];

        /// <summary>
        /// ApplyDamageToTargetで与えるダメージの、命中の効果音。既定では使用者の武器等による攻撃の音を用います
        /// </summary>
        protected virtual SoundEffectData HitSe => _owner.AttackHitSe;

        /// <summary>
        /// 対象キャラクターに1回分のダメージを与えます(BattleLogicBase.ReceiveAttackHit参照)
        /// </summary>
        protected void ApplyDamageToTarget( Character target )
        {
            target.BattleLogic.ReceiveAttackHit( _owner, GetHpChange( target ), DAMAGE_DISPLAY_TIME, HitSe );
            CountDealtHits( 1 );
            WaitForDeathIfDefeated( target );
        }

        /// <summary>
        /// 与えた命中の数を加算します
        /// </summary>
        private void CountDealtHits( int hitNum )
        {
            _dealtHitNum += hitNum;
        }

        /// <summary>
        /// 対象キャラクターが倒れている場合、死亡アニメーションの完了を待つ対象に加えます
        /// </summary>
        protected void WaitForDeathIfDefeated( Character target )
        {
            if( target.BattleLogic.IsDefeated ) { _deathWaiter.Track( target ); }
        }

        /// <summary>
        /// エフェクト(TimelineEffectPlayerを持つプレハブ)を再生し、エフェクト内に設定された EffectEventID.APPLY_EFFECT のタイミングで効果を適用します
        /// (タイミングはエフェクトのTimeline上のEffectEventMarkerで調整)。
        /// プレハブが未設定、またはTimelineEffectPlayerを持たない場合は、演出無しで即座に効果を適用します
        /// </summary>
        /// <param name="prefab">エフェクトのプレハブ</param>
        /// <param name="parent">エフェクトの親(nullの場合は親を持たない)</param>
        /// <param name="position">エフェクトの位置(親がある場合は親からの相対位置)</param>
        /// <param name="applyEffect">効果を適用する処理(適用する効果が無い、見た目のみのエフェクトの場合はnull)</param>
        /// <returns>再生したエフェクト(再生しなかった場合はnull)</returns>
        protected TimelineEffectPlayer PlayTimelineEffect( GameObject prefab, Transform parent, Vector3 position, Action applyEffect )
        {
            if( prefab == null )
            {
                applyEffect?.Invoke();
                return null;
            }

            var effectObj = _hierarchyBld.CreateGameObject( prefab, true, prefab.name );
            var player    = effectObj.GetComponent<TimelineEffectPlayer>();
            if( player == null )
            {
                Debug.LogWarning( $"{prefab.name} に TimelineEffectPlayer が付いていないため、即座に効果を適用します。" );
                UnityEngine.Object.Destroy( effectObj );
                applyEffect?.Invoke();
                return null;
            }

            if( parent != null )
            {
                effectObj.transform.SetParent( parent, false );
                effectObj.transform.localPosition = position;
            }
            else
            {
                effectObj.transform.position = position;
            }

            player.OnEffectEvent += id =>
            {
                if( id == EffectEventID.APPLY_EFFECT ) { applyEffect?.Invoke(); }
            };
            player.Play();
            _effects.Add( player );

            return player;
        }

        /// <summary>
        /// PlayTimelineEffectで再生したエフェクトが、全て再生を終えたかを返します
        /// </summary>
        protected bool IsAllTimelineEffectsFinished()
        {
            return _effects.TrueForAll( effect => effect == null || effect.IsFinished );
        }

        /// <summary>
        /// skillID に対応するカメラデータを読み込み、target を注視するオフセット型カメラ演出(TargetOffsetCameraProcess)を
        /// _cameraProcess に設定します。データファイルが存在しない場合は既定値1フェーズ分を使用します。
        /// データが複数フェーズを持つ場合、継承先が任意のタイミングで _cameraProcess.TransitNextPhase() を呼ぶことで
        /// 次フェーズ(例: 被弾直前の寄りアングル)へ連続的に遷移できます。
        /// 継承先は読み込むスキルIDと注視対象キャラクターを指定するだけで済みます。
        /// 連携攻撃の一部として使用されている場合は何も設定しません。
        /// なお、使用者がプレイヤー以外(敵・第三勢力)の場合は、カメラの向きを保ったまま少しだけ寄る演出(ApproachCameraProcess)を設定します。
        /// </summary>
        protected void SetupCameraProcess( ActiveSkillID skillID, Character target )
        {
            if( target == null ) { return; }

            // 連携攻撃のカメラは、連携の開始から終了まで連携攻撃用のカメラ(CooperativeSequenceCameraHandler)のみで制御する
            if( IsCooperative ) { return; }

            // 攻撃者→対象方向を基準にカメラを回り込ませる演出はプレイヤーのみとし、
            // 敵・第三勢力はカメラの向きを保ったまま少しだけ寄る
            if( _owner.GetStatusRef.characterTag != CHARACTER_TAG.PLAYER )
            {
                _cameraProcess = _btlCamCtrl?.CreateNpcSkillCameraProcess( _owner, target );
                return;
            }

            var camParams = _btlFileLoader?.LoadSkillCameraParams( skillID );
            BattleCameraController.CameraParamData[] phases = ( camParams != null && camParams.Count > 0 && camParams[0].Length > 0 )
                ? camParams[0]
                : new[]
                {
                    new BattleCameraController.CameraParamData
                    {
                        XZDistance = DEFAULT_CAMERA_XZ_DISTANCE,
                        Height     = DEFAULT_CAMERA_HEIGHT,
                        Duration   = DEFAULT_CAMERA_DURATION,
                    }
                };

            _cameraProcess = new TargetOffsetCameraProcess( _owner, target, phases );
        }
    }
}
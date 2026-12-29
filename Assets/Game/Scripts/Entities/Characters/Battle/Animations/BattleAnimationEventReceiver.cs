using Frontier.Battle;
using Frontier.Combat;
using Frontier.Sound;
using Frontier.Stage;
using UnityEngine;
using Zenject;

namespace Frontier.Entities
{
    [SerializeField]
    public class BattleAnimationEventReceiver : MonoBehaviour, IBasicAnimationEvent, IParryAnimationEvent
    {
        [Inject] private StageController _stageCtrl                         = null;
        [Inject] private CombatSkillEventController _combatSkillEventCtrl   = null;
        [Inject] private BattleRoutineController _btlRtnCtrl                = null;
        [Inject] private SoundEffectPlayer _sePlayer                        = null;

        private ReadOnlyReference<Character> _readOnlyOwner                         = null;
        private ReadOnlyReference<Bullet> _readOnlyBullet                           = null;
        private ReadOnlyReference<BattleLogicBase> _readOnlyBattleLogic             = null;
        private ReadOnlyReference<BattleCameraController> _readOnlyBattleCameraCtrl = null;
        private SoundEffectHandle _bulletFireSeHandle;                              // 次の弾を撃つ際に消すための、直前の弾の発射音

        public bool IsAttacked { get; set; } = false;                               // 攻撃対象にダメージを与えたか
        public bool IsAttackTimingReached { get; set; } = false;                    // 攻撃アニメーションの攻撃のタイミング(近接は当たる瞬間、遠隔は弾を撃つ瞬間)に達したか。攻撃対象の設定の有無を問わない
        public bool IsMagicCast { get; set; } = false;                              // 魔法の発動タイミング(CastMagicOnAnimEvent)に達したか
        private bool _usesMeleeAttackAnim = false;                                  // 弾を持つキャラクターが近接攻撃を行う際の、専用の攻撃アニメーションを用いるか
        public int AtkRemainingNum { get; private set; } = 0;                       // 攻撃シーケンスにおける残り攻撃回数

        /// <summary>
        /// 攻撃シーケンスにおける攻撃(複数回攻撃の場合は、その一連の攻撃)を開始します。
        /// 近接・遠隔を問わず、攻撃アニメーションを再生する前に呼び出してください
        /// </summary>
        /// <param name="addAtkNum">追加の攻撃回数(SkillModifiedParameter.AddAtkNum)</param>
        /// <param name="isMelee">近接攻撃か(falseの場合は弾を撃つ遠隔攻撃)</param>
        /// <returns>最初に再生する攻撃アニメーションのタグ</returns>
        public AnimDatas.AnimeConditionsTag BeginAttack( int addAtkNum, bool isMelee )
        {
            IsAttacked      = false;
            AtkRemainingNum = addAtkNum;
            // 弾を持つキャラクターの通常の攻撃アニメーションは弾を撃つものであるため、近接攻撃では専用のものを用いる
            _usesMeleeAttackAnim = isMelee && _readOnlyBullet.Value != null;

            return AnimDatas.GetAttackTag( AtkRemainingNum, _usesMeleeAttackAnim );
        }

        /// <summary>
        /// BeginAttackで開始した攻撃(複数回攻撃の場合は、その一連の攻撃)のアニメーションが終了したかを判定します
        /// </summary>
        public bool IsEndAttackAnimation()
        {
            var animCtrl = _readOnlyOwner.Value.AnimCtrl;

            return animCtrl.IsEndAnimationOnConditionTag( AnimDatas.GetAttackTag( 0, _usesMeleeAttackAnim ) ) ||         // 複数回攻撃では、最後の攻撃の終了をもって終了とする
                ( _readOnlyBattleLogic.Value.GetOpponent().BattleLogic.IsDeclaredDead && animCtrl.IsEndCurrentAnimation() );   // 複数回攻撃時でも、途中で相手が死亡することが確約される場合は攻撃を終了する
        }

        /// <summary>
        /// 特に何もしませんが、アクティブ設定のチェックボックスをInspector上に出現させるために定義
        /// </summary>
        void Update() { }

        public void Dispose()
        {
            _readOnlyOwner              = null;
            _readOnlyBullet             = null;
            _readOnlyBattleLogic        = null;
            _readOnlyBattleCameraCtrl   = null;
        }

        public void Regist( Character owner, BattleCameraController btlCamCtrl )
        {
            _readOnlyOwner              = new ReadOnlyReference<Character>( owner );
            _readOnlyBullet             = new ReadOnlyReference<Bullet>( owner.GetBullet() );
            _readOnlyBattleLogic        = new ReadOnlyReference<BattleLogicBase>( owner.BattleLogic );
            _readOnlyBattleCameraCtrl   = new ReadOnlyReference<BattleCameraController>( btlCamCtrl );
        }

        /// <summary>
        /// 死亡処理を開始します
        /// ※各キャラクターのアニメーションから呼ばれます(DIEアニメーションの最終フレーム付近)
        /// 単独攻撃・複数体を巻き込むスキル・連携攻撃・カウンターなど、死因を問わず
        /// キャラクター自身がここで死亡を通知する形になっているため、呼び出し側で個別に死亡判定を行う必要はありません。
        /// </summary>
        public void DieOnAnimEvent()
        {
            var owner = _readOnlyOwner.Value;
            if( owner == null ) { return; }

            var key = new CharacterKey( owner.GetStatusRef.characterTag, owner.GetStatusRef.characterIndex );
            _btlRtnCtrl.BtlCharaCdr.NotifyCharacterDied( key );
        }

        /// <summary>
        /// キャラクターに設定されている弾を発射します
        /// ※各キャラクターのアニメーションから呼ばれます
        /// </summary>
        public void FireBulletOnAnimEvent()
        {
            IsAttackTimingReached = true;

            if( _readOnlyBullet.Value == null || _readOnlyBattleLogic.Value.GetOpponent() == null ) { return; }

            _readOnlyBullet.Value.gameObject.SetActive( true );

            // 複数回攻撃で長い発射音が重なって濁らないよう、直前の弾の発射音を消してから鳴らす
            _sePlayer.FadeOut( _bulletFireSeHandle, Constants.BULLET_FIRE_SE_FADE_TIME );
            _bulletFireSeHandle = _sePlayer.Play( _readOnlyOwner.Value.BulletFireSe );

            // 射出地点、目標地点などを設定して弾を発射
            var firingPoint = transform.position;
            firingPoint.y += _readOnlyOwner.Value.CameraParam.UICameraLookAtCorrectY;
            _readOnlyBullet.Value.SetFiringPoint( firingPoint );
            var targetCoordinate = _readOnlyBattleLogic.Value.GetOpponent().transform.position;
            targetCoordinate.y += _readOnlyBattleLogic.Value.GetOpponent().CameraParam.UICameraLookAtCorrectY;
            _readOnlyBullet.Value.SetTargetCoordinate( targetCoordinate );
            var gridLength = _stageCtrl.CalcurateGridLength( _readOnlyOwner.Value.BattleParams.TmpParam.CurrentTileIndex, _readOnlyBattleLogic.Value.GetOpponent().BattleParams.TmpParam.CurrentTileIndex );
            _readOnlyBullet.Value.SetFlightTimeFromGridLength( gridLength );
            _readOnlyBullet.Value.StartUpdateCoroutine( HurtOpponentByAnimation );
            _readOnlyBattleCameraCtrl.Value.TransitNextPhaseCameraParam( null, _readOnlyBullet.Value.transform );   // 発射と同時に次のカメラパラメータを適用

            // 複数回攻撃では、直前の弾が当たった後も、この弾が当たるまで攻撃を終えないようにする
            IsAttacked = false;

            // 弾が当たる前に次の攻撃へ移るため、この弾で相手が倒されるかどうかを予測して判定する
            // (連携攻撃の途中で後続のヒットが予定されている場合は、近接攻撃(IsDefeated)と同様に倒れたとはみなさない)
            var opponent = _readOnlyBattleLogic.Value.GetOpponent();
            ContinueAttackIfRemaining( _readOnlyBattleLogic.Value.WillDefeatByNextHit( opponent ) );
        }

        /// <summary>
        /// 複数回攻撃において、攻撃回数が残っていれば次の攻撃アニメーションへ遷移させます。
        /// 相手が倒れる場合は、攻撃回数が残っていても攻撃を終えます(IsDeclaredDeadを立て、攻撃シーケンス側で終了を判定させる)
        /// ※近接攻撃は攻撃が当たった時点、遠隔攻撃は弾を発射した時点で呼び出します
        /// </summary>
        /// <param name="isOpponentDefeated">この攻撃で相手が倒れるか</param>
        private void ContinueAttackIfRemaining( bool isOpponentDefeated )
        {
            var opponent = _readOnlyBattleLogic.Value.GetOpponent();
            if( opponent == null ) { return; }

            opponent.BattleLogic.IsDeclaredDead = isOpponentDefeated;
            if( isOpponentDefeated )
            {
                AtkRemainingNum = 0;
                return;
            }

            if( 0 < AtkRemainingNum )
            {
                --AtkRemainingNum;
                _readOnlyOwner.Value.AnimCtrl.SetAnimator( AnimDatas.GetAttackTag( AtkRemainingNum, _usesMeleeAttackAnim ) );
            }
        }

        /// <summary>
        /// 攻撃対象(BattleLogicBase.SetAttackTargets)にダメージを与えます
        /// ※各キャラクターの攻撃アニメーションの、攻撃が相手に当たるタイミングで呼ばれます(通常攻撃・スキル共通)
        ///   攻撃対象が設定されていない場合は何も起こりません
        ///   (スキル専用のアニメーションを持たないキャラクターがスキルを使用した際に、代わりに攻撃アニメーションが再生された場合等。ダメージはスキル側で与える)
        /// </summary>
        public void AttackOpponentOnAnimEvent()
        {
            IsAttackTimingReached = true;

            HitAttackTargets();

            // 近接攻撃の複数回攻撃では、攻撃が当たった時点で次の攻撃へ移る(相手が倒れた場合は攻撃を終える)
            // (スキル(PartOfRangeAttackSA等)の実行中は対戦相手が設定されていないため、何も行わない)
            var opponent = _readOnlyBattleLogic.Value.GetOpponent();
            if( opponent != null ) { ContinueAttackIfRemaining( opponent.BattleLogic.IsDefeated ); }
        }

        /// <summary>
        /// 攻撃対象にダメージを与えます
        /// ※ 弾の着弾以外では近接攻撃アニメーションからも呼び出される設計です
        ///    近接攻撃キャラクターの攻撃アニメーションの適当なフレームでこのメソッドイベントを挿入してください
        /// </summary>
        public void HurtOpponentByAnimation()
        {
            HitAttackTargets();
        }

        /// <summary>
        /// 攻撃対象全員にダメージを与え、与えたことを記録します
        /// </summary>
        private void HitAttackTargets()
        {
            if( _readOnlyBattleLogic.Value.HitAttackTargets() ) { IsAttacked = true; }
        }

        public void DashStart()
        {

        }

        /// <summary>
        /// 移動を伴うスキル(ジャンプ斬り等)のモーションにおいて、刃が相手に当たるタイミングを示す目印です。
        /// ※各キャラクターのアニメーションに設定されますが、実行時には何も行いません。
        ///   イベントの時刻はエディタ上で AnimStateLengthTableBuilder が収集し、スキル側はその時刻からモーションの開始タイミングを逆算します。
        ///   (受け取り側のメソッドが存在しない場合、Unityがエラーを出力するため定義しています)
        /// </summary>
        public void SkillStrikeOnAnimEvent()
        {
        }

        /// <summary>
        /// 魔法スキルのモーションにおいて、魔法を発動する(エフェクトを発生させる)タイミングを通知します。
        /// ※各キャラクターの魔法モーション(AnimDatas.AnimeConditionsTag.CAST)から呼ばれます。
        ///   何を発動するかは魔法スキル側(MagicSABase)が IsMagicCast を参照して決めるため、ここでは記録のみ行います。
        ///   (他のモーションと共用しているクリップでは、魔法スキルの実行中以外にも呼ばれますが、記録するだけのため影響はありません)
        /// </summary>
        public void CastMagicOnAnimEvent()
        {
            IsMagicCast = true;
        }

        /// <summary>
        /// パリィイベントを開始します
        /// MEMO ; パリィは各キャラクターの攻撃アニメーションに設定されたタイミングから開始するため、
        ///        パリィを行うキャラクターのアニメーションではなく、
        ///        その対戦相手のアニメーションから呼ばれることに注意してください
        /// </summary>
        public void StartParryOnAnimEvent()
        {
            // 対戦相手が存在しない場合はパリィの対象とならないため何もしない(AttackOpponentOnAnimEventと同様)
            if( _readOnlyBattleLogic.Value.GetOpponent() == null ) { return; }

            var opponentBattleLogic = _readOnlyBattleLogic.Value.GetOpponent().BattleLogic;
            if( opponentBattleLogic.GetUsingSkillSlotIndexById( ActiveSkillID.PARRY ) < 0 ) { return; }

            var parrySkillNotifier = opponentBattleLogic.GetSkillNotifier<ParrySkillNotifier>( ActiveSkillID.PARRY );
            NullCheck.AssertNotNull( parrySkillNotifier, nameof( parrySkillNotifier ) );

            parrySkillNotifier.StartParryJudgeEvent();
        }

        /// <summary>
        /// 相手の攻撃を弾く動作を行います
        /// ※各キャラクターのパリィ用アニメーションから呼ばれます
        /// </summary>
        public void ParryAttackOnAnimEvent()
        {
            if( _readOnlyBattleLogic.Value.GetOpponent() == null ) { return; }

            var opponentBattleLogic = _readOnlyBattleLogic.Value.GetOpponent().BattleLogic;
            if( opponentBattleLogic.GetUsingSkillSlotIndexById( ActiveSkillID.PARRY ) < 0 ) { return; }

            var parrySkillNotifier = opponentBattleLogic.GetSkillNotifier<ParrySkillNotifier>( ActiveSkillID.PARRY );
            NullCheck.AssertNotNull( parrySkillNotifier, nameof( parrySkillNotifier ) );

            parrySkillNotifier.ParryOpponentEvent();
        }

        /// <summary>
        /// パリィの判定が得られる以前に、パリィによる振り払いモーションが再生されてしまうとまずいため、
        /// 振り払い直前でアニメーションを停止するために用います
        /// ※各キャラクターのパリィ用アニメーションから呼ばれます
        /// </summary>
        public void StopParryAnimationOnAnimEvent()
        {
            ParrySkillHandler parrySkillHdlr = _combatSkillEventCtrl.CurrentSkillHandler as ParrySkillHandler;
            if( parrySkillHdlr == null ) return;

            if( !parrySkillHdlr.IsJudgeEnd() )
            {
                _readOnlyOwner.Value.GetTimeScale.Stop();
            }
        }
    }
}
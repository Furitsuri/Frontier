using Frontier.Battle;
using Frontier.Entities;
using Frontier.Stage;
using System.Collections.Generic;
using UnityEngine;
using Zenject;

namespace Frontier.Combat
{
    /// <summary>
    /// 通常攻撃として実行するスキル(ダブルストライク等。ActiveSkillsData.IsNormalAttackSkill)を、連携攻撃の一部として実行する処理です。
    /// 単独で使用する場合は通常攻撃のシーケンスで実行されますが(SequenceFacade.RegistSkillAction)、
    /// 連携攻撃は各エントリをスキルの処理(SkillActionBase)として並行して進めるため、こちらで実行します。
    /// 対象の方へ向き直った後、その場で通常攻撃と同じ攻撃モーションを再生し(複数回攻撃は攻撃回数分の連撃)、
    /// 攻撃アニメーションのイベントのタイミングでダメージを与えます。
    /// 攻撃の前に固有の演出等を行うスキルは、このクラスを継承し、BeginPreAttack・UpdatePreAttackで定義します。
    /// パリィ・カウンター等の、通常攻撃のシーケンス中の反応は扱いません(スキルによる攻撃と同様)。
    /// </summary>
    public class NormalAttackSkillSA : SkillActionBase
    {
        private enum Phase { ROTATE, PRE_ATTACK, ATTACK, DONE }

        private Phase      _phase;
        private float      _elapsedTime;
        private Quaternion _initialRotation;
        private Quaternion _destRotation;

        protected Character _target;

        /// <summary>
        /// 対象1体につき、1回 + スキルの使用ONで加算された追加の攻撃回数だけダメージを与えます
        /// </summary>
        public override int HitNumPerTarget => 1 + _owner.BattleParams.SkillModifiedParam.AddAtkNum;

        [Inject]
        public NormalAttackSkillSA( Character owner, List<CharacterKey> targetCharaKeys, BattleRoutineController btlRtnCtrl, StageController stageCtrl )
            : base( owner, targetCharaKeys, btlRtnCtrl, stageCtrl )
        {
            // 通常攻撃と同じ選び方のため、対象は1体
            _target = ( 0 < _targetCharacters.Count ) ? _targetCharacters[0] : null;
        }

        protected override void StartAction()
        {
            _elapsedTime = 0f;
            _phase       = ( _target != null ) ? Phase.ROTATE : Phase.DONE;
            if( _target == null ) { return; }

            SetupDamage( _btlCharaCdr, _targetCharacters );

            Vector3 toTarget = _target.GetPosition() - _owner.GetPosition();
            toTarget.y = 0f;
            _initialRotation = _owner.GetRotation();
            _destRotation    = ( toTarget.sqrMagnitude < 0.0001f ) ? _initialRotation : Quaternion.LookRotation( toTarget );
        }

        protected override void EndAction()
        {
            base.EndAction();

            // 連携の最後の使用者の場合に、カーソル(とそれを追うカメラ)が他の使用者のタイルへ戻ったままにならないようにする
            ReturnGridCursorToOwner();
        }

        protected override void UpdateAction()
        {
            switch( _phase )
            {
                case Phase.ROTATE:
                    _elapsedTime += DeltaTimeProvider.DeltaTime;
                    float t = Mathf.SmoothStep( 0f, 1f, Mathf.Clamp01( _elapsedTime / Constants.ATTACK_ROTATIION_TIME ) );
                    _owner.SetRotation( Quaternion.Lerp( _initialRotation, _destRotation, t ) );

                    if( 1f <= t )
                    {
                        _phase = Phase.PRE_ATTACK;
                        BeginPreAttack();
                        if( UpdatePreAttack() ) { BeginAttack(); }
                    }
                    break;

                case Phase.PRE_ATTACK:
                    if( UpdatePreAttack() ) { BeginAttack(); }
                    break;

                case Phase.ATTACK:
                    Vector3 position = _owner.GetPosition();
                    if( _owner.BattleLogic.CombatAnimSeq.UpdateSequence( position, position ) )
                    {
                        WaitForDeathIfDefeated( _target );
                        _phase = Phase.DONE;
                    }
                    break;
            }
        }

        protected override bool IsFinished() => _phase == Phase.DONE;

        /// <summary>
        /// 対象の方へ向き直った時点で1度だけ呼ばれます。攻撃の前に行う演出等を開始してください
        /// </summary>
        protected virtual void BeginPreAttack() { }

        /// <summary>
        /// 攻撃の前に行う演出等を毎フレーム更新します。trueを返した時点で攻撃を開始します
        /// </summary>
        protected virtual bool UpdatePreAttack() => true;

        /// <summary>
        /// 攻撃モーションを開始します。
        /// 複数回攻撃の連撃(BattleAnimationEventReceiver.ContinueAttackIfRemaining)と攻撃の終了判定は対戦相手を参照するため、対象を対戦相手として設定します。
        /// ダメージは、連携攻撃の全参加者の合計が設定されている対象の予測変動量ではなく、このスキル自身の1回分の変動量で与えるよう、攻撃対象の設定を上書きします
        /// </summary>
        private void BeginAttack()
        {
            var logic = _owner.BattleLogic;
            logic.SetOpponentCharacter( _target );
            logic.SetAttackTargets( new[] { _target }, GetHpChange, DAMAGE_DISPLAY_TIME );
            logic.RegisterCombatAnimation( logic.IsRangedAttackTo( _target ) ? COMBAT_ANIMATION_TYPE.RANGED : COMBAT_ANIMATION_TYPE.CLOSED_IN_PLACE );
            logic.CombatAnimSeq.StartSequence();

            _phase = Phase.ATTACK;
        }
    }
}

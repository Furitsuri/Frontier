using Frontier.Battle;
using Frontier.Entities;
using Frontier.Stage;
using System.Collections.Generic;

namespace Frontier.Combat
{
    /// <summary>
    /// 範囲の一部(TargetingMode.PART_OF_RANGE)を対象とし、対象全員に効果を及ぼすスキルの共通処理です。
    /// 使用者のモーションの再生と、対象への効果(攻撃・回復等)を並行して行い、両方が終わった時点で終了します。
    /// 派生クラスでは、使用者のモーション(UseMotionTag)と、効果の開始・更新・終了判定を定義します。
    /// 対象(キャラクター・タイル)に出すエフェクトは、PlayTimelineEffect(SkillActionBase)で再生します(終了時に破棄されます)。
    /// MEMO : TargetingMode.PART_OF_RANGEのスキルは、必ずこのクラスの派生クラスで実行します(ActiveSkillsData.CreateSkillAction参照)
    /// </summary>
    public abstract class PartOfRangeSABase : SkillActionBase
    {
        private enum PartOfRangeSAState
        {
            WAIT_MOTION_AND_EFFECT,
            END
        }

        private const float MOTION_BLEND_TIME = 0.1f;  // 使用者のモーションの開始・終了時のブレンド時間(秒)

        private PartOfRangeSAState _state;
        private bool _isMotionEnded;

        /// <summary>
        /// スキルの使用時に、使用者が再生するモーション。
        /// 使用者のAnimatorに存在しない場合は代わりのモーション(AnimDatas.FALLBACK_TAGS)を用い、それも無ければ再生せずに終了したものとして扱います
        /// </summary>
        protected abstract AnimDatas.AnimeConditionsTag UseMotionTag { get; }

        protected PartOfRangeSABase( Character owner, List<CharacterKey> targetCharaKeys, BattleRoutineController btlRtnCtrl, StageController stageCtrl )
            : base( owner, targetCharaKeys, btlRtnCtrl, stageCtrl )
        {
        }

        protected override void StartAction()
        {
            base.StartAction();

            BeginEffect();

            _isMotionEnded = false;
            _owner.AnimCtrl.PlayFromStart( UseMotionTag, MOTION_BLEND_TIME );
            _state = PartOfRangeSAState.WAIT_MOTION_AND_EFFECT;
        }

        protected override void UpdateAction()
        {
            base.UpdateAction();

            if( _state != PartOfRangeSAState.WAIT_MOTION_AND_EFFECT ) { return; }

            UpdateEffect();

            if( !_isMotionEnded && !_owner.AnimCtrl.IsInTransition() && _owner.AnimCtrl.IsEndAnimationOnConditionTag( UseMotionTag ) )
            {
                _isMotionEnded = true;
                OnMotionEnded();
                _owner.AnimCtrl.PlayFromStart( AnimDatas.AnimeConditionsTag.WAIT, MOTION_BLEND_TIME );
            }

            if( _isMotionEnded && IsEffectFinished() )
            {
                _state = PartOfRangeSAState.END;
            }
        }

        protected override void EndAction()
        {
            base.EndAction();

            ReturnGridCursorToOwner();
        }

        protected override bool IsFinished()
        {
            return _state == PartOfRangeSAState.END;
        }

        /// <summary>
        /// 対象への効果を開始します(使用者のモーションの再生開始と同時に呼ばれます)
        /// </summary>
        protected abstract void BeginEffect();

        /// <summary>
        /// 対象への効果を毎フレーム更新します。使用者のモーションが終わるまでの間も呼ばれます
        /// </summary>
        protected virtual void UpdateEffect() { }

        /// <summary>
        /// 使用者のモーションが終わった時点で呼ばれます
        /// </summary>
        protected virtual void OnMotionEnded() { }

        /// <summary>
        /// 対象への効果が終わったかを返します。使用者のモーションが終わり、かつこれがtrueとなった時点でスキルを終了します
        /// </summary>
        protected virtual bool IsEffectFinished() => true;
    }
}

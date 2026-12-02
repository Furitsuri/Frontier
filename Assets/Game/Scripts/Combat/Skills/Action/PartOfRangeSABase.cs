using Frontier.Battle;
using Frontier.Entities;
using Frontier.Stage;
using System;
using System.Collections.Generic;
using UnityEngine;
using Zenject;

namespace Frontier.Combat
{
    /// <summary>
    /// 範囲の一部(TargetingMode.PART_OF_RANGE)を対象とし、対象全員に効果を及ぼすスキルの共通処理です。
    /// 使用者のモーションの再生と、対象への効果(攻撃・回復等)を並行して行い、両方が終わった時点で終了します。
    /// 派生クラスでは、使用者のモーション(UseMotionTag)と、効果の開始・更新・終了判定を定義します。
    /// 対象(キャラクター・タイル)に出すエフェクトは、PlayTimelineEffectで再生します(終了時に破棄されます)。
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

        [Inject] private HierarchyBuilderBase _hierarchyBld = null;

        private PartOfRangeSAState _state;
        private bool _isMotionEnded;
        private readonly List<TimelineEffectPlayer> _effects = new List<TimelineEffectPlayer>();   // 再生したエフェクト(終了時に破棄する)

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

            foreach( var effect in _effects )
            {
                if( effect != null ) { UnityEngine.Object.Destroy( effect.gameObject ); }
            }
            _effects.Clear();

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

        /// <summary>
        /// エフェクト(TimelineEffectPlayerを持つプレハブ)を再生し、エフェクト内に設定された EffectEventID.APPLY_EFFECT のタイミングで効果を適用します
        /// (タイミングはエフェクトのTimeline上のEffectEventMarkerで調整)。
        /// プレハブが未設定、またはTimelineEffectPlayerを持たない場合は、演出無しで即座に効果を適用します
        /// </summary>
        /// <param name="prefab">エフェクトのプレハブ</param>
        /// <param name="parent">エフェクトの親(nullの場合は親を持たない)</param>
        /// <param name="position">エフェクトの位置(親がある場合は親からの相対位置)</param>
        /// <param name="applyEffect">効果を適用する処理</param>
        protected void PlayTimelineEffect( GameObject prefab, Transform parent, Vector3 position, Action applyEffect )
        {
            if( prefab == null )
            {
                applyEffect();
                return;
            }

            var effectObj = _hierarchyBld.CreateGameObject( prefab, true, prefab.name );
            var player    = effectObj.GetComponent<TimelineEffectPlayer>();
            if( player == null )
            {
                Debug.LogWarning( $"{prefab.name} に TimelineEffectPlayer が付いていないため、即座に効果を適用します。" );
                UnityEngine.Object.Destroy( effectObj );
                applyEffect();
                return;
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
                if( id == EffectEventID.APPLY_EFFECT ) { applyEffect(); }
            };
            player.Play();
            _effects.Add( player );
        }

        /// <summary>
        /// PlayTimelineEffectで再生したエフェクトが、全て再生を終えたかを返します
        /// </summary>
        protected bool IsAllTimelineEffectsFinished()
        {
            return _effects.TrueForAll( effect => effect == null || effect.IsFinished );
        }
    }
}

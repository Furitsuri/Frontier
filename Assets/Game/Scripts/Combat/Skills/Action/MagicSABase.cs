using Frontier.Battle;
using Frontier.Entities;
using Frontier.Sound;
using Frontier.Stage;
using System.Collections.Generic;

namespace Frontier.Combat
{
    /// <summary>
    /// 魔法スキルの共通処理です。
    /// 使用者は全ての魔法スキルで共通のモーション(AnimDatas.AnimeConditionsTag.CAST)を再生し、
    /// モーション内のアニメーションイベント(BattleAnimationEventReceiver.CastMagicOnAnimEvent)のタイミングで魔法を発動(OnCast)します。
    /// 発動後のエフェクトや効果の適用は、派生クラス(魔法ごと)で定義します。
    /// MEMO : イベントを持たないモーションで代用しているキャラクターや、モーション自体を持たないキャラクターの場合は、
    ///        モーションの終了時に発動します(発動しないままスキルが終わらないようにするため)
    /// </summary>
    public abstract class MagicSABase : PartOfRangeSABase
    {
        private bool _isCast;   // 魔法を発動したか

        /// <summary>
        /// 魔法は使用者の武器等による攻撃ではないため、その命中の効果音は鳴らしません(魔法固有の音を鳴らす場合は派生クラスで指定する)
        /// </summary>
        protected override SoundEffectData HitSe => null;

        protected sealed override AnimDatas.AnimeConditionsTag UseMotionTag => AnimDatas.AnimeConditionsTag.CAST;

        protected MagicSABase( Character owner, List<CharacterKey> targetCharaKeys, BattleRoutineController btlRtnCtrl, StageController stageCtrl )
            : base( owner, targetCharaKeys, btlRtnCtrl, stageCtrl )
        {
        }

        protected sealed override void BeginEffect()
        {
            _isCast = false;
            _owner.BtlAnimReceiver.IsMagicCast = false;

            BeginCasting();
        }

        protected sealed override void UpdateEffect()
        {
            if( !_isCast && _owner.BtlAnimReceiver.IsMagicCast ) { Cast(); }

            if( _isCast ) { UpdateCastEffect(); }
        }

        protected sealed override void OnMotionEnded()
        {
            if( !_isCast ) { Cast(); }
        }

        protected sealed override bool IsEffectFinished()
        {
            return _isCast && IsCastEffectFinished();
        }

        /// <summary>
        /// 使用者のモーションの再生開始と同時に呼ばれます。発動前に済ませておく処理(向きの変更・ダメージの算出等)を行います
        /// </summary>
        protected virtual void BeginCasting() { }

        /// <summary>
        /// 魔法を発動するタイミングで1度だけ呼ばれます。エフェクトの再生等を開始してください
        /// </summary>
        protected abstract void OnCast();

        /// <summary>
        /// 魔法の発動後、毎フレーム呼ばれます
        /// </summary>
        protected virtual void UpdateCastEffect() { }

        /// <summary>
        /// 発動した魔法の効果(エフェクト・効果の適用)が終わったかを返します
        /// </summary>
        protected abstract bool IsCastEffectFinished();

        private void Cast()
        {
            _isCast = true;
            OnCast();
        }
    }
}

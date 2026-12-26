using Frontier.Battle;
using Frontier.Combat;
using System;
using System.Collections.Generic;

namespace Frontier.Entities
{
    /// <summary>
    /// 攻撃対象選択中、対象キャラクター全員の頭上HPゲージへ、予測ダメージ分の点滅表示を反映する共通処理です。
    /// SkillTargetSelector・PlAttackState等、対象リスト(attackTargetCharaKeys)が変化しうるタイミングで
    /// 呼び出してください。呼び出しの都度、全キャラクターの点滅表示を一旦クリアしてから現在の対象リストへ
    /// 改めて反映し直すため、対象の増減を個別に追跡する必要はありません。
    /// 自陣営のHPを吸い取るスキルを使用する場合は、吸い取られる味方のゲージにも減少分を反映し、
    /// 士気が変動する場合(士気が変動するスキル、攻撃による撃破、反撃による撃破)は、両陣営の士気ゲージに変動分を反映します。
    /// 攻撃対象の敵が使用する防御スキルもここで決め直し、反撃される場合は攻撃者自身のゲージにも減少分を反映します。
    /// </summary>
    public static class TargetingPreviewHelper
    {
        /// <param name="focusedTarget">パラメータウィンドウに表示している攻撃対象(敵の防御スキルを踏まえて、予測変動量を設定し直す)</param>
        public static void RefreshPredictionGauges( TargetingRangeContext context, List<CharacterKey> attackTargetCharaKeys, Character focusedTarget = null )
        {
            context.Presenter.ClearAllPredictions();
            context.DefencePlanner?.Clear();

            // 攻撃対象が居ない間はスキルを使用出来ないため、吸い取られる味方の減少分や士気の変動分も表示しない
            if( attackTargetCharaKeys == null || attackTargetCharaKeys.Count <= 0 ) { return; }

            if( context.DefencePlanner != null )
            {
                context.DefencePlanner.Refresh( context.Owner, attackTargetCharaKeys );
                context.BtlRtnCtrl.BtlCharaCdr.ApplyDamageExpect( context.Owner, focusedTarget );
                context.DefencePlanner.ShowCounterPreview( context.Owner, focusedTarget );
            }

            foreach( var key in attackTargetCharaKeys )
            {
                var target = context.BtlRtnCtrl.BtlCharaCdr.GetCharacter( key );
                if( target == null ) { continue; }

                var ( _, total ) = context.BtlRtnCtrl.BtlCharaCdr.CalculateExpectedHpChange( context.Owner, target );
                context.Presenter.SetPredictedDamageOnCharacter( target, -total );
            }

            foreach( var drain in context.BtlRtnCtrl.BtlCharaCdr.ForecastAppliedLifeDrains( context.Owner ) )
            {
                context.Presenter.SetPredictedDamageOnCharacter( drain.Victim, drain.Amount );
            }

            var useSkillIDs = BattleCharacterCoordinator.TryGetToggledTransitSkill( context.Owner, out var skillID ) ? new[] { skillID } : Array.Empty<ActiveSkillID>();
            var defeats     = context.DefencePlanner?.ForecastDefeatMorale( context.Owner, attackTargetCharaKeys, focusedTarget )
                              ?? context.BtlRtnCtrl.BtlCharaCdr.ForecastDefeatMorale( context.Owner, attackTargetCharaKeys );
            context.Presenter.MoraleView.ShowPredictedChange( context.Owner.GetStatusRef.characterTag, useSkillIDs, defeats );
        }
    }
}

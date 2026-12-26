using Frontier.Entities;
using UnityEngine;

namespace Frontier.Combat
{
    /// <summary>
    /// 攻撃を行った場合の結果を予測します。
    /// キャラクターの状態を一切書き換えないため、AIの思考などで任意の攻撃を試算する用途にも使用出来ます。
    /// </summary>
    static public class AttackForecaster
    {
        /// <summary>
        /// attacker が target を攻撃した場合の結果を予測します。
        /// useSkillID を指定した場合は、現在の状態に加えてそのスキルを使用したものとして予測します
        /// (既に適用中のスキルを指定した場合は、二重には加算しません)。
        /// 防御側が攻撃を受ける際に使用するスキル(ガード等)は、適用済みのものに加え、targetUseSkillIDで指定したものが反映されます
        /// </summary>
        /// <param name="attacker">攻撃キャラクター</param>
        /// <param name="target">標的キャラクター</param>
        /// <param name="useSkillID">攻撃時に使用するスキル。ActiveSkillID.NONEの場合は現在の状態のまま予測します</param>
        /// <param name="addAtk">倍率等の補正とは別に、攻撃力へそのまま加算する値(吸い取ったHPを変換した攻撃力等)</param>
        /// <param name="targetUseSkillID">標的が攻撃を受ける際に使用するスキル。ActiveSkillID.NONEの場合は現在の状態のまま予測します</param>
        /// <param name="addAtkMag">スキル自体の倍率とは別に、攻撃力倍率へ加算する値(貫通による減衰等、標的ごとに異なる倍率)</param>
        /// <returns>攻撃結果の予測</returns>
        static public AttackForecast Forecast( Character attacker, Character target, ActiveSkillID useSkillID = ActiveSkillID.NONE, int addAtk = 0, ActiveSkillID targetUseSkillID = ActiveSkillID.NONE, float addAtkMag = 0f )
        {
            var attackerParams      = attacker.BattleParams;
            var skillModified       = attackerParams.SkillModifiedParam;
            int modifiedAtk         = attackerParams.ModifiedParam.Atk;
            int skillGaugeCost        = attackerParams.TmpParam.SkillGaugeConsumption;

            if( ActiveSkillsData.IsValidSkill( useSkillID ) && !attackerParams.IsSkillApplied( useSkillID ) )
            {
                var skillData = ActiveSkillsData.data[( int ) useSkillID];

                skillModified.AddAtkNum         += skillData.AddAtkNum;
                skillModified.AtkMagnification  += skillData.AddAtkMag;
                // BattleParameters.RefreshModifiedParamと同じ算出方法(装備中のパッシブスキル・士気レベルの効果を含む)で補正値を求める
                modifiedAtk                     = attackerParams.CalculateModifiedAtk( attacker.GetStatusRef, skillModified.AtkMagnification );
                skillGaugeCost                    += skillData.Cost;
            }

            if( addAtkMag != 0f )
            {
                skillModified.AtkMagnification  += addAtkMag;
                modifiedAtk                     = attackerParams.CalculateModifiedAtk( attacker.GetStatusRef, skillModified.AtkMagnification );
            }

            int modifiedDef = target.BattleParams.ModifiedParam.Def;
            if( ActiveSkillsData.IsValidSkill( targetUseSkillID ) && !target.BattleParams.IsSkillApplied( targetUseSkillID ) )
            {
                float defMagnification = target.BattleParams.SkillModifiedParam.DefMagnification + ActiveSkillsData.data[( int ) targetUseSkillID].AddDefMag;
                modifiedDef = target.BattleParams.CalculateModifiedDef( target.GetStatusRef, defMagnification );
            }

            int targetDef   = target.GetStatusRef.Def + modifiedDef;
            int attackerAtk = attacker.GetStatusRef.Atk + modifiedAtk + addAtk;
            int damage      = attackerAtk - targetDef;

            var forecast                = new AttackForecast();
            forecast.SingleDamage       = Mathf.Max( damage, 0 );
            forecast.TotalDamage        = Mathf.Max( damage * ( 1 + skillModified.AddAtkNum ), 0 );
            forecast.TargetCurrentHp    = target.GetStatusRef.CurHP;
            forecast.IsDefeat           = forecast.TargetCurrentHp <= forecast.TotalDamage;
            forecast.SkillGaugeCost    = skillGaugeCost;
            forecast.SelfStatusEffects  = AttackForecast.EmptyStatusEffects;

            return forecast;
        }
    }
}

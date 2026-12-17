using UnityEngine;
using static Constants;

namespace Frontier.Combat
{
    /// <summary>
    /// 連携に関する、部隊全体で共通の規則を扱います。
    /// </summary>
    public static class CooperativeSkillRules
    {
        /// <summary>
        /// 連携としてスキルを実行する際に、スキル本来のコストへ上乗せされるスキルゲージの消費量(参加キャラクター1人あたり)を返します。
        /// 基準値(COOPERATIVE_SKILL_SURCHARGE)に部隊全体へ効果のあるアイテムによる増減を加えた値で、0未満にはなりません。
        /// </summary>
        public static int GetSurcharge()
        {
            // TODO: 部隊全体に効果のあるアイテム(所持していれば恒久的に効果が続くもの)の仕組みが出来たら、
            //       所持状況を調べて基準値に増減を加える(例: 軽減するアイテムで-1、呪いのアイテムで+1)。
            //       現時点ではアイテムの所持の仕組みが無いため、基準値をそのまま用いる
            return Mathf.Max( 0, COOPERATIVE_SKILL_SURCHARGE );
        }
    }
}

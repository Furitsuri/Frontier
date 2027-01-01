using Frontier.Entities;
using UnityEngine;

namespace Frontier.Battle
{
    /// <summary>
    /// キャラクターが倒れた際に落とすアニマ量の計算式です。
    /// </summary>
    static public class AnimaDropFormula
    {
        /// <summary>
        /// 指定キャラクターが倒れた際に落とすアニマ量を求めます(端数は切り捨て)。
        /// 味方・第三勢力 : 獲得したアニマの総量 × Constants.ANIMA_DROP_RATE
        /// 敵             : 種別ごとの固定量(EnemyRewardData) + 獲得したアニマの総量 × Constants.ANIMA_DROP_RATE
        /// </summary>
        static public int CalcAmount( in Status status )
        {
            int amount = Mathf.FloorToInt( status.TotalAnima * Constants.ANIMA_DROP_RATE );
            if( status.characterTag == CHARACTER_TAG.ENEMY ) { amount += EnemyRewardData.GetBaseAnima( status.PrefabIndex ); }

            return amount;
        }
    }
}

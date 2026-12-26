using Frontier.Entities;
using System.Collections.Generic;
using UnityEngine;

namespace Frontier.Combat
{
    /// <summary>
    /// 自陣営のHPを吸い取り、攻撃力に変換するスキル(SkillBitFlag.LIFE_DRAIN)の、吸い取る量と変換後の攻撃力を求めます。
    /// AttackForecasterと同様、キャラクターの状態を一切書き換えません。
    /// </summary>
    static public class LifeDrainForecaster
    {
        /// <summary>
        /// 1人のキャラクターから吸い取るHPの量です
        /// </summary>
        public readonly struct Drain
        {
            public readonly Character Victim;
            public readonly int Amount;

            public Drain( Character victim, int amount )
            {
                Victim = victim;
                Amount = amount;
            }
        }

        /// <summary>
        /// スキルを使用した場合に吸い取る相手と量を求めます。
        /// 吸い取った結果HPが1を下回らない量までとし、吸い取れない(既にHPが1の)相手は含みません
        /// </summary>
        /// <param name="user">スキルの使用者(自身からは吸い取らない)</param>
        /// <param name="ownSideCharas">使用者と同じ陣営のキャラクター(使用者を含んでいてもよい)</param>
        /// <param name="skillID">使用するスキル</param>
        static public List<Drain> Forecast( Character user, IEnumerable<Character> ownSideCharas, ActiveSkillID skillID )
        {
            var drains = new List<Drain>();
            if( !ActiveSkillsData.IsLifeDrainSkill( skillID ) ) { return drains; }

            int divisor = ActiveSkillsData.data[( int ) skillID].LifeDrainMaxHpDivisor;
            foreach( var chara in ownSideCharas )
            {
                if( chara == user ) { continue; }

                int amount = Mathf.Min( chara.GetStatusRef.MaxHP / divisor, chara.GetStatusRef.CurHP - 1 );
                if( 0 < amount ) { drains.Add( new Drain( chara, amount ) ); }
            }

            return drains;
        }

        /// <summary>
        /// 吸い取るHPの合計を攻撃力に変換します(端数は切り捨て)
        /// </summary>
        static public int ConvertToAtk( IEnumerable<Drain> drains, ActiveSkillID skillID )
        {
            int total = 0;
            foreach( var drain in drains ) { total += drain.Amount; }

            return ( 0 < total ) ? total / ActiveSkillsData.data[( int ) skillID].LifeDrainHpPerAtk : 0;
        }
    }
}

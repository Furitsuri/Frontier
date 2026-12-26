using Frontier.Entities;
using System;
using System.Collections.Generic;
using UnityEngine;
using static Constants;

namespace Frontier.Battle
{
    /// <summary>
    /// 戦闘中の各陣営の士気を保持し、増減を行います。
    /// 士気を持つのは味方(PLAYER)と敵(ENEMY)のみで、第三勢力(OTHER)は持ちません。
    /// 両陣営の士気は独立しており、一方の増減がもう一方に影響することはありません(両方が高い・低い状態もあり得ます)。
    /// 士気の値に応じて、陣営ごとの士気レベル(0～MORALE_LEVEL_MAX)が決まります。
    /// 値の変化はOnChangedで通知します(画面上部の士気ゲージの表示はMoralePresenterが行います)。
    /// </summary>
    public class MoraleHandler
    {
        private readonly Dictionary<CHARACTER_TAG, int> _morales = new Dictionary<CHARACTER_TAG, int>
        {
            { CHARACTER_TAG.PLAYER, MORALE_INITIAL },
            { CHARACTER_TAG.ENEMY,  MORALE_INITIAL },
        };

        /// <summary>
        /// いずれかの陣営の士気が変化した際に通知されます
        /// </summary>
        public event Action OnChanged;

        /// <summary>
        /// 指定の陣営が士気を持つか否かを取得します
        /// </summary>
        public bool HasMorale( CHARACTER_TAG tag )
        {
            return _morales.ContainsKey( tag );
        }

        /// <summary>
        /// 指定の陣営の士気を取得します
        /// </summary>
        /// <param name="tag">士気を持つ陣営(PLAYERまたはENEMY)</param>
        public int GetMorale( CHARACTER_TAG tag )
        {
            return _morales[tag];
        }

        /// <summary>
        /// 指定の陣営の士気の、最大値に対する割合(0～1)を取得します
        /// </summary>
        /// <param name="tag">士気を持つ陣営(PLAYERまたはENEMY)</param>
        public float GetMoraleRatio( CHARACTER_TAG tag )
        {
            return ( float ) GetMorale( tag ) / MORALE_MAX;
        }

        /// <summary>
        /// 指定の陣営の士気レベル(0～MORALE_LEVEL_MAX)を取得します。
        /// 士気の値から毎回求めるため、士気が下がった場合はレベルも下がります
        /// </summary>
        /// <param name="tag">士気を持つ陣営(PLAYERまたはENEMY)</param>
        public int GetMoraleLevel( CHARACTER_TAG tag )
        {
            return GetLevelOfMorale( GetMorale( tag ) );
        }

        /// <summary>
        /// 士気の値に対応する士気レベル(0～MORALE_LEVEL_MAX)を取得します
        /// </summary>
        public static int GetLevelOfMorale( int morale )
        {
            int level = 0;
            while( level < MORALE_LEVEL_MAX && MORALE_LEVEL_THRESHOLDS[level] <= morale ) { ++level; }

            return level;
        }

        /// <summary>
        /// 指定の士気レベルになる士気の最低値を取得します
        /// </summary>
        /// <param name="level">士気レベル(0～MORALE_LEVEL_MAX)</param>
        public static int GetMinMoraleOfLevel( int level )
        {
            return ( level <= 0 ) ? 0 : MORALE_LEVEL_THRESHOLDS[level - 1];
        }

        /// <summary>
        /// 指定の陣営の士気を増減させます。結果は0～最大値の範囲に収めます。
        /// 士気を持たない陣営(OTHER)を指定した場合は何もしません(呼び出し元が陣営を区別せずに呼べるようにするため)
        /// </summary>
        /// <param name="tag">対象の陣営</param>
        /// <param name="amount">変化量(正の値で上昇、負の値で下降)</param>
        /// <returns>実際に変化した量(上限・下限に達した分は含みません)</returns>
        public int AddMorale( CHARACTER_TAG tag, int amount )
        {
            int changed = PredictChange( tag, amount );
            if( changed != 0 ) { SetMorale( tag, GetMorale( tag ) + changed ); }

            return changed;
        }

        /// <summary>
        /// 指定の陣営の士気を順に増減させた場合に、実際に変化する量の合計を求めます(士気は変化させません)。
        /// 増減の度に0～最大値の範囲に収めるため、合計が同じでも、順番によって結果が変わる場合があります。
        /// 士気を持たない陣営(OTHER)を指定した場合は0を返します
        /// </summary>
        /// <param name="tag">対象の陣営</param>
        /// <param name="amounts">変化量(正の値で上昇、負の値で下降)。複数ある場合は、反映される順に指定します</param>
        /// <returns>実際に変化する量(上限・下限に達した分は含みません)</returns>
        public int PredictChange( CHARACTER_TAG tag, params int[] amounts )
        {
            if( !HasMorale( tag ) ) { return 0; }

            int current = GetMorale( tag );
            int morale  = current;
            foreach( int amount in amounts ) { morale = Mathf.Clamp( morale + amount, 0, MORALE_MAX ); }

            return morale - current;
        }

        /// <summary>
        /// 指定の陣営の士気を設定します。0～最大値の範囲に収めます
        /// </summary>
        /// <param name="tag">士気を持つ陣営(PLAYERまたはENEMY)</param>
        /// <param name="morale">設定する値</param>
        public void SetMorale( CHARACTER_TAG tag, int morale )
        {
            morale = Mathf.Clamp( morale, 0, MORALE_MAX );
            if( morale == GetMorale( tag ) ) { return; }

            _morales[tag] = morale;
            OnChanged?.Invoke();
        }

        /// <summary>
        /// 全ての陣営の士気を初期値に戻します(戦闘開始時に呼び出します)
        /// </summary>
        public void Reset()
        {
            _morales[CHARACTER_TAG.PLAYER]  = MORALE_INITIAL;
            _morales[CHARACTER_TAG.ENEMY]   = MORALE_INITIAL;
            OnChanged?.Invoke();
        }
    }
}

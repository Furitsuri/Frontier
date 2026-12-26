using Frontier.Combat;
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using static Constants;

namespace Frontier.Battle
{
    /// <summary>
    /// 戦闘中の出来事によって上昇・低下する士気の量の設定です(Inspector上で調整するためのアセット)。両陣営で共通です。
    /// 値は参照の都度アセットから読み出すため、Play中にInspectorで変更した値も、次に士気が変動する時点から反映されます。
    /// (士気レベルによって得られる効果の設定はMoraleEffectsDataを参照)
    /// </summary>
    [CreateAssetMenu( fileName = "MoraleGainData", menuName = "Frontier/Battle/MoraleGainData" )]
    public class MoraleGainData : ScriptableObject
    {
        // Resources配下からの読み込みパス
        public const string RESOURCE_PATH = "Config/MoraleGainData";

        // 他陣営のキャラクターを倒した場合の上昇量と、自陣営のキャラクターが倒された場合の低下量の下限
        private const int DEFEAT_CHANGE_MIN = 1;
        // 連携が成立する最少の参加人数
        private const int COOPERATIVE_PARTICIPANTS_MIN = 2;

        [Header( "他陣営のキャラクターを倒した場合" )]
        [Tooltip( "上昇量の基礎値。上昇量 = 基礎値 + (倒したキャラクターのレベル - 攻撃したキャラクターのレベル) × 係数 (最低1)" )]
        [SerializeField] private int _defeatBase = 5;
        [Tooltip( "レベル差に掛ける係数。掛けた結果の小数は切り捨てます(負の値の場合は0に近い方の整数になります)" )]
        [SerializeField] private float _defeatLevelCoefficient = 2f;
        [Tooltip( "1度の攻撃(連携攻撃は全体で1度)で複数を倒した場合に、2体目以降の1体につき加算する値(2なら、2体で+2、3体で+4)" )]
        [SerializeField] private int _multiDefeatBonus = 2;

        [Header( "自陣営のキャラクターが倒された場合" )]
        [Tooltip( "低下量の基礎値。低下量 = 基礎値 + (攻撃したキャラクターのレベル - 倒されたキャラクターのレベル) × 係数 (最低1)" )]
        [SerializeField] private int _defeatedBase = 5;
        [Tooltip( "レベル差に掛ける係数。端数の扱いは、倒した場合の係数と同じです" )]
        [SerializeField] private float _defeatedLevelCoefficient = 2f;
        [Tooltip( "1度の攻撃で複数が倒された場合に、2体目以降の1体につき低下量に加算する値(2なら、2体で2、3体で4多く低下)" )]
        [SerializeField] private int _multiDefeatedPenalty = 2;

        [Header( "連携を行った場合" )]
        [Tooltip( "参加人数ごとの上昇量(1人あたりではなく、1回の連携で上昇する量)。Element 0が2人、Element 1が3人と続き、最後が連携可能な最大人数です" )]
        [SerializeField] private int[] _cooperativeGains = new int[] { 2, 3, 4, 5 };

        private static readonly ResourceAsset<MoraleGainData> _asset = new ResourceAsset<MoraleGainData>( RESOURCE_PATH );

        /// <summary>
        /// 他陣営のキャラクターを倒した場合に、倒した側の陣営の士気が上昇する量を求めます
        /// </summary>
        /// <param name="defeatedLevel">倒したキャラクターのレベル</param>
        /// <param name="attackerLevel">攻撃したキャラクターのレベル(連携攻撃の場合は平均)</param>
        public static int CalcDefeatGain( int defeatedLevel, float attackerLevel )
        {
            var config = _asset.Get();
            if( config == null ) { return 0; }

            return CalcDefeatChange( config._defeatBase, defeatedLevel - attackerLevel, config._defeatLevelCoefficient );
        }

        /// <summary>
        /// 自陣営のキャラクターが倒された場合に、倒された側の陣営の士気が低下する量(正の値)を求めます。
        /// 上昇量(CalcDefeatGain)とはレベル差の向きが逆で、レベルの高い相手に倒されるほど大きく低下します
        /// </summary>
        /// <param name="defeatedLevel">倒されたキャラクターのレベル</param>
        /// <param name="attackerLevel">攻撃したキャラクターのレベル(連携攻撃の場合は平均)</param>
        public static int CalcDefeatedLoss( int defeatedLevel, float attackerLevel )
        {
            var config = _asset.Get();
            if( config == null ) { return 0; }

            return CalcDefeatChange( config._defeatedBase, attackerLevel - defeatedLevel, config._defeatedLevelCoefficient );
        }

        /// <summary>
        /// 撃破による士気の変動量を求めます(基礎値 + レベル差 × 係数。最低DEFEAT_CHANGE_MIN)
        /// </summary>
        private static int CalcDefeatChange( int baseValue, float levelDifference, float levelCoefficient )
        {
            return Mathf.Max( baseValue + ( int ) Math.Truncate( levelDifference * levelCoefficient ), DEFEAT_CHANGE_MIN );
        }

        /// <summary>
        /// 1度の攻撃で複数のキャラクターを倒した場合に、1体ごとの上昇量(CalcDefeatGain)の合計へ加算する量を求めます
        /// </summary>
        /// <param name="defeatedCount">1度の攻撃で倒したキャラクターの数</param>
        public static int CalcMultiDefeatBonus( int defeatedCount )
        {
            var config = _asset.Get();
            if( config == null ) { return 0; }

            return config._multiDefeatBonus * Mathf.Max( defeatedCount - 1, 0 );
        }

        /// <summary>
        /// 1度の攻撃で自陣営の複数のキャラクターが倒された場合に、1体ごとの低下量(CalcDefeatedLoss)の合計へ加算する量(正の値)を求めます
        /// </summary>
        /// <param name="defeatedCount">1度の攻撃で倒されたキャラクターの数</param>
        public static int CalcMultiDefeatedPenalty( int defeatedCount )
        {
            var config = _asset.Get();
            if( config == null ) { return 0; }

            return config._multiDefeatedPenalty * Mathf.Max( defeatedCount - 1, 0 );
        }

        /// <summary>
        /// スキルを使用した後の、使用者の陣営の士気の変動値を求めます(スキル自体の変動値の合計 + 連携による上昇量)。
        /// 使用前の予測に用います(実際には、連携による上昇は攻撃を繋げる度に、スキル自体の変動は使用後に反映されます)
        /// </summary>
        /// <param name="skillIDs">使用するスキル(連携の場合は参加者全員分。2件以上であれば連携として扱う)</param>
        public static int CalcSkillUseChange( IEnumerable<ActiveSkillID> skillIDs )
        {
            var useSkillIDs = skillIDs.ToList();
            return ActiveSkillsData.GetTotalMoraleChange( useSkillIDs ) + CalcCooperativeGain( useSkillIDs.Count );
        }

        /// <summary>
        /// 指定の人数までの攻撃を繋げた時点での、連携による上昇量の累計を求めます。連携でない(1人の)場合は0です。設定のある人数を超える場合は、最大人数の値とします
        /// </summary>
        public static int CalcCooperativeGain( int participantCount )
        {
            var config = _asset.Get();
            if( config == null || config._cooperativeGains.Length <= 0 || participantCount < COOPERATIVE_PARTICIPANTS_MIN ) { return 0; }

            int index = Mathf.Min( participantCount - COOPERATIVE_PARTICIPANTS_MIN, config._cooperativeGains.Length - 1 );
            return config._cooperativeGains[index];
        }

#if UNITY_EDITOR
        /// <summary>
        /// 連携による上昇量の要素の数を、常に2人から連携可能な最大人数までの数に揃えます(増えた分は、直前の人数の値に1を加えた値とします)
        /// </summary>
        private void OnValidate()
        {
            int count       = _cooperativeGains.Length;
            int validCount  = MORALE_COOPERATIVE_MAX_PARTICIPANTS.Max() - COOPERATIVE_PARTICIPANTS_MIN + 1;
            if( count == validCount ) { return; }

            Array.Resize( ref _cooperativeGains, validCount );
            for( int i = count; i < validCount; ++i )
            {
                _cooperativeGains[i] = ( 0 < i ) ? _cooperativeGains[i - 1] + 1 : COOPERATIVE_PARTICIPANTS_MIN;
            }
        }
#endif
    }
}

using System;
using UnityEngine;

namespace Frontier.Battle
{
    /// <summary>
    /// 戦闘中の出来事によって上昇する士気の量の設定です(Inspector上で調整するためのアセット)。両陣営で共通です。
    /// 値は参照の都度アセットから読み出すため、Play中にInspectorで変更した値も、次に士気が上昇する時点から反映されます。
    /// (士気レベルによって得られる効果の設定はMoraleEffectsDataを参照)
    /// </summary>
    [CreateAssetMenu( fileName = "MoraleGainData", menuName = "Frontier/Battle/MoraleGainData" )]
    public class MoraleGainData : ScriptableObject
    {
        // Resources配下からの読み込みパス
        public const string RESOURCE_PATH = "Config/MoraleGainData";

        // 他陣営のキャラクターを倒した場合の、上昇量の下限
        private const int DEFEAT_GAIN_MIN = 1;

        [Header( "他陣営のキャラクターを倒した場合" )]
        [Tooltip( "上昇量の基礎値。上昇量 = 基礎値 + (倒したキャラクターのレベル - 攻撃したキャラクターのレベル) × 係数 (最低1)" )]
        [SerializeField] private int _defeatBase = 5;
        [Tooltip( "レベル差に掛ける係数。掛けた結果の小数は切り捨てます(負の値の場合は0に近い方の整数になります)" )]
        [SerializeField] private float _defeatLevelCoefficient = 2f;
        [Tooltip( "1度の攻撃(連携攻撃は全体で1度)で複数を倒した場合に、2体目以降の1体につき加算する値(2なら、2体で+2、3体で+4)" )]
        [SerializeField] private int _multiDefeatBonus = 2;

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

            int levelBonus = ( int ) Math.Truncate( ( defeatedLevel - attackerLevel ) * config._defeatLevelCoefficient );
            return Mathf.Max( config._defeatBase + levelBonus, DEFEAT_GAIN_MIN );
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
    }
}

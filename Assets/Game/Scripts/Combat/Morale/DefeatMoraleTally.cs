using Frontier.Entities;
using System.Collections.Generic;

namespace Frontier.Battle
{
    /// <summary>
    /// 1度の攻撃(連携攻撃は全体で1度)による撃破を集計し、陣営ごとの士気の変動量を求めます。
    /// 実際に倒した場合の反映(BattleCharacterCoordinator.DispensePendingDefeatMorale)と、攻撃前の予測の両方で使用し、
    /// 予測と結果の計算が食い違わないようにします
    /// </summary>
    public class DefeatMoraleTally
    {
        private readonly MoraleHandler _moraleHdlr;
        private readonly Dictionary<CHARACTER_TAG, ( int amount, int defeatCount, int defeatedCount )> _tallies = new Dictionary<CHARACTER_TAG, ( int, int, int )>();

        public DefeatMoraleTally( MoraleHandler moraleHdlr )
        {
            _moraleHdlr = moraleHdlr;
        }

        /// <summary>
        /// 撃破を1体分加えます。倒した側の陣営は上昇し、倒された側の陣営は低下します。
        /// 同じ陣営のキャラクターを倒した場合は上昇しません(低下はします)。士気を持たない陣営(OTHER)は、どちらの場合も変動しません
        /// </summary>
        /// <param name="defeated">倒されたキャラクター</param>
        /// <param name="attackerTag">攻撃したキャラクターの陣営。攻撃した相手が居ない場合(デバッグ機能等)はNONE</param>
        /// <param name="attackerLevel">攻撃したキャラクターのレベル(連携攻撃の場合は平均)</param>
        public void Add( Character defeated, CHARACTER_TAG attackerTag, float attackerLevel )
        {
            var tag   = defeated.GetStatusRef.characterTag;
            int level = defeated.GetStatusRef.Level;

            if( attackerTag != tag && _moraleHdlr.HasMorale( attackerTag ) )
            {
                _tallies.TryGetValue( attackerTag, out var tally );
                tally.amount += MoraleGainData.CalcDefeatGain( level, attackerLevel );
                ++tally.defeatCount;
                _tallies[attackerTag] = tally;
            }

            if( _moraleHdlr.HasMorale( tag ) )
            {
                // 攻撃した相手が居ない場合は、レベル差が無いものとする
                if( attackerTag == CHARACTER_TAG.NONE ) { attackerLevel = level; }

                _tallies.TryGetValue( tag, out var tally );
                tally.amount -= MoraleGainData.CalcDefeatedLoss( level, attackerLevel );
                ++tally.defeatedCount;
                _tallies[tag] = tally;
            }
        }

        /// <summary>
        /// HPの予測変動量によって倒れる場合のみ、撃破として加えます
        /// </summary>
        /// <param name="target">攻撃対象</param>
        /// <param name="expectedHpChange">HPの予測変動量の合計(ダメージの場合は負の値)</param>
        public void AddIfDefeated( Character target, int expectedHpChange, CHARACTER_TAG attackerTag, float attackerLevel )
        {
            if( 0 <= expectedHpChange || 0 < target.GetStatusRef.CurHP + expectedHpChange ) { return; }

            Add( target, attackerTag, attackerLevel );
        }

        /// <summary>
        /// 指定の陣営の士気の変動量を取得します。複数体の撃破による増減も含みます。
        /// 上昇と低下の両方がある場合(相打ち等)は、差し引きした量です。撃破が無い場合は0を返します
        /// </summary>
        public int GetChange( CHARACTER_TAG tag )
        {
            if( !_tallies.TryGetValue( tag, out var tally ) ) { return 0; }

            return tally.amount + MoraleGainData.CalcMultiDefeatBonus( tally.defeatCount ) - MoraleGainData.CalcMultiDefeatedPenalty( tally.defeatedCount );
        }

        public void Clear()
        {
            _tallies.Clear();
        }
    }
}

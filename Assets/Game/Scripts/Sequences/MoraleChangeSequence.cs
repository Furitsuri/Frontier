using Frontier.Battle;
using Frontier.Entities;
using Zenject;

namespace Frontier.Sequences
{
    /// <summary>
    /// スキルの使用による士気の変動を反映し、変動量を士気ゲージに表示するシーケンスです。
    /// スキル本体のシーケンスの後に登録することで、スキルの処理が全て終わってから士気が変動するようにします
    /// (士気による攻撃力等の変化が、変動の原因となったスキル自身のダメージに影響しないようにするため)
    /// </summary>
    public class MoraleChangeSequence : ISequence
    {
        [Inject] private MoraleHandler _moraleHdlr          = null;
        [Inject] private BattleRoutineController _btlRtnCtrl = null;

        private readonly CHARACTER_TAG _tag;
        private readonly int _amount;

        /// <param name="tag">スキルの使用者の陣営</param>
        /// <param name="amount">士気の変動値(正の値で上昇、負の値で下降)</param>
        public MoraleChangeSequence( CHARACTER_TAG tag, int amount )
        {
            _tag    = tag;
            _amount = amount;
        }

        public void Start()
        {
            // 既に上限・下限に達している場合は、変動しないため表示も行わない
            int changed = _moraleHdlr.AddMorale( _tag, _amount );
            if( changed != 0 ) { _btlRtnCtrl.BtlPresenter.MoraleView.PlayChange( _tag, changed ); }
        }

        public bool Update() => !_btlRtnCtrl.BtlPresenter.MoraleView.IsPlayingChange;

        public void End() { }
    }
}

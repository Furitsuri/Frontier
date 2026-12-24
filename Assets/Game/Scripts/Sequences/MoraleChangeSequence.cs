using Frontier.Battle;
using Frontier.Entities;
using Zenject;

namespace Frontier.Sequences
{
    /// <summary>
    /// スキルの使用による士気の変動を反映するシーケンスです。演出は行わず、直ちに終了します。
    /// スキル本体のシーケンスの後に登録することで、スキルの処理が全て終わってから士気が変動するようにします
    /// (士気による攻撃力等の変化が、変動の原因となったスキル自身のダメージに影響しないようにするため)
    /// </summary>
    public class MoraleChangeSequence : ISequence
    {
        [Inject] private MoraleHandler _moraleHdlr = null;

        private readonly CHARACTER_TAG _tag;
        private readonly int _amount;

        /// <param name="tag">スキルの使用者の陣営</param>
        /// <param name="amount">士気の変動値(正の値で上昇、負の値で下降)</param>
        public MoraleChangeSequence( CHARACTER_TAG tag, int amount )
        {
            _tag    = tag;
            _amount = amount;
        }

        public void Start() { }

        public bool Update() => true;

        public void End()
        {
            _moraleHdlr.AddMorale( _tag, _amount );
        }
    }
}

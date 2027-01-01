using System;
using System.Collections.Generic;

namespace Frontier.Battle
{
    /// <summary>
    /// 倒れたキャラクターのタイルに落ちているアニマを、タイル毎に保持します。落ちたアニマは取り除かれるまで残り続けます。
    /// 表示はAnimaDropPresenterが担い、このクラスはステージ上の見た目に関知しません(内容の変化はOnChangedで通知します)。
    /// </summary>
    public class AnimaDropRegistry
    {
        private readonly Dictionary<int, int> _drops = new Dictionary<int, int>();

        /// <summary>
        /// 落ちているアニマの一覧(キー : タイルのインデックス、値 : 獲得量)
        /// </summary>
        public IReadOnlyDictionary<int, int> Drops => _drops;

        /// <summary>
        /// 落ちているアニマの内容が変化した際に通知されます
        /// </summary>
        public event Action OnChanged;

        /// <summary>
        /// 指定のタイルにアニマを落とします。既に落ちているタイルの場合は、獲得量を合算して1つにまとめます
        /// </summary>
        /// <param name="tileIndex">落とすタイルのインデックス</param>
        /// <param name="amount">獲得量(0以下の場合は何も落としません)</param>
        public void Drop( int tileIndex, int amount )
        {
            if( amount <= 0 ) { return; }

            _drops.TryGetValue( tileIndex, out int current );
            _drops[tileIndex] = current + amount;

            OnChanged?.Invoke();
        }

        /// <summary>
        /// 指定のタイルに落ちているアニマを取り除き、その獲得量を返します
        /// </summary>
        /// <param name="tileIndex">対象のタイルのインデックス</param>
        /// <returns>獲得量(落ちていない場合は0)</returns>
        public int Take( int tileIndex )
        {
            if( !_drops.TryGetValue( tileIndex, out int amount ) ) { return 0; }

            _drops.Remove( tileIndex );
            OnChanged?.Invoke();

            return amount;
        }

        /// <summary>
        /// 落ちているアニマを全て取り除きます
        /// </summary>
        public void Clear()
        {
            if( _drops.Count <= 0 ) { return; }

            _drops.Clear();
            OnChanged?.Invoke();
        }
    }
}

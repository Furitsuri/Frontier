namespace Frontier.Sound
{
    /// <summary>
    /// 再生した効果音を後から止めるための識別子です(SoundEffectPlayer.Playの戻り値)。
    /// 同じAudioSourceが次の効果音に使い回された後は無効となり、止める操作をしても後の効果音には影響しません
    /// </summary>
    public readonly struct SoundEffectHandle
    {
        internal readonly int SourceIndex;  // 再生に使用したAudioSourceの添字
        internal readonly int Serial;       // 再生ごとに割り振る通し番号(0は無効)

        internal SoundEffectHandle( int sourceIndex, int serial )
        {
            SourceIndex = sourceIndex;
            Serial      = serial;
        }

        /// <summary>効果音を再生したか(nullの効果音や、同一フレームの重複で再生しなかった場合はfalse)</summary>
        public bool IsValid => Serial > 0;
    }
}

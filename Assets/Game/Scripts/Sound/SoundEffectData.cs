using System;
using UnityEngine;

namespace Frontier.Sound
{
    /// <summary>
    /// 1種類の効果音の設定です(デザイナーがInspector上で調整するためのアセット)。
    /// 音を差し替える場合は、このアセットのクリップを入れ替えてください(参照元の変更は不要です)
    /// </summary>
    [CreateAssetMenu( fileName = "SoundEffectData", menuName = "Frontier/Sound/SoundEffectData" )]
    public class SoundEffectData : ScriptableObject
    {
        [Header( "再生するクリップ(複数設定した場合は、再生の度に無作為に選ぶ。直前と同じものは選ばない)" )]
        [SerializeField] private AudioClip[] _clips = Array.Empty<AudioClip>();

        [Header( "音量(オプションのSE音量に乗算する)" )]
        [SerializeField, Range( 0f, 1f )] private float _volume = 1f;

        [Header( "再生の度に無作為に変化させる音程の範囲(1で元の音程)" )]
        [SerializeField, Range( 0.5f, 2f )] private float _minPitch = 0.95f;
        [SerializeField, Range( 0.5f, 2f )] private float _maxPitch = 1.05f;

        [NonSerialized] private int _lastClipIndex = -1;    // 直前に選んだクリップの添字(未選択の場合は負の値)

        public float Volume => _volume;

        /// <summary>
        /// 再生するクリップを選びます。
        /// 複数回攻撃等で同じ音が続くと単調に聞こえるため、直前に選んだクリップは除いて選びます
        /// </summary>
        /// <returns>選ばれたクリップ(設定されていない場合はnull)</returns>
        public AudioClip PickClip()
        {
            if( _clips.Length == 0 ) { return null; }
            if( _clips.Length == 1 ) { return _clips[0]; }

            // 直前のクリップを除いた個数の中から選び、直前の添字以降は1つずらす
            bool hasLast    = 0 <= _lastClipIndex && _lastClipIndex < _clips.Length;
            int index       = UnityEngine.Random.Range( 0, hasLast ? _clips.Length - 1 : _clips.Length );
            if( hasLast && _lastClipIndex <= index ) { ++index; }
            _lastClipIndex  = index;

            return _clips[index];
        }

        /// <summary>
        /// 再生する音程を選びます
        /// </summary>
        public float PickPitch()
        {
            return UnityEngine.Random.Range( _minPitch, _maxPitch );
        }
    }
}

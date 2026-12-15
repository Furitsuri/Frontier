using System.Collections.Generic;
using UnityEngine;
using Zenject;

namespace Frontier.Sound
{
    /// <summary>
    /// 効果音(SE)を再生します。
    /// 音程はAudioSource単位でしか設定出来ないため、複数のAudioSourceを順番に使い回すことで、音の重なりと個別の音程を両立させます
    /// </summary>
    public class SoundEffectPlayer
    {
        [Inject] private HierarchyBuilderBase _hierarchyBld = null;

        private const int SOURCE_NUM = 8;   // 同時に再生出来る効果音の数(超えた場合は、最も古いものを止めて再生する)

        private AudioSource[] _sources  = null;
        private int _nextSourceIndex    = 0;
        private int _lastPlayedFrame    = -1;
        private readonly HashSet<SoundEffectData> _playedInFrame = new HashSet<SoundEffectData>();    // 現在のフレームで再生した効果音

        /// <summary>効果音全体の音量(0～1)。以降に再生する効果音から反映されます</summary>
        public float MasterVolume { get; set; } = 1f;

        /// <summary>
        /// 効果音を再生します。
        /// 範囲攻撃等で同じ効果音が同一フレームに重なった場合は、音量が過大になるため1度だけ再生します
        /// </summary>
        /// <param name="data">再生する効果音(nullの場合は何もしない)</param>
        public void Play( SoundEffectData data )
        {
            if( data == null ) { return; }

            if( _lastPlayedFrame != Time.frameCount )
            {
                _lastPlayedFrame = Time.frameCount;
                _playedInFrame.Clear();
            }
            if( !_playedInFrame.Add( data ) ) { return; }

            var clip = data.PickClip();
            if( clip == null ) { return; }

            var source          = GetNextSource();
            source.clip         = clip;
            source.volume       = data.Volume * MasterVolume;
            source.pitch        = data.PickPitch();
            source.Play();
        }

        /// <summary>
        /// 次に使用するAudioSourceを取得します(初回の呼び出し時に生成します)
        /// </summary>
        private AudioSource GetNextSource()
        {
            if( _sources == null )
            {
                _sources = new AudioSource[SOURCE_NUM];
                for( int i = 0; i < SOURCE_NUM; ++i )
                {
                    _sources[i]                 = _hierarchyBld.CreateComponentAndOrganize<AudioSource>( true, $"SE_Source_{i}" );
                    _sources[i].playOnAwake     = false;
                    _sources[i].spatialBlend    = 0f;   // カメラの位置によって聞こえ方が変わらないよう、2Dで再生する
                }
            }

            var source          = _sources[_nextSourceIndex];
            _nextSourceIndex    = ( _nextSourceIndex + 1 ) % SOURCE_NUM;

            return source;
        }
    }
}

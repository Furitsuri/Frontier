using System.Collections.Generic;
using UnityEngine;

namespace Frontier.Sound
{
    /// <summary>
    /// 効果音(SE)を再生します。
    /// 音程はAudioSource単位でしか設定出来ないため、複数のAudioSourceを順番に使い回すことで、音の重なりと個別の音程を両立させます。
    /// シーンを跨いで永続化するシングルトンです(InputFacadeと同様に、各シーンのinstallerがInstanceをバインドします)。
    /// シーン切り替えを伴う決定操作の音が途中で途切れないよう、また、SE音量の設定を全シーンで共有するためです
    /// </summary>
    public class SoundEffectPlayer
    {
        private static SoundEffectPlayer _instance = null;
        public static SoundEffectPlayer Instance => _instance ??= new SoundEffectPlayer();

        private const int SOURCE_NUM = 8;   // 同時に再生出来る効果音の数(超えた場合は、最も古いものを止めて再生する)

        /// <summary>
        /// 音量を変化させている途中の効果音
        /// </summary>
        private struct FadeEntry
        {
            public SoundEffectHandle Handle;
            public float StartVolume;
            public float TargetVolume;
            public float Duration;
            public float Elapsed;
            public bool StopsAtEnd;     // 目標の音量に達した時点で止めるか
        }

        private AudioSource[] _sources  = null;
        private int[] _sourceSerials    = null;   // 各AudioSourceで現在再生している効果音の通し番号(SoundEffectHandleの有効判定に使用)
        private float[] _sourceBaseVolumes = null;    // 各AudioSourceで再生を始めた時点の音量(Duckで下げる音量の基準)
        private int _nextSerial         = 0;
        private int _nextSourceIndex    = 0;
        private readonly List<FadeEntry> _fades = new List<FadeEntry>();
        private int _lastPlayedFrame    = -1;
        private readonly HashSet<SoundEffectData> _playedInFrame = new HashSet<SoundEffectData>();    // 現在のフレームで再生した効果音

        /// <summary>効果音全体の音量(0～1)。以降に再生する効果音から反映されます</summary>
        public float MasterVolume { get; set; } = 1f;

        private SoundEffectPlayer() { }

        /// <summary>
        /// 効果音を再生します。
        /// 範囲攻撃等で同じ効果音が同一フレームに重なった場合は、音量が過大になるため1度だけ再生します
        /// </summary>
        /// <param name="data">再生する効果音(nullの場合は何もしない)</param>
        /// <returns>再生した効果音を後から止めるための識別子(再生しなかった場合は無効な識別子)</returns>
        public SoundEffectHandle Play( SoundEffectData data )
        {
            if( data == null ) { return default; }

            if( _lastPlayedFrame != Time.frameCount )
            {
                _lastPlayedFrame = Time.frameCount;
                _playedInFrame.Clear();
            }
            if( !_playedInFrame.Add( data ) ) { return default; }

            var clip = data.PickClip();
            if( clip == null ) { return default; }

            int index           = GetNextSourceIndex();
            var source          = _sources[index];
            source.clip         = clip;
            source.volume       = data.Volume * MasterVolume;
            source.pitch        = data.PickPitch();
            source.Play();

            _sourceSerials[index]       = ++_nextSerial;
            _sourceBaseVolumes[index]   = source.volume;

            return new SoundEffectHandle( index, _nextSerial );
        }

        /// <summary>
        /// 再生中の効果音を、指定した時間をかけて音量を下げてから止めます。
        /// 移動の長さによって鳴らす長さが変わる音など、途中で止める必要のある効果音に使用します
        /// </summary>
        /// <param name="handle">Playの戻り値(既に終わっている、または別の効果音に使い回された場合は何もしない)</param>
        /// <param name="duration">音量を0まで下げる時間(秒)。0以下の場合はすぐに止めます</param>
        public void FadeOut( SoundEffectHandle handle, float duration )
        {
            FadeTo( handle, 0f, duration, true );
        }

        /// <summary>
        /// 再生中の効果音を、指定した時間をかけて一時的に小さくします(止めずに鳴らし続けます)。
        /// 重なって鳴る別の効果音(命中音など)を聞き取りやすくするために使用します
        /// </summary>
        /// <param name="handle">Playの戻り値(既に終わっている、または別の効果音に使い回された場合は何もしない)</param>
        /// <param name="volumeRate">再生を始めた時点の音量に対する割合(0～1)</param>
        /// <param name="duration">音量を下げきるまでの時間(秒)。0以下の場合はすぐに下げます</param>
        public void Duck( SoundEffectHandle handle, float volumeRate, float duration )
        {
            if( !IsPlaying( handle ) ) { return; }

            FadeTo( handle, _sourceBaseVolumes[handle.SourceIndex] * Mathf.Clamp01( volumeRate ), duration, false );
        }

        /// <summary>
        /// 再生中の効果音の音量を、指定した時間をかけて目標の音量へ変化させます
        /// </summary>
        private void FadeTo( SoundEffectHandle handle, float targetVolume, float duration, bool stopsAtEnd )
        {
            if( !IsPlaying( handle ) ) { return; }

            var source = _sources[handle.SourceIndex];
            _fades.RemoveAll( f => f.Handle.SourceIndex == handle.SourceIndex );   // 途中の変化は、新しい指定で置き換える

            if( duration <= 0f )
            {
                source.volume = targetVolume;
                if( stopsAtEnd ) { source.Stop(); }
                return;
            }

            _fades.Add( new FadeEntry { Handle = handle, StartVolume = source.volume, TargetVolume = targetVolume, Duration = duration, Elapsed = 0f, StopsAtEnd = stopsAtEnd } );
        }

        /// <summary>
        /// 識別子の効果音が再生中かを返します
        /// </summary>
        private bool IsPlaying( SoundEffectHandle handle )
        {
            if( !handle.IsValid || _sources == null || _sources[handle.SourceIndex] == null ) { return false; }

            return _sourceSerials[handle.SourceIndex] == handle.Serial && _sources[handle.SourceIndex].isPlaying;
        }

        /// <summary>
        /// 音量を変化させている途中の効果音を進め、止める指定のものは変化し終えた時点で止めます(SoundEffectUpdateRunnerから毎フレーム呼ばれます)
        /// </summary>
        private void UpdateFades()
        {
            for( int i = _fades.Count - 1; i >= 0; --i )
            {
                var fade = _fades[i];
                // 途中で別の効果音に使い回された場合は、その効果音に影響しないよう何もせず外す
                if( !IsPlaying( fade.Handle ) ) { _fades.RemoveAt( i ); continue; }

                fade.Elapsed += Time.unscaledDeltaTime;   // 早送り中も同じ長さで消えるよう、実時間で進める
                var source = _sources[fade.Handle.SourceIndex];
                if( fade.Duration <= fade.Elapsed )
                {
                    source.volume = fade.TargetVolume;
                    if( fade.StopsAtEnd ) { source.Stop(); }
                    _fades.RemoveAt( i );
                    continue;
                }

                source.volume   = Mathf.Lerp( fade.StartVolume, fade.TargetVolume, fade.Elapsed / fade.Duration );
                _fades[i]       = fade;
            }
        }

        /// <summary>
        /// 次に使用するAudioSourceの添字を取得します(初回の呼び出し時に、シーンを跨いで残るオブジェクトへ生成します)
        /// </summary>
        private int GetNextSourceIndex()
        {
            if( _sources == null || _sources[0] == null )   // エディタでプレイを止めた後など、オブジェクトが破棄されていれば作り直す
            {
                var root = new GameObject( nameof( SoundEffectPlayer ) );
                Object.DontDestroyOnLoad( root );
                root.AddComponent<SoundEffectUpdateRunner>().OnUpdate = UpdateFades;

                _sources        = new AudioSource[SOURCE_NUM];
                _sourceSerials  = new int[SOURCE_NUM];
                _sourceBaseVolumes = new float[SOURCE_NUM];
                _fades.Clear();
                for( int i = 0; i < SOURCE_NUM; ++i )
                {
                    _sources[i]                 = root.AddComponent<AudioSource>();
                    _sources[i].playOnAwake     = false;
                    _sources[i].spatialBlend    = 0f;   // カメラの位置によって聞こえ方が変わらないよう、2Dで再生する
                }
            }

            int index           = _nextSourceIndex;
            _nextSourceIndex    = ( _nextSourceIndex + 1 ) % SOURCE_NUM;

            return index;
        }
    }
}

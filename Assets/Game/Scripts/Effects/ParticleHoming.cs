using UnityEngine;

namespace Frontier
{
    /// <summary>
    /// パーティクルを、寿命が尽きる時に指定の相手へ届くよう引き寄せるコンポーネントです。
    /// 見た目・寿命・放出の仕方はParticleSystem側で、引き寄せ方はこのコンポーネントで設定します。
    /// ParticleSystemのSimulation SpaceはWorldとしてください
    /// </summary>
    [RequireComponent( typeof( ParticleSystem ) )]
    public class ParticleHoming : MonoBehaviour
    {
        [SerializeField, Tooltip( "引き寄せる相手の足元からの高さ" )]
        private float _destinationHeight = 0.8f;
        [SerializeField, Range( 0f, 0.95f ), Tooltip( "寿命のうち、引き寄せ始めるまでの割合。それまではParticleSystemの設定どおりに漂います" )]
        private float _startLifeRate = 0.35f;

        private ParticleSystem _particleSystem;
        private ParticleSystem.Particle[] _particles;
        private Transform _destination;

        void Awake()
        {
            _particleSystem = GetComponent<ParticleSystem>();
            _particles      = new ParticleSystem.Particle[_particleSystem.main.maxParticles];
        }

        /// <summary>
        /// 引き寄せる相手を設定します
        /// </summary>
        public void SetDestination( Transform destination )
        {
            _destination = destination;
        }

        void LateUpdate()
        {
            if( _destination == null ) { return; }

            Vector3 goal    = _destination.position + Vector3.up * _destinationHeight;
            float deltaTime = DeltaTimeProvider.DeltaTime;
            int count       = _particleSystem.GetParticles( _particles );

            for( int i = 0; i < count; ++i )
            {
                float remaining = _particles[i].remainingLifetime;
                float lifeRate  = 1f - remaining / _particles[i].startLifetime;
                if( lifeRate < _startLifeRate ) { continue; }

                // 引き寄せ始めてからの進み具合が、残り時間が0になる時点で1となるよう、残りの距離を詰めていく(終盤ほど速くなる)
                float progress  = Mathf.InverseLerp( _startLifeRate, 1f, lifeRate );
                float rate      = ( remaining <= deltaTime ) ? 1f : Mathf.Clamp01( deltaTime / remaining * 2f * progress );

                _particles[i].position = Vector3.Lerp( _particles[i].position, goal, rate );
                _particles[i].velocity *= 1f - rate;
            }

            _particleSystem.SetParticles( _particles, count );
        }
    }
}

using Frontier.Combat;
using System;
using UnityEngine;
using static Constants;

namespace Frontier.Battle
{
    /// <summary>
    /// 士気レベルに応じて、その陣営の全キャラクターに与える効果の設定です(Inspector上で調整するためのアセット)。両陣営で共通です。
    /// 最初の参照時に Resources.Load で読み込みます。値は参照の都度アセットから読み出すため、
    /// Play中にInspectorで変更した値も、次に補正値が算出し直される時点(士気の変化時等)から反映されます。
    /// </summary>
    [CreateAssetMenu( fileName = "MoraleEffectsData", menuName = "Frontier/Battle/MoraleEffectsData" )]
    public class MoraleEffectsData : ScriptableObject
    {
        /// <summary>
        /// 1つの士気レベルの効果です
        /// </summary>
        [Serializable]
        private struct LevelEffect
        {
            [Min( 0f ), Tooltip( "攻撃力の倍率(1で変化なし、1.5で1.5倍)。補正後の値は、1未満の場合は小数切り捨て、1以上の場合は小数切り上げになります" )]
            public float AtkMultiplier;
            [Min( 0f ), Tooltip( "防御力の倍率(1で変化なし、1.5で1.5倍)。端数の扱いは攻撃力と同じです" )]
            public float DefMultiplier;
            [Tooltip( "スキルゲージ回復量に加算する値(0で変化なし、負の値で減少)。元の回復量を超えて減ることはありません" )]
            public int SkillGaugeRecovery;
        }

        // Resources配下からの読み込みパス
        public const string RESOURCE_PATH = "Config/MoraleEffectsData";

        // 士気の影響を受けないことを示すレベル(戦闘に参加していないキャラクターや、士気を持たない第三勢力)
        public const int LEVEL_NONE = -1;

        [Header( "士気レベルごとの効果(Element 0がレベル0、Element 4がレベル4)" )]
        [SerializeField] private LevelEffect[] _levels = Array.Empty<LevelEffect>();

        private static MoraleEffectsData _instance  = null;
        private static bool _isLoaded               = false;

        /// <summary>
        /// 指定の士気レベルにおける、指定の種類の効果量(意味はPassiveEffectTypeを参照。倍率は1との差)を取得します。
        /// 士気の影響を受けない場合(LEVEL_NONE)や、該当する効果が無い場合は0を返します
        /// </summary>
        public static float GetValue( PassiveEffectType effectType, int moraleLevel )
        {
            if( moraleLevel == LEVEL_NONE ) { return 0f; }

            var config = GetInstance();
            if( config == null || config._levels.Length <= moraleLevel ) { return 0f; }

            var effect = config._levels[moraleLevel];
            switch( effectType )
            {
                case PassiveEffectType.ATK_MAGNIFICATION:       return effect.AtkMultiplier - 1f;
                case PassiveEffectType.DEF_MAGNIFICATION:       return effect.DefMultiplier - 1f;
                case PassiveEffectType.SKILL_GAUGE_RECOVERY:    return effect.SkillGaugeRecovery;
                default:                                        return 0f;
            }
        }

        private static MoraleEffectsData GetInstance()
        {
            if( !_isLoaded )
            {
                _isLoaded = true;
                _instance = Resources.Load<MoraleEffectsData>( RESOURCE_PATH );
                if( _instance == null )
                {
                    Debug.LogError( $"[MoraleEffectsData] 士気の効果の設定が見つかりません: Resources/{RESOURCE_PATH}" );
                }
            }

            return _instance;
        }

#if UNITY_EDITOR
        /// <summary>
        /// 要素の数を、常に士気レベルの数に揃えます(増えた分は変化なしの値とします)
        /// </summary>
        private void OnValidate()
        {
            int count = _levels.Length;
            if( count == MORALE_LEVEL_MAX + 1 ) { return; }

            Array.Resize( ref _levels, MORALE_LEVEL_MAX + 1 );
            for( int i = count; i < _levels.Length; ++i )
            {
                _levels[i] = new LevelEffect { AtkMultiplier = 1f, DefMultiplier = 1f };
            }
        }
#endif
    }
}

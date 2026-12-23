using Frontier.Combat;
using System;
using UnityEngine;
using static Constants;

namespace Frontier.Battle
{
    /// <summary>
    /// 士気レベルに応じて、その陣営の全キャラクターに与える効果のデータです。両陣営で共通です。
    /// Resources/MoraleData/MoraleEffectData.jsonを最初のアクセス時に一度だけ読み込みます(UniqueSkillsData等と同じstatic自己ロード)。
    /// 効果の表現にはPassiveEffectを使用し、その強化段階(Grades)を士気レベルとして扱います(Grades[0]がレベル0、Grades[3]がレベル3の効果量)。
    /// 効果の種類は複数設定出来ます。効果量を負の値にすると、能力が下がる効果になります。
    /// </summary>
    static public class MoraleEffectsData
    {
        // JsonUtility.FromJson()によるJSONデシリアライズでのみ値が設定されるフィールドのため、CS0649(未割り当て)警告を抑制する。
#pragma warning disable 0649
        [Serializable]
        private struct EffectFileData
        {
            public int EffectType;
            public PassiveEffect.GradeData[] Grades;
        }

        [Serializable]
        private class FileData
        {
            public EffectFileData[] MoraleEffects;
        }
#pragma warning restore 0649

        private const string ResourcesPath = "MoraleData/MoraleEffectData";

        // 士気の影響を受けないことを示すレベル(戦闘に参加していないキャラクターや、士気を持たない第三勢力)
        public const int LEVEL_NONE = -1;

        static private PassiveEffect[] _effects = Array.Empty<PassiveEffect>();

        static MoraleEffectsData()
        {
            Load();
        }

        /// <summary>
        /// 指定の士気レベルにおける、指定の種類の効果の倍率(同じ種類の効果が複数ある場合は合計)を取得します。
        /// 士気の影響を受けない場合(LEVEL_NONE)や、該当する効果が無い場合は0を返します
        /// </summary>
        static public float GetMagnification( PassiveEffectType effectType, int moraleLevel )
        {
            if( moraleLevel == LEVEL_NONE ) { return 0f; }

            float total = 0f;
            foreach( var effect in _effects )
            {
                if( effect.TryGetMagnification( effectType, moraleLevel, out float magnification ) ) { total += magnification; }
            }

            return total;
        }

        static private void Load()
        {
            var asset = Resources.Load<TextAsset>( ResourcesPath );
            if( asset == null )
            {
                Debug.LogWarning( $"[MoraleEffectsData] 士気の効果データが見つかりません: Resources/{ResourcesPath}.json" );
                return;
            }

            var fdata = JsonUtility.FromJson<FileData>( asset.text );
            if( fdata == null || fdata.MoraleEffects == null )
            {
                Debug.LogWarning( "[MoraleEffectsData] 士気の効果データの読み込みに失敗しました" );
                return;
            }

            _effects = new PassiveEffect[fdata.MoraleEffects.Length];
            for( int i = 0; i < _effects.Length; ++i )
            {
                _effects[i] = new PassiveEffect( ( PassiveEffectType ) fdata.MoraleEffects[i].EffectType, fdata.MoraleEffects[i].Grades );

                // レベル0も1段階として数えるため、最大レベル+1個の効果量が必要
                if( _effects[i].Grades.Length != MORALE_LEVEL_MAX + 1 )
                {
                    Debug.LogWarning( $"[MoraleEffectsData] 効果量の数が士気レベルの数({MORALE_LEVEL_MAX + 1})と一致しません: {_effects[i].EffectType}" );
                }
            }
        }
    }
}

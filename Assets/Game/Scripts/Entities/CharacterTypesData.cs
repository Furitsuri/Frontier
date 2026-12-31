using System;
using UnityEngine;

namespace Frontier.Entities
{
    /// <summary>
    /// キャラクターの種別(ジョブ)ごとに一意に決まる値のデータです。
    /// Resources/CharactersData/CharacterTypeData.jsonを最初のアクセス時に一度だけ読み込みます(UniqueSkillsData等と同じstatic自己ロード)。
    /// MEMO : 値は、キャラクターの種別(Status.characterTag + Status.PrefabIndex)から毎回求め、Statusには保持しません。
    ///        種別ごとに決める値を増やす場合は、Dataへフィールドを追加し、jsonの各種別へ値を記載してください。
    /// </summary>
    static public class CharacterTypesData
    {
        /// <summary>
        /// レベル1から最大レベル(Constants.MAX_LEVEL)までに上昇する、各ステータスの合計量です。
        /// レベルが1上がるごとの上昇量は、LevelUpFormula.CalcGain()で求めます。
        /// </summary>
        [Serializable]
        public struct MaxLevelGain
        {
            public int MaxHP;                   // 最大HP
            public int Atk;                     // 攻撃力
            public int Def;                     // 防御力
            public int MaxSkillGauge;           // スキルゲージ最大値
            public int RecoverySkillGauge;      // スキルゲージ回復量

            /// <summary>
            /// 負の値が無く、いずれかのステータスが成長する値になっているかを取得します(jsonへの記載漏れは全て0になるため、不正として扱います)。
            /// </summary>
            public bool IsValid()
            {
                if ( MaxHP < 0 || Atk < 0 || Def < 0 || MaxSkillGauge < 0 || RecoverySkillGauge < 0 ) { return false; }

                return 0 < MaxHP + Atk + Def + MaxSkillGauge + RecoverySkillGauge;
            }
        }

        [Serializable]
        public struct Data
        {
            public string Type;                 // 種別名(ALLIES・ENEMIESのenum名)
            public int MinAttackRange;          // 最小攻撃レンジ(これより近い相手には通常攻撃出来ない)
            public int MaxAttackRange;          // 最大攻撃レンジ(高低差にもそのまま適用される)
            public int MeleeAttackMaxRange;     // 弾を撃たずに近接攻撃を行う最大の距離(弾を持つキャラクターのみ。0の場合は距離によらず弾を撃つ)
            public MaxLevelGain MaxLevelGains;  // 最大レベルまでに上昇する各ステータスの合計量
        }

        // JsonUtility.FromJson()によるJSONデシリアライズでのみ値が設定されるフィールドのため、CS0649(未割り当て)警告を抑制する。
#pragma warning disable 0649
        [Serializable]
        private class FileData
        {
            public Data[] Allies;
            public Data[] Enemies;
        }
#pragma warning restore 0649

        private const string ResourcesPath = "CharactersData/CharacterTypeData";

        // 定義の無い種別に用いる値
        static private readonly Data DefaultData = new Data { Type = "", MinAttackRange = 1, MaxAttackRange = 1, MeleeAttackMaxRange = 0 };

        static private readonly Data[] _allies  = CreateDefaultTable( ( int ) ALLIES.NUM );
        static private readonly Data[] _enemies = CreateDefaultTable( ( int ) ENEMIES.NUM );

        static CharacterTypesData()
        {
            Load();
        }

        /// <summary>
        /// 指定キャラクターの種別のデータを取得します。
        /// </summary>
        static public Data Get( in Status status )
        {
            return Get( status.characterTag, status.PrefabIndex );
        }

        /// <summary>
        /// 指定種別のデータを取得します。定義の無い種別の場合は既定値(攻撃レンジ1、ステータスの上昇量0)を返します。
        /// </summary>
        static public Data Get( CHARACTER_TAG tag, int prefabIndex )
        {
            Data[] table;
            switch ( tag )
            {
                case CHARACTER_TAG.ALLY:    table = _allies; break;
                case CHARACTER_TAG.ENEMY:   table = _enemies; break;
                default:                    return DefaultData;
            }

            if ( prefabIndex < 0 || table.Length <= prefabIndex ) { return DefaultData; }

            return table[prefabIndex];
        }

        static private Data[] CreateDefaultTable( int count )
        {
            var table = new Data[count];
            for ( int i = 0; i < count; ++i ) { table[i] = DefaultData; }

            return table;
        }

        static private void Load()
        {
            var asset = Resources.Load<TextAsset>( ResourcesPath );
            if ( asset == null )
            {
                Debug.LogWarning( $"[CharacterTypesData] 種別データが見つかりません: Resources/{ResourcesPath}.json" );
                return;
            }

            var fdata = JsonUtility.FromJson<FileData>( asset.text );
            if ( fdata == null )
            {
                Debug.LogWarning( "[CharacterTypesData] 種別データの読み込みに失敗しました" );
                return;
            }

            LoadTable<ALLIES>( fdata.Allies, _allies );
            LoadTable<ENEMIES>( fdata.Enemies, _enemies );
        }

        /// <summary>
        /// 読み込んだデータを、種別名をもとに対応する番号へ格納します(jsonの並び順には依存しません)。
        /// </summary>
        static private void LoadTable<T>( Data[] source, Data[] table ) where T : struct, Enum
        {
            foreach ( var data in source ?? Array.Empty<Data>() )
            {
                if ( !Enum.TryParse<T>( data.Type, out var type ) || table.Length <= Convert.ToInt32( type ) )
                {
                    Debug.LogWarning( $"[CharacterTypesData] 種別名が不正です: {data.Type}" );
                    continue;
                }

                if ( data.MinAttackRange < 1 || data.MaxAttackRange < data.MinAttackRange )
                {
                    Debug.LogWarning( $"[CharacterTypesData] 攻撃レンジが不正です: {data.Type} ({data.MinAttackRange}～{data.MaxAttackRange})" );
                    continue;
                }

                if ( !data.MaxLevelGains.IsValid() )
                {
                    Debug.LogWarning( $"[CharacterTypesData] 最大レベルまでの上昇量が未設定、または不正です: {data.Type}" );
                }

                table[Convert.ToInt32( type )] = data;
            }

            for ( int i = 0; i < table.Length; ++i )
            {
                if ( string.IsNullOrEmpty( table[i].Type ) )
                {
                    Debug.LogWarning( $"[CharacterTypesData] 種別のデータがありません(既定値を用います): {( T ) Enum.ToObject( typeof( T ), i )}" );
                }
            }
        }
    }
}

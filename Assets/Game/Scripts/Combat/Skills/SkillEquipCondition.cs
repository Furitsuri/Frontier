using Frontier.Entities;
using System;
using UnityEngine;

namespace Frontier.Combat
{
    /// <summary>
    /// スキルを装備出来るキャラクターの種別(ジョブ)の条件です。アクティブスキル・パッシブスキルで共通して使います。
    /// 味方(ALLIES)と敵(ENEMIES)は種別の番号が重複するため、陣営ごとに別のビット列で保持します
    /// (種別の番号がそのままビットの位置になります。intのため、種別は陣営ごとに32種までです)。
    /// </summary>
    public readonly struct SkillEquipCondition
    {
        private const string ALL_TYPES_NAME = "ALL";    // 全ての種別(今後追加される種別も含む)を表す名前
        private const int ALL_TYPES_BITS    = ~0;

        private readonly int _allyBits;
        private readonly int _enemyBits;

        /// <param name="skillName">スキル名(データの不備を報告する際に用います)</param>
        /// <param name="allies">装備出来る味方の種別名(ALLIES)。"ALL"で全種別、空の場合は味方は装備不可</param>
        /// <param name="enemies">装備出来る敵の種別名(ENEMIES)。"ALL"で全種別、空の場合は敵は装備不可</param>
        public SkillEquipCondition( string skillName, string[] allies, string[] enemies )
        {
            _allyBits   = ParseTypeBits<ALLIES>( skillName, allies, ( int ) ALLIES.NUM );
            _enemyBits  = ParseTypeBits<ENEMIES>( skillName, enemies, ( int ) ENEMIES.NUM );

            if( 0 == _allyBits && 0 == _enemyBits )
            {
                Debug.LogError( $"[SkillEquipCondition] {skillName} を装備出来る種別がありません。スキルデータのEquipableAllies・EquipableEnemiesを確認してください。" );
            }
        }

        /// <summary>
        /// 味方のいずれかの種別が装備出来るかを返します(falseの場合は敵専用のスキルです)
        /// </summary>
        public bool IsEquipableByAnyAlly => 0 != _allyBits;

        /// <summary>
        /// 指定のキャラクターが装備出来るかを返します。第三勢力(OTHER)は種別が未定義のため、装備不可とします
        /// </summary>
        public bool IsEquipable( in Status status )
        {
            switch( status.characterTag )
            {
                case CHARACTER_TAG.ALLY:    return Methods.HasAnyFlag( _allyBits, ( ALLIES ) status.PrefabIndex );
                case CHARACTER_TAG.ENEMY:   return Methods.HasAnyFlag( _enemyBits, ( ENEMIES ) status.PrefabIndex );
                default:                    return false;
            }
        }

        static private int ParseTypeBits<T>( string skillName, string[] typeNames, int typeNum ) where T : struct, Enum
        {
            int bits = 0;
            if( typeNames == null ) { return bits; }

            foreach( var typeName in typeNames )
            {
                if( ALL_TYPES_NAME == typeName ) { return ALL_TYPES_BITS; }

                if( !Enum.TryParse<T>( typeName, out var type ) || Convert.ToInt32( type ) < 0 || typeNum <= Convert.ToInt32( type ) )
                {
                    Debug.LogError( $"[SkillEquipCondition] {skillName} の装備出来る種別名が不正です: {typeName}({typeof( T ).Name})" );
                    continue;
                }

                Methods.SetBitFlag( ref bits, type );
            }

            return bits;
        }
    }
}

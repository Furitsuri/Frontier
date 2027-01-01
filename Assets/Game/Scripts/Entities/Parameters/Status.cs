using System;
using System.Collections.Generic;
using UnityEngine;
using Frontier.Combat;
using Frontier.Loaders;

namespace Frontier.Entities
{
    /// <summary>
    /// キャラクターのパラメータの構造体です
    /// </summary>
    [Serializable]
    public struct Status
    {
        public CHARACTER_TAG characterTag;  // キャラクタータグ
        public int characterIndex;          // キャラクター番号
        public int PrefabIndex;             // 使用するプレハブのインデックス
        public string Name;                 // キャラクター名
        public int Level;                   // レベル
        public int Exp;                     // 現在のレベル内で取得済みの経験値(次のレベルへの必要量(LevelExpData)に到達するとレベルが上がり、超えた分を繰り越す)
        public int StatusPoint;             // 未使用の成長ポイント(レベルアップ時に加算され、任意のステータスへ割り振れる。0〜Constants.STATUS_POINT_MAX)
        public int MaxHP;                   // 最大HP
        public int CurHP;                   // 現在HP
        public int Atk;                     // 攻撃力
        public int Def;                     // 防御力
        public int moveRange;               // 移動レンジ
        public int jumpForce;               // ジャンプレンジ
        public int maxSkillGauge;          // 素のスキルゲージ最大値(パッシブスキルの装備コストを差し引く前の値。実際の最大値はEffectiveMaxSkillGaugeを参照)
        public int CurSkillGauge;          // スキルゲージ現在値
        public int recoverySkillGauge;     // スキルゲージ回復値
        public ActiveSkillID[] EquipSkills;     // 装備しているアクティブスキル(EQUIPABLE_ACTIVE_SKILL_MAX_NUM枠)
        public PassiveSkillID[] PassiveSkills;  // 装備しているパッシブスキル(EQUIPABLE_PASSIVE_SKILL_MAX_NUM枠)

        /// <summary>
        /// これまでに獲得したアニマの総量(現在のレベルに到達するまでの必要量 + 現在のレベル内で取得済みの経験値)
        /// MEMO : レベルと経験値から必ず求まるため、食い違いが起きないよう、別の値としては保持しません。
        /// </summary>
        public int TotalAnima => LevelExpData.data[Mathf.Clamp( Level, 1, Constants.MAX_LEVEL )].RequiredTotalExp + Exp;

        /// <summary>
        /// キャラクターパラメータを適応させます
        /// ※C#のstructは基本的に値渡しで動作するため、this.CurHP = fdata.MaxHP;などとしても反映されない
        /// </summary>
        /// <param name="status">適応先のキャラクターパラメータ</param>
        /// <param name="fdata">適応元のキャラクターパラメータ</param>
        static public void ApplyParams( ref Status status, in BattleFileLoader.CharacterDeployData fdata )
        {
            status = fdata.status;
            status.EnsureSkillSlots();
            status.RecoverFully();
        }

        /// <summary>
        /// HPとスキルゲージを最大値まで回復します
        /// </summary>
        public void RecoverFully()
        {
            CurHP           = MaxHP;
            CurSkillGauge   = EffectiveMaxSkillGauge;
        }

        /// <summary>
        /// スキルゲージの現在値が実際の最大値(EffectiveMaxSkillGauge)を超えている場合に、最大値まで切り詰めます。
        /// パッシブスキルの装備コスト導入以前のセーブデータ等、現在値が素の最大値のまま保存されている場合の補正に用います。
        /// </summary>
        public void ClampSkillGaugeToMax()
        {
            CurSkillGauge = Mathf.Min( CurSkillGauge, EffectiveMaxSkillGauge );
        }

        /// <summary>
        /// 最小攻撃レンジです(これより近い相手には通常攻撃出来ません)。攻撃レンジはキャラクターの種別ごとに一意に決まります(CharacterTypesData参照)。
        /// </summary>
        public int MinAttackRange => CharacterTypesData.Get( this ).MinAttackRange;

        /// <summary>
        /// 最大攻撃レンジです(高低差にもそのまま適用されます)。
        /// </summary>
        public int MaxAttackRange => CharacterTypesData.Get( this ).MaxAttackRange;

        /// <summary>
        /// 弾を持つキャラクターが、弾を撃たずに近接攻撃を行う最大の距離です(0の場合は距離によらず弾を撃ちます)。
        /// </summary>
        public int MeleeAttackMaxRange => CharacterTypesData.Get( this ).MeleeAttackMaxRange;

        /// <summary>
        /// 指定の距離が、通常攻撃のレンジ(最小～最大)に含まれるかを取得します。
        /// </summary>
        public bool IsWithinAttackRange( int distance ) => MinAttackRange <= distance && distance <= MaxAttackRange;

        /// <summary>
        /// 装備中のパッシブスキルの装備コストの合計です。
        /// </summary>
        public int PassiveSkillsCost => PassiveSkillsData.GetTotalCost( PassiveSkills );

        /// <summary>
        /// 実際のスキルゲージ最大値です。素の最大値(maxSkillGauge)から、装備中のパッシブスキルの装備コストの合計を差し引いた値になります。
        /// 戦闘中のゲージ上限・表示等、ゲージの最大値はこちらを参照してください(ステータス強化の対象はmaxSkillGaugeです)。
        /// </summary>
        public int EffectiveMaxSkillGauge => CalcEffectiveMaxSkillGauge( maxSkillGauge, PassiveSkillsCost );

        /// <summary>
        /// 指定枠に装備しているアクティブスキルが、実際のスキルゲージ最大値の範囲内で使用出来るかを返します。
        /// パッシブスキルの装備コストによって最大値が使用コストを下回った場合はfalseになります(未装備枠はtrue)。
        /// </summary>
        public bool IsEquipSkillWithinMaxSkillGauge( int slotIdx )
        {
            if( EquipSkills == null || slotIdx < 0 || EquipSkills.Length <= slotIdx ) { return true; }

            return ActiveSkillsData.IsCostWithinMaxSkillGauge( EquipSkills[slotIdx], EffectiveMaxSkillGauge );
        }

        /// <summary>
        /// 素のスキルゲージ最大値とパッシブスキルの装備コストの合計から、実際のスキルゲージ最大値を求めます。
        /// </summary>
        static public int CalcEffectiveMaxSkillGauge( int baseMaxSkillGauge, int passiveSkillsCost )
        {
            return Math.Max( 0, baseMaxSkillGauge - passiveSkillsCost );
        }

        /// <summary>
        /// 装備スキル枠を確保し、全枠を未装備(NONE)で初期化します。
        /// MEMO : ActiveSkillIDの0はPARRYであるため、配列を確保しただけの状態(全要素0)では全枠にPARRYが入ってしまう点に注意してください。
        /// </summary>
        public void Setup()
        {
            EquipSkills     = CreateEmptySkillSlots( Constants.EQUIPABLE_ACTIVE_SKILL_MAX_NUM, ActiveSkillID.NONE );
            PassiveSkills   = CreateEmptySkillSlots( Constants.EQUIPABLE_PASSIVE_SKILL_MAX_NUM, PassiveSkillID.NONE );
        }

        /// <summary>
        /// 装備スキル枠が未確保、または枠数が定数と一致しない場合に、枠数を揃えます。
        /// 既存の装備内容は保持し、不足する枠はNONEで補完します(超過分は切り捨てます)。
        /// パッシブスキル枠追加以前のセーブデータ・敵データJSON等、該当フィールドを持たないデータを読み込んだ際の補完に用います。
        /// 併せて、装備スキルを先頭の枠から詰めて並べます(途中に空き枠がある古いデータへの対応。PackSkillSlots参照)。
        /// </summary>
        public void EnsureSkillSlots()
        {
            EquipSkills     = ResizeSkillSlots( EquipSkills, Constants.EQUIPABLE_ACTIVE_SKILL_MAX_NUM, ActiveSkillID.NONE );
            PassiveSkills   = ResizeSkillSlots( PassiveSkills, Constants.EQUIPABLE_PASSIVE_SKILL_MAX_NUM, PassiveSkillID.NONE );

            PackSkillSlots( EquipSkills, ActiveSkillsData.IsValidSkill, ActiveSkillID.NONE );
            PackSkillSlots( PassiveSkills, PassiveSkillsData.IsValidSkill, PassiveSkillID.NONE );
        }

        /// <summary>
        /// 装備中のスキルのうち、このキャラクターの種別(ジョブ)では装備出来ないものを、指定のリストへ追加します(装備は変更しません)。
        /// </summary>
        public void CollectUnequipableSkills( List<ActiveSkillID> activeSkills, List<PassiveSkillID> passiveSkills )
        {
            foreach( var skillID in EquipSkills )
            {
                if( ActiveSkillsData.IsValidSkill( skillID ) && !ActiveSkillsData.IsEquipable( skillID, this ) ) { activeSkills.Add( skillID ); }
            }
            foreach( var skillID in PassiveSkills )
            {
                if( PassiveSkillsData.IsValidSkill( skillID ) && !PassiveSkillsData.IsEquipable( skillID, this ) ) { passiveSkills.Add( skillID ); }
            }
        }

        /// <summary>
        /// 装備中のスキルのうち、このキャラクターの種別(ジョブ)では装備出来ないものを外します(空いた枠は詰めます)。
        /// </summary>
        public void RemoveUnequipableSkills()
        {
            var status = this;  // 構造体のthisはラムダ式から参照出来ないため、複製を用いる
            PackSkillSlots( EquipSkills, skillID => ActiveSkillsData.IsEquipable( skillID, status ), ActiveSkillID.NONE );
            PackSkillSlots( PassiveSkills, skillID => PassiveSkillsData.IsEquipable( skillID, status ), PassiveSkillID.NONE );
        }

        /// <summary>
        /// 装備スキルを、並び順を保ったまま先頭の枠から詰めて並べます(配列を直接書き換えます)。
        /// 仕様として、装備スキルは必ず先頭から連番で並び、途中に空き枠を持ちません
        /// (例:4つ装備した状態で3つ目を外すと、4つ目が3つ目の枠へ移ります)。
        /// 無効なスキルIDは未装備(none)として扱います。
        /// </summary>
        static public void PackSkillSlots<T>( T[] slots, Func<T, bool> isValidSkill, T none ) where T : struct, Enum
        {
            if( slots == null ) { return; }

            int writeIdx = 0;
            for( int readIdx = 0; readIdx < slots.Length; ++readIdx )
            {
                if( !isValidSkill( slots[readIdx] ) ) { continue; }
                slots[writeIdx++] = slots[readIdx];
            }
            for( ; writeIdx < slots.Length; ++writeIdx )
            {
                slots[writeIdx] = none;
            }
        }

        static private T[] CreateEmptySkillSlots<T>( int slotNum, T none ) where T : struct, Enum
        {
            var slots = new T[slotNum];
            for( int i = 0; i < slotNum; ++i ) { slots[i] = none; }

            return slots;
        }

        static private T[] ResizeSkillSlots<T>( T[] source, int slotNum, T none ) where T : struct, Enum
        {
            if( source != null && source.Length == slotNum ) { return source; }

            var slots = CreateEmptySkillSlots( slotNum, none );
            if( source != null )
            {
                Array.Copy( source, slots, Math.Min( source.Length, slotNum ) );
            }

            return slots;
        }

        public void Init()
        {
            characterTag        = CHARACTER_TAG.NONE;
            characterIndex      = 0;
            Name                = "";
            Level               = 1;
            Exp                 = 0;
            StatusPoint         = 0;
            MaxHP               = 0;
            CurHP               = 0;
            Atk                 = 0;
            Def                 = 0;
            moveRange           = 0;
            jumpForce           = 0;
            maxSkillGauge      = 0;
            CurSkillGauge      = 0;
            recoverySkillGauge = 0;

        }

        /// <summary>
        /// スキルゲージをrecoverySkillGaugeと補正値の分だけ回復します
        /// 基本的に自ターン開始時に呼びます
        /// </summary>
        /// <param name="modifiedRecovery">回復値の補正値(BattleParams.ModifiedParam.recoverySkillGauge)</param>
        public void RecoverySkillGauge( int modifiedRecovery )
        {
            CurSkillGauge = GetRecoveredSkillGauge( modifiedRecovery );
        }

        /// <summary>
        /// 次に回復した後のスキルゲージの値を求めます(値は変更しません)
        /// </summary>
        /// <param name="modifiedRecovery">回復値の補正値(BattleParams.ModifiedParam.recoverySkillGauge)</param>
        public int GetRecoveredSkillGauge( int modifiedRecovery )
        {
            return Mathf.Clamp( CurSkillGauge + recoverySkillGauge + modifiedRecovery, 0, EffectiveMaxSkillGauge );
        }

        /// <summary>
        ///
        /// </summary>
        /// <param name="damage"></param>
        public void AddDamage( int damage )
        {
            CurHP = Mathf.Clamp( CurHP - damage, 0, MaxHP );
        }

        /// <summary>
        /// 未使用の成長ポイントを増減させます(負の値を渡すことでステータスへの割り振り消費にも使えます)。
        /// </summary>
        /// <param name="amount">増減させる量</param>
        public void AddStatusPoint( int amount )
        {
            StatusPoint = Mathf.Clamp( StatusPoint + amount, 0, Constants.STATUS_POINT_MAX );
        }

        /// <summary>
        /// 経験値を加算します。次のレベルへの必要量(LevelExpData)に到達する度にレベルを上げ、超えた分は次のレベルへ繰り越します。
        /// 最大レベルに到達した後も、獲得したアニマの総量(TotalAnima)に含めるために加算を続けます。
        /// MEMO : 戦闘中のキャラクターに対しては、能力値の補正値も更新されるCharacter.GainExp()を使用してください。
        /// </summary>
        /// <param name="amount">加算する量</param>
        /// <returns>レベルが上がったか</returns>
        public bool AddExp( int amount )
        {
            bool isLevelUp = false;

            Exp = Mathf.Max( 0, Exp + amount );
            while( !LevelExpData.IsMaxLevel( Level ) && LevelExpData.GetRequiredExp( Level ) <= Exp )
            {
                Exp -= LevelExpData.GetRequiredExp( Level );
                LevelUp();
                isLevelUp = true;
            }

            return isLevelUp;
        }

        /// <summary>
        /// レベルを1つ上げ、キャラクターの種別に応じて各ステータスを上昇させます(上昇量はLevelUpFormula、上限はStatusGrowthDataに従います)。
        /// 最大HPが上昇した分は、現在HPにも加算します。
        /// </summary>
        private void LevelUp()
        {
            var gains       = CharacterTypesData.Get( this ).MaxLevelGains;
            var ranges      = StatusGrowthData.data;
            int prevMaxHP   = MaxHP;

            MaxHP               = CalcGrownValue( MaxHP, gains.MaxHP, ranges.MaxHP );
            Atk                 = CalcGrownValue( Atk, gains.Atk, ranges.Atk );
            Def                 = CalcGrownValue( Def, gains.Def, ranges.Def );
            maxSkillGauge       = CalcGrownValue( maxSkillGauge, gains.MaxSkillGauge, ranges.maxSkillGauge );
            recoverySkillGauge  = CalcGrownValue( recoverySkillGauge, gains.RecoverySkillGauge, ranges.recoverySkillGauge );
            CurHP              += MaxHP - prevMaxHP;

            ++Level;    // 上昇量はレベルアップ前のレベルから求めるため、最後に上げる
        }

        /// <summary>
        /// レベルアップ後のステータスの値を求めます(既に上限を超えている場合は、現在の値のままとします)
        /// </summary>
        private int CalcGrownValue( int current, int totalGain, in StatusGrowthData.StatRange range )
        {
            return Mathf.Max( current, Mathf.Min( current + LevelUpFormula.CalcGain( totalGain, Level ), range.Max ) );
        }

        /// <summary>
        /// 指定したキャラクタータグに合致するかを取得します
        /// </summary>
        /// <param name="tag">指定するキャラクタータグ</param>
        /// <returns>合致しているか否か</returns>
        public bool IsMatchCharacterTag( CHARACTER_TAG tag )
        {
            return characterTag == tag;
        }

        /// <summary>
        /// 死亡判定を返します
        /// </summary>
        /// <returns>死亡しているか否か</returns>
        public bool IsDead()
        {
            return CurHP <= 0;
        }

        /// <summary>
        /// アクティブスキルを1つでも装備しているかを取得します
        /// </summary>
        public bool HasEquippedActiveSkill()
        {
            return EquipSkills != null && Array.Exists( EquipSkills, ActiveSkillsData.IsValidSkill );
        }

        /// <summary>
        /// 装備中のアクティブスキルの名前を取得します
        /// </summary>
        /// <returns>スキル名の配列</returns>
        public string[] GetEquipSkillNames()
        {
            string[] names = new string[Constants.EQUIPABLE_ACTIVE_SKILL_MAX_NUM];

            for( int i = 0; i < Constants.EQUIPABLE_ACTIVE_SKILL_MAX_NUM; ++i )
            {
                names[i] = "";
                if( !ActiveSkillsData.IsValidSkill( EquipSkills[i] ) ) { continue; }
                names[i] = ActiveSkillsData.data[( int ) EquipSkills[i]].Name;
                names[i] = names[i].Replace( "_", Environment.NewLine );
            }

            return names;
        }
    }
}
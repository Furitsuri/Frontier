using Frontier.Combat;
using Frontier.Entities;
using System.Collections.Generic;
using UnityEngine;
using static Frontier.Loaders.BattleFileLoader;
using static Constants;

namespace Frontier.FormTroop
{
    public static class RecruitFormula
    {
        /// <summary>
        /// ステージレベルと既存の雇用候補キャラクターリストを基にユニットタイプ、雇用コスト、ステータスデータを生成します
        /// </summary>
        /// <param name="stageLevel"></param>
        /// <param name="candidatedMercenaries"></param>
        /// <returns></returns>
        static public ( int unitTypeIndex, int cost, CharacterDeployData statusData ) GenerateEmploymentCandidateData( int level, int characterIndex, UnitLevelStatsContainer unitLevelStats, List<CharacterCandidate> candidatedMercenaries )
        {
            int unitTypeIndex       = SelectBalancedTypeIndex( candidatedMercenaries );
            int levelIndex          = Mathf.Clamp( level, 0, 10 );

            // Random.Rangeは第一引数はInclusiveですが第二引数がExclusiveであることに注意してください
            int hpRandValue         = Random.Range( -3, 4 );
            int atkRandValue        = Random.Range( -2, 3 );
            int defRandValue        = Random.Range( -2, 3 );
            int skillGaugeMaxRandValue     = Random.Range( 4, 6 );
            int skillGaugeRecovRandValue   = Random.Range( 0, 2 );

            CharacterDeployData statusData = unitLevelStats.Stats[unitTypeIndex].StatusDatas[levelIndex];
            // MEMO : CharacterDeployDataは構造体だが、内部の装備スキル配列は参照型のため、コピー元(unitLevelStats)と配列を共有してしまう。
            //        候補ごとに独立した配列を持たせるため、常に新規確保する(既存の内容は直後に全枠上書きするため保持不要)。
            statusData.status.Setup();

            // TODO : 仮実装
            string[] names = new string[] { "Joseph", "Micky", "Mark", "Tarner" };
            statusData.status.Name = names[Random.Range( 0, 4 )];

            statusData.status.characterTag   = CHARACTER_TAG.PLAYER;
            statusData.status.characterIndex = characterIndex;
            statusData.status.PrefabIndex    = unitTypeIndex;   // 生成に使用したプレハブのインデックスを保持しておく

            statusData.status.MaxHP += hpRandValue;
            statusData.status.CurHP = statusData.status.MaxHP;
            statusData.status.Atk += atkRandValue;
            statusData.status.Def += defRandValue;
            statusData.status.maxSkillGauge += skillGaugeMaxRandValue;
            statusData.status.CurSkillGauge = statusData.status.maxSkillGauge;
            statusData.status.recoverySkillGauge += skillGaugeRecovRandValue;
            statusData.status.EquipSkills[0] = ActiveSkillID.PARRY;           // TODO : 仮で0を入れているが、スキルの種類が決まり次第、ユニットタイプやレベルに応じてスキルを割り当てること
            statusData.status.EquipSkills[1] = ActiveSkillID.DOUBLE_STRIKE;   // 同上
            statusData.status.EquipSkills[2] = ActiveSkillID.DASH_SLASH;      // 同上
            statusData.status.EquipSkills[3] = ActiveSkillID.JUMP_SLASH;      // 同上
            statusData.status.RemoveUnequipableSkills();                      // 上記のうち、ユニットタイプの種別(ジョブ)では装備出来ないものを外す

            int employmentCost = CalcurateEmploymentCost( unitTypeIndex, statusData.status.Level, hpRandValue, atkRandValue, defRandValue, skillGaugeMaxRandValue, skillGaugeRecovRandValue );

            return ( unitTypeIndex, employmentCost, statusData );
        }

        /// <summary>
        /// キャラクターの雇用コストを、
        /// ユニットタイプとレベル、及び、
        /// 各パラメータに加算される乱数値(HP, 攻撃力, 防御力, スキルゲージ最大値及び回復値)
        /// から計算します
        /// </summary>
        /// <param name="unitType"></param>
        /// <param name="level"></param>
        /// <param name="hp"></param>
        /// <param name="atk"></param>
        /// <param name="def"></param>
        /// <param name="skillGaugeMax"></param>
        /// <param name="skillGaugeRecov"></param>
        /// <returns></returns>
        static private int CalcurateEmploymentCost( int unitType, int level, int hp, int atk, int def, int skillGaugeMax, int skillGaugeRecov )
        {
            // TODO : 仮で5としているが、ユニットタイプの総数が決まり次第、定数に変更し、尚且つファイル読込からコストを取得すること
            int[] unitCost = new int[5] { 10, 13, 15, 18, 20 }; 

            return
                unitCost[unitType] + 
                level * COEFFICIENT_RECRUIT_COST_LV + 
                hp * COEFFICIENT_RECRUIT_COST_HP + 
                atk * COEFFICIENT_RECRUIT_COST_ATK + 
                def * COEFFICIENT_RECRUIT_COST_DEF + 
                skillGaugeMax * COEFFICIENT_RECRUIT_COST_SKILL_GAUGE_MAX + 
                skillGaugeRecov * COEFFICIENT_RECRUIT_COST_SKILL_GAUGE_RECOV;
        }

        static private int SelectBalancedTypeIndex( List<CharacterCandidate> candidatedMercenaries )
        {
            // TODO : 仮で0か1を返すようにしているが、ユニットタイプの総数が決まり次第、定数に変更し、尚且つ既存の雇用候補キャラクターリストを基に、バランスの取れたユニットタイプを選択するロジックを実装すること
            return Random.Range( 0, 2 );
        }
    }
}

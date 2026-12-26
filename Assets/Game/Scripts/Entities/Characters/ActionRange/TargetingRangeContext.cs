using Frontier.Battle;
using Frontier.Combat;
using Frontier.Entities;
using Frontier.Stage;

public class TargetingRangeContext
    {
        public BattleRoutineController BtlRtnCtrl;
        public BattleRoutinePresenter Presenter;
        public Character Owner;
        public StageController  StageCtrl;
        /// <summary>
        /// 使用するスキル固有の範囲計算ルール(着地先の決定、射程調整時の絞り込み等)。
        /// スキル固有のルールを持たない場合は SkillRangeRules.Default を設定してください。
        /// </summary>
        public SkillRangeRules Rules = SkillRangeRules.Default;
        /// <summary>
        /// 攻撃を受ける側が使用可能なスキルの範囲(省略時は通常攻撃を受ける場合)
        /// </summary>
        public UseableSkillScope DefenceScope = UseableSkillScope.COMBAT_MODIFIER;
        /// <summary>
        /// 攻撃を受ける敵が使用する防御スキルを決める処理(プレイヤーが攻撃する場合のみ設定してください)
        /// </summary>
        public EnemyDefenceSkillPlanner DefencePlanner = null;
    }

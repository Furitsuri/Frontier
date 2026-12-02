using Frontier.Battle;
using Frontier.Combat;
using Zenject;

namespace Frontier.Sequences
{
    /// <summary>
    /// スキル名を表示し、表示を終えた時点で終了するシーケンスです。
    /// 通常攻撃として実行するスキル(ActiveSkillsData.IsNormalAttackSkill)は通常攻撃のシーケンスで実行されるため、
    /// その前にこのシーケンスを登録して、スキルを使用したことを示します
    /// </summary>
    public class SkillNameDisplaySequence : ISequence
    {
        [Inject] private BattleRoutineController _btlRtnCtrl = null;

        private readonly ActiveSkillID _skillId;
        private bool _isFinished;

        public SkillNameDisplaySequence( ActiveSkillID skillId )
        {
            _skillId = skillId;
        }

        public void Start()
        {
            _isFinished = false;
            _btlRtnCtrl.BtlPresenter.ShowCommandNameUI( _skillId, Constants.SKILL_NAME_DISPLAY_TIME, () => _isFinished = true );
        }

        public bool Update()
        {
            return _isFinished;
        }

        public void End() { }
    }
}

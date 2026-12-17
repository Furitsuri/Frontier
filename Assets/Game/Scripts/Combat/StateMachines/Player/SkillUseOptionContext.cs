using Frontier.Combat;
using Frontier.Entities;
using System;
using System.Collections.Generic;

namespace Frontier.Battle
{
    /// <summary>
    /// PlSkillUseOptionState に渡すコンテキストです。
    /// 表示する選択肢と、連携候補の予約済み攻撃者リストを保持します。
    /// </summary>
    public class SkillUseOptionContext
    {
        /// <summary>表示する選択肢</summary>
        public List<USE_SKILL_OPTION_TAG> Options { get; }

        /// <summary>
        /// 現在のスキルと攻撃対象が重複する予約済みアクションの攻撃者リスト。
        /// 連携候補がない場合は空リスト。
        /// </summary>
        public List<Character> CooperativeAttackers { get; }

        /// <summary>
        /// 表示はするが選択(決定)出来ない選択肢(スキルゲージの不足等)。無い場合は空リスト。
        /// </summary>
        public IReadOnlyCollection<USE_SKILL_OPTION_TAG> DisabledOptions { get; }

        /// <summary>
        /// カーソルが指す選択肢が変わった際(選択の開始時も含む)に、その選択肢を通知します。不要な場合はnull。
        /// </summary>
        public Action<USE_SKILL_OPTION_TAG> OnCursorOptionChanged { get; }

        public SkillUseOptionContext( List<USE_SKILL_OPTION_TAG> options, List<Character> cooperativeAttackers, IReadOnlyCollection<USE_SKILL_OPTION_TAG> disabledOptions = null, Action<USE_SKILL_OPTION_TAG> onCursorOptionChanged = null )
        {
            Options               = options;
            CooperativeAttackers  = cooperativeAttackers ?? new List<Character>();
            DisabledOptions       = disabledOptions ?? Array.Empty<USE_SKILL_OPTION_TAG>();
            OnCursorOptionChanged = onCursorOptionChanged;
        }
    }
}

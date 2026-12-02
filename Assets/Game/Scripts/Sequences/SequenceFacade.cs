using Frontier.Combat;
using Frontier.Entities;
using System.Collections.Generic;
using Zenject;

namespace Frontier.Sequences
{
    public class SequenceFacade
    {
        [Inject] private HierarchyBuilderBase _hierarchyBld = null;

        private SequenceHandler _handler = null;

        public void Setup( FocusRoutineBase handler )
        {
            LazyInject.GetOrCreate( ref _handler, () => handler as SequenceHandler );
        }

        public void RegistAttack( Character attacker, Character target )
        {
            var factory     = _hierarchyBld.InstantiateWithDiContainer<AttackSequenceCreator>( false );
            var param       = _hierarchyBld.InstantiateWithDiContainer<AttackSequenceParam>( false );
            param.Attacker  = attacker;
            param.Target    = target;

            ISequence attackSeq = factory.CreateSequence( param );

            _handler.Regist( attackSeq );
        }

        /// <summary>
        /// スキルのシーケンスを登録します。
        /// 通常攻撃として実行するスキル(ダブルストライク等)は、スキル名を表示した後、通常攻撃のシーケンスで実行します
        /// (スキルの効果(攻撃回数等)は、スキルの使用ONの時点で使用者に適用済みです)
        /// </summary>
        /// <param name="centerTileIndex">対象選択で決定された範囲の中心のタイル(範囲の中心を用いるスキル(罠等)のみ必要。それ以外は-1)</param>
        public void RegistSkillAction( Character attacker, Character target, ActiveSkillID skillID, List<CharacterKey> attackTargetCharaKeys, int centerTileIndex = -1 )
        {
            if( ActiveSkillsData.IsNormalAttackSkill( skillID ) )
            {
                _handler.Regist( _hierarchyBld.InstantiateWithDiContainer<SkillNameDisplaySequence>( new object[] { skillID }, false ) );
                RegistAttack( attacker, target );
                return;
            }

            var factory         = _hierarchyBld.InstantiateWithDiContainer<SkillActionSequenceCreator>( false );
            var param           = _hierarchyBld.InstantiateWithDiContainer<SkillActionSequenceParam>( false );
            param.Attacker      = attacker;
            param.Target        = target;
            param.SkillID       = skillID;
            param.AttackTargetCharaKeys = attackTargetCharaKeys;
            param.SkillAction   = ActiveSkillsData.CreateSkillAction( skillID, attacker, attackTargetCharaKeys, _hierarchyBld, centerTileIndex );
            ISequence skillActionSeq = factory.CreateSequence( param );
            _handler.Regist( skillActionSeq );
        }

        public void RegistSelfBuffs( Character owner, string cmdName )
        {
            var factory     = _hierarchyBld.InstantiateWithDiContainer<SelfBuffSequenceCreator>( false );
            var param       = _hierarchyBld.InstantiateWithDiContainer<SelfBuffSequenceParam>( false );
            param.Self      = owner;
            param.cmdName   = cmdName;

            ISequence selfBuffSeq = factory.CreateSequence( param );

            _handler.Regist( selfBuffSeq );
        }

        /// <summary>
        /// 連携スキルの 1 エントリを生成します。
        /// </summary>
        public CooperativeSkillEntry CreateCooperativeEntry( ActiveSkillID skillID, Character attacker, Character target, List<CharacterKey> attackTargetCharaKeys )
        {
            return new CooperativeSkillEntry
            {
                SkillID               = skillID,
                SkillAction           = ActiveSkillsData.CreateSkillAction( skillID, attacker, attackTargetCharaKeys, _hierarchyBld ),
                Attacker              = attacker,
                Target                = target,
                AttackTargetCharaKeys = attackTargetCharaKeys,
            };
        }

        /// <summary>
        /// 連携スキルシーケンスをハンドラに登録します。
        /// 発動前に、参加キャラクターへ順番に渦巻きエフェクトを表示する演出シーケンスを先に登録します。
        /// </summary>
        public void RegistCooperativeSkillAction( List<CooperativeSkillEntry> entries )
        {
            var participants = entries.ConvertAll( entry => entry.Attacker );
            RegistCooperativeVortexIntro( participants );

            var factory   = _hierarchyBld.InstantiateWithDiContainer<CooperativeSkillSequenceCreator>( false );
            var param     = _hierarchyBld.InstantiateWithDiContainer<CooperativeSkillSequenceParam>( false );
            param.Entries = entries;
            _handler.Regist( factory.CreateSequence( param ) );
        }

        /// <summary>
        /// 連携攻撃発動前の渦巻きエフェクト演出シーケンスをハンドラに登録します。
        /// </summary>
        private void RegistCooperativeVortexIntro( List<Character> participants )
        {
            var factory        = _hierarchyBld.InstantiateWithDiContainer<CooperativeVortexIntroSequenceCreator>( false );
            var param          = _hierarchyBld.InstantiateWithDiContainer<CooperativeVortexIntroSequenceParam>( false );
            param.Participants = participants;
            _handler.Regist( factory.CreateSequence( param ) );
        }

        public bool IsEmptySequence()
        {
            return _handler.GetSequencesCount() == 0;
        }
    }
}

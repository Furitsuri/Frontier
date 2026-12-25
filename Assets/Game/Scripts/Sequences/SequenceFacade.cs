using Frontier.Combat;
using Frontier.Entities;
using System.Collections.Generic;
using System.Linq;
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
                RegistMoraleChange( attacker, new[] { skillID } );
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
            RegistMoraleChange( attacker, new[] { skillID } );
        }

        public void RegistSelfBuffs( Character owner, ActiveSkillID skillID )
        {
            var factory     = _hierarchyBld.InstantiateWithDiContainer<SelfBuffSequenceCreator>( false );
            var param       = _hierarchyBld.InstantiateWithDiContainer<SelfBuffSequenceParam>( false );
            param.Self      = owner;
            param.SkillID   = skillID;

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
            RegistCooperativeVortexIntro( entries );

            var factory   = _hierarchyBld.InstantiateWithDiContainer<CooperativeSkillSequenceCreator>( false );
            var param     = _hierarchyBld.InstantiateWithDiContainer<CooperativeSkillSequenceParam>( false );
            param.Entries = entries;
            _handler.Regist( factory.CreateSequence( param ) );
            RegistMoraleChange( entries[0].Attacker, entries.Select( entry => entry.SkillID ) );
        }

        /// <summary>
        /// スキルの使用による士気の変動を、直前に登録したスキルの終了後に反映するよう登録します。変動の無いスキルの場合は何もしません。
        /// 連携を行ったことによる士気の上昇は、攻撃を繋げる度にCooperativeSkillSequenceが反映します
        /// </summary>
        /// <param name="user">スキルの使用者(連携の場合は参加者のいずれか。同じ陣営のため)</param>
        /// <param name="skillIDs">使用するスキル(連携の場合は参加者全員分。変動値は合計して1度に反映する)</param>
        private void RegistMoraleChange( Character user, IEnumerable<ActiveSkillID> skillIDs )
        {
            int amount = ActiveSkillsData.GetTotalMoraleChange( skillIDs );
            if( 0 == amount ) { return; }

            _handler.Regist( _hierarchyBld.InstantiateWithDiContainer<MoraleChangeSequence>( new object[] { user.GetStatusRef.characterTag, amount }, false ) );
        }

        /// <summary>
        /// 連携攻撃発動前の渦巻きエフェクト演出シーケンスをハンドラに登録します。
        /// </summary>
        private void RegistCooperativeVortexIntro( List<CooperativeSkillEntry> entries )
        {
            var factory        = _hierarchyBld.InstantiateWithDiContainer<CooperativeVortexIntroSequenceCreator>( false );
            var param          = _hierarchyBld.InstantiateWithDiContainer<CooperativeVortexIntroSequenceParam>( false );
            param.Entries      = entries;
            _handler.Regist( factory.CreateSequence( param ) );
        }

        public bool IsEmptySequence()
        {
            return _handler.GetSequencesCount() == 0;
        }
    }
}

using Frontier.Combat;
using Frontier.Entities;
using Frontier.Entities.Ai;
using System.Collections.Generic;
using System.Linq;
using Zenject;

namespace Frontier.Battle
{
    /// <summary>
    /// 味方の攻撃に対して敵が使用する防御スキルを、攻撃が確定する前に決めて使用ONにし(攻撃前に画面で確認出来るようにするため)、
    /// 攻撃が確定した時点で発動させます。攻撃を取り止めた場合や、攻撃対象が変わった場合は、使用ONを取り消します。
    /// どのスキルを使用するかの判断は、BattleLogicBase.SelectDefenceSkillsが行います。
    /// 連携攻撃に対しては、全員分の合計ダメージをもとに判断します(RefreshForCooperative)。カウンター等の、攻撃への反応を行うスキルは使用しません
    /// </summary>
    public class EnemyDefenceSkillPlanner
    {
        [Inject] private BattleRoutineController _btlRtnCtrl            = null;
        [Inject] private AttackTelegraphRegistry _telegraphRegistry     = null;

        private readonly List<Character> _defenders = new List<Character>();    // 防御スキルを選択させた敵
        private Character _counteredAttacker        = null;                     // 反撃の予測ダメージを表示している攻撃者

        /// <summary>
        /// 攻撃対象の敵に、使用する防御スキルを選択させ、使用ONにします。攻撃対象や攻撃側のスキルが変わる度に呼び出してください
        /// </summary>
        /// <param name="attacker">攻撃者(使用するスキルは使用ONにしておくこと)</param>
        /// <param name="targetKeys">攻撃対象</param>
        public void Refresh( Character attacker, IEnumerable<CharacterKey> targetKeys )
        {
            Clear();

            if( !IsDamagingAttack( attacker, out bool isSkill, out var attackSkillID ) ) { return; }

            var attackers    = new[] { attacker };
            var useableScope = isSkill ? EmDefenceSkillSelectState.GetSkillAttackDefenceScope( attackSkillID ) : UseableSkillScope.COMBAT_MODIFIER;
            foreach( var key in targetKeys )
            {
                SelectDefenceSkills( attackers, key, useableScope );
            }
        }

        /// <summary>
        /// 連携攻撃の攻撃対象の敵に、使用する防御スキルを選択させ、使用ONにします。
        /// 使用した防御スキルは、その連携の全ての攻撃に対して効果を持つため、受けるダメージは全員分の合計で判断します。
        /// 参加者が1人のみの場合は単独の攻撃となるため、選択済みの防御スキルを変更しません。
        /// </summary>
        /// <param name="reservations">連携に参加する予約(予約中は攻撃者のスキルが使用ONになっていないため、判断と予測の間だけ適用する)</param>
        /// <param name="owner">予約せずに連携を行うキャラクター(使用するスキルは使用ONにしておくこと)。居ない場合はnull</param>
        /// <param name="ownerTargetKeys">ownerの攻撃対象</param>
        /// <param name="defeats">指定した場合、倒れる攻撃対象を、撃破による士気の変動の予測として加える</param>
        /// <returns>防御スキルの効果を含めた、攻撃対象ごとのHPの予測変動量の合計</returns>
        public Dictionary<CharacterKey, int> RefreshForCooperative( IReadOnlyList<SkillActionReservationData> reservations, Character owner = null, IEnumerable<CharacterKey> ownerTargetKeys = null, DefeatMoraleTally defeats = null )
        {
            var btlCharaCdr         = _btlRtnCtrl.BtlCharaCdr;
            var toggledSlots        = new List<( Character attacker, List<int> slots )>();
            var attackersByTarget   = new Dictionary<CharacterKey, List<Character>>();
            int participantNum      = 0;

            void AddAttacker( Character attacker, IEnumerable<CharacterKey> targetKeys )
            {
                ++participantNum;
                foreach( var key in targetKeys )
                {
                    if( !attackersByTarget.TryGetValue( key, out var attackers ) ) { attackersByTarget[key] = attackers = new List<Character>(); }
                    attackers.Add( attacker );
                }
            }

            foreach( var data in reservations )
            {
                var attacker = btlCharaCdr.GetCharacter( data.AttackerKey );
                if( attacker == null ) { continue; }

                toggledSlots.Add( ( attacker, ReservedSkillActionApplier.ToggleReservedSkills( data, attacker ) ) );
                AddAttacker( attacker, data.AttackTargetCharaKeys );
            }
            if( owner != null ) { AddAttacker( owner, ownerTargetKeys ); }

            if( 1 < participantNum )
            {
                Clear();
                foreach( var pair in attackersByTarget )
                {
                    var damagingAttackers = pair.Value.Where( attacker => IsDamagingAttack( attacker, out _, out _ ) ).ToList();
                    if( 0 < damagingAttackers.Count ) { SelectDefenceSkills( damagingAttackers, pair.Key, UseableSkillScope.SKILL_ATTACK_DEFENCE ); }
                }
            }

            var totalHpChanges = new Dictionary<CharacterKey, int>();
            foreach( var pair in attackersByTarget )
            {
                var target = btlCharaCdr.GetCharacter( pair.Key );
                if( target == null ) { continue; }

                int total = pair.Value.Sum( attacker => btlCharaCdr.CalculateExpectedHpChange( attacker, target ).total );
                totalHpChanges[pair.Key] = total;
                // 攻撃者のレベルは、実際に倒した場合と同じく、その対象を攻撃する参加者の平均とする(CooperativeSkillSequence参照)
                defeats?.AddIfDefeated( target, total, pair.Value[0].GetStatusRef.characterTag, ( float ) pair.Value.Average( attacker => attacker.GetStatusRef.Level ) );
            }

            foreach( var ( attacker, slots ) in toggledSlots )
            {
                foreach( int slot in slots ) { attacker.BattleLogic.ToggleEquipSkill( slot ); }
            }

            return totalHpChanges;
        }

        /// <summary>
        /// 使用ONにした防御スキルを取り消します(発動が確定したものは対象になりません)
        /// </summary>
        public void Clear()
        {
            foreach( var defender in _defenders )
            {
                if( defender == null ) { continue; }

                defender.BattleLogic.RevertSkillsToggledOn();
                EmDefenceSkillSelectState.RefreshDefenceUseableSkillFlags( defender );   // 表示中のパラメータウィンドウにも反映される
            }
            _defenders.Clear();

            ClearCounterPreview();
        }

        /// <summary>
        /// 使用ONにした防御スキルを発動させます。攻撃の実行が確定した時点で、攻撃のシーケンスを登録する前に呼び出してください
        /// </summary>
        public void Commit()
        {
            foreach( var defender in _defenders )
            {
                if( defender == null ) { continue; }

                defender.BattleLogic.ConsumeSkillGaugeForSkill();
                defender.BattleLogic.RegistSelfBuffSequences();
            }
            _defenders.Clear();

            ClearCounterPreview();
        }

        /// <summary>
        /// 予約した攻撃を単独で実行する場合に、攻撃対象の敵に防御スキルを選択させ、撃破による士気の変動を予測します。
        /// 予約中は攻撃者のスキルが使用ONになっていないため、判断と予測の間だけ適用します
        /// </summary>
        /// <returns>反撃で攻撃者が倒れることによる味方の士気の変動値と、倒れるキャラクター(反撃で倒れる攻撃者を含む)の集計</returns>
        public ( int counterMoraleChange, DefeatMoraleTally defeats ) RefreshForReservation( SkillActionReservationData data, Character attacker )
        {
            var slots = ReservedSkillActionApplier.ToggleReservedSkills( data, attacker );

            var btlCharaCdr = _btlRtnCtrl.BtlCharaCdr;
            var target      = data.FocusedTargetCharaKey.IsValid() ? btlCharaCdr.GetCharacter( data.FocusedTargetCharaKey ) : null;
            Refresh( attacker, data.AttackTargetCharaKeys );
            btlCharaCdr.ApplyDamageExpect( attacker, target );
            ShowCounterPreview( attacker, target );
            int moraleChange = ForecastMoraleChangeByCounter( attacker, target );
            var defeats      = ForecastDefeatMorale( attacker, data.AttackTargetCharaKeys, target );

            foreach( int slot in slots ) { attacker.BattleLogic.ToggleEquipSkill( slot ); }

            return ( moraleChange, defeats );
        }

        /// <summary>
        /// 攻撃対象が反撃する場合に、攻撃者が受けるダメージを、攻撃者のHPゲージとパラメータウィンドウに表示します
        /// </summary>
        public void ShowCounterPreview( Character attacker, Character target )
        {
            ClearCounterPreview();

            var ( single, total ) = ForecastCounterHpChange( attacker, target );
            if( 0 <= total ) { return; }

            _counteredAttacker = attacker;
            attacker.BattleParams.TmpParam.SetExpectedHpChange( single, total );
            _btlRtnCtrl.BtlPresenter.SetPredictedDamageOnCharacter( attacker, -total );
        }

        /// <summary>
        /// 反撃で攻撃者が倒れる場合に、それによって変動する攻撃者の陣営の士気の値を予測します
        /// </summary>
        /// <returns>士気の変動値(負の値)。倒れない場合は0</returns>
        public int ForecastMoraleChangeByCounter( Character attacker, Character target )
        {
            var defeats = _btlRtnCtrl.BtlCharaCdr.CreateDefeatMoraleTally();
            AddDefeatByCounter( defeats, attacker, target );

            return defeats.GetChange( attacker.GetStatusRef.characterTag );
        }

        /// <summary>
        /// 単独の攻撃で倒れる攻撃対象と、反撃で倒れる攻撃者を予測し、撃破による士気の変動として集計します。
        /// 敵の防御スキルを決めた後(Refreshの後)に呼び出してください
        /// </summary>
        /// <param name="focusedTarget">反撃を行い得る攻撃対象</param>
        public DefeatMoraleTally ForecastDefeatMorale( Character attacker, IEnumerable<CharacterKey> targetKeys, Character focusedTarget )
        {
            var defeats = _btlRtnCtrl.BtlCharaCdr.ForecastDefeatMorale( attacker, targetKeys );
            AddDefeatByCounter( defeats, attacker, focusedTarget );

            return defeats;
        }

        /// <summary>
        /// 攻撃対象の反撃で攻撃者が倒れる場合に、撃破として集計に加えます
        /// </summary>
        private void AddDefeatByCounter( DefeatMoraleTally defeats, Character attacker, Character target )
        {
            var ( _, total ) = ForecastCounterHpChange( attacker, target );
            if( 0 == total ) { return; }    // 反撃されない場合(攻撃対象が居ない場合を含む)

            defeats.AddIfDefeated( attacker, total, target.GetStatusRef.characterTag, target.GetStatusRef.Level );
        }

        /// <summary>
        /// ダメージを与える攻撃かを判定します(回復・弱体化等の、ダメージを与えないスキルに対しては防御スキルを使用しない)
        /// </summary>
        /// <param name="isSkill">通常攻撃ではなく、スキルによる攻撃か</param>
        private static bool IsDamagingAttack( Character attacker, out bool isSkill, out ActiveSkillID attackSkillID )
        {
            isSkill = BattleCharacterCoordinator.TryGetToggledTransitSkill( attacker, out attackSkillID );
            return !isSkill || ActionType.ATTACK == ActiveSkillsData.data[( int ) attackSkillID].ActionType;
        }

        /// <summary>
        /// 攻撃対象が敵であれば、使用する防御スキルを選択させ、使用ONにします
        /// </summary>
        private void SelectDefenceSkills( IReadOnlyList<Character> attackers, CharacterKey targetKey, UseableSkillScope useableScope )
        {
            var target = _btlRtnCtrl.BtlCharaCdr.GetCharacter( targetKey );
            if( target == null || CHARACTER_TAG.ENEMY != target.GetStatusRef.characterTag ) { return; }

            _defenders.Add( target );
            target.BattleLogic.SelectDefenceSkills( new DefenceSkillContext( attackers, target, _btlRtnCtrl.BtlCharaCdr ), useableScope, GetReservedSkillGauge( target ) );
        }

        private void ClearCounterPreview()
        {
            if( _counteredAttacker != null )
            {
                _counteredAttacker.BattleParams.TmpParam.SetExpectedHpChange( 0, 0 );
                _btlRtnCtrl.BtlPresenter.SetPredictedDamageOnCharacter( _counteredAttacker, 0 );
            }
            _counteredAttacker = null;
        }

        /// <summary>
        /// 攻撃対象の反撃で攻撃者が受けるHPの変動量を予測します。反撃しない場合や、攻撃対象が先に倒れる場合は0を返します
        /// </summary>
        private ( int single, int total ) ForecastCounterHpChange( Character attacker, Character target )
        {
            if( target == null || !target.BattleParams.IsSkillApplied( ActiveSkillID.COUNTER ) || !CounterUsageRule.CanReach( attacker, target ) ) { return ( 0, 0 ); }

            var ( _, total ) = _btlRtnCtrl.BtlCharaCdr.CalculateExpectedHpChange( attacker, target );
            if( target.GetStatusRef.CurHP + total <= 0 ) { return ( 0, 0 ); }

            return _btlRtnCtrl.BtlCharaCdr.CalculateExpectedHpChange( target, attacker );
        }

        /// <summary>
        /// 次のフェーズで使用を予約しているスキル(予兆)のために、残しておくスキルゲージの量を取得します
        /// </summary>
        private int GetReservedSkillGauge( Character chara )
        {
            if( !_telegraphRegistry.TryGet( chara, out var option ) || !ActiveSkillsData.IsValidSkill( option.SkillID ) ) { return 0; }

            return ActiveSkillsData.data[( int ) option.SkillID].Cost;
        }
    }
}

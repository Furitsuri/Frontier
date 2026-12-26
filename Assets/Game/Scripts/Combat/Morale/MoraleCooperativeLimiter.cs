using Frontier.Combat;
using Frontier.Entities;
using System;
using System.Collections.Generic;
using System.Linq;
using Zenject;
using static Constants;

namespace Frontier.Battle
{
    /// <summary>
    /// 味方の士気レベルに応じた、1回の連携に参加出来る人数の上限を扱います(連携を行うのは味方のみのため、敵の士気は影響しません)。
    /// 上限に関する判定と、士気の低下で上限を超えた予約の取り消しは全てこのクラスに集約しており、他のクラスは結果を参照するのみです。
    /// 予約の時点で上限を超えないようにし(CanJoin)、上限が下がった場合は超えた分を直ちに取り消すため、
    /// 攻撃対象の重なる予約のまとまり(1回の連携として実行される単位)が上限を超えた状態で残ることはありません。
    /// MEMO : この仕様を廃止する場合は、GetMaxParticipants()が十分に大きな値を返すようにすれば、全ての制限・確認が働かなくなります
    ///        (士気ゲージの横に表示する人数は、MoralePresenterのSetCooperativeLimitの呼び出しを除いてください)
    /// </summary>
    public class MoraleCooperativeLimiter
    {
        [Inject] private MoraleHandler _moraleHdlr                      = null;
        [Inject] private SkillActionReservationQueue _reservationQueue  = null;
        [Inject] private BattleRoutineController _btlRtnCtrl            = null;

        private CooperativeCandidateFinder _candidateFinder = null;
        private int _maxParticipants                        = 0;    // 変化の検知用に保持している、現在の上限

        /// <summary>
        /// 上限の人数が変化した際に通知されます(超過した予約の取り消し後)
        /// </summary>
        public event Action OnLimitChanged;

        [Inject]
        private void Construct()
        {
            _candidateFinder = new CooperativeCandidateFinder( _reservationQueue, _btlRtnCtrl );
            _maxParticipants = GetMaxParticipants();

            _moraleHdlr.OnChanged += OnMoraleChanged;
        }

        /// <summary>
        /// 現在の士気における、1回の連携に参加出来る最大人数を取得します
        /// </summary>
        public int GetMaxParticipants() => GetMaxParticipants( _moraleHdlr.GetMorale( CHARACTER_TAG.PLAYER ) );

        /// <summary>
        /// 指定の攻撃対象への攻撃を、連携または連携予約として加えられるか(加えても参加人数が上限を超えないか)を判定します
        /// </summary>
        public bool CanJoin( List<CharacterKey> attackTargetCharaKeys )
        {
            return _candidateFinder.GetCooperativeReservations( attackTargetCharaKeys ).Count + 1 <= _maxParticipants;
        }

        /// <summary>
        /// 指定のキャラクターを攻撃対象とする連携の予約が、上限の人数に達しているかを判定します
        /// </summary>
        public bool IsReachedMax( in CharacterKey targetKey )
        {
            return _maxParticipants <= _candidateFinder.GetCooperativeReservations( new List<CharacterKey> { targetKey } ).Count;
        }

        /// <summary>
        /// 指定のスキルを使用した場合に、士気の変動(連携による上昇を含む。MoraleGainData.CalcSkillUseChange)で上限が下がり、予約が取り消されるキャラクターを取得します。
        /// 士気が上がる場合は上限が下がらないため、取り消されるキャラクターは居ません
        /// </summary>
        /// <param name="skillIDs">使用するスキル(連携の場合は参加者全員分)</param>
        /// <param name="executingAttackers">同時に予約を実行するため、取り消しの対象とならないキャラクター</param>
        /// <param name="additionalMoraleChange">スキルの使用以外で変動する士気の値(反撃で倒れる場合の低下等)</param>
        public List<Character> GetAttackersCancelledBySkillUse( IEnumerable<ActiveSkillID> skillIDs, ICollection<CharacterKey> executingAttackers, int additionalMoraleChange = 0 )
        {
            int morale    = _moraleHdlr.GetMorale( CHARACTER_TAG.PLAYER ) + MoraleGainData.CalcSkillUseChange( skillIDs ) + additionalMoraleChange;
            var remaining = _reservationQueue.GetAll().Where( data => !executingAttackers.Contains( data.AttackerKey ) );

            return CollectOverflowReservations( remaining, GetMaxParticipants( morale ) )
                .Select( data => _btlRtnCtrl.BtlCharaCdr.GetCharacter( data.AttackerKey ) )
                .Where( attacker => attacker != null )
                .ToList();
        }

        /// <summary>
        /// 指定の士気の値における、1回の連携に参加出来る最大人数を取得します
        /// </summary>
        private static int GetMaxParticipants( int morale )
        {
            return MORALE_COOPERATIVE_MAX_PARTICIPANTS[MoraleHandler.GetLevelOfMorale( morale )];
        }

        /// <summary>
        /// 士気の変化によって上限が変わった場合に、上限を超えた予約を取り消します
        /// </summary>
        private void OnMoraleChanged()
        {
            int maxParticipants = GetMaxParticipants();
            if( maxParticipants == _maxParticipants ) { return; }

            _maxParticipants = maxParticipants;

            foreach( var overflow in CollectOverflowReservations( _reservationQueue.GetAll(), _maxParticipants ) )
            {
                if( _reservationQueue.TryDequeueByAttackerKey( overflow.AttackerKey, out var data ) )
                {
                    _btlRtnCtrl.BtlCharaCdr.ForceEndReservation( data );
                }
            }

            OnLimitChanged?.Invoke();
        }

        /// <summary>
        /// 攻撃対象の重なる予約のまとまりがそれぞれ上限以下になるまで、まとまりの中で最後に登録されたものから順に選び出します。
        /// 1件除くとまとまりが分かれる場合があるため、除く度にまとまりを組み直します
        /// </summary>
        private static List<SkillActionReservationData> CollectOverflowReservations( IEnumerable<SkillActionReservationData> reservations, int maxParticipants )
        {
            var remaining = reservations.ToList();
            var overflows = new List<SkillActionReservationData>();

            while( true )
            {
                var overflowGroup = CooperativeCandidateFinder.GroupReservationsByCommonTargets( remaining ).Find( group => maxParticipants < group.Count );
                if( overflowGroup == null ) { return overflows; }

                var newest = overflowGroup[overflowGroup.Count - 1];
                overflows.Add( newest );
                remaining.Remove( newest );
            }
        }
    }
}

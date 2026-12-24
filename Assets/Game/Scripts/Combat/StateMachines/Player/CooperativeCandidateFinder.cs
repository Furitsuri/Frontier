using Frontier.Combat;
using Frontier.Entities;
using System.Collections.Generic;
using System.Linq;

namespace Frontier.Battle
{
    /// <summary>
    /// 予約済みアクションの中から、指定した攻撃対象に連なる(攻撃対象が重なる、または重なりが連鎖する)「連携候補」を検索します。
    /// SkillActionReservationQueue を参照します。
    /// </summary>
    public class CooperativeCandidateFinder
    {
        private readonly SkillActionReservationQueue _reservationQueue;
        private readonly BattleRoutineController _btlRtnCtrl;

        public CooperativeCandidateFinder( SkillActionReservationQueue reservationQueue, BattleRoutineController btlRtnCtrl )
        {
            _reservationQueue = reservationQueue;
            _btlRtnCtrl       = btlRtnCtrl;
        }

        /// <summary>
        /// 指定の攻撃対象リストに連なる予約済みアクションの攻撃者リストを返します(GetCooperativeReservations参照)。
        /// </summary>
        public List<Character> GetCooperativeAttackers( List<CharacterKey> attackTargetCharaKeys )
        {
            var result = new List<Character>();
            foreach( var reservation in GetCooperativeReservations( attackTargetCharaKeys ) )
            {
                var attacker = _btlRtnCtrl.BtlCharaCdr.GetCharacter( reservation.AttackerKey );
                if( attacker != null && !result.Contains( attacker ) )
                {
                    result.Add( attacker );
                }
            }
            return result;
        }

        /// <summary>
        /// 指定の攻撃対象リストに連なる予約済みアクションのデータ一覧を、予約の古い順に返します。
        /// 攻撃対象が直接重なる予約に加え、その予約の攻撃対象を介して重なりが連鎖する予約も含みます
        /// (指定の対象がE2、予約AがE1・E2、予約BがE1を攻撃対象とする場合、Aは直接、BはAを介して連なるため、A・Bの両方)。
        /// </summary>
        public List<SkillActionReservationData> GetCooperativeReservations( List<CharacterKey> attackTargetCharaKeys )
        {
            return CollectConnectedReservations( _reservationQueue.GetAll().ToList(), attackTargetCharaKeys );
        }

        /// <summary>
        /// 予約済みアクションを、攻撃対象が重なるもの同士のグループに分けて返します。
        /// 重なりの連鎖の扱いは GetCooperativeReservations と同じです(AとBが、BとCがそれぞれ重なる場合は、A・B・Cで1グループ)。
        /// グループは含む予約のうち最も古いものの順に、グループ内は予約の古い順に並びます。
        /// </summary>
        public List<List<SkillActionReservationData>> GroupReservationsByCommonTargets()
        {
            return GroupReservationsByCommonTargets( _reservationQueue.GetAll() );
        }

        /// <summary>
        /// 指定の予約を、攻撃対象が重なるもの同士のグループに分けて返します(実際の予約の一部を取り除いた場合の判定等に用います)
        /// </summary>
        public static List<List<SkillActionReservationData>> GroupReservationsByCommonTargets( IEnumerable<SkillActionReservationData> reservations )
        {
            var groups    = new List<List<SkillActionReservationData>>();
            var remaining = reservations.ToList();
            while( 0 < remaining.Count )
            {
                var group = CollectConnectedReservations( remaining, remaining[0].AttackTargetCharaKeys );
                // 攻撃対象を持たない予約(全ての対象が倒れた等)は何とも連ならないため、単独のグループとする
                if( group.Count <= 0 ) { group.Add( remaining[0] ); }
                groups.Add( group );
                remaining.RemoveAll( group.Contains );
            }
            return groups;
        }

        /// <summary>
        /// 指定の予約の中から、指定の攻撃対象に連なる予約(攻撃対象が直接重なるもの、および重なりが連鎖するもの)を、指定の予約の並び順で集めます
        /// </summary>
        private static List<SkillActionReservationData> CollectConnectedReservations( List<SkillActionReservationData> reservations, IEnumerable<CharacterKey> attackTargetCharaKeys )
        {
            var connectedKeys = new HashSet<CharacterKey>( attackTargetCharaKeys );
            var members       = new HashSet<SkillActionReservationData>();

            // 予約を加える度に連なる攻撃対象が増えるため、加わる予約が無くなるまで繰り返す
            bool isAdded;
            do
            {
                isAdded = false;
                foreach( var reservation in reservations )
                {
                    if( members.Contains( reservation ) ) { continue; }
                    if( !reservation.AttackTargetCharaKeys.Any( connectedKeys.Contains ) ) { continue; }

                    members.Add( reservation );
                    connectedKeys.UnionWith( reservation.AttackTargetCharaKeys );
                    isAdded = true;
                }
            } while( isAdded );

            return reservations.Where( members.Contains ).ToList();
        }
    }
}

using Frontier.Combat;
using Frontier.Entities;
using System.Collections.Generic;
using System.Linq;

namespace Frontier.Battle
{
    /// <summary>
    /// 予約済みアクションの中から、指定した攻撃対象と重複する「連携候補」を検索します。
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
        /// 指定の攻撃対象リストと重複する予約済みアクションの攻撃者リストを返します。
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
        /// 指定の攻撃対象リストと重複する予約済みアクションのデータ一覧を返します。
        /// </summary>
        public List<SkillActionReservationData> GetCooperativeReservations( List<CharacterKey> attackTargetCharaKeys )
        {
            var result = new List<SkillActionReservationData>();
            foreach( var reservation in _reservationQueue.GetAll() )
            {
                bool hasCommonTarget = reservation.AttackTargetCharaKeys.Any( key => attackTargetCharaKeys.Contains( key ) );
                if( hasCommonTarget ) { result.Add( reservation ); }
            }
            return result;
        }

        /// <summary>
        /// 予約済みアクションを、攻撃対象が重なるもの同士のグループに分けて返します。
        /// 直接は重ならなくても、間の予約を介して重なりが連鎖する予約は同じグループとします(AとBが、BとCがそれぞれ重なる場合は、A・B・Cで1グループ)。
        /// グループは含む予約のうち最も古いものの順に、グループ内は予約の古い順に並びます。
        /// </summary>
        public List<List<SkillActionReservationData>> GroupReservationsByCommonTargets()
        {
            var reservations = _reservationQueue.GetAll().ToList();

            // 各予約が属するグループの代表(Union-Find)。代表は常にグループ内で最も古い予約とする
            var parents = Enumerable.Range( 0, reservations.Count ).ToArray();
            int Find( int i ) { while( parents[i] != i ) { i = parents[i] = parents[parents[i]]; } return i; }

            for( int i = 0; i < reservations.Count; ++i )
            {
                for( int j = i + 1; j < reservations.Count; ++j )
                {
                    bool hasCommonTarget = reservations[i].AttackTargetCharaKeys.Any( key => reservations[j].AttackTargetCharaKeys.Contains( key ) );
                    if( !hasCommonTarget ) { continue; }

                    int rootI = Find( i );
                    int rootJ = Find( j );
                    if( rootI == rootJ ) { continue; }
                    if( rootI < rootJ ) { parents[rootJ] = rootI; }
                    else { parents[rootI] = rootJ; }
                }
            }

            var groups      = new List<List<SkillActionReservationData>>();
            var groupByRoot = new Dictionary<int, List<SkillActionReservationData>>();
            for( int i = 0; i < reservations.Count; ++i )
            {
                int root = Find( i );
                if( !groupByRoot.TryGetValue( root, out var group ) )
                {
                    group = new List<SkillActionReservationData>();
                    groupByRoot[root] = group;
                    groups.Add( group );
                }
                group.Add( reservations[i] );
            }

            return groups;
        }
    }
}

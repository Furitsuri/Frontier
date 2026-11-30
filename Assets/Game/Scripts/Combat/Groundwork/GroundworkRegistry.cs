using Frontier.Combat;
using Frontier.Entities;
using Frontier.Stage;
using System;
using System.Collections.Generic;
using UnityEngine;
using Zenject;

namespace Frontier.Battle
{
    /// <summary>
    /// 使用中の布石(自フェーズで使用し、相手のフェーズで効果を発揮するスキル)を保持し、その効果の有無を判定します。
    /// 表示はGroundworkDisplayが担い、このクラスはステージ上の見た目に関知しません(内容の変化はOnChangedで通知します)。
    ///
    /// 布石は次の2種類に分かれます。
    ///   ・術者に付くもの(防衛線・挑発) : 術者の周囲を範囲とし、術者が撃破されると消えます
    ///   ・タイルに付くもの(罠)         : 指定のタイルに残り、術者が撃破されても消えません
    /// MEMO : 布石は使用した時点で行動を終了させるため、効果が続く間に術者が自ら移動することはありません。そのため範囲は使用した時点で確定させています。
    /// </summary>
    public class GroundworkRegistry
    {
        /// <summary>
        /// 使用中の布石1件分のデータです
        /// </summary>
        public class Entry
        {
            public Character Owner;             // 術者(撃破され破棄されている場合がある)
            public CharacterKey OwnerKey;       // 術者の識別キー
            public ActiveSkillID SkillID;       // 使用したスキル
            public int OriginTileIndex;         // 術者の位置(タイルに付く布石の場合は、仕掛けたタイル)
            public HashSet<int> TileIndices;    // 効果の範囲
            public int RemainingTurns;          // 残りの効果時間(術者の軍のターンが開始する度に減る)
        }

        [Inject] private IStageDataProvider _stageDataProvider = null;

        private readonly List<Entry> _entries = new List<Entry>();  // 使用した順

        /// <summary>
        /// 使用中の布石の一覧(使用した順)
        /// </summary>
        public IReadOnlyList<Entry> Entries => _entries;

        /// <summary>
        /// 使用中の布石の内容が変化した際に通知されます
        /// </summary>
        public event Action OnChanged;

        /// <summary>
        /// 布石を使用します。同じ術者が同じスキルを既に使用している場合は置き換えます(罠は1人につき1つまで)
        /// </summary>
        /// <param name="owner">術者</param>
        /// <param name="skillID">使用するスキル</param>
        /// <param name="originTileIndex">術者の位置(タイルに付く布石の場合は、仕掛けるタイル)</param>
        public void Place( Character owner, ActiveSkillID skillID, int originTileIndex )
        {
            var ownerKey = owner.GetCharacterKey();
            _entries.RemoveAll( entry => entry.OwnerKey == ownerKey && entry.SkillID == skillID );

            _entries.Add( new Entry
            {
                Owner           = owner,
                OwnerKey        = ownerKey,
                SkillID         = skillID,
                OriginTileIndex = originTileIndex,
                TileIndices     = CollectEffectTiles( skillID, originTileIndex ),
                RemainingTurns  = Mathf.Max( 1, ActiveSkillsData.data[( int ) skillID].Duration ),
            } );

            OnChanged?.Invoke();
        }

        /// <summary>
        /// 指定の軍のターンが開始した際に、その軍の布石の効果時間を進め、効果時間が終了したものを取り除きます
        /// </summary>
        public void AdvanceTurn( CHARACTER_TAG ownerTag )
        {
            foreach( var entry in _entries )
            {
                if( entry.OwnerKey.CharacterTag == ownerTag ) { --entry.RemainingTurns; }
            }

            RemoveEntries( entry => entry.RemainingTurns <= 0 );
        }

        /// <summary>
        /// キャラクターが撃破された際に、そのキャラクターに付く布石を取り除きます(タイルに付く布石は残ります)
        /// </summary>
        public void RemoveByOwnerDeath( CharacterKey ownerKey )
        {
            RemoveEntries( entry => entry.OwnerKey == ownerKey && !IsPlacedOnTile( entry.SkillID ) );
        }

        /// <summary>
        /// 全ての布石を取り除きます
        /// </summary>
        public void Clear()
        {
            RemoveEntries( entry => true );
        }

        /// <summary>
        /// 指定の布石が、術者の周囲ではなく指定のタイルに仕掛けるものであるかを取得します
        /// </summary>
        public static bool IsPlacedOnTile( ActiveSkillID skillID )
        {
            return TargetingMode.PART_OF_RANGE == ActiveSkillsData.data[( int ) skillID].TargetingMode;
        }

        /// <summary>
        /// 布石を使用した場合に効果が及ぶタイルを求めます
        /// </summary>
        /// <param name="skillID">使用するスキル</param>
        /// <param name="originTileIndex">術者の位置(タイルに付く布石の場合は、仕掛けるタイル)</param>
        public HashSet<int> CollectEffectTiles( ActiveSkillID skillID, int originTileIndex )
        {
            if( IsPlacedOnTile( skillID ) ) { return new HashSet<int> { originTileIndex }; }

            var tiles = CollectTilesInDistance( originTileIndex, ActiveSkillsData.data[( int ) skillID].RangeValue );
            tiles.Remove( originTileIndex );

            return tiles;
        }

        /// <summary>
        /// タイルに付く布石を仕掛けられるタイルを求めます。
        /// 通行可能で、キャラクター・着地の予約・他の罠がいずれも存在しないタイルが該当します
        /// </summary>
        public HashSet<int> CollectPlaceableTiles( Character owner, ActiveSkillID skillID )
        {
            var tiles    = CollectTilesInDistance( owner.BattleParams.TmpParam.CurrentTileIndex, ActiveSkillsData.data[( int ) skillID].RangeValue );
            var ownerKey = owner.GetCharacterKey();

            tiles.RemoveWhere( tileIndex =>
            {
                var tileData = _stageDataProvider.CurrentData.GetTileDynamicData( tileIndex );
                if( tileData.CharaKey.IsValid() || Methods.HasAnyFlag( tileData.Flag, TileBitFlag.RESERVED ) ) { return true; }

                // 自身が仕掛けている罠は置き換えられるため、妨げとしない
                return _entries.Exists( entry => IsPlacedOnTile( entry.SkillID ) && entry.OwnerKey != ownerKey && entry.TileIndices.Contains( tileIndex ) );
            } );

            return tiles;
        }

        /// <summary>
        /// 指定の勢力のキャラクターが歩いて進入出来ないタイル(敵対する防衛線が2つ以上重なるタイル)であるかを取得します
        /// </summary>
        public bool IsMoveBlocked( int tileIndex, CHARACTER_TAG moverTag )
        {
            return 2 <= CountOpponentHoldLines( tileIndex, moverTag, out _ );
        }

        /// <summary>
        /// 指定の勢力のキャラクターが、指定のタイルに歩いて進入する際に加算される移動コストを取得します
        /// </summary>
        public int GetExtraMoveCost( int tileIndex, CHARACTER_TAG moverTag )
        {
            CountOpponentHoldLines( tileIndex, moverTag, out int extraCost );

            return extraCost;
        }

        /// <summary>
        /// 指定のキャラクターを挑発しているキャラクターを取得します。
        /// 複数存在する場合は最も近いものを、距離も等しい場合は後から使用したものを優先します
        /// </summary>
        /// <returns>挑発しているキャラクター(存在しない場合はnull)</returns>
        public Character FindTaunter( Character target )
        {
            int tileIndex       = target.BattleParams.TmpParam.CurrentTileIndex;
            Character taunter   = null;
            int minDistance     = int.MaxValue;

            foreach( var entry in _entries )
            {
                if( ActiveSkillID.TAUNT != entry.SkillID || entry.Owner == null ) { continue; }
                if( !IsOpponent( entry, target.GetCharacterKey().CharacterTag ) || !entry.TileIndices.Contains( tileIndex ) ) { continue; }

                int distance = CalcDistance( entry.OriginTileIndex, tileIndex );
                if( distance <= minDistance )
                {
                    minDistance = distance;
                    taunter     = entry.Owner;
                }
            }

            return taunter;
        }

        /// <summary>
        /// 指定のキャラクターが現在のタイルで敵対する罠を踏んでいる場合、その罠を取り除いてダメージ量を返します
        /// </summary>
        /// <returns>罠を踏んだか否か</returns>
        public bool TryTriggerTrap( Character target, out int damage )
        {
            damage          = 0;
            int tileIndex   = target.BattleParams.TmpParam.CurrentTileIndex;
            var tag         = target.GetCharacterKey().CharacterTag;

            var trap = _entries.Find( entry => IsPlacedOnTile( entry.SkillID ) && IsOpponent( entry, tag ) && entry.TileIndices.Contains( tileIndex ) );
            if( trap == null ) { return false; }

            damage = ActiveSkillsData.data[( int ) trap.SkillID].GroundworkPower;
            RemoveEntries( entry => entry == trap );

            return true;
        }

        /// <summary>
        /// 指定のタイル群のうち、既に使用中の防衛線と重なり、敵対勢力が進入出来なくなるタイルを求めます
        /// (防衛線を使用する前の予告表示に用います)
        /// </summary>
        /// <param name="owner">これから防衛線を使用するキャラクター</param>
        /// <param name="tileIndices">これから使用する防衛線の範囲</param>
        public HashSet<int> CollectOverlappedHoldLineTiles( Character owner, IEnumerable<int> tileIndices )
        {
            var overlapped  = new HashSet<int>( tileIndices );
            var ownerKey    = owner.GetCharacterKey();
            overlapped.RemoveWhere( tileIndex => !_entries.Exists( entry =>
                ActiveSkillID.HOLD_LINE == entry.SkillID && entry.OwnerKey != ownerKey &&
                entry.OwnerKey.CharacterTag == ownerKey.CharacterTag && entry.TileIndices.Contains( tileIndex ) ) );

            return overlapped;
        }

        /// <summary>
        /// 使用中の防衛線が2つ以上重なり、敵対勢力が進入出来ないタイルを求めます
        /// </summary>
        public HashSet<int> CollectBlockedTiles()
        {
            var blocked = new HashSet<int>();
            for( int i = 0; i < _entries.Count; ++i )
            {
                if( ActiveSkillID.HOLD_LINE != _entries[i].SkillID ) { continue; }

                for( int j = i + 1; j < _entries.Count; ++j )
                {
                    if( ActiveSkillID.HOLD_LINE != _entries[j].SkillID || _entries[i].OwnerKey.CharacterTag != _entries[j].OwnerKey.CharacterTag ) { continue; }

                    foreach( int tileIndex in _entries[i].TileIndices )
                    {
                        if( _entries[j].TileIndices.Contains( tileIndex ) ) { blocked.Add( tileIndex ); }
                    }
                }
            }

            return blocked;
        }

        private void RemoveEntries( Predicate<Entry> match )
        {
            if( 0 < _entries.RemoveAll( match ) ) { OnChanged?.Invoke(); }
        }

        // MEMO : 移動範囲の計算でタイル毎に呼ばれるため、メモリの確保を伴う書き方は避けること
        private int CountOpponentHoldLines( int tileIndex, CHARACTER_TAG moverTag, out int maxExtraCost )
        {
            int count       = 0;
            maxExtraCost    = 0;

            for( int i = 0; i < _entries.Count; ++i )
            {
                var entry = _entries[i];
                if( ActiveSkillID.HOLD_LINE != entry.SkillID || !IsOpponent( entry, moverTag ) || !entry.TileIndices.Contains( tileIndex ) ) { continue; }

                ++count;
                maxExtraCost = Mathf.Max( maxExtraCost, ActiveSkillsData.data[( int ) entry.SkillID].GroundworkPower );
            }

            return count;
        }

        private static bool IsOpponent( Entry entry, CHARACTER_TAG tag )
        {
            return BattleLogicBase.IsOpponentFaction[( int ) entry.OwnerKey.CharacterTag]( tag );
        }

        /// <summary>
        /// 指定のタイルから一定の距離内にある、通行可能なタイルを求めます(高低差は考慮しません)
        /// </summary>
        private HashSet<int> CollectTilesInDistance( int centerTileIndex, int distance )
        {
            var tiles       = new HashSet<int>();
            var stageData   = _stageDataProvider.CurrentData;
            int tileNum     = stageData.GetTileTotalNum();

            for( int i = 0; i < tileNum; ++i )
            {
                if( distance < CalcDistance( centerTileIndex, i ) ) { continue; }
                if( Methods.HasAnyFlag( stageData.GetTileDynamicData( i ).Flag, TileBitFlag.CANNOT_MOVE ) ) { continue; }

                tiles.Add( i );
            }

            return tiles;
        }

        private int CalcDistance( int fromTileIndex, int toTileIndex )
        {
            int colNum = _stageDataProvider.CurrentData.TileColNum;

            return Mathf.Abs( fromTileIndex % colNum - toTileIndex % colNum ) + Mathf.Abs( fromTileIndex / colNum - toTileIndex / colNum );
        }
    }
}

using Frontier.Entities;
using System;
using System.Collections.Generic;
using UnityEngine;

namespace Frontier.Battle
{
    /// <summary>
    /// 戦闘中にキャラクターへ付与された状態異常を保持し、その有無を判定します。
    /// 状態異常は、付与した側の軍のターンが開始する度に効果時間が減り、0になると解除されます。
    /// 付与した側・付与された側のどちらかが撃破された場合も解除されます。
    /// 内容の変化はOnChangedで通知します(頭上のHPゲージのアイコン表示はStatusEffectIconPresenterが行います)。
    /// </summary>
    public class StatusEffectRegistry
    {
        /// <summary>
        /// 付与中の状態異常1件分のデータです
        /// </summary>
        public class Entry
        {
            public CharacterKey TargetKey;      // 付与されたキャラクターの識別キー
            public StatusEffect Effect;         // 状態異常の種類
            public Character Source;            // 付与したキャラクター(撃破され破棄されている場合がある)
            public CharacterKey SourceKey;      // 付与したキャラクターの識別キー
            public int RemainingTurns;          // 残りの効果時間(付与した側の軍のターンが開始する度に減る)
        }

        private readonly List<Entry> _entries = new List<Entry>();  // 付与した順

        /// <summary>
        /// 付与中の状態異常の一覧(付与した順)
        /// </summary>
        public IReadOnlyList<Entry> Entries => _entries;

        /// <summary>
        /// 付与中の状態異常の内容が変化した際に通知されます
        /// </summary>
        public event Action OnChanged;

        /// <summary>
        /// 状態異常を付与します。同じキャラクターに同じ種類の状態異常が付与されている場合は置き換えます(後から付与したものを優先)
        /// </summary>
        /// <param name="target">付与するキャラクター</param>
        /// <param name="effect">状態異常の種類</param>
        /// <param name="source">付与したキャラクター</param>
        /// <param name="turns">効果時間(付与した側の軍のターン数。1未満の場合は1)</param>
        public void Apply( Character target, StatusEffect effect, Character source, int turns )
        {
            var targetKey = target.GetCharacterKey();
            _entries.RemoveAll( entry => entry.TargetKey == targetKey && entry.Effect == effect );

            _entries.Add( new Entry
            {
                TargetKey       = targetKey,
                Effect          = effect,
                Source          = source,
                SourceKey       = source.GetCharacterKey(),
                RemainingTurns  = Mathf.Max( 1, turns ),
            } );

            OnChanged?.Invoke();
        }

        /// <summary>
        /// 指定の軍のターンが開始した際に、その軍が付与した状態異常の効果時間を進め、効果時間が終了したものを解除します
        /// </summary>
        public void AdvanceTurn( CHARACTER_TAG sourceTag )
        {
            foreach( var entry in _entries )
            {
                if( entry.SourceKey.CharacterTag == sourceTag ) { --entry.RemainingTurns; }
            }

            RemoveEntries( entry => entry.RemainingTurns <= 0 );
        }

        /// <summary>
        /// キャラクターが撃破された際に、そのキャラクターが付与した状態異常と、そのキャラクターに付与された状態異常を解除します
        /// </summary>
        public void RemoveByCharacterDeath( CharacterKey key )
        {
            RemoveEntries( entry => entry.SourceKey == key || entry.TargetKey == key );
        }

        /// <summary>
        /// 全ての状態異常を解除します
        /// </summary>
        public void Clear()
        {
            RemoveEntries( entry => true );
        }

        /// <summary>
        /// 指定のキャラクターに付与されている、指定の種類の状態異常を取得します
        /// </summary>
        /// <returns>付与されているか否か</returns>
        public bool TryGet( Character target, StatusEffect effect, out Entry result )
        {
            var targetKey = target.GetCharacterKey();
            result = _entries.Find( entry => entry.TargetKey == targetKey && entry.Effect == effect );
            return result != null;
        }

        /// <summary>
        /// 指定のキャラクターに付与されている状態異常の種類を、付与した順に集めます
        /// </summary>
        /// <param name="target">対象のキャラクター</param>
        /// <param name="results">状態異常の種類の格納先(末尾に追加します)</param>
        public void CollectEffects( Character target, List<StatusEffect> results )
        {
            var targetKey = target.GetCharacterKey();
            foreach( var entry in _entries )
            {
                if( entry.TargetKey == targetKey ) { results.Add( entry.Effect ); }
            }
        }

        /// <summary>
        /// 指定のキャラクターを挑発しているキャラクターを取得します
        /// </summary>
        /// <returns>挑発しているキャラクター(挑発されていない場合はnull)</returns>
        public Character FindTaunter( Character target )
        {
            return TryGet( target, StatusEffect.TAUNTED, out var entry ) ? entry.Source : null;
        }

        private void RemoveEntries( Predicate<Entry> match )
        {
            if( 0 < _entries.RemoveAll( match ) ) { OnChanged?.Invoke(); }
        }
    }
}

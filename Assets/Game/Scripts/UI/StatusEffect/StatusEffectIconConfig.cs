using Frontier.Entities;
using System;
using System.Collections.Generic;
using UnityEngine;

namespace Frontier.UI
{
    /// <summary>
    /// 状態異常のアイコンの設定です(デザイナーがInspector上で調整するためのアセット)。
    /// 頭上のHPゲージ・ステータス画面の状態異常の表示から、Resources.Load で読み込んで参照されます。
    /// アイコンが設定されていない状態異常は表示しません。
    /// </summary>
    [CreateAssetMenu( fileName = "StatusEffectIconConfig", menuName = "Frontier/UI/StatusEffectIconConfig" )]
    public class StatusEffectIconConfig : ScriptableObject
    {
        // Resources配下からの読み込みパス
        public const string RESOURCE_PATH = "Config/StatusEffectIconConfig";

        [Serializable]
        private struct Entry
        {
            public StatusEffect Effect;     // 状態異常の種類
            public Sprite Icon;             // 表示するアイコン
        }

        [Header( "状態異常ごとのアイコン" )]
        [SerializeField] private Entry[] _icons = Array.Empty<Entry>();

        [Header( "複数の状態異常が付与されている場合に、表示を切り替える間隔(秒)" )]
        [SerializeField] private float _switchInterval = 1.5f;

        private static StatusEffectIconConfig _instance = null;
        private static bool _isLoaded                   = false;

        /// <summary>
        /// 表示を切り替える間隔(秒)
        /// </summary>
        public float SwitchInterval => _switchInterval;

        /// <summary>
        /// 設定を読み込みます(初回のみResourcesから読み込み、以降は読み込み済みのものを返します)
        /// </summary>
        /// <returns>設定(見つからない場合はnull)</returns>
        public static StatusEffectIconConfig Load()
        {
            if( !_isLoaded )
            {
                _isLoaded = true;
                _instance = Resources.Load<StatusEffectIconConfig>( RESOURCE_PATH );
                if( _instance == null )
                {
                    Debug.LogError( $"[StatusEffectIconConfig] 状態異常のアイコンの設定が見つかりません: Resources/{RESOURCE_PATH}" );
                }
            }

            return _instance;
        }

        /// <summary>
        /// 指定の状態異常のアイコンを、指定の順に集めます(アイコンが設定されていない状態異常は除きます)
        /// </summary>
        /// <param name="effects">状態異常の一覧</param>
        /// <param name="results">アイコンの格納先(先頭から追加します)</param>
        public void CollectIcons( IEnumerable<StatusEffect> effects, List<Sprite> results )
        {
            foreach( var effect in effects )
            {
                var icon = GetIcon( effect );
                if( icon != null ) { results.Add( icon ); }
            }
        }

        private Sprite GetIcon( StatusEffect effect )
        {
            foreach( var entry in _icons )
            {
                if( entry.Effect == effect ) { return entry.Icon; }
            }

            return null;
        }
    }
}

using Frontier.Entities;
using System.Collections.Generic;
using UnityEngine;

namespace Frontier.UI
{
    /// <summary>
    /// 戦闘に参加している全キャラクターの頭上HPゲージ(CharacterHpGaugeUI)を、キャラクター単位で生成・管理します。
    /// テンプレートを複製して、キャラクターごとのHPゲージと状態異常アイコンを生成します。
    /// BattleUIのCharacterFollowLayer(パラメータ・コマンド等のHUDより奥)に配置してください。
    /// 状態異常アイコンを他のキャラクターのHPゲージよりも手前に描画するため、HPゲージと状態異常アイコンは
    /// それぞれ別の親(_gaugeLayer・_statusEffectIconLayer)へまとめて配置し、描画順はその親の並び順で決めます
    /// (状態異常アイコンの親を、HPゲージの親よりも後ろに並べてください)。
    /// </summary>
    public class CharacterHpGaugeGroupView : MonoBehaviour
    {
        [Header( "配置先" )]
        [Tooltip( "キャラクターごとのHPゲージを配置する親。状態異常アイコンの親と同じ位置・大きさにしてください" )]
        [SerializeField] private RectTransform _gaugeLayer;
        [Tooltip( "キャラクターごとの状態異常アイコンを配置する親。HPゲージの親よりも後ろ(手前に描画される側)に並べてください" )]
        [SerializeField] private RectTransform _statusEffectIconLayer;

        [Header( "テンプレート" )]
        [Tooltip( "キャラクターごとのHPゲージの複製元。HPゲージの親の子として配置し、非表示の状態で保持します" )]
        [SerializeField] private CharacterHpGaugeUI _template;
        [Tooltip( "キャラクターごとの状態異常アイコンの複製元。状態異常アイコンの親の子として、HPゲージのテンプレートの左隣に配置し、" +
                  "非表示の状態で保持します。テンプレート同士の位置関係が、そのまま各HPゲージに対するアイコンの位置となります" )]
        [SerializeField] private StatusEffectIconView _statusEffectIconTemplate;

        private PerCharacterUiPool<CharacterHpGaugeUI> _pool;
        private PerCharacterUiPool<StatusEffectIconView> _statusEffectIconPool;
        private Vector3 _statusEffectIconOffset;    // HPゲージのローカル座標系における状態異常アイコンの位置

        /// <summary>
        /// 初期化します
        /// </summary>
        /// <param name="btlUiRect">BattleUISystemのRectTransform(HPゲージの位置計算の基準)</param>
        /// <param name="uiCamera">BattleUISystemに用いるUI用カメラ</param>
        public void Setup( RectTransform btlUiRect, Camera uiCamera )
        {
            _template.Setup();
            _template.Init( btlUiRect, uiCamera );

            _statusEffectIconOffset = _template.transform.InverseTransformPoint( _statusEffectIconTemplate.transform.position );

            _pool                   = new PerCharacterUiPool<CharacterHpGaugeUI>( _template, _gaugeLayer, ui => ui.Init( btlUiRect, uiCamera ) );
            _statusEffectIconPool   = new PerCharacterUiPool<StatusEffectIconView>( _statusEffectIconTemplate, _statusEffectIconLayer, null );
        }

        /// <summary>
        /// 指定キャラクターのHPゲージを表示します。キャラクターが戦闘に参加している間、常時表示され続けます。
        /// </summary>
        public void Show( Character chara )
        {
            var gauge = _pool.GetOrCreate( chara );
            gauge.AttachStatusEffectIcon( _statusEffectIconPool.GetOrCreate( chara ), _statusEffectIconOffset );
            gauge.ShowFor( chara );
        }

        /// <summary>
        /// 指定キャラクターのHPゲージを破棄します。
        /// キャラクターが戦闘から離脱した場合(死亡・配置解除など)に呼び出してください。
        /// </summary>
        public void Remove( Character chara )
        {
            _pool.Remove( chara );
            _statusEffectIconPool.Remove( chara );
        }

        /// <summary>
        /// 現在表示中の全キャラクターのHPゲージをまとめて表示/非表示にします。
        /// 攻撃シーケンスなど、専用カメラ演出中に一時的に隠す用途を想定しています。
        /// </summary>
        public void SetAllActive( bool isActive )
        {
            foreach( var ui in _pool.Values )
            {
                ui.SetActive( isActive );
            }
        }

        /// <summary>
        /// 指定キャラクターのHPゲージに、予測ダメージ分の点滅表示を設定します。
        /// 攻撃対象選択中、対象キャラクターに対して呼び出してください。
        /// </summary>
        public void SetPredictedDamage( Character chara, int amount )
        {
            if( _pool.TryGet( chara, out var ui ) )
            {
                ui.SetPredictedDamage( amount );
            }
        }

        /// <summary>
        /// 表示中の全キャラクターのHPゲージから、予測ダメージ点滅表示を解除します。
        /// </summary>
        public void ClearAllPredictedDamage()
        {
            foreach( var ui in _pool.Values )
            {
                ui.ClearPredictedDamage();
            }
        }

        /// <summary>
        /// HPゲージを表示中のキャラクターを列挙します
        /// </summary>
        public IEnumerable<Character> GetDisplayedCharacters()
        {
            foreach( var ui in _pool.Values )
            {
                if( ui.TargetCharacter != null ) { yield return ui.TargetCharacter; }
            }
        }

        /// <summary>
        /// 指定キャラクターのHPゲージに、状態異常のアイコンを設定します。空の場合は表示しません
        /// </summary>
        public void SetStatusEffectIcons( Character chara, IReadOnlyList<Sprite> icons, float switchInterval )
        {
            if( _pool.TryGet( chara, out var ui ) )
            {
                ui.SetStatusEffectIcons( icons, switchInterval );
            }
        }

        /// <summary>
        /// 指定キャラクターのHPゲージに、味方が予約したスキル攻撃のうち、そのキャラクターを攻撃対象としている件数を設定します
        /// </summary>
        public void SetReservationTargetCount( Character chara, int count )
        {
            if( _pool.TryGet( chara, out var ui ) )
            {
                ui.SetReservationTargetCount( count );
            }
        }

        /// <summary>
        /// 暫定移動中のキャラクター頭上に表示するアイコンを、指定キャラクターに限り一時的に非表示にします。
        /// 他のキャラクターのアイコンは表示されたままとなります。nullを渡すと、非表示の指定を解除します。
        /// </summary>
        public void SuppressProvisionalMoveIcon( Character character )
        {
            foreach( var pair in _pool.Pairs )
            {
                bool isSuppressed = ( null != character ) && ( pair.Key == character.GetInstanceID() );
                pair.Value.SetProvisionalMoveIconVisible( !isSuppressed );
            }
        }

        /// <summary>
        /// 生成したすべてのHPゲージを破棄します。
        /// </summary>
        public void Cleanup()
        {
            _pool.Clear();
            _statusEffectIconPool.Clear();
        }
    }
}

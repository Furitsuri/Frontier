using Frontier.Entities;
using System.Collections.Generic;
using UnityEngine;

namespace Frontier.UI
{
    /// <summary>
    /// 連携攻撃のダメージ表記を生成・管理します。
    /// 連携攻撃では複数の攻撃が同じキャラクターへ立て続けに当たるため、通常のダメージ表記(DamageValueGroupView。キャラクターごとに1つ)とは別に、
    /// 1回の命中ごとに表記を生成し、同じキャラクター上で表示中の表記と重ならない位置(_hitOffsets)へずらして表示します。
    /// また、連携攻撃の終了時には、キャラクターごとの合計ダメージを別の色で表示します。
    /// BattleUIのEffectLayer(パラメータ・コマンド等のHUDより手前)に配置してください。
    /// </summary>
    public class CooperativeDamageValueGroupView : MonoBehaviour
    {
        /// <summary>
        /// 生成した表記と、その表示先・表示位置の組
        /// </summary>
        private class Entry
        {
            public DamageUI     Ui;
            public Character    Chara;
            public int          Slot;       // 命中の表記の場合は表示位置(_hitOffsetsの添字)。合計の表記は-1
            public bool         IsActive => Ui != null && Ui.gameObject.activeSelf;
        }

        [Header( "命中ごとの表記" )]
        [Tooltip( "命中ごとのダメージ表記の複製元。自身の子として配置し、非表示の状態で保持します" )]
        [SerializeField] private DamageUI _hitTemplate;
        [Tooltip( "命中ごとのダメージ表記を、キャラクターの位置からずらす量(UI上の座標。追従UIの伸縮に合わせて拡縮されます)。" +
                  "同じキャラクター上で表示中の表記が使っていない位置のうち、先頭のものへ表示します。全て使用中の場合は先頭から順に再び使います" )]
        [SerializeField] private Vector2[] _hitOffsets =
        {
            new Vector2(    0f,   0f ),
            new Vector2( -100f,  45f ),
            new Vector2(  100f,  30f ),
            new Vector2(  -55f, 110f ),
            new Vector2(   60f, -45f ),
            new Vector2(   45f, 125f ),
        };

        [Header( "合計の表記" )]
        [Tooltip( "連携攻撃の終了時に表示する合計ダメージの表記の複製元。自身の子として配置し、非表示の状態で保持します。" +
                  "数値(DamageUI.damageText)のみをコードで設定します。「Total」等の文言は、見本の子のテキスト(Label)に直接記入してください" )]
        [SerializeField] private DamageUI _totalTemplate;
        [Tooltip( "合計の数値の文字色(文言の色は、見本の子のテキスト(Label)で設定します)" )]
        [SerializeField] private Color _totalColor = new Color( 0.55f, 0.8f, 1f );
        [Tooltip( "合計の表記を、キャラクターの位置からずらす量(UI上の座標)" )]
        [SerializeField] private Vector2 _totalOffset = new Vector2( 0f, 40f );
        [Tooltip( "合計の表記を表示しておく秒数" )]
        [SerializeField] private float _totalDuration = 1.6f;

        private CharacterFollowUiPlacer _placer;
        private readonly List<Entry> _entries = new List<Entry>();

        /// <summary>
        /// 初期化します
        /// </summary>
        /// <param name="placer">戦闘UI上での位置・大きさを求めるクラス</param>
        public void Setup( CharacterFollowUiPlacer placer )
        {
            _placer = placer;

            foreach( var template in new[] { _hitTemplate, _totalTemplate } )
            {
                if( template == null ) { continue; }

                template.Setup();
                template.Init( placer );
                template.gameObject.SetActive( false );
            }
        }

        /// <summary>
        /// 連携攻撃の1回分の命中のダメージ表記を、同じキャラクター上で表示中の表記と重ならない位置へ表示します。
        /// </summary>
        /// <param name="chara">表示対象のキャラクター</param>
        /// <param name="text">表示する文言</param>
        /// <param name="color">文言の色</param>
        /// <param name="duration">自動非表示までの秒数。負の値で無効</param>
        public void ShowHit( Character chara, string text, Color color, float duration )
        {
            if( _hitTemplate == null ) { return; }

            int slot    = FindFreeSlot( chara );
            var entry   = Acquire( _hitTemplate, chara, slot );
            Show( entry, text, color, duration, ( 0 < _hitOffsets.Length ) ? _hitOffsets[slot] : Vector2.zero );
        }

        /// <summary>
        /// 連携攻撃の合計ダメージを表示します。表示中の命中ごとの表記は、合計が目立つよう消します
        /// </summary>
        /// <param name="chara">表示対象のキャラクター</param>
        /// <param name="totalHpChange">連携攻撃で受けたHPの変動量の合計(負の値でダメージ)</param>
        public void ShowTotal( Character chara, int totalHpChange )
        {
            if( _totalTemplate == null ) { return; }

            Hide( chara );

            var entry = Acquire( _totalTemplate, chara, -1 );
            Show( entry, Mathf.Abs( totalHpChange ).ToString(), _totalColor, _totalDuration, _totalOffset );
        }

        /// <summary>
        /// 合計の表記を表示中かを返します
        /// </summary>
        public bool IsShowingTotal()
        {
            foreach( var entry in _entries )
            {
                if( entry.Slot < 0 && entry.IsActive ) { return true; }
            }
            return false;
        }

        /// <summary>
        /// 指定キャラクター上の表記を全て非表示にします
        /// </summary>
        public void Hide( Character chara )
        {
            foreach( var entry in _entries )
            {
                if( entry.Chara == chara && entry.IsActive ) { entry.Ui.Hide(); }
            }
        }

        /// <summary>
        /// 生成したすべての表記を破棄します。
        /// バトル終了などのタイミングで明示的に破棄したい場合に呼び出してください。
        /// </summary>
        public void Cleanup()
        {
            foreach( var entry in _entries )
            {
                if( entry.Ui != null ) { Destroy( entry.Ui.gameObject ); }
            }
            _entries.Clear();
        }

        /// <summary>
        /// 同じキャラクター上で表示中の命中の表記が使っていない位置のうち、先頭のものを返します。
        /// 全て使用中の場合は、表示中の表記の数を位置の数で割った余りの位置を返します(先頭から順に再び使う)
        /// </summary>
        private int FindFreeSlot( Character chara )
        {
            if( _hitOffsets.Length == 0 ) { return 0; }

            var used    = new bool[_hitOffsets.Length];
            int count   = 0;
            foreach( var entry in _entries )
            {
                if( entry.Chara != chara || !entry.IsActive || entry.Slot < 0 ) { continue; }

                used[entry.Slot % used.Length] = true;
                ++count;
            }

            for( int i = 0; i < used.Length; ++i )
            {
                if( !used[i] ) { return i; }
            }
            return count % used.Length;
        }

        /// <summary>
        /// 非表示になっている同じ種類(複製元)の表記を再利用し、無ければ複製して返します
        /// </summary>
        private Entry Acquire( DamageUI template, Character chara, int slot )
        {
            bool isTotal = ( slot < 0 );

            Entry target = null;
            foreach( var entry in _entries )
            {
                if( entry.Ui != null && !entry.IsActive && ( entry.Slot < 0 ) == isTotal ) { target = entry; break; }
            }

            if( target == null )
            {
                var ui = Instantiate( template, transform );
                ui.Init( _placer );
                target = new Entry { Ui = ui };
                _entries.Add( target );
            }

            target.Chara    = chara;
            target.Slot     = slot;
            return target;
        }

        private void Show( Entry entry, string text, Color color, float duration, Vector2 offset )
        {
            var ui = entry.Ui;
            ui.CharacterTransform   = entry.Chara.transform;
            ui.ScreenOffset         = offset;
            ui.damageText.text      = text;
            // 頂点カラーではなくマテリアルのFaceColorで色を指定する理由は、DamageValueGroupView.Showを参照
            ui.damageText.faceColor = color;
            // 後から表示したものほど手前に描画する
            ui.transform.SetAsLastSibling();
            ui.ShowWith( duration );
        }
    }
}

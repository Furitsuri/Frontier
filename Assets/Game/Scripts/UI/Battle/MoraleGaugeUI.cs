using Frontier.Entities;
using System;
using TMPro;
using UnityEngine;
using UnityEngine.Serialization;
using UnityEngine.UI;

namespace Frontier.UI
{
    /// <summary>
    /// 戦闘画面上部に常時表示する、味方(ALLY)と敵(ENEMY)の士気ゲージです。
    /// 味方のゲージは中央から左へ、敵のゲージは中央から右へ、それぞれ独立して伸びます
    /// (一方が高いともう一方が低くなる関係ではなく、両方が高い・低い状態もあり得ます)。
    /// 中央には動かない枠を置き、左半分に味方、右半分に敵の士気レベルをローマ数字の画像で表示します。
    /// 枠の周囲には、陣営ごとの士気レベルに応じた激しさのエフェクトを常に表示します(レベル0でも弱く表示します)。
    /// 第三勢力(OTHER)の表示はありません。
    /// 士気の値自体は持たず、指示された割合・レベルの表示のみを担います。見た目と伸びる方向はプレハブ側で設定します。
    /// </summary>
    public class MoraleGaugeUI : UiMonoBehaviour
    {
        /// <summary>
        /// 1つの陣営の士気を表示する部品です
        /// </summary>
        [Serializable]
        private class SideView
        {
            [Tooltip( "士気ゲージ。Fill Amountは戦闘開始時に士気の初期値で上書きされます" )]
            public Image Fill;
            [Tooltip( "士気が変動した際に、変動分を示すゲージ。Fillの背後に置きます" )]
            public Image ChangeFill;
            [Tooltip( "士気が変動した際に表示する変動量。表示の動きは同じGameObjectのAnimationのクリップで設定し、クリップが終わると非表示になります" )]
            public TextMeshProUGUI ChangeText;
            [Tooltip( "スキルの使用前に、士気の予測変動量を表示する文字。変動分を示すゲージ(ChangeFill)の点滅と合わせて表示されます" )]
            public TextMeshProUGUI PredictionText;
            [Tooltip( "士気レベルが上がる位置を示す目盛り。先頭からレベル2、3の順に設定します(レベル1と最大のレベルはゲージの両端のため不要です)。" +
                      "Fillの子とし、位置は戦闘開始時に士気レベルの閾値に合わせられます" )]
            public RectTransform[] LevelTicks;
            [Tooltip( "士気レベルのローマ数字。画像は士気レベルに応じて差し替えられます" )]
            public Image LevelNumeral;
            [Tooltip( "枠のうち、この陣営の側の半分に重ねる画像。画像は士気レベルに応じて差し替えられます" )]
            public Image LevelFrameOverlay;
            [Tooltip( "枠の周囲のエフェクト。色はこのImageのColorで、激しさは士気レベルごとのマテリアルで設定します" )]
            public Image LevelEffect;
            [Tooltip( "士気レベルによって生じている効果の一覧" )]
            public MoraleEffectListUI EffectList;

            // 士気が最大でない間の、ゲージの色(プレハブで設定されている色)
            [NonSerialized] public Color FillColor;
            [NonSerialized] public Color ChangeFillColor;

            // 士気の変動の表示の状態。1度の攻撃で両陣営の士気が変動する場合があるため、陣営ごとに持つ
            [NonSerialized] public bool IsChanging;
            [NonSerialized] public Animation ChangeAnimation;   // 変動量の表示の動き
            [NonSerialized] public float ChangeFrom;
            [NonSerialized] public float ChangeTo;
            [NonSerialized] public float ChangeElapsed;

            // 士気の予測変動量の表示の状態。1度の行動で両陣営の士気が変動する場合があるため、陣営ごとに持つ
            [NonSerialized] public bool IsPredicting;
            [NonSerialized] public float PredictionBaseRatio;   // 予測の表示を解除した際に戻す、現在の割合
        }

        /// <summary>
        /// 1つの士気レベルの見た目です(両陣営共通)
        /// </summary>
        [Serializable]
        private class LevelAppearance
        {
            [Tooltip( "ローマ数字の画像。未設定の場合は何も表示しません(レベル0用)" )]
            public Sprite Numeral;
            [Tooltip( "枠の周囲のエフェクトのマテリアル" )]
            public Material Effect;
            [Tooltip( "枠に重ねる画像(左半分用。右半分には左右反転して使用します)。未設定の場合は枠をそのまま表示します" )]
            public Sprite FrameOverlay;
        }

        [FormerlySerializedAs( "_player" )]
        [SerializeField] private SideView _ally;
        [SerializeField] private SideView _enemy;
        [Tooltip( "士気レベルごとの見た目。先頭からレベル0、1、2、3、4の順に設定します" )]
        [SerializeField] private LevelAppearance[] _levels;

        [SerializeField, Tooltip( "士気が最大の場合のゲージの色(両陣営共通)。変動や予測で最大に達する場合の変動分にも使用します" )]
        private Color _maxColor = new Color( 1f, 0.78f, 0.1f );

        [SerializeField, Tooltip( "士気レベルの効果のうち、増減ではない値(連携の人数)の文字色" )] private Color _neutralEffectColor = Color.white;

        [Header( "士気が変動した際の表示" )]
        [SerializeField, Tooltip( "上昇した場合の変動量の文字色。能力が上がる効果の文字色にも使用します" )] private Color _increaseColor = Color.green;
        [SerializeField, Tooltip( "下降した場合の変動量の文字色。能力が下がる効果の文字色にも使用します" )] private Color _decreaseColor = Color.red;
        [SerializeField, Tooltip( "変動分を示してから、ゲージが伸び縮みし始めるまでの秒数" )] private float _changeDelay = 0.4f;
        [SerializeField, Tooltip( "ゲージが伸び縮みする秒数" )] private float _changeDuration = 0.6f;

        /// <summary>
        /// いずれかの陣営の、士気の変動の表示中であるか
        /// </summary>
        public bool IsPlayingChange => _ally.IsChanging || _enemy.IsChanging;

        /// <summary>
        /// UiMonoBehaviour.Setup()の既定実装はgameObjectを非表示にするため、
        /// 常時表示とするこのUIではSetup完了時点で表示状態へ戻します。
        /// </summary>
        public override void Setup()
        {
            base.Setup();

            CacheGaugeColors( _ally );
            CacheGaugeColors( _enemy );

            gameObject.SetActive( true );
        }

        private static void CacheGaugeColors( SideView side )
        {
            side.FillColor          = side.Fill.color;
            side.ChangeFillColor    = side.ChangeFill.color;
        }

        /// <summary>
        /// 指定した陣営の士気ゲージの割合を設定します
        /// </summary>
        /// <param name="tag">陣営(ALLYまたはENEMY)</param>
        /// <param name="ratio">最大値に対する割合(0で空、1で最大)</param>
        public void SetRatio( CHARACTER_TAG tag, float ratio )
        {
            var side = GetSide( tag );
            ClearPrediction( side );

            // 変動後の割合に向けて表示中であれば、そのまま続ける(もう一方の陣営の変動時にも呼ばれるため)
            if( side.IsChanging && Mathf.Approximately( side.ChangeTo, ratio ) ) { return; }
            FinishChange( side );

            ApplyGauge( side, ratio, ratio, IsMaxRatio( ratio ), IsMaxRatio( ratio ) );
        }

        /// <summary>
        /// 指定した陣営の士気の変動を表示します。変動量の数値を出しつつ、変動分を別の色で示してからゲージを伸び縮みさせます。
        /// 両陣営の変動は同時に表示出来ます。同じ陣営の変動を表示中の場合は、終わらせて新しい変動に切り替えます
        /// </summary>
        /// <param name="tag">陣営(ALLYまたはENEMY)</param>
        /// <param name="from">変動前の割合</param>
        /// <param name="to">変動後の割合</param>
        /// <param name="text">変動量の表記</param>
        /// <param name="isIncrease">上昇したか</param>
        public void PlayChange( CHARACTER_TAG tag, float from, float to, string text, bool isIncrease )
        {
            var side = GetSide( tag );
            FinishChange( side );
            ClearPrediction();

            side.IsChanging     = true;
            side.ChangeFrom     = from;
            side.ChangeTo       = to;
            side.ChangeElapsed  = 0f;

            var changeText      = side.ChangeText;
            changeText.text     = text;
            changeText.color    = isIncrease ? _increaseColor : _decreaseColor;
            changeText.gameObject.SetActive( true );

            side.ChangeAnimation = changeText.GetComponent<Animation>();
            side.ChangeAnimation.Stop();
            side.ChangeAnimation.Play();

            ApplyChange( side, 0f );
        }

        /// <summary>
        /// 指定した陣営の士気の予測変動量を表示します。両陣営の予測は同時に表示出来ます。ClearPredictionを呼ぶまで、数値を出しつつ変動分のゲージを点滅させ続けます
        /// (HPゲージの予測ダメージと同じく、手前のゲージは少ない方の割合で静止させ、変動分のみを点滅させます)。
        /// 色は変動後の状態に合わせるため、最大に達する場合はゲージ全体を最大の場合の色にし、最大から下がる場合は通常の色に戻します
        /// </summary>
        /// <param name="tag">陣営(ALLYまたはENEMY)</param>
        /// <param name="from">現在の割合</param>
        /// <param name="to">変動後の割合</param>
        /// <param name="text">変動量の表記</param>
        /// <param name="isIncrease">上昇するか</param>
        public void ShowPrediction( CHARACTER_TAG tag, float from, float to, string text, bool isIncrease )
        {
            var side = GetSide( tag );
            FinishAllChanges();
            ClearPrediction( side );

            side.IsPredicting           = true;
            side.PredictionBaseRatio    = from;

            ApplyGauge( side, Mathf.Min( from, to ), Mathf.Max( from, to ), IsMaxRatio( to ), IsMaxRatio( to ) );

            side.PredictionText.text    = text;
            side.PredictionText.color   = isIncrease ? _increaseColor : _decreaseColor;
            side.PredictionText.gameObject.SetActive( true );

            UpdatePredictionBlink( side );
        }

        /// <summary>
        /// 両陣営の予測変動量の表示を解除し、ゲージを現在の割合に戻します(表示中でない場合は何もしません)
        /// </summary>
        public void ClearPrediction()
        {
            ClearPrediction( _ally );
            ClearPrediction( _enemy );
        }

        private void ClearPrediction( SideView side )
        {
            if( !side.IsPredicting ) { return; }

            bool isMax = IsMaxRatio( side.PredictionBaseRatio );
            ApplyGauge( side, side.PredictionBaseRatio, side.PredictionBaseRatio, isMax, isMax );
            side.ChangeFill.canvasRenderer.SetAlpha( 1f );
            side.PredictionText.gameObject.SetActive( false );
            side.IsPredicting = false;
        }

        private static void UpdatePredictionBlink( SideView side )
        {
            if( !side.IsPredicting ) { return; }

            side.ChangeFill.canvasRenderer.SetAlpha( Mathf.PingPong( Time.time * Constants.GAUGE_PREDICTION_BLINK_SPEED, 1f ) );
        }

        private void Update()
        {
            UpdatePredictionBlink( _ally );
            UpdatePredictionBlink( _enemy );

            UpdateChange( _ally );
            UpdateChange( _enemy );
        }

        private void UpdateChange( SideView side )
        {
            if( !side.IsChanging ) { return; }

            side.ChangeElapsed += DeltaTimeProvider.DeltaTime;
            float t = Mathf.Clamp01( ( side.ChangeElapsed - _changeDelay ) / _changeDuration );
            ApplyChange( side, Mathf.SmoothStep( 0f, 1f, t ) );

            if( 1f <= t && !side.ChangeAnimation.isPlaying ) { FinishChange( side ); }
        }

        /// <summary>
        /// 変動の表示の進み具合をゲージに反映します。
        /// 手前のゲージは少ない方、背後の変動分のゲージは多い方の割合とし、上昇時は手前を伸ばし、下降時は背後を縮めます
        /// </summary>
        private void ApplyChange( SideView side, float t )
        {
            float current = Mathf.Lerp( side.ChangeFrom, side.ChangeTo, t );
            float fill    = Mathf.Min( current, side.ChangeTo );
            ApplyGauge( side, fill, Mathf.Max( current, side.ChangeTo ), IsMaxRatio( fill ), IsMaxRatio( side.ChangeTo ) );
        }

        /// <summary>
        /// 指定した陣営のゲージの割合と色を設定します
        /// </summary>
        /// <param name="fillRatio">手前のゲージの割合</param>
        /// <param name="changeRatio">背後の変動分のゲージの割合</param>
        /// <param name="isFillMax">手前のゲージを、士気が最大の場合の色にするか</param>
        /// <param name="isChangeMax">変動分のゲージを、士気が最大の場合の色にするか</param>
        private void ApplyGauge( SideView side, float fillRatio, float changeRatio, bool isFillMax, bool isChangeMax )
        {
            side.Fill.fillAmount        = fillRatio;
            side.Fill.color             = isFillMax ? _maxColor : side.FillColor;
            side.ChangeFill.fillAmount  = changeRatio;
            side.ChangeFill.color       = isChangeMax ? _maxColor : side.ChangeFillColor;
        }

        /// <summary>
        /// 士気が最大となる割合かを判定します(割合の加減算による誤差を許容します)
        /// </summary>
        private static bool IsMaxRatio( float ratio ) => 1f <= ratio || Mathf.Approximately( ratio, 1f );

        private void FinishAllChanges()
        {
            FinishChange( _ally );
            FinishChange( _enemy );
        }

        private void FinishChange( SideView side )
        {
            if( !side.IsChanging ) { return; }

            ApplyChange( side, 1f );
            side.ChangeText.gameObject.SetActive( false );
            side.IsChanging = false;
        }

        /// <summary>
        /// 指定した士気レベルの目盛りの位置を、両陣営とも設定します
        /// </summary>
        /// <param name="level">士気レベル(2～MORALE_LEVEL_MAX - 1)</param>
        /// <param name="ratio">ゲージの最大値に対する割合(0で中央側の端、1で外側の端)</param>
        public void SetLevelTickRatio( int level, float ratio )
        {
            SetTickRatio( _ally.LevelTicks[level - 2], ratio );
            SetTickRatio( _enemy.LevelTicks[level - 2], ratio );
        }

        /// <summary>
        /// 指定した陣営の士気レベルの表示(ローマ数字とエフェクト)を設定します
        /// </summary>
        /// <param name="tag">陣営(ALLYまたはENEMY)</param>
        /// <param name="level">士気レベル(0～MORALE_LEVEL_MAX)</param>
        public void SetLevel( CHARACTER_TAG tag, int level )
        {
            var side        = GetSide( tag );
            var appearance  = _levels[level];

            side.LevelNumeral.sprite    = appearance.Numeral;
            side.LevelNumeral.enabled   = appearance.Numeral != null;
            side.LevelEffect.material   = appearance.Effect;

            side.LevelFrameOverlay.sprite   = appearance.FrameOverlay;
            side.LevelFrameOverlay.enabled  = appearance.FrameOverlay != null;
        }

        /// <summary>
        /// 指定した陣営の、士気レベルによる能力の増減の表示を設定します
        /// </summary>
        /// <param name="tag">陣営(ALLYまたはENEMY)</param>
        /// <param name="type">効果の種類</param>
        /// <param name="text">効果の値の表記</param>
        /// <param name="change">変化量。正の値で上昇、負の値で下降の文字色とし、0の場合は表示しません</param>
        public void SetEffect( CHARACTER_TAG tag, MoraleEffectRowType type, string text, float change )
        {
            var list = GetSide( tag ).EffectList;
            if( Mathf.Approximately( change, 0f ) )
            {
                list.Hide( type );
                return;
            }

            list.Show( type, text, 0f < change ? _increaseColor : _decreaseColor );
        }

        /// <summary>
        /// 指定した陣営の、1回の連携に参加出来る人数を表示します
        /// </summary>
        public void SetCooperativeLimit( CHARACTER_TAG tag, int maxParticipants )
        {
            GetSide( tag ).EffectList.Show( MoraleEffectRowType.COOPERATIVE, maxParticipants.ToString(), _neutralEffectColor );
        }

        /// <summary>
        /// ステージクリア時など、この表示を明示的に隠したい場面で呼び出します。
        /// </summary>
        public void Hide()
        {
            // 非表示の間は更新されず、表示の終了を待つ処理が止まってしまうため、ここで終わらせる
            FinishAllChanges();
            ClearPrediction();
            gameObject.SetActive( false );
        }

        private static void SetTickRatio( RectTransform tick, float ratio )
        {
            // ゲージは右端が最小(敵側は親ごと左右反転)のため、右端からの割合とする
            tick.anchorMin = new Vector2( 1f - ratio, tick.anchorMin.y );
            tick.anchorMax = new Vector2( 1f - ratio, tick.anchorMax.y );
        }

        private SideView GetSide( CHARACTER_TAG tag )
        {
            switch( tag )
            {
                case CHARACTER_TAG.ALLY:    return _ally;
                case CHARACTER_TAG.ENEMY:   return _enemy;
                default:                    throw new ArgumentOutOfRangeException( nameof( tag ), tag, "士気の表示が無い陣営です" );
            }
        }
    }
}

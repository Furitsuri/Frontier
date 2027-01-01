using TMPro;
using UnityEngine;

namespace Frontier.Battle
{
    /// <summary>
    /// 倒れたキャラクターのタイルに落ちるアニマの表示物です。光の球と、その上部に獲得量の数字を表示します。
    /// 見た目(形状・色・大きさ・数字の書体と位置)と上下の動きは、プレハブ側(子オブジェクトとAnimator)で設定してください。
    /// </summary>
    public class AnimaDropView : MonoBehaviour
    {
        [Tooltip( "獲得量の数字" )]
        [SerializeField] private TextMeshPro _amountText;
        [Tooltip( "光の球の本体" )]
        [SerializeField] private Transform _body;
        [Tooltip( "タイルに映る光(タイルから離れている間は非表示にする)" )]
        [SerializeField] private GameObject _floorGlow;

        [Header( "拾われた際の動き" )]
        [Tooltip( "キャラクターの頭上へ移動した際の、足元からの高さ。頭上のHPゲージに重ならない高さにしてください" )]
        [SerializeField] private float _liftHeight = 1.9f;
        [Tooltip( "頭上へ移動する時間(秒)" )]
        [SerializeField] private float _liftDuration = 0.45f;
        [Tooltip( "キャラクターに吸収される時間(秒)" )]
        [SerializeField] private float _absorbDuration = 0.35f;
        [Tooltip( "吸収され終えた時点の大きさ(倍率)" )]
        [SerializeField] private float _absorbedScale = 0.1f;

        private Vector3 _moveStartPosition;
        private Vector3 _moveEndPosition;
        private float _moveEndScale;
        private float _moveDuration;
        private float _moveElapsed;

        /// <summary>移動(頭上への移動・吸収)の途中か</summary>
        public bool IsMoving { get; private set; } = false;

        /// <summary>光の球のワールド座標</summary>
        public Vector3 BodyPosition => _body.position;

        /// <summary>
        /// 指定の位置に、獲得量を添えて表示します
        /// </summary>
        /// <param name="standPosition">タイル上の、キャラクターの立ち位置(TileStaticData.CharaStandPos)</param>
        /// <param name="amount">獲得量</param>
        public void Show( in Vector3 standPosition, int amount )
        {
            IsMoving                = false;
            transform.position      = standPosition;
            transform.localScale    = Vector3.one;
            _amountText.text        = amount.ToString();
            SetActiveOnTileParts( true );
            gameObject.SetActive( true );
        }

        /// <summary>
        /// 指定の位置に立つキャラクターの頭上へ移動します。獲得量の数字は非表示にします
        /// </summary>
        /// <param name="characterPosition">キャラクターの足元の位置</param>
        public void LiftAbove( in Vector3 characterPosition )
        {
            StartMove( characterPosition + Vector3.up * _liftHeight, 1f, _liftDuration );
        }

        /// <summary>
        /// 指定の位置へ、小さくなりながら吸い込まれます
        /// </summary>
        public void AbsorbInto( in Vector3 position )
        {
            StartMove( position, _absorbedScale, _absorbDuration );
        }

        private void StartMove( in Vector3 endPosition, float endScale, float duration )
        {
            SetActiveOnTileParts( false );

            _moveStartPosition  = transform.position;
            _moveEndPosition    = endPosition;
            _moveEndScale       = endScale;
            _moveDuration       = duration;
            _moveElapsed        = 0f;
            IsMoving            = true;
        }

        private void Update()
        {
            if( !IsMoving ) { return; }

            _moveElapsed += DeltaTimeProvider.DeltaTime;
            float rate = ( 0f < _moveDuration ) ? Mathf.Clamp01( _moveElapsed / _moveDuration ) : 1f;
            float eased = Mathf.SmoothStep( 0f, 1f, rate );

            transform.position      = Vector3.Lerp( _moveStartPosition, _moveEndPosition, eased );
            transform.localScale    = Vector3.one * Mathf.Lerp( 1f, _moveEndScale, eased );

            IsMoving = ( rate < 1f );
        }

        /// <summary>
        /// タイルに落ちている間のみ表示するもの(獲得量の数字、タイルに映る光)の表示を切り替えます
        /// </summary>
        private void SetActiveOnTileParts( bool isActive )
        {
            _amountText.gameObject.SetActive( isActive );
            _floorGlow.SetActive( isActive );
        }

        /// <summary>
        /// 非表示にします
        /// </summary>
        public void Hide()
        {
            gameObject.SetActive( false );
        }
    }
}

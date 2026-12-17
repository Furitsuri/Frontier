using Frontier.Option;
using Frontier.StateMachine;
using UnityEngine;
using Zenject;
using static Constants;

namespace Frontier.UI
{
    /// <summary>
    /// キャラクターを追従するUI(HPゲージ・ダメージ数値・連携の渦巻き)の大きさを、カメラのズームに合わせて決めるPresenterです。
    /// 伸縮させるか否かはオプション(OptionHandler.IsFollowUiZoomScalingEnabled)で決まり、無効な場合は常に等倍とします。
    /// 伸縮は全キャラクター共通の倍率で行い(画面奥のキャラクターのUIだけが小さくなることはありません)、
    /// カメラが寄った分だけ大きく、引いた分だけ小さくします。
    /// オプション画面での切り替えを反映するため、BattleRoutinePresenter経由で毎フレームUpdate()が呼ばれます。
    /// </summary>
    public class FollowUiScalePresenter : PhasePresenterBase
    {
        [Inject] private OptionHandler _optionHdlr = null;

        private float _cameraZoomScale = 1f;   // カメラのズーム操作による距離倍率(初期距離を1とする)

        /// <summary>
        /// カメラのズーム操作による距離倍率を設定します
        /// </summary>
        public void SetCameraZoomScale( float zoomScale )
        {
            _cameraZoomScale = zoomScale;
        }

        public void Update()
        {
            _uiSystem.BattleUi.SetFollowUiScale( CalcFollowUiScale() );
        }

        /// <summary>
        /// 追従するUIの大きさの倍率を求めます。画面上の大きさはカメラとの距離に反比例するため、距離倍率の逆数とします
        /// </summary>
        private float CalcFollowUiScale()
        {
            if( !_optionHdlr.IsFollowUiZoomScalingEnabled || _cameraZoomScale <= 0f ) { return 1f; }

            return Mathf.Clamp( 1f / _cameraZoomScale, FOLLOW_UI_ZOOM_SCALE_MIN, FOLLOW_UI_ZOOM_SCALE_MAX );
        }
    }
}

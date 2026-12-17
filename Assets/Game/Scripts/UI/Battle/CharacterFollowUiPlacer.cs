using UnityEngine;

namespace Frontier.UI
{
    /// <summary>
    /// 戦闘UI(BattleUISystem)上で、3D空間のキャラクター等を追従して表示するUI(HPゲージ・ダメージ数値など)の
    /// 位置と大きさを求めます。メインカメラに映る位置を、戦闘UIのCanvas内の座標へ換算します。
    /// 大きさの倍率(FollowScale)はカメラのズームに合わせた伸縮に用い、値の判断はFollowUiScalePresenterが行います。
    /// </summary>
    public sealed class CharacterFollowUiPlacer
    {
        private readonly RectTransform _btlUiRectTransform;
        private readonly Camera _btlUiCamera;

        /// <summary>追従するUIに掛ける大きさの倍率(等倍=1)</summary>
        public float FollowScale { get; set; } = 1f;

        /// <param name="btlUiRect">BattleUISystemのRectTransform(位置計算の基準)</param>
        /// <param name="uiCamera">BattleUISystemに用いるUI用カメラ</param>
        public CharacterFollowUiPlacer( RectTransform btlUiRect, Camera uiCamera )
        {
            _btlUiRectTransform = btlUiRect;
            _btlUiCamera        = uiCamera;
        }

        /// <summary>BattleUISystemのRectTransform</summary>
        public RectTransform BattleUiRect => _btlUiRectTransform;

        /// <summary>
        /// 3D空間の座標が、メインカメラの画面上で映る位置を、戦闘UIのローカル座標として返します
        /// </summary>
        public Vector2 WorldToLocal( in Vector3 worldPos )
        {
            return ScreenToLocal( RectTransformUtility.WorldToScreenPoint( Camera.main, worldPos ) );
        }

        /// <summary>
        /// 画面上の位置(ピクセル)を、戦闘UIのローカル座標として返します
        /// </summary>
        public Vector2 ScreenToLocal( in Vector2 screenPos )
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle( _btlUiRectTransform, screenPos, _btlUiCamera, out var pos );
            return pos;
        }
    }
}

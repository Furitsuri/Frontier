using Frontier.Battle;
using Frontier.Registries;
using Frontier.StateMachine;
using UnityEngine;
using Zenject;

namespace Frontier.UI
{
    /// <summary>
    /// 味方が予約したスキル攻撃(連携予約)を表示するPresenterです。
    /// 予約しているキャラクターにはモデルのふちを染めるリムライトを付加し、
    /// 攻撃対象となっているキャラクターには頭上のHPゲージにマーカーを表示します(複数の予約の対象となっている場合は件数も表示します)。
    /// 予約(SkillActionReservationQueue)は戦闘の確定時・連携攻撃の実行時・対象の撃破時等、シーケンス中にも変化するため、
    /// 毎フレームの更新ではなく変化の通知を契機に更新します。
    /// </summary>
    public class SkillReservationPresenter : PhasePresenterBase
    {
        [Inject] private SkillActionReservationQueue _reservationQueue = null;
        [Inject] private PrefabRegistry _prefabReg = null;

        // リムライトのマテリアル(Frontier/Character/RimLightOverlay)の、ふちの色のプロパティ名
        private const string RIM_COLOR_PROPERTY = "_RimColor";

        // ふちの色を連携のテーマカラーに揃えたリムライトのマテリアル(付加・解除の判定に同じものを用いるため、一度だけ生成して使い回す)
        private Material _rimMaterial = null;

        public void Setup()
        {
            _rimMaterial = CooperativeColorConfig.CreateThemedMaterial( _prefabReg.SkillReservationRimMaterial, RIM_COLOR_PROPERTY );
            _reservationQueue.OnChanged += Refresh;
        }

        /// <summary>
        /// 全キャラクターについて、予約しているか・攻撃対象となっているかの表示を更新します
        /// </summary>
        private void Refresh()
        {
            var rimMaterial = _rimMaterial;
            var hpGauges    = _uiSystem.BattleUi.HpGauges;
            foreach( var chara in hpGauges.GetDisplayedCharacters() )
            {
                var key = chara.GetCharacterKey();

                if( _reservationQueue.TryPeekByAttackerKey( key, out _ ) ) { chara.AttachOverlayMaterial( rimMaterial ); }
                else { chara.DetachOverlayMaterial( rimMaterial ); }

                hpGauges.SetReservationTargetCount( chara, _reservationQueue.CountReservationsTargeting( key ) );
            }
        }
    }
}

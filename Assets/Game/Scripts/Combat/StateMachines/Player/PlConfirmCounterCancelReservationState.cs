namespace Frontier.Battle
{
    /// <summary>
    /// 攻撃した味方が反撃で倒れて士気が下がり、連携の人数の上限を超えた予約が取り消される場合に表示する確認ステートです
    /// (EnemyDefenceSkillPlanner.ForecastMoraleChangeByCounter参照)
    /// </summary>
    public sealed class PlConfirmCounterCancelReservationState : PlConfirmCancelReservationState
    {
        protected override LocKey MessageKey => LocKey.UI_CONFIRM_COUNTER_CANCEL_RESERVATION_MESSAGE;
    }
}

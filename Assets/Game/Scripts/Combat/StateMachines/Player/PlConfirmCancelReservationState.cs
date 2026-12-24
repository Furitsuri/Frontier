namespace Frontier.Battle
{
    /// <summary>
    /// スキルの使用で士気が下がり、連携の人数の上限を超えた予約が取り消される場合に表示する確認ステートです(MoraleCooperativeLimiter参照)。
    /// 対象のキャラクターは予約したスキルを実行せずに行動終了となるため、その旨を伝えて可否を選択させます。
    /// </summary>
    public sealed class PlConfirmCancelReservationState : PlConfirmWithNamesStateBase
    {
        protected override LocKey MessageKey => LocKey.UI_CONFIRM_CANCEL_RESERVATION_MESSAGE;
    }
}

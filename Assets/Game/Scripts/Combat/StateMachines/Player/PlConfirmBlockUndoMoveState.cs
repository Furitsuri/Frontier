namespace Frontier.Battle
{
    /// <summary>
    /// 移動先が、暫定的に移動している他キャラクターの「移動前の位置」である場合に表示する確認ステートです。
    /// そのまま移動すると、対象のキャラクターは移動前の位置へ戻せなくなるため、その旨を伝えて可否を選択させます。
    /// </summary>
    public sealed class PlConfirmBlockUndoMoveState : PlConfirmWithNamesStateBase
    {
        protected override LocKey MessageKey => LocKey.UI_CONFIRM_BLOCK_UNDO_MOVE_MESSAGE;
    }
}

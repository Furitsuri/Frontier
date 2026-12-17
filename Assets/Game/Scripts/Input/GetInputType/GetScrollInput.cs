/// <summary>
/// スクロール入力(マウスホイール・パッドの右スティック上下)の取得を行います
/// </summary>
public class GetScrollInput : IGetInputBase, IGetGenericInput<float>
{
    public delegate float GetScrollInputCallback();

    private GetScrollInputCallback _callback;

    public GetScrollInput( GetScrollInputCallback callback )
    {
        _callback = callback;
    }

    public float GetGenericInput()
    {
        return _callback();
    }

    object IGetInputBase.GetInput()
    {
        return GetGenericInput();
    }

    public void Apply( InputContext context, InputTriggerMode mode )
    {
        context.Scroll = _callback();
    }

    /// <summary>
    /// スクロール量がある間を「押されている」状態として扱います
    /// </summary>
    public bool IsHeld( InputContext context )
    {
        return context.Scroll != 0f;
    }
}

namespace GISEye.PredefinedUI.Abstractions;

/// <summary>子会话创建结果：成功时携带会话，失败时携带可读原因。</summary>
/// <param name="Session">创建出的子会话；失败或不受支持时为 null。</param>
/// <param name="ErrorMessage">创建失败 / 不受支持的原因；成功时为 null。</param>
public sealed record PanelChildSessionCreation(IPanelToolSession? Session, string? ErrorMessage)
{
    /// <summary>是否创建成功。</summary>
    public bool Succeeded => Session is not null;
}

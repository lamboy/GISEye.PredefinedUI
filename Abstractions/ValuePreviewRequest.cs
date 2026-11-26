namespace GISEye.PredefinedUI.Abstractions;

/// <summary>
/// 参数值预览请求：一个可预览的文件路径，以及参数显示名（用于窗口标题）。
/// </summary>
/// <remarks>
/// 预览是**只读**行为：请求只携带路径，不带回写通道，预览器不得修改参数值。
/// 参数可能是输出参数——运行前路径指向的文件尚不存在，预览器需自行给出友好提示。
/// </remarks>
/// <param name="Path">要预览的文件路径（可能不存在、可能是相对路径）。</param>
/// <param name="DisplayName">参数显示名；为空时调用方应回退为通用标题。</param>
public sealed record ValuePreviewRequest(string Path, string DisplayName);

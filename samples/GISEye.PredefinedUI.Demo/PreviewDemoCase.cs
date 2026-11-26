namespace GISEye.PredefinedUI.Demo;

/// <summary>一条预览演示样例：样例文件、参数显示名与预期效果说明。</summary>
/// <param name="Title">演示条目标题。</param>
/// <param name="KindText">匹配到的预览器种类（markdown / image / text）。</param>
/// <param name="Description">这条样例展示的行为。</param>
/// <param name="RelativePath">相对 <c>PreviewSamples</c> 目录的文件名。</param>
/// <param name="DisplayName">作为参数显示名传给预览请求（出现在预览窗口标题）。</param>
public sealed record PreviewDemoCase(
    string Title,
    string KindText,
    string Description,
    string RelativePath,
    string DisplayName);

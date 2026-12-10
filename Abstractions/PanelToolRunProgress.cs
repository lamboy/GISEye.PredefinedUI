namespace GISEye.PredefinedUI.Abstractions;

/// <summary>子工具执行进度；<paramref name="Percentage"/> 为负值表示不确定进度。</summary>
/// <param name="Percentage">进度百分比（0–100）；负值 = 不确定。</param>
/// <param name="Message">工具报告的进度文本；未报告时为 null。</param>
public sealed record PanelToolRunProgress(double Percentage, string? Message);

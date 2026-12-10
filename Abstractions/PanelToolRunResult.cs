using System.Collections.Generic;

namespace GISEye.PredefinedUI.Abstractions;

/// <summary>子工具一次执行的结果。</summary>
/// <param name="Succeeded">工具是否成功完成。</param>
/// <param name="Outputs">输出参数名 → 值（值类型状态编码字符串）。</param>
/// <param name="Logs">本次执行产生的日志文本（按产生顺序）。</param>
/// <param name="ErrorMessage">失败的可读原因；成功时为 null。</param>
public sealed record PanelToolRunResult(
    bool Succeeded,
    IReadOnlyDictionary<string, string> Outputs,
    IReadOnlyList<string> Logs,
    string? ErrorMessage);

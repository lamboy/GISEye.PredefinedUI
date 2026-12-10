using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace GISEye.PredefinedUI.Abstractions;

/// <summary>
/// 子工具会话：在 <see cref="IPanelSession"/> 的完整会话能力之上，
/// 增加显式校验、一次性执行结果与释放约定。
/// </summary>
/// <remarks>
/// <para><b>交互式</b>：通过 <see cref="IPanelSession.Arguments"/> 读写参数（可配合
/// <c>CustomPanelViewModelBase.BindArgument</c> 绑定到面板字段），调用
/// <see cref="ValidateAsync"/> 后自行 <see cref="IPanelSession.StartExecutionAsync"/>。</para>
/// <para><b>一次性</b>：直接调用 <see cref="RunAsync"/>，内部依次应用参数、校验、执行并
/// 返回输出与日志。<paramref name="arguments"/> 传 null 时使用当前已编辑的值。</para>
/// <para>子会话的生命周期由父会话（<see cref="IPanelChildSessionHost"/>）负责；面板可以
/// 提前 <see cref="IDisposable.Dispose"/> 释放，父会话关闭时会统一释放剩余子会话。</para>
/// </remarks>
public interface IPanelToolSession : IPanelSession, IDisposable
{
    /// <summary>客户端必填 + 工具侧联动校验；失败原因同时写入 <see cref="LastError"/>。</summary>
    Task<bool> ValidateAsync(CancellationToken cancellationToken = default);

    /// <summary>最近一次校验/执行的用户可读错误；成功或无错误时为 null。</summary>
    string? LastError { get; }

    /// <summary>日志快照（按产生顺序的格式化文本）。</summary>
    IReadOnlyList<string> SnapshotLog();

    /// <summary>
    /// 传值并等待结果：应用参数 → 校验 → 执行 → 收集输出。
    /// </summary>
    /// <param name="arguments">参数名 → 值（值类型状态编码字符串）；null 表示使用当前值。</param>
    /// <param name="progress">执行进度；可为 null。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <exception cref="OperationCanceledException">外部取消或工具报告取消。</exception>
    Task<PanelToolRunResult> RunAsync(
        IReadOnlyDictionary<string, string>? arguments = null,
        IProgress<PanelToolRunProgress>? progress = null,
        CancellationToken cancellationToken = default);
}

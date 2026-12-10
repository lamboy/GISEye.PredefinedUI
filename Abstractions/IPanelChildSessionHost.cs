using System.Threading;
using System.Threading.Tasks;

namespace GISEye.PredefinedUI.Abstractions;

/// <summary>
/// 父会话的可选能力：按工具 ID 创建子会话，并负责其生命周期。
/// 面板通过 <see cref="IPanelSession"/> 上的能力检测使用；不支持子会话的会话
/// （历史快照、演示会话）不实现本接口。
/// </summary>
/// <remarks>
/// <para>子会话是独立的 <see cref="IPanelToolSession"/>：面板可以编辑参数、订阅进度、
/// 调用 <c>RunAsync</c> 或自行启动执行。父会话只负责在面板关闭时统一取消与释放，
/// 不参与子会话的参数与执行状态。</para>
/// <para>工具的可用性、激活与宿主生命周期由宿主实现负责；创建失败通过
/// <see cref="PanelChildSessionCreation.ErrorMessage"/> 返回可读原因。</para>
/// </remarks>
public interface IPanelChildSessionHost
{
    /// <summary>按工具 ID 创建子会话；失败或不受支持时返回带原因的失败结果。</summary>
    Task<PanelChildSessionCreation> CreateChildSessionAsync(
        string toolId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// 取消并释放全部未关闭的子会话（面板关闭时由宿主调用）。
    /// 已由面板提前 <see cref="System.IDisposable.Dispose"/> 的子会话会被跳过。
    /// </summary>
    void CloseChildSessions();
}

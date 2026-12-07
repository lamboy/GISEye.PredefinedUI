using System;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Input;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GISEye.PredefinedUI.Abstractions;

namespace GISEye.PredefinedUI.Previews;

/// <summary>
/// 参数值预览 VM 的基类：只读展示一个文件，不持有工具会话、不回写参数值。
/// </summary>
/// <remarks>
/// <para>实现 <see cref="IToolPanel"/> 是为了复用现成的自定义页面宿主
/// （<c>ToolPanelWindowOpener</c> 只收实现该接口的 VM）；对预览而言 CloseCommand 只关窗，
/// 没有"后台运行"/"取消执行"语义。</para>
/// <para>子类在构造函数末尾调用 <see cref="BeginLoad"/>：异步加载会在第一个 await 处让出，
/// 但把启动点放在子类构造函数里可以避免在基类构造函数中调用虚方法。</para>
/// </remarks>
public abstract partial class PreviewViewModelBase : ObservableObject, IPanelViewModelBase, IToolPanel
{
    protected PreviewViewModelBase(ValuePreviewRequest request)
    {
        Request = request ?? throw new ArgumentNullException(nameof(request));

        var displayName = string.IsNullOrWhiteSpace(request.DisplayName) ? "预览" : request.DisplayName;
        DisplayName = displayName;

        var fileName = System.IO.Path.GetFileName(request.Path);
        FileName = string.IsNullOrEmpty(fileName) ? request.Path : fileName;
    }

    /// <summary>原始预览请求（路径 + 参数显示名）。</summary>
    public ValuePreviewRequest Request { get; }

    /// <summary>参数显示名（窗口标题与头部使用）。</summary>
    public string DisplayName { get; }

    /// <summary>文件名（路径的最后一段），头部第一行。</summary>
    public string FileName { get; }

    /// <summary>要预览的文件路径。</summary>
    public string Path => Request.Path;

    /// <summary>正在读取/解析；界面显示加载态。</summary>
    [ObservableProperty]
    private bool _isLoading = true;

    /// <summary>加载失败的可读原因；为空表示没有错误。</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError))]
    private string? _errorMessage;

    public bool HasError => !string.IsNullOrEmpty(ErrorMessage);

    /// <summary>请求关闭预览窗口。</summary>
    public event Action? CloseRequested;

    /// <summary>关闭按钮：预览没有执行中的任务，"关闭"就是唯一语义。</summary>
    [RelayCommand]
    private void Close() => CloseRequested?.Invoke();

    ICommand IToolPanel.CloseCommand => CloseCommand;

    /// <summary>子类实现：读取文件并填充自己的内容属性。</summary>
    protected abstract Task LoadCoreAsync();

    /// <summary>在子类构造函数末尾调用，启动一次性加载。</summary>
    protected void BeginLoad() => _ = LoadAsync();

    private async Task LoadAsync()
    {
        try
        {
            await LoadCoreAsync();
        }
        catch (Exception ex)
        {
            ErrorMessage = DescribeError(ex);
        }
        finally
        {
            IsLoading = false;
        }
    }

    /// <summary>把异常翻译成用户能读懂的一句话。</summary>
    protected static string DescribeError(Exception ex) => ex switch
    {
        PreviewFileTooLargeException => ex.Message,
        FileNotFoundException or DirectoryNotFoundException => "文件不存在或已被清理。",
        UnauthorizedAccessException => "没有读取该文件的权限。",
        NotSupportedException => "无法识别该文件的格式。",
        InvalidDataException => ex.Message,
        IOException => "无法读取文件（可能正被其他程序占用）。",
        ArgumentException => "文件内容无效，无法预览。",
        _ => $"预览失败：{ex.Message}",
    };
}

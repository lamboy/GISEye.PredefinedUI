using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using GISEye.PredefinedUI.Abstractions;

namespace GISEye.PredefinedUI.Previews.Markdowns;

/// <summary>
/// Markdown 预览：文件在后台线程读取，交给 MarkView 的原生控件渲染。
/// HTML 不执行（块级 HTML 跳过、行内标签忽略）；图片不加载、外链不跳转。
/// </summary>
public sealed partial class MarkdownPreviewViewModel : PreviewViewModelBase
{
    public MarkdownPreviewViewModel(ValuePreviewRequest request) : base(request) => BeginLoad();

    /// <summary>Markdown 源文本，界面用 MarkdownViewer 承载并解析渲染。</summary>
    [ObservableProperty]
    private string? _markdownText;

    protected override async Task LoadCoreAsync()
    {
        MarkdownText = await PreviewFile.ReadTextAsync(Path);
    }
}

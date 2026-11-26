using System.Threading.Tasks;
using Avalonia.Controls;
using CommunityToolkit.Mvvm.ComponentModel;
using GISEye.PredefinedUI.Abstractions;

namespace GISEye.PredefinedUI.Previews.Markdowns;

/// <summary>
/// Markdown 预览：解析放在后台线程，渲染出的控件树必须在 UI 线程构建。
/// 语法子集见 <see cref="MarkdownFlowRenderer"/>；HTML 只按源码展示，不执行。
/// </summary>
public sealed partial class MarkdownPreviewViewModel : PreviewViewModelBase
{
    public MarkdownPreviewViewModel(ValuePreviewRequest request) : base(request) => BeginLoad();

    /// <summary>渲染好的文档控件树，界面用 ContentControl 承载。</summary>
    [ObservableProperty]
    private Control? _content;

    protected override async Task LoadCoreAsync()
    {
        var text = await PreviewFile.ReadTextAsync(Path);
        var document = await Task.Run(() => MarkdownFlowRenderer.Parse(text));
        Content = MarkdownFlowRenderer.Render(document);
    }
}

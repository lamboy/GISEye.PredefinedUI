using System.IO;
using Avalonia.Controls;
using Avalonia.Interactivity;
using GISEye.PredefinedUI.Abstractions;
using GISEye.PredefinedUI.Registration;

namespace GISEye.PredefinedUI.Demo;

/// <summary>
/// 参数值预览演示：列出三种内置预览器与一个缺失文件场景，
/// 点击后用 <see cref="PanelRegistration.CreateValuePreviewer"/> 创建 VM，
/// 交给 <see cref="PreviewHostWindow"/> 展示。
/// </summary>
public partial class PreviewGalleryWindow : Window
{
    private static readonly PreviewDemoCase[] s_cases =
    [
        new("Markdown 文件", "markdown",
            "渲染标题、列表、代码块与表格；HTML 只按源码展示，不执行。",
            "sample.md", "输入文件"),
        new("图片文件", "image",
            "解码后按原始尺寸显示，超出窗口时可滚动查看。",
            "sample.png", "背景图片"),
        new("文本文件", "text",
            "白名单扩展名的纯文本，只读显示、可选中复制。",
            "sample.txt", "日志文件"),
        new("缺失文件", "markdown",
            "文件不存在时只给出友好提示，不影响参数值（预览是只读行为）。",
            "missing.md", "输出文件（尚未生成）"),
    ];

    public PreviewGalleryWindow()
    {
        InitializeComponent();

        this.FindControl<ItemsControl>("CaseList")!.ItemsSource = s_cases;
    }

    private void OnPreviewClick(object? sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: PreviewDemoCase demoCase })
            return;

        var path = Path.Combine(AppContext.BaseDirectory, "PreviewSamples", demoCase.RelativePath);
        var request = new ValuePreviewRequest(path, demoCase.DisplayName);

        var viewModel = PanelRegistration.CreateValuePreviewer(request);
        if (viewModel == null)
            return; // 演示样例都应有匹配的预览器；未命中说明注册表被改动

        new PreviewHostWindow(viewModel).Show(this);
    }
}

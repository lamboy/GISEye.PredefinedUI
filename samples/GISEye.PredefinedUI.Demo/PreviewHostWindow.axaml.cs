using Avalonia.Controls;
using GISEye.PredefinedUI.Abstractions;

namespace GISEye.PredefinedUI.Demo;

/// <summary>
/// 预览窗口宿主：与 GISEye 的 <c>ToolPanelWindowOpener</c> 同一套契约——
/// VM 实现 <see cref="IToolPanel"/>，预览视图里的“关闭”按钮触发 <see cref="IToolPanel.CloseRequested"/>。
/// </summary>
public partial class PreviewHostWindow : Window
{
    public PreviewHostWindow()
    {
        InitializeComponent();
    }

    public PreviewHostWindow(IPanelViewModelBase viewModel) : this()
    {
        DataContext = viewModel;

        if (viewModel is IToolPanel panel)
            panel.CloseRequested += Close;
    }
}

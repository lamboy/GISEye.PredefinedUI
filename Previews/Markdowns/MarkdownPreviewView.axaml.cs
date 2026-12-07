using Avalonia.Controls;
using MarkView.Avalonia;

namespace GISEye.PredefinedUI.Previews.Markdowns;

public partial class MarkdownPreviewView : UserControl
{
    public MarkdownPreviewView()
    {
        InitializeComponent();

        var viewer = this.FindControl<MarkdownViewer>("Viewer")!;

        // 预览的是不可信内容：不加载任何图片（见 NoImageExtension），
        // 外链也不交给系统启动器——保持"只读、无副作用"（12.0.3 默认只抛事件，
        // 这里显式拦截，升级到 12.4+ 后默认会打开浏览器，行为保持不变）。
        viewer.Extensions.Add(new NoImageExtension());
        viewer.LinkClicked += (_, e) => e.Handled = true;
    }
}

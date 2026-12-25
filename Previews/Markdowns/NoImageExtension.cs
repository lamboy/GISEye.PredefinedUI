using MarkView.Avalonia.Extensions;
using MarkView.Avalonia.Rendering;

namespace GISEye.PredefinedUI.Previews.Markdowns;

/// <summary>
/// 预览不可信文档时不加载任何图片：清空本轮渲染的图片加载器，
/// 图片不产生网络请求或本地文件 I/O（MarkView 12.5 起显示破图占位符与 alt 文本）。
/// </summary>
internal sealed class NoImageExtension : IMarkViewExtension
{
    public void Register(AvaloniaRenderer renderer) => renderer.ImageLoaders.Clear();
}

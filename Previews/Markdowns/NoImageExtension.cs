using MarkView.Avalonia.Extensions;
using MarkView.Avalonia.Rendering;

namespace GISEye.PredefinedUI.Previews.Markdowns;

/// <summary>
/// 预览不可信文档时不加载任何图片：清空本轮渲染的图片加载器，
/// 图片不产生网络请求或本地文件 I/O（12.0.3 下不显示占位内容）。
/// </summary>
internal sealed class NoImageExtension : IMarkViewExtension
{
    public void Register(AvaloniaRenderer renderer) => renderer.ImageLoaders.Clear();
}

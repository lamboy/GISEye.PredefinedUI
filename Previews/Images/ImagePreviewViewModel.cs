using System.IO;
using System.Threading.Tasks;
using Avalonia.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using GISEye.PredefinedUI.Abstractions;

namespace GISEye.PredefinedUI.Previews.Images;

/// <summary>
/// 图片预览：按上限读取字节后交给 Avalonia 位图解码。
/// <para>解码放在后台线程：大图解码是 CPU 密集操作，放 UI 线程会让预览窗"卡住"。
/// 结果属性的赋值仍在 UI 线程（await 之后的续体回到 UI 同步上下文）。</para>
/// </summary>
public sealed partial class ImagePreviewViewModel : PreviewViewModelBase
{
    public ImagePreviewViewModel(ValuePreviewRequest request) : base(request) => BeginLoad();

    [ObservableProperty]
    private Bitmap? _image;

    /// <summary>文件大小与像素尺寸（头部第二行）。</summary>
    [ObservableProperty]
    private string _sizeText = "";

    protected override async Task LoadCoreAsync()
    {
        var bytes = await PreviewFile.ReadBytesAsync(Path, PreviewFile.MaxImageBytes);
        var image = await Task.Run(() =>
        {
            using var stream = new MemoryStream(bytes);
            return new Bitmap(stream);
        });

        Image = image;
        SizeText = $"{PreviewFile.FormatSize(bytes.LongLength)} · {image.PixelSize.Width}×{image.PixelSize.Height}";
    }
}

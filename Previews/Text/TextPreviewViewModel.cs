using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using GISEye.PredefinedUI.Abstractions;

namespace GISEye.PredefinedUI.Previews.Text;

/// <summary>
/// 纯文本预览：读取全文放进只读 <see cref="Avalonia.Controls.TextBox"/>。
/// 白名单扩展名见 <see cref="PreviewKinds.IsText"/>。
/// </summary>
public sealed partial class TextPreviewViewModel : PreviewViewModelBase
{
    public TextPreviewViewModel(ValuePreviewRequest request) : base(request) => BeginLoad();

    [ObservableProperty]
    private string _text = "";

    protected override async Task LoadCoreAsync()
    {
        Text = await PreviewFile.ReadTextAsync(Path);
    }
}

using System;
using System.IO;
using System.Threading.Tasks;

namespace GISEye.PredefinedUI.Previews;

/// <summary>文件超过预览上限时抛出（消息可直接展示给用户）。</summary>
internal sealed class PreviewFileTooLargeException : Exception
{
    public PreviewFileTooLargeException(long size, long limit)
        : base($"文件大小 {PreviewFile.FormatSize(size)} 超过预览上限 {PreviewFile.FormatSize(limit)}。")
    {
    }
}

/// <summary>
/// 预览用的文件读取：统一的存在性检查、大小上限与共享读打开方式。
/// </summary>
/// <remarks>
/// 用 <see cref="FileShare.ReadWrite"/> 打开：预览的往往是工具正在写入的输出文件，
/// 独占读会让预览时而成功、时而报"被占用"。
/// </remarks>
internal static class PreviewFile
{
    /// <summary>
    /// 文本类预览上限（解码后全文进内存，且 TextBox 不做虚拟化——上限压小，
    /// 保证再大的文件也不会把 UI 线程拖住）。
    /// </summary>
    public const long MaxTextBytes = 1024 * 1024;

    /// <summary>图片预览上限（解码还要再放大数倍内存）。</summary>
    public const long MaxImageBytes = 32 * 1024 * 1024;

    /// <summary>
    /// 矢量数据预览上限。矢量按要素流式读取并受要素/顶点上限约束，
    /// 这里的上限只用于挡住明显不合理的超大文件。
    /// </summary>
    public const long MaxVectorBinaryBytes = 256 * 1024 * 1024;

    /// <summary>解析为完整路径并确认是存在的文件；不是文件时抛出可读异常。</summary>
    public static string EnsureFileExists(string path)
    {
        string fullPath;
        try
        {
            // 有些工具会把路径连同引号一起回写
            fullPath = Path.GetFullPath(path.Trim().Trim('"'));
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            throw new IOException("路径无效，无法预览。", ex);
        }

        if (Directory.Exists(fullPath))
            throw new IOException("路径指向的是文件夹，无法预览。");
        if (!File.Exists(fullPath))
            throw new FileNotFoundException("文件不存在或已被清理。", fullPath);

        return fullPath;
    }

    /// <summary>读取全文（BOM 感知，默认 UTF-8）。</summary>
    public static async Task<string> ReadTextAsync(string path)
    {
        var fullPath = EnsureFileExists(path);
        var size = new FileInfo(fullPath).Length;
        if (size > MaxTextBytes)
            throw new PreviewFileTooLargeException(size, MaxTextBytes);

        using var stream = new FileStream(fullPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        using var reader = new StreamReader(stream, detectEncodingFromByteOrderMarks: true);
        return await reader.ReadToEndAsync();
    }

    /// <summary>读取全部字节（用于图片解码）。</summary>
    public static async Task<byte[]> ReadBytesAsync(string path, long maxBytes)
    {
        var fullPath = EnsureFileExists(path);
        var info = new FileInfo(fullPath);
        if (info.Length > maxBytes || info.Length > int.MaxValue)
            throw new PreviewFileTooLargeException(info.Length, maxBytes);

        var buffer = new byte[info.Length];
        using var stream = new FileStream(fullPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        var offset = 0;
        while (offset < buffer.Length)
        {
            var read = await stream.ReadAsync(buffer.AsMemory(offset));
            if (read == 0) break;
            offset += read;
        }

        return offset == buffer.Length ? buffer : buffer[..offset];
    }

    /// <summary>给用户看的大小文本（上限提示用）。</summary>
    public static string FormatSize(long bytes)
    {
        const long mb = 1024 * 1024;
        const long kb = 1024;
        return bytes >= mb
            ? $"{bytes / (double)mb:0.#} MB"
            : bytes >= kb ? $"{bytes / (double)kb:0.#} KB" : $"{bytes} B";
    }
}

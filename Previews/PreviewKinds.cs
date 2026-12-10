using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace GISEye.PredefinedUI.Previews;

/// <summary>
/// 内置预览器的种类名与路径匹配规则。
/// </summary>
/// <remarks>
/// 匹配只看**扩展名**，不做内容嗅探：按钮可见性要在每次文本变化时即时求值，
/// 读文件会把 UI 线程拖进磁盘 I/O（网络路径尤甚）。内容层面的问题（不是文本、已损坏）
/// 由预览器在打开后自行报错。
/// </remarks>
public static class PreviewKinds
{
    /// <summary>Markdown 预览器种类名（注册时的 Value）。</summary>
    public const string Markdown = "markdown";

    /// <summary>图片预览器种类名。</summary>
    public const string Image = "image";

    /// <summary>矢量数据预览器种类名。</summary>
    public const string Vector = "vector";

    /// <summary>纯文本预览器种类名（通用兜底，最后注册）。</summary>
    public const string Text = "text";

    private static readonly HashSet<string> s_markdownExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".md", ".markdown", ".mdown", ".mkd",
    };

    private static readonly HashSet<string> s_imageExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".png", ".jpg", ".jpeg", ".gif", ".bmp", ".webp", ".ico",
    };

    /// <summary>
    /// 矢量数据扩展名。GeoJSON 暂不参与地图渲染——现有 .NET GeoJSON 解析器
    /// （Newtonsoft 版与 STJ 版）在 NativeAOT 下都不可靠，暂按文本预览。
    /// 以后要接入时，用 JsonDocument 手写解析到 NTS。
    /// </summary>
    private static readonly HashSet<string> s_vectorExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".shp", ".fgb", ".flatgeobuf",
    };

    /// <summary>
    /// 纯文本白名单。只认明确是文本的扩展名——把所有文件都当文本预览，
    /// 二进制会显示成乱码，比没有按钮更糟。
    /// </summary>
    private static readonly HashSet<string> s_textExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".txt", ".log", ".json", ".jsonc", ".geojson", ".xml", ".xsd", ".yml", ".yaml", ".toml",
        ".ini", ".cfg", ".conf", ".config", ".csv", ".tsv", ".sql",
        ".cs", ".vb", ".fs", ".py", ".js", ".ts", ".css", ".scss", ".html", ".htm",
        ".ps1", ".bat", ".cmd", ".sh", ".lua", ".go", ".rs", ".java", ".kt",
        ".c", ".h", ".cpp", ".hpp", ".gradle", ".props", ".targets", ".csproj", ".sln",
    };

    /// <summary>是否 Markdown 文件。</summary>
    public static bool IsMarkdown(string path) => HasExtension(s_markdownExtensions, path);

    /// <summary>是否图片文件。</summary>
    public static bool IsImage(string path) => HasExtension(s_imageExtensions, path);

    /// <summary>是否矢量数据文件。</summary>
    public static bool IsVector(string path) => HasExtension(s_vectorExtensions, path);

    /// <summary>是否纯文本文件（白名单）。</summary>
    public static bool IsText(string path) => HasExtension(s_textExtensions, path);

    /// <summary>
    /// 已知预览扩展名（小写、含点），按 Markdown、图片、矢量、文本分组；
    /// 供只能选择已知预览格式的界面使用，避免自由输入导致没有对应预览窗口。
    /// </summary>
    public static IReadOnlyList<string> KnownExtensions { get; } =
    [
        .. s_markdownExtensions.OrderBy(extension => extension, StringComparer.Ordinal),
        .. s_imageExtensions.OrderBy(extension => extension, StringComparer.Ordinal),
        .. s_vectorExtensions.OrderBy(extension => extension, StringComparer.Ordinal),
        .. s_textExtensions.OrderBy(extension => extension, StringComparer.Ordinal),
    ];

    private static bool HasExtension(HashSet<string> extensions, string path)
    {
        if (string.IsNullOrWhiteSpace(path)) return false;

        // 有些工具会把路径连同引号一起回写，扩展名判定前先剥掉
        var extension = Path.GetExtension(path.Trim().Trim('"'));
        return !string.IsNullOrEmpty(extension) && extensions.Contains(extension);
    }
}

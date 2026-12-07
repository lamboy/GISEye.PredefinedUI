using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using NetTopologySuite.Features;
using NetTopologySuite.Geometries;

namespace GISEye.PredefinedUI.Previews.Vectors;

/// <summary>矢量预览的规模上限（预览是只读、交互式的"看一眼"，不做全量渲染）。</summary>
internal static class VectorLimits
{
    /// <summary>最多读取/显示的要素数。</summary>
    public const int MaxFeatures = 50_000;

    /// <summary>最多读取的顶点数（防止超大面/线把渲染拖垮）。</summary>
    public const long MaxVertices = 2_000_000;

    /// <summary>属性表最多显示的行数。</summary>
    public const int MaxTableRows = 200;

    /// <summary>属性表最多显示的列数。</summary>
    public const int MaxTableColumns = 20;
}

/// <summary>
/// 矢量预览的入口：按扩展名分发到具体读取器，并提供大小检查、CRS 标签与范围格式化。
/// </summary>
internal static class VectorLoader
{
    static VectorLoader()
    {
        // .NET 10 共享框架自带 CodePagesEncodingProvider；GBK/CP936 的 .dbf 依赖它。
        // Mapsui 内部也会注册一次，这里显式注册，避免依赖第三方库的初始化顺序。
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
    }

    /// <summary>按扩展名加载矢量文件。<paramref name="path"/> 可以是相对路径或带引号。</summary>
    public static Task<VectorScene> LoadAsync(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        var trimmed = path.Trim().Trim('"');
        var extension = Path.GetExtension(trimmed);
        return extension.ToLowerInvariant() switch
        {
            ".shp" => ShapefileVectorReader.ReadAsync(trimmed),
            ".fgb" or ".flatgeobuf" => FlatGeobufVectorReader.ReadAsync(trimmed),
            _ => throw new NotSupportedException("无法识别该矢量文件的格式。"),
        };
    }

    /// <summary>解析完整路径、确认是存在的文件，并检查矢量预览大小上限。</summary>
    public static string EnsureFileExists(string path)
    {
        var fullPath = PreviewFile.EnsureFileExists(path);
        var size = new FileInfo(fullPath).Length;
        if (size > PreviewFile.MaxVectorBinaryBytes)
            throw new PreviewFileTooLargeException(size, PreviewFile.MaxVectorBinaryBytes);
        return fullPath;
    }

    /// <summary>包络是否落在经纬度范围内（用来推断未标注 CRS 的数据）。</summary>
    public static bool LooksGeographic(Envelope bounds)
        => bounds is { IsNull: false }
           && bounds.MinX >= -180 && bounds.MaxX <= 180
           && bounds.MinY >= -90 && bounds.MaxY <= 90;

    /// <summary>显式 CRS 名称优先；没有时按包络推断经纬度或平面坐标。</summary>
    public static string DescribeCrs(string? explicitName, Envelope bounds)
        => !string.IsNullOrWhiteSpace(explicitName)
            ? explicitName
            : LooksGeographic(bounds)
                ? "WGS84（经纬度）"
                : "未标注坐标系（按原始坐标绘制）";

    /// <summary>范围文本（经纬度保留 6 位小数，投影坐标保留 2 位）。</summary>
    public static string FormatBounds(Envelope? bounds)
    {
        if (bounds is null || bounds.IsNull)
            return "范围：未知";

        var format = LooksGeographic(bounds) ? "0.######" : "0.##";
        return $"范围：{bounds.MinX.ToString(format, CultureInfo.InvariantCulture)}, "
             + $"{bounds.MinY.ToString(format, CultureInfo.InvariantCulture)} — "
             + $"{bounds.MaxX.ToString(format, CultureInfo.InvariantCulture)}, "
             + $"{bounds.MaxY.ToString(format, CultureInfo.InvariantCulture)}";
    }

    /// <summary>汇总所有要素的包络（忽略空几何）。</summary>
    public static Envelope UnionBounds(IEnumerable<IFeature> features)
    {
        var bounds = new Envelope();
        foreach (var feature in features)
        {
            if (feature.Geometry is { IsEmpty: false } geometry)
                bounds.ExpandToInclude(geometry.EnvelopeInternal);
        }
        return bounds;
    }

    /// <summary>按首次出现顺序收集属性字段名。</summary>
    public static IReadOnlyList<string> CollectFieldNames(IEnumerable<IFeature> features)
    {
        var names = new List<string>();
        var seen = new HashSet<string>(StringComparer.Ordinal);

        foreach (var feature in features)
        {
            var attributes = feature.Attributes;
            if (attributes is null) continue;

            foreach (var name in attributes.GetNames())
            {
                if (seen.Add(name))
                    names.Add(name);
            }
        }

        return names;
    }

    /// <summary>读取期间除内存/取消/文件访问外的异常都视为文件内容损坏。</summary>
    public static bool IsContentError(Exception ex)
        => ex is not (OutOfMemoryException or OperationCanceledException
            or UnauthorizedAccessException or FileNotFoundException or DirectoryNotFoundException);
}

/// <summary>
/// 读取过程中的要素收集器：统一处理空几何、要素上限与顶点上限，避免各读取器重复实现。
/// </summary>
internal sealed class VectorFeatureCollector
{
    private long _vertexCount;
    private int _skipped;
    private bool _truncated;

    public List<IFeature> Features { get; } = [];

    public List<string> Warnings { get; } = [];

    /// <summary>尝试加入一个要素；返回 false 表示达到上限，调用方应停止读取。</summary>
    public bool TryAdd(IFeature? feature)
    {
        if (feature?.Geometry is null || feature.Geometry.IsEmpty)
        {
            _skipped++;
            return true;
        }

        if (Features.Count >= VectorLimits.MaxFeatures)
        {
            _truncated = true;
            return false;
        }

        var vertexCount = feature.Geometry.NumPoints;
        if (_vertexCount + vertexCount > VectorLimits.MaxVertices && Features.Count > 0)
        {
            _truncated = true;
            return false;
        }

        _vertexCount += vertexCount;
        Features.Add(feature);
        return true;
    }

    /// <summary>读取结束后补上提示文案。</summary>
    public void Complete()
    {
        if (_skipped > 0)
            Warnings.Add($"{_skipped} 个要素缺少几何，已跳过。");
        if (_truncated)
            Warnings.Add($"要素过多，仅显示前 {Features.Count:N0} 个。");
    }
}

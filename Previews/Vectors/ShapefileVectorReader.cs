using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using NetTopologySuite.Features;
using NetTopologySuite.Geometries;
using NetTopologySuite.IO.Esri;
using NetTopologySuite.IO.Esri.Shp;
using NetTopologySuite.IO.Esri.Shapefiles.Readers;

namespace GISEye.PredefinedUI.Previews.Vectors;

/// <summary>
/// Shapefile 预览读取：`.shp` 几何 + `.dbf` 属性，可选 `.prj` 坐标系名与 `.cpg` 编码。
/// </summary>
/// <remarks>
/// <para>文件用 <see cref="FileShare.ReadWrite"/> 打开：预览的往往是工具正在写入的输出文件，
/// 独占读会让预览时而成功、时而报"被占用"。</para>
/// <para>没有 `.dbf` 时退化为只读几何（`.shp`），没有 `.prj` 时按包络推断坐标系。
/// 要素/顶点上限由 <see cref="VectorFeatureCollector"/> 统一控制。</para>
/// </remarks>
internal static class ShapefileVectorReader
{
    private const string FormatLabel = "Shapefile";

    private static readonly Regex s_wktNameRegex = new(
        "^(PROJCS|PROJCRS|GEOGCS|GEOGCRS|LOCAL_CS|ENGCRS|COMPD_CS)\\s*\\[\\s*\"([^\"]+)\"",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    public static Task<VectorScene> ReadAsync(string path) => Task.Run(() => Read(path));

    private static VectorScene Read(string path)
    {
        var fullPath = VectorLoader.EnsureFileExists(path);
        var dbfPath = Path.ChangeExtension(fullPath, ".dbf");
        var hasDbf = File.Exists(dbfPath);

        var collector = new VectorFeatureCollector();
        var warnings = collector.Warnings;
        var totalFeatureCount = 0;
        Envelope? headerBounds = null;

        if (hasDbf)
        {
            try
            {
                ReadFeatures(fullPath, dbfPath, collector, out totalFeatureCount, out headerBounds);
            }
            catch (Exception ex) when (VectorLoader.IsContentError(ex))
            {
                if (collector.Features.Count > 0)
                {
                    warnings.Add("读取过程中遇到损坏的记录，已显示已读取的部分。");
                }
                else
                {
                    // 属性表坏了不应该连几何都看不了：退回只读 .shp。
                    try
                    {
                        ReadGeometriesOnly(fullPath, collector, out headerBounds);
                    }
                    catch (Exception retryEx) when (VectorLoader.IsContentError(retryEx))
                    {
                        throw new InvalidDataException("文件内容不是有效的 Shapefile。", retryEx);
                    }

                    warnings.Add("属性表读取失败，已仅显示几何。");
                }
            }
        }
        else
        {
            warnings.Add("缺少 .dbf：仅显示几何，没有属性数据。");
            try
            {
                ReadGeometriesOnly(fullPath, collector, out headerBounds);
            }
            catch (Exception ex) when (VectorLoader.IsContentError(ex))
            {
                if (collector.Features.Count == 0)
                    throw new InvalidDataException("文件内容不是有效的 Shapefile。", ex);

                warnings.Add("读取过程中遇到损坏的记录，已显示已读取的部分。");
            }
        }

        collector.Complete();

        if (collector.Features.Count == 0)
            throw new InvalidDataException("文件中没有可显示的矢量要素。");

        // 没有 .dbf 时拿不到记录总数，至少把已读取数量当作总数。
        if (totalFeatureCount <= 0)
            totalFeatureCount = collector.Features.Count;

        var bounds = headerBounds is { IsNull: false }
            ? headerBounds!
            : VectorLoader.UnionBounds(collector.Features);

        return new VectorScene(
            collector.Features,
            bounds,
            FormatLabel,
            VectorLoader.DescribeCrs(ReadProjectionLabel(fullPath), bounds),
            totalFeatureCount,
            VectorLoader.CollectFieldNames(collector.Features),
            warnings);
    }

    private static void ReadFeatures(
        string shpPath,
        string dbfPath,
        VectorFeatureCollector collector,
        out int totalFeatureCount,
        out Envelope? headerBounds)
    {
        using var shpStream = OpenRead(shpPath);
        using var dbfStream = OpenRead(dbfPath);

        var options = new ShapefileReaderOptions { Encoding = ResolveDbfEncoding(shpPath) };
        using var reader = Shapefile.OpenRead(shpStream, dbfStream, options);

        totalFeatureCount = reader.RecordCount;
        headerBounds = reader.BoundingBox;

        foreach (var feature in reader)
        {
            if (!collector.TryAdd(feature))
                break;
        }
    }

    private static void ReadGeometriesOnly(
        string shpPath,
        VectorFeatureCollector collector,
        out Envelope? headerBounds)
    {
        using var shpStream = OpenRead(shpPath);
        using var reader = Shp.OpenRead(shpStream, new ShapefileReaderOptions());
        headerBounds = reader.BoundingBox;

        foreach (var geometry in reader)
        {
            if (!collector.TryAdd(new Feature(geometry, new AttributesTable())))
                break;
        }
    }

    private static FileStream OpenRead(string path)
        => new(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);

    /// <summary>读取 `.cpg` / `.cst` 里的编码名或代码页；失败返回 null，交给 DBF LDID 探测。</summary>
    private static Encoding? ResolveDbfEncoding(string shpPath)
    {
        foreach (var extension in new[] { ".cpg", ".cst" })
        {
            var path = Path.ChangeExtension(shpPath, extension);
            if (!File.Exists(path)) continue;

            try
            {
                var text = File.ReadAllText(path, Encoding.UTF8).Trim();
                if (text.Length is 0 or > 64) continue;

                return int.TryParse(text, out var codePage)
                    ? Encoding.GetEncoding(codePage)
                    : Encoding.GetEncoding(text);
            }
            catch (Exception ex) when (ex is ArgumentException or NotSupportedException or IOException)
            {
                // 认不出的 .cpg：继续让 DbfReader 从 DBF 保留字节推断
            }
        }

        return null;
    }

    /// <summary>从 `.prj` WKT 里取坐标系名称，翻译成中文标签。</summary>
    private static string? ReadProjectionLabel(string shpPath)
    {
        var prjPath = Path.ChangeExtension(shpPath, ".prj");
        if (!File.Exists(prjPath)) return null;

        try
        {
            var wkt = File.ReadAllText(prjPath, Encoding.UTF8).Trim();
            if (wkt.Length > 0 && wkt[0] == (char)0xFEFF)
                wkt = wkt[1..];

            var match = s_wktNameRegex.Match(wkt);
            if (!match.Success) return null;

            var name = match.Groups[2].Value;
            return match.Groups[1].Value.ToUpperInvariant() switch
            {
                "PROJCS" or "PROJCRS" => $"投影坐标系：{name}",
                "GEOGCS" or "GEOGCRS" => $"地理坐标系：{name}",
                "LOCAL_CS" or "ENGCRS" => $"局部坐标系：{name}",
                _ => name,
            };
        }
        catch (IOException)
        {
            return null;
        }
    }
}

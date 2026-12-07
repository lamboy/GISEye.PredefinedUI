using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using FlatGeobuf;
using FlatGeobuf.NTS;
using NetTopologySuite.Geometries;

namespace GISEye.PredefinedUI.Previews.Vectors;

/// <summary>
/// FlatGeobuf 预览读取：头部取范围/CRS/要素数，要素流式读取并受统一上限约束。
/// </summary>
/// <remarks>
/// 不使用 <c>AsyncFeatureEnumerator.Create</c>：FlatGeobuf 3.26.0 的该入口在头部没有 CRS
/// 时会 <c>NullReferenceException</c>（<c>header.Crs.Code</c> 未判空）。这里先用
/// <see cref="Helpers.ReadHeader(Stream, out int)"/> 取头部元数据，再重置流位置走同步
/// <see cref="FeatureCollectionConversions.Deserialize(Stream, Envelope)"/>，
/// 该路径不依赖 CRS，也避开了包内未使用的 Nito.AsyncEx 序列化分支。
/// </remarks>
internal static class FlatGeobufVectorReader
{
    private const string FormatLabel = "FlatGeobuf";

    public static Task<VectorScene> ReadAsync(string path) => Task.Run(() => Read(path));

    private static VectorScene Read(string path)
    {
        var fullPath = VectorLoader.EnsureFileExists(path);
        var collector = new VectorFeatureCollector();
        var warnings = collector.Warnings;

        var totalFeatureCount = 0;
        Envelope? headerBounds = null;
        string? explicitCrs = null;

        using var stream = new FileStream(fullPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);

        try
        {
            var header = Helpers.ReadHeader(stream, out _).UnPack();
            totalFeatureCount = header.FeaturesCount > int.MaxValue
                ? int.MaxValue
                : (int)header.FeaturesCount;
            headerBounds = ReadEnvelope(header.Envelope);
            explicitCrs = DescribeCrs(header.Crs);

            stream.Position = 0;
            foreach (var feature in FeatureCollectionConversions.Deserialize(stream))
            {
                if (!collector.TryAdd(feature))
                    break;
            }
        }
        catch (Exception ex) when (VectorLoader.IsContentError(ex))
        {
            if (collector.Features.Count == 0)
                throw new InvalidDataException("文件内容不是有效的 FlatGeobuf。", ex);

            warnings.Add("读取过程中遇到损坏的记录，已显示已读取的部分。");
        }

        collector.Complete();

        if (collector.Features.Count == 0)
            throw new InvalidDataException("文件中没有可显示的矢量要素。");

        // 有些写入器（包括 FlatGeobuf 自己的 Serialize 便捷方法）头部 FeaturesCount 为 0，
        // 此时至少把已读取数量当作总数，避免摘要显示"共 0 个"。
        if (totalFeatureCount <= 0)
            totalFeatureCount = collector.Features.Count;

        var bounds = headerBounds is { IsNull: false }
            ? headerBounds!
            : VectorLoader.UnionBounds(collector.Features);

        return new VectorScene(
            collector.Features,
            bounds,
            FormatLabel,
            VectorLoader.DescribeCrs(explicitCrs, bounds),
            totalFeatureCount,
            VectorLoader.CollectFieldNames(collector.Features),
            warnings);
    }

    /// <summary>FlatGeobuf 头部包络是 [minX, minY, maxX, maxY]。</summary>
    private static Envelope? ReadEnvelope(IReadOnlyList<double>? values)
        => values is { Count: >= 4 }
            ? new Envelope(values[0], values[2], values[1], values[3])
            : null;

    /// <summary>从 FlatGeobuf 头部 CRS 取可读名称；没有时返回 null 交给包络推断。</summary>
    private static string? DescribeCrs(CrsT? crs)
    {
        if (crs is null) return null;

        if (!string.IsNullOrWhiteSpace(crs.Name))
            return crs.Name;

        if (!string.IsNullOrWhiteSpace(crs.CodeString))
            return crs.CodeString;

        if (!string.IsNullOrWhiteSpace(crs.Org) && crs.Code != 0)
            return $"{crs.Org}:{crs.Code}";

        return null;
    }
}

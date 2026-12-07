using System;
using System.Collections.Generic;
using NetTopologySuite.Features;
using NetTopologySuite.Geometries;

namespace GISEye.PredefinedUI.Previews.Vectors;

/// <summary>
/// 一次矢量预览的完整结果：已按上限截断的要素、范围、坐标系标签与提示。
/// </summary>
/// <remarks>
/// NTS 类型只留在程序集内部（<see cref="Features"/> 是 internal）：XAML 绑定面只接触
/// <see cref="VectorAttributeRow"/> / <see cref="VectorCell"/> 这类纯展示模型，
/// 地图交互由 <see cref="VectorMapPresenter"/> 在视图层完成。
/// </remarks>
public sealed class VectorScene
{
    internal VectorScene(
        IReadOnlyList<IFeature> features,
        Envelope bounds,
        string formatLabel,
        string crsLabel,
        int totalFeatureCount,
        IReadOnlyList<string> fieldNames,
        IReadOnlyList<string> warnings)
    {
        Features = features;
        Bounds = bounds;
        FormatLabel = formatLabel;
        CrsLabel = crsLabel;
        TotalFeatureCount = totalFeatureCount;
        FieldNames = fieldNames;
        Warnings = warnings;
    }

    /// <summary>已读取的要素（按文件顺序，最多 <see cref="VectorLimits.MaxFeatures"/> 个）。</summary>
    internal IReadOnlyList<IFeature> Features { get; }

    /// <summary>数据范围；优先使用文件头里的全量范围。</summary>
    internal Envelope Bounds { get; }

    /// <summary>格式显示名（Shapefile / FlatGeobuf）。</summary>
    public string FormatLabel { get; }

    /// <summary>坐标系显示名（已翻译成中文标签）。</summary>
    public string CrsLabel { get; }

    /// <summary>文件中的要素总数（可能大于 <see cref="Features"/> 的数量）。</summary>
    public int TotalFeatureCount { get; }

    /// <summary>属性字段名（按首次出现顺序）。</summary>
    public IReadOnlyList<string> FieldNames { get; }

    /// <summary>读取过程中的提示（截断、坏要素、缺少属性等）。</summary>
    public IReadOnlyList<string> Warnings { get; }

    /// <summary>要素几何类型汇总：点 / 线 / 面 / 混合。</summary>
    internal string GeometrySummary => DescribeGeometryKinds(Features);

    internal static string DescribeGeometryKinds(IEnumerable<IFeature> features)
    {
        var points = false;
        var lines = false;
        var polygons = false;

        foreach (var feature in features)
            Classify(feature.Geometry, ref points, ref lines, ref polygons);

        if (!points && !lines && !polygons) return "未知";
        if (points && !lines && !polygons) return "点";
        if (!points && lines && !polygons) return "线";
        if (!points && !lines && polygons) return "面";
        return "混合";
    }

    private static void Classify(Geometry? geometry, ref bool points, ref bool lines, ref bool polygons)
    {
        switch (geometry)
        {
            case null:
                return;
            case Point or MultiPoint:
                points = true;
                break;
            case LineString or MultiLineString:
                lines = true;
                break;
            case Polygon or MultiPolygon:
                polygons = true;
                break;
            case GeometryCollection collection:
                foreach (var child in collection.Geometries)
                    Classify(child, ref points, ref lines, ref polygons);
                break;
        }
    }
}

/// <summary>属性表列定义（列宽同时用于表头与单元格，保证横向对齐）。</summary>
public sealed record VectorColumn(string Header, double Width);

/// <summary>属性表单元格。</summary>
public sealed record VectorCell(string Text, double Width);

/// <summary>属性表一行；<see cref="FeatureIndex"/> 指回 <see cref="VectorScene.Features"/> 下标。</summary>
public sealed class VectorAttributeRow
{
    public int FeatureIndex { get; init; }

    public IReadOnlyList<VectorCell> Cells { get; init; } = Array.Empty<VectorCell>();
}

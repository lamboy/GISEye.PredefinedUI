using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using GISEye.PredefinedUI.Abstractions;
using NetTopologySuite.Features;

namespace GISEye.PredefinedUI.Previews.Vectors;

/// <summary>
/// 矢量数据预览：地图（Mapsui）、属性表（前 200 行）与点选联动。
/// </summary>
/// <remarks>
/// 解析在后台线程完成，属性赋值回到 UI 线程；地图控件由视图 code-behind 用
/// <see cref="VectorMapPresenter"/> 建立，VM 只暴露纯数据（场景 + 表格行 + 选中下标）。
/// </remarks>
public sealed partial class VectorPreviewViewModel : PreviewViewModelBase
{
    public VectorPreviewViewModel(ValuePreviewRequest request) : base(request) => BeginLoad();

    /// <summary>解析结果；地图 presenter 用它建图层。</summary>
    [ObservableProperty]
    private VectorScene? _scene;

    /// <summary>头部第二行：格式 · 要素数 · 几何类型。</summary>
    [ObservableProperty]
    private string _subtitleText = "";

    /// <summary>头部第三行：坐标系 + 数据范围。</summary>
    [ObservableProperty]
    private string _metaText = "";

    /// <summary>读取提示（截断、坏要素、缺少属性等）；为空表示没有提示。</summary>
    [ObservableProperty]
    private string _warningText = "";

    [ObservableProperty]
    private bool _hasWarning;

    [ObservableProperty]
    private IReadOnlyList<VectorColumn> _columns = Array.Empty<VectorColumn>();

    [ObservableProperty]
    private IReadOnlyList<VectorAttributeRow> _rows = Array.Empty<VectorAttributeRow>();

    /// <summary>属性表下方说明（行数/列数截断情况）。</summary>
    [ObservableProperty]
    private string _tableNote = "";

    [ObservableProperty]
    private bool _hasTable;

    /// <summary>属性表选中行；-1 表示无。与地图选中通过 FeatureIndex 同步。</summary>
    [ObservableProperty]
    private int _selectedRowIndex = -1;

    /// <summary>地图选中的要素下标（未截断列表中的位置）；-1 表示无。</summary>
    [ObservableProperty]
    private int _selectedFeatureIndex = -1;

    [ObservableProperty]
    private string _selectionText = "";

    [ObservableProperty]
    private bool _hasSelection;

    protected override async Task LoadCoreAsync()
    {
        var scene = await VectorLoader.LoadAsync(Path);

        Scene = scene;
        SubtitleText = BuildSubtitle(scene);
        MetaText = $"{scene.CrsLabel}    {VectorLoader.FormatBounds(scene.Bounds)}";
        WarningText = string.Join("；", scene.Warnings);
        HasWarning = WarningText.Length > 0;

        BuildTable(scene);
    }

    private static string BuildSubtitle(VectorScene scene)
    {
        var shown = scene.Features.Count;
        var total = scene.TotalFeatureCount;
        var countText = total > 0 && total != shown
            ? $"显示 {shown:N0} / 共 {total:N0} 个要素"
            : $"显示 {shown:N0} 个要素";

        return $"{scene.FormatLabel} · {countText} · {scene.GeometrySummary}";
    }

    private void BuildTable(VectorScene scene)
    {
        var fieldCount = scene.FieldNames.Count;
        var shownFields = scene.FieldNames.Take(VectorLimits.MaxTableColumns).ToList();

        var columns = new List<VectorColumn>(shownFields.Count + 1)
        {
            new("#", 56),
        };
        columns.AddRange(shownFields.Select(name => new VectorColumn(name, 140)));
        Columns = columns;

        var rowCount = Math.Min(scene.Features.Count, VectorLimits.MaxTableRows);
        var rows = new List<VectorAttributeRow>(rowCount);

        for (var i = 0; i < rowCount; i++)
        {
            var feature = scene.Features[i];
            var cells = new List<VectorCell>(columns.Count)
            {
                new((i + 1).ToString(CultureInfo.InvariantCulture), 56),
            };

            foreach (var field in shownFields)
                cells.Add(new VectorCell(FormatValue(feature.Attributes, field), 140));

            rows.Add(new VectorAttributeRow { FeatureIndex = i, Cells = cells });
        }

        Rows = rows;
        HasTable = rows.Count > 0;
        SelectedRowIndex = -1;
        SelectedFeatureIndex = -1;

        var notes = new List<string>();
        if (rows.Count > 0)
        {
            notes.Add(scene.Features.Count > VectorLimits.MaxTableRows
                ? $"共 {scene.Features.Count:N0} 行，显示前 {VectorLimits.MaxTableRows} 行"
                : $"共 {rows.Count:N0} 行");
        }

        if (fieldCount > VectorLimits.MaxTableColumns)
            notes.Add($"另有 {fieldCount - VectorLimits.MaxTableColumns} 个字段未显示");

        if (fieldCount == 0)
            notes.Add("该数据没有属性字段");

        TableNote = string.Join(" · ", notes);
    }

    partial void OnSelectedRowIndexChanged(int value)
    {
        // 只在选中表格行时反推要素；清除（-1）不清地图选中，
        // 否则"地图选中了 200 行之外的要素"会被表格的 -1 立刻覆盖掉。
        if (value < 0 || value >= Rows.Count)
            return;

        var featureIndex = Rows[value].FeatureIndex;
        if (SelectedFeatureIndex != featureIndex)
            SelectedFeatureIndex = featureIndex;
    }

    partial void OnSelectedFeatureIndexChanged(int value)
    {
        var rowIndex = -1;
        for (var i = 0; i < Rows.Count; i++)
        {
            if (Rows[i].FeatureIndex == value)
            {
                rowIndex = i;
                break;
            }
        }

        if (SelectedRowIndex != rowIndex)
            SelectedRowIndex = rowIndex;

        UpdateSelectionText(value);
    }

    private void UpdateSelectionText(int index)
    {
        if (Scene is null || index < 0 || index >= Scene.Features.Count)
        {
            SelectionText = "";
            HasSelection = false;
            return;
        }

        var parts = new List<string> { $"已选中 要素 #{index + 1}" };
        var attributes = Scene.Features[index].Attributes;

        if (attributes is not null)
        {
            var count = 0;
            foreach (var name in attributes.GetNames())
            {
                var value = attributes[name];
                parts.Add($"{name}={Shorten(FormatValue(value), 40)}");
                if (++count >= 2) break;
            }
        }

        if (index >= VectorLimits.MaxTableRows)
            parts.Add("（超出属性表预览范围）");

        SelectionText = string.Join(" · ", parts);
        HasSelection = true;
    }

    private static string FormatValue(IAttributesTable? attributes, string field)
    {
        if (attributes is null || !attributes.Exists(field))
            return "";

        return Shorten(FormatValue(attributes[field]), 200);
    }

    private static string FormatValue(object? value) => value switch
    {
        null or DBNull => "",
        string text => text,
        bool flag => flag ? "true" : "false",
        DateTime dateTime => dateTime.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture),
        byte[] bytes => $"（{bytes.Length} 字节）",
        double number => number.ToString("0.##########", CultureInfo.InvariantCulture),
        float number => number.ToString("0.##########", CultureInfo.InvariantCulture),
        decimal number => number.ToString("0.##########", CultureInfo.InvariantCulture),
        IFormattable formattable => formattable.ToString(null, CultureInfo.InvariantCulture) ?? "",
        _ => value.ToString() ?? "",
    };

    private static string Shorten(string text, int maxLength)
        => text.Length <= maxLength ? text : text[..maxLength] + "…";
}

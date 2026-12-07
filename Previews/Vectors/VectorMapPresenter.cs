using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using Avalonia.Controls;
using Avalonia.Input;
using Mapsui;
using Mapsui.Layers;
using Mapsui.Manipulations;
using Mapsui.Nts;
using Mapsui.Styles;
using Mapsui.UI.Avalonia;
using NetTopologySuite.Geometries;
using MapsuiFeature = Mapsui.IFeature;
using NtsFeature = NetTopologySuite.Features.IFeature;

namespace GISEye.PredefinedUI.Previews.Vectors;

/// <summary>
/// Mapsui 地图呈现：把 <see cref="VectorScene"/> 转成图层/样式，负责适应窗口、点选命中与选中高亮。
/// </summary>
/// <remarks>
/// <para>平移/滚轮缩放/双击缩放由 Mapsui <see cref="MapControl"/> 内置处理；
/// 这里只接管"点一下选中哪个要素"和"工具栏的适应窗口/放大缩小"。</para>
/// <para>命中测试在原始坐标里做（NTS 距离），容差按当前视口分辨率换算成 6 像素，
/// 不依赖 Mapsui 的图层 MapInfo 机制。</para>
/// </remarks>
internal sealed class VectorMapPresenter : IDisposable
{
    private static readonly GeometryFactory s_geometryFactory =
        NetTopologySuite.NtsGeometryServices.Instance.CreateGeometryFactory();

    private readonly MapControl _control;
    private readonly Action<int> _selectionChanged;

    private VectorScene? _scene;
    private MemoryLayer? _selectionLayer;
    private bool _autoFit;
    private bool _disposed;

    public VectorMapPresenter(MapControl control, Action<int> selectionChanged)
    {
        _control = control ?? throw new ArgumentNullException(nameof(control));
        _selectionChanged = selectionChanged ?? throw new ArgumentNullException(nameof(selectionChanged));
        _control.SizeChanged += OnControlSizeChanged;
        _control.PointerPressed += OnUserPointerPressed;
        _control.PointerWheelChanged += OnUserPointerWheelChanged;
    }

    /// <summary>用新场景重建地图；传 null 表示清空。</summary>
    public void SetScene(VectorScene? scene)
    {
        UnsubscribeMap();

        _scene = scene;
        _selectionLayer = null;
        _autoFit = scene is not null;

        if (scene is null)
        {
            _control.Map = new Map();
            return;
        }

        var map = new Map
        {
            BackColor = new Color(248, 249, 251),
            CRS = VectorLoader.LooksGeographic(scene.Bounds) ? "EPSG:4326" : null,
        };

        // 默认的日志/性能部件在预览里没有价值，避免遮挡地图
        map.Widgets.Clear();

        var polygons = new List<MapsuiFeature>();
        var lines = new List<MapsuiFeature>();
        var points = new List<MapsuiFeature>();
        var mixed = new List<MapsuiFeature>();

        foreach (var feature in scene.Features)
        {
            if (feature.Geometry is null || feature.Geometry.IsEmpty) continue;

            var geometryFeature = new GeometryFeature(feature.Geometry);
            switch (Classify(feature.Geometry))
            {
                case PaintKind.Polygon:
                    polygons.Add(geometryFeature);
                    break;
                case PaintKind.Line:
                    lines.Add(geometryFeature);
                    break;
                case PaintKind.Point:
                    points.Add(geometryFeature);
                    break;
                default:
                    mixed.Add(geometryFeature);
                    break;
            }
        }

        AddLayer(map, "面", polygons, CreatePolygonStyle());
        AddLayer(map, "线", lines, CreateLineStyle());
        AddLayer(map, "点", points, CreatePointStyle());
        AddLayer(map, "混合几何", mixed, CreateMixedStyle());

        _selectionLayer = new MemoryLayer("选中要素")
        {
            Features = Array.Empty<MapsuiFeature>(),
            Style = CreateSelectionStyle(),
        };
        map.Layers.Add(_selectionLayer);

        _control.Map = map;
        map.Tapped += OnMapTapped;

        FitToExtent();
    }

    /// <summary>同步选中高亮；-1 表示清除。</summary>
    public void SetSelectedIndex(int index)
    {
        if (_scene is null || _selectionLayer is null)
            return;

        if (index >= 0 && index < _scene.Features.Count)
        {
            var geometry = _scene.Features[index].Geometry;
            _selectionLayer.Features = geometry is null || geometry.IsEmpty
                ? Array.Empty<MapsuiFeature>()
                : new[] { new GeometryFeature(geometry) };
        }
        else
        {
            _selectionLayer.Features = Array.Empty<MapsuiFeature>();
        }

        _selectionLayer.DataHasChanged();
    }

    /// <summary>适应数据范围；视口尚未布局时直接返回，等尺寸变化再重试。</summary>
    public void FitToExtent()
    {
        if (_disposed || _scene is null) return;

        var bounds = _control.Bounds;
        if (bounds.Width <= 0 || bounds.Height <= 0)
            return;

        // Map 是运行时新赋给 MapControl 的，内部 _mapControlScreenSize 记录的是上一个 Map 的尺寸；
        // 这里按控件当前尺寸同步一次，避免拿旧视口算出错误的缩放（表现为几何被裁切）。
        _control.Map.Navigator.SetSize(bounds.Width, bounds.Height);
        _control.Map.Navigator.ZoomToBox(ToMRect(_scene.Bounds), MBoxFit.Fit, 0);
    }

    public void ZoomIn() => _control.Map.Navigator.ZoomIn();

    public void ZoomOut() => _control.Map.Navigator.ZoomOut();

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        _control.SizeChanged -= OnControlSizeChanged;
        _control.PointerPressed -= OnUserPointerPressed;
        _control.PointerWheelChanged -= OnUserPointerWheelChanged;
        UnsubscribeMap();
        _control.Map.Dispose();
    }

    private void OnControlSizeChanged(object? sender, SizeChangedEventArgs e)
    {
        // 预览窗口是 SizeToContent：属性表出现/窗口收缩会在首次 fit 之后继续改变地图尺寸。
        // 用户尚未操作地图时持续跟随尺寸重新适应，用户一旦拖拽/滚轮就交还视图控制权。
        if (_autoFit)
            FitToExtent();
    }

    private void OnUserPointerPressed(object? sender, PointerPressedEventArgs e) => _autoFit = false;

    private void OnUserPointerWheelChanged(object? sender, PointerWheelEventArgs e) => _autoFit = false;

    private void UnsubscribeMap()
    {
        _control.Map.Tapped -= OnMapTapped;
    }

    private void OnMapTapped(object? sender, MapEventArgs e)
    {
        if (e.GestureType != GestureType.SingleTap)
            return;

        _selectionChanged(HitTest(e.WorldPosition));
    }

    private int HitTest(MPoint world)
    {
        if (_scene is null) return -1;

        var resolution = _control.Map.Navigator.Viewport.Resolution;
        var tolerance = Math.Max(resolution, 1e-9) * 6;
        var point = s_geometryFactory.CreatePoint(new Coordinate(world.X, world.Y));
        var coordinate = new Coordinate(world.X, world.Y);

        for (var i = _scene.Features.Count - 1; i >= 0; i--)
        {
            var geometry = _scene.Features[i].Geometry;
            if (geometry is null || geometry.IsEmpty) continue;

            var envelope = geometry.EnvelopeInternal.Copy();
            envelope.ExpandBy(tolerance);
            if (!envelope.Contains(coordinate)) continue;

            try
            {
                if (geometry.Distance(point) <= tolerance)
                    return i;
            }
            catch (Exception)
            {
                // 坏几何不参与命中测试，但不影响其他要素
            }
        }

        return -1;
    }

    private static void AddLayer(Map map, string name, List<MapsuiFeature> features, IStyle style)
    {
        if (features.Count == 0) return;

        map.Layers.Add(new MemoryLayer(name)
        {
            Features = features,
            Style = style,
        });
    }

    private static VectorStyle CreatePolygonStyle() => new()
    {
        Fill = new Brush(new Color(37, 99, 235, 64)),
        Outline = new Pen { Color = new Color(37, 99, 235), Width = 1.5 },
    };

    private static VectorStyle CreateLineStyle() => new()
    {
        Fill = null,
        Line = new Pen { Color = new Color(14, 165, 233), Width = 1.5 },
        Outline = new Pen { Color = new Color(14, 165, 233), Width = 1.5 },
    };

    private static SymbolStyle CreatePointStyle() => new()
    {
        SymbolType = SymbolType.Ellipse,
        SymbolScale = 0.22,
        Fill = new Brush(new Color(245, 158, 11)),
        Outline = new Pen { Color = new Color(245, 158, 11), Width = 1 },
    };

    private static IStyle CreateMixedStyle()
    {
        var styles = new StyleCollection();
        styles.Styles.Add(CreatePolygonStyle());
        styles.Styles.Add(CreateLineStyle());
        styles.Styles.Add(CreatePointStyle());
        return styles;
    }

    private static IStyle CreateSelectionStyle()
    {
        var styles = new StyleCollection();
        styles.Styles.Add(new VectorStyle
        {
            Fill = new Brush(new Color(239, 68, 68, 64)),
            Outline = new Pen { Color = new Color(239, 68, 68), Width = 3 },
            Line = new Pen { Color = new Color(239, 68, 68), Width = 3 },
        });
        styles.Styles.Add(new SymbolStyle
        {
            SymbolType = SymbolType.Ellipse,
            SymbolScale = 0.3,
            Fill = new Brush(new Color(239, 68, 68)),
            Outline = new Pen { Color = Color.White, Width = 1.5 },
        });
        return styles;
    }

    /// <summary>退化范围（单点/单线）向外扩一点，避免 ZoomToBox 算出非法分辨率。</summary>
    private static MRect ToMRect(Envelope bounds)
    {
        var width = bounds.MaxX - bounds.MinX;
        var height = bounds.MaxY - bounds.MinY;
        var padX = Math.Max(width * 0.05, Math.Max(Math.Abs(bounds.MinX), 1) * 1e-6);
        var padY = Math.Max(height * 0.05, Math.Max(Math.Abs(bounds.MinY), 1) * 1e-6);

        return new MRect(
            bounds.MinX - padX,
            bounds.MinY - padY,
            bounds.MaxX + padX,
            bounds.MaxY + padY);
    }

    private static PaintKind Classify(Geometry geometry) => geometry switch
    {
        Point or MultiPoint => PaintKind.Point,
        LineString or MultiLineString => PaintKind.Line,
        Polygon or MultiPolygon => PaintKind.Polygon,
        GeometryCollection collection => ClassifyCollection(collection),
        _ => PaintKind.Mixed,
    };

    private static PaintKind ClassifyCollection(GeometryCollection collection)
    {
        var kinds = new HashSet<PaintKind>();
        foreach (var child in collection.Geometries)
        {
            var kind = Classify(child);
            if (kind == PaintKind.Mixed) return PaintKind.Mixed;
            kinds.Add(kind);
        }

        return kinds.Count == 1 ? kinds.First() : PaintKind.Mixed;
    }

    private enum PaintKind
    {
        Point,
        Line,
        Polygon,
        Mixed,
    }
}

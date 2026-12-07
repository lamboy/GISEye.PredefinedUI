using System;
using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Mapsui.UI.Avalonia;

namespace GISEye.PredefinedUI.Previews.Vectors;

/// <summary>
/// 矢量预览视图：Mapsui 地图由 <see cref="VectorMapPresenter"/> 建立，
/// 视图只负责把 VM 的场景/选中状态与地图控件接线，以及工具栏按钮转发。
/// </summary>
public partial class VectorPreviewView : UserControl
{
    private readonly VectorMapPresenter _presenter;
    private VectorPreviewViewModel? _viewModel;

    public VectorPreviewView()
    {
        InitializeComponent();

        _presenter = new VectorMapPresenter(
            this.FindControl<MapControl>("Map")!,
            OnMapSelectionChanged);

        DataContextChanged += OnDataContextChanged;
        DetachedFromVisualTree += OnDetachedFromVisualTree;

        Attach(DataContext as VectorPreviewViewModel);
    }

    private void OnDataContextChanged(object? sender, EventArgs e)
        => Attach(DataContext as VectorPreviewViewModel);

    private void Attach(VectorPreviewViewModel? viewModel)
    {
        if (ReferenceEquals(_viewModel, viewModel)) return;

        if (_viewModel is not null)
            _viewModel.PropertyChanged -= OnViewModelPropertyChanged;

        _viewModel = viewModel;
        if (_viewModel is null) return;

        _viewModel.PropertyChanged += OnViewModelPropertyChanged;

        // 场景可能在视图挂上 DataContext 之前就已加载完成
        if (_viewModel.Scene is { } scene)
        {
            _presenter.SetScene(scene);
            _presenter.SetSelectedIndex(_viewModel.SelectedFeatureIndex);
        }
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (_viewModel is null) return;

        switch (e.PropertyName)
        {
            case nameof(VectorPreviewViewModel.Scene):
                _presenter.SetScene(_viewModel.Scene);
                _presenter.SetSelectedIndex(_viewModel.SelectedFeatureIndex);
                break;
            case nameof(VectorPreviewViewModel.SelectedFeatureIndex):
                _presenter.SetSelectedIndex(_viewModel.SelectedFeatureIndex);
                break;
        }
    }

    private void OnMapSelectionChanged(int index)
    {
        if (_viewModel is not null)
            _viewModel.SelectedFeatureIndex = index;
    }

    private void OnFitClick(object? sender, RoutedEventArgs e) => _presenter.FitToExtent();

    private void OnZoomInClick(object? sender, RoutedEventArgs e) => _presenter.ZoomIn();

    private void OnZoomOutClick(object? sender, RoutedEventArgs e) => _presenter.ZoomOut();

    private void OnDetachedFromVisualTree(object? sender, VisualTreeAttachmentEventArgs e)
    {
        DataContextChanged -= OnDataContextChanged;
        DetachedFromVisualTree -= OnDetachedFromVisualTree;

        if (_viewModel is not null)
            _viewModel.PropertyChanged -= OnViewModelPropertyChanged;
        _viewModel = null;

        _presenter.Dispose();
    }
}

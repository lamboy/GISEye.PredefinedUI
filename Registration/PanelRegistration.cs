using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Extensions.DependencyInjection;
using GISEye.Core;
using GISEye.PredefinedUI.Abstractions;
using GISEye.PredefinedUI.Panels;
using GISEye.PredefinedUI.Panels.Mortgage;
using GISEye.PredefinedUI.Previews;
using GISEye.PredefinedUI.Previews.Images;
using GISEye.PredefinedUI.Previews.Markdowns;
using GISEye.PredefinedUI.Previews.Text;
using GISEye.PredefinedUI.Previews.Vectors;
using LiveChartsCore;
using LiveChartsCore.SkiaSharpView;

namespace GISEye.PredefinedUI.Registration;

/// <summary>
/// GISEye.PredefinedUI 面板系统的唯一公开类。承担四类角色：
/// 1. <see cref="RegisterBuiltInPanels"/>：GISEye 启动时一次性调用，初始化 LiveCharts 并注册内置面板/预览器的 DI 与工厂；
/// 2. <see cref="RegisterProvider"/> / <see cref="RegisterValuePreviewer"/>：第三方扩展的注册入口；
/// 3. <see cref="CreatePanel"/>：GISEye.ToolExplorerViewModel 按 hint 查表并创建面板 VM；
/// 4. <see cref="CreateValuePreviewer"/>：工具参数/运行历史按文件路径创建参数值预览 VM。
/// </summary>
/// <remarks>
/// <para>本类同时维护 <see cref="ViewModelToViewMapping"/>：仅包含 PredefinedUI 内置/插件注册的
/// 面板 VM→View 映射，供 <c>GISEye.ViewLocator</c> 在主项目 <c>DIExtensions.ViewModelAndViewTypeMapping</c>
/// 未命中时作为兜底查询。两份映射并存而非合并，原因：<c>DIExtensions</c> 在 GISEye 中维护
/// 主应用 VM 映射；PredefinedUI 不引用 GISEye，自然无法更新主项目那份静态字典。</para>
/// </remarks>
public static class PanelRegistration
{
    /// <summary>
    /// 值预览器的注册键：与 <see cref="RegisterValuePreviewer"/> 配套。
    /// Value 是预览器种类名（<c>markdown</c> / <c>image</c> / <c>vector</c> / <c>text</c> …），
    /// 每个预览器自带路径匹配规则，避免把扩展名清单集中到一处。
    /// </summary>
    public const string ValuePreviewerKey = "ValuePreviewer";

    // 内部工厂表：(HintKey, HintValue) → 给定 session + hints，返回面板 VM。
    private static readonly Dictionary<(string Key, string Value),
        Func<IPanelSession, IReadOnlyDictionary<string, string>, IPanelViewModelBase?>> _factories = new();

    // 演示来源表：(HintKey, HintValue) → 多个演示来源（静态用例 / 真实算法等），供 Demo 宿主切换。
    private static readonly Dictionary<(string Key, string Value), IReadOnlyList<PanelDemoProvider>> _demoProviders = new();

    // VM → View 映射（仅 PredefinedUI 注册的面板）。
    private static readonly Dictionary<Type, Type> _viewModelToViewMapping = new();

    /// <summary>值预览器条目：注册键 + 种类名 + 路径匹配 + 工厂。</summary>
    private sealed record ValuePreviewerEntry(
        string Key,
        string Value,
        Func<string, bool> CanPreview,
        Func<ValuePreviewRequest, IPanelViewModelBase?> Factory);

    /// <summary>
    /// 值预览器表。**有序**：按注册顺序解析、首个命中的生效（通用兜底必须最后注册）。
    /// 与面板表分开维护，因为预览没有 <see cref="IPanelSession"/>——
    /// 硬造一个假会话会让每个预览 VM 都背上执行语义。
    /// <para>写入采用"整体替换快照"：注册通常只发生在启动期，但测试/插件可能在运行期注册，
    /// 枚举过程中遇到集合修改会直接抛异常。</para>
    /// </summary>
    private static volatile ValuePreviewerEntry[] _valuePreviewers = Array.Empty<ValuePreviewerEntry>();
    private static readonly object _valuePreviewerGate = new();

    /// <summary>外部读取 VM → View 映射（GISEye.ViewLocator 用作兜底查询）。</summary>
    public static IReadOnlyDictionary<Type, Type> ViewModelToViewMapping => _viewModelToViewMapping;

    /// <summary>
    /// GISEye.App 启动时调用一次；初始化 LiveCharts 并注册内置面板的 DI 与工厂。
    /// </summary>
    public static void RegisterBuiltInPanels(IServiceCollection services)
    {
        // 配置 LiveCharts 使用 SkiaSharp；由拥有图表面板的预置 UI 负责初始化，宿主无需重复调用。
        LiveCharts.Configure(config =>
            config.UseDefaults());

        // 1. 内置面板 DI 注册（View + ViewModel 一对一绑定）。
        services.AddTransient<MortgagePanelView>();
        services.AddTransient<MortgagePanelViewModel>();
        _viewModelToViewMapping[typeof(MortgagePanelViewModel)] = typeof(MortgagePanelView);

        // 2. 内置面板工厂注册（直接 lambda，无需单独的 Provider 类）。
        RegisterProvider(
            ToolUIHints.PanelHint,
            "mortgage",
            (session, hints) => new MortgagePanelViewModel(session, hints),
            demos: new[]
            {
                new PanelDemoProvider("演示用例（静态）", MortgageCaseDemo.CreateSession),
                new PanelDemoProvider("真实算法", MortgageAlgorithmDemo.CreateSession),
            });

        // 3. 参数值预览器：View 进 DI（ViewLocator 按 View 类型解析），VM 由工厂按请求创建。
        //    注册顺序即匹配优先级：Markdown/图片先命中，纯文本白名单兜底最后。
        services.AddTransient<MarkdownPreviewView>();
        services.AddTransient<ImagePreviewView>();
        services.AddTransient<VectorPreviewView>();
        services.AddTransient<TextPreviewView>();
        _viewModelToViewMapping[typeof(MarkdownPreviewViewModel)] = typeof(MarkdownPreviewView);
        _viewModelToViewMapping[typeof(ImagePreviewViewModel)] = typeof(ImagePreviewView);
        _viewModelToViewMapping[typeof(VectorPreviewViewModel)] = typeof(VectorPreviewView);
        _viewModelToViewMapping[typeof(TextPreviewViewModel)] = typeof(TextPreviewView);

        RegisterValuePreviewer(PreviewKinds.Markdown, PreviewKinds.IsMarkdown,
            request => new MarkdownPreviewViewModel(request));
        RegisterValuePreviewer(PreviewKinds.Image, PreviewKinds.IsImage,
            request => new ImagePreviewViewModel(request));
        RegisterValuePreviewer(PreviewKinds.Vector, PreviewKinds.IsVector,
            request => new VectorPreviewViewModel(request));
        RegisterValuePreviewer(PreviewKinds.Text, PreviewKinds.IsText,
            request => new TextPreviewViewModel(request));
    }

    /// <summary>
    /// 注册单个面板工厂；插件扩展点。
    /// </summary>
    /// <param name="demos">
    /// 可选的演示来源列表（通常由面板同目录的 <c>XxxPanelDemo.cs</c> 提供），
    /// Demo 宿主可经 <see cref="GetDemoProviders"/> 枚举切换“静态用例 / 真实算法”等模式。
    /// </param>
    public static void RegisterProvider(
        string key,
        string value,
        Func<IPanelSession, IReadOnlyDictionary<string, string>, IPanelViewModelBase?> factory,
        IReadOnlyList<PanelDemoProvider>? demos = null)
    {
        if (factory == null) throw new ArgumentNullException(nameof(factory));
        _factories[(key, value)] = factory;
        if (demos is { Count: > 0 })
            _demoProviders[(key, value)] = demos;
    }

    /// <summary>取该 hint 注册的演示来源列表；未注册 → 空列表。</summary>
    public static IReadOnlyList<PanelDemoProvider> GetDemoProviders(string key, string value)
        => _demoProviders.TryGetValue((key, value), out var demos)
            ? demos
            : Array.Empty<PanelDemoProvider>();

    /// <summary>创建该 hint 的默认演示会话（列表首个来源）；未注册 → null。</summary>
    public static IPanelSession? CreateDemoSession(string key, string value)
    {
        IReadOnlyList<PanelDemoProvider> demos = GetDemoProviders(key, value);
        return demos.Count > 0 ? demos[0].CreateSession() : null;
    }

    /// <summary>
    /// 是否存在该 hint 对应的面板工厂。
    /// 供界面决定是否显示"自定义面板"入口（工具声明了 hint 但没有 Provider 时不显示）。
    /// </summary>
    public static bool HasPanel(string key, string value)
        => !string.IsNullOrEmpty(value) && _factories.ContainsKey((key, value));

    /// <summary>
    /// 已注册的面板 hint 值（去重、排序）。供数据驱动的 UI（如工作流设置）列出可选面板；
    /// 不返回工厂，调用方仍通过 <see cref="HasPanel"/> / <see cref="CreatePanel"/> 使用。
    /// </summary>
    public static IReadOnlyList<string> GetPanelHints(string key = ToolUIHints.PanelHint)
        => _factories.Keys
            .Where(pair => string.Equals(pair.Key, key, StringComparison.Ordinal))
            .Select(pair => pair.Value)
            .Distinct(StringComparer.Ordinal)
            .OrderBy(value => value, StringComparer.Ordinal)
            .ToList();

    /// <summary>
    /// 注册一个参数值预览器；插件扩展点，内置预览器在 <see cref="RegisterBuiltInPanels"/> 中注册。
    /// </summary>
    /// <param name="value">预览器种类名（如 <c>markdown</c>），用于解析结果标识与测试断言。</param>
    /// <param name="canPreview">该预览器认哪些路径；解析按注册顺序、首个命中生效。</param>
    /// <param name="factory">按请求创建预览 VM；返回 null 表示放弃本次预览。
    /// VM 必须实现 <see cref="IToolPanel"/>（现成的自定义页面窗口宿主按此契约接收）。</param>
    public static void RegisterValuePreviewer(
        string value,
        Func<string, bool> canPreview,
        Func<ValuePreviewRequest, IPanelViewModelBase?> factory)
    {
        if (string.IsNullOrWhiteSpace(value)) throw new ArgumentException("Previewer value is empty.", nameof(value));
        ArgumentNullException.ThrowIfNull(canPreview);
        ArgumentNullException.ThrowIfNull(factory);

        lock (_valuePreviewerGate)
            _valuePreviewers = [.. _valuePreviewers, new ValuePreviewerEntry(ValuePreviewerKey, value, canPreview, factory)];
    }

    /// <summary>
    /// 按路径解析预览器种类；未命中返回 false。
    /// 界面据此决定是否显示预览入口——与 <see cref="CreateValuePreviewer"/> 用同一套判定，
    /// 保证"有按钮就一定能打开"。
    /// </summary>
    public static bool TryResolveValuePreviewer(string? path, out string value)
    {
        value = "";
        if (string.IsNullOrWhiteSpace(path)) return false;

        foreach (var entry in _valuePreviewers)
        {
            if (entry.CanPreview(path))
            {
                value = entry.Value;
                return true;
            }
        }
        return false;
    }

    /// <summary>创建路径对应的预览 VM；未注册或工厂返回 null 时返回 null。</summary>
    public static IPanelViewModelBase? CreateValuePreviewer(ValuePreviewRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (string.IsNullOrWhiteSpace(request.Path)) return null;

        foreach (var entry in _valuePreviewers)
        {
            if (entry.CanPreview(request.Path))
                return entry.Factory(request);
        }
        return null;
    }

    /// <summary>按 hint 查表，返回对应面板 VM；未命中 → null（调用方自行决定提示或退回默认流程）。</summary>
    public static IPanelViewModelBase? CreatePanel(
        string key,
        string value,
        IReadOnlyDictionary<string, string> hints,
        IPanelSession session)
    {
        if (_factories.TryGetValue((key, value), out var factory))
            return factory(session, hints);
        return null;
    }
}

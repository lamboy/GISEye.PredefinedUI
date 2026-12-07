# GISEye.PredefinedUI

GISEye 的自定义面板 UI 库：面板 View / ViewModel、参数绑定、`panel_hint` 注册表、参数值预览器（Markdown / 图片 / 文本 / 矢量），以及脱离 GISEye 宿主独立调试面板用的演示数据机制。

演示数据位于各面板目录下（如 `Panels/Mortgage/MortgageCaseDemo.cs`），支持两种模式：

- **演示用例（静态）**：只提供输入/输出样例值与匹配规则，不执行算法；
- **真实算法**：重写 `PanelDemoSession.UpdateArguments`（参数联动）和 `Execute`（算法），输入变化时真实重算。

## 环境要求

- .NET 10 SDK
- Avalonia 12.0.3
- GISEye.Core

## GISEye.Core 引用

项目会按以下优先级自动解析 `GISEye.Core`：

1. 被复制进 GISEye 子树（`src/GISEye.PredefinedUI`）时，使用兄弟项目 `..\GISEye.Core`；
2. 独立检出且本机存在 `..\GISEye\src\GISEye.Core` 时，引用本地源码；
3. 以上都不存在时，回退到 NuGet 包 `GISEye.Core`（浮动版本，取最新稳定版）。

本地 GISEye 检出不在默认位置时，可用环境变量覆盖：

```bash
set GISEyeRoot=D:\path\to\GISEye
```

或直接构建时传入：

```bash
dotnet build GISEye.PredefinedUI.csproj -p:GISEyeRoot=D:\path\to\GISEye
```

## 构建

```bash
# 类库
dotnet build GISEye.PredefinedUI.csproj

# Demo 宿主
dotnet build samples/GISEye.PredefinedUI.Demo/GISEye.PredefinedUI.Demo.csproj
```

## 运行 Demo

```bash
dotnet run --project samples/GISEye.PredefinedUI.Demo
```

Demo 顶部工具条右侧的“眼睛”按钮打开**参数值预览演示**：

- **Markdown**：用 MarkView 的原生控件渲染（默认主题），支持表格、任务列表、代码块等；HTML 不执行（块级跳过、行内标签忽略），图片与外链不加载；
- **图片**：解码后按原始尺寸显示，超出窗口时可滚动；
- **文本**：白名单扩展名的只读文本，可选中复制；
- **矢量**：Mapsui 地图渲染点/线/面，拖拽平移、滚轮缩放、适应窗口；点选要素与属性表（前 200 行）联动；支持 Shapefile（含 `.dbf` 中文属性与 `.prj` 坐标系标签）与 FlatGeobuf；按原始坐标绘制，不做重投影；
- **缺失文件**：演示预览失败时的提示（预览是只读行为，不影响参数值）。

样例文件位于 `samples/GISEye.PredefinedUI.Demo/PreviewSamples/`，构建时复制到输出目录。GeoJSON 暂未接入矢量渲染（缺少 AOT 安全的解析器），`.json` / `.geojson` 仍按文本预览。

预览器按扩展名注册（`PanelRegistration.RegisterValuePreviewer`），解析顺序即注册顺序：
`markdown` → `image` → `vector` → `text`（白名单兜底）。

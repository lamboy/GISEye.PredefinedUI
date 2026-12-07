# 参数值预览演示

这是 **Markdown 预览器** 的样例文件：参数值是 `.md` 文件时，预览入口会用
`MarkdownPreviewViewModel` 把它渲染成只读文档。

## 行内样式

**粗体**、*斜体*、***粗斜体***、~~删除线~~、`行内代码`，以及一个
[链接](https://github.com/lamboy/GISEye.PredefinedUI)。

## 列表

- 无序项一
- 无序项二
  - 嵌套项
- [x] 已完成的复选框
- [ ] 未完成的复选框

1. 有序项一
2. 有序项二

## 引用

> 预览是只读行为：不持有工具会话、不回写参数值，也不执行任何 HTML 或脚本。

## 代码

```csharp
var viewModel = PanelRegistration.CreateValuePreviewer(
    new ValuePreviewRequest(path, "输入文件"));
```

## 表格

| 预览器 | 扩展名 | 说明 |
|---|---|---|
| markdown | `.md` / `.markdown` | 渲染为文档（本页） |
| image | `.png` / `.jpg` / `.bmp` … | 解码显示 |
| text | `.txt` / `.json` / `.cs` … | 只读文本 |

---

HTML 不参与渲染：块级 HTML 整段跳过，行内标签只保留文字（`<br>` 除外）：

<div class="demo">这段内容不会显示</div>

行内的 <kbd>Ctrl</kbd> 只显示为文字 Ctrl。

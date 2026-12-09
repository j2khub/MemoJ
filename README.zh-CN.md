<p align="center"><img src="src/MemoJ/Assets/MemoJ_preview.png" width="96" alt="MemoJ 图标"></p>

<h1 align="center">MemoJ</h1>

<p align="center"><b>贴在 Windows 桌面上的轻量便签</b><br>
始终置顶，便签以 Markdown 文件保存在本机。无需账号，不上云。</p>

<p align="center">
  <img alt="Windows 10/11" src="https://img.shields.io/badge/Windows-10%20%7C%2011-0078D4?logo=windows&logoColor=white">
  <img alt=".NET 8 WPF" src="https://img.shields.io/badge/.NET%208-WPF-512BD4?logo=dotnet&logoColor=white">
  <img alt="无外部依赖" src="https://img.shields.io/badge/NuGet%20dependencies-0-2ea44f">
  <a href="LICENSE"><img alt="MIT 许可证" src="https://img.shields.io/badge/license-MIT-blue"></a>
</p>

<p align="center"><a href="README.md">English</a> · <a href="README.ko.md">한국어</a> · <a href="README.ja.md">日本語</a> · <b>简体中文</b></p>

<p align="center"><img src="docs/images/hero.png" width="860" alt="桌面上的 MemoJ 便签：清单、Markdown 格式、提醒和折叠的便签"></p>

## 为什么做 MemoJ

为了记一句话而切换到另一个应用，会打断手头的工作。MemoJ 让便签一直留在桌面上，随 Windows 启动，不打扰你的工作。

- **轻量**: 桌面上摆满便签，内存也只有 60–70 MB 左右。第一版的 439 MB 已降到启动时的 57 MB（见[为什么这么轻](#为什么这么轻)）。
- **数据归你**: 每条便签就是程序旁边的一个 `.md` 文件。复制 `data` 文件夹，便签就跟着走。
- **输入快**: 输入 `[ ]` 即变成复选框。点击已排版的便签，可以直接从那一行开始编辑。

## 功能

| 功能 | 说明 |
|---|---|
| **桌面便签** | 始终置顶、调色板、透明度、折叠到标题栏、贴边吸附 |
| **文本与清单** | `[ ]` 自动变成复选框，点击即可勾选 |
| **Markdown 显示** | 不在编辑时，按格式显示标题、粗体、列表、复选框、`代码`、删除线和链接 |
| **提醒** | 每条便签单独提醒，可设一次或按天、周、月重复 |
| **便签管理窗口** | 卡片 / 列表视图、颜色筛选、搜索、回收站恢复、备份与还原 |
| **应用内缩放** | 不改动 Windows 缩放设置，只把 MemoJ 调到 100 / 110 / 125 / 150% |
| **主题** | 跟随 Windows、浅色、深色 |
| **小功能** | 每条便签独立字号（Ctrl + 滚轮）、自定义全局快捷键、Ctrl + 点击打开链接、托盘图标、开机自启 |
| **按显示器布局记忆位置** | 无论是笔记本单屏还是外接显示器，便签都会回到该布局下上次放置的位置 |
| **崩溃恢复** | 一个小的守护进程会在意外退出后重新启动 MemoJ，正常关机或重启时不会触发 |

## 截图

<table>
  <tr>
    <td width="50%"><img src="docs/images/manager_light.png" alt="浅色主题的便签管理窗口，卡片视图与颜色筛选"></td>
    <td width="50%"><img src="docs/images/manager_dark.png" alt="深色主题的便签管理窗口"></td>
  </tr>
  <tr>
    <td align="center">便签管理窗口（浅色主题）</td>
    <td align="center">深色主题</td>
  </tr>
  <tr>
    <td colspan="2"><img src="docs/images/settings.png" alt="设置：开机自启、Markdown 显示、主题和应用内缩放"></td>
  </tr>
  <tr>
    <td colspan="2" align="center">设置（含应用内缩放）</td>
  </tr>
</table>

> 目前界面语言为韩语。便签内容可以使用任何语言。

## 便签就是普通文件

便签保存在 `MemoJ.exe` 旁边的 `data/notes/` 中，每条便签一个 Markdown 文件，开头带一小段 YAML 头（以下为节选）：

```markdown
---
id: s3shop
color: "#FFD1DC"
x: 670
y: 70
w: 255
h: 250
alwaysOnTop: true
reminderAt: 2026-12-10T18:30:00+09:00
---
Groceries
- [ ] Oat milk
- [x] Apples
```

设置保存在 `data/settings.json`。没有账号、同步或使用数据收集。

## 安装

支持 Windows 10 / 11。

| 版本 | 大小 | 运行条件 |
|---|---|---|
| 独立版 | 约 70 MB | 无，直接运行 `MemoJ.exe` |
| 轻量版 | 约 0.5 MB | [.NET 8 桌面运行时](https://dotnet.microsoft.com/download/dotnet/8.0) |

两个版本都可以按下面的方法构建。程序没有代码签名，首次运行时 SmartScreen 可能会提示警告（更多信息 → 仍要运行）。

## 从源码构建

需要 [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)。

```powershell
# 开发版。使用仓库根目录的 data/，可以与已安装的 MemoJ 同时运行。
dotnet build src\MemoJ\MemoJ.csproj -c Debug

# 独立版（单个 exe）
dotnet publish src\MemoJ\MemoJ.csproj -c Release

# 轻量版（单个 exe，需要 .NET 8 桌面运行时）
dotnet publish src\MemoJ\MemoJ.csproj -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -p:EnableCompressionInSingleFile=false -o publish
```

只使用 WPF 和用于托盘图标的 WinForms，没有任何 NuGet 包。

## 为什么这么轻

第一版构建大约占用 439 MB 内存。分析后发现，原因并不在便签本身。使用硬件渲染时，WPF 在集成显卡上会为每台显示器映射约 61 MB 的渲染缓冲区，所以接的屏幕越多，占用越大。便签是静态界面，因此 MemoJ 把进程切换为软件渲染（`RenderOptions.ProcessRenderMode = SoftwareOnly`）。外观没有变化，启动时内存降到 57 MB。出于同样的原因，没有使用阴影和半透明背景。

守护进程是为了应对一个已知的 WPF 缺陷：韩语输入法（TSF）的文本查询可能在 `TextBoxView` 内触发 `FailFast`（[dotnet/wpf#11460](https://github.com/dotnet/wpf/issues/11460)）。应用内部无法捕获它，所以由一个 5 MB 的独立进程负责重新启动 MemoJ。停止输入 600 ms 后会自动保存，因此崩溃时最多只会丢失这段时间内的输入。

## 项目文档

以韩语编写。

- [RELEASE_NOTES.md](RELEASE_NOTES.md): 各版本更新内容
- [PRD.md](PRD.md): 产品需求文档
- [changelog/](changelog/): 按日期的开发记录

## 许可证

[MIT](LICENSE) © 2026 Jacob

<div align="center">
  <img src="Assets/halo-icon.png" alt="光屿 / Halo" width="116" height="116" />
  <h1>光屿 · Halo</h1>
  <p><strong>Windows 极简窗口专注变暗工具（对标 macOS HazeOver）</strong></p>
  <p>A cozy, native Windows 10/11 focus-dimming utility with Cream Journal &amp; Classic Dark dual themes.</p>
  <p>
    <a href="https://github.com/OOaa-eeaa/Halo/releases/latest">
      <img src="https://img.shields.io/github/v/release/OOaa-eeaa/Halo?label=Download&color=FCD985&style=flat-square" alt="Latest Release" />
    </a>
    <a href="https://github.com/OOaa-eeaa/Halo/releases">
      <img src="https://img.shields.io/github/downloads/OOaa-eeaa/Halo/total?label=Downloads&color=FCD985&style=flat-square" alt="Total Downloads" />
    </a>
    <img src="https://img.shields.io/badge/Platform-Windows%2010%20%2F%2011-0078D6?style=flat-square" alt="Platform" />
    <img src="https://img.shields.io/badge/.NET-8.0%20WPF-512BD4?style=flat-square" alt=".NET 8" />
    <img src="https://img.shields.io/badge/Language-%E7%AE%80%E4%BD%93%E4%B8%AD%E6%96%87%20%7C%20English-60CDFF?style=flat-square" alt="Bilingual" />
    <a href="LICENSE">
      <img src="https://img.shields.io/badge/License-MIT-green?style=flat-square" alt="MIT License" />
    </a>
  </p>
  <p><strong>简体中文</strong> &nbsp;|&nbsp; <a href="README_EN.md">English</a></p>
</div>

---

## 快速下载 / Download

前往 **[Releases 页面](https://github.com/OOaa-eeaa/Halo/releases/latest)** 直接下载开箱即用的单文件程序：

| 版本 | 文件名 | 大小 | 说明 |
| --- | --- | --- | --- |
| **独立免环境版（推荐）** | [`Halo-win-x64-standalone.exe`](https://github.com/OOaa-eeaa/Halo/releases/latest/download/Halo-win-x64-standalone.exe) | ~69 MB | 内置 .NET 8 Desktop Runtime，任何 Win10/Win11 电脑双击即用 |
| **轻量单文件版** | [`Halo.exe`](https://github.com/OOaa-eeaa/Halo/releases/latest/download/Halo.exe) | ~0.7 MB | 极简体积，需系统已安装 [.NET 8 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/8.0) |

---

## 演示视频 / Demo

https://github.com/user-attachments/assets/dba8878d-c2b8-45d3-a851-47089d3c6faa

<sub>Demo BGM: Music by AudioCoffee (https://www.audiocoffee.net/)</sub>

---

## 界面预览 / Preview

<div align="center">
  <img src="Assets/preview-card.png" alt="光屿 Halo 主控制卡片（奶油治愈风）" width="290" />
  &nbsp;&nbsp;
  <img src="Assets/preview-settings.png" alt="光屿 Halo 无边框进阶设置（双主题热切换）" width="440" />
</div>

---

## 核心功能 / Features

### 1. 窗口变暗引擎与视觉系统
- **点击完全穿透**：基于 `SetWinEventHook` 监听前景焦点，遮罩层注入 `WS_EX_LAYERED | WS_EX_TRANSPARENT | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE`，鼠标穿透、不抢焦点、不出现在任务栏与 `Alt+Tab`。
- **丝滑过渡动画**：支持 3 档淡入淡出速度（快 `100ms` / 标准 `180ms` / 柔和 `280ms`），关闭最上层应用自动顺延高亮下层窗口或恢复桌面明亮。
- **智能高亮策略**：
  - **单窗口**：聚焦单个活动窗口，自动保护父子对话框及 WPS/Qt 临时筛选弹窗。
  - **双窗对照（Last 2）**：自动保留最近 2 个活动窗口同时高亮（适合浏览器/PDF + VS Code/Word 跨应用对照）。
  - **同应用**：联动高亮同一进程的所有可见窗口，并自动聚拢夹层窗口。
  - **钉住窗口（Pin）**：按 `Ctrl + Alt + P` 可随时将任意窗口钉住常亮。
- **色彩与视觉增强**：
  - 4 个氛围预设卡片（🌙 晚安好梦 / 🕯️ 暖灯书房 / 🫐 蓝莓夜空 / 🎨 自定义色）+ 最多 **8 个自定义色卡**（全色域 2D 色盘 + 动态明暗条 + 实时背景预览，左键应用、右键删除）。
  - **跟随系统昼夜主题**：自动监听 Windows 浅色/深色模式，为白天与夜间保存独立的暗度与颜色预设。
  - **DWM 背景微模糊**：基于 `SetWindowCompositionAttribute` 提供可选轻度毛玻璃背景模糊。

### 2. 多显示器深度适配（Per-Monitor DPI Aware v2）
- **全局聚焦模式（默认）**：仅高亮当前激活窗口（组），其余屏幕全部变暗。
- **多屏独立模式**：每块屏幕各自保留一个最后激活窗口高亮。
- **仅主屏模式**：仅在主显示器生效，副屏不施加遮罩。

### 3. 极速调光、手势与自定义快捷键

| 默认快捷键 | 功能说明 |
| --- | --- |
| `Ctrl + Alt + D` | 一键开关专注变暗 |
| `Ctrl + Alt + Space` | **按住偷看（Peek）**：按住瞬间透明，松手立刻恢复变暗 |
| `Ctrl + Alt + P` | **钉住 / 取消钉住当前窗口**：跨应用常亮对照 |
| `Ctrl + Alt + 滚轮 / 触控板双指上下滑` | 无极调光（`0% ~ 95%`，可选 `5%` / `10%` 步进）+ 灵动岛胶囊 HUD |

> 所有全局快捷键均可在进阶设置页通过可视化圆角键帽重新录制。

### 4. 防误伤与智能休眠
- **截屏 / 录屏自动隐身（默认开启）**：基于 `SetWindowDisplayAffinity (WDA_EXCLUDEFROMCAPTURE)`，在 OBS 录屏、腾讯会议/Teams 共享屏幕或截图时遮罩自动隐身（Win10 2004+）。
- **两类白名单规则**：支持「聚焦时暂停变暗」（游戏/视频）与「始终保持高亮」（便签/PureRef/桌面歌词/画中画）双规则独立管理，并支持托盘右键一键忽略最近应用。
- **可选同时调暗任务栏**：夜间沉浸写作/阅读时可连同任务栏柔和变暗，点击依然完全穿透。
- **系统休眠唤醒 / 锁屏解锁自愈**：监听电源与会话事件，唤醒/解锁后自动重同步多屏遮罩并重建底层钩子。
- **拖拽自动透明 & 全屏休眠**：拖动窗口/文件自动淡出（带 `I-Beam` 划选文字防误触），全屏视频/游戏自动暂停。

### 5. 双主题热切换与中英双语
- **双主题实时热切换（无需重启）**：内置 **奶油光屿（Cream Halo，默认）** 与 **经典极简（Classic Minimal）** 两套完整主题，可在设置页通过可视化预览卡片一键切换。
- 无边框大圆角主控制卡片、灵动岛 HUD 调光胶囊、3 分页进阶设置窗、全色域无边框取色器与自定义圆角托盘右键菜单。
- 内置 **简体中文 / English** 实时切换（默认自动跟随系统语言），支持开机自启、JSON 配置自动防抖保存与一键导出/导入。

---

## 安全与隐私说明 / Security & Transparency

- **纯本地离线运行**：本程序**无任何联网请求、无数据采集、无遥测统计**，仅在本地读写 `%LocalAppData%\Halo\settings.json` 与可选的当前用户开机自启项。
- **公开云端构建**：GitHub Releases 中的所有二进制安装包均由 [GitHub Actions](.github/workflows/build-and-release.yml) 直接从本仓库公开源码自动编译、通过单元测试并附带 `SHA256SUMS.txt` 校验文件，非私下本地打包。
- **关于 Windows SmartScreen 提示**：由于个人开源项目暂未购买商业代码签名证书，首次运行未签名的 `.exe` 时 Windows 可能会弹出 SmartScreen 提醒；你也可以随时直接克隆源码在本地通过 `dotnet build` / `publish.ps1` 自行编译验证。

---

## 开源协议 / License

本项目基于 [MIT License](LICENSE) 开源。

---

## 编译与打包 / Build & Publish

环境要求：Windows 10 / 11 + **.NET 8 Desktop SDK**。

```powershell
# 调试运行 / Run in Debug
dotnet run --project Halo.csproj

# 运行单元测试 / Run Unit Tests
dotnet test Halo.sln -c Release

# 打包轻量单文件 Halo.exe（约 0.7 MB）
powershell -ExecutionPolicy Bypass -File .\publish.ps1

# 打包独立免环境单文件 Halo.exe（内置 .NET 8 Runtime，约 69 MB）
powershell -ExecutionPolicy Bypass -File .\publish.ps1 -SelfContained
```

---

## 项目结构 / Project Structure

```text
Halo/
├── .github/
│   └── workflows/
│       └── build-and-release.yml   # GitHub Actions 自动构建、测试与双版本 Release 发布
├── Assets/
│   ├── Halo.ico                    # 多分辨率透明圆角应用图标
│   ├── halo-icon.png               # 托盘与 README 高清图标资源
│   ├── preview-card.png            # 主控制卡片实景预览图
│   └── preview-settings.png        # 无边框进阶设置实景预览图
├── Core/
│   ├── DimmingEngine.cs            # 核心变暗调度器（多屏 Z-Order、双窗/钉住、任务栏遮罩、自愈）
│   ├── FullscreenDetector.cs       # 全屏应用自动休眠检测
│   ├── InputHookManager.cs         # 低级键盘/鼠标钩子（滚轮调光、Peek、Pin、划选防误触）
│   ├── MonitorManager.cs           # Per-Monitor DPI v2 多显示器枚举与热插拔监听
│   ├── WindowEventListener.cs      # SetWinEventHook 焦点、移动、销毁与拖拽监听
│   └── WindowInspector.cs          # 父子窗口链、WPS/Qt 弹窗保护、双白名单与窗口分析
├── Models/
│   ├── AppSettings.cs              # 全局配置模型（含昼夜预设、多色卡、双白名单、主题）
│   ├── Enums.cs                    # HighlightMode, MultiMonitorMode, AppLanguage, AppTheme
│   ├── HotkeyBinding.cs            # 全局快捷键与修饰键绑定模型
│   └── MonitorInfo.cs              # 物理显示器像素边界与工作区信息
├── Native/
│   ├── NativeConstants.cs          # Win32 / DWM / Hook / DisplayAffinity 常量
│   ├── NativeMethods.cs            # user32 / dwmapi / kernel32 P/Invoke 声明
│   ├── NativeStructs.cs            # RECT, MONITORINFOEX, ACCENT_POLICY, HOOK 结构体
│   └── WindowStylingHelper.cs      # Win10/11 标题栏与圆角样式辅助
├── Resources/
│   ├── Strings.zh-CN.xaml          # 简体中文动态资源字典
│   ├── Strings.en-US.xaml          # English 动态资源字典
│   └── Themes/
│       ├── CreamTheme.xaml         # 奶油光屿（Cream Halo）主题样式与自定义控件
│       └── ClassicTheme.xaml       # 经典极简（Classic Minimal）暗色主题样式
├── Services/
│   ├── LocalizationService.cs      # 中英双语毫秒级热切换服务
│   ├── SettingsService.cs          # JSON 防抖落盘、旧目录自动迁移与导入导出
│   ├── StartupService.cs           # 开机自启注册表管理
│   ├── ThemeManager.cs             # 双主题热切换管理器
│   ├── ThemeService.cs             # Windows 浅色/深色系统主题监听
│   └── TrayIconService.cs          # 系统托盘图标与悬停状态管理
├── Views/
│   ├── ColorPickerDialog.xaml/.cs  # 全色域 2D 色盘 + 动态明暗条 + 实时背景预览取色器
│   ├── DimOverlayWindow.xaml/.cs   # 穿透遮罩层（180ms 动画、DWM 微模糊、截屏隐身）
│   ├── HudOverlayWindow.xaml/.cs   # 灵动岛风格调光/开关/钉住反馈 HUD 胶囊
│   ├── SettingsWindow.xaml/.cs     # 无边框 3 分页进阶设置窗口（含主题预览与圆角键帽）
│   ├── TrayContextMenuWindow.xaml/.cs # 自定义双主题圆角 WPF 托盘右键菜单
│   └── TrayPopupWindow.xaml/.cs    # 奶油/经典双主题主控制卡片
├── Halo.Tests/
│   ├── Halo.Tests.csproj           # xUnit 单元测试项目
│   └── CoreTests.cs                # 配置、快捷键、双白名单与持久化核心测试
├── App.xaml / App.xaml.cs          # 单实例互斥锁、休眠/锁屏自愈与生命周期管理
├── Halo.csproj / Halo.sln          # .NET 8 WPF 项目与解决方案
├── app.manifest                    # Per-Monitor DPI Aware v2 清单
├── publish.ps1                     # 一键单文件打包脚本（轻量版 / 独立免环境版）
└── README.md
```

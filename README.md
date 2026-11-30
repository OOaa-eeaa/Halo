<div align="center">
  <img src="Assets/halo-icon.png" alt="Halo / 光屿" width="112" height="112" />
  <h1>光屿 · Halo</h1>
  <p><strong>Windows 极简窗口专注变暗工具（对标 macOS HazeOver）</strong></p>
  <p>A lightweight, native Windows 10/11 focus-dimming utility that softly dims inactive windows and background monitors.</p>
  <p>
    <img src="https://img.shields.io/badge/Platform-Windows%2010%20%2F%2011-0078D6?style=flat-square" alt="Platform" />
    <img src="https://img.shields.io/badge/.NET-8.0%20WPF-512BD4?style=flat-square" alt=".NET 8" />
    <img src="https://img.shields.io/badge/Language-%E7%AE%80%E4%BD%93%E4%B8%AD%E6%96%87%20%7C%20English-60CDFF?style=flat-square" alt="Bilingual" />
  </p>
</div>

---

## 简介 / Overview

当你同时打开多个窗口或多块屏幕时，**光屿 (Halo)** 会自动将当前未激活的背景窗口平滑变暗，让视觉焦点自然汇聚在正在处理的窗口上。采用 **C# + WPF (.NET 8) + Win32 API** 原生构建，常驻系统托盘、零主窗口干扰、支持免安装单文件 `Halo.exe`。

## 界面预览 / Preview

<div align="center">
  <img src="Assets/preview-card.png" alt="Halo 主控制卡片" width="280" />
  &nbsp;&nbsp;
  <img src="Assets/preview-settings.png" alt="Halo 进阶设置" width="440" />
</div>

---

## 核心功能 / Features

### 1. 窗口变暗引擎与视觉系统
- **点击完全穿透**：基于 `SetWinEventHook` 监听前景焦点，遮罩层注入 `WS_EX_LAYERED | WS_EX_TRANSPARENT | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE`，鼠标穿透、不抢焦点、不出现在任务栏与 `Alt+Tab`。
- **丝滑过渡动画**：支持 3 档淡入淡出速度（快 `100ms` / 标准 `180ms` / 柔和 `280ms`）。
- **智能高亮策略**：
  - **单窗口**：聚焦单个活动窗口，自动保护父子对话框及 WPS/Qt 临时筛选弹窗。
  - **双窗对照（Last 2）**：自动保留最近 2 个活动窗口同时高亮（适合浏览器/PDF + VS Code/Word 跨应用对照）。
  - **同应用**：联动高亮同一进程的所有可见窗口，并自动聚拢夹层窗口。
  - **钉住窗口（Pin）**：按 `Ctrl + Alt + P` 可随时将任意窗口钉住常亮。
- **色彩与视觉增强**：
  - 3 个内置护眼色块（纯黑、暖色暗琥珀、深蓝夜间）+ 最多 **8 个自定义色卡**（支持 2D 色盘与 HEX 色号输入，左键应用、右键删除）。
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
| `Ctrl + Alt + 滚轮 / 触控板双指上下滑` | 无极调光（`0% ~ 95%`，可选 `5%` / `10%` 步进）+ 底部胶囊 HUD |

> 所有全局快捷键均可在进阶设置页重新录制，防止与微信、IDE、截图软件冲突。

### 4. 防误伤与智能休眠
- **截屏 / 录屏自动隐身**：基于 `SetWindowDisplayAffinity (WDA_EXCLUDEFROMCAPTURE)`，在 OBS 录屏、腾讯会议/Teams 共享屏幕或截图时遮罩自动隐身（Win10 2004+）。
- **两类白名单规则**：支持「聚焦时暂停变暗」（游戏/视频）与「始终保持高亮」（便签/PureRef/桌面歌词/画中画）双规则独立管理，并支持托盘右键一键忽略最近应用。
- **可选同时调暗任务栏**：夜间沉浸写作/阅读时可连同任务栏柔和变暗，点击依然完全穿透。
- **系统休眠唤醒 / 锁屏解锁自愈**：监听电源与会话事件，唤醒/解锁后自动重同步多屏遮罩并重建钩子。
- **拖拽自动透明 & 全屏休眠**：拖动窗口/文件自动淡出（带 `I-Beam` 划选文字防误触），全屏视频/游戏自动暂停；关闭最上层应用自动顺延高亮下层窗口。

### 5. 奶油治愈风双主题与多语言
- **双主题实时热切换（无需重启）**：内置 **奶油光屿（Cream Halo，默认）** 与 **经典极简（Classic Minimal）** 两套完整主题，可在设置页通过可视化预览卡片一键切换。
- 无边框大圆角主控制卡片（带日夜胶囊开关、胖胶囊星星滑动条、4 氛围预设卡片、呼吸微光动效）、灵动岛风格 HUD 调光胶囊、3 分页进阶设置窗与自定义圆角托盘右键菜单。
- 全色域 2D 色盘 + 动态明暗联动取色器，支持保存最多 **8 个自定义色卡**（左键应用 / 右键删除）。
- 内置 **简体中文 / English** 实时切换（默认自动跟随系统语言，无需重启），支持开机自启、JSON 配置自动防抖保存与一键导出/导入。

---

## 编译与打包 / Build & Publish

环境要求：Windows 10 / 11 + **.NET 8 Desktop SDK**。

```powershell
# 调试运行 / Run in Debug
dotnet run --project Halo.csproj

# 打包依赖 .NET 8 运行时的轻量单文件 Halo.exe（约 0.58 MB）
powershell -ExecutionPolicy Bypass -File .\publish.ps1

# 打包完全独立、免安装运行时的单文件 Halo.exe
powershell -ExecutionPolicy Bypass -File .\publish.ps1 -SelfContained
```

---

## 项目结构 / Project Structure

```text
Halo/
├── Assets/          # 多分辨率 Halo.ico 与 README 图标
├── Core/            # DimmingEngine, WindowEventListener, WindowInspector, MonitorManager, FullscreenDetector, InputHookManager
├── Models/          # AppSettings, HotkeyBinding, MonitorInfo, Enums
├── Native/          # Win32 / DWM P/Invoke 与窗口样式辅助
├── Resources/       # 中英双语资源字典 (Strings.zh-CN.xaml / Strings.en-US.xaml)
├── Services/        # TrayIconService, SettingsService, StartupService, ThemeService, LocalizationService
└── Views/           # DimOverlayWindow, TrayPopupWindow, SettingsWindow, ColorPickerDialog, HudOverlayWindow
```

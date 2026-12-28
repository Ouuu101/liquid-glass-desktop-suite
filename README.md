![Liquid Glass Desktop Suite](banner.jpg)
[README.md](https://github.com/user-attachments/files/36933258/README.md)

# Liquid Glass Desktop Suite · Windows 原生液态玻璃桌面组件全家桶

一套面向 Windows 10/11 的**纯原生、超轻量、零第三方运行时依赖**的液态玻璃（Liquid Glass）与新拟态（Neumorphic）桌面组件矩阵。

全系列共享同一套原生光学渲染架构（Win32 `UpdateLayeredWindow` + 24px SDF 抗锯齿圆角 + 边缘光学折射色散 / 高斯磨砂玻璃 + 桌面壁纸明暗实时自适应），告别 Electron / WPF 的高内存占用与假玻璃生硬圆角。

---

## 组件一览

| 目录 | 组件名称 | 技术栈 | 核心特性 |
| :--- | :--- | :--- | :--- |
| `GlassCalendar/` | **GlassCalendar（桌面日历）** | C# (Win32 / GDI+) | 融合新拟态软浮雕（凹凸感）与液态玻璃双风格，支持日程事件与极简桌面日历展示 |
| `MacShelf/` | **MacShelf（桌面文件架）** | C++17 (Win32) | 超轻量（常驻内存 < 5MB），支持 Vellum 磨砂口袋（悬停扇形展开预览真实文件/图片）与经典文件夹双外观 |
| `LiquidGlassDock/` | **Liquid Glass Dock（液态玻璃程序坞）** | C++17 (Win32) | 28px 细长条胶囊设计，横/纵自动贴边、OLE 拖入磁吸、`WDA_EXCLUDEFROMCAPTURE` 实时屏幕底色折射自适应 |
| `GlassTodo/` | **GlassTodo（桌面待办组件）** | C# / C++17 (Win32) | 面板横线原位输入（零弹窗，中文输入法候选框跟随、多行粘贴拆分），磨砂/液态双风格，沉底桌面不抢焦点 |
| `CognitiveDaily/` | **CognitiveDaily（认知拓展日报组件 v3）** | C# (Win32 / GDI+) | 原生液态/磨砂双风格阅读卡片，监听 `data.json` 自动刷新，支持像素级上下渐隐与 60fps 惯性滚轮 |
| `GlassMonitor/` | **GlassMonitor（硬件监控浮窗）** | C# (Win32 / GDI+) | 液态玻璃质感实时硬件状态监控小组件，轻量常驻桌面 |

---

## 快速编译

### 环境要求
- **C# 组件**（`GlassCalendar`、`GlassTodo`、`CognitiveDaily`、`GlassMonitor`）：**无需安装任何 SDK**，直接调用 Windows 自带的 `.NET Framework 4.x (csc.exe)` 即可一键编译。
- **C++17 组件**（`MacShelf`、`LiquidGlassDock`）：需要安装 **Visual Studio 2022 / Build Tools（C++ 桌面开发工具集）**。

### 一键编译全部组件
在仓库根目录打开 PowerShell 运行：
```powershell
.\build-all.ps1
```

### 单独编译任意组件
- `GlassCalendar`：运行 `GlassCalendar\build.ps1`
- `GlassTodo`：运行 `GlassTodo\build.ps1`（C# 版）或 `GlassTodo\build.bat`（C++ 版）
- `CognitiveDaily`：运行 `CognitiveDaily\build.ps1`（运行前可将 `data.example.json` 复制为 `data.json`）
- `GlassMonitor`：运行 `GlassMonitor\build.bat`
- `MacShelf`：运行 `MacShelf\build.bat`
- `LiquidGlassDock`：运行 `LiquidGlassDock\build.bat`

---

## 设计与工程特点
- **极速与超低占用**：纯 Win32 原生渲染与自动工作集回收，后台常驻内存仅数 MB。
- **原生光学质感**：实时采样壁纸或屏幕底色，支持边缘桶形折射、RGB 色散、磨砂颗粒与自适应深/浅文字对比度。
- **克制无打扰**：桌面组件默认沉底（`WS_EX_NOACTIVATE` + `HWND_BOTTOM`），不抢焦点、不遮挡工作窗口。

## License
[MIT License](LICENSE)

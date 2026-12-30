<h1 align="center">浮帧 · FloatFrame</h1>
<p align="center">把截图贴在其他窗口上，边看边做。也可以标注、提取文字或录制 MP4。</p>
<p align="center">
  <a href="https://github.com/skyhat3/FloatFrame/releases/download/v1.2.0/FloatFrame-1.2-win-x64.zip"><strong>下载 Windows x64 便携版</strong></a>
  · <a href="https://github.com/skyhat3/FloatFrame/releases/latest">版本说明与校验值</a>
  · <a href="#从源码构建">从源码构建</a>
</p>
<p align="center"><img src="docs/images/home.png" width="508" alt="浮帧主面板：截图和录屏"></p>

解压后双击 **浮帧.exe**，无需安装。压缩包附有离线图文指南 `使用说明.html`。适用于 Windows 10（建议 2004 或更高版本）和 Windows 11 的 64 位系统，需要 .NET Framework 4.8。使用时不需要 FFmpeg、Python 或 .NET SDK。

## 截图后，点一下「置顶」

1. 按 <kbd>Ctrl</kbd> + <kbd>~</kbd>。用 Esc 下方、数字 1 左边的键，**不用按 Shift**。
2. 拖动框选，或单击窗口。需要时先加上箭头、文字或马赛克。
3. 点图片旁的蓝色 **置顶** 按钮，或按 <kbd>P</kbd>。按钮会在屏幕边缘自动换边，全屏截图时可在工具栏里找到。

![框选一份出行计划，旁边出现置顶按钮](docs/images/side-live.png)

现在可以切到别的窗口，截图会留在上层。拖动移动、滚轮缩放、Ctrl + 滚轮调透明度，双击收成小图。右键可重新编辑、拼接多张图片或开启鼠标穿透。

![把行程贴在旁边，缩小后继续查看其他内容](docs/images/pin-on-desktop.png)

**已经复制或保存了？** 右下角会出现 5 秒预览，鼠标悬停可延长显示。点击「置顶」即可贴出原图，不必重新截图。错过预览也可以从主面板的「最近捕获」找回本次会话中的截图。

<img src="docs/images/preview-live.png" width="338" alt="截图已复制的预览中也有置顶按钮">

## 常用操作

| 快捷键 | 功能 |
| --- | --- |
| Ctrl + ~ | 区域截图。按 F 选中当前屏幕，Esc 取消 |
| P / Enter / Ctrl + S | 选区置顶 / 复制到剪贴板 / 另存为 PNG |
| C / O | 框选前取色 / 框选后用 Windows OCR 在本机识字 |
| Ctrl + Alt + Q | 框选松手直接贴图，跳过标注 |
| Ctrl + Alt + V | 把剪贴板里的图片贴到桌面 |
| Ctrl + Alt + H | 隐藏或显示全部贴图；若已穿透，第一次按会先恢复交互 |
| Ctrl + Alt + R | 选择录制范围；录制中再按一次会停止并保存 MP4 |
| Ctrl + Alt + P | 暂停或继续录屏 |

全局快捷键可在设置中修改。截图按钮旁的下拉菜单提供全屏和延时截图。主窗口的 × 默认收起到托盘；点击托盘图标或再次运行程序即可恢复。要完全退出，请右键托盘图标，选择「退出浮帧」。

<details>
<summary><strong>标注与录屏示例</strong></summary>

矩形、椭圆、箭头、画笔、荧光笔、马赛克、文字和序号均可撤销、重做。拖动工具栏左侧的小圆点可以挪动工具栏。

![用箭头、矩形和序号标注截图](docs/images/markup-live.png)

录屏时拖动框选，或按 F 选择当前屏幕。确认声音和鼠标选项后点击「开始录制」。红色表示正在录制，橙色表示暂停；点红色方块即可停止并保存。

<img src="docs/images/hud-live.png" alt="录制中"> <img src="docs/images/hud-paused.png" alt="已暂停">
</details>

## 开机自动启动

先把程序解压到固定位置，然后打开 **设置 → 常规 → 开机自动启动**，点 **保存设置**。这个选项默认关闭，只对当前用户生效。下次登录 Windows 时，浮帧只显示托盘图标，快捷键可直接使用，不会自动截屏或录制。双击 EXE 可以唤起主窗口。

<details>
<summary>查看设置界面、迁移和关闭方法</summary>

<img src="docs/images/startup.png" width="508" alt="常规设置底部的开机自动启动开关和保存设置按钮">

- 移动程序后，若提示启动项指向其他位置，点「改用当前程序」并保存。更新版本前，请保存需要的截图并退出旧版。
- 若已打开开关但未启动，请检查 Windows 的「设置 → 应用 → 启动」。浮帧不会覆盖系统禁用的决定。[微软说明](https://support.microsoft.com/zh-cn/windows/experience/startup-boot/configure-startup-applications-in-windows)
- 关闭开关并保存会移除浮帧创建的启动快捷方式。如果已删掉程序，可在 `shell:startup` 中手动移除 `浮帧 FloatFrame.lnk`。本功能不安装服务、不创建计划任务。
</details>

## 文件和隐私

- 默认不开机自启，不依赖网络，不安装服务，不需要管理员权限。截图和录屏均由用户主动发起。
- 默认目录为系统图片库的「浮帧」子目录，可更改。截图默认不自动写盘，贴图默认同时复制，可在设置中关闭；MP4 在停止后保存。剪贴板与系统剪贴板历史由 Windows 管理。
- 最近捕获在内存中保留至多 24 条，按图像内存用量约 192 MiB 淘汰旧记录；正在显示的贴图独立保留。退出前请保存重要截图。
- 系统声音、麦克风默认都关闭。按需启用后通过默认音频设备采集。Windows N 版等缺少媒体组件的系统可能需要另装系统媒体功能。文字识别需要对应的系统 OCR 语言包。
- 建议关闭不需要的窗口和通知再录制。录制范围固定在屏幕坐标上；受系统保护的内容可能为黑屏。旧版系统或不支持窗口排除时，请把录制控制条拖出选区。
- 普通设置和快捷键保存在 `%LOCALAPPDATA%\FloatFrame\settings.xml`，自启动状态以启动文件夹中的快捷方式为准。用「恢复默认」并保存可重置设置和关闭自启动。卸载前请关闭自启动并保存，退出后删除 EXE。已保存的 PNG 和 MP4 不受影响。

## 从源码构建

在 64 位 Windows PowerShell 中，进入本目录：

```powershell
.\build.ps1
```

使用本机 .NET Framework 的 C# 5 编译器，引用系统 WinMetadata。图标已随源码提供，必要时可用 `.\assets\MakeIcon.ps1` 重新生成。请先退出运行中的浮帧再覆盖构建，或使用 `.\build.ps1 -OutDir .\out` 输出到其他目录。该版本在 Windows 10 22H2 x64（19045）上完成了实机测试。

主要源文件：

| 文件 | 职责 |
| --- | --- |
| src/Program.cs、Workflow.cs | 单实例、托盘、全局快捷键、工作流与图片生命周期 |
| src/Dashboard.cs、Settings.cs、Home.xaml | 主面板、历史、设置与识别结果 |
| src/StartupLink.cs | 当前用户的启动快捷方式、迁移和保存失败回退 |
| src/Selector.cs、SelectionDraw.cs、Ink.cs | 物理坐标选区、放大镜、标注与裁剪 |
| src/Pin.cs、Art.cs、Floats.cs、ShotPreview.cs | 独立贴图、缩略预览置顶、悬浮工具条、倒计时、录制控制条 |
| src/Native.cs、Recorder.cs、Mp4.cs、Sound.cs | 桌面帧、时钟、暂停、H.264/AAC、音轨混合 |
| src/Library.cs、TextScan.cs | 图片、剪贴板、拼接、配置与本地 OCR |

## 验证

```powershell
.\tests\run.ps1
.\tests\run.ps1 -Live -Release -Video
```

第一条在项目内编译并测试逻辑、编码和界面布局。第二条在此基础上进行全套检查；可以使用 `-NoBuild` 直接检测已编译的应用与测试程序。启动项测试在项目内的临时目录创建真实快捷方式；`-Release` 还会通过 Windows Shell 打开它，检查托盘静默启动与手动唤起，不写入系统启动文件夹。

- `-Live` 将短暂打开自绘的测试画板，只录制该窗口范围，验证真实 GDI 截图、置顶状态、快捷键消息分发、编辑器、计时与暂停。使用前请保持测试区域无遮挡。用测试配置关闭音源和自动复制，不改个人剪贴板。
- `-Release` 从隔离文件夹启动成品副本，检查快捷键可注册性、设置、系统托盘、单实例和正常退出。请先关闭正在使用的浮帧。已被其他程序注册的默认组合会使这项环境检查失败。
- `-Video` 仅在验证时使用 Python 的 OpenCV、NumPy 和 imageio-ffmpeg，独立解码测试视频并检查画面方向、运动、静音、时长和控制条排除。AAC 以合成测试信号验证，不代替真实声卡或麦克风实录。
- 测试日志为 `artifacts\validation.txt`，临时测试文件和配图位于 `artifacts\checks`。构建后运行 `.\package.ps1` 即可生成便携包、离线说明和源码压缩包。说明默认使用仓库内的示例图，不会收集本机桌面画面。打包前请先将已有同名 ZIP 另存。
- 发布版未经代码签名。在 PowerShell 中执行 `Get-FileHash .\FloatFrame-1.2-win-x64.zip -Algorithm SHA256`，与 Release 中的 SHA256SUMS.txt 比对后再使用。

## 系统接口参考

[Microsoft · Media Foundation Sink Writer](https://learn.microsoft.com/en-us/windows/win32/medfound/tutorial--using-the-sink-writer-to-encode-video) · [AAC 编码](https://learn.microsoft.com/en-us/windows/win32/medfound/aac-encoder) · [录制控制条的显示关联](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-setwindowdisplayaffinity) · [Media Foundation 类型定义](https://github.com/microsoft/win32metadata/blob/main/generation/WinSDK/RecompiledIdlHeaders/um/mfapi.h)

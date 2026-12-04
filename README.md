# 纸盒邮差 · 奶蛙桌宠衍生项目

一只住在 Windows 桌面上的纸盒邮差。右键打开 **文件点心 · 试玩**，给它选一块图片果冻、文档饼干或压缩包糖。它会跑到点心旁，吃掉虚拟道具，留下一句点评，再回来站在原处。

![纸盒邮差准备吃图片果冻](docs/preview-confirmation.png)

## 运行

1. 使用 x64 Windows 10 或 11，系统需有 .NET Framework 4.8。
2. 解压 Windows 试玩包，双击 `NaiwaDesktop.exe`。
3. 右键桌宠或系统托盘里的图标，打开 **文件点心 · 试玩**。

点心是程序绘制的道具。试玩版无声、离线运行，真实文件拖放和资源管理器投喂入口在试玩版关闭。它把窗口位置和偏好保存到 `%LOCALAPPDATA%\NaiwaDesktopPreview`。右键选择 **退出纸盒邮差** 即可关闭。

菜单里还可以扔球让邮差捡回来、看它打瞌睡，或者看它举起一摞虚拟纸盒。双击桌宠会触发笑，拖动可以改变站位，全屏时默认自动躲开。

## 本地构建

在源码根目录用 PowerShell 执行。编译器和 WinForms 随 .NET Framework 提供，无需拉取 NuGet 包。

```powershell
.\Build.ps1
.\build\NaiwaDesktop.exe
```

在 Windows 桌面会话里执行试玩自检。它会打开测试窗口、模拟三个点心和取消流程，将报告与渲染图写入新建的临时目录。

```powershell
$report = Join-Path $env:TEMP ('naiwa-preview-' + [guid]::NewGuid().ToString('N'))
$proc = Start-Process .\build\NaiwaDesktop.exe -ArgumentList ('--preview-test "{0}"' -f $report) -Wait -PassThru
Get-Content (Join-Path $report 'preview-test.txt') -Encoding UTF8
if ($proc.ExitCode) { throw "Preview test failed ($($proc.ExitCode))" }
```

## 本地 v20 兼容模式

已有个人 v20 目录的用户可在其**副本**中运行新构建的 `NaiwaDesktop.exe`。它读取同目录的 `素材.nwp` 和配套本地资源，把 **文件点心 · 试玩** 加到原菜单。原有真实投喂需经确认，会把文件送入 Windows 回收站或放入本地口袋。公开试玩包自带代码绘制的纸盒邮差，解压即可体验。

## 来源与许可

项目从 yugh6 的 Windows 奶蛙桌宠发展而来，文件投喂交互参考 GIHa12 的 FeedNaiwa。衍生源码按 PolyForm Noncommercial 1.0.0 条款供非商业使用。请查阅随附的 [许可](LICENCE) 和 [来源说明](NOTICE.md)。

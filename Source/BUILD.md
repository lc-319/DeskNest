# 拾岛 Shidao v1.0.1（内部 0.22.3.0）

Windows 11 x64，.NET Framework 4.8 系列、WPF 与系统自带的 64 位 C# 编译器。退出正在运行的同路径程序后，在源码目录执行

```powershell
.\build.ps1
.\Tests\test.ps1
```

生成上一级目录的 Shidao.exe。发布程序无需开发工具。Surface.cs 实现独立桌面，DesktopView.Locations 只用于首次导入坐标。DesktopMask、DropShield、Marquee 和旧的 Explorer 位置写入路径保留供历史测试参考，当前启动入口不运行旧收纳进程。

## v1.0.1 验收

在关闭其他拾岛实例、启用回收站的 Windows 11 桌面上执行。交互测试会移动鼠标、切换窗口、临时接管桌面图标层。使用临时配置和样例项目，按 1920 × 1080、125% 编写，需让出鼠标。输出截图及 release.txt 保存在测试 EXE 同目录。/computer 参数会单独打开此电脑。

```powershell
$folder = New-Item -Type Directory -Path (Join-Path $env:TEMP ([guid]::NewGuid().ToString()))
$exe = Join-Path $folder.FullName "ReleaseChecks.exe"
.\Tests\build-checks.ps1 -Release -OutFile $exe
Start-Process $exe -ArgumentList /test -Wait
Get-Content (Join-Path $folder.FullName "release.txt")
```

## 历史交互测试

只在可独占的测试桌面执行。关闭其他拾岛实例并最小化普通窗口。测试坐标按主屏 1920×1080、125% 编写，会移动鼠标，创建并移除随机命名的空白 xlsx，使用临时配置并将局部截图与 check21.txt 写入测试程序所在目录。请先确认该目录不含同名文件。

```powershell
$dir = New-Item -Type Directory -Path (Join-Path $env:TEMP ([guid]::NewGuid().ToString()))
$exe = Join-Path $dir.FullName "SurfaceChecks.exe"
.\Tests\build-checks.ps1 -Surface -OutFile $exe
Start-Process $exe -ArgumentList /test -Wait
Get-Content (Join-Path $dir.FullName "check21.txt")
```

Tests 下其他交互脚本中有依赖旧桌面裁剪机制的历史用例，不适合作为 0.21 验收依据。程序资源 marks.tsv 的授权见 SimpleIcons-LICENSE.md。



使用 Tests/build-checks.ps1 的 -Drop 开关构建 DropChecks.exe。桌面空白处和面板可见时，使用 /test 参数执行。测试使用临时目录，模拟拖到系统桌面、面板排序和拖到普通窗口，输出 drop-check.txt。



重新生成图标可运行 .\build-icon.ps1，将宣传站原始 Shidao.png 打包为多尺寸 Shidao.ico。默认直接使用随附图标。旧配置路径和单实例事件名继续使用 DeskNest4，方便平滑升级。


右键菜单实测按上述交互测试方式使用 -Menus 编译并传入 /test。测试使用系统回收站和临时加入测试清单的此电脑对象，不更改桌面图标偏好。

## 本地绿色包检查

构建完成后，在 Source 目录中运行 `.\package.ps1`。脚本检查内嵌图标资源，并用独立空配置加载桌面项目，确认没有预置使用次数、最近使用时间、固定、手动排序或选择收纳记录。生成的 portable.zip 只包含 Shidao.exe，脚本会核对文件名与 SHA-256。已有用户的统计保留在本机 %LOCALAPPDATA%\DeskNest4\state.tsv。local.zip 仅用于内部验收。脚本不会上传文件。

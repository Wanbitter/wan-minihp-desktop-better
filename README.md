# Desktop Better

[访问产品主页与交互演示](https://wanbitter.github.io/wan-minihp-desktop-better/)

Windows 桌面边缘启动器 · v0.0.44 · C# / WinForms

把鼠标移到屏幕边缘，即可打开常用应用、文件和文件夹。支持直线与浅弧排列、分组网格、独立触发区和弹出位置。

**[下载 Windows 免安装版 ZIP](https://github.com/Wanbitter/wan-minihp-desktop-better/raw/refs/heads/main/download/DesktopBetter-0.0.44.zip)**　|　[安装、分组与排障教程](docs/guide.md)

## 三步开始

1. 在 Windows 10 / 11 上使用 .NET Framework 4.8 或更高版本。下载上面的 ZIP，解压到自己的可写文件夹。
2. 双击 Launcher044.exe。应用常驻通知区域，首次启动没有主窗口。
3. 把鼠标移到**主屏顶部正中间**，点击 ＋ 添加入口。双击托盘图标可以打开设置。

想做成多组应用墙？在「设置 → 布局」选择「大面板」，创建分组，把应用拖进各组，保存更改。点组右上角的斜箭头可以单独展开，按 Esc 或点 × 返回。

## 本地数据

配置、固定路径和使用记录保存在程序旁的 settings.xml。常用推荐可关闭。发布包不包含个人配置、快捷方式或桌面文件。当前以主屏为准，全屏应用运行时可能暂停边缘唤出。

## 从源码构建

在 Windows PowerShell 中进入仓库根目录，执行下列命令。编译器来自系统 .NET Framework，无需 NuGet。

~~~powershell
.\build.ps1
.\Launcher044.exe
~~~

内置回归测试会短暂显示测试窗口，建议在独立副本中退出日常实例后执行。

~~~powershell
Start-Process .\Launcher044.exe -ArgumentList '--test' -Wait -PassThru
Get-Content .\test\result.txt
~~~

[下载校验值](download/SHA256SUMS.txt) · [使用教程](docs/guide.md)



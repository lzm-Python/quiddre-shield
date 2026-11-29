# C# 版（1.5）

Python 版（1.4）保留在仓库根目录作对照；1.5 是 C# 重写版，功能一一对应，包体积从 8.00 MB 降到 211 KB。

## 编译

用系统自带的 `csc.exe`，不装 SDK、不引第三方包：

```
build-cs.bat
```

等价命令：

```
"C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /target:winexe /optimize+ /platform:anycpu ^
 /r:System.dll /r:System.Core.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:System.Security.dll ^
 /win32icon:..\assets\icon.ico /out:"Quiddre Shield.exe" ^
 Core.cs Deep.cs Env.cs Hung.cs Map.cs Pages.cs Pages2.cs Main.cs SelfTest.cs Tools.cs
```

注意：Framework64 自带的编译器是 C# 5，不支持字符串插值 `$`、`nameof`、`out var`，只能用 `delegate {}` 写法。

## 文件

- `Core.cs`：常量/日志/配置/自启读写/PE 签名/进程与 EmptyWorkingSet/盘符/清理表/遍历/风险打分/基线
- `Deep.cs`：16 项深度清理清单、通配展开、统计、清理
- `Tools.cs`：大文件、快哈希、全哈希、查重、搬家与还原
- `Env.cs`：Python 探测、PATH 体检与修复
- `Hung.cs`：EnumWindows + IsHungAppWindow 找卡死窗口
- `Map.cs`：squarified treemap 空间地图
- `Main.cs`：窗口壳、侧栏、工具函数、自启拦截弹窗
- `Pages.cs`：自启/内存/未响应/地图/垃圾清理五页
- `Pages2.cs`：深度清理/大文件/查重/搬家/扫描/极客环境/日志/守护线程
- `SelfTest.cs`：`--selftest` 自检；`--shot <png> [页]` 自渲染截图

## 命令行

- `Quiddre Shield.exe` 直接开界面
- `Quiddre Shield.exe --selftest` 跑自检，结果写 `%LOCALAPPDATA%\QuiddreShield\selftest.txt`
- `Quiddre Shield.exe --shot out.png deep` 指定页面渲染成图

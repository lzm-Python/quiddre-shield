# Quiddre Shield

Windows 本地安全壳。只观察、只弹窗、只做可撤销的动作：不驻留驱动、不装服务、不云查杀、不联网。

当前版本 1.8，C# / .NET Framework 4.8 / WinForms，单目录零依赖，成品一个 exe 约 258 KB。系统自带 `csc.exe` 就能编译，不需要 Visual Studio、不需要 NuGet、不需要运行时装。

## 下载

到 Release 页取 `Quiddre-Shield-1.8.exe`，双击即用。仓库里另有 `取回成品.ps1`，匿名调 GitHub API 把最新一版拉回本地并打印 SHA256。

## 1.8 改了什么

- 自启守卫从两处扩到四处：原来的 8 条 Run/RunOnce 注册表路径与两个启动文件夹，加上计划任务和自动启动的服务。计划任务走 `Schedule.Service` COM，递归遍历所有任务文件夹，只收「开机 / 登录 / 注册后」触发的，隐藏任务一起枚举（`GetTasks(1)`）；服务只收 `Start=2` 的自动启动项，驱动不算。四条来源统一在一张表里，按「第三方在前、Windows 自带在后」排，自带项灰字。
- 撤销按来源分派：注册表删值、启动夹删文件、计划任务走 `schtasks /Change /DISABLE`、服务走 `ChangeServiceConfig` 改成禁用。
- 服务标红判定从 `All()` 里抽成 `Svc.Judge()`，自检里造三条假样本走一遍（不存在的文件、落在 temp 的真文件、`svchost.exe`），确认「文件缺失 / 可疑路径 / 系统文件不标红且签名有」三种结论都对。这样标红逻辑不用往注册表里写脏数据也能验。
- 服务页的显示名若是 `@xxx.dll,-123` 这类资源引用，用 `SHLoadIndirectString` 解析，解不出就退回服务名，不再出现 `@1394.inf,%PCI\CC_0C...` 这种半截乱码。
- 空间地图补了两处：一层里只有一个大块时自动钻进去（最多两层），画布放大到视口的 1.5 倍，块标签只显示末段目录名，避免整屏同色看不出内容。


## 1.7 改了什么

- 空间地图加缓存：按盘存到 `%LOCALAPPDATA%\QuiddreShield\map\<盘符>.cache`，文本行记录每个目录的 `LastWriteTimeUtc` 与聚合大小。再扫时目录时间戳没变就整棵复用，实测 `C:\Users` 首次 34 秒、二次 2 秒（含启动）。24 小时过期，过期或点「全量重扫」就清缓存重来。
- 空间地图边扫边画：每扫完一个盘就把当前树推给画布重绘一次，大盘不用干等。
- 画布改成视口的 1.5 倍，按住左键拖动看视口外。一层里只有一个大块（或最大块占九成以上）时自动钻进去，最多两层，免得一屏同色像没扫到东西。块标签只显示末段目录名。
- 新页「占用排查」：调 Restart Manager（`rstrtmgr.dll`）查一个文件到底被哪些进程占着，显示 PID / 进程 / 类型 / 所属服务 / 应用名。路径可以粘贴，也可以直接把文件拖进窗口。
- 新页「服务与驱动」：枚举注册表 `HKLM\SYSTEM\CurrentControlSet\Services` 全部 688 项，解析 `ImagePath`（展开环境变量、还原 `\SystemRoot\`、去 `\??\` 与引号），区分驱动 / 服务与引导 / 自动 / 手动 / 禁用，判文件是否存在、PE 是否签名。路径为空、文件缺失、可疑目录落地、非系统目录未签名还设了自启，这几种标红。支持停止、禁用、打开所在目录。显示名是 `@xxx.dll,-123` 这类间接字符串的用 `SHLoadIndirectString` 解析，解析不出来就退回服务名。

## 1.6 改了什么

界面整体换成「深空玻璃」：无边框窗体、自绘标题条、浮动圆角卡片、背景径向光晕、自绘细滚动条，深浅两套主题在标题条右侧一键切换。表格仍是 `DataGridView`，但去掉了系统滚动条，列宽全部按权重铺满，数字列右对齐。

功能面与 1.5.5 一致，另外空间地图的空画布加了引导文案，表格容器补了描边与圆角。

## 1.6.1 改了什么

- 空间地图分块改成深浅两套色板。深色仍是原来的紫 / 青 / 玫 / 琥珀 / 绿；浅色换成同色系的浅版（淡紫 #baa4e2、淡青 #8ecfd9、淡玫 #eba6b0、淡琥珀 #e9c68b、淡绿 #abca9b），目录块 #b6cde0，未知类型 #c9dae7。在浅底上块与卡片能分得开，深色字读得清。
- 地图扫描换成 `DirectoryInfo` 的 `EnumerateDirectories` / `EnumerateFiles`，`FileInfo` 直接带长度，省掉原来每个文件一次 `new FileInfo().Length`。同一个目录对象复用一次，不再建两次。
- 只有一个盘根时不再卡在「全部」那一层，扫描完自动进到盘里；「返回上级」仍能回到全部。
- `--shot` 拿到 `map` 页会先同步扫第一个盘再截图，也可用环境变量 `QSMAPROOT` 指定要扫的根，方便出图核对配色。

## 十四个页签

- 自启守卫：注册表 8 条 Run/RunOnce、两个启动文件夹、计划任务、自动启动的服务，四处合成一张表；新写入 Run 的当场弹窗，拒绝即删；选中一条可撤销（删值 / 删文件 / 禁任务 / 禁服务）。
- 内存：按专用工作集排序列进程，跳过关键进程，调 `EmptyWorkingSet` 把后台工作集压出去；核心进程灰字禁杀、普通白字可杀、高占用红字警告。
- 未响应：`IsHungAppWindow` 找卡死的窗，显示 PID / 进程名 / 标题，可结束选中进程。
- 空间地图：全盘目录树 + squarified treemap，面积严格等于字节；左键钻进下一层，右键退回上一级，按住左键拖动可看视口外区域。
- 垃圾清理：一天前的临时文件、浏览器缓存、崩溃转储、更新缓存，各盘回收站整盘清空。
- 深度清理：系统残留、更新缓存、内存转储、缩略图缓存、Chrome/Edge 全账号缓存、Office/Adobe/剪映/Steam 缓存、微信图片视频缓存、DISM 组件瘦身、休眠文件，按安全 / 需管理员 / 谨慎分级。
- 大文件：C 到 G 找 ≥200 MB 的文件，按大小排序，可跳目录。
- 查重：同尺寸分组 → 首尾 64 KB 快哈希 → 全文件 SHA1 三档过滤，每组留最早一份，删前确认。
- 搬家：把 Documents 下的微信 / QQ 记录搬到别的盘，复制 → 逐文件校验 → 原目录改名留证 → 原地建 junction，可一键还原。客户端开着就拒绝执行。
- 文件扫描：建基线 → 对比新增 / 变更 / 消失，按 PE 签名、落地目录、双扩展名、自启命中打分。
- 极客环境：找本机所有 Python（目录 + 注册表 PythonCore 两路）判 32/64 位；PATH 体检空项 / 重复 / 失效 / 带引号，修复前备份两份 PATH。
- 占用排查：拖一个文件进来，问系统「这文件被谁占着」——解不开、删不掉、装不上的时候用。
- 服务与驱动：注册表 Services 全量，看启动方式、签名、落地路径，可疑的标红，能停就停、能禁就禁。

## 服务判红的口径

路径为空且是自动或引导启动，标「未签名自启」；文件在盘上找不到且是自动或引导启动，标「文件缺失」；路径落在 temp / downloads / users\public / 回收站 / appdata / programdata\temp / 桌面 / 文档 这些地方，标「可疑路径」；不在 `%windir%` 下、PE 查不到签名、还设了自动或引导启动，标「未签名自启」。

`%windir%` 下的系统组件不逐个查签名，签名列写 `catalog`，走系统目录自带的统一校验，不当作未签名。
- 日志：程序自己的操作日志。

## 空间地图怎么算

每个盘扫成目录树：文件记字节，目录大小是子树累加，只保留 ≥10 MB 的节点，其余计入父目录但不单独成块。画布总像素等于总大小，块面积按占比切，边长按面积开平方，不会失真。

切法用 squarified treemap：在剩余矩形里一行行铺，先试铺一块算这行最差长宽比，再加一块若变好就继续，变差就锁行缩矩形。出来的块接近正方形。

所以扫一个盘时，如果某个目录（比如 `C:\Windows\Fonts`）占九成以上体积，整屏只剩一种颜色是数据本身的样子，不是画错。这时拖动、钻进子目录才有信息。

## 界面全是矢量

侧栏 Q 盾标、各页图标、按钮、圆角、阴影、光晕、进度条、地图色块，全部是 `System.Drawing` 现场画的路径与渐变。整个包里唯一位图是 `assets/icon.ico`，资源管理器和任务栏要用。

## 构建

```
cd cs
csc /nologo /target:winexe /optimize+ /platform:anycpu ^
 /r:System.dll /r:System.Core.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:System.Security.dll ^
 /win32icon:..\assets\icon.ico /out:"Quiddre Shield.exe" ^
 Theme.cs Core.cs Deep.cs Env.cs Hung.cs Map.cs MemInfo.cs Pages.cs Pages2.cs Main.cs SelfTest.cs Tools.cs Rm.cs Svc.cs Guard.cs
```

仓库根目录的 `build-cs.bat` 是同一串命令，图标路径必须写绝对路径或按脚本里的 `%~dp0` 解析，相对路径会按 csc 的工作目录解析导致失败。

仓库根目录的 `build-cs.bat` 是同一串命令，图标路径必须写绝对路径或按脚本里的 `%~dp0` 解析，相对路径会按 csc 的工作目录解析导致失败。

## 自检与截图

```
"Quiddre Shield.exe" --selftest
"Quiddre Shield.exe" --shot out.png mem light
```

`--selftest` 跑完把结果写到 `%LOCALAPPDATA%\QuiddreShield\selftest.txt`：配置路径、自启项数、盘符、进程数、可清临时量、基线 walk、风险打分样例、哈希后端、Python 版本、PATH 体检、未响应窗口数、地图块覆盖、深度项命中。

`--shot` 抓一张界面图，第二个参数是页 key（guard / mem / hang / map / junk / deep / big / dup / move / scan / occ / svc / env / log），第三个参数写 `light` 切浅色。抓图走 `PrintWindow`，失败回落 `CopyFromScreen`。

## 目录

- `cs/Theme.cs`：深浅两套调色板、圆角 / 阴影 / 光晕绘制、玻璃卡片、胶囊按钮、细滚动条、导航项、自绘标题条。
- `cs/Main.cs`：入口、`--shot` / `--selftest` 分支、窗体壳、工厂方法、无边框缩放与主题重建。
- `cs/Core.cs`：常量、日志、配置、自启读写、PE 签名、进程、清理表、遍历、风险打分、基线。
- `cs/Deep.cs`：16 项深度清理清单、体积统计、分级清理。
- `cs/Tools.cs`：大文件、哈希、查重、微信 / QQ 搬家。
- `cs/Env.cs`：Python 检测、PATH 体检与修复。
- `cs/Hung.cs`：未响应窗口检测与结束进程。
- `cs/Map.cs`：目录树扫描、缓存、treemap 布局、配色。
- `cs/Rm.cs`：Restart Manager 查询文件占用。
- `cs/Svc.cs`：注册表 Services 枚举、签名判定、停止与禁用。
- `cs/Guard.cs`：四处自启汇总（Run / 启动夹 / 计划任务 / 自启服务）与撤销。
- `cs/MemInfo.cs`：内存五列（硬错误/秒、提交、工作集、可共享、专用）。
- `cs/Pages.cs` / `cs/Pages2.cs`：各页控件与后台任务调度。
- `cs/SelfTest.cs`：`--selftest` 的自检项。
- `QuiddreShield.py` 与 `qs_*.py`：1.4 的 Python 版源码，保留作参考，不再维护。

## 设计约束

- 单 exe，拷到哪都能跑，不写注册表自启、不装服务。
- 不锁全局 Run 注册表，不按安全软件品牌名洁癖式删目录。
- 不用 UPX 之类压缩壳，压缩壳只会拉高杀软误报。
- 危险动作一律先备份或留证据，能还原。

版本线：1.1 起是 Python + tkinter，打包后 7.9 MB；1.5 起改 C#，成品 200 KB 级；1.5.5 上线可拖动的空间地图；1.6 换新界面；1.6.1 补浅色地图专用配色与扫描实现；1.7 加地图缓存与边扫边画，新增占用排查、服务与驱动两页；1.8 把计划任务与自动启动的服务并进自启守卫。

许可证 MIT，见 `LICENSE`。

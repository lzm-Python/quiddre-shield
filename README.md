# Quiddre Shield

Windows 本地安全壳。只观察、只弹窗、只做可撤销的动作，不驻留驱动，不搞云查杀。

版本 1.4：新增空间地图与深度清理。

## 十二个页签

| 页签 | 干什么 |
| --- | --- |
| 自启守卫 | 盯 8 条 Run/RunOnce 注册表路径与两个启动文件夹。新写入自启的当场弹窗，拒绝即删除；列表可撤销（删前先备份值）。 |
| 内存 | 列出进程按内存排序，跳过关键进程，调 `psapi.EmptyWorkingSet` 把后台工作集压出去。 |
| 未响应 | 枚举可见窗口，用 `IsHungAppWindow` 找出卡死的窗，显示 PID / 进程名 / 标题，可结束选中进程。 |
| 空间地图 | 全盘扫目录树，用 squarified treemap 按面积画占用：面积 = 字节。左键点方块钻进下一层，右键退回。 |
| 垃圾清理 | 只清一天前的临时文件、浏览器缓存、崩溃转储、更新缓存；每个盘（C 到 G，存在才算）的回收站整盘清空。 |
| 深度清理 | 系统残留、更新缓存、内存转储、缩略图缓存、Chrome/Edge 全账号缓存、Office/Adobe/剪映/Steam 缓存、微信图片视频缓存、DISM 组件瘦身、休眠文件，按「安全 / 需管理员 / 谨慎」分级。 |
| 大文件 | C 到 G 全盘找 ≥200 MB 的文件，按大小排序，可跳目录。 |
| 查重 | 同尺寸分组 → 首尾 64KB 快哈希 → 全文件 SHA1 三档过滤，每组留最早一份，删前确认。 |
| 搬家 | 把 Documents 下的微信 / QQ 记录搬到别的盘：复制 → 逐文件校验 → 原目录改名 `_qs_old` 留证 → 原地建 junction；可一键还原。客户端开着就拒绝执行，失败自动回退。 |
| 文件扫描 | 建基线（全盘清单）→ 体检：对比新增 / 变更 / 消失，按 PE 签名、落地目录、双扩展名、自启命中打分。 |
| 极客环境 | 找本机所有 Python（目录 + 注册表 PythonCore 两路），判 32/64 位；PATH 体检空项 / 重复 / 失效 / 带引号，修复前备份两份 PATH。 |
| 日志 | 程序自己的操作日志。 |

## 空间地图怎么算

先把每个盘扫成目录树：文件记字节，目录大小是子树累加，只保留 ≥10 MB 的节点，其余按大小计入父目录但不单独成块。画布总像素等于总大小，每个块的面积严格按占比切，边长按面积开平方，所以不会失真。

切法用 squarified treemap：在剩余矩形里一行一行铺，先试铺一块算这行的最差长宽比，再加一块若长宽比变好就继续，变差就锁行，缩矩形铺下一行。这样出来的块接近正方形，点中即钻进那一层。

## 深度清理的分级

- 安全：错误报告、组件旧日志、内存转储、浏览器缓存、Office/Adobe/剪映/Steam 缓存。
- 需管理员：旧版 Windows 残留、更新安装缓存、缩略图缓存、DISM 组件瘦身、关闭休眠文件。
- 谨慎：微信聊天缓存（图片视频会一起删），默认不选，选中会再确认一次。
- 只读：系统还原点只统计数量，不代删。

## 界面全是矢量

界面没有任何位图：侧栏的 Q 盾标、各页图标、进度条、空间地图的色块，全部是 `tk.Canvas` 现画的线条、圆弧和多边形，缩放屏幕不会糊。整个包内唯一的位图是 `assets/icon.ico`，那是资源管理器和任务栏要用的应用图标，留着。

## 瘦身：11.7 MB → 7.9 MB

大头不是界面，是 Python 运行时。砍掉的东西：

- `libcrypto-3.dll`（4.99 MB）：`hashlib` 默认走 OpenSSL，而查重只用 SHA1。冻结时排除 `_hashlib` / `_ssl` / `ssl`，`hashlib` 自动回落到内置 `_sha1` 实现，算出来的哈希一模一样（自检里会打印哈希值与是否加载 libcrypto）。
- Tcl/Tk 资源包（约 2.6 MB）：时区库 `tzdata`、语言包 `msgs`、示例程序、tcllib 的 `tcl8` 目录、图片、`tcltest` 全部剔除；编码表只留 utf-8、cp936、ascii、iso8859-1、cp1252、iso8859-15、unicode 这几个。用 `hooks/hook-_tkinter.py` 覆盖官方钩子来过滤。窗口、字体、中文、画布绘图实测正常。
- `unicodedata`（1.09 MB）、`decimal` / `_decimal`、`lzma` / `_lzma`、`bz2` / `_bz2` 用不到。
- 标准库里没用的模块：`unittest`、`pydoc`、`doctest`、`lib2to3`、`distutils`、`setuptools`、`pip`、`pkg_resources`、`email`、`http`、`html`、`xml`、`sqlite3`、`pyexpat`。

包内体积从 25.9 MB 降到 16.1 MB，成品 exe 从 11,721,628 降到 7,995,947 字节。

没动的：`python312.dll`、`tcl86t.dll`、`tk86t.dll`、`ucrtbase.dll`、`base_library.zip`、`PYZ`——这些是能跑起来的最小骨架。也没有用 UPX，压缩壳会拉高杀毒软件误报率，对安全工具不划算。

## 1.3 留下的改动

- 界面线程只画窗口，扫描 / 清理 / 查重 / 搬家 / 体检全走后台线程，算完回主线程填表。
- 每个耗时页都有「停止」，点了立刻收手。
- 未响应页：看别人卡死的窗口，也能把自己从卡死里救出来。

## 源码结构

| 文件 | 内容 |
| --- | --- |
| `QuiddreShield.py` | 入口与界面：页签、表格、各页按钮与线程调度 |
| `qs_core.py` | 自启读写、PE 头判签名、进程与工作集、垃圾清理、全盘 walk、风险打分、基线对比 |
| `qs_ui.py` | 配色、按钮、导航、对话框 |
| `qs_tools.py` | 大文件、查重、微信/QQ 搬家 |
| `qs_env.py` | Python 检测、PATH 体检与修复 |
| `qs_hung.py` | 未响应窗口检测与结束进程 |
| `qs_map.py` | 目录树扫描、squarified treemap 布局、配色 |
| `qs_deep.py` | 深度清理清单、体积统计、分级清理 |
| `hooks/hook-_tkinter.py` | 覆盖 PyInstaller 官方钩子，剔除 Tcl/Tk 无用数据 |

## 打包

直接跑 `build.bat`，等价于：

```
python -m PyInstaller --noconfirm --clean --onefile --windowed ^
  --name "Quiddre Shield" --icon <ico 绝对路径> ^
  --additional-hooks-dir hooks ^
  --exclude-module _hashlib --exclude-module _ssl --exclude-module ssl ^
  --exclude-module unicodedata --exclude-module decimal --exclude-module lzma ^
  ... QuiddreShield.py
```

`build.bat` 里是完整参数，排除项少一个体积就反弹。图标 ico 必须用绝对路径，相对路径会按 specpath 解析失败。排除 `_hashlib` 后不能再让代码直接 `import _hashlib`，否则会把 libcrypto 又拉回来。

## 自检

```
python QuiddreShield.py --selftest
```

打印配置路径、自启项数、盘符、进程数、临时文件可清量、基线 walk 计数、风险打分样例、哈希后端、Python 版本、PATH 体检、未响应窗口数、地图块覆盖、深度项命中。瘦身版会打印 `hash 11f6ad8e 后端 builtin`，说明没加载 libcrypto。

## 许可

本项目采用 MIT 许可，全文见 [LICENSE](LICENSE)。可自由使用、修改、商用与闭源分发，只需保留版权与许可声明；作者不对使用后果承担责任。

打包进发行版的第三方组件不适用 MIT：Python 运行时遵循 PSF 许可，Tcl/Tk 遵循 BSD 类许可，PyInstaller 为 GPL 加分发例外条款。

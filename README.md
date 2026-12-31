<p align="center"><img src="Extension/logo128.png" width="86" alt="FastGo"></p>

# FastGo 飞速下载器

[产品发展纲领](docs/product.md) · [2.3.25 验证记录](docs/validation-2.3.25.md)

## FastGo 2.4.1

[下载 Windows x64 安装包](https://github.com/Directioning/FastGo/releases/download/v2.4.1/FastGo-2.4.1-Setup-x64.exe) · [版本说明和校验值](https://github.com/Directioning/FastGo/releases/tag/v2.4.1)

本次更新修复了部分 Windows 电脑下载 HTTPS 文件时报 SslProtocolType 错误的问题，并减少安装失败后遗留的临时文件。[查看更新记录](CHANGELOG.md)

镜像返回的文件标识不匹配时会退回原来源。如果退出时没能保存设置，下一次启动会提醒你检查磁盘空间和目录权限。

### 为什么进度会停住，又突然跳一大段？

下载 eD2k 文件时，后面的数据可能已经到达，但前面仍缺一段。FastGo 会等待缺失的数据，再按顺序写入文件。全速且不限速时，如果负责这段数据的来源迟迟没有传回任何字节，FastGo 可以让另一个已证明有传输能力的空闲来源提前补取。同一段数据最多同时向两个来源请求。

模拟慢来源的五轮对照中，1,700,000 字节文件的完成时间中位数从 999 毫秒降到 371 毫秒。固定限速来源下的 BT 和 eD2k 长测未显示持续提速。详见[测试条件和结果](docs/validation-2.3.27.md)。

本版调整了 HTTP 分段写入、eD2k 来源调度和 BT 断点恢复。在全速且不限速时，eD2k 会根据来源速度调整每次请求的数据量。实际下载速度取决于可用来源和网络状况。

- [23 项审查意见和处理边界](docs/review-2.3.25.md) · [逐批更新记录](CHANGELOG.md)
- [2.3.25 故障恢复与暂停验证](docs/validation-2.3.25.md) · [2.3.20 公网和内存测试](docs/validation-2.3.20.md)
- 复测建议在独立的 Windows 工作目录依次运行 `build.cmd`、`test.ps1`、`integration.ps1` 和 `python -I -B test-bt-window.py`。集成测试会创建隔离目录和本机回环服务。请勿使用真实用户队列作为故障测试样本。

### 电驴续传数据保护与扩展投递修复

建议仍有未完成 eD2k 任务的用户在继续下载前升级。分块校验表丢失或损坏时，FastGo 保留临时数据，等待来源提供有效校验表，再验证已有完整分块。升级无法找回旧版已截断的内容。

[升级、回退和已知限制](CHANGELOG.md) · [2.3.0 测试方法与结果](docs/validation-2.3.0.md) · [上一版公网数据](docs/wan-2.2.7.csv)

**一个把直链、BT、磁力和电驴任务放在同一队列里的 Windows 下载器。** 复制一批链接，可以先去重、勾选、改目录再开始。遇到下载慢，可以从详情里区分正在排队、缺少来源和传输速度低。

[![Windows](https://img.shields.io/badge/Windows-10%20%7C%2011%20x64-0078D4)](https://github.com/Directioning/FastGo/releases/tag/v2.4.1)
[![Release](https://img.shields.io/github/v/release/Directioning/FastGo)](https://github.com/Directioning/FastGo/releases/latest)
[![Downloads](https://img.shields.io/github/downloads/Directioning/FastGo/total)](https://github.com/Directioning/FastGo/releases)
[![License](https://img.shields.io/badge/license-GPL--3.0--only-176e55)](LICENSE)
[English](docs/README.en.md)

**[下载 FastGo 2.4.1 安装包](https://github.com/Directioning/FastGo/releases/download/v2.4.1/FastGo-2.4.1-Setup-x64.exe)**　·　[WAN 1.4 测速服务端](https://github.com/Directioning/FastGo/releases/download/v2.3.0/FastGo-WAN-1.4-Windows-x64.zip)　·　[全部版本与校验值](https://github.com/Directioning/FastGo/releases)　·　[反馈问题](https://github.com/Directioning/FastGo/issues)

![FastGo 2.2.0 下载队列，显示总速度、任务状态和剩余时间](docs/screenshots/main.png)

## 目录

[选择下载包](#选择下载包) · [快速开始](#快速开始) · [界面预览](#界面预览) · [功能与协议](#功能与协议) · [调速与排队](#调速与排队) · [浏览器接管](#浏览器接管) · [电驴诊断](#电驴诊断) · [公网实测](#公网实测) · [自建测速服务](#自建测速服务) · [本地数据与隐私](#本地数据与隐私) · [常见问题](#常见问题) · [开发与测试](#开发与测试)

## 选择下载包

| 想做什么 | 下载哪个文件 | 使用方式 |
| --- | --- | --- |
| 日常下载或升级 | [FastGo-2.4.1-Setup-x64.exe](https://github.com/Directioning/FastGo/releases/download/v2.4.1/FastGo-2.4.1-Setup-x64.exe) | 在下载电脑上运行，普通用户只需这一个文件 |
| 用两台电脑测试传输速度 | [FastGo-WAN-1.4-Windows-x64.zip](https://github.com/Directioning/FastGo/releases/download/v2.3.0/FastGo-WAN-1.4-Windows-x64.zip) | 在提供带宽的一端解压，按包内说明启动 |
| 修改或审阅代码 | [v2.4.1 源码](https://github.com/Directioning/FastGo/archive/refs/tags/v2.4.1.zip) | 需要自行编译和准备可选组件 |

系统要求为 Windows 10 / 11 x64、.NET Framework 4.8。使用 SFTP 还需 Windows OpenSSH 客户端。下载器正常使用无需开放测速端口。

## 快速开始

### 安装与升级

1. 下载上表中的 EXE。可以在文件所在目录打开 PowerShell，执行下面的命令，将结果与 [发行页](https://github.com/Directioning/FastGo/releases/tag/v2.4.1) 的 SHA-256 对照。
2. 如果旧版正在运行，先暂停任务，再从右下角托盘菜单选择「退出 FastGo」。默认关闭主窗口会隐藏到托盘。
3. 运行安装程序，根据需要选择桌面快捷方式和浏览器连接。若提示迁移旧记录，请确认目标目录。旧版与新版不要同时写入同一文件。
4. 启动后检查任务列表和保存目录。升级时请保留原来的临时文件、分块目录及队列，确认任务可继续后再清理旧文件。

~~~powershell
Get-FileHash .\FastGo-2.4.1-Setup-x64.exe -Algorithm SHA256
~~~

### 添加一批下载

复制链接后等待确认窗口，或直接粘贴到「新建下载」。推荐每行一个，尤其是链接带查询参数时。下面是格式示例，请换成实际地址。

~~~text
https://example.org/releases/app.zip
https://example.org/media/demo.mp4?quality=hd&language=zh
ftp://example.org/pub/archive.zip
sftp://user@example.org:22/releases/file.zip
~~~

- 确认窗口会列出重复项和已有任务。取消勾选不需要的项目，选择「填入编辑」可先修改链接。
- 输入框也支持空格、逗号和分号分隔。不要拆开磁力链接里的参数。含特殊符号的 URL 建议逐行输入。
- 选好「保存到」后点击「添加下载」。本地种子用「打开种子」，多文件种子可先勾选内容。
- 用 Ctrl+F 按名称或地址查找。双击任务定位文件，右击调整优先级、查看校验值或删除任务。删除时请确认是否勾选同时删除本地文件。

## 界面预览

| 安装选项 | 剪贴板确认与去重 |
| --- | --- |
| ![当前用户安装与浏览器选项](docs/screenshots/Installer.png) | ![确认窗口中的已有、重复和新增链接](docs/screenshots/review.png) |

| 深色主题 | English UI |
| --- | --- |
| ![深色下载队列](docs/screenshots/night.png) | ![English download queue](docs/screenshots/english.png) |

界面图使用演示任务。曲线和任务数据仅用于展示布局，性能数据见下方独立测试。

## 功能与协议

| 类型 | 如何使用 | 需要留意 |
| --- | --- | --- |
| HTTP / HTTPS | 输入直链，自动探测长度与范围请求 | 服务端支持 Range 并提供可用的版本标记时可续传。小文件会减少分段 |
| FTP / FTPS | 输入单文件地址，按提示填写账号 | 被动模式，FTPS 使用显式 TLS。重启后可右击设置账号。暂停后重新下载 |
| SFTP | 使用 sftp://用户名@主机:端口/文件 | 需要已核实的主机密钥和免交互密钥登录。暂不支持交互密码和目录下载，暂停后重新下载 |
| .torrent | 打开本地种子或添加种子直链 | 按任务建立子目录。可用「打开文件位置」确认实际保存路径 |
| Magnet | 粘贴完整磁力链接，保留 tracker 等参数 | 需要先取得元数据，链接中的文件大小可能只是预估值 |
| eD2k | 添加完整的 ed2k 文件链接 | 由服务器、对端交换及可选 Kad2 查找来源。校验分块后继续写入 |
| 媒体 | 对有权保存的媒体使用视频模式或浏览器助手 | 站点登录、临时授权和组件版本会影响可用性。「更新视频组件」只更新媒体工具 |

### 任务管理

- **进度与速度**　顶部曲线是全部任务的汇总。打开单个任务详情，查看峰值、最低值、平均值和剩余时间。等待节点时估算值可能变化很大。
- **批量恢复**　先筛选失败项，区分地址过期、磁盘空间和网络问题。修正原因后再点「重试失败项」。
- **过期直链**　在暂停或失败的任务上右击更新地址。更换地址会从头下载，避免把不同版本的文件拼在一起。
- **定时任务**　请让程序保持运行并让电脑保持唤醒。启用完成关机前保存其他工作。全部任务成功后有 60 秒倒计时，可点击提示取消。

## 调速与排队

**分段**控制一个文件最多拆成多少段，**并行**控制同时运行多少个任务。下载一个大文件时，把并行数从 2 调到 4 不会自动增加该文件的连接数。

| 场景 | 建议起点 | 原因 |
| --- | --- | --- |
| 办公、视频会议、机械硬盘 | 低占用，4 分段、2 并行 | 减少连接和同时写盘的任务 |
| 一份大文件、源站支持范围请求 | 全速，16 分段，先只运行一个任务 | 方便比较分段变化对总时间的影响 |
| 多个小文件 | 先调并行，再看服务器是否拒绝请求 | 单个小文件往往用不上很多分段 |
| BT 或电驴 | 先看活跃来源与排队，再判断是否切全速 | HTTP 分段数不会创造新的做种者或上传槽位 |

切换模式会立即改变队列并发上限。已有任务若要使用新的连接和缓存参数，请暂停后继续。FTP、FTPS、SFTP 这样操作会重新下载。全速模式不会取消用户设置的限速，也不会解除服务器限制。

## 浏览器接管

1. 安装时勾选浏览器连接。打开「工具与设置 → 浏览器扩展」，记下 Extension 文件夹位置。
2. 在 Chrome 打开 chrome://extensions/，Edge 打开 edge://extensions/。启用开发者模式并选择「加载已解压的扩展程序」，选中包含 manifest.json 的 Extension 目录。
3. 停用旧版助手，固定新助手，刷新目标页面。扩展菜单可单独开启普通文件接管。
4. 选择一个无需登录的直链测试。浏览器可以下载而 FastGo 返回 403 时，检查签名过期、Cookie 和表单提交。需要原会话时关闭接管，回到浏览器完成。

普通文件接管只覆盖部分常见后缀的 HTTP(S) 直链，不接管隐身下载。Firefox 目录提供剪贴板工作流。浏览器默认下载目录与 FastGo 的保存目录分别设置。

## 电驴诊断

看到「发现 12 个来源，通道 2」时，只有两个节点取得了传输通道。其余节点可能未连接、缺少需要的分块或正在排队。

| 详情字段 | 如何理解 |
| --- | --- |
| 服务器 | 本次任务成功返回寻源结果的服务器数，不等于发送文件的机器数 |
| 来源 / 交换 | 去重后的候选地址数，以及对端交换额外发现的地址数 |
| 排队 / 通道 | 正在等待远端分配名额的节点，以及当前取得传输名额的节点 |
| 缓存 | 本次复用的同文件地址。每个文件最多 12 个，最多 32 个文件，保留 15 分钟，退出即清空 |
| Kad | 未配置、查询中、不可用或新增来源数。返回 0 不代表整个网络没有文件 |

运行期间，在活跃通道不足时会尝试复用服务器连接补源。支持传统 SX v3 与 SX2 v4 的部分交换格式。仅直接连接，不支持低 ID 回调。公共网络上的速度还受对端上传能力、排队和分块分布影响。

<details>
<summary>可选实验功能：启用或关闭 Kad2</summary>

将自己信任的 eMule 或 aMule 节点表副本命名为 nodes.dat，放到 FastGo.exe 同一目录，重新发起任务。移走该文件即可关闭。软件不会自动下载节点表。实现只读取部分带版本头的 v1–v3 格式，并发送有限次数的明文 UDP 查询。报文解析测试已通过，尚未完成真实公网 Kad 互通验证。不要把节点表附在公开 Issue 中。

</details>

## 公网实测

以下为历史数据，使用 WAN 1.1 在两条不同运营商的线路之间传输 256 MiB 合成文件，发送端标称上行 100 Mbps。每项先预热一次，再正式下载一次，按完整文件大小和耗时计算平均值。100 Mbps 换算为约 11.92 MiB/s，尚未扣除协议开销。

| 模式 | 正式平均速度 | 完成时间 |
| --- | ---: | ---: |
| HTTP 单线程 | 5.86 MiB/s | 43.69 秒 |
| HTTP 16 线程 | **11.76 MiB/s** | 21.77 秒 |
| HTTPS 单线程 | 5.78 MiB/s | 44.29 秒 |
| FTP | 5.89 MiB/s | 43.45 秒 |
| 显式 FTPS | 4.59 MiB/s | 55.83 秒 |
| SFTP | 4.88 MiB/s | 52.45 秒 |
| 磁力链接 | 5.29 MiB/s | 48.35 秒 |
| 种子文件 | 5.56 MiB/s | 46.02 秒 |
| eD2k 单来源 | 首次超时，复测 5.91 MiB/s | 复测 43.34 秒 |
| eD2k 四来源 | **11.44 MiB/s** | 22.37 秒 |

首轮 20 次中 19 次通过 SHA-256 校验。单来源正式测试在约 90.6 秒后因节点超时中断，单独复测两次均成功。电驴四来源是同一服务器的四个端口，BT 使用一个做种端。测试不覆盖公共网络寻源和排队，无法据此保证任意资源都能跑满带宽。

[原始记录](docs/wan-1.1.csv) · [单来源复测](docs/wan-1.1-retry.csv) · [前一轮对照与复现步骤](docs/BENCHMARKS.md)

## 自建测速服务

普通使用 FastGo 可以跳过本节。测速时把 WAN 工具放在提供上传带宽的一端，接收端使用另一条网络。使用同一台路由器后的两个设备无法可靠模拟跨运营商链路。

| 表单字段 | 示例地址 | 用途 |
| --- | --- | --- |
| 服务端网卡地址 | 192.168.1.20 | 测速服务绑定的本地网卡，也是路由器转发目标 |
| 客户端出口公网 IPv4 | 198.51.100.20 | 允许连接的下载电脑所在网络的出口 |
| 出口公网 IPv4 | 203.0.113.10 | 服务端路由器的外网地址，用来生成测速链接和节点地址 |

表中的公网地址为文档示例，不能直接用于测试。WAN 1.4 不会定时停止，测试后请停止服务、撤销临时规则和端口映射。客户端 IP 变化后需要同步更新白名单。

| 需要的服务 | TCP 端口 |
| --- | --- |
| HTTP、配置、种子与 tracker | 18880 |
| FTP、显式 FTPS 和被动数据 | 18881、18920–18923 |
| eD2k 模拟服务器和四个来源 | 18882–18886 |
| HTTPS、SFTP | 18904、18905 |
| BT 做种端 | 18910 |

只在自有设备上短时运行。路由器及系统防火墙都应限制来源地址。不要开启 DMZ。通过独立渠道核对窗口中的 TLS 指纹，测试结束后撤销映射和临时防火墙规则。服务自动停止不会删除路由器规则。

客户端脚本需按 [实验室说明](docs/BENCHMARKS.md) 准备源码与运行时。默认一轮完整测试传输约 5 GiB，未计重试和网络开销。

## 本地数据与隐私

安装程序默认把文件放在当前用户目录。按 Win+R，输入下面的路径可查看程序文件。目录名沿用旧版，实际版本请看窗口标题。

~~~text
%LOCALAPPDATA%\Programs\FastGo-2.0\FastGo
~~~

| 文件或目录 | 用途 | 备份建议 |
| --- | --- | --- |
| queue.json | 任务状态、地址、路径 | 完全退出后备份，不公开发送 |
| preferences.json | 界面偏好与调度配置 | 迁移前备份，在新电脑上复核路径 |
| 下载目录中的临时文件及分段目录 | 未合并的数据、分块校验信息 | 需要续传时保留，仅复制队列不能恢复进度 |
| nodes.dat | 可选 Kad2 节点表 | 仅使用可信副本，不随诊断日志上传 |

剪贴板检测可以关闭。P2P 下载会向对端暴露网络地址和文件标识，BT 下载期间可能上传数据。请只传输有权使用的内容。反馈问题前移除签名 URL、Cookie、代理账号、用户名和公网地址。

## 常见问题

<details>
<summary>点了关闭，为什么还提示程序正在运行？怎么卸载？</summary>

默认关闭会隐藏到托盘。从托盘菜单完全退出，再在 Windows 设置的「已安装的应用」中搜索 FastGo，或运行安装目录的 Uninstall.exe。卸载保留下载、任务和设置。准备换电脑时请先单独备份这些数据。
</details>

<details>
<summary>复制链接没有弹窗，或者只想手动粘贴怎么办？</summary>

检查顶部的剪贴板下载提示开关和任务列表。已处理的同一批链接会去重，剪贴板管理器重复写回不会反复提示。想重新添加时可直接粘贴到输入框。关闭提示后手动添加仍然可用。
</details>

<details>
<summary>显示了文件名和大小，磁力任务为什么还是 0%？</summary>

链接可自带文件名和预估大小。取得种子元数据和连接到有文件分块的对端仍需时间。检查详情里的连接数、做种数和错误信息。若本地种子能下载而磁力不行，请分别记录两条路径的现象。
</details>

<details>
<summary>SFTP 登录失败，FTP 能登录却无法列出数据怎么办？</summary>

先在同一 Windows 用户下验证 OpenSSH 的主机密钥和非交互登录，不要跳过密钥校验。FTP 登录走控制连接，传文件还需要被动数据端口。核对服务端公布的 IP、端口范围和两端防火墙。FTP 明文传输，请勿在不可信网络上使用真实密码。
</details>

<details>
<summary>安装包校验失败怎么办？</summary>

不要继续运行损坏的文件。重新从 Releases 下载 EXE，比较文件大小和 SHA-256。若摘要一致仍失败，请提供 Windows 版本、安装阶段、可用磁盘空间和已打码的报错截图。
</details>

## 开发与测试

~~~mermaid
flowchart LR
    A[输入框 / 剪贴板 / 浏览器助手] --> B[任务队列与调度]
    B --> C[HTTP 与分段写入]
    B --> D[FTP / FTPS / OpenSSH]
    B --> E[aria2 / libtorrent]
    B --> F[eD2k 寻源与校验]
    B --> G[媒体工具]
    B --> H[状态与速度统计]
~~~

| 目录或文件 | 主要职责 |
| --- | --- |
| App.cs、Shell.cs、Language.cs | 主界面、系统托盘、运行模式与语言 |
| Job.cs、Direct.cs、Mirrors.cs | 任务执行、直链处理与镜像 |
| Ed2k.cs | 服务器发现、来源交换、Kad2 查询、分块调度和校验 |
| Protocols.cs、TorrentSession.cs、lt/ | 外部传输协议及 BT 引擎适配 |
| TransferWindow.cs、TorrentPicker.cs | 任务详情与种子文件选择 |
| Extension/、Firefox/、Host.cs、Bridge.cs | 浏览器助手与桌面端通信 |
| Setup.cs、Registration.cs、Uninstall.cs | 安装、系统登记及卸载 |
| lab/ | 多协议测速客户端、服务端与本机验证脚本 |

在 Windows x64 的 PowerShell 7 中进入源码目录。默认测试使用本机模拟节点。长测试额外等待实际补源周期。

~~~powershell
.\build.cmd
.\test.ps1
.\test.ps1 -Long
.\FastGo.exe
~~~

源码不包含第三方可执行文件。核心编译与完整安装包构建所需依赖不同。打包前请阅读 [构建指南](docs/BUILD.md) 和 [第三方组件清单](THIRD_PARTY.md)。

## 参与项目

[提交问题](https://github.com/Directioning/FastGo/issues/new/choose) · [贡献指南](CONTRIBUTING.md) · [安全报告](SECURITY.md) · [版本记录](CHANGELOG.md)

复现性能问题时请附协议、文件大小、分段数、活跃通道、预热与正式耗时，并说明是否使用代理。请使用可以公开的合成文件复现。

## 许可证

FastGo 自 2.2.7 起按 [GNU GPL 第 3 版](LICENSE)（GPL-3.0-only）发布。此前按 MIT 发布的代码保留[原许可声明](docs/LICENSE-MIT-legacy.txt)。第三方组件沿用各自许可。












# FastGo 飞速下载器

Windows 10 / 11 x64 · C# WinForms · [GPL-3.0-only](LICENSE) · [English](docs/README.en.md)

FastGo 把直链、种子和电驴任务放在同一个队列里。默认使用低占用模式，想让大文件尽快传完，可以切到全速并观察每个任务的平均速度、峰值、最低速度和剩余时间。

[快速构建](#快速构建) · [测速方法与结果](docs/BENCHMARKS.md) · [更新记录](CHANGELOG.md) · [参与开发](CONTRIBUTING.md) · [安全与隐私](SECURITY.md)

## 从第一个任务开始

1. 运行 FastGo.exe，选择保存目录。批量添加时推荐每行一个链接，保留 URL 中的标点。
2. 点击「添加下载」。也可以打开 .torrent 文件，或启用剪贴板提示，确认后再下载。
3. 打开「详情」查看活动通道。右键删除任务时，可以选择是否同时删除文件。

| 入口 | 使用条件 |
| --- | --- |
| HTTP、HTTPS | 支持 Range 的服务器可用多段下载。服务器拒绝范围请求时，并发数不会等比例提高速度。 |
| FTP、显式 FTPS | 需要服务器允许数据连接，FTPS 需要有效证书。 |
| SFTP | 使用 Windows OpenSSH 客户端，先核实主机密钥并配置非交互登录。 |
| BitTorrent、磁力链接 | 根据模式与输入使用 aria2 或 Python libtorrent。请自行准备相应组件。 |
| eD2k | 内置服务器寻源、来源交换、排队和文件分块校验。仅直接连接，不提供低 ID 回调。 |

## 快速构建

在 Windows x64 上安装 .NET Framework 4.8，并在项目根目录用 PowerShell 7 执行以下命令。核心编译使用 Windows 自带的 Framework64 C# 编译器，无需下载媒体工具。

~~~powershell
.\build.cmd
.\test.ps1
.\FastGo.exe
~~~

源码仓库不附带第三方可执行文件。核心构建可用于直链与 eD2k。其他协议所需组件、浏览器扩展与完整打包步骤见 [构建指南](docs/BUILD.md)。请勿将源码 ZIP 当作安装程序。

## eD2k 来源诊断

「详情」显示服务器数、去重来源、交换新增、Kad、缓存、排队与活动通道。来源数包括已发现但未传送数据的节点。

- 同一进程对同一文件最多暂存 12 个曾传输数据的地址，保留 15 分钟，最多 32 个文件。退出后清空。
- 可选实验功能：把可信的 eMule 或 aMule nodes.dat 副本放在 FastGo.exe 旁，再新建任务。移走文件即可关闭。读取有版本头的 v1–v3 节点表，使用有限次数的明文 Kad2 UDP 查询。
- 不自动下载公共节点表。未配置时依靠服务器和来源交换。仅覆盖部分 Kad2 格式，未完成真实 Kad 网络互通验证。
- 使用 P2P 时，对方可能看到你的 IP 和文件标识。请只下载和分享你有权使用的内容。

## 许可

FastGo 原创代码按 GNU GPL 第 3 版授权，仅限该版本。第三方组件遵循各自许可。详见 [LICENSE](LICENSE) 和 [第三方组件](THIRD_PARTY.md)。

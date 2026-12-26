# FastGo 性能实验室

## 一次 100 Mbps 上行跨网实测

FastGo 2.2.0 源码，Windows x64，发送端与接收端使用不同运营商。每次传输 256 MiB 合成文件，依次运行一次预热、一次正式下载。下表为应用层平均 MiB/s。八次 SHA-256 均匹配。

| 模式 | 预热 | 正式 | 正式耗时 |
| --- | ---: | ---: | ---: |
| HTTP 单线程 | 5.89 | 5.88 | 43.56 s |
| HTTP 16 线程 | 11.79 | 11.69 | 21.91 s |
| eD2k 单来源 | 1.57 | 5.88 | 43.52 s |
| eD2k 四来源 | 11.41 | 11.31 | 22.64 s |

eD2k 单来源预热耗时 163 秒，出现零速窗口，原因尚未确定。单轮结果不能代表稳定性能。四个来源为同一主机的四个 TCP 端口，客户端在隔离目录编译并限定为该测试服务器。结果不衡量公共 Kad、积分排队或真实资源可用性，也不能推断其他协议的公网带宽。

## 复现方法

1. 在 lab/server/runtime 准备 x64 Python 嵌入式运行环境，安装 libtorrent、cryptography、paramiko 及依赖。隔离模式下应能正常导入。运行 lab/server/Build.ps1，构建前移走上次生成的 runtime.zip。
2. 在 lab/server 目录运行 runtime/python.exe -I -B test.py 可做本机检查。全协议测试依赖开发端已准备好的可选组件和 Windows OpenSSH。应用层白名单拒绝非指定客户端，路由器和系统防火墙仍须限制入站来源。
3. 异地部署只在自有服务器上进行，按 [端口说明](../lab/server/使用说明.txt) 配置。客户端使用 PowerShell 7.4 或更高版本。确认服务器 TLS 指纹后运行以下命令，将占位符替换为真实值，不要把真实值提交到 Git。
   
~~~powershell
.\lab\Run-Wan.ps1 -Server <IPv4> -Pin <SHA256> -Rounds 1
~~~

不传指纹只跑 HTTP 和 eD2k。传指纹会增加 HTTPS、FTP、显式 FTPS、SFTP、BT 磁力与种子。运行后检查 lab/Reports 下的 raw.csv，Round 0 为预热，Valid 应全部为 True。短传输可能没有完整采样窗口，负值表示缺失。优先使用文件大小除以总时间，避免把短时缓冲峰值当作线路速度。测速期间不要同时运行其他占满带宽的任务。

# 构建与排错

在干净目录中运行 build.cmd。它调用 Framework64 v4.0.30319 下的 csc.exe，生成 FastGo.exe 与浏览器通信程序 FastGoHost.exe。使用项目内的 FastGo.ico。

- Windows OpenSSH 提供 sftp.exe。使用系统受信任的主机配置。
- BT 种子路径需要根目录中的 aria2c.exe。全速磁力引擎使用 lt/python.exe 与 lt/engine.py，在隔离的 Windows x64 Python 嵌入式环境中安装匹配的 libtorrent 和 VC++ 运行库。通过 lt/python.exe -I -c "import libtorrent" 检查。
- Extension 与 Firefox 分别为浏览器扩展源码。浏览器通信依赖安装程序登记的 Native Messaging 主机。开发时请核对扩展 ID。
- 视频工具为可选依赖。先检查 components.ps1 再运行。它会联网获取上游组件。使用可信来源并核实摘要。
- 完整安装包需要单独准备发行目录。请按 release.ps1 的清单补齐 aria2c、Node、FFmpeg、ffprobe、yt-dlp、lt、aria2 与 licenses，包含对应许可和应提供的第三方源码。在全新目录运行 release.ps1。不要把用户配置、缓存或本地测试文件放入打包目录。默认源码检出仅保证核心编译，未锁定第三方运行时。

## 测试

test.ps1 使用模拟服务器测试普通传输、分块恢复、两种来源交换和 Kad 报文。加 -Long 会额外等待真实的两分钟补源周期。不需要公网做种。完整测速请看 [实验室说明](BENCHMARKS.md)。

## 2.3.0 的验证步骤

在 Windows x64、PowerShell 7 和 .NET Framework 4.8 环境执行。改版本时先修改 VERSION，运行 ./sync-version.ps1 后检查差异。核心测试不要求下载第三方引擎。

~~~powershell
./build.cmd
./test.ps1
./integration.ps1
~~~

test-links.ps1 生成随机测试协议名，只使用当前用户临时注册项。integration.ps1 会创建测试目录，启动回环 HTTP 服务并在独立窗体中测量 Tick。测试目录不应加入 Git。

## 编译 WAN 1.4 服务

在 lab/server/runtime 中准备 Windows x64 嵌入式 Python、匹配的 libtorrent、paramiko、cryptography 及其依赖，确保隔离模式能导入这些模块。runtime.zip 必须为新建文件。在 lab/server 运行 ./Build.ps1。请勿打包开发机证书、密钥、虚拟环境或配置。服务生成合成数据，只应在自有机器上使用。默认不自动停止，按包内说明限制客户端并在使用后撤销规则。

本机已安装 FastGo 且回环测试端口空闲时，从 lab/server 执行 python telemetry.py。该测试启动四个本机节点，检查其他回环地址被拒绝、四个端口累计发送至少 64 MiB、采样时间单调递增。公网复测与安装包摘要见[验证记录](validation-2.3.0.md)。

## 浏览器接管和设置保存回归

在已登录的 Windows 桌面会话中，安装 Node.js 22 或更新版本、Playwright、Chrome 和 Edge。确保 Node 能加载 playwright 模块。在仓库根目录运行：

    pwsh -NoProfile -File tests/windows-smoke.ps1

脚本会编译隔离副本，使用独立的浏览器配置和临时的当前用户 Native Messaging 注册项。它验证设置保存失败后的真实弹窗，以及两个浏览器接管和失败回退后的文件 SHA-256。Chrome 通过 Playwright 调试管道加载测试扩展。测试窗口可能短暂出现，请勿操作。该测试不覆盖日常浏览器配置和已安装的 Host 注册。

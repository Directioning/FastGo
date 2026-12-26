# 构建与排错

在干净目录中运行 build.cmd。它调用 Framework64 v4.0.30319 下的 csc.exe，生成 FastGo.exe 与浏览器通信程序 FastGoHost.exe。使用项目内的 FastGo.ico。

- Windows OpenSSH 提供 sftp.exe。使用系统受信任的主机配置。
- BT 种子路径需要根目录中的 aria2c.exe。全速磁力引擎使用 lt/python.exe 与 lt/engine.py，在隔离的 Windows x64 Python 嵌入式环境中安装匹配的 libtorrent 和 VC++ 运行库。通过 lt/python.exe -I -c "import libtorrent" 检查。
- Extension 与 Firefox 分别为浏览器扩展源码。浏览器通信依赖安装程序登记的 Native Messaging 主机。开发时请核对扩展 ID。
- 视频工具为可选依赖。先检查 components.ps1 再运行。它会联网获取上游组件。使用可信来源并核实摘要。
- 完整安装包需要单独准备发行目录。请按 release.ps1 的清单补齐 aria2c、Node、FFmpeg、ffprobe、yt-dlp、lt、aria2 与 licenses，包含对应许可和应提供的第三方源码。在全新目录运行 release.ps1。不要把用户配置、缓存或本地测试文件放入打包目录。默认源码检出仅保证核心编译，未锁定第三方运行时。

## 测试

test.ps1 使用模拟服务器测试普通传输、分块恢复、两种来源交换和 Kad 报文。加 -Long 会额外等待真实的两分钟补源周期。不需要公网做种。完整测速请看 [实验室说明](BENCHMARKS.md)。

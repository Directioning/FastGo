# 第三方组件

此仓库提供 FastGo 源码与适配代码。运行时组件请从各项目获取。构建二进制发行版前按具体版本检查其许可、版权通知与源码提供要求。

- [aria2](https://github.com/aria2/aria2) 和 [libtorrent](https://www.libtorrent.org/) 用于 BitTorrent。
- [Python](https://www.python.org/)、[Paramiko](https://www.paramiko.org/) 和 [cryptography](https://cryptography.io/) 用于可选引擎或测试服务。
- [OpenSSH](https://www.openssh.com/) 用于 SFTP。
- [yt-dlp](https://github.com/yt-dlp/yt-dlp)、[FFmpeg](https://ffmpeg.org/)、[Node.js](https://nodejs.org/) 和 [Deno](https://deno.com/) 用于可选媒体功能。

eD2k 互通实现参考 [aMule](https://github.com/amule-project/amule) 的协议字段和消息定义。服务器地址快照来源见 Ed2k.cs，不保证在线。

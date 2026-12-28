# FastGo 2.3.4 · HTTP 续传保护

服务器暂时忽略 Range 并返回 HTTP 200 时，已有分段记录的任务改用独立文件接收完整响应。中途暂停或失败时保留原分段和进度，成功提交后清理旧文件。回退期间可能需要额外一个完整文件大小的磁盘空间。该保护针对已有 v2.map 的任务，不能恢复旧版本已经删除的进度。
## 验证记录

在 2.3.3 运行新版 Integration.cs，暂停完整响应后出现 fallback lost checkpoint。2.3.4 同一用例通过，暂停前后的分段记录逐字节相同，原文件哈希一致。恢复分段后复用 2.5 MiB，下载剩余 13.5 MiB，最终哈希匹配。第二个用例验证完整响应成功后无旧目录残留。

本机安装包 SHA-256 为 EA978953D0F55C83DF991C7B3A7DBC87DA1CC7BB89197AC29884CB9212641136。103 项组件、安装失败回滚及 70 项安装源码检查通过。安装程序和卸载登记版本一致，队列哈希未变。

以下为本机回环数据，运行 build.cmd、integration.ps1 和 test.ps1。未覆盖公网、实际断电或全协议长测。候选工作流加入集成测试，尚未在 GitHub 运行。

~~~text
PASS expired inbox messages cannot block fresh work
history=10,median_tick_ms=0.03,p95_ms=0.03
history=100,median_tick_ms=0.03,p95_ms=0.03
history=1000,median_tick_ms=0.06,p95_ms=0.07
save UI median/P95=0.65/0.93 ms, disk=17.48/19.46, unchanged=0.77/0.94
PASS coalescing, ordering, removal, mirrors and exact JSON
history=10000,median_tick_ms=0.43,p95_ms=0.46
OK interrupted non-Range fallback kept checkpoint and bytes
OK resume across profiles 2621440+14155776
OK complete fallback cleaned old checkpoint
OK interrupted response retry
OK no Range
OK mirrors and invalid hash rejection
OK throttle 4.29
parallel=4,slow=False,s=[1.042,1.052,1.074],MiB/s=15.21
parallel=16,slow=False,s=[0.756,0.779,0.952],MiB/s=20.54
parallel=4,slow=True,s=[1.714,1.826,1.963],MiB/s=8.76
parallel=16,slow=True,s=[1.274,1.290,1.455],MiB/s=12.40
OK Kad2 packet, private IP and wrong target
完成  205ms
完成  197ms
PASS exact part boundary
完成  223ms
valid 完成  412ms
pass 0 55.65 ms, deferred=0
pass 1 0.51 ms, deferred=38912000
final verification 50 ms
pass 2 55.31 ms, deferred=0
pass 3 7.61 ms, deferred=38912000
PASS changed content with restored timestamp rejected
missing 完成  251ms
corrupt 完成  261ms
complete 完成  58ms
resume 完成  233ms
shared=False rate=5.105 MiB/s
shared=True rate=5.139 MiB/s
managed share=0.50 combined=3.88 MiB/s with 2 MiB/s reserved
PASS default protection, quoting, uninstall ownership
~~~

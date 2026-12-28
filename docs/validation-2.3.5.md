# FastGo 2.3.5 · HTTP 分段记录校验

新写入的 FG3 记录附带 SHA-256，读取时先检查长度和摘要，再恢复分段。记录损坏时从头下载，避免跳过缺失的数据。记录读取发生磁盘访问错误时停止操作，保留已有文件。仍可读取正常的 FG2 记录。旧记录没有摘要，无法追溯检测所有旧损坏。降级到旧版可能重新下载。分段记录校验不覆盖临时文件内容，重要文件建议提供可信的预期哈希。
## 验证

在 2.3.4 使用新版 Integration.cs，把第一个待下载区间的起点向后移动 4096 字节，程序生成了内容错误的完成文件。新版在源码构建和安装版隔离测试中均通过。分别测试有效范围内的偏移损坏、截短一个字节和正常旧格式。前两项完整重下 16 MiB，旧格式只补齐缺失字节。测试工具逐个对比文件 SHA-256。

安装包 SHA-256 为 7D026A6C3787840E1109DCC7DF3344C55CD387031C0C435796CE0E1EBF436397。103 组件校验、回滚和 70 项检查通过。升级前后队列哈希相同。以下为本地安装版集成和候选源码协议测试，未测公网和实际断电。

~~~text
PASS expired inbox messages cannot block fresh work
history=10,median_tick_ms=0.03,p95_ms=0.03
history=100,median_tick_ms=0.04,p95_ms=0.04
history=1000,median_tick_ms=0.06,p95_ms=0.07
save UI median/P95=0.78/2.15 ms, disk=25.04/28.54, unchanged=0.91/1.75
PASS coalescing, ordering, removal, mirrors and exact JSON
history=10000,median_tick_ms=0.41,p95_ms=0.58
OK checkpoint shifted downloaded 16777216
OK checkpoint truncated downloaded 16777216
OK checkpoint legacy downloaded 14352384
OK interrupted non-Range fallback kept checkpoint and bytes
OK resume across profiles 2424832+14352384
OK complete fallback cleaned old checkpoint
OK interrupted response retry
OK no Range
OK mirrors and invalid hash rejection
OK throttle 4.09
parallel=4,slow=False,s=[1.042,1.065,1.070],MiB/s=15.02
parallel=16,slow=False,s=[0.772,0.777,0.810],MiB/s=20.59
parallel=4,slow=True,s=[1.721,1.767,1.781],MiB/s=9.06
parallel=16,slow=True,s=[1.272,1.283,1.359],MiB/s=12.47
OK Kad2 packet, private IP and wrong target
完成  233ms
完成  204ms
PASS exact part boundary
完成  252ms
valid 完成  447ms
pass 0 77.92 ms, deferred=0
pass 1 0.75 ms, deferred=38912000
final verification 66 ms
pass 2 64.44 ms, deferred=0
pass 3 13.03 ms, deferred=38912000
PASS changed content with restored timestamp rejected
missing 完成  267ms
corrupt 完成  261ms
complete 完成  69ms
resume 完成  259ms
shared=False rate=5.134 MiB/s
shared=True rate=5.148 MiB/s
managed share=0.50 combined=3.88 MiB/s with 2 MiB/s reserved
PASS default protection, quoting, uninstall ownership
~~~

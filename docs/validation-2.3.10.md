# 2.3.6 至 2.3.10 合并验证

本机从 2.3.5 一次升级至 2.3.10。安装包 SHA-256 为 6D384B88CD3AFF4BDD8AED4B99345D6EF3CCE2BFC24F21D2C0AE49F6FEEC60B8。103 个组件、升级回滚、70 项检查通过，程序和卸载项版本为 2.3.10.0。升级前后队列哈希一致。

## 公网

100 Mbps 联通测试服务，每轮 256 MiB，11 项各一次预热和一次正式测试，共 22 次，全部文件 SHA-256 匹配。使用本批开发源码编译的隔离测试程序，限定服务端模拟来源并调整 BT 发现和测试证书设置。公网测试启动后又改进了取消校验、无分段回退空间计算和队列清空逻辑。最终安装程序另做本地隔离回归。两轮不足以证明长期表现。单来源和多来源指服务端模拟节点，均在同一台服务器上。

|测试项|预热 MiB/s|正式轮均速 MiB/s|校验通过 / 预期|
|---|---:|---:|---:|
|http1|5.9|5.91|2 / 2|
|http16|10.54|11.87|2 / 2|
|ed1|5.76|5.91|2 / 2|
|ed4|9.95|11.47|2 / 2|
|https1|5.02|5.05|2 / 2|
|ftp|5.9|5.9|2 / 2|
|ftps|5.69|5.87|2 / 2|
|sftp|5.13|4.86|2 / 2|
|bt1|3.04|5.39|2 / 2|
|torrent|9.9|5.39|2 / 2|
|bt4|10.1|5.4|2 / 2|

HTTP 多分段与 eD2k 四来源本轮可接近专线带宽。BT 四节点两次都观察到四条连接，正式轮速度仍接近单来源。种子文件与四节点磁力链接均有明显波动。下一轮应采集每个节点的有效传输字节、等待时间和首块耗时，交替测试不同来源数。仅凭连接数不足以判断并行传输情况。

## 安装版隔离集成及源码协议测试

异常退出通过隔离子进程直接退出模拟，没有切断主机电源。容量不足通过超过可用空间的请求和拦截文件调整长度模拟，未实际写满磁盘。没有进行 24 小时压力测试。

~~~text
PASS queue primary
PASS queue backup
PASS queue staged
PASS queue invalid
PASS expired inbox messages cannot block fresh work
history=10,median_tick_ms=0.02,p95_ms=0.03
history=100,median_tick_ms=0.02,p95_ms=0.03
history=1000,median_tick_ms=0.10,p95_ms=0.23
save UI median/P95=0.78/1.32 ms, disk=27.33/35.42, unchanged=0.91/2.45
PASS coalescing, ordering, removal, mirrors and exact JSON
history=10000,median_tick_ms=0.48,p95_ms=1.50
PASS abrupt process exit; reused bytes 8454096
OK checkpoint shifted downloaded 16777216
OK checkpoint truncated downloaded 16777216
OK checkpoint legacy downloaded 14221312
OK checkpoint fg3 downloaded 14221312
OK checkpoint content downloaded 16777216
OK checkpoint staged downloaded 14221312
OK checkpoint badstage downloaded 14221312
OK checkpoint space downloaded 14221312
OK interrupted non-Range fallback kept checkpoint and bytes
OK resume across profiles 2555904+14221312
OK complete fallback cleaned old checkpoint
OK interrupted response retry
OK no Range
OK mirrors and invalid hash rejection
OK throttle 4.08
parallel=4,slow=False,s=[1.050,1.051,1.052],MiB/s=15.23
parallel=16,slow=False,s=[0.766,0.791,0.798],MiB/s=20.23
parallel=4,slow=True,s=[1.706,1.762,1.763],MiB/s=9.08
parallel=16,slow=True,s=[1.295,1.327,1.339],MiB/s=12.06
OK Kad2 packet, private IP and wrong target
完成  225ms
完成  254ms
PASS exact part boundary
完成  305ms
valid 完成  469ms
pass 0 68.29 ms, deferred=0
pass 1 0.54 ms, deferred=38912000
final verification 56 ms
pass 2 59.99 ms, deferred=0
pass 3 12.60 ms, deferred=38912000
PASS changed content with restored timestamp rejected
missing 完成  263ms
corrupt 完成  278ms
complete 完成  65ms
resume 完成  273ms
shared=False rate=5.143 MiB/s
shared=True rate=5.151 MiB/s
managed share=0.50 combined=3.87 MiB/s with 2 MiB/s reserved
PASS default protection, quoting, uninstall ownership
~~~

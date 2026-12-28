# FastGo 2.3.15 合并回归

安装包 SHA-256 为 29CF6F777AF53BFBCBBC07DC047CF2B345CC53FEE2E14B6F8C708ADBE65A263E。初版安装后发现动态修改请求上限对既有连接效果有限，调整握手前的初始窗口和请求排队时间后重新打包并覆盖安装。同批两次安装均通过 71 项检查，升级前后队列哈希一致，最终主程序、引擎和安装源一致。103 个安装组件检查、升级失败回滚和调度单测通过。

## 公网对照

A 为 2.3.10，B 为最终安装版 2.3.15。中间调试版另做同样的十项测试，未混入本表。每组两轮，每轮每项 256 MiB，30 个测试文件全部通过 SHA-256 校验。通过隔离副本运行安装版程序，测试脚本关闭 DHT、指定 IPv4 和受控来源，用相同采样方法记录节点。四节点位于同一台服务端，种子任务启用可信多端口选项。先后运行，公网状态会变化。首批数据时间是测试工具首次看到任务进度的时间。

单节点首批数据从 4.26～4.33 秒降至 1.64～1.85 秒。旧版单节点第一次存在明显停顿，不能把两轮均值变化当作稳定提速。四节点和种子下载仍有约 5.7 与 11 MiB/s 两档。四节点较慢一轮也全部传输了数据，不能归因于只有一个节点工作。HTTP 单连接仍约 5.9 MiB/s。后续需比较服务端每个 TCP 流的发送量、重传与停顿。未验证公网普通种群、长时间运行或不同运营商。

节点列格式为节点编号=采样区间新增 MiB/传输中段待收请求中位数/有请求且对方已放行但无进展的采样秒数。约每秒采样，首尾可能遗漏，不能当成文件实际长度。请求窗口为调度目标，观测队列可以超出设定值。

|Case|Round|MiB|A MiB/s|B MiB/s|A first ms|B first ms|A peers|B peers|
|---|---|---|---|---|---|---|---|---|
|http1|0|256|5.87|5.90|163.1|133.0|||
|bt1|0|256|3.07|5.67|4331.9|1848.7|1=251.7/988/15.4|1=254.9/570/0.0|
|http16|0|256|11.86|11.74|130.6|106.7|||
|bt4|0|256|5.31|11.03|4214.0|1643.5|1=138.9/685/0.0 2=16.7/146/4.1 3=20.5/152/0.0 4=79.5/431/0.0|1=86.7/252/0.0 2=68.4/196/0.0 3=39.1/94/0.0 4=56.0/153/0.0|
|torrent|0|256|10.03|5.69|4368.5|1774.9|1=40.5/268/0.0 2=66.8/610/0.0 3=85.7/752/0.0 4=59.1/544/0.0|1=65.6/131/1.0 2=73.1/144/0.0 3=67.3/100/0.0 4=44.9/61/0.0|
|http1|1|256|5.88|5.90|134.5|156.3|||
|bt1|1|256|5.41|5.74|4257.7|1643.1|1=251.0/1173/0.0|1=250.5/480/0.0|
|http16|1|256|11.64|11.72|163.0|138.7|||
|bt4|1|256|10.11|5.74|4169.0|1642.8|1=64.6/462/0.0 2=86.1/785/0.0 3=61.2/679/0.0 4=40.3/342/0.0|1=54.0/88/0.0 2=80.8/116/0.0 3=63.0/120/0.0 4=53.5/80/0.0|
|torrent|1|256|5.34|11.09|4299.1|1759.1|1=69.9/398/0.0 2=41.8/296/0.0 3=90.6/496/0.0 4=53.1/361/0.0|1=64.5/358/0.0 2=66.3/204/0.0 3=62.4/310/0.0 4=60.3/201/0.0|

## 安装版隔离集成及候选源码测试

~~~text
PASS queue primary
PASS queue backup
PASS queue staged
PASS queue invalid
PASS expired inbox messages cannot block fresh work
history=10,median_tick_ms=0.02,p95_ms=0.03
history=100,median_tick_ms=0.03,p95_ms=0.03
history=1000,median_tick_ms=0.06,p95_ms=0.09
save UI median/P95=0.96/2.61 ms, disk=30.34/39.20, unchanged=1.11/2.16
PASS coalescing, ordering, removal, mirrors and exact JSON
history=10000,median_tick_ms=0.46,p95_ms=0.55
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
OK throttle 4.09
parallel=4,slow=False,s=[1.045,1.067,1.107],MiB/s=14.99
parallel=16,slow=False,s=[0.769,0.769,0.787],MiB/s=20.80
parallel=4,slow=True,s=[1.696,1.769,1.785],MiB/s=9.04
parallel=16,slow=True,s=[1.263,1.263,1.269],MiB/s=12.67
OK Kad2 packet, private IP and wrong target
完成  199ms
完成  191ms
PASS exact part boundary
完成  242ms
valid 完成  458ms
pass 0 64.66 ms, deferred=0
pass 1 0.57 ms, deferred=38912000
final verification 54 ms
pass 2 57.63 ms, deferred=0
pass 3 11.74 ms, deferred=38912000
PASS changed content with restored timestamp rejected
missing 完成  268ms
corrupt 完成  250ms
complete 完成  77ms
resume 完成  253ms
shared=False rate=5.136 MiB/s
shared=True rate=5.153 MiB/s
managed share=0.50 combined=3.86 MiB/s with 2 MiB/s reserved
PASS default protection, quoting, uninstall ownership
~~~

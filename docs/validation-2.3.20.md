# FastGo 2.3.16 至 2.3.20 合并验证

客户端已安装，最终版安装包 SHA-256 为 C9A6F8D422AB500D1DE174155F0754C18CEE064EDD5227455A7EFE9E57BE4FA5。两次安装核对了队列、引擎和主程序哈希及卸载登记，71 项检查、103 项安装组件验证和升级回滚通过。

## 公网与局限

使用同一台自建服务器的 256 MiB 文件，测试程序使用安装版隔离副本，限定 IPv4 和来源，关闭 DHT。初版十次全部通过校验。随后调整单节点持续低速恢复判断，最终版再测单来源两次，均完成且内容正确。首轮 44.68 秒，第二轮 239.89 秒。第二轮从启动即低速，约 104 秒观察到重连，未立即恢复。旧轨迹回放在第 18.9 秒满足提前恢复的采样条件，仅表示触发条件，不能推断实际节省时间。尚未解决单节点低速问题。

公网服务的 /bt-stats.json 返回 404。WAN 1.5 仅在本机环回验证。每次只测试一组，无法排除线路时段波动。独立 HTTP 工具对相同数据按正反序测试，出现两档速度，不能凭此判定运营商限速。多节点第二轮仍有两个节点存在待收请求却累计约 12 和 5 秒未传输的情况。下一步需要同一时间窗口的两端数据。

### 合并批次公网记录
~~~csv
"Build","Case","Round","MiB","Seconds","MiBps","FirstObservedMs","Channels","Valid"
"initial","http1","0","256","43.5263","5.88","139.1","1","True"
"initial","bt1","0","256","82.6605","3.10","1726.0","1","True"
"initial","http16","0","256","21.5709","11.87","131.4","8","True"
"initial","bt4","0","256","22.6001","11.33","1683.0","4","True"
"initial","torrent","0","256","22.9180","11.17","1786.3","4","True"
"initial","http1","1","256","43.3462","5.91","108.8","1","True"
"initial","bt1","1","256","44.9338","5.70","1656.8","1","True"
"initial","http16","1","256","21.7060","11.79","257.6","8","True"
"initial","bt4","1","256","34.3179","7.46","1662.5","4","True"
"initial","torrent","1","256","45.1191","5.67","1988.1","4","True"
"final","bt1","0","256","44.6825","5.73","1742.8","1","True"
"final","bt1","1","256","239.8871","1.07","2138.5","1","True"
~~~

### 独立 HTTP 对照
~~~csv
Flows,MiBps,Seconds,Valid
1,6.21,10.299,True
2,6.23,10.27,True
4,11.66,5.488,True
8,11.64,5.496,True
8,11.64,5.496,True
4,11.67,5.483,True
2,5.83,10.971,True
1,5.85,10.932,True
~~~

### A 为上批 2.3.15，B 为本批初版。节点列为编号=采样增量 MiB/待收中位数/等待秒数

|Case|Round|MiB|A MiB/s|B MiB/s|A first ms|B first ms|A peers|B peers|
|---|---|---|---|---|---|---|---|---|
|http1|0|256|5.90|5.88|133.0|139.1|||
|bt1|0|256|5.67|3.10|1848.7|1726.0|1=254.9/570/0.0|1=250.7/482/15.4|
|http16|0|256|11.74|11.87|106.7|131.4|||
|bt4|0|256|11.03|11.33|1643.5|1683.0|1=86.7/252/0.0 2=68.4/196/0.0 3=39.1/94/0.0 4=56.0/153/0.0|1=70.7/194/0.0 2=46.6/136/0.0 3=55.9/192/0.0 4=80.3/207/0.0|
|torrent|0|256|5.69|11.17|1774.9|1786.3|1=65.6/131/1.0 2=73.1/144/0.0 3=67.3/100/0.0 4=44.9/61/0.0|1=55.5/139/0.0 2=2.4/8/2.0 3=70.8/204/0.0 4=123.3/336/0.0|
|http1|1|256|5.90|5.91|156.3|108.8|||
|bt1|1|256|5.74|5.70|1643.1|1656.8|1=250.5/480/0.0|1=255.4/552/0.0|
|http16|1|256|11.72|11.79|138.7|257.6|||
|bt4|1|256|5.74|7.46|1642.8|1662.5|1=54.0/88/0.0 2=80.8/116/0.0 3=63.0/120/0.0 4=53.5/80/0.0|1=64.6/97/0.0 2=35.2/72/12.2 3=124.1/230/0.0 4=31.5/62/5.1|
|torrent|1|256|11.09|5.67|1759.1|1988.1|1=64.5/358/0.0 2=66.3/204/0.0 3=62.4/310/0.0 4=60.3/201/0.0|1=5.3/8/1.0 2=79.7/123/0.0 3=130.6/190/0.0 4=35.5/52/0.0|
## 压力测试

两版本按旧、新、新、旧的顺序各跑两组，每组 12 轮，每轮四任务，单任务约 64 MiB。每轮暂停并恢复一个任务，随机调度下断流次数不同，192 次校验均通过。以下为含模拟服务器和哈希校验在内的测试进程，不能等同桌面应用独立开销。进程 I/O 包含网络和文件操作。峰值工作集下降，CPU 合计增加约 5%，暂不宣称 CPU 有改善。

|组别|峰值工作集 MiB|CPU 毫秒|耗时毫秒|断流次数|
|---|---:|---:|---:|---:|
|旧 A|157|15684|30494|31|
|新 A|116|18042|29335|36|
|新 B|113|16494|30562|35|
|旧 B|157|17199|30194|35|

## 本机测试

WAN 1.5 使用 16 MiB 文件运行 11 项双轮测试，22 次通过，另验证四节点计数及非白名单访问拒绝。下方是最终安装版 HTTP 集成和候选源码协议测试。未进行真实断电和长时间耐久测试。

~~~text
PASS cleared transfer buffers in both modes
PASS queue primary
PASS queue backup
PASS queue staged
PASS queue invalid
PASS expired inbox messages cannot block fresh work
history=10,median_tick_ms=0.02,p95_ms=0.03
history=100,median_tick_ms=0.02,p95_ms=0.03
history=1000,median_tick_ms=0.05,p95_ms=0.06
save UI median/P95=0.81/1.17 ms, disk=24.93/27.48, unchanged=0.92/1.33
PASS coalescing, ordering, removal, mirrors and exact JSON
history=10000,median_tick_ms=0.40,p95_ms=0.47
PASS abrupt process exit; reused bytes 8454096
OK checkpoint shifted downloaded 16777216
OK checkpoint truncated downloaded 16777216
OK checkpoint legacy downloaded 14417920
OK checkpoint fg3 downloaded 14417920
OK checkpoint content downloaded 16777216
OK checkpoint staged downloaded 14417920
OK checkpoint badstage downloaded 14417920
OK checkpoint space downloaded 14417920
OK interrupted non-Range fallback kept checkpoint and bytes
OK resume across profiles 2359296+14417920
OK complete fallback cleaned old checkpoint
OK interrupted response retry
OK no Range
OK mirrors and invalid hash rejection
OK throttle 4.07
parallel=4,slow=False,s=[1.030,1.041,1.093],MiB/s=15.37
parallel=16,slow=False,s=[0.769,0.774,0.785],MiB/s=20.67
parallel=4,slow=True,s=[1.694,1.709,1.716],MiB/s=9.36
parallel=16,slow=True,s=[1.264,1.272,1.280],MiB/s=12.58
OK Kad2 packet, private IP and wrong target
完成  219ms
完成  208ms
PASS exact part boundary
完成  244ms
valid 完成  451ms
pass 0 67.16 ms, deferred=0
pass 1 0.69 ms, deferred=38912000
final verification 135 ms
pass 2 109.53 ms, deferred=0
pass 3 13.16 ms, deferred=38912000
PASS changed content with restored timestamp rejected
missing 完成  267ms
corrupt 完成  287ms
complete 完成  63ms
resume 完成  277ms
shared=False rate=5.135 MiB/s
shared=True rate=5.143 MiB/s
managed share=0.50 combined=3.87 MiB/s with 2 MiB/s reserved
PASS default protection, quoting, uninstall ownership
~~~

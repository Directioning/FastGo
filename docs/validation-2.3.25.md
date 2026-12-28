# 2.3.25 安装与回归

安装包 SHA-256 为 07A86D1F1A8F4FF5DB392D8DED737A02BBB9BD9FA25A3EFBD97E85AA2AC08E3C。103 个组件、升级回滚和 71 项检查通过，主程序与卸载登记为 2.3.25.0，真实队列升级前后 SHA-256 一致。

旧版 2.3.20 在 HTTP 响应头阻塞时未能在两秒内完成暂停。新版延迟从设置暂停标记起算，测试用独立进程和本机模拟服务，计时结果取决于机器和调度。损坏队列、配置和错误下载响应使用隔离样本。未实测真实断电、写满磁盘及公网下载。

## 安装版集成与源码协议回归

~~~text
PASS cleared transfer buffers in both modes
PASS settings backup recovery
PASS legacy locations and long names
PASS queue primary
PASS queue backup
PASS queue staged
PASS queue invalid
PASS expired inbox messages cannot block fresh work
history=10,median_tick_ms=0.06,p95_ms=0.19
history=100,median_tick_ms=0.05,p95_ms=0.05
history=1000,median_tick_ms=0.08,p95_ms=0.09
save UI median/P95=1.03/1.98 ms, disk=43.28/97.82, unchanged=1.08/1.65
PASS coalescing, ordering, removal, mirrors and exact JSON
history=10000,median_tick_ms=0.67,p95_ms=0.84
PASS blocked headers pause 9 ms
PASS blocked body pause 1 ms
PASS blocked ftp pause 1 ms
PASS abrupt process exit; reused bytes 8454096
PASS changed ETag and 403 preserve old progress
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
parallel=4,slow=False,s=[1.042,1.042,1.049],MiB/s=15.35
parallel=16,slow=False,s=[0.763,0.771,0.783],MiB/s=20.75
parallel=4,slow=True,s=[1.705,1.779,1.781],MiB/s=9.00
parallel=16,slow=True,s=[1.271,1.272,1.299],MiB/s=12.58
OK Kad2 packet, private IP and wrong target
完成  202ms
完成  196ms
PASS exact part boundary
完成  235ms
valid 完成  435ms
pass 0 63.56 ms, deferred=0
pass 1 0.49 ms, deferred=38912000
final verification 52 ms
pass 2 54.09 ms, deferred=0
pass 3 10.90 ms, deferred=38912000
PASS changed content with restored timestamp rejected
missing 完成  258ms
corrupt 完成  280ms
complete 完成  67ms
resume 完成  255ms
shared=False rate=5.136 MiB/s
shared=True rate=5.151 MiB/s
managed share=0.50 combined=3.87 MiB/s with 2 MiB/s reserved
PASS default protection, quoting, uninstall ownership
~~~

## 本机 WAN 1.5 回环测试（16 MiB，11 项双轮）
~~~csv
"Case","Round","MiB","Seconds","MiBps","FirstObservedMs","PeakMiBps","MinMiBps","ClientCPU","PeakWSMiB","Channels","Valid"
"http1","0","16","0.0760","210.41","59.2","-1.00","-1.00","0.00","34.7","1","True"
"http1","1","16","0.0307","521.42","20.1","-1.00","-1.00","0.00","34.9","0","True"
"http16","0","16","0.0301","531.14","23.4","-1.00","-1.00","0.00","35.7","0","True"
"http16","1","16","0.0367","435.73","13.5","-1.00","-1.00","0.00","36.1","1","True"
"ed1","0","16","0.1471","108.77","70.5","91.43","91.43","0.66","50.5","1","True"
"ed1","1","16","0.0705","226.86","16.8","-1.00","-1.00","0.00","59.8","1","True"
"ed4","0","16","0.0669","239.14","23.2","-1.00","-1.00","1.46","69.2","4","True"
"ed4","1","16","0.0688","232.60","20.3","-1.00","-1.00","2.84","84.0","4","True"
"https1","0","16","0.0882","181.35","42.3","-1.00","-1.00","0.00","87.7","1","True"
"https1","1","16","0.0480","333.36","15.8","-1.00","-1.00","2.03","87.7","1","True"
"ftp","0","16","0.0449","355.96","29.3","-1.00","-1.00","0.00","88.3","0","True"
"ftp","1","16","0.0321","498.83","18.0","-1.00","-1.00","0.00","88.3","0","True"
"ftps","0","16","0.0587","272.49","17.1","-1.00","-1.00","1.66","88.4","0","True"
"ftps","1","16","0.0406","393.75","14.9","-1.00","-1.00","2.40","89.1","0","True"
"sftp","0","16","0.3485","45.91","-1.0","0.00","0.00","0.00","91.4","0","True"
"sftp","1","16","0.2798","57.17","-1.0","0.00","0.00","0.00","91.6","0","True"
"bt1","0","16","1.0418","15.36","-1.0","-1.00","-1.00","0.09","95.8","1","True"
"bt1","1","16","0.6750","23.70","-1.0","-1.00","-1.00","0.29","95.8","1","True"
"torrent","0","16","1.2550","12.75","1137.9","148.39","148.39","0.23","95.9","0","True"
"torrent","1","16","0.8964","17.85","718.0","129.75","129.75","0.33","96.0","0","True"
"bt4","0","16","0.8651","18.50","-1.0","-1.00","-1.00","0.23","96.0","4","True"
"bt4","1","16","0.7851","20.38","-1.0","-1.00","-1.00","0.12","96.0","4","True"
~~~

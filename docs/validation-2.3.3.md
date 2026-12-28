# FastGo 2.3.3 · 本地候选版

- 英文模式补齐 BT、eD2k 隐私确认、任务重试、关机及部分输入错误提示。第三方引擎错误仍可能保留原文。
- eD2k 整块边界兼容省略末尾空块的校验表，要求与链接文件标识匹配。新增两种文件标识及错误、截短校验表用例。
- 升级后仅沿已验证重复文件的路径清理空子目录。保留最近回滚副本、未标记历史目录、用户文件和修改过的组件。
## 本机验证

安装包 SHA-256 为 1A4EA61AD920B633170E306D26EC5F2A0C5A1C3C4081BBD1CFCED0AF21EC96DA。103 个组件校验通过，模拟安装失败恢复成功。升级前后队列哈希一致，主程序和卸载项版本为 2.3.3.0，安装目录源码检查通过 70 项。

运行 build.cmd、test.ps1 和 integration.ps1。整块边界用构造校验表单测，模拟节点另行验证下载。以下为本机回环及模拟数据，不能推断公网提速。

~~~text
OK Kad2 packet, private IP and wrong target
完成  240ms
完成  193ms
PASS exact part boundary
完成  230ms
valid 完成  436ms
pass 0 63.93 ms, deferred=0
pass 1 0.63 ms, deferred=38912000
final verification 53 ms
pass 2 54.65 ms, deferred=0
pass 3 10.81 ms, deferred=38912000
PASS changed content with restored timestamp rejected
missing 完成  256ms
corrupt 完成  262ms
complete 完成  62ms
resume 完成  239ms
shared=False rate=5.134 MiB/s
shared=True rate=5.136 MiB/s
managed share=0.50 combined=3.90 MiB/s with 2 MiB/s reserved
PASS default protection, quoting, uninstall ownership
PASS expired inbox messages cannot block fresh work
history=10,median_tick_ms=0.02,p95_ms=0.03
history=100,median_tick_ms=0.02,p95_ms=0.03
history=1000,median_tick_ms=0.05,p95_ms=0.05
save UI median/P95=0.57/0.78 ms, disk=19.32/21.20, unchanged=0.69/0.89
PASS coalescing, ordering, removal, mirrors and exact JSON
history=10000,median_tick_ms=0.38,p95_ms=0.46
OK resume across profiles 2621440+14155776
OK interrupted response retry
OK no Range
OK mirrors and invalid hash rejection
OK throttle 4.10
parallel=4,slow=False,s=[1.038,1.055,1.062],MiB/s=15.17
parallel=16,slow=False,s=[0.768,0.773,0.779],MiB/s=20.69
parallel=4,slow=True,s=[1.704,1.709,1.780],MiB/s=9.36
parallel=16,slow=True,s=[1.267,1.276,1.290],MiB/s=12.54
~~~

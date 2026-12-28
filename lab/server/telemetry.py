import json,subprocess,http.client,time,sys
server=subprocess.Popen(["FastGo-WAN-1.5-x64.exe","--test","4"],stdin=subprocess.PIPE,stdout=subprocess.PIPE)
def read(host):
    c=http.client.HTTPConnection("127.0.0.1",18880,timeout=3,source_address=(host,0))
    try:
        c.request("GET","/bt-stats.json")
        return json.loads(c.getresponse().read())
    finally:c.close()
try:
    while True:
        line=server.stdout.readline()
        if not line:raise RuntimeError("service unavailable")
        if line.strip()==b"READY":break
    try:
        read("127.0.0.3")
        raise ValueError("foreign IP allowed")
    except (ConnectionError,http.client.RemoteDisconnected):pass
    a=read("127.0.0.1")
    assert a["service"]=="1.5"
    assert all(set(["pending","buffered","rtt_ms","delta","interval_ms","idle_ms","choked"])<=s.keys() for s in a["ports"])
    assert [s["port"] for s in a["ports"]]==list(range(18910,18914))
    subprocess.run(["pwsh","-NoProfile","-File","../Run-InstalledBT.ps1","-Server","127.0.0.1","-Compare","-InspectPeers"],check=True,timeout=140)
    time.sleep(2)
    b=read("127.0.0.1")
    print(b)
    assert b["unix_ms"]>a["unix_ms"] and sum(s["bytes"] for s in b["ports"])>=64*1048576
finally:
    server.stdin.close()
    server.wait(timeout=10)



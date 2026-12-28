import http.client,hashlib,time,sys,concurrent.futures,ipaddress
host=str(ipaddress.IPv4Address(sys.argv[1]))
M=1024*1024
def fetch(index,count):
    size=64*M//count
    x=index*size
    expected=hashlib.sha256(bytes(range(256))*(size//256)).digest()
    c=http.client.HTTPConnection(host,18880,timeout=15)
    try:
        t=time.perf_counter()
        c.request('GET','/bench.bin',headers={'Range':f'bytes={x}-{x+size-1}'})
        r=c.getresponse()
        assert r.status==206 and r.getheader('Content-Range')==f'bytes {x}-{x+size-1}/268435456'
        h=hashlib.sha256()
        while chunk:=r.read(131072):h.update(chunk)
        assert h.digest()==expected
        return t,time.perf_counter()
    finally:c.close()
print('Flows,MiBps,Seconds,Valid',flush=True)
for count in (1,2,4,8,8,4,2,1):
    with concurrent.futures.ThreadPoolExecutor(count) as pool:
        times=list(pool.map(lambda i:fetch(i,count),range(count)))
    duration=max(b for a,b in times)-min(a for a,b in times)
    print(count,round(64/duration,2),round(duration,3),True,sep=',',flush=True)

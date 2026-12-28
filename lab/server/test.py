import sys,subprocess,threading,queue,http.client
p=subprocess.Popen(['FastGo-WAN-1.5-x64.exe','--test']+sys.argv[1:],stdin=subprocess.PIPE,stdout=subprocess.PIPE,stderr=subprocess.STDOUT)
q=queue.Queue()
def read():
    for line in p.stdout:q.put(line.decode('gbk','replace').strip())
    q.put(None)
threading.Thread(target=read,daemon=True).start()
try:
    while True:
        s=q.get(timeout=15)
        print(s)
        if not s:raise RuntimeError('Startup failed')
        if s.startswith('PIN '):pin=s[4:]
        if s=='READY':break
    c=http.client.HTTPConnection('127.0.0.1',18880,timeout=3,source_address=('127.0.0.3',0))
    try:
        c.request('GET','/config.json')
        c.getresponse()
        raise RuntimeError('Unexpected access')
    except (ConnectionError,http.client.RemoteDisconnected):print('Foreign client denied')
    finally:c.close()
    subprocess.run(['pwsh','-NoProfile','-File','../Run-Wan.ps1','-Server','127.0.0.1','-Pin',pin],check=True,timeout=680)
finally:
    p.stdin.close()
    p.wait(timeout=8)







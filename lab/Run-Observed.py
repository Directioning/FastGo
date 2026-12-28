"""Run the installed-client matrix with optional WAN 1.5 counters."""
import csv, http.client, ipaddress, json, pathlib, subprocess, sys, time
from datetime import datetime, timezone
host=str(ipaddress.IPv4Address(sys.argv[1]))
def read():
    c=http.client.HTTPConnection(host,18880,timeout=3)
    try:
        c.request("GET","/bt-stats.json")
        r=c.getresponse()
        if r.status==404:return None
        if r.status!=200:raise ValueError("stats HTTP status "+str(r.status))
        data=json.loads(r.read(16384))
        if [p["port"] for p in data["ports"]]!=list(range(18910,18914)):raise ValueError("Expected 4 nodes")
        return data
    finally:c.close()
sample=read()
root=pathlib.Path(__file__).resolve().parent
args=["pwsh","-NoProfile","-File",str(root/"Run-InstalledBT.ps1"),"-Server",host,"-Compare","-InspectPeers"]
if host!="127.0.0.1":args.append("-Matrix")
with subprocess.Popen(args,stdout=subprocess.PIPE,stderr=subprocess.STDOUT) as client:
    first=client.stdout.readline().decode("utf-8-sig").strip()
    print(first,flush=True)
    folder=pathlib.Path(first)
    if folder.parent.resolve()!=(root/"Reports").resolve() or not folder.is_dir():
        raise RuntimeError("No result folder: "+client.stdout.read().decode(errors="replace"))
    if sample:
        fields="port bytes rate peers delta interval_ms idle_ms pending buffered choked rtt_ms".split()
        with (folder/"server.csv").open("w",newline="") as out:
            writer=csv.writer(out)
            writer.writerow(["client_ms","server_ms","case","round"]+fields)
            prev=0
            while True:
                if sample and sample["unix_ms"]!=prev:
                    prev=sample["unix_ms"]
                    case=["",""]
                    try:
                        last=(folder/"progress.csv").read_text(encoding="utf-8-sig").splitlines()[-1]
                        case=last.split(",")[:2]
                    except (OSError,IndexError,UnicodeError):pass
                    for row in sample["ports"]:
                        writer.writerow([time.time_ns()//1000000,prev]+case+[int(row[k]) if k in row else "" for k in fields])
                    out.flush()
                if client.poll() is not None:break
                time.sleep(.65)
                try:sample=read()
                except (OSError,ValueError,http.client.HTTPException):sample=None
    print(client.stdout.read().decode(errors="replace"))
    sys.exit(client.wait())

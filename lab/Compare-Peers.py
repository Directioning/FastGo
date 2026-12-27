import pathlib,sys,csv,statistics
for log in sys.argv[1:]:
    root=pathlib.Path(pathlib.Path(log).read_text(encoding='utf-8-sig').splitlines()[0])
    jobs={}
    for pid,t,k,total,rtt,q,choke in csv.reader((root/'lt/peer-samples.csv').open()):
        jobs.setdefault(pid,{}).setdefault(int(k),[]).append((float(t),int(total),int(rtt),int(q),int(choke)))
    rows=list(csv.DictReader((root/'raw.csv').open()))
    rows=[row for row in rows if row["Case"] in ("bt1","bt4","torrent")]
    assert len(rows)==len(jobs)
    for row,peers in zip(rows,jobs.values()):
        print(row['Case'],row['MiBps'],row['Valid'],end=' ')
        for k,p in sorted(peers.items()):
            mid=[s for s in p if 6<=s[0]<=float(row['Seconds'])-2] or p
            print('%d=%dMiB/%dms/q%d'%(k,sum(max(0,b[1]-a[1]) for a,b in zip(p,p[1:]))//1048576,statistics.median(s[2] for s in mid),statistics.median(s[3] for s in mid)),end=' ')
        print()

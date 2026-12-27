"""Compare complete wall-clock speed with the central 80% of each transfer."""
import csv,sys,pathlib,re
def summarize(log):
    root=pathlib.Path(pathlib.Path(log).read_text(encoding="utf-8-sig").splitlines()[0])
    samples={}
    with (root/'progress.csv').open(encoding='utf-8-sig') as f:
        for mode,r,t,b,*_ in csv.reader(f):
            match=re.search(r'传输 (\d+)',','.join(_))
            samples.setdefault((mode,r),[]).append((float(t),int(b)/1048576,int(match[1]) if match else None))
    with (root/'raw.csv').open(encoding='utf-8-sig') as f:
        for row in csv.DictReader(f):
            mode,r=row['Case'],row['Round']
            series=samples.get((mode,r),[])
            size=int(row['MiB'])
            mid=[(t,b,n) for t,b,n in series if size*.1<=b<=size*.9]
            rate=round((mid[-1][1]-mid[0][1])/(mid[-1][0]-mid[0][0]),3) if len(mid)>1 else ''
            active=[n for _,_,n in mid if n is not None]
            mean=round(sum(active)/len(active),2) if active else ''
            yield [pathlib.Path(log).stem,mode,r,size,row['Seconds'],row['MiBps'],rate,row['Channels'],row['Valid'],mean,max(active,default='')]
out=csv.writer(sys.stdout,lineterminator='\n')
out.writerow(['Run','Mode','Round','MiB','Seconds','MiBps','MiddleMiBps','Channels','Valid','MeanActiveMiddle','MaxActiveMiddle'])
for log in sys.argv[1:]:out.writerows(summarize(log))


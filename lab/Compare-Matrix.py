"""Compare sequential installed-client matrix runs without exposing peer addresses."""
from pathlib import Path
from statistics import median
import csv, sys

def matrix(log):
    root = Path(Path(log).read_text(encoding="utf-8-sig").splitlines()[0])
    with (root/"raw.csv").open(encoding="utf-8-sig") as source:
        rows = list(csv.DictReader(source))
    expected = ["http1","bt1","http16","bt4","torrent"]
    if len(rows)<10 or len(rows)%5:
        raise ValueError("Incomplete matrix")
    sessions = {}
    with (root/"lt"/"peer-samples.csv").open() as samples:
        for pid,sec,peer,total,rtt,queue,choked in csv.reader(samples):
            sessions.setdefault(pid,{}).setdefault(peer,[]).append(
                (float(sec),int(total),int(rtt),int(queue),int(choked)))
    if len(sessions)!=len(rows)*3//5:
        raise ValueError("Missing or unexpected peer sessions")
    groups = iter(sessions.values())
    for i,row in enumerate(rows):
        case = row["Case"]
        if case!=expected[i%5] or int(row["Round"])!=i//5 or row["Valid"]!="True":
            raise ValueError("Missing, reordered or failed case")
        detail=[]
        if case not in ("http1","http16"):
            for peer,points in sorted(next(groups).items()):
                # The final sample precedes completion. Values are sampled, not file totals.
                sample=[p for p in points if 6<=p[0]<=float(row["Seconds"])-2] or points
                idle=sum(b[0]-a[0] for a,b in zip(points,points[1:]) if a[1]==b[1] and b[3]>0 and not b[4])
                received=sum(max(0,b[1]-a[1]) for a,b in zip(points,points[1:]))
                detail.append(f"{int(peer)+1}={received/1048576:.1f}/{median(p[3] for p in sample):.0f}/{idle:.1f}")
        yield (case,row["Round"],row["MiB"],row["MiBps"],row["FirstObservedMs"]," ".join(detail))

a,b=[list(matrix(path)) for path in sys.argv[1:]]
if [r[:3] for r in a]!=[r[:3] for r in b]:
    raise ValueError("Different test matrices")
print("|Case|Round|MiB|A MiB/s|B MiB/s|A first ms|B first ms|A peers|B peers|")
print("|---|---|---|---|---|---|---|---|---|")
for left,right in zip(a,b):
    print("|"+"|".join((*left[:3],left[3],right[3],left[4],right[4],left[5],right[5]))+"|")

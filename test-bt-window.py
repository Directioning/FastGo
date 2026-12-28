"""Run scheduler tests without requiring libtorrent in a source checkout."""
import ast
from pathlib import Path

path = Path(__file__).resolve().parent / "lt" / "engine.py"
source = ast.parse(path.read_text(encoding="utf-8-sig"))
source.body = [n for n in source.body if isinstance(n, ast.ClassDef) and n.name in ("RequestWindow","FlowHealth")]
exec(compile(source, str(path), "exec"))
mib = 1024 * 1024
for rate, rtt, expected in [(5*mib, 15, 128), (10*mib, 50, 256), (5*mib, 400, 512), (120*mib, 1, 1500)]:
    window = RequestWindow()
    for i in range(2):
        assert window.update(rate, rtt, True) is None
    window.update(rate, rtt, True)
    assert window.cap == expected
    window.update(120*mib, 1, True)
    assert window.cap == 1500
    for i in range(3):
        window.update(mib, 1, True)
    assert window.update(0, 0, False) == 1500
seed = RequestWindow(512)
assert seed.update(120*mib, 50, True) == 1500
assert RequestWindow(512).update(0, 0, False) == 1500
mix=RequestWindow()
rows=[(5*mib,0,1,5,200,0),(16384,0,2,900,10,0),(mib,0,3,1400,10,1)]
for i in range(3):
    mix.for_peers(rows,True)
assert mix.cap==128
assert mix.for_peers([(0,0,3,800,0,0)],True) is None
assert mix.for_peers(rows*2,True)==1500
assert RequestWindow(128).for_peers(rows,False)==1500
health = FlowHealth()
for i in range(15):
    assert not health.update(i, i*32768, True)
assert not health.fast
health.update(20, 10*mib, True)
assert health.fast
health.update(21, 10*mib, False)
assert not health.fast
health=FlowHealth()
for second in range(21):
    payload=min(second,4)*2*mib+max(0,second-4)*16384
    health.update(second,payload,True)
    if second<16:assert not health.trickle(second,payload)
assert health.trickle(20,payload)
health.update(21,payload+2*mib,True)
assert not health.trickle(21,payload+2*mib)
health.update(22,payload+2*mib,False)
assert not health.trickle(22,payload+2*mib)
print("PASS BT request windows, hysteresis, fast recovery, slow peer protection")

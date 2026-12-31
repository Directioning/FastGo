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

# --- BT snapshot restore regression (Codex round-3 retest) ---
# hash_for_piece() returns raw bytes in the bundled binding; the old
# str(bytes) vs hexdigest comparison never matched, so partial
# recovery silently degraded to a full check. These three assertions
# pin the behaviour, not just the final file hash:
#   exact fingerprint -> loaded, data file never opened
#   mtime-only change -> partial, all snapshot pieces kept
#   one flipped byte  -> partial, only that piece cleared
# plus: an unrecognised hash type refuses the snapshot entirely.
import builtins, hashlib, json, os, tempfile, zlib
tree = ast.parse(path.read_text(encoding="utf-8-sig"))
tree.body = [n for n in tree.body if isinstance(n, ast.FunctionDef) and n.name in
             ("fingerprint", "file_ranges", "piece_hash_bytes",
              "verify_snapshot_pieces", "restore_pieces")]
opens = []
def counting_open(file, *args, **kwargs):
    opens.append(str(file))
    return builtins.open(file, *args, **kwargs)
g = {"hashlib": hashlib, "zlib": zlib, "open": counting_open}
exec(compile(tree, str(path), "exec"), g)
restore_pieces = g["restore_pieces"]
data = b"0123456789abcdef0123"  # 5 pieces of 4 bytes; snapshot has 4 done, 1 pending
# (a snapshot bitmap must mix 0 and 1: all-1 means finished, all-0
# means nothing verified -- the engine refuses both, asserted below)
class FakeFiles:
    def num_files(self): return 1
    def file_path(self, i): return "data.bin"
    def file_offset(self, i): return 0
    def file_size(self, i): return len(data)
    def pad_file(self, i): return False
class FakeHashes:
    def get_best(self): return "testhash"
class FakeTi:
    hash_type = "bytes"
    def file_storage(self): return FakeFiles()
    def piece_length(self): return 4
    def num_pieces(self): return 5
    def info_hashes(self): return FakeHashes()
    def hash_for_piece(self, piece):
        digest = hashlib.sha1(data[piece*4:(piece+1)*4]).digest()
        if self.hash_type == "bytes": return digest
        if self.hash_type == "hex": return digest.hex()
        return object()
class FakeParams:
    def __init__(self, ti): self.ti = ti; self.have_pieces = None
with tempfile.TemporaryDirectory() as tmp:
    # Match the engine's resolved output root even when TEMP uses a short name or junction.
    root = Path(tmp).resolve()
    target = root / "data.bin"
    target.write_bytes(data)
    st = target.stat()
    bits = "11110"
    snap = {"v": 2, "hash": "testhash",
            "files": [[len(data), st.st_ino, len(data), st.st_mtime_ns]],
            "pieces": bits, "crc": zlib.crc32(bits.encode("ascii"))}
    resume = root / "resume.json"
    resume.write_text(json.dumps(snap), encoding="utf-8")
    ti = FakeTi()
    opens.clear()
    params = FakeParams(ti)
    assert restore_pieces(resume, params, root) == "loaded"
    assert params.have_pieces == [True]*4+[False]
    assert not [o for o in opens if o.endswith("data.bin")], opens
    os.utime(target, ns=(st.st_atime_ns, st.st_mtime_ns + 10**9))
    params = FakeParams(ti)
    assert restore_pieces(resume, params, root) == "partial"
    assert params.have_pieces == [True]*4+[False]
    ti.hash_type = "hex"
    params = FakeParams(ti)
    assert restore_pieces(resume, params, root) == "partial"
    assert params.have_pieces == [True]*4+[False]
    ti.hash_type = "unknown"
    assert restore_pieces(resume, FakeParams(ti), root) is False
    ti.hash_type = "bytes"
    broken = bytearray(data); broken[0] ^= 1
    target.write_bytes(bytes(broken))
    params = FakeParams(ti)
    assert restore_pieces(resume, params, root) == "partial"
    assert params.have_pieces == [False, True, True, True, False]
    # Degenerate bitmaps are refused, not trusted: all-1 would claim a
    # finished download from an unfinished snapshot, all-0 verifies
    # nothing. Do not relax the engine to make fixtures pass.
    for degenerate in ("11111", "00000"):
        snap["pieces"] = degenerate
        snap["crc"] = zlib.crc32(degenerate.encode("ascii"))
        resume.write_text(json.dumps(snap), encoding="utf-8")
        assert restore_pieces(resume, FakeParams(ti), root) is False
print("PASS BT snapshot restore loaded/partial/flipped-piece/degenerate-bitmap")


import sys
try:
    import libtorrent as lt
except (ImportError, OSError) as exc:
    print(str(exc), file=sys.stderr, flush=True)
    sys.exit(71)
import time, pathlib, sys, os, threading
def main():
    magnet, folder, limit=sys.argv[1:4]
    trial=len(sys.argv)>4
    out=pathlib.Path(folder).resolve()
    out.mkdir(exist_ok=True,parents=True)
    p=lt.parse_magnet_uri(magnet)
    cache=out.parent/(out.name+".fastgo.torrent")
    if cache.exists():
        ti=lt.torrent_info(str(cache))
        if ti.info_hashes().v1==p.info_hashes.v1:
            p.ti=ti
    if not p.trackers:
        p.trackers=["udp://tracker.opentrackr.org:1337/announce","udp://open.stealth.si:80/announce","http://tracker.opentrackr.org:1337/announce"]
    p.save_path=str(out)
    p.flags &= ~lt.torrent_flags.paused
    p.flags &= ~lt.torrent_flags.auto_managed
    # Only prefer TCP for explicitly supplied private endpoints.
    import ipaddress
    lan_ranges=tuple(map(ipaddress.ip_network, ("10.0.0.0/8","172.16.0.0/12","192.168.0.0/16","127.0.0.0/8","fc00::/7","::1/128")))
    prefer_tcp=bool(p.peers) and all(any(ipaddress.ip_address(ip) in r for r in lan_ranges) for ip,port in p.peers)
    sess=lt.session({"listen_interfaces":"0.0.0.0:0,[::]:0","enable_upnp":False,"enable_natpmp":False,"enable_lsd":False,"connections_limit":180,"download_rate_limit":int(limit)*1024,"user_agent":"FastGo/2.2.1","enable_dht":True,"enable_outgoing_utp":not prefer_tcp,"enable_incoming_utp":True})
    sess.apply_settings({"upload_rate_limit":2097152})
    h=sess.add_torrent(p)
    stop=threading.Event()
    def watch():
        os.read(0,1)
        stop.set()
    if not trial:threading.Thread(target=watch,daemon=True).start()
    start=time.monotonic()
    saved=cache.exists()
    try:
        while not stop.is_set():
            s=h.status()
            if prefer_tcp and time.monotonic()-start>=4:
                sess.apply_settings({"enable_outgoing_utp":True})
                if not s.num_peers:
                    for ep in p.peers:h.connect_peer(ep)
                prefer_tcp=False
            if s.errc.value(): raise RuntimeError(s.errc.message())
            if s.has_metadata and not saved:
                tmp=cache.with_suffix(".new")
                tmp.write_bytes(lt.bencode({b"info":lt.bdecode(h.torrent_file().info_section())}))
                os.replace(tmp,cache)
                saved=True
            print(int(time.monotonic()-start),s.total_wanted_done,s.total_wanted,s.download_payload_rate,s.num_peers,s.num_seeds,s.total_payload_download,s.total_payload_upload,flush=True)
            if s.is_seeding and s.has_metadata: return
            if trial and (time.monotonic()-start>=60 or s.total_payload_download>104857600):return
            stop.wait(.25 if s.total_wanted>0 and s.download_payload_rate>0 and s.total_wanted-s.total_wanted_done<s.download_payload_rate*2 else 1)
    finally:
        h.pause()
        sess.pause()
    if not trial:sys.exit(2)
main()

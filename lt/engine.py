import sys
try:
    import libtorrent as lt
except (ImportError, OSError) as exc:
    print(str(exc), file=sys.stderr, flush=True)
    sys.exit(71)
import time, pathlib, os, threading, json, zlib, hashlib
wire=os.environ.pop("FASTGO_BT_PROTOCOL","")=="1"
def emit(kind,*fields,flush=True):
    if wire:
        print(json.dumps(dict(v=1,event=kind,fields=[str(x) for x in fields]),separators=(",",":")),flush=True)
    elif kind=="progress":print(*fields,flush=True)
    elif kind!="resume":print(kind,*fields,flush=True)
class RequestWindow:
    """Limit outstanding 16 KiB requests for a small swarm, not the transfer rate."""
    def __init__(self,initial=1500):
        self.cap=initial
        self.lower=0

    def for_peers(self,rows,eligible):
        # A slow peer's RTT must not inflate a different peer's request budget.
        if not eligible or len(rows)>4:
            return self.update(0,0,False)
        live=[row for row in rows if row[0]>0 and not row[5]]
        if not live:
            self.lower=0
            return None
        busiest=max(live,key=lambda row:row[0]*max(.333,4*row[3]/1000))
        return self.update(busiest[0],busiest[3],True)

    def update(self,rate,rtt,eligible):
        # Allow at least 1/3 second of traffic or four round trips.
        target=1500
        if eligible:
            blocks=rate*max(0.333,4*rtt/1000)/16384
            target=next((n for n in (128,256,512,1024) if blocks<=n),1500)
        self.lower=self.lower+1 if target<self.cap else 0
        if target>self.cap or self.lower>=3:
            self.cap=target
            self.lower=0
            return target
        return None

class FlowHealth:
    """Require a fast period on this connection before treating a trickle as a fault."""
    def __init__(self):
        self.window=None
        self.slow_since=None
        self.fast=False

        self.samples=[]
        self.cold=False

    def trickle(self,now,payload):
        # Tiny packets can keep last_progress moving while the flow has collapsed.
        # Require three full low-rate intervals and reject an ongoing recovery.
        if not self.fast or self.slow_since is None or now-self.slow_since<12:return False
        def delta(seconds):
            for t,b in reversed(self.samples):
                if now-t>=seconds:return payload-b
            return None
        short,longer=delta(2),delta(12)
        return longer is not None and 0<=longer<12*65536 and 0<=short<131072

    def update(self,now,payload,eligible):
        if not eligible or self.window is None or payload<self.window[1]:
            self.window=(now,payload) if eligible else None
            self.samples=[(now,payload)] if eligible else []
            self.cold=False
            self.fast=False
            self.slow_since=None
            return False
        # Count separate pauses, never individual polling ticks during one pause.
        history=self.samples
        if history[-1][1]!=payload:history.append((now,payload))
        while len(history)>1 and history[1][0]<=now-60:history.pop(0)
        self.cold=False
        if not self.fast and now-history[0][0]>=60 and 1048576<=payload-history[0][1]<60*65536:
            gaps=sum(b[0]-a[0]>=8 for a,b in zip(history,history[1:]))
            self.cold=gaps>=3 and now-history[-1][0]>=6
        since,first=self.window
        elapsed=now-since
        if elapsed>=4:
            rate=(payload-first)/elapsed
            self.window=(now,payload)
            if rate>=1048576:self.fast=True
            if self.fast and rate<98304:
                if self.slow_since is None:self.slow_since=since
            else:self.slow_since=None
        return self.slow_since is not None and now-self.slow_since>=30

def fingerprint(ti,root):
    files=ti.file_storage() if hasattr(ti,"file_storage") else ti.files()
    if files.num_files()>4096:raise ValueError("too many files")
    result=[]
    for i in range(files.num_files()):
        path=(root/files.file_path(i)).resolve()
        if root not in path.parents:raise ValueError("outside task")
        if not path.exists():
            result.append(None)
            continue
        st=path.stat()
        result.append([st.st_size,st.st_mtime_ns,st.st_ino])
    return result

def file_ranges(ti):
    files=ti.file_storage() if hasattr(ti,"file_storage") else ti.files()
    return [(files.file_offset(i),files.file_offset(i)+files.file_size(i))
            for i in range(files.num_files())]

def piece_hash_bytes(ti,piece):
    """Return the torrent's 20-byte SHA-1 for a piece, or None.

    The bundled libtorrent binding returns raw bytes from
    hash_for_piece(); comparing str(bytes) against a hexdigest can
    never match (Codex round-3 retest: every piece in a changed file
    was cleared, partial never fired, correctness only held via the
    full-check fallback). Accept raw bytes-like values and 40-char
    hex strings from other bindings; anything else returns None so
    the caller refuses the snapshot instead of trusting it.
    """
    value=ti.hash_for_piece(piece)
    if isinstance(value,str):
        try:value=bytes.fromhex(value.strip())
        except ValueError:return None
    else:
        try:value=bytes(memoryview(value))
        except (TypeError,ValueError):return None
    return value if len(value)==20 else None

def verify_snapshot_pieces(ti,root,ranges,have,changed):
    """Re-hash snapshot-verified pieces that overlap changed files.

    A periodic checkpoint is followed by more writes, so mtime/size
    legitimately change; stat alone cannot distinguish our own writes
    from an external same-length overwrite of an already verified
    piece (Codex reproduced: flip one byte in a completed piece,
    keep identity and length, engine reported 100% with a wrong
    SHA-256). When a file's fingerprint differs from the snapshot,
    every trusted piece overlapping it is checked against the
    torrent's piece hash; mismatches are cleared so libtorrent
    re-downloads them. Pieces in unchanged files stay trusted, and
    an exact fingerprint match skips this entirely (fast loaded).
    Reading back verified data is the accepted cost of a checkpoint
    followed by more writes: still far cheaper than re-downloading.
    Returns False if verification is impossible (caller must fall
    back to libtorrent's full check rather than trust the bitmap).
    """
    files=ti.file_storage() if hasattr(ti,"file_storage") else ti.files()
    plen=ti.piece_length()
    total=sum(end-start for start,end in ranges)
    handles={}
    try:
        for piece in range(ti.num_pieces()):
            if not have[piece]:continue
            lo=piece*plen
            hi=min(lo+plen,total)
            if not any(lo<ranges[i][1] and ranges[i][0]<hi for i in changed):
                continue
            digest=hashlib.sha1()
            pos=lo
            ok=True
            while pos<hi:
                index=next((i for i,(start,end) in enumerate(ranges)
                            if start<=pos<end),None)
                if index is None:
                    ok=False;break
                start,end=ranges[index]
                take=min(hi,end)-pos
                if hasattr(files,"pad_file") and files.pad_file(index):
                    digest.update(b"\0"*take)
                else:
                    handle=handles.get(index)
                    if handle is None:
                        handle=open((root/files.file_path(index)).resolve(),"rb")
                        handles[index]=handle
                    handle.seek(pos-start)
                    remaining=take
                    while remaining>0:
                        chunk=handle.read(min(1024*1024,remaining))
                        if not chunk:
                            ok=False;break
                        digest.update(chunk)
                        remaining-=len(chunk)
                    if not ok:break
                pos+=take
            expected=piece_hash_bytes(ti,piece)
            if expected is None:
                # Unknown hash type from the binding: cannot verify,
                # refuse the whole snapshot (full libtorrent check).
                return False
            if not ok or digest.digest()!=expected:
                have[piece]=False
        return True
    except (OSError,RuntimeError,ValueError,AttributeError,OverflowError):
        return False
    finally:
        for handle in handles.values():
            try:handle.close()
            except OSError:pass

def restore_pieces(path,params,root):
    """Return 'loaded', 'partial' or False.

    v1 snapshots are trusted only when every file fingerprint matches
    exactly. v2 snapshots additionally record each file's identity
    (inode), size at snapshot time and final size. Periodic checkpoints
    are followed by more writes, so mtime (and size, while the file is
    still growing) legitimately change after the snapshot; the old
    exact-fingerprint rule then rejected every periodic snapshot and
    forced a full recheck. With v2, when identity still matches and
    the file has not shrunk below its snapshot size, only the pieces
    that were already verified at snapshot time are trusted. Pieces
    completed after the snapshot stay 0 in the bitmap, so libtorrent
    re-downloads/re-verifies that range instead of trusting it.
    Pieces overlapping a file whose identity changed are cleared.
    When a file's size/mtime differ from the snapshot (our own writes
    after a checkpoint, or an external same-length overwrite -- stat
    cannot tell them apart), trusted pieces overlapping that file
    are re-hashed against the torrent piece hashes before being
    believed; see verify_snapshot_pieces. Only an exact fingerprint
    match trusts the bitmap without reading data back. Anything
    else falls back to libtorrent's full check.
    """
    import json
    try:
        ti=params.ti
        if not ti or not path.is_file() or path.stat().st_size>8388608:return False
        data=json.loads(path.read_bytes())
        if data["hash"]!=str(ti.info_hashes().get_best()):return False
        bits=data["pieces"]
        if zlib.crc32(bits.encode("ascii"))!=data["crc"]:return False
        if not isinstance(bits,str) or len(bits)!=ti.num_pieces() or set(bits)!={"0","1"}:return False
        if data["v"]==1:
            if data["files"]!=fingerprint(ti,root) or None in data["files"]:return False
            params.have_pieces=[x=="1" for x in bits]
            return "loaded"
        if data["v"]!=2:return False
        saved=data["files"]
        ranges=file_ranges(ti)
        if len(saved)!=len(ranges):return False
        current=fingerprint(ti,root)
        bad=set()
        changed=set()
        exact=True
        for i,(entry,cur) in enumerate(zip(saved,current)):
            if entry is None:
                # File did not exist at snapshot time; snapshot pieces
                # covering it must be 0, enforced below via bad set.
                if cur is not None:bad.add(i)
                continue
            snap_size,ino,final_size,mtime=entry
            if cur is None or cur[2]!=ino or cur[0]<snap_size or cur[0]>final_size:
                bad.add(i)
                exact=False
            elif cur[0]!=snap_size or cur[1]!=mtime:
                changed.add(i)
                exact=False
        have=[x=="1" for x in bits]
        if bad:
            plen=ti.piece_length()
            total=sum(end-start for start,end in ranges) if ranges else 0
            for piece in range(ti.num_pieces()):
                if not have[piece]:continue
                lo=piece*plen
                hi=min(lo+plen,total) if total else lo+plen
                for i in bad:
                    start,end=ranges[i]
                    if lo<end and start<hi:
                        have[piece]=False
                        break
        if changed and any(have):
            # Fingerprint moved since the snapshot: do not trust the
            # bitmap for pieces in changed files until their hashes
            # check out. If we cannot verify, refuse the snapshot
            # entirely and let libtorrent do its full check.
            if not verify_snapshot_pieces(ti,root,ranges,have,changed):
                return False
        if not any(have):return False
        params.have_pieces=have
        return "loaded" if exact and not bad else "partial"
    except (OSError,RuntimeError,ValueError,TypeError,KeyError,AttributeError,OverflowError,RecursionError):
        return False

def checkpoint(sess,h,path,root):
    import json
    try:
        if not h.status().has_metadata:return
        h.save_resume_data(lt.save_resume_flags_t.flush_disk_cache)
        deadline=time.monotonic()+4
        while time.monotonic()<deadline:
            sess.wait_for_alert(150)
            for alert in sess.pop_alerts():
                if isinstance(alert,lt.save_resume_data_failed_alert):return
                if not isinstance(alert,lt.save_resume_data_alert):continue
                ti=h.torrent_file()
                bits="".join("1" if b else "0" for b in alert.params.have_pieces)
                if len(bits)!=ti.num_pieces() or set(bits)!={"0","1"}:return
                ranges=file_ranges(ti)
                files=[]
                for entry,(start,end) in zip(fingerprint(ti,root),ranges):
                    if entry is None:
                        files.append(None)
                    else:
                        files.append([entry[0],entry[2],end-start,entry[1]])
                data=dict(v=2,hash=str(ti.info_hashes().get_best()),files=files,pieces=bits,crc=zlib.crc32(bits.encode("ascii")))
                tmp=path.with_suffix(".fastresume.new")
                with tmp.open("w",encoding="utf8") as f:
                    json.dump(data,f)
                    f.flush()
                    os.fsync(f.fileno())
                os.replace(tmp,path)
                return
    except (OSError,RuntimeError,ValueError,TypeError,AttributeError,OverflowError):
        return

def main():
    magnet, folder, limit=sys.argv[1:4]
    trial=len(sys.argv)>4
    stop=threading.Event()
    limit=int(limit)
    requested=limit
    def watch():
        nonlocal requested
        pending=b""
        dropping=False
        try:
            while True:
                chunk=os.read(0,256)
                if not chunk:return
                if dropping:
                    _,end,chunk=chunk.partition(b"\n")
                    if not end:continue
                    dropping=False
                pending+=chunk
                while b"\n" in pending:
                    line,pending=pending.split(b"\n",1)
                    if len(line)>64:continue
                    if line.startswith(b"{"):
                        try:
                            msg=json.loads(line)
                            if (type(msg) is dict and type(msg.get("v")) is int and msg["v"]==1
                                and type(msg.get("limit")) is int and 0<=msg["limit"]<=1048576):
                                requested=msg["limit"]
                        except ValueError:
                            pass
                        continue
                    value=line.rstrip(b"\r")[6:]
                    if line.startswith(b"LIMIT ") and len(value)<=7 and value.isdigit() and int(value)<=1048576:
                        requested=int(value)
                if len(pending)>64:
                    pending=b""
                    dropping=True
        finally:
            stop.set()
    if not trial:threading.Thread(target=watch,daemon=True).start()
    out=pathlib.Path(folder).resolve()
    out.mkdir(exist_ok=True,parents=True)
    cache=out.parent/(out.name+".fastgo.torrent")
    is_magnet=magnet.lower().startswith("magnet:?")
    cached=None
    if cache.exists():
        try:
            if cache.stat().st_size>32*1024*1024:raise ValueError("oversize")
            cached=lt.torrent_info(str(cache))
        except (RuntimeError,ValueError,OSError) as exc:
            # A URL may now point to different content. Only a magnet pins identity.
            if not is_magnet and any(out.iterdir()):
                raise RuntimeError("种子缓存损坏，已保留下载数据。请恢复原种子缓存后重试。") from exc
    fast_discovery=False
    if is_magnet:
        p=lt.parse_magnet_uri(magnet)
        if cached is not None and cached.info_hashes()==p.info_hashes:
            p.ti=cached
        if not p.trackers and not (p.ti and p.ti.priv()):
            fast_discovery=not trial and not limit and not p.peers and os.environ.get('FASTGO_BT_TURBO')=='1'
            p.trackers=["udp://tracker.opentrackr.org:1337/announce","udp://open.stealth.si:80/announce","http://tracker.opentrackr.org:1337/announce"]
    else:
        p=lt.add_torrent_params()
        if cached is not None:
            p.ti=cached
        else:
            cap=32*1024*1024
            if magnet.lower().startswith(("http://","https://")):
                import urllib.request
                class WebOnly(urllib.request.HTTPRedirectHandler):
                    def redirect_request(self,req,fp,code,msg,headers,newurl):
                        if not newurl.lower().startswith(("http://","https://")):
                            raise ValueError("Invalid torrent redirect")
                        return super().redirect_request(req,fp,code,msg,headers,newurl)
                import urllib.error, http.client, ssl
                opener=urllib.request.build_opener(WebOnly())
                for attempt in range(3):
                    try:
                        with opener.open(magnet,timeout=12) as f:
                            data=f.read(cap+1)
                            if f.length and len(data)<=cap:
                                raise http.client.IncompleteRead(data)
                        break
                    except (OSError,http.client.IncompleteRead) as ex:
                        if isinstance(ex,urllib.error.HTTPError) and ex.code not in (408,500,502,503,504):raise
                        if isinstance(getattr(ex,"reason",ex),ssl.SSLError) or attempt==2:raise
                        if stop.wait(1<<attempt):sys.exit(2)
            else:
                with open(magnet,"rb") as f:data=f.read(cap+1)
            if len(data)>cap:raise ValueError("Torrent metadata exceeds 32 MiB")
            p.ti=lt.torrent_info(data)
            tmp=cache.with_suffix(".new")
            tmp.write_bytes(data)
            os.replace(tmp,cache)
    if stop.is_set():sys.exit(2)
    if int(limit)>0:p.download_limit=int(limit)*1024
    p.save_path=str(out)
    p.flags &= ~lt.torrent_flags.paused
    p.flags &= ~lt.torrent_flags.auto_managed
    # Keep the LAN preference. Give explicit WAN seeds a short TCP head start.
    import ipaddress
    lan_ranges=tuple(map(ipaddress.ip_network, ("10.0.0.0/8","172.16.0.0/12","192.168.0.0/16","127.0.0.0/8","fc00::/7","::1/128")))
    lan_peers=bool(p.peers) and all(any(ipaddress.ip_address(ip) in r for r in lan_ranges) for ip,port in p.peers)
    # Multiple explicit endpoints may be separate seeds behind one NAT.
    # Keep the default for tracker-only swarms and repeated identical hints.
    endpoints=set(p.peers)
    multiport=2<=len(endpoints)<=4 and len({host for host,port in endpoints})==1
    multiport=multiport or os.environ.pop("FASTGO_BT_MULTIPORT","")=="1"
    prefer_tcp=lan_peers or multiport or 1<=len(endpoints)<=4
    tcp_head_start=4 if lan_peers else 1.5
    sess=lt.session({"allow_multiple_connections_per_ip":multiport,"listen_interfaces":"0.0.0.0:0,[::]:0","enable_upnp":False,"enable_natpmp":False,"enable_lsd":False,"connections_limit":180,"download_rate_limit":int(limit)*1024,"user_agent":"FastGo/2.3.26","enable_dht":True,"enable_outgoing_utp":not prefer_tcp,"enable_incoming_utp":True})
    sess.apply_settings({"upload_rate_limit":2097152,"request_timeout":25,"piece_timeout":12,"utp_connect_timeout":1200,"min_reconnect_time":15})
    resume=out.parent/(out.name+".fastresume")
    if not trial:
        restored=restore_pieces(resume,p,out)
        if restored:emit("resume",restored)
    # Parallelize only FastGo defaults, never override a supplied tracker list.
    if fast_discovery:
        sess.apply_settings({"announce_to_all_trackers":True,"announce_to_all_tiers":True,
            "torrent_connect_boost":60,"connection_speed":50,"connections_limit":240,
            "peer_connect_timeout":9,"handshake_timeout":8,"whole_pieces_threshold":0})
    # Some builds cache the queue ceiling at handshake. Set it before adding
    # explicit WAN sources. Keep the default ceiling for LAN and open swarms.
    initial_cap=512 if prefer_tcp and not lan_peers and not limit else 1500
    if initial_cap<1500:
        sess.apply_settings({"max_out_request_queue":initial_cap,"request_queue_time":1})
    # Multiport seeds can serve distinct blocks of the same piece near the tail.
    if multiport:sess.apply_settings({"whole_pieces_threshold":0})
    h=sess.add_torrent(p)
    mirror=os.environ.pop("FASTGO_BT_MIRROR","")
    web_status=None
    last_web_bytes=0
    start=time.monotonic()
    saved=p.ti is not None
    last_payload=0
    last_progress=start
    retry_at=start+25
    health=FlowHealth()
    window=RequestWindow(initial_cap)
    quiet={}
    # Avoid counting handshakes and idle connections as data sources.
    sample_time=start
    names={}
    serial=0
    breakdown="-"
    sample_at=start
    previous={}
    active=0
    restore_retry=None
    # 定期保存快速续传：强杀/断电后不必全量重校验。checkpoint() 内部
    # 已是临时文件+fsync+原子替换，失败静默保留上一份。
    last_checkpoint=start
    checkpoint_done=None
    resets=0
    reset_after=start+25
    try:
        while not stop.is_set():
            if requested!=limit:
                limit=requested
                sess.apply_settings({"download_rate_limit":limit*1024})
                h.set_download_limit(limit*1024 if limit else -1)
                last_progress=time.monotonic()
            s=h.status()
            if mirror and s.has_metadata:
                if web_status is None:
                    from urllib.parse import urlsplit
                    ti=h.torrent_file()
                    try:
                        u=urlsplit(mirror)
                        if (ti.priv() or ti.num_files()!=1 or u.scheme not in ("http","https")
                                or not u.hostname or u.username is not None or u.fragment
                                or not u.path or u.path.endswith("/") or len(mirror)>16384):
                            raise ValueError()
                        h.add_url_seed(mirror)
                        web_status="READY"
                    except (RuntimeError,ValueError):
                        web_status="SKIP"
                    emit("WEB",web_status,flush=True)
                if web_status!="SKIP":
                    received=sum(peer.total_download for peer in h.get_peer_info()
                                 if peer.connection_type==lt.peer_info.web_seed)
                    state="ACTIVE" if received>last_web_bytes else "READY"
                    last_web_bytes=received
                    if state!=web_status:
                        web_status=state
                        emit("WEB",state,flush=True)
            if prefer_tcp and time.monotonic()-start>=tcp_head_start:
                sess.apply_settings({"enable_outgoing_utp":True})
                if not s.num_peers:
                    for ep in endpoints:h.connect_peer(ep)
                prefer_tcp=False
            now=time.monotonic()
            if restore_retry is not None and (now>=restore_retry or s.total_payload_download>last_payload or limit):
                sess.apply_settings({"min_reconnect_time":15})
                restore_retry=None
            if not s.num_peers:
                previous={}
                active=0
                names={}
                quiet={}
                breakdown="-"
                sample_time=now
                sample_at=now
            elif now>=sample_at:
                stats=h.get_peer_info()
                current={peer.ip:peer.total_download for peer in stats
                         if peer.connection_type!=lt.peer_info.web_seed}
                active=sum(value>previous.get(key,0) for key,value in current.items())
                # Keep addresses in memory only. Counters belong to the current connection.
                elapsed=max(.25,now-sample_time)
                sample_time=now
                names={key:names[key] for key in current if key in names and current[key]>=previous.get(key,0)}
                quiet={k:quiet[k] for k in names if k in quiet}
                rows=[]
                for peer in stats:
                    key=peer.ip
                    if key not in current:continue
                    if key not in names:
                        serial+=1
                        names[key]=serial
                    total=current[key]
                    old=previous.get(key,0)
                    speed=int((total-old if total>=old else total)/elapsed)
                    if speed or key not in quiet:quiet[key]=now
                    rows.append((speed,total,names[key],max(0,peer.rtt),max(0,peer.download_queue_length),int(bool(peer.flags & lt.peer_info.remote_choked)),int(now-quiet[key])))
                if rows:
                    cap=window.for_peers(rows,not limit and not mirror and s.has_metadata and not s.paused)
                    if cap is not None:
                        sess.apply_settings({"max_out_request_queue":cap,"request_queue_time":1 if cap<=512 else 3})
                breakdown=";".join(",".join(map(str,row)) for row in sorted(sorted(rows,reverse=True)[:12],key=lambda row:row[2])) or "-"
                previous=current
                sample_at=now+1
            if s.total_payload_download!=last_payload:
                last_payload=s.total_payload_download
                last_progress=now
            degraded=health.update(now,s.total_payload_download,
                s.num_peers==s.num_seeds==1 and not limit and s.has_metadata
                and not s.paused and not s.is_finished)
            # Only reset a previously productive, unchoked single seed with
            # outstanding requests. Leave slow transfers and queued peers alone.
            cold=health.cold and resets==0
            stalled=health.fast and resets==0 and now-last_progress>=12 and now-start>=18
            trickle=(resets==0 and now-start>=18 and s.total_wanted-s.total_wanted_done>4194304
                     and health.trickle(now,s.total_payload_download))
            if (last_payload and ((now-last_progress>=25 or degraded or cold) and now>=reset_after or stalled or trickle)
                    and resets<2 and s.num_peers==s.num_seeds==1 and not int(limit)
                    and s.has_metadata and not s.is_finished and not s.paused):
                peers=h.get_peer_info()
                if len(peers)==1:
                    peer=peers[0]
                    if (peer.connection_type!=lt.peer_info.web_seed and peer.flags & lt.peer_info.outgoing_connection
                            and not peer.flags & lt.peer_info.remote_choked
                            and peer.download_queue_length>0 and peer.total_download>0
                            and (not trickle or stalled or degraded or now-last_progress>=25
                                 or (peer.rtt>=200 and peer.download_queue_length>=64))
                            and (now-last_progress>=25 or (cold and peer.download_queue_length>=2) or (peer.rtt>=200 and peer.download_queue_length>=32))):
                        endpoint=peer.ip
                        # One short retry window only after a confirmed unhealthy flow.
                        sess.apply_settings({"min_reconnect_time":3})
                        restore_retry=now+8
                        h.pause()
                        h.resume()
                        h.connect_peer(endpoint)
                        health=FlowHealth()
                        resets+=1
                        reset_after=now+90*resets
                        last_progress=now
                        emit("RECOVER",resets,flush=True)
            # Retry discovery only after a previously active source disappears.
            if last_payload and not s.num_peers and now-last_progress>=12 and now>=retry_at and not s.is_seeding:
                h.force_reannounce()
                for ep in p.peers:h.connect_peer(ep)
                retry_at=now+90
            if s.errc.value(): raise RuntimeError(s.errc.message())
            if s.has_metadata and not saved:
                tmp=cache.with_suffix(".new")
                tmp.write_bytes(lt.bencode({b"info":lt.bdecode(h.torrent_file().info_section())}))
                os.replace(tmp,cache)
                saved=True
            # 每 60 秒或每新增 256 MiB 已校验数据保存一次快速续传。
            # checkpoint 最多等 4 秒告警，放在进度上报前不影响暂停/退出
            # 路径（finally 里仍会再保存一次最新状态）。
            if not trial and s.has_metadata and not s.paused and not s.is_seeding:
                if checkpoint_done is None:
                    checkpoint_done=s.total_wanted_done
                    last_checkpoint=now
                elif (s.total_wanted_done>checkpoint_done
                        and s.total_wanted_done<s.total_wanted
                        and (now-last_checkpoint>=60
                             or s.total_wanted_done-checkpoint_done>=256*1024*1024)):
                    checkpoint(sess,h,resume,out)
                    last_checkpoint=time.monotonic()
                    checkpoint_done=s.total_wanted_done
            emit("progress",int(time.monotonic()-start),s.total_wanted_done,s.total_wanted,s.download_payload_rate,s.num_peers,s.num_seeds,s.total_payload_download,s.total_payload_upload,min(active,s.num_peers),breakdown,flush=True)
            if s.is_seeding and s.has_metadata:
                if not trial:
                    try:resume.unlink(missing_ok=True)
                    except OSError:pass
                return
            if trial and (time.monotonic()-start>=60 or s.total_payload_download>104857600):return
            stop.wait(.25 if s.total_wanted>0 and s.download_payload_rate>0 and s.total_wanted-s.total_wanted_done<s.download_payload_rate*2 else .5)
    finally:
        h.pause()
        if not trial and not h.status().is_seeding:checkpoint(sess,h,resume,out)
        sess.pause()
    if not trial:sys.exit(2)
if __name__=='__main__':main()









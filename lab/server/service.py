import sys, os, time, pathlib, socketserver, socket, struct, re, http.server, threading, ssl, ipaddress, hashlib, json, datetime, stat, ctypes
import paramiko, libtorrent as lt
from cryptography import x509
from cryptography.hazmat.primitives import hashes,serialization
from cryptography.hazmat.primitives.asymmetric import rsa
from cryptography.x509.oid import NameOID
from types import SimpleNamespace
bind,client=sys.argv[1:3]
size,nodes,delay,limit=map(int,sys.argv[3:7])
for addr in (bind,):
    if not any(ipaddress.IPv4Address(addr) in ipaddress.ip_network(net) for net in ['10.0.0.0/8','192.168.0.0/16','172.16.0.0/12','127.0.0.0/8']):raise ValueError('Only private IPv4 addresses')
assert size in (16,64,256,512,1024,2048) and 1<=nodes<=20 and 0<=delay<=2000 and 0<=limit<=1000
N=size*1048576
a=SimpleNamespace(bind=bind,port=18880)
BUF=bytes(range(256))*4096
addr=ipaddress.IPv4Address(client)
test=bind=='127.0.0.1' and client=='127.0.0.1'
if not test and (not addr.is_global or addr.is_multicast):raise ValueError('Client must be a public unicast IPv4')
allowed={client}
assert nodes==4
bt_count=int(sys.argv[8]) if len(sys.argv)>8 else 1
if not 1<=bt_count<=4:raise ValueError("BT peers must be 1..4")
bt_ports=range(18910,18910+bt_count)
external=str(ipaddress.IPv4Address(sys.argv[7]))
if not test and (not ipaddress.ip_address(external).is_global or ipaddress.ip_address(external).is_multicast):raise ValueError("Public server IPv4 required")
# The GUI owns the service lifetime via stdin.
def watch():
    sys.stdin.buffer.read(1);os._exit(0)
threading.Thread(target=watch,daemon=True).start()
clock=time.monotonic
class Stats:
    active=0
    sent=0
    opened=0
    lock=threading.Lock()
def count_bytes(n):
    with Stats.lock:Stats.sent+=n
class Gate(socketserver.ThreadingMixIn,socketserver.TCPServer):
    daemon_threads=True
    request_queue_size=64
    def verify_request(self,s,addr):
        s.settimeout(20)
        return addr[0] in allowed and Stats.active<128
    def process_request_thread(self,s,addr):
        with Stats.lock:Stats.active+=1;Stats.opened+=1
        try:
            if self.server_address[1]==18904:
                with tls.wrap_socket(s,server_side=True) as t:self.finish_request(t,addr)
            else:self.finish_request(s,addr)
        except (OSError,EOFError,ValueError,paramiko.SSHException):pass
        finally:
            self.shutdown_request(s)
            with Stats.lock:Stats.active-=1
servers=[]
def serve(cls,port):
    srv=Gate((bind,port),cls);servers.append(srv)
    threading.Thread(target=srv.serve_forever,daemon=True).start()
def pace(start,n):
    if limit:time.sleep(max(0,start+n/(limit*1048576)-clock()))
def send(s,x,y):
    begin=clock();base=x
    if delay:time.sleep(delay/1000)
    while x<y:
        k=x%256;n=min(y-x,262144)
        s.sendall(memoryview(BUF)[k:k+n]);x+=n;count_bytes(n);pace(begin,x-base)
def digest(data):
    api=ctypes.WinDLL("advapi32")
    provider=ctypes.c_void_p();h=ctypes.c_void_p()
    try:
        out=ctypes.create_string_buffer(16);length=ctypes.c_uint(16)
        if not (api.CryptAcquireContextW(ctypes.byref(provider),None,None,1,0xf0000000) and api.CryptCreateHash(provider,0x8002,None,0,ctypes.byref(h)) and api.CryptHashData(h,data,len(data),0) and api.CryptGetHashParam(h,2,out,ctypes.byref(length),0)):raise RuntimeError('eD2k checksum unavailable')
        return out.raw
    finally:
        if h.value:api.CryptDestroyHash(h)
        if provider.value:api.CryptReleaseContext(provider,0)
part=9728000
data=bytes(range(256))*(part//256)
parts=digest(data)*(N//part)+digest(data[:N%part])
key=digest(parts);del data

priv=rsa.generate_private_key(public_exponent=65537,key_size=2048)
name=x509.Name([x509.NameAttribute(NameOID.COMMON_NAME,'FastGo Lab')])
now=datetime.datetime.now(datetime.timezone.utc)
cert=x509.CertificateBuilder().subject_name(name).issuer_name(name).public_key(priv.public_key()).serial_number(x509.random_serial_number()).not_valid_before(now-datetime.timedelta(minutes=10)).not_valid_after(now+datetime.timedelta(days=365)).add_extension(x509.SubjectAlternativeName([x509.IPAddress(ipaddress.ip_address(bind))]),False).sign(priv,hashes.SHA256())
pem=pathlib.Path('tls.pem')
pem.write_bytes(priv.private_bytes(serialization.Encoding.PEM,serialization.PrivateFormat.PKCS8,serialization.NoEncryption())+cert.public_bytes(serialization.Encoding.PEM))
tls=ssl.SSLContext(ssl.PROTOCOL_TLS_SERVER);tls.load_cert_chain(str(pem));pem.unlink()
pin=cert.fingerprint(hashes.SHA256()).hex().upper()
sshkey=paramiko.RSAKey.generate(2048)
class Login(paramiko.ServerInterface):
    def check_auth_none(self,user):return paramiko.AUTH_SUCCESSFUL if user=='bench' else paramiko.AUTH_FAILED
    def get_allowed_auths(self,user):return 'none'
    def check_channel_request(self,kind,chanid):return paramiko.OPEN_SUCCEEDED if kind=='session' else paramiko.OPEN_FAILED_ADMINISTRATIVELY_PROHIBITED
def attrs():
    s=paramiko.SFTPAttributes();s.filename='bench.bin';s.st_size=N;s.st_mode=stat.S_IFREG|0o444;return s
class Handle(paramiko.SFTPHandle):
    def stat(self):return attrs()
    def read(self,offset,length):
        if offset<0 or offset>=N:return b''
        length=min(length,N-offset,262144);k=offset%256;count_bytes(length);return BUF[k:k+length]
class Virtual(paramiko.SFTPServerInterface):
    def list_folder(self,path):return [attrs()] if path in ('.','/') else paramiko.SFTP_NO_SUCH_FILE
    def stat(self,path):return attrs() if path.lstrip('/')=='bench.bin' else paramiko.SFTP_NO_SUCH_FILE
    lstat=stat
    def open(self,path,flags,attr):
        if path.lstrip('/')!='bench.bin' or flags&(os.O_WRONLY|os.O_RDWR|os.O_CREAT|os.O_TRUNC):return paramiko.SFTP_PERMISSION_DENIED
        return Handle()
class SSH(socketserver.BaseRequestHandler):
    def handle(self):
        with paramiko.Transport(self.request) as t:
            t.add_server_key(sshkey);t.set_subsystem_handler('sftp',paramiko.SFTPServer,Virtual)
            t.start_server(server=Login())
            while t.is_active():time.sleep(.2)
class FTP(socketserver.StreamRequestHandler):
    def handle(self):
        def say(t):self.wfile.write((t+'\r\n').encode())
        say('220 FastGo synthetic data only')
        encrypted=False
        with socket.socket() as data:
            for port in range(18920,18924):
                try:data.bind((bind,port));break
                except OSError:continue
            else:return
            data.listen();data.settimeout(10)
            while line:=self.rfile.readline(4096):
                cmd=line.split()[0].upper() if line.strip() else b''
                if cmd==b'AUTH' and not encrypted:
                    say('234 TLS');encrypted=True
                    self.connection=tls.wrap_socket(self.connection,server_side=True)
                    self.rfile=self.connection.makefile('rb');self.wfile=self.connection.makefile('wb',buffering=0)
                elif cmd==b'PASV':say('227 Passive ('+external.replace('.',',')+f',{port//256},{port%256})')
                elif cmd==b'EPSV':say(f'229 Passive (|||{port}|)')
                elif cmd==b'RETR':
                    say(f'150 Data ({N} bytes)')
                    with data.accept()[0] as c:
                        if c.getpeername()[0]!=self.client_address[0]:return
                        c.settimeout(15)
                        if encrypted:
                            with tls.wrap_socket(c,server_side=True) as t:
                                send(t,0,N)
                                try:t.settimeout(1);t.unwrap().close()
                                except OSError:pass
                        else:send(c,0,N)
                    say('226 Done')
                elif cmd==b'QUIT':say('221 Bye');break
                else:say({b'USER':'331 Pass',b'PASS':'230 OK',b'PWD':'257 "/"',b'SIZE':f'213 {N}',b'SYST':'215 UNIX Type: L8',b'PBSZ':'200 OK',b'PROT':'200 OK',b'TYPE':'200 OK',b'CWD':'250 OK',b'OPTS':'200 OK'}.get(cmd,'502 Unsupported'))


pack=struct.pack
class Peer(socketserver.StreamRequestHandler):
    def handle(self):
        s=self.connection;s.setsockopt(socket.IPPROTO_TCP,socket.TCP_NODELAY,1)
        def reply(op,b=b''):s.sendall(pack('<BIB',227,len(b)+1,op)+b)
        idx=self.server.server_address[1]-a.port-3
        count,slow=nodes,0;start=clock();sent=0
        try:
            while h:=self.rfile.read(6):
                _,size,op=struct.unpack('<BIB',h)
                if not 1<=size<=65536:return
                b=self.rfile.read(size-1)
                if idx<0:
                    if op==1:reply(64,bytes(4))
                    else:reply(66,key+bytes([count])+b''.join(bytes(4)+pack('<H',a.port+3+i) for i in range(count)))
                elif op==1:reply(76)
                elif op==88:reply(89,key)
                elif op==79:reply(80,key+bytes(2))
                elif op==81:reply(82,key+pack('<H',len(parts)//16)+parts)
                elif op==84:reply(85)
                elif op==71:
                    if slow and idx==0:time.sleep(slow/1000)
                    elif delay:time.sleep(delay/1000)
                    for i in range(3):
                        x,y=struct.unpack_from('<I',b,16+4*i)[0],struct.unpack_from('<I',b,28+4*i)[0]
                        if x<y<=N and y-x<=184320:
                            sent+=y-x;count_bytes(y-x);pace(start,sent);k=x%256;reply(70,key+pack('<II',x,y)+BUF[k:k+y-x])
        except (OSError,struct.error):pass
class HTTP(http.server.BaseHTTPRequestHandler):
    protocol_version='HTTP/1.1'
    def log_message(self,*args):pass
    def do_HEAD(self): self.do_GET(True)
    def do_GET(self,head=False):
        if self.path.startswith('/announce?'):
            return self.blob(lt.bencode({b'interval':60,b'peers':b''.join(socket.inet_aton(external)+pack('>H',port) for port in bt_ports)}),head)
        if self.path=='/bt-stats.json':return self.blob(telemetry,head)
        if self.path=='/config.json':return self.blob(json.dumps(config).encode(),head)
        if self.path=='/bench.torrent':return self.blob(torrent,head)
        if self.path!='/bench.bin':return self.send_error(404)
        r=self.headers.get('Range')
        m=re.fullmatch(r'bytes=(\d{1,12})-(\d{0,12})',r or '')
        if r and not m:return self.send_error(416)
        x,y=(int(m[1]),min(N,int(m[2])+1) if m[2] else N) if m else (0,N)
        if x>=y:return self.send_error(416)
        self.send_response(206 if m else 200)
        if m:self.send_header('Content-Range',f'bytes {x}-{y-1}/{N}')
        self.send_header('Content-Length',str(y-x))
        self.send_header('ETag',f'"lab-{N}"')
        self.send_header('Accept-Ranges','bytes')
        self.send_header('Content-Type','application/octet-stream')
        self.end_headers()
        if not head:
            send(self.connection,x,y)
    def blob(self,b,head):
        self.send_response(200);self.send_header('Content-Length',str(len(b)));self.end_headers()
        if not head:self.wfile.write(b)
print("STATE preparing",flush=True)
root=pathlib.Path('seed');root.mkdir(exist_ok=True)
with (root/'bench.bin').open('wb') as f:
    for _ in range(size):f.write(BUF)
fs=lt.file_storage();fs.add_file('bench.bin',N)
t=lt.create_torrent(fs,262144,lt.create_torrent.v1_only)
tracker=f'http://{external}:18880/announce'
t.add_tracker(tracker)
lt.set_piece_hashes(t,str(root));torrent=lt.bencode(t.generate());ti=lt.torrent_info(torrent)
sessions=[]
ipfilter=lt.ip_filter()
ipfilter.add_rule('0.0.0.0','255.255.255.255',1)
for ip in allowed:ipfilter.add_rule(ip,ip,0)
for port in bt_ports:
    ss=lt.session(dict(listen_interfaces=f'{bind}:{port}',enable_dht=False,
        enable_lsd=False,enable_natpmp=False,enable_upnp=False,enable_incoming_utp=False,
        enable_outgoing_utp=False,allow_multiple_connections_per_ip=True,
        upload_rate_limit=limit*1048576//bt_count))
    ss.set_ip_filter(ipfilter)
    if ss.listen_port()!=port:raise RuntimeError(f"BT port {port} unavailable")
    h=ss.add_torrent({'ti':ti,'save_path':str(root.absolute())})
    sessions.append((ss,h))
while not all(h.status().is_seeding for _,h in sessions):
    for _,h in sessions:
        if h.status().errc.value():raise RuntimeError(h.status().errc.message())
    time.sleep(.1)
history={}
def snapshot(states):
    now=clock()
    rows=[]
    for p,s,(_,h) in zip(bt_ports,states,sessions):
        sent=s.total_payload_upload
        at,before,idle=history.get(p,(now,sent,now))
        delta=max(0,sent-before)
        if delta or not s.num_peers:idle=now
        history[p]=(now,sent,idle)
        row=dict(port=p,bytes=sent,peers=s.num_peers,rate=s.upload_payload_rate,
                 delta=delta,interval_ms=round((now-at)*1000),idle_ms=round((now-idle)*1000))
        try:
            peers=h.get_peer_info()
            row.update(rtt_ms=max((max(0,x.rtt) for x in peers),default=0),
                       pending=sum(x.upload_queue_length for x in peers),
                       buffered=sum(x.used_send_buffer for x in peers),
                       choked=sum(bool(x.flags & lt.peer_info.choked) for x in peers))
        except (AttributeError,RuntimeError):row["unavailable"]=True
        rows.append(row)
    return json.dumps(dict(v=1,service="1.5",unix_ms=time.time_ns()//1000000,ports=rows)).encode()
telemetry=snapshot([h.status() for _,h in sessions])
config=dict(service="1.5",wan=1,bt_count=bt_count,mib=size,bt=str(ti.info_hashes().v1),ed=key.hex().upper(),nodes=nodes,pin=pin,ssh=sshkey.get_name()+' '+sshkey.get_base64())
serve(FTP,18881)
for i in range(nodes+1):serve(Peer,18882+i)
serve(SSH,18905);serve(HTTP,18904);serve(HTTP,18880)
for link in [f'http://{external}:18880/bench.bin',f'https://{external}:18904/bench.bin',f'ftp://{external}:18881/bench.bin',f'ftps://{external}:18881/bench.bin',f'sftp://bench@{external}:18905/bench.bin',f'http://{external}:18880/bench.torrent',f'magnet:?xt=urn:btih:{ti.info_hashes().v1}&dn=bench.bin&xl={N}&tr={tracker}'+''.join(f'&x.pe={external}:{port}' for port in bt_ports),f'ed2k://|file|bench.bin|{N}|{key.hex().upper()}|/']:
    print('LINK '+link,flush=True)
print('PIN '+pin,flush=True)
print('READY',flush=True)
then=clock();last=0
while True:
    time.sleep(1);states=[h.status() for _,h in sessions];total=Stats.sent+sum(s.total_payload_upload for s in states);now=clock()
    print(f'METER {(total-last)/(now-then)/1048576:.2f} {Stats.active+sum(s.num_peers for s in states)} {total/1048576:.1f}',flush=True)
    telemetry=snapshot(states)
    last=total;then=now









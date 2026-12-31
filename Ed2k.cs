using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Collections.Concurrent;
using System.Threading.Tasks;

public partial class Job {
    // A hint belongs to a single in-memory task. It cannot authorize completion.
    sealed class PrefixHint {
        internal string path,url;
        internal long bytes,write,created,verified;
        internal bool Matches(FileInfo file,Job j){
            return path==file.FullName&&url==j.url&&bytes==file.Length&&
                write==file.LastWriteTimeUtc.Ticks&&created==file.CreationTimeUtc.Ticks;
        }
    }
    PrefixHint resumeHint;
    internal volatile string edDiagnostics;
    // eD2k TCP server discovery and direct peer transfer. No listeners or uploads.
    sealed class Donkey {
        const int Part=9728000, Block=184320;
        const byte Ed=0xe3, Extended=0xc5;
        readonly Job job;
        readonly byte[] key, identity=Guid.NewGuid().ToByteArray();
        readonly long length;
        readonly string partial, hashFile;
        volatile byte[] hashes;
        sealed class Session { public uint id; public IPEndPoint server; public TcpClient hub; }
        sealed class Source { public Session session; public IPEndPoint endpoint; public bool asked,answered,busy,waiting,legacy,banned,slow; public int attempts,badParts; public long useful; public long resumeAt; public double score; public DateTime after; public byte[] available; }
        readonly ushort port=(ushort)new Random().Next(20000,60000);
        // Public eD2k endpoints from the emule-security.org server.met snapshot.
        static readonly string[] Servers={
            "176.123.5.89:4725","176.125.242.230:5555","85.17.116.222:6082",
            "176.116.0.51:6555","91.208.162.87:4232","85.121.5.137:4232",
            "91.208.162.182:4232","77.42.68.79:4232","176.116.0.62:7555",
            "212.95.35.240:4232","54.37.74.32:4661","57.131.35.107:4232",
            "57.128.161.24:6666","91.208.162.55:4235","146.19.248.158:4325",
            "82.192.72.186:4661"
        };

        public Donkey(Job j) {
            job=j;
            var parsed=MuleLink(j.url);
            length=parsed.declaredSize;
            if(length>65535L*Part-1)throw new IOException("文件超过 eD2k 分块上限");
            string hex=j.url.Split('|')[4];
            key=Enumerable.Range(0,16).Select(i=>Convert.ToByte(hex.Substring(2*i,2),16)).ToArray();
            partial=j.path+"."+j.id+".ed2k.part";
            hashFile=partial+".hashes";
            if(length<Part)hashes=key;
        }
        // Use the Windows provider for the legacy file format's MD4 checksums.
        [DllImport("advapi32.dll",CharSet=CharSet.Unicode)]
        static extern bool CryptAcquireContext(out IntPtr h,string container,string provider,uint type,uint flags);
        [DllImport("advapi32.dll")] static extern bool CryptCreateHash(IntPtr h,uint alg,IntPtr k,uint f,out IntPtr hash);
        [DllImport("advapi32.dll")] static extern bool CryptHashData(IntPtr hash,byte[] data,int n,uint flags);
        [DllImport("advapi32.dll")] static extern bool CryptGetHashParam(IntPtr hash,uint param,byte[] result,ref int n,uint flags);
        [DllImport("advapi32.dll")] static extern bool CryptDestroyHash(IntPtr hash);
        [DllImport("advapi32.dll")] static extern bool CryptReleaseContext(IntPtr h,uint flags);
        static byte[] Digest(byte[] data,int n){
            IntPtr h=IntPtr.Zero,hash=IntPtr.Zero;
            try {
                int size=16;var result=new byte[size];
                if(!CryptAcquireContext(out h,null,null,1,0xf0000000)||
                   !CryptCreateHash(h,0x8002,IntPtr.Zero,0,out hash)||
                   !CryptHashData(hash,data,n,0)||!CryptGetHashParam(hash,2,result,ref size,0))
                    throw new InvalidOperationException("Windows 无法校验 eD2k 文件");
                return result;
            }finally{
                if(hash!=IntPtr.Zero)CryptDestroyHash(hash);
                if(h!=IntPtr.Zero)CryptReleaseContext(h,0);
            }
        }
        // 增量 MD4：drainer 写盘的同时喂数据，分块写满即得校验结果，
        // 不再把刚写下的 9.5 MiB 从磁盘读回重算（回环实测读回校验
        // 与写盘争抢缓存/IO，是上一轮 eD2k 速度回退的主要嫌疑）。
        // 校验的是收到的数据本身；已有续传数据仍走 PartMatches 读盘校验。
        sealed class IncrementalDigest:IDisposable{
            IntPtr ctx=IntPtr.Zero,hash=IntPtr.Zero;
            internal IncrementalDigest(){
                if(!CryptAcquireContext(out ctx,null,null,1,0xf0000000)||
                   !CryptCreateHash(ctx,0x8002,IntPtr.Zero,0,out hash)){
                    Dispose();throw new InvalidOperationException("Windows 无法校验 eD2k 文件");
                }
            }
            internal void Feed(byte[] data,int n){
                if(n>0&&!CryptHashData(hash,data,n,0))
                    throw new InvalidOperationException("Windows 无法校验 eD2k 文件");
            }
            internal byte[] Finish(){
                int size=16;var result=new byte[size];
                if(!CryptGetHashParam(hash,2,result,ref size,0))
                    throw new InvalidOperationException("Windows 无法校验 eD2k 文件");
                return result;
            }
            public void Dispose(){
                if(hash!=IntPtr.Zero){CryptDestroyHash(hash);hash=IntPtr.Zero;}
                if(ctx!=IntPtr.Zero){CryptReleaseContext(ctx,0);ctx=IntPtr.Zero;}
            }
        }
        void Status(string s){if(active>0)return;job.phases[0]=job.info=s;}
        void Check(){if(job.stop||finished)throw new OperationCanceledException();}
        void Progress(long n){job.bytes=job.chunks[0]=n;}
        static bool PublicIP(byte[] a){
            return a[0]!=0&&a[0]!=10&&a[0]!=127&&a[0]<224&&a[3]!=0&&
                !(a[0]==169&&a[1]==254)&&!(a[0]==172&&a[1]>=16&&a[1]<=31)&&
                !(a[0]==192&&a[1]==168)&&!(a[0]==100&&a[1]>=64&&a[1]<128);
        }
        TcpClient Connect(IPEndPoint endpoint){
            Check();
            var c=new TcpClient{NoDelay=true,SendTimeout=4000};
            try{
                var pending=c.BeginConnect(endpoint.Address,endpoint.Port,null,null);
                using(var wait=pending.AsyncWaitHandle){
                    for(int i=0;!wait.WaitOne(150);i++){Check();if(i>=29)throw new IOException("连接超时");}
                    c.EndConnect(pending);
                }
                return c;
            }catch{c.Close();throw;}
        }
        static void Send(TcpClient c,byte protocol,byte op,Action<BinaryWriter> body){
            using(var s=new MemoryStream())
            using(var w=new BinaryWriter(s)){
                w.Write(protocol);w.Write(0);w.Write(op);if(body!=null)body(w);
                s.Position=1;w.Write((int)s.Length-5);
                c.GetStream().Write(s.GetBuffer(),0,(int)s.Length);
            }
        }
        byte[] Read(TcpClient c,int n,DateTime until,byte[] reuse=null){
            if(n<0||n>2097152)throw new InvalidDataException("数据包长度异常");
            var b=reuse!=null&&reuse.Length==n?reuse:new byte[n];
            for(int done=0;done<n;){
                Check();
                if(DateTime.UtcNow>until)throw new IOException("节点响应超时");
                if(!c.Client.Poll(150000,SelectMode.SelectRead))continue;
                int got=c.GetStream().Read(b,done,n-done);
                if(got==0)throw new EndOfStreamException("连接已断开");
                done+=got;
            }
            return b;
        }
        sealed class Packet{public int op;public byte[] data;}
        Packet Receive(TcpClient c,DateTime until,byte[] reuse=null){
            byte[] h=Read(c,6,until);
            int n=BitConverter.ToInt32(h,1);
            if(n<1)throw new InvalidDataException();
            byte[] b=Read(c,n-1,until,reuse);
            if(h[0]==0xd4){
                if(b.Length<6)throw new InvalidDataException();
                using(var input=new DeflateStream(new MemoryStream(b,2,b.Length-6),CompressionMode.Decompress))
                using(var output=new MemoryStream()){
                    var buf=new byte[8192];int count;
                    while((count=input.Read(buf,0,buf.Length))>0){
                        if(output.Length+count>2097152)throw new InvalidDataException();
                        output.Write(buf,0,count);
                    }
                    b=output.ToArray();
                }
            }else if(h[0]!=Ed&&h[0]!=Extended)throw new InvalidDataException();
            return new Packet{op=h[5]+(h[0]==Extended?256:0),data=b};
        }
        static void Number(BinaryWriter w,byte tag,uint value){
            w.Write((byte)3);w.Write((ushort)1);w.Write(tag);w.Write(value);
        }
        void Hello(BinaryWriter w,bool peer,Session session){
            if(peer)w.Write((byte)16);
            w.Write(identity);w.Write(peer?session.id:0U);w.Write(port);
            w.Write(peer?5:4);
            byte[] nick=Encoding.ASCII.GetBytes("FastGo");
            w.Write((byte)2);w.Write((ushort)1);w.Write((byte)1);w.Write((ushort)nick.Length);w.Write(nick);
            Number(w,0x11,0x3c);
            if(peer){
                Number(w,0xfa,(1U<<28)|(3U<<12));Number(w,0xfe,16|1024);Number(w,0xfb,0x01000303);
                w.Write(session.server.Address.GetAddressBytes());w.Write((ushort)session.server.Port);
            }else{
                Number(w,0x20,0x0111);Number(w,0xfb,0x01000303);
            }
        }
        bool Same(byte[] b){return b.Length>=16&&key.SequenceEqual(b.Take(16));}
        List<IPEndPoint> Sources(TcpClient c,Session session,bool refresh=false){
            var found=new List<IPEndPoint>();
            if(!refresh)Send(c,Ed,1,w=>Hello(w,false,session));
            var until=DateTime.UtcNow.AddSeconds(10);
            bool asked=false;
            while(true){
                Packet p=refresh?null:Receive(c,until);
                if(!refresh&&p.op==5)throw new IOException("服务器拒绝连接");
                if(refresh||(p.op==0x40&&!asked&&p.data.Length>=4)){
                    asked=true;if(!refresh)session.id=BitConverter.ToUInt32(p.data,0);refresh=false;
                    Status("已连接服务器，正在查找来源");
                    Send(c,Ed,0x19,w=>{
                        w.Write(key);
                        if(length>uint.MaxValue){w.Write(0);w.Write(length);}
                        else w.Write((uint)length);
                    });
                    continue;
                }
                if(p.op!=0x42||!Same(p.data)||p.data.Length<17)continue;
                for(int i=0;i<p.data[16]&&17+6*(i+1)<=p.data.Length;i++){
                    int at=17+6*i;
                    var ip=p.data.Skip(at).Take(4).ToArray();
                    int tcp=BitConverter.ToUInt16(p.data,at+4);
                    if(tcp!=0&&(IPAddress.IsLoopback(session.server.Address)?IPAddress.IsLoopback(new IPAddress(ip)):PublicIP(ip)))
                        found.Add(new IPEndPoint(new IPAddress(ip),tcp));
                }
                return found;
            }
        }
        bool ValidSet(byte[] data){
            if(data.Length==(length/Part+1)*16)return Digest(data,data.Length).SequenceEqual(key);
            // Some peers omit the terminal empty part. Only accept a table bound to this file ID.
            if(length<Part||length%Part!=0||data.Length!=length/Part*16)return false;
            if(data.Length==16?data.SequenceEqual(key):Digest(data,data.Length).SequenceEqual(key))return true;
            var full=data.Concat(Digest(new byte[0],0)).ToArray();
            return Digest(full,full.Length).SequenceEqual(key);
        }
        // Only advance after reading and validating a contiguous part from the open file.
        long verifiedThrough,deferred;
        void RememberPrefix(){
            job.resumeHint=null;
            if(verifiedThrough<Part||verifiedThrough>=length)return;
            try{
                var file=new FileInfo(partial);
                if(!file.Exists||file.Length<verifiedThrough||file.Length>=length)return;
                job.resumeHint=new PrefixHint{path=file.FullName,url=job.url,bytes=file.Length,
                    write=file.LastWriteTimeUtc.Ticks,created=file.CreationTimeUtc.Ticks,verified=verifiedThrough};
            }catch(IOException){}catch(UnauthorizedAccessException){}
        }
        void VerifyDeferred(FileStream f){
            if(deferred==0)return;
            long end=verifiedThrough;
            verifiedThrough=0;
            Status("正在复核续传分块");
            while(verifiedThrough<deferred)CheckPart(f,verifiedThrough,hashes);
            verifiedThrough=end;deferred=0;
        }
        byte[] verifyBuffer;
        // 只读盘算 MD4，不推进任何状态。下载中的分块校验在 sync 锁外调用它，
        // 避免一次 9.5 MiB 读盘+哈希阻塞所有来源的提交与认领；调用方负责
        // 在锁内推进 verifiedThrough 或截断坏块。verifyBuffer 只被单个
        // 校验者使用（draining 标志保证），顺序校验路径同理。
        bool PartMatches(Stream input,long from,byte[] table){
            int n=(int)Math.Min(Part,length-from);
            var buf=verifyBuffer??(verifyBuffer=new byte[Part]);
            input.Position=from;
            for(int i=0;i<n;){
                int read=input.Read(buf,i,n-i);
                if(read==0)throw new IOException("分块长度错误");
                i+=read;
            }
            return Digest(buf,n).SequenceEqual(table.Skip((int)(from/Part)*16).Take(16));
        }
        void CheckPart(FileStream f,long from,byte[] table){
            Check();
            if(from!=verifiedThrough)throw new InvalidDataException("分块校验顺序异常");
            int n=(int)Math.Min(Part,length-from);
            if(!PartMatches(f,from,table)){
                f.SetLength(from);Progress(from);throw new InvalidDataException("分块校验失败，已丢弃损坏分块");
            }
            verifiedThrough=from+n;
        }
        long loadedLength;
        void Load(FileStream f){
            if(f.Length>length)throw new IOException("临时文件长度错误");
            // 本次会话开始前已有的字节若校验失败，不能把账算到新来源头上。
            loadedLength=f.Length;
            if(hashes==null&&File.Exists(hashFile)&&new FileInfo(hashFile).Length<=1048576){
                var cached=File.ReadAllBytes(hashFile);
                if(ValidSet(cached))hashes=cached;
            }
            if(hashes==null){
                Progress(f.Length);
                if(f.Length>0)Status("已有数据已保留，等待来源提供分块校验表");
                return;
            }
            VerifyExisting(f,hashes);
        }
        void VerifyExisting(FileStream f,byte[] table){
            verifiedThrough=deferred=0;
            var hint=job.resumeHint;
            job.resumeHint=null;
            if(hint!=null&&hint.verified%Part==0&&hint.verified<=f.Length&&f.Length<length){
                try{
                    if(hint.Matches(new FileInfo(partial),job))verifiedThrough=deferred=hint.verified;
                }catch(IOException){}catch(UnauthorizedAccessException){}
            }
            Status("正在校验已有分块");
            for(long pos=verifiedThrough;pos<f.Length&&Math.Min(pos+Part,length)<=f.Length;pos+=Part){
                Status("校验分块 "+(pos/Part+1)+" / "+((length+Part-1)/Part));
                CheckPart(f,pos,table);
            }
            Progress(f.Length);
        }
        void Require(TcpClient c,byte op){Send(c,Ed,op,w=>w.Write(key));}
        readonly Dictionary<IPEndPoint,Source> pool=new Dictionary<IPEndPoint,Source>();
        int exchanged,connected,queries,cached,kadCount;
        string kadState="未配置";
        static readonly Dictionary<string,List<Tuple<IPEndPoint,DateTime,double>>> recent=new Dictionary<string,List<Tuple<IPEndPoint,DateTime,double>>>();
        string FileKey {get{return BitConverter.ToString(key);}}
        void Remember(Source src,double speed){
            if(!PublicIP(src.endpoint.Address.GetAddressBytes()))return;
            lock(recent){
                foreach(var k in recent.Keys.ToList()){
                    recent[k].RemoveAll(x=>x.Item2<DateTime.UtcNow);
                    if(recent[k].Count==0)recent.Remove(k);
                }
                if(!recent.ContainsKey(FileKey)){
                    if(recent.Count>=32)recent.Remove(recent.Keys.First());
                    recent[FileKey]=new List<Tuple<IPEndPoint,DateTime,double>>();
                }
                var list=recent[FileKey];
                list.RemoveAll(x=>x.Item1.Equals(src.endpoint));
                list.Add(Tuple.Create(src.endpoint,DateTime.UtcNow.AddMinutes(15),speed));
                list.Sort((a,b)=>b.Item3.CompareTo(a.Item3));
                if(list.Count>12)list.RemoveAt(12);
            }
        }
        // Optional read-only Kad2 lookup. Contacts use big-endian IPv4 in little-endian uints.
        sealed class Contact{public byte[] id;public IPEndPoint ep;}
        static Contact ContactAt(BinaryReader r){
            byte[] id=r.ReadBytes(16),ip=r.ReadBytes(4);Array.Reverse(ip);
            int udp=r.ReadUInt16();r.ReadUInt16();int version=r.ReadByte();
            if(version<2||udp<1024||!PublicIP(ip))return null;
            return new Contact{id=id,ep=new IPEndPoint(new IPAddress(ip),udp)};
        }
        static List<Contact> ReadNodes(BinaryReader r){
            var nodes=new List<Contact>();
            if(r.ReadUInt32()!=0)return nodes;
            uint v=r.ReadUInt32();if(v<1||v>3)return nodes;
            bool simple=v==1||(v==3&&r.ReadUInt32()==1);
            uint n=r.ReadUInt32();
            if(n>4096)return nodes;
            for(int i=0;i<n;i++){
                var c=ContactAt(r);
                if(!simple){r.ReadUInt64();r.ReadByte();}
                if(c!=null)nodes.Add(c);
            }
            return nodes;
        }
        static byte[] WireKey(byte[] hash){
            byte[] b=(byte[])hash.Clone();
            for(int i=0;i<16;i+=4)Array.Reverse(b,i,4);
            return b;
        }
        static List<IPEndPoint> ParseKad(byte[] b,byte[] target,byte[] sender){
            var result=new List<IPEndPoint>();
            using(var r=new BinaryReader(new MemoryStream(b))){
                if(r.ReadUInt16()!=0x3be4||!r.ReadBytes(16).SequenceEqual(sender)||!r.ReadBytes(16).SequenceEqual(target))return result;
                int n=r.ReadUInt16();if(n>100)return result;
                for(int i=0;i<n;i++){
                    r.ReadBytes(16);int tags=r.ReadByte();
                    uint ip=0,port=0,type=0;
                    for(int j=0;j<tags;j++){
                        int t=r.ReadByte(),len=r.ReadUInt16();if(len>128)throw new InvalidDataException();
                        byte[] name=r.ReadBytes(len);uint val;
                        switch(t){
                            case 1:r.ReadBytes(16);continue;
                            case 2:r.ReadBytes(r.ReadUInt16());continue;
                            case 3:val=r.ReadUInt32();break;
                            case 8:val=r.ReadUInt16();break;
                            case 9:val=r.ReadByte();break;
                            case 11:r.ReadUInt64();continue;
                            default:throw new InvalidDataException();
                        }
                        if(len!=1)continue;
                        if(name[0]==254)ip=val;if(name[0]==253)port=val;if(name[0]==255)type=val;
                    }
                    var bytes=BitConverter.GetBytes(ip);Array.Reverse(bytes);
                    if((type==1||type==4)&&port>=1024&&port<=65535&&PublicIP(bytes))
                        result.Add(new IPEndPoint(new IPAddress(bytes),(int)port));
                }
                if(r.BaseStream.Position!=b.Length)throw new InvalidDataException();
            }
            return result;
        }
        static string Distance(Contact c,byte[] target){
            return BitConverter.ToString(WireKey(c.id.Zip(target,(x,y)=>(byte)(x^y)).ToArray()));
        }
        void Lookup(Session seed){
            string path=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"nodes.dat");
            if(!File.Exists(path)||!PublicIP(seed.server.Address.GetAddressBytes()))return;
            try{
                List<Contact> nodes;
                using(var r=new BinaryReader(File.OpenRead(path)))nodes=ReadNodes(r);
                byte[] target=WireKey(key);
                var seen=new HashSet<IPAddress>();
                kadState="查询中";Diagnostics();
                using(var udp=new UdpClient(AddressFamily.InterNetwork)){
                    for(int step=0;step<(Turbo?12:6)&&!finished&&!job.stop;step++){
                        var c=nodes.Where(x=>!seen.Contains(x.ep.Address)).OrderBy(x=>Distance(x,target),StringComparer.Ordinal).FirstOrDefault();
                        if(c==null)break;
                        seen.Add(c.ep.Address);
                        var req=new byte[]{0xe4,0x21,4}.Concat(target).Concat(c.id).ToArray();
                        try{
                            udp.Send(req,req.Length,c.ep);
                            var until=DateTime.UtcNow.AddMilliseconds(650);
                            bool asked=false;
                            while(!finished&&!job.stop&&DateTime.UtcNow<until){
                                if(!udp.Client.Poll(80000,SelectMode.SelectRead))continue;
                                IPEndPoint from=null;byte[] b=udp.Receive(ref from);
                                if(!from.Equals(c.ep)||b.Length<19||b.Length>8192||b[0]!=0xe4)continue;
                                if(!asked&&b[1]==0x29&&target.SequenceEqual(b.Skip(2).Take(16))&&b[18]<=8&&b.Length==19+b[18]*25){
                                    using(var r=new BinaryReader(new MemoryStream(b,19,b.Length-19))){
                                        for(int i=0;i<b[18];i++){var next=ContactAt(r);if(next!=null)nodes.Add(next);}
                                    }
                                    asked=true;
                                    var find=new byte[]{0xe4,0x34}.Concat(target).Concat(new byte[2]).Concat(BitConverter.GetBytes(length)).ToArray();
                                    udp.Send(find,find.Length,c.ep);
                                    until=DateTime.UtcNow.AddMilliseconds(650);
                                }else if(asked&&b[1]==0x3b){
                                    var entries=ParseKad(b,target,c.id);
                                    lock(pool){
                                        int before=pool.Count;
                                        Offer(seed,entries.Take(12),false);kadCount+=pool.Count-before;
                                    }
                                    break;
                                }
                            }
                        }catch(SocketException){}catch(IOException){}catch(InvalidDataException){}
                    }
                }
                kadState=nodes.Count==0?"无节点":kadCount.ToString();
            }catch(Exception){kadState="不可用";}
            Diagnostics();
        }
        void Restore(Session session){
            if(!PublicIP(session.server.Address.GetAddressBytes()))return;
            lock(recent){
                List<Tuple<IPEndPoint,DateTime,double>> list;
                if(!recent.TryGetValue(FileKey,out list))return;
                foreach(var entry in list.Where(x=>x.Item2>DateTime.UtcNow)){
                    pool[entry.Item1]=new Source{endpoint=entry.Item1,session=session,score=entry.Item3};
                    cached++;
                }
            }
        }
        void Diagnostics(){
            lock(pool){
                job.peerStats="服务器 "+connected+" · 来源 "+pool.Count+" · 交换 "+exchanged;
                job.edDiagnostics=job.peerStats+" · Kad "+kadState+" · 缓存 "+cached+" · 排队 "+pool.Values.Count(x=>x.waiting)+" · 通道 "+active+(headNote==null?"":" · "+headNote);
            }
        }
        void Offer(Session session,IEnumerable<IPEndPoint> entries,bool sx){
            lock(pool){
                foreach(var ep in entries){
                    if(pool.Count>=(Turbo?100:36)||finished||job.stop)break;
                    if(pool.ContainsKey(ep)||bannedIps.ContainsKey(ep.Address))continue;
                    if(sx&&pool.Keys.Any(x=>x.Address.Equals(ep.Address))&&!IPAddress.IsLoopback(ep.Address))continue;
                    pool.Add(ep,new Source{session=session,endpoint=ep});
                    if(sx)exchanged++;
                }
                Diagnostics();
                Monitor.PulseAll(pool);
            }
        }
        // HELLOANSWER: user hash, ID, port, tag count. Unknown tags disable optional SX only.
        static bool HasSX2(byte[] b,Source src){
            if(b.Length<26)return false;
            int count=BitConverter.ToInt32(b,22),i=26;
            if(count<1||count>64)return false;
            while(count-->0&&i+2<=b.Length){
                int type=b[i++],id;
                if(type>=128){type-=128;id=b[i++];}
                else{
                    int n=BitConverter.ToUInt16(b,i);i+=2;
                    if(n==0||i+n>b.Length)return false;
                    id=n==1?b[i]:-1;i+=n;
                }
                if(type==3&&i+4<=b.Length){
                    uint flags=BitConverter.ToUInt32(b,i);
                    if(id==0xfa&&((flags>>12)&15)>=3)src.legacy=true;
                    if(id==0xfe&&(flags&1024)!=0){src.legacy=false;return true;}
                }
                if(type==2&&i+2<=b.Length){i+=2+BitConverter.ToUInt16(b,i);}
                else if(type>=17&&type<=32)i+=type-16;
                else if(type==3)i+=4;
                else if(type==8)i+=2;
                else if(type==9)i++;
                else return false;
            }
            return false;
        }
        void Exchange(Source src,byte[] b){
            int skip=src.legacy?0:1;
            if(!src.asked||src.answered||b.Length<18+skip||(!src.legacy&&b[0]!=4)||!key.SequenceEqual(b.Skip(skip).Take(16)))return;
            int count=BitConverter.ToUInt16(b,16+skip),stride=src.legacy?28:29;
            if(count>500||b.Length!=18+skip+stride*count)return;
            src.answered=true;
            var list=new List<IPEndPoint>();
            for(int i=18+skip;i<b.Length&&list.Count<12;i+=stride){
                var ip=new byte[]{b[i+3],b[i+2],b[i+1],b[i]};
                int tcp=BitConverter.ToUInt16(b,i+4);
                if(tcp<1024||(!src.legacy&&(b[i+28]&4)!=0))continue;
                var addr=new IPAddress(ip);
                if(IPAddress.IsLoopback(src.session.server.Address)?IPAddress.IsLoopback(addr):PublicIP(ip))
                    list.Add(new IPEndPoint(addr,tcp));
            }
            Offer(src.session,list,true);
        }
        void TransferFrom(TcpClient c,FileStream f,Source src){
            var session=src.session;
            Send(c,Ed,1,w=>Hello(w,true,session));
            var until=DateTime.UtcNow.AddSeconds(15);
            bool ready=false,requested=false,queued=false;
            byte[] available=null;
            while(true){
                var p=Receive(c,until);
                if((p.op&255)==(src.legacy?0x82:0x84))Exchange(src,p.data);
                if(p.op==0x48)throw new IOException("节点没有此文件");
                if(p.op==0x4c&&!ready){
                    ready=true;Require(c,0x58);if(length>Part)Require(c,0x4f);
                    if(hashes==null)Require(c,0x51);
                    if(!src.asked&&(HasSX2(p.data,src)||src.legacy)&&Interlocked.Increment(ref queries)<=8){
                        src.asked=true;
                        if(src.legacy)Send(c,Extended,0x81,w=>w.Write(key));
                        else Send(c,Extended,0x83,w=>{w.Write((byte)4);w.Write((ushort)0);w.Write(key);});
                    }
                }
                if(p.op==0x59&&length<=Part&&Same(p.data))available=src.available=new byte[0];
                if(p.op==0x50&&Same(p.data)&&p.data.Length>=18){
                    int count=BitConverter.ToUInt16(p.data,16);
                    if(count!=0&&p.data.Length<18+(count+7)/8)throw new InvalidDataException();
                    available=src.available=count==0?new byte[0]:p.data.Skip(18).ToArray();
                }
                if(p.op==0x52&&Same(p.data)&&p.data.Length>=18&&hashes==null){
                    byte[] set=p.data.Skip(18).ToArray();
                    if(BitConverter.ToUInt16(p.data,16)*16!=set.Length||!ValidSet(set))throw new InvalidDataException("分块列表校验失败");
                    lock(sync)if(hashes==null){
                        // Publish the table only after existing complete parts pass verification.
                        File.WriteAllBytes(hashFile,set);
                        VerifyExisting(f,set);
                        hashes=set;
                        if(verifiedThrough==length){finished=true;return;}
                    }
                }
                if(ready&&available!=null&&hashes!=null&&!requested){
                    requested=true;
                    Require(c,0x54);until=DateTime.UtcNow.AddSeconds(60);
                    Status("等待节点分配下载通道");
                }
                if((p.op==0x160||p.op==0x5c)&&p.data.Length>=2){
                    Status("远端排队 · 第 "+BitConverter.ToUInt16(p.data,0)+" 位");
                    if(!queued){
                        queued=true;
                        lock(pool){
                            src.waiting=true;Diagnostics();
                            bool spare=pool.Values.Any(x=>!x.busy&&x.attempts==0);
                            until=DateTime.UtcNow.AddSeconds(spare&&pool.Values.Count(x=>x.waiting)>=(Turbo?10:2)?20:120);
                        }
                    }
                }
                if(requested&&p.op==0x55)break;
            }
            job.liveThreads=Interlocked.Increment(ref active);
            lock(pool){src.waiting=false;Diagnostics();}
            byte[] packetBuffer=null;
            try{
                while(true){
                    Check();
                    if(src.banned)return;
                    // 上次校验若抛错退出，由任一活跃来源在这里重试推进。
                    CommitReady(f);
                    bool adaptive=Turbo && job.kbLimit==0 && GlobalKB==0;
                    // Give unmeasured and slow peers one block. Promote fast peers to three.
                    int batch=adaptive && (src.useful==0 || src.slow) ? Block : 3*Block;
                    Piece piece=Claim(f,available,src,batch);
                    if(piece==null){
                        lock(sync){
                            for(long pos=(f.Length/Part+1)*Part;pos<length;pos+=Part){
                                if(Has(available,pos)){src.resumeAt=pos;break;}
                            }
                        }
                        return;
                    }
                    try{
                        long started=System.Diagnostics.Stopwatch.GetTimestamp();
                        byte[] data=Fetch(c,piece,ref packetBuffer,src);
                        double seconds=(System.Diagnostics.Stopwatch.GetTimestamp()-started)/(double)System.Diagnostics.Stopwatch.Frequency;
                        if(adaptive && data.Length>=Block)
                            src.slow=data.Length<seconds*(src.slow?384:192)*1024;
                        bool accepted=false;
                        lock(sync){
                            Piece current;
                            if(!window.TryGetValue(piece.start,out current)||current!=piece||piece.data!=null){
                                Recycle(data);
                                // A faster source won this range. Avoid immediately blocking the next window.
                                var rest=DateTime.UtcNow.AddMilliseconds(1200);
                                while(active>3&&!finished&&!job.stop&&DateTime.UtcNow<rest&&window.Count>0)
                                    Monitor.Wait(sync,100);
                                continue;
                            }
                            if(src.banned){Recycle(data);continue;}
                            // 隔离分块的接受侧同样按 IP 把关：认领后租约
                            // 被其他 IP 接管的在途数据直接丢弃，防止混合
                            // 供应绕过 Claim 的单源隔离。
                            long piecePart=piece.start/Part*Part;
                            Tuple<IPAddress,DateTime> lease;
                            if(failedParts.Contains(piecePart)
                               &&retryOwner.TryGetValue(piecePart,out lease)
                               &&lease.Item2>=DateTime.UtcNow
                               &&!lease.Item1.Equals(src.endpoint.Address)){
                                Recycle(data);continue;
                            }
                            src.useful+=data.Length;piece.data=data;piece.from=src;accepted=true;
                            windowBytes+=data.Length;
                            Monitor.PulseAll(sync);
                        }
                        // 写盘与分块校验由单个 drainer 推进，校验读盘+MD4 在锁外；
                        // 本来源不等待校验结果，立刻去认领下一块。
                        if(accepted)CommitReady(f);
                    }finally{
                        lock(sync){
                            Piece current;
                            if(window.TryGetValue(piece.start,out current)&&current==piece&&piece.data==null){
                                piece.owners--;Monitor.PulseAll(sync);
                            }
                        }
                    }
                }
            }finally{job.liveThreads=Interlocked.Decrement(ref active);}
        }
        readonly object sync=new object();
        volatile bool finished;
        int active;
        sealed class Piece{
            public long start,end;
            public DateTime since;
            public int owners;
            public byte[] data; public int credited;
            public Source from;
        }
        readonly SortedDictionary<long,Piece> window=new SortedDictionary<long,Piece>();
        // draining 保证同一时刻只有一个线程推进写盘/校验，防重复校验同一块。
        bool draining;
        // 窗口中已收到未写盘的字节数，背压判断用。只在 sync 锁内增减：
        // 接受 Piece 时加，drainer 写盘移除时减。
        long windowBytes;
        // 每个待校验分块的数据来源与字节数，校验失败时据此归因。
        readonly Dictionary<long,Dictionary<Source,long>> partSources=new Dictionary<long,Dictionary<Source,long>>();
        // 封禁 IP 集合：Offer 与池内调度在 pool 锁内读，PenalizePart
        // 在 sync 锁内写，普通 HashSet 并发读写不安全。用并发字典
        // 当集合，避免引入 pool/sync 反向锁顺序（Codex 第四轮复核）。
        readonly ConcurrentDictionary<IPAddress,byte> bannedIps=new ConcurrentDictionary<IPAddress,byte>();
        // 可归因坏块按 IP 累计（与租约、归因、拉黑同粒度）：同 IP
        // 轮换端口各供一轮坏块也要累计到封禁，不能靠换端口清零
        // （Codex 第三轮复测反例）。每个可归因失败块对该 IP 只记
        // 一次，同块多端口共同供应不重复计数。只对可归因（单一
        // IP 供整块）的失败计数，混合块不记，NAT 误伤面不变。
        readonly Dictionary<IPAddress,int> badPartsByIp=new Dictionary<IPAddress,int>();
        // 混合来源分块校验失败后登记的待隔离分块：下次重下该块时只允许
        // 一个来源供应（retryOwner，带租约防来源断开后死锁），使第二次
        // 失败可归因到单一来源。混合失败本身不累计处罚，避免误封好源。
        readonly HashSet<long> failedParts=new HashSet<long>();
        readonly Dictionary<long,Tuple<IPAddress,DateTime>> retryOwner=new Dictionary<long,Tuple<IPAddress,DateTime>>();
        // 当前正在写盘的分块的增量哈希状态。hashedThrough 是已喂入哈希
        // 的连续字节末端；分块含续传已有字节时，先把已有前缀读入哈希。
        IncrementalDigest partDigest;
        long digestPart=-1,hashedThrough;
        volatile string headNote;
        long headIndex=-1;
        DateTime headSince,headChecked;
        void ResetDigest(){
            if(partDigest!=null){partDigest.Dispose();partDigest=null;}
            digestPart=-1;hashedThrough=0;
        }
        // 确保增量哈希覆盖到 piece.start：新分块时建哈希，若分块前部是
        // 本次会话前已有字节（loadedLength 以内），把该前缀从磁盘读入。
        void EnsureDigest(FileStream f,long partStart,long upto){
            if(digestPart!=partStart){
                ResetDigest();
                partDigest=new IncrementalDigest();
                digestPart=partStart;hashedThrough=partStart;
            }
            if(hashedThrough<upto){
                // 只会发生在分块前部已有续传数据时，量级小于一个分块。
                long saved=f.Position;
                var buf=verifyBuffer??(verifyBuffer=new byte[Part]);
                f.Position=hashedThrough;
                while(hashedThrough<upto){
                    int read=f.Read(buf,0,(int)Math.Min(buf.Length,upto-hashedThrough));
                    if(read==0)throw new IOException("分块长度错误");
                    partDigest.Feed(buf,read);hashedThrough+=read;
                }
                f.Position=saved;
            }
        }
        // 把窗口头部连续 Piece 写盘并增量哈希，到达分块边界即比对 MD4。
        // 校验失败只截断坏块本身：窗口里后续分块的 Piece 全部保留，
        // Claim 会优先补认领被截断出的缺口，不再 window.Clear() 全丢。
        // 每写一个 Piece 就释放一次锁，让来源的接受/认领不被整块写盘阻塞。
        void CommitReady(FileStream f){
            lock(sync){
                if(draining)return;
                draining=true;
            }
            try{
                while(true){
                    bool progressed=false,failed=false;
                    lock(sync){
                        Piece current;
                        if(window.TryGetValue(f.Length,out current)&&current.data!=null){
                            progressed=true;
                            long partStart=current.start/Part*Part;
                            Dictionary<Source,long> contributors;
                            if(!partSources.TryGetValue(partStart,out contributors))
                                partSources[partStart]=contributors=new Dictionary<Source,long>();
                            if(current.from!=null){
                                long already;
                                contributors.TryGetValue(current.from,out already);
                                contributors[current.from]=already+current.data.Length;
                            }
                            EnsureDigest(f,partStart,current.start);
                            f.Position=current.start;
                            f.Write(current.data,0,current.data.Length);
                            partDigest.Feed(current.data,current.data.Length);
                            hashedThrough=current.end;
                            window.Remove(current.start);
                            windowBytes-=current.data.Length;
                            Recycle(current.data);
                            Progress(f.Length);
                            if(f.Length%Part==0||f.Length==length){
                                byte[] table=hashes;
                                bool ok=partDigest.Finish().SequenceEqual(
                                    table.Skip((int)(partStart/Part)*16).Take(16));
                                ResetDigest();
                                partSources.TryGetValue(partStart,out contributors);
                                partSources.Remove(partStart);
                                if(ok){
                                    verifiedThrough=partStart+Math.Min(Part,length-partStart);
                                    failedParts.Remove(partStart);
                                    retryOwner.Remove(partStart);
                                    job.info=job.phases[0]="正在下载 · "+active+" 个来源 · 分块 "+Math.Min(f.Length/Part+1,(length+Part-1)/Part);
                                    if(f.Length==length)finished=true;
                                }else{
                                    f.SetLength(partStart);
                                    Progress(partStart);
                                    PenalizePart(partStart,contributors);
                                    // 截断后该块全部字节都将重新下载，
                                    // 后续失败不再受已有字节免责影响。
                                    if(loadedLength>partStart)loadedLength=partStart;
                                    job.info=job.phases[0]="分块校验失败，已丢弃损坏分块并重新下载";
                                    failed=true;
                                }
                            }
                            Monitor.PulseAll(sync);
                        }
                    }
                    if(failed||!progressed)return;
                }
            }finally{
                lock(sync){draining=false;Monitor.PulseAll(sync);}
            }
        }
        // 坏块归因与处罚。分块级 MD4 无法定位是哪块 Piece 坏的。
        // 归因粒度统一为 IP，与隔离租约（retryOwner）、拉黑
        // （bannedIps）一致：同一 IP 的多个端口视为同一来源，
        // 否则隔离重试时同 IP 双端口供应会被判成混合、永远归因
        // 不了（Codex 复测：127.0.0.1:1234 认领后 :5678 仍获准，
        // 租约本身是 IP 粒度，但贡献计数原先是端点粒度）。
        // - 单一 IP 供应了该块全部新字节：可归因，该 IP 的全部
        //   供应端点记坏账，累计 2 次拉黑该 IP。按实际供应量
        //   判断而非固定半块字节数，小文件（如 4,000,000 字节）
        //   全坏源供应同样能记账。
        // - 多个 IP 混合供应：不累计处罚、不冷却好源，登记待隔离
        //   分块，下次重下时由 Claim 限制为单一 IP 供应，第二次
        //   失败即可归因。
        // - 分块含本次会话前已有字节：不记账，避免冤枉新来源；
        //   截断重下后 loadedLength 已回退，隔离重试可正常归因。
        // 拉黑范围：封该 IP 的供应端点与本任务内同 IP 的新来源
        // （Offer 跳过 bannedIps）；已建立的同 IP 其他连接不强制
        // 断开，避免误伤共享出口（NAT）后的其他用户，它们若供应
        // 坏块会各自走归因流程。被封来源在途 Piece 在接受时丢弃。
        void PenalizePart(long partStart,Dictionary<Source,long> contributors){
            if(contributors==null||contributors.Count==0)return;
            long partLength=Math.Min(Part,length-partStart);
            long supplied=contributors.Values.Sum();
            foreach(var entry in contributors)
                entry.Key.useful=Math.Max(0,entry.Key.useful-entry.Value);
            if(partStart<loadedLength)return;
            var ips=new HashSet<IPAddress>(contributors.Keys.Select(x=>x.endpoint.Address));
            if(ips.Count>1||supplied<partLength){
                // 多 IP 混合供应或供应不完整（其余字节来源不明）：隔离重试。
                failedParts.Add(partStart);
                retryOwner.Remove(partStart);
                return;
            }
            IPAddress ip=contributors.Keys.First().endpoint.Address;
            int badCount;
            badPartsByIp.TryGetValue(ip,out badCount);
            badPartsByIp[ip]=++badCount;
            foreach(Source src in contributors.Keys){
                src.badParts=badCount;
                src.score-=1000000.0*src.badParts;
                DateTime cooldown=DateTime.UtcNow.AddSeconds(60*src.badParts);
                if(cooldown>src.after)src.after=cooldown;
                if(src.badParts>=2){
                    src.banned=true;
                    bannedIps.TryAdd(ip,0);
                }
            }
        }
        static bool Has(byte[] map,long offset){
            int index=(int)(offset/Part);
            return map.Length==0||(index/8<map.Length&&(map[index/8]&(1<<(index%8)))!=0);
        }
        // 队头分块长时间无来源时明确提示，避免用户以为死机。
        // 完整乱序落盘不在本轮范围，设计见 docs/muse-optimization-notes.md。
        void NoteHead(FileStream f,byte[] available){
            if((DateTime.UtcNow-headChecked).TotalSeconds<1)return;
            headChecked=DateTime.UtcNow;
            long index=f.Length/Part;
            if(index!=headIndex){headIndex=index;headSince=DateTime.UtcNow;headNote=null;}
            if((DateTime.UtcNow-headSince).TotalSeconds<30)return;
            long headStart=index*Part;
            bool headCovered=Has(available,headStart)||window.Values.Any(x=>x.start<headStart+Part&&(x.data!=null||x.owners>0));
            bool futureCovered=window.Values.Any(x=>x.start>=headStart+Part&&x.data!=null)
                ||(headStart+Part<length&&Has(available,headStart+Part));
            if(!headCovered&&futureCovered)
                headNote="等待第 "+(index+1)+" 分块来源，后续分块已有来源覆盖";
            else if(headCovered)
                headNote=null;
        }
        // 待隔离分块只允许一个来源供应，第二次失败才能归因。
        // 租约持有者是 IP（与贡献归因、拉黑同粒度）：同 IP 任意
        // 端口视为同一来源可继续供应，其他 IP 一律拒绝。租约
        // 60 秒：供应者断开后由 ReleaseRetryLease 释放或到期后
        // 其他来源可接管，避免死锁。每次认领续租。
        bool CanClaim(Source src,long start){
            long partStart=start/Part*Part;
            if(!failedParts.Contains(partStart))return true;
            Tuple<IPAddress,DateTime> owner;
            if(!retryOwner.TryGetValue(partStart,out owner)||owner.Item2<DateTime.UtcNow){
                retryOwner[partStart]=Tuple.Create(src.endpoint.Address,DateTime.UtcNow.AddSeconds(60));
                return true;
            }
            if(owner.Item1.Equals(src.endpoint.Address)){
                retryOwner[partStart]=Tuple.Create(owner.Item1,DateTime.UtcNow.AddSeconds(60));
                return true;
            }
            return false;
        }
        // 来源断开时释放其 IP 持有的隔离租约（同 IP 还有其他活跃
        // 连接时不释放，由它们继续供应）。调用方不得持有 pool 锁，
        // 避免与 sync 锁顺序交叉。
        void ReleaseRetryLease(IPAddress ip){
            bool otherActive;
            lock(pool)otherActive=pool.Values.Any(x=>x.busy&&x.endpoint.Address.Equals(ip));
            if(otherActive)return;
            lock(sync){
                var mine=retryOwner.Where(x=>x.Value.Item1.Equals(ip)).Select(x=>x.Key).ToList();
                foreach(long part in mine)retryOwner.Remove(part);
                if(mine.Count>0)Monitor.PulseAll(sync);
            }
        }
        Piece Claim(FileStream f,byte[] available,Source src,int batch){
            lock(sync){
                while(!finished&&!job.stop){
                    long next=f.Length;
                    if(next>=length)return null;
                    NoteHead(f,available);
                    // 背压：窗口已积压超过约 1.5 个分块时，非队头 Piece
                    // 暂停认领，等 drainer 写盘推进后再继续。上一轮校验
                    // 移出锁后来源无限制超前下载，窗口长期满载、工作集
                    // 峰值涨约 70 MiB 且速度回退；队头/缺口 Piece 不受
                    // 背压限制，保证 drainer 永远有活干、不会饿死。
                    bool backpressure=windowBytes>=Part*3/2;
                    // 校验失败截断后，窗口里保留着后续分块的 Piece，文件头部
                    // 出现缺口。缺口必须优先认领，否则只会越下越靠后、头部
                    // 永远补不上。缺口上界取窗口首个 Piece 的起点。
                    long firstStart=window.Count>0?window.Values.First().start:length;
                    // 缺口认领不受窗口上限约束：窗口被后续 Piece 占满时
                    // 恰恰最需要先补头部，否则窗口永远排不出去。
                    if(firstStart>next&&Has(available,next)&&CanClaim(src,next)){
                        long boundary=Math.Min(length,(next/Part+1)*Part);
                        var gap=new Piece{start=next,end=Math.Min(Math.Min(next+batch,boundary),firstStart),since=DateTime.UtcNow,owners=1};
                        window.Add(next,gap);return gap;
                    }
                    foreach(var piece in window.Values){
                        if(piece.owners==0&&piece.data==null&&Has(available,piece.start)&&CanClaim(src,piece.start)
                           &&(!backpressure||piece.start<f.Length+Part)){
                            piece.owners=1;piece.since=DateTime.UtcNow;return piece;
                        }
                        next=Math.Max(next,piece.end);
                    }
                    // Rescue a straggler before it fills the entire reorder buffer.
                    if(window.Count>=8&&job.kbLimit==0&&GlobalKB==0){
                        var head=window.Values.First();
                        if(head.owners==1&&head.data==null&&Has(available,head.start)&&CanClaim(src,head.start)&&
                           (DateTime.UtcNow-head.since).TotalMilliseconds>=140&&window.Values.Count(p=>p.data!=null)>=6){
                            head.owners++;return head;
                        }
                    }
                    // Keep fast peers busy across part boundaries. Commit and verify in order.
                    if(next<length&&window.Count<(Turbo?36:8)&&Has(available,next)&&CanClaim(src,next)
                       &&(!backpressure||next<f.Length+Part)){
                        long boundary=Math.Min(length,(next/Part+1)*Part);
                        var part=new Piece{start=next,end=Math.Min(next+batch,boundary),since=DateTime.UtcNow,owners=1};
                        window.Add(next,part);return part;
                    }
                    if(window.Count==0||!Has(available,f.Length)&&!Has(available,next))return null;
                    var first=window.Values.First();
                    if(first.data==null && first.owners==1 && job.kbLimit==0 && GlobalKB==0 &&
                       Has(available,first.start) && CanClaim(src,first.start)){
                        // A fast peer can rescue an untouched head at EOF or a full window.
                        bool blocked=Turbo && src.useful>=Block && !src.slow && first.credited==0 &&
                            (next>=length || window.Count>=36) && window.Values.Any(p=>p.data!=null);
                        if((DateTime.UtcNow-first.since).TotalMilliseconds>=(blocked?220:800)){
                            first.owners++;return first;
                        }
                    }
                    // 无进展兜底：窗口头已有数据但无人 draining（例如
                    // 上一个 drainer 写盘抛错退出、其余来源都在 Claim
                    // 里等，尾部又无新 Piece 可认领）时，由等待者自己
                    // 推进写盘，避免整任务停摆。lock(sync) 可重入，
                    // CommitReady 内部的锁与此处同线程；这条恢复路径
                    // 会短暂持锁写盘，属罕见情况，换取必然进展。
                    Piece headPiece;
                    if(!draining&&window.TryGetValue(f.Length,out headPiece)&&headPiece.data!=null){
                        CommitReady(f);
                        continue;
                    }
                    Monitor.Wait(sync,50);
                }
                return null;
            }
        }
        readonly Stack<byte[]> singles=new Stack<byte[]>();
        readonly Stack<byte[]> freePieces=new Stack<byte[]>();
        void Recycle(byte[] data){
            if(data.Length==Block&&singles.Count<(Turbo?8:2))singles.Push(data);
            if(data.Length==3*Block&&freePieces.Count<(Turbo?40:8))freePieces.Push(data);
        }
        byte[] Fetch(TcpClient c,Piece piece,ref byte[] packetBuffer,Source src){
            bool wide=piece.end>uint.MaxValue;
            var offsets=new long[6];var cursor=new long[3];
            for(int i=0;i<3;i++){
                long a=piece.start+i*Block;if(a>=piece.end)break;
                offsets[i]=cursor[i]=a;offsets[i+3]=Math.Min(a+Block,piece.end);
            }
            Send(c,wide?Extended:Ed,(byte)(wide?0xa3:0x47),w=>{
                w.Write(key);foreach(long off in offsets){if(wide)w.Write(off);else w.Write((uint)off);}
            });
            int size=(int)(piece.end-piece.start);
            byte[] data;lock(sync)data=size==Block&&singles.Count>0?singles.Pop():size==3*Block&&freePieces.Count>0?freePieces.Pop():new byte[size];
            int received=0;
            var until=DateTime.UtcNow.AddSeconds(35);
            while(received<data.Length){
                Packet p=Receive(c,until,packetBuffer);
                if(p.data.Length>=8192&&p.data.Length<=Block+32)packetBuffer=p.data;
                if((p.op&255)==(src.legacy?0x82:0x84))Exchange(src,p.data);
                if(p.op==0x57||p.op==0x48)throw new IOException("来源停止发送");
                if(p.op!=0x46&&p.op!=0x1a2)continue;
                int header=p.op==0x46?24:32;
                if(!Same(p.data)||p.data.Length<=header)throw new InvalidDataException();
                long a=header==24?BitConverter.ToUInt32(p.data,16):BitConverter.ToInt64(p.data,16);
                long b=header==24?BitConverter.ToUInt32(p.data,20):BitConverter.ToInt64(p.data,24);
                int slot=(int)((a-piece.start)/Block);
                if(a<piece.start||a>=piece.end||slot<0||slot>2||a!=cursor[slot]||b>offsets[slot+3]||b!=a+p.data.Length-header)
                    throw new InvalidDataException("节点返回范围错误");
                for(int left=(int)(b-a);left>0;){Check();left-=job.Allow(left);}
                Buffer.BlockCopy(p.data,header,data,(int)(a-piece.start),(int)(b-a));
                received+=(int)(b-a);lock(sync){Piece live;if(window.TryGetValue(piece.start,out live)&&live==piece&&received>piece.credited){job.downloaded+=received-piece.credited;piece.credited=received;}}cursor[slot]=b;until=DateTime.UtcNow.AddSeconds(35);
            }
            return data;
        }
        public void Run(){
            job.total=length;job.actual=null;job.canResume=true;job.chunks=new long[1];job.phases=new string[1];
            if(File.Exists(job.path))throw new IOException("目标文件已存在");
            try{
            using(var f=new FileStream(partial,FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.Read)){
                CheckSpace(job.path,Math.Max(0,length-f.Length));
                Load(f);
                int peers=0;
                string last="";
                if(f.Length<length||hashes==null){
                    int cap=Turbo?20:4;
                    var open=new ConcurrentQueue<Session>();
                    var first=Servers.First().Split(':');
                    var seed=new Session{server=new IPEndPoint(IPAddress.Parse(first[0]),int.Parse(first[1]))};
                    Restore(seed);
                    var kad=Task.Factory.StartNew(()=>Lookup(seed),TaskCreationOptions.LongRunning);
                    bool scanning=true;
                    var discover=Task.Factory.StartNew(()=>{
                        try{
                            Parallel.ForEach(Servers.Distinct(),new ParallelOptions{MaxDegreeOfParallelism=Turbo?6:2},(address,state)=>{
                                lock(pool)if(finished||job.stop||pool.Count>=cap*3){state.Stop();return;}
                                TcpClient hub=null;
                                try{
                                    var pair=address.Split(':');
                                    var session=new Session{server=new IPEndPoint(IPAddress.Parse(pair[0]),int.Parse(pair[1]))};
                                    hub=Connect(session.server);
                                    var entries=Sources(hub,session);
                                    Interlocked.Increment(ref connected);
                                    if(entries.Count>0){session.hub=hub;open.Enqueue(session);hub=null;}
                                    Offer(session,entries.Distinct().Take(cap*2),false);
                                }catch(Exception ex){last=ex.Message;}
                                finally{if(hub!=null)hub.Close();}
                            });
                            kad.Wait();
                            lock(pool){scanning=false;Monitor.PulseAll(pool);}
                            // Reuse logged-in sessions only, at most one query per two minutes.
                            while(!finished&&!job.stop&&!open.IsEmpty){
                                var next=DateTime.UtcNow.AddMinutes(2);
                                lock(pool){
                                    while(!finished&&!job.stop&&DateTime.UtcNow<next)Monitor.Wait(pool,200);
                                    if(finished||job.stop||pool.Count>=(Turbo?100:36))break;
                                    if(active>=cap/2)continue;
                                }
                                Session current;
                                if(!open.TryDequeue(out current))break;
                                try{Offer(current,Sources(current.hub,current,true),false);open.Enqueue(current);}
                                catch(Exception){current.hub.Close();}
                            }
                        }finally{lock(pool){scanning=false;Monitor.PulseAll(pool);}}
                    },TaskCreationOptions.LongRunning);
                    try{
                        Parallel.For(0,cap,new ParallelOptions{MaxDegreeOfParallelism=cap},worker=>{
                            while(!finished&&!job.stop){
                                Source src;
                                lock(pool){
                                    var now=DateTime.UtcNow;
                                    src=pool.Values.Where(x=>!x.busy&&!x.banned&&!bannedIps.ContainsKey(x.endpoint.Address)&&x.attempts<3&&x.after<=now&&(job.bytes>=x.resumeAt))
                                        .OrderByDescending(x=>x.score).ThenBy(x=>x.attempts).FirstOrDefault();
                                    if(src==null){
                                        if(!scanning&&!pool.Values.Any(x=>x.busy||(!x.banned&&!bannedIps.ContainsKey(x.endpoint.Address)&&x.attempts<3&&(job.bytes>=x.resumeAt))))return;
                                        Monitor.Wait(pool,250);continue;
                                    }
                                    src.busy=true;src.resumeAt=0;src.attempts++;
                                }
                                Status("连接来源 · "+Interlocked.Increment(ref peers));
                                bool transient=false;long before=src.useful;
                                var elapsed=System.Diagnostics.Stopwatch.StartNew();
                                try{using(var c=Connect(src.endpoint))TransferFrom(c,f,src);}
                                catch(Exception ex){
                                    transient=ex is SocketException || ex is EndOfStreamException || ex.InnerException is SocketException;
                                    if(!finished&&!job.stop)last=ex.Message;
                                }
                                finally{
                                    lock(pool){
                                        src.busy=false;src.waiting=false;Diagnostics();
                                        src.score=(src.useful-before)/Math.Max(1.0,elapsed.Elapsed.TotalSeconds)/src.attempts-1000000.0*src.badParts;
                                        if(src.useful>before&&src.badParts==0)Remember(src,src.score);
                                        if(src.banned||bannedIps.ContainsKey(src.endpoint.Address))src.attempts=3;
                                        else if(transient && Turbo && src.useful==before && src.attempts==1 && active>0 && src.badParts==0)
                                            src.after=DateTime.UtcNow.AddSeconds(20);
                                        else if(src.useful==before&&src.resumeAt==0)src.attempts=3;
                                        else{
                                            // 不要覆盖坏块惩罚设置的冷却时间。
                                            DateTime retry=DateTime.UtcNow.AddSeconds(3*src.attempts);
                                            if(retry>src.after)src.after=retry;
                                        }
                                        Monitor.PulseAll(pool);
                                    }
                                    // 断开即释放隔离租约（同 IP 无其他活跃
                                    // 连接时），不必等 60 秒租约到期。
                                    ReleaseRetryLease(src.endpoint.Address);
                                }
                            }
                        });
                    }finally{
                        finished=true;discover.Wait();kad.Wait();foreach(var session in open)session.hub.Close();
                    }
                }
                finished=false;Check();
                if(hashes==null&&f.Length>0)throw new IOException("未取得有效分块校验表，已有数据已保留，请稍后重试。");
                if(f.Length!=length)throw new IOException((connected==0?"未能连接电驴服务器":peers==0?"未找到可直连的来源":"下载中断，进度已保留")+"。请稍后重试。"+last);
                // Metadata is only a scheduling hint. Re-read every deferred byte before finishing.
                VerifyDeferred(f);
                if(verifiedThrough!=length||f.Length!=length)throw new IOException("未通过文件校验");
            }
            }finally{
                if(job.stop)RememberPrefix();else job.resumeHint=null;
            }
            Check();
            File.Move(partial,job.path);job.actual=job.path;
            try{File.Delete(hashFile);}catch(IOException){}catch(UnauthorizedAccessException){}
        }
    }
}






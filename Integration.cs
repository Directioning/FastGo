using System;
using System.Net;
using System.Net.Sockets;
using System.IO;
using System.Text;
using System.Threading;
using System.Diagnostics;
using System.Text.RegularExpressions;
using System.Security.Cryptography;
using System.Reflection;
using System.Linq;
using System.Collections.Generic;
using System.Windows.Forms;

class Perf {
 const int M=1048576;
 static byte[] data=new byte[16*M];
 static TcpListener listener;
 static int port;
 static long next;
 static readonly object sync=new object();
 static volatile bool slow,plain,denyRange;static int broken,mirrored;
 static volatile int mirrorMode;
 static string digest;
 static string Hash(Stream stream){
  using(var sha=SHA256.Create())return Convert.ToBase64String(sha.ComputeHash(stream));
 }
 static void Until(long target){
  long remaining=target-Stopwatch.GetTimestamp();
  if(remaining>0)Thread.Sleep((int)Math.Ceiling(remaining*1000.0/Stopwatch.Frequency));
 }
 static void Serve(TcpClient client){
  using(client){
   var stream=client.GetStream();
   var reader=new StreamReader(stream,Encoding.ASCII);
   string line;
   int first=0,last=data.Length-1,mode=0;
   while(!string.IsNullOrEmpty(line=reader.ReadLine())){
    if(line.StartsWith("GET /mirror")){mode=mirrorMode;Interlocked.Increment(ref mirrored);}var range=Regex.Match(line,@"^Range: bytes=(\d+)-(\d+)",RegexOptions.IgnoreCase);
    if(range.Success){first=int.Parse(range.Groups[1].Value);last=int.Parse(range.Groups[2].Value);}
   }
   bool normal=plain;if(normal){first=0;last=data.Length-1;}
   int rate=slow&&first==0&&last>0?1:8;
   Thread.Sleep(20);
   byte[] head=Encoding.ASCII.GetBytes("HTTP/1.1 206 Partial Content\r\nContent-Range: bytes "+first+"-"+last+"/"+data.Length+"\r\nContent-Length: "+(last-first+1)+"\r\nETag: \"v1\"\r\nConnection: close\r\n\r\n");
   if(mirrorMode==2){
    string date=mode==2?"Tue, 02 Jan 2024 00:00:00 GMT":"Mon, 01 Jan 2024 00:00:00 GMT";
    head=Encoding.ASCII.GetBytes(Encoding.ASCII.GetString(head).Replace("ETag: \"v1\"","Last-Modified: "+date));
   }else if(mode==1)head=Encoding.ASCII.GetBytes(Encoding.ASCII.GetString(head).Replace("v1","v2"));
   else if(mode==3)head=Encoding.ASCII.GetBytes(Encoding.ASCII.GetString(head).Replace("ETag: \"v1\"\r\n",""));
   if(denyRange){
    if(last>0){var denied=Encoding.ASCII.GetBytes("HTTP/1.1 403 Forbidden\r\nContent-Length: 0\r\nConnection: close\r\n\r\n");stream.Write(denied,0,denied.Length);return;}
    head=Encoding.ASCII.GetBytes(Encoding.ASCII.GetString(head).Replace("v1","v2"));
   }
   if(normal)head=Encoding.ASCII.GetBytes("HTTP/1.1 200 OK\r\nContent-Length: "+data.Length+"\r\nConnection: close\r\n\r\n");
   stream.Write(head,0,head.Length);
   if(last>0&&Interlocked.CompareExchange(ref broken,0,1)==1)return;
   long start=Stopwatch.GetTimestamp();
   for(int offset=first;offset<=last;){
    int size=Math.Min(65536,last-offset+1);
    Until(start+Stopwatch.Frequency*(offset-first+size)/(rate*M));
    long slot;
    lock(sync){
     slot=Math.Max(Stopwatch.GetTimestamp(),next);
     next=slot+Stopwatch.Frequency*size/(32*M);
    }
    Until(slot);
    if(mode!=0&&offset==first){stream.WriteByte((byte)(data[offset]^1));stream.Write(data,offset+1,size-1);}
    else stream.Write(data,offset,size);offset+=size;
   }
  }
 }
 static void Listen(){
  try{while(true){
   var c=listener.AcceptTcpClient();
   new Thread(()=>{try{Serve(c);}catch(IOException){}}){IsBackground=true}.Start();
  }}catch(SocketException){}catch(ObjectDisposedException){}
 }
 static double Trial(int threads,bool skew){
  slow=skew;next=0;
  string p=Path.Combine(Environment.CurrentDirectory,Guid.NewGuid().ToString("N")+".test");
  var j=new Job{url="http://127.0.0.1:"+port+"/sample",path=p,proxy="",threads=threads,quality="文件"};
  var sw=Stopwatch.StartNew();j.FileDownload();sw.Stop();
  using(var file=File.OpenRead(p))if(Hash(file)!=digest)throw new Exception("file mismatch");
  File.Delete(p);
  return sw.Elapsed.TotalSeconds;
 }
 sealed class GuardFile:FileStream{
  public GuardFile(string path):base(path,FileMode.Open,FileAccess.ReadWrite,FileShare.Read){}
  public override void SetLength(long n){throw new Exception("File resized before capacity check");}
 }
 static Job CrashJob(int endpoint){
  return new Job{url="http://127.0.0.1:"+endpoint+"/test",path=Path.GetFullPath("crash.bin"),id="crash-test",threads=1,quality="文件",proxy=""};
 }
 static void CrashRecovery(){
  var j=CrashJob(port);
  var start=new ProcessStartInfo(Assembly.GetExecutingAssembly().Location,"checkpoint-child "+port){UseShellExecute=false,CreateNoWindow=true};
  using(var child=Process.Start(start)){
   if(!child.WaitForExit(30000)){child.Kill();child.WaitForExit();throw new Exception("checkpoint timeout");}
   if(child.ExitCode!=71)throw new Exception("checkpoint child failed "+child.ExitCode);
  }
  j.FileDownload();
  using(var input=File.OpenRead(j.path))if(Hash(input)!=digest||j.downloaded<=0||j.downloaded>=data.Length)throw new Exception("crash recovery");
  File.Delete(j.path);Console.WriteLine("PASS abrupt process exit; reused bytes "+(data.Length-j.downloaded));
 }
 static void PauseBlocked(string mode){
  var server=new TcpListener(IPAddress.Loopback,0);server.Start();
  var ready=new ManualResetEventSlim();var release=new ManualResetEventSlim();
  bool ftp=mode=="ftp";
  var j=new Job{path=Path.GetFullPath(Guid.NewGuid()+".bin"),quality=ftp?"FTP":"文件",threads=1,proxy="",
   url=(ftp?"ftp":"http")+"://127.0.0.1:"+((IPEndPoint)server.LocalEndpoint).Port+"/file",
   account=new NetworkCredential("anonymous","test")};
  var mock=System.Threading.Tasks.Task.Run(()=>{
   try{using(var c=server.AcceptTcpClient()){
    var stream=c.GetStream();var reader=new StreamReader(stream,Encoding.ASCII);
    var writer=new StreamWriter(stream,Encoding.ASCII){NewLine="\r\n",AutoFlush=true};
    if(ftp){
     var data=new TcpListener(IPAddress.Loopback,0);data.Start();
     try{
      int p=((IPEndPoint)data.LocalEndpoint).Port;
      writer.WriteLine("220 ready");
      string line;
      while((line=reader.ReadLine())!=null){
       switch(line.Split(' ')[0]){
        case "USER":writer.WriteLine("331 password");break;
        case "PASS":writer.WriteLine("230 ok");break;
        case "PWD":writer.WriteLine("257 \"/\"");break;
        case "PASV":writer.WriteLine("227 Passive (127,0,0,1,"+p/256+","+p%256+")");break;
        case "RETR":
         writer.WriteLine("150 Data (1024 bytes)");
         using(var conn=data.AcceptTcpClient()){conn.GetStream().WriteByte(1);ready.Set();release.Wait(10000);}
         writer.WriteLine("226 done");return;
        default:writer.WriteLine("200 ok");break;
       }
      }
     }finally{data.Stop();}
    }else{
     while(!string.IsNullOrEmpty(reader.ReadLine())){}
     if(mode=="body")writer.Write("HTTP/1.1 200 OK\r\nContent-Length: 1024\r\nConnection: close\r\n\r\nx");
     ready.Set();release.Wait(10000);
    }
   }}catch(IOException){}catch(SocketException){}catch(ObjectDisposedException){}
  });
  var work=System.Threading.Tasks.Task.Run(()=>j.Run());
  try{
   if(!ready.Wait(5000))throw new Exception("mock not ready "+mode+" "+j.detail);
   Thread.Sleep(200);
   var sw=Stopwatch.StartNew();j.stop=true;
   if(!work.Wait(2000)||j.state!="暂停"||File.Exists(j.path))throw new Exception("blocked pause "+mode+" "+j.state+" "+j.detail);
   Console.WriteLine("PASS blocked "+mode+" pause "+sw.ElapsedMilliseconds+" ms");
  }finally{release.Set();server.Stop();mock.Wait(2000);}
 }
 static void Network(bool control){
  ServicePointManager.DefaultConnectionLimit=256;
  new Random(7).NextBytes(data);
  using(var ms=new MemoryStream(data))digest=Hash(ms);
  listener=new TcpListener(IPAddress.Loopback,0);
  listener.Start();port=((IPEndPoint)listener.LocalEndpoint).Port;
  new Thread(Listen){IsBackground=true}.Start();
  try{
   foreach(string mode in new[]{"headers","body","ftp"})PauseBlocked(mode);
   Trial(4,false);
   CrashRecovery();
   string p=Path.Combine(Environment.CurrentDirectory,"restart.bin");
   var j=new Job{url="http://127.0.0.1:"+port+"/test",path=p,threads=4,quality="文件",proxy=""};
   var task=System.Threading.Tasks.Task.Run(()=>j.FileDownload());
   if(!SpinWait.SpinUntil(()=>j.bytes>2*M,6000))throw new Exception("resume timeout");
   if(j.httpPeakConnections<1||j.httpPeakConnections>4||j.httpMode!="自适应分段")throw new Exception("HTTP diagnostics");
   j.stop=true;task.Wait();long got=j.bytes;
   if(!File.Exists(Path.Combine(j.Temp,"v2.map"))||got>=data.Length)throw new Exception("checkpoint");
   j=new Job{url=j.url,path=p,threads=16,quality="文件",proxy="",id=j.id};
   // A temporary loss of Range support must not discard the original checkpoint.
   string checkpoint=Path.Combine(j.Temp,"v2.map"),partial=Path.Combine(j.Temp,"fastgo.part");
   byte[] before=File.ReadAllBytes(checkpoint);
   string original;using(var file=File.OpenRead(partial))original=Hash(file);
   // Move a valid gap forward while preserving its ordering and all lengths.
   denyRange=true;
   try{
    var denied=new Job{url=j.url,path=p,threads=4,quality="文件",proxy="",id=j.id};
    try{denied.FileDownload();throw new Exception("expected 403");}
    catch(Exception ex){var web=ex.GetBaseException() as WebException;if(web==null||((HttpWebResponse)web.Response).StatusCode!=HttpStatusCode.Forbidden)throw;}
    if(!before.SequenceEqual(File.ReadAllBytes(checkpoint)))throw new Exception("403 replaced checkpoint");
    using(var file=File.OpenRead(partial))if(Hash(file)!=original)throw new Exception("403 replaced partial");
    Console.WriteLine("PASS changed ETag and 403 preserve old progress");
   }finally{denyRange=false;}
   int gap;string format;
   using(var reader=new BinaryReader(new MemoryStream(before))){
    format=reader.ReadString();reader.ReadString();reader.ReadInt64();
    if(reader.ReadInt32()<1)throw new Exception("no gap");
    gap=(int)reader.BaseStream.Position;
   }
   foreach(string variant in new[]{"shifted","truncated","legacy","fg3","content","staged","badstage","space"}){
    var copy=new Job{url=j.url,path=p+"."+variant,threads=4,quality="文件",proxy=""};
    Directory.CreateDirectory(copy.Temp);
    File.Copy(partial,Path.Combine(copy.Temp,"fastgo.part"));
    byte[] map=(byte[])before.Clone();
    if(variant=="shifted"){
     long start=BitConverter.ToInt64(map,gap);
     if(start+4096>=BitConverter.ToInt64(map,gap+8))throw new Exception("small gap");
     BitConverter.GetBytes(start+4096).CopyTo(map,gap);
    }else if(variant=="truncated")Array.Resize(ref map,map.Length-1);
    else if(variant=="legacy"||variant=="fg3"){
     if(format!="FG4")throw new Exception("Missing data digest");
     Array.Resize(ref map,map.Length-64);
     map[3]=(byte)(variant=="legacy"?'2':'3');
     if(variant=="fg3")using(var h=SHA256.Create())map=map.Concat(h.ComputeHash(map)).ToArray();
    }else if(variant=="content"){
     using(var f=File.Open(Path.Combine(copy.Temp,"fastgo.part"),FileMode.Open,FileAccess.ReadWrite)){
      int b=f.ReadByte();f.Position=0;f.WriteByte((byte)(b^1));
     }
    }
    string filename=Path.Combine(copy.Temp,"v2.map");
    File.WriteAllBytes(variant=="staged"?filename+".new":filename,map);
    if(variant=="badstage")File.WriteAllBytes(filename+".new",new byte[]{1,2,3});
    if(variant=="space"){
     var plan=typeof(Job).GetNestedType("DirectPlan",BindingFlags.NonPublic);
     copy.total=long.MaxValue;
     using(var guard=new GuardFile(Path.Combine(copy.Temp,"fastgo.part"))){
      try{Activator.CreateInstance(plan,new object[]{copy,"changed",guard});throw new Exception("space guard failed");}
      catch(TargetInvocationException e){if(!(e.InnerException is InvalidOperationException)||!File.ReadAllBytes(filename).SequenceEqual(before))throw;}
     }
     copy.total=0;
    }
    copy.FileDownload();
    using(var file=File.OpenRead(copy.path))if(Hash(file)!=digest)throw new Exception("wrong completed file: "+variant);
    if(copy.downloaded!=(variant=="shifted"||variant=="truncated"||variant=="content"?data.Length:data.Length-got))throw new Exception("wrong recovery: "+variant);
    File.Delete(copy.path);Console.WriteLine("OK checkpoint "+variant+" downloaded "+copy.downloaded);
   }
   plain=true;
   try{
    var fallback=System.Threading.Tasks.Task.Run(()=>j.FileDownload());
    if(!SpinWait.SpinUntil(()=>j.bytes>0||fallback.IsCompleted,6000))throw new Exception("fallback timeout");
    j.stop=true;fallback.Wait();
    if(j.httpPeakConnections!=1||!j.HttpStatus().Contains("整文件"))throw new Exception("single response diagnostics");
   }finally{plain=false;}
   if(File.Exists(p)||!File.Exists(checkpoint)||!before.SequenceEqual(File.ReadAllBytes(checkpoint)))throw new Exception("fallback lost checkpoint");
   using(var file=File.OpenRead(partial))if(Hash(file)!=original)throw new Exception("fallback damaged partial");
   Console.WriteLine("OK interrupted non-Range fallback kept checkpoint and bytes");
   j=new Job{url=j.url,path=p,threads=16,quality="文件",proxy="",id=j.id};
   Job.Turbo=true;j.FileDownload();
   using(var file=File.OpenRead(p))if(Hash(file)!=digest||got+j.downloaded!=data.Length)throw new Exception("resume data");
   Console.WriteLine("OK resume across profiles {0}+{1}",got,j.downloaded);File.Delete(p);
   var repeat=new Job{url=j.url,path=p,threads=4,quality="文件",proxy=""};
   var again=System.Threading.Tasks.Task.Run(()=>repeat.FileDownload());
   if(!SpinWait.SpinUntil(()=>repeat.bytes>M,6000))throw new Exception("second checkpoint");
   repeat.stop=true;again.Wait();
   if(!File.Exists(Path.Combine(repeat.Temp,"v2.map")))throw new Exception("missing second map");
   plain=true;
   try{new Job{url=j.url,path=p,threads=4,quality="文件",proxy="",id=repeat.id}.FileDownload();}
   finally{plain=false;}
   using(var file=File.OpenRead(p))if(Hash(file)!=digest||Directory.Exists(repeat.Temp))throw new Exception("fallback commit");
   File.Delete(p);Console.WriteLine("OK complete fallback cleaned old checkpoint");
   broken=1;Trial(8,false);Console.WriteLine("OK interrupted response retry");
   plain=true;Trial(4,false);plain=false;Console.WriteLine("OK no Range");

   j=new Job{url=j.url,path=p,threads=4,quality="文件",proxy="",mirrors=new[]{j.url.Replace("/test","/mirror")},expected=BitConverter.ToString(Convert.FromBase64String(digest)).Replace("-","")};
   j.FileDownload();if(mirrored==0||!File.Exists(p))throw new Exception("mirror");File.Delete(p);
   for(mirrorMode=1;mirrorMode<=3;mirrorMode++){
    mirrored=0;
    try{
     j.FileDownload();
     if(mirrorMode==3)throw new Exception("Unmarked corrupt mirror accepted");
     using(var file=File.OpenRead(p))if(Hash(file)!=digest)throw new Exception("Mirror fallback mismatch");
     File.Delete(p);
    }catch(InvalidOperationException ex){
     if(mirrorMode!=3||!ex.Message.Contains("镜像")||File.Exists(p))throw;
    }
    if(mirrored==0)throw new Exception("Mirror scenario not exercised");
   }
   mirrorMode=0;
   Console.WriteLine("PASS mirror ETag and Last-Modified fallback, unmarked corrupt mirror rejected");
   j.expected=new string('0',64);
   Directory.CreateDirectory(j.Temp);
   File.WriteAllText(Path.Combine(j.Temp,"v2.map.new"),"interrupted");
   try{j.FileDownload();throw new Exception("Bad hash accepted");}catch(InvalidOperationException ex){if(!ex.Message.Contains("SHA-256")||File.Exists(p))throw;}
   if(File.Exists(Path.Combine(j.Temp,"v2.map.new")))throw new Exception("stale recovery after checksum failure");
   Console.WriteLine("OK mirrors and invalid hash rejection");
   Job.GlobalKB=4096;double limited=Trial(4,false);Job.GlobalKB=0;
   if(limited<3.7)throw new Exception("limit");Console.WriteLine("OK throttle {0:F2}",limited);
   foreach(int n in control?new[]{1,4,8,16,-8}:new[]{4,16,-4,-16}){
    Job.Turbo=Math.Abs(n)==16;var times=Enumerable.Range(0,3).Select(i=>Trial(Math.Abs(n),n<0)).OrderBy(t=>t).ToArray();
    Console.WriteLine("parallel={0},slow={1},s=[{2}],MiB/s={3:F2}",Math.Abs(n),n<0,string.Join(",",times.Select(t=>t.ToString("F3"))),16/times[1]);
   }
  }finally{listener.Stop();}
 }
 const BindingFlags Hidden=BindingFlags.Instance|BindingFlags.NonPublic;
 static void UI(){
  var flags=BindingFlags.Static|BindingFlags.NonPublic;
  var rent=typeof(Job).GetMethod("RentTransferBuffer",flags);
  var release=typeof(Job).GetMethod("ReturnTransferBuffer",flags);
  foreach(bool fast in new[]{false,true}){
   byte[] first=(byte[])rent.Invoke(null,new object[]{fast});
   first[0]=first[first.Length-1]=57;
   release.Invoke(null,new object[]{first});
   byte[] again=(byte[])rent.Invoke(null,new object[]{fast});
   if(first!=again||again.Any(b=>b!=0)||again.Length!=(fast?131072:65536))throw new Exception("transfer buffer isolation");
   release.Invoke(null,new object[]{again});
  }
  Console.WriteLine("PASS cleared transfer buffers in both modes");
  Application.EnableVisualStyles();
  var type=typeof(Job).Assembly.GetType("App");
  var diagnostic=Path.Combine(Environment.CurrentDirectory,"test-exit");
  var record=type.GetMethod("RecordExitFailure",BindingFlags.NonPublic|BindingFlags.Static);
  var consume=type.GetMethod("ClearExitWarning",BindingFlags.NonPublic|BindingFlags.Static);
  record.Invoke(null,new object[]{diagnostic,new IOException("private-url")});
  string entry=File.ReadAllText(Path.Combine(diagnostic,"exit.log"));
  if(!entry.Contains("IOException")||entry.Contains("private-url")||
     !(bool)consume.Invoke(null,new object[]{diagnostic})||(bool)consume.Invoke(null,new object[]{diagnostic}))
   throw new Exception("Exit warning privacy or replay");
  Console.WriteLine("PASS settings exit diagnostic and one-shot warning");
  if(!File.Exists("preferences.json")&&!File.Exists("preferences.json.bak")){
   File.WriteAllText("preferences.json","{");
   File.WriteAllText("preferences.json.bak","{\"Parallel\":3}");
  }
  using(var app=(Form)Activator.CreateInstance(type,true)){
   object opts=type.GetField("opts",Hidden).GetValue(app);
   if((int)opts.GetType().GetField("Parallel").GetValue(opts)!=3)throw new Exception("preference recovery");
   Console.WriteLine("PASS settings backup recovery");
   type.GetField("watching",Hidden).SetValue(app,false);
   app.ShowInTaskbar=false;app.StartPosition=FormStartPosition.Manual;
   app.Location=new System.Drawing.Point(-12000,-12000);app.Show();
   var jobs=(List<Job>)type.GetField("jobs",Hidden).GetValue(app);
   var tick=type.GetMethod("Tick",Hidden);
   var shorten=type.GetMethod("ShortFileName",BindingFlags.Static|BindingFlags.NonPublic);
   foreach(string ext in new[]{".mp4",".m3u8",".torrent",".safetensors"}){
    string name=(string)shorten.Invoke(null,new object[]{new string('a',160)+ext});
    if(name.Length>115||!name.EndsWith(ext))throw new Exception("filename extension");
   }
   var locations=type.GetMethod("ReadLocations",Hidden);
   File.WriteAllText("bad-locations.json","{");
   File.WriteAllText("bad-locations.json.bak","{\"id\":\"kept\"}");
   if(((Dictionary<string,string>)locations.Invoke(app,new object[]{"bad-locations.json"}))["id"]!="kept")throw new Exception("location restore");
   Console.WriteLine("PASS legacy locations and long names");
   var load=type.GetMethod("LoadQueue",Hidden);
   var field=type.GetField("db",Hidden);object db=field.GetValue(app);
   try{
    foreach(string mode in new[]{"primary","backup","staged","invalid"}){
     string file=Path.GetFullPath("case-"+mode+".json");
     field.SetValue(app,file);
     string valid="[{\"url\":\"https://example.invalid/file\",\"path\":\"test.bin\",\"state\":\"定时\"}]";
     File.WriteAllText(file,mode=="primary"?"[]":"[{");
     File.WriteAllText(file+".bak",mode=="invalid"?"[null]":valid);
     File.WriteAllText(file+".new",mode=="staged"?valid:"[");
     try{
      var result=(List<Job>)load.Invoke(app,null);
      if(mode=="invalid"||(mode=="primary"?result.Count!=0:result.Count!=1||result[0].state!="暂停"))throw new Exception("queue "+mode);
     }catch(TargetInvocationException e){
      if(mode!="invalid"||!(e.InnerException is InvalidDataException)||File.ReadAllText(file)!="[{")throw;
     }
     if(mode=="invalid"){
      var restored=(List<Job>)type.GetMethod("StartupQueue",Hidden).Invoke(app,null);
      string archive=Directory.GetDirectories(Environment.CurrentDirectory,Path.GetFileName(file)+".damaged-*").Single();
      if(restored.Count!=0||File.ReadAllText(file)!="[]"||Directory.GetFiles(archive).Length!=3||File.ReadAllText(Path.Combine(archive,Path.GetFileName(file)))!="[{")throw new Exception("queue quarantine");
     }
     Console.WriteLine("PASS queue "+mode);
    }
   }finally{field.SetValue(app,db);}
   Directory.CreateDirectory("inbox");
   for(int i=0;i<4;i++)File.WriteAllText(Path.Combine("inbox",Guid.NewGuid().ToString("N")+".msg"),"{}");
   var pending=Directory.GetFiles("inbox","*.msg");
   for(int i=0;i<3;i++)File.SetLastWriteTimeUtc(pending[i],DateTime.UtcNow.AddMinutes(-2));
   type.GetMethod("Inbox",Hidden).Invoke(app,null);
   if(!File.Exists(Path.ChangeExtension(pending[3],".no")))throw new Exception("New message starved");
   Console.WriteLine("PASS expired inbox messages cannot block fresh work");
   var row=type.GetMethod("Row",Hidden);
   foreach(int size in new[]{10,100,1000,10000}){
    while(jobs.Count<size){
     var j=new Job{url="http://127.0.0.1/test",path=Path.Combine(Environment.CurrentDirectory,jobs.Count+".zip"),state="完成",quality="文件",info="100%",bytes=16*M,total=16*M};
     jobs.Add(j);row.Invoke(app,new object[]{j});
    }
    tick.Invoke(app,null);tick.Invoke(app,null);
    var sample=new List<double>();
    for(int i=0;i<21;i++){
     var sw=Stopwatch.StartNew();tick.Invoke(app,null);sw.Stop();sample.Add(sw.Elapsed.TotalMilliseconds);
    }
    if(size==10000){
     var save=type.GetMethod("Save",Hidden);var flush=type.GetMethod("FlushQueue",Hidden);
     var serializer=new System.Web.Script.Serialization.JavaScriptSerializer{MaxJsonLength=67108864};
     Action validate=()=>{
      flush.Invoke(app,null);
      if(File.ReadAllText("queue.json")!=serializer.Serialize(jobs))throw new Exception("Saved queue mismatch");
     };
     save.Invoke(app,null);validate();
     var ui=new List<double>();var disk=new List<double>();var idle=new List<double>();
     for(int n=0;n<21;n++){
      jobs[n].priority=1;
      var t=Stopwatch.StartNew();save.Invoke(app,null);ui.Add(t.Elapsed.TotalMilliseconds);
      flush.Invoke(app,null);disk.Add(t.Elapsed.TotalMilliseconds);
      var stamp=File.GetLastWriteTimeUtc("queue.json");
      t.Restart();save.Invoke(app,null);flush.Invoke(app,null);idle.Add(t.Elapsed.TotalMilliseconds);
      if(stamp!=File.GetLastWriteTimeUtc("queue.json"))throw new Exception("Identical queue rewritten");
     }
     ui.Sort();disk.Sort();idle.Sort();
     Console.WriteLine("save UI median/P95={0:F2}/{1:F2} ms, disk={2:F2}/{3:F2}, unchanged={4:F2}/{5:F2}",ui[10],ui[19],disk[10],disk[19],idle[10],idle[19]);
     jobs[3].mirrors=new[]{"https://example.org/a"};save.Invoke(app,null);
     jobs[3].mirrors[0]="https://example.org/b";
     for(int n=0;n<30;n++){jobs[n].priority=n%2;save.Invoke(app,null);}
     jobs.RemoveAt(8888);jobs.Reverse();save.Invoke(app,null);validate();
     Console.WriteLine("PASS coalescing, ordering, removal, mirrors and exact JSON");
    }
    sample.Sort();Console.WriteLine("history={0},median_tick_ms={1:F2},p95_ms={2:F2}",size,sample[10],sample[19]);
   }
  }
 }
 static void CheckTlsStartup(){
  typeof(Job).Assembly.EntryPoint.DeclaringType.GetMethod("ConfigureNetwork",BindingFlags.Static|BindingFlags.NonPublic).Invoke(null,null);
  var protocols=ServicePointManager.SecurityProtocol;
  if((protocols&SecurityProtocolType.Tls12)==0||ServicePointManager.ServerCertificateValidationCallback!=null)
   throw new Exception("Expected TLS 1.2 and standard certificate validation");
  // Use a throwaway, untrusted localhost certificate. Never add it to a trust store.
  using(var key=RSA.Create()){
   key.KeySize=2048;
   var request=new System.Security.Cryptography.X509Certificates.CertificateRequest(
    "CN=localhost",key,HashAlgorithmName.SHA256,RSASignaturePadding.Pkcs1);
   using(var generated=request.CreateSelfSigned(DateTimeOffset.UtcNow.AddMinutes(-5),DateTimeOffset.UtcNow.AddHours(1)))
   // Schannel needs an imported private key for server credentials on Framework.
   using(var cert=new System.Security.Cryptography.X509Certificates.X509Certificate2(
    generated.Export(System.Security.Cryptography.X509Certificates.X509ContentType.Pfx))){
    var peer=new TcpListener(IPAddress.Loopback,0);
    peer.Start();
    try{
     int endpoint=((IPEndPoint)peer.LocalEndpoint).Port;
     var server=System.Threading.Tasks.Task.Run(()=>{
      using(var client=peer.AcceptTcpClient())
      using(var stream=new System.Net.Security.SslStream(client.GetStream())){
       client.ReceiveTimeout=client.SendTimeout=5000;
       try{
        stream.AuthenticateAsServer(cert,false,System.Security.Authentication.SslProtocols.Tls12,false);
        // A client that trusts this certificate could now send HTTP data.
        if(stream.ReadByte()>=0)throw new Exception("Untrusted HTTPS request sent");
       }catch(System.Security.Authentication.AuthenticationException){}catch(IOException){}finally{peer.Stop();}
      }
     });
     var j=new Job{quality="文件",threads=1,proxy="",url="https://127.0.0.1:"+endpoint+"/invalid.bin",path=Path.GetFullPath("invalid-cert.bin")};
     try{j.FileDownload();throw new Exception("Accepted untrusted certificate");}
     catch(WebException e){
      if(e.Status!=WebExceptionStatus.TrustFailure)throw;
      if(!server.Wait(6000)||j.bytes!=0||File.Exists(j.path)||Directory.GetFiles(j.Temp).Length!=0)
       throw new Exception("Unexpected data after certificate rejection");
      Console.WriteLine("PASS "+protocols+" rejected invalid certificate: "+e.Status);
     }
    }finally{peer.Stop();}
   }
  }
 }
 static void PublicHttps(){
  const string direct="https://raw.githubusercontent.com/Directioning/FastGo/refs/tags/v2.4.0/FastGo.ico";
  const string redirect="https://github.com/Directioning/FastGo/raw/refs/tags/v2.4.0/FastGo.ico";
  var check=(HttpWebRequest)WebRequest.Create(redirect);
  check.AllowAutoRedirect=false;check.Timeout=15000;
  using(var reply=(HttpWebResponse)check.GetResponse()){
   if((int)reply.StatusCode/100!=3||reply.Headers["Location"]!=direct)throw new Exception("Expected HTTPS redirect");
  }
  foreach(string url in new[]{direct,redirect}){
   string name=url==direct?"direct.ico":"redirect.ico";
   var j=new Job{quality="文件",threads=4,proxy="",url=url,path=Path.GetFullPath(name)};
   j.Run();
   if(j.state!="完成"||new FileInfo(j.path).Length!=138438)throw new Exception(name+" "+j.detail);
   using(var sha=SHA256.Create()){
    var digest=BitConverter.ToString(sha.ComputeHash(File.ReadAllBytes(j.path))).Replace("-","");
    if(digest!="521D527153646F8D052CFEBF23C4FCE7AC146A6D587754F50014C8B17D3D75ED")throw new Exception("Bad HTTPS content");
    Console.WriteLine("PASS "+name+" 138438 bytes SHA256 "+digest);
   }
  }
 }
 [STAThread]static int Main(string[] args){
  if(args[0]=="network"||args[0]=="https"){
   try{CheckTlsStartup();if(args[0]=="https"){PublicHttps();return 0;}}
   catch(Exception e){Console.WriteLine(e.GetBaseException().Message);return 1;}
  }
  if(args[0]=="pause"){
   ServicePointManager.DefaultConnectionLimit=64;
   try{foreach(string mode in new[]{"headers","body","ftp"})PauseBlocked(mode);return 0;}
   catch(Exception e){Console.WriteLine(e);return 1;}
  }
  if(args[0]=="checkpoint-child"){
   var j=CrashJob(int.Parse(args[1]));Job.GlobalKB=1024;
   var task=System.Threading.Tasks.Task.Run(()=>j.FileDownload());
   while(!task.IsCompleted){
    if(File.Exists(Path.Combine(j.Temp,"v2.map")))Environment.Exit(71);
    Thread.Sleep(10);
   }
   return 72;
  }
  try{if(args[0]=="ui")UI();else Network(args[0]=="base");return 0;}
  catch(Exception ex){Console.WriteLine(ex);return 1;}
 }
}






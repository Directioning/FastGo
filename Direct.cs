using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

public partial class Job {
 public int priority;
 public string btFiles;
 public static volatile bool Turbo;
 public static volatile int GlobalKB,ReservedKB;
 [ScriptIgnore] public bool UsesEngine{get{return quality=="BT"||quality=="SFTP"||(!External&&quality!="文件");}}
 [ScriptIgnore] public volatile long[] gaps;
 [ScriptIgnore] public volatile int runLimit;
 [ScriptIgnore] public volatile int liveThreads;
 [ScriptIgnore] public volatile string peerStats="";
 [ScriptIgnore] public volatile bool liveBt;
 public int LimitKB(){return runLimit<=0?kbLimit:kbLimit<=0?runLimit:Math.Min(runLimit,kbLimit);}
 public static void CheckSpace(string where,long need){
  if(need<=0)return;
  string root=Path.GetPathRoot(Path.GetFullPath(where));
  if(root==null||root.StartsWith(@"\\"))return;
  var drive=new DriveInfo(root);
  if(drive.IsReady&&drive.AvailableFreeSpace<need)
    throw new InvalidOperationException("磁盘空间不足，还需 "+DisplaySize(need)+"，可用 "+DisplaySize(drive.AvailableFreeSpace));
 }
 static readonly object bandwidth=new object();
 static long intervalStart,consumed;
 internal static volatile int ManagedCount;
 long fairWindow,fairUsed;
 int GlobalAllowance(int wanted,ref Grant ticket,ref int delay){
  int limit=GlobalKB;if(limit>0)limit=Math.Max(1,limit-ReservedKB);
  if(limit<=0)return wanted;
  lock(bandwidth){
   long now=Stopwatch.GetTimestamp();
   if(intervalStart==0||now-intervalStart>=Stopwatch.Frequency/10){intervalStart=NextWindow(intervalStart,now);consumed=0;}
   int n=(int)Math.Min(wanted,limit*1024L/10-consumed);
   if(n<=0){delay=WaitMs(intervalStart,now);return 0;}
   if(fairWindow!=intervalStart){fairWindow=intervalStart;fairUsed=0;}
   // Share by task, not by connection. Lend spare capacity late in a window.
   int count=ManagedCount;
   if(count>1&&now-intervalStart<Stopwatch.Frequency*8/100){
    long left=limit*1024L/10/count-fairUsed;
    if(left<=0){delay=Math.Max(1,WaitMs(intervalStart,now)-20);return 0;}
    n=(int)Math.Min(n,left);
   }
   ticket.Global=intervalStart;consumed+=n;fairUsed+=n;return n;
  }
 }
 // Only track unfilled intervals. Splits and writes use the same lock.
 sealed class SpanPart {
  public long At,End;
  public bool Busy;
  public SpanPart(long a,long end){At=a;End=end;}
 }
 sealed class DirectPlan {
  readonly Job j;
  readonly string validator,map;
  readonly FileStream output;
  readonly List<SpanPart> todo=new List<SpanPart>();
  readonly object gate=new object();
  readonly Stopwatch elapsed=Stopwatch.StartNew();
  long lastSave,lastSample,thenBytes;
  int capacity,active,ceiling;
  double previous;
  readonly long fastStream;
  int slowWindows;
  bool aborted,hold;
  const long MiB=1048576;
  public DirectPlan(Job job,string tag,FileStream file){
   fastStream=112*MiB;
   Uri uri;System.Net.IPAddress addr;
   if(Uri.TryCreate(job.url,UriKind.Absolute,out uri)&&System.Net.IPAddress.TryParse(uri.DnsSafeHost,out addr)){
    byte[] ip=addr.GetAddressBytes();
    if(ip.Length==4&&(ip[0]==10||(ip[0]==172&&ip[1]>=16&&ip[1]<=31)||(ip[0]==192&&ip[1]==168)))fastStream=60*MiB;
   }
   j=job;validator=tag;map=Path.Combine(j.Temp,"v2.map");output=file;
   capacity=Math.Max(1,Math.Min(Math.Min(j.threads,64),(int)Math.Min(64,1+(j.total-1)/(2*MiB))));
   // Measure one stream first, except when explicit mirrors are requested.
   ceiling=j.mirrors!=null&&j.mirrors.Length>0?Math.Min(capacity,8):1;
   if(!Restore()){
    if(File.Exists(map))File.Delete(map);
    output.SetLength(0);CheckSpace(j.path,j.total);
    output.SetLength(j.total);
    for(int i=0;i<ceiling;i++)todo.Add(new SpanPart(j.total/ceiling*i,i==ceiling-1?j.total:j.total/ceiling*(i+1)));
   }
   j.bytes=j.total-todo.Sum(x=>x.End-x.At);
   j.chunks=new long[capacity];j.phases=Enumerable.Repeat("待命",capacity).ToArray();
   thenBytes=j.bytes;PublishGaps();
  }
  bool Restore(){
   if(!j.canResume||output.Length!=j.total||!File.Exists(map))return false;
   try{
    using(var r=new BinaryReader(File.OpenRead(map))){
     if(r.ReadString()!="FG2"||r.ReadString()!=validator+"|"+j.expected||r.ReadInt64()!=j.total)return false;
     int count=r.ReadInt32();if(count<0||count>4096)return false;
     var spans=new List<SpanPart>();long end=0;
     for(int i=0;i<count;i++){
      long a=r.ReadInt64(),b=r.ReadInt64();if(a<end||a>=b||b>j.total)return false;
      spans.Add(new SpanPart(a,b));end=b;
     }
     if(r.BaseStream.Position!=r.BaseStream.Length)return false;
     todo.AddRange(spans);return true;
    }
   }catch(IOException){return false;}
  }
  long drawAt;
  void PublishGaps(){
   int size=0;
   foreach(var part in todo)if(part.At<part.End)size+=2;
   var gaps=new long[size];int i=0;
   foreach(var part in todo)if(part.At<part.End){gaps[i++]=part.At;gaps[i++]=part.End;}
   j.gaps=gaps;
   drawAt=elapsed.ElapsedMilliseconds;
  }
  [System.Runtime.InteropServices.DllImport("kernel32.dll",SetLastError=true)]
  static extern bool FlushFileBuffers(Microsoft.Win32.SafeHandles.SafeFileHandle handle);
  bool saving;
  void Snapshot(){
   long[] remaining;Microsoft.Win32.SafeHandles.SafeFileHandle handle;
   lock(gate){
    PublishGaps();
    output.Flush(false);handle=output.SafeFileHandle;
    remaining=j.gaps;
   }
   // Freeze ranges and drain managed buffering under gate. The native barrier
   // runs outside it. Concurrent writes can only make this map conservative.
   if(!FlushFileBuffers(handle))throw new System.ComponentModel.Win32Exception(System.Runtime.InteropServices.Marshal.GetLastWin32Error());
   if(!j.canResume)return;
   using(var w=new BinaryWriter(File.Create(map+".new"))){
    w.Write("FG2");w.Write(validator+"|"+j.expected);w.Write(j.total);w.Write(remaining.Length/2);
    foreach(long offset in remaining)w.Write(offset);
    w.Flush();((FileStream)w.BaseStream).Flush(true);
   }
   if(File.Exists(map))File.Replace(map+".new",map,null);else File.Move(map+".new",map);

  }
  void Adapt(){
   long now=elapsed.ElapsedMilliseconds;
   if(now-lastSample<(ceiling==1?120:450))return;
   // Allow a slow handshake before deciding that the server throttles the stream.
   if(ceiling==1&&now-lastSample<350&&j.bytes-thenBytes<512*1024)return;
   double current=(j.bytes-thenBytes)*1000d/(now-lastSample);
   if(!hold&&ceiling<capacity&&active>=ceiling&&j.total-j.bytes>ceiling*4*MiB&&j.kbLimit<=0&&GlobalKB<=0){
    // Ignore a single short LAN dip or a slow first handshake.
    if(ceiling==1&&current>=fastStream)slowWindows=0;
    if(ceiling==1&&(current>=fastStream||(fastStream==60*MiB&&++slowWindows<2))){
     previous=0; // sample again in case a fast connection stalls
    }else if(previous>0&&current<previous*1.08){
     ceiling=Math.Max(2,ceiling/2);hold=true;
    }else{previous=current;ceiling=Math.Min(capacity,ceiling==1?8:ceiling*2);Monitor.PulseAll(gate);}
   }
   thenBytes=j.bytes;lastSample=now;
  }
  SpanPart Pick(){
   if(active>=ceiling)return null;
   SpanPart x=null,donor=null;
   foreach(var t in todo){
    long length=t.End-t.At;
    if(length<=0)continue;
    if(t.Busy){
     if(donor==null||length>donor.End-donor.At)donor=t;
    }else if(x==null||length>x.End-x.At)x=t;
   }
   if(x==null){
    // Avoid re-requesting small tails and over-splitting before workers have started.
    if(donor==null||elapsed.ElapsedMilliseconds<100||donor.End-donor.At<384*1024||todo.Count>=1024)return null;
    long cut=donor.At+(donor.End-donor.At)/2;
    x=new SpanPart(cut,donor.End);donor.End=cut;todo.Insert(todo.IndexOf(donor)+1,x); // keep FG2 ranges ordered
   }
   x.Busy=true;j.liveThreads=++active;return x;
  }
  void Worker(int worker){
   byte[] buf=null;
   while(!j.stop){
    SpanPart part;
    lock(gate){
     if(aborted||j.bytes==j.total)return;
     Adapt();part=Pick();
     if(part==null){Monitor.Wait(gate,200);continue;}
    }
    try{
     if(buf==null)buf=new byte[Turbo?131072:65536];
     for(int attempt=0;!j.stop;attempt++){
      long a,b;lock(gate){a=part.At;b=part.End-1;}
      if(a>b)break;
      try{
       j.phases[worker]=attempt==0?"连接中":"恢复连接";
       string src=null;
       if(attempt==0&&!string.IsNullOrEmpty(j.expected)&&j.mirrors!=null&&j.mirrors.Length>0){
        int index=worker%(j.mirrors.Length+1);if(index>0)src=j.mirrors[index-1];
       }
       using(var r=j.Open(a,b,src)){
        if(src!=null&&((int)r.StatusCode!=206||r.Headers["Content-Range"]!="bytes "+a+"-"+b+"/"+j.total))throw new IOException("镜像未提供同一文件范围");
        if((int)r.StatusCode!=206||r.Headers["Content-Range"]!="bytes "+a+"-"+b+"/"+j.total||(src==null&&j.Tag(r)!=validator))
         throw new InvalidOperationException("服务器返回范围或文件版本变化，请重试");
        using(var input=r.GetResponseStream()){
         j.phases[worker]="正在接收";
         while(!j.stop){
          int want;
          lock(gate){if(aborted)return;want=(int)Math.Min(part.End-part.At,buf.Length);}
          if(want<=0)break;
          
          bool save=false;int n=j.ReadLimited(input,buf,want);if(j.stop)return;if(n==0)throw new EndOfStreamException();
          lock(gate){
           if(aborted)return;
           n=(int)Math.Min(n,part.End-part.At);
           if(n<=0)break;
           output.Position=part.At;output.Write(buf,0,n);
           part.At+=n;j.chunks[worker]+=n;j.downloaded+=n;j.bytes+=n;
           if(j.canResume&&!saving&&elapsed.ElapsedMilliseconds-lastSave>=8000)save=saving=true;
           else if(elapsed.ElapsedMilliseconds-drawAt>=500)PublishGaps();
          }
          if(save){
           try{Snapshot();}
           finally{lock(gate){lastSave=elapsed.ElapsedMilliseconds;saving=false;}}
          }
         }
        }
       }
       break;
      }catch(Exception ex){
       if(j.stop)return;
       if(attempt>=3||(!Transient(ex)&&!(attempt==0&&j.mirrors!=null&&j.mirrors.Length>0&&ex is WebException)))throw;
       if(ex is WebException)lock(gate){ceiling=Math.Max(1,ceiling/2);hold=true;}
       j.phases[worker]="网络重试 "+(attempt+1);j.Backoff(attempt);
      }
     }
    }catch{lock(gate){aborted=true;}throw;}
    finally{
     lock(gate){part.Busy=false;j.liveThreads=--active;j.phases[worker]="待命";Monitor.PulseAll(gate);}
    }
   }
  }
  public void Run(){
   try{
    Parallel.For(0,capacity,new ParallelOptions{MaxDegreeOfParallelism=capacity},Worker);
   }finally{Snapshot();}
   if(!j.stop&&j.bytes!=j.total)throw new IOException("文件未完整接收");
   if(!j.stop)for(int k=0;k<capacity;k++)j.phases[k]="完成";
  }
 }
 static bool Transient(Exception ex){
  var w=ex as WebException;
  if(w==null)return ex is IOException&&!(ex is DirectoryNotFoundException);
  var r=w.Response as HttpWebResponse;
  if(r==null)return w.Status!=WebExceptionStatus.TrustFailure&&w.Status!=WebExceptionStatus.SecureChannelFailure;
  int status=(int)r.StatusCode;r.Close();return status==408||status==429||status>=500;
 }
 void Backoff(int attempt){
  for(int n=0;n<(8<<attempt)&&!stop;n++)Thread.Sleep(100);
 }
 public void FileDownload(){
  if(File.Exists(path))throw new IOException("同名文件已存在，请检查保存目录");
  if(File.Exists(Path.Combine(Temp,"version"))&&Directory.GetFiles(Temp,"*.seg").Length>0){LegacyDownload();return;}
  Directory.CreateDirectory(Temp);
  string part=Path.Combine(Temp,"fastgo.part");
  for(int attempt=0;!stop;attempt++){
   HttpWebResponse probe=null;
   try{
    try{probe=Open(0,0);}
    catch(WebException e){
     var res=e.Response as HttpWebResponse;
     if(res==null||((int)res.StatusCode!=416&&(int)res.StatusCode!=400))throw;
     res.Close();probe=Open(-1,-1);
    }
    if((int)probe.StatusCode==200){
     canResume=false;bytes=0;total=probe.ContentLength;
     chunks=new long[1];phases=new[]{"单连接接收"};liveThreads=1;
     string stale=Path.Combine(Temp,"v2.map");if(File.Exists(stale))File.Delete(stale);
     using(var f=File.Create(part))using(var input=probe.GetResponseStream()){
      CheckSpace(path,total);byte[] data=new byte[65536];int n;
      while(!stop&&(n=ReadLimited(input,data,data.Length))>0){
       f.Write(data,0,n);downloaded+=n;bytes+=n;chunks[0]=bytes;
      }
      if(stop)return;if(total>=0&&total!=bytes)throw new EndOfStreamException();
      total=bytes;f.Flush(true);
     }
    }else{
     string range=probe.Headers["Content-Range"]??"";long length;
     if((int)probe.StatusCode!=206||!range.StartsWith("bytes 0-0/")||!long.TryParse(range.Substring(10),out length)||length<=0)
      throw new InvalidOperationException("无效的分段响应");
     total=length;string tag=Tag(probe);canResume=tag!="";
     probe.Close();probe=null;
     using(var f=new FileStream(part,FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.Read,65536)){
      new DirectPlan(this,tag,f).Run();
     }
    }
    if(stop)return;
    if(new FileInfo(part).Length!=total)throw new InvalidOperationException("文件长度校验失败");
    VerifyExpected(part);if(stop)return;File.Move(part,path);
    foreach(string suffix in new[]{"v2.map","v2.map.new"})try{File.Delete(Path.Combine(Temp,suffix));}catch(IOException){}catch(UnauthorizedAccessException){}
    try{Directory.Delete(Temp);}catch(IOException){}catch(UnauthorizedAccessException){}return;
   }catch(Exception ex){
    if(stop)return;
    if(attempt>=3||!(ex is WebException||ex is EndOfStreamException)||!Transient(ex))throw;
    info="连接重试 "+(attempt+1);Backoff(attempt);
   }finally{liveThreads=0;if(probe!=null)probe.Close();}
  }
 }
}





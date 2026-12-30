using System;
using System.IO;
using System.Net;
using System.Linq;
using System.Threading.Tasks;
using System.Threading;
using System.Diagnostics;
using System.Text.RegularExpressions;
public partial class Job {
 internal Job QueueSnapshot(){
  var copy=(Job)MemberwiseClone();
  if(copy.mirrors!=null)copy.mirrors=(string[])copy.mirrors.Clone();
  copy.inflight=null;copy.resumeHint=null;copy.account=null;copy.chunks=null;copy.phases=null;copy.gaps=null;copy.btSources=null;
  return copy;
 }
 public double peakBps,minBps,sampledSeconds,sampledBytes;
 bool flowing;
 public string SpeedStats(){
  if(sampledSeconds<=0)return "峰值 —   最低 —   平均 —";
  return string.Format("峰值 {0:F2}   最低 {1:F2}   平均 {2:F2} MiB/s",peakBps/1048576,minBps/1048576,sampledBytes/sampledSeconds/1048576);
 }
 void Sample(double speed,double seconds){
  if(seconds<=0||double.IsNaN(speed)||double.IsInfinity(speed)||speed<0)return;
  if(speed>0)flowing=true;
  if(!flowing)return;
  minBps=sampledSeconds==0?speed:Math.Min(minBps,speed);
  peakBps=Math.Max(peakBps,speed);
  sampledSeconds+=seconds;sampledBytes+=speed*seconds;
 }
 double averageRate,stalled;
 public void UpdateEstimate(double speed,double seconds){
  if(state!="下载中"){flowing=false;averageRate=stalled=0;return;} Sample(speed,seconds);
  stalled=speed>0?0:stalled+seconds;
  if(stalled>=3){averageRate=0;return;}
  if(averageRate<=0)averageRate=speed;
  else averageRate+=(speed-averageRate)*(1-Math.Exp(-seconds/4));
 }
 public string Remaining(){
  long left=total-bytes;
  return state=="下载中"&&averageRate>0&&left>0?Duration(left/averageRate):"—";
 }
 public static string Duration(double seconds){
 if(seconds<=0||double.IsNaN(seconds)||double.IsInfinity(seconds))return "—";
 if(seconds>=86400000)return "超过 999 天";
 long n=(long)Math.Ceiling(seconds);
 if(n<60)return n+"秒";
 if(n<3600)return n/60+"分"+(n%60==0?"":n%60+"秒");
 if(n<86400)return n/3600+"小时"+(n/60%60==0?"":n/60%60+"分");
 return n/86400+"天"+(n/3600%24==0?"":n/3600%24+"小时");
 }
 public string actual,url,path,quality,proxy,id=Guid.NewGuid().ToString("N");
 public int threads;
 public volatile int kbLimit;
 public bool showFolder,closeWindow;
 [System.Web.Script.Serialization.ScriptIgnore] public volatile long[] chunks;
 [System.Web.Script.Serialization.ScriptIgnore] public volatile string[] phases;
 public volatile bool canResume;
 [System.Web.Script.Serialization.ScriptIgnore] public double rate;
 [System.Web.Script.Serialization.ScriptIgnore] public long downloaded;
 private long window,used;
 private readonly object gate=new object();
 struct Grant {
  public long Local,Global;
 }
 static long NextWindow(long start,long now){
  long step=Stopwatch.Frequency/10;
  return start!=0&&now-start<2*step?start+step:now;
 }
 static int WaitMs(long start,long now){
  long ticks=Stopwatch.Frequency/10-(now-start);
  return (int)Math.Max(1,Math.Min(100,(ticks*1000+Stopwatch.Frequency-1)/Stopwatch.Frequency));
 }
 int Allow(int requested){Grant unused;return Allow(requested,out unused);}
 int Allow(int requested,out Grant ticket){
  ticket=new Grant();
  while(!stop){
   int cap=kbLimit,delay=1;
   if(cap<=0){
    int n=GlobalAllowance(requested,ref ticket,ref delay);
    if(n>0)return n;
   }else lock(gate){
    long now=Stopwatch.GetTimestamp();
    if(window==0||now-window>=Stopwatch.Frequency/10){window=NextWindow(window,now);used=0;}
    int n=(int)Math.Min(requested,cap*1024L/10-used);
    if(n<=0)delay=WaitMs(window,now);
    else{
     n=GlobalAllowance(n,ref ticket,ref delay);
     if(n>0){ticket.Local=window;used+=n;return n;}
    }
   }
   WaitForBudget(delay);
  }
  return 0;
 }
 int ReadLimited(Stream input,byte[] buf,int want){
  if(kbLimit<=0&&GlobalKB<=0)return stop?0:input.Read(buf,0,want);
  Grant ticket;
  int allowed=Allow(want,out ticket),n=0;
  if(allowed==0)return 0;
  try{n=input.Read(buf,0,allowed);return n;}
  finally{
   // Refund only the windows that issued this reservation.
   int excess=allowed-n;
   if(excess>0){
    if(ticket.Local!=0)lock(gate)if(window==ticket.Local)used-=excess;
    if(ticket.Global!=0)lock(bandwidth)if(intervalStart==ticket.Global){consumed-=excess;if(fairWindow==ticket.Global)fairUsed-=excess;}
   }
  }
 }
 void MediaLine(string line){
 if(line==null)return;
 if(line.StartsWith("FASTGO:")){actual=line.Substring(7);return;}
 if(!line.StartsWith("FBDATA:")){info=line.Replace("[download]","");return;}
 string[] a=line.Substring(7).Split('|');if(a.Length<5)return;
 long n,t;double speed;
 long.TryParse(a[0],out n);if(!long.TryParse(a[1],out t))long.TryParse(a[2],out t);
 double.TryParse(a[3],System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture,out speed);
 bytes=n;total=t;rate=speed;info=t>0?(100.0*n/t).ToString("0.0")+"%":"正在接收数据…";
 if(phases!=null){chunks[0]=n;phases[0]=a[4]=="NA"?"正在接收数据…":"媒体分片 "+a[4];}
 }
 public volatile string state="排队",info="",detail="";
 [NonSerialized] public volatile bool remove;
 volatile bool stopping;
 readonly object pauseGate=new object();
 [System.Web.Script.Serialization.ScriptIgnore] public bool stop {
  get{return stopping;}
  set{
   WebRequest[] cancel=null;
   lock(pauseGate){
    stopping=value;
    if(value){
     Monitor.PulseAll(pauseGate);
     if(inflight!=null)cancel=inflight.ToArray();
    }
   }
   // Abort only this generation's requests. No network callbacks under pauseGate.
   if(cancel!=null)foreach(var request in cancel)ThreadPool.QueueUserWorkItem(AbortRequest,request);
  }
 }
 System.Collections.Generic.HashSet<WebRequest> inflight;
 static void AbortRequest(object state){
  try{((WebRequest)state).Abort();}catch(Exception ex){Trace.WriteLine(ex.GetType().Name);}
 }
 sealed class RequestLease:IDisposable {
  readonly Job owner;
  WebRequest current;
  public RequestLease(Job job){owner=job;}
  public void Track(WebRequest request){
   lock(owner.pauseGate){
    if(owner.stop)throw new OperationCanceledException();
    if(owner.inflight==null)owner.inflight=new System.Collections.Generic.HashSet<WebRequest>();
    if(current!=null)owner.inflight.Remove(current);
    owner.inflight.Add(request);current=request;
   }
  }
  public void Dispose(){
   lock(owner.pauseGate){
    if(current!=null)owner.inflight.Remove(current);
    current=null;
   }
  }
 }
 void WaitForBudget(int ms){lock(pauseGate){if(!stopping)Monitor.Wait(pauseGate,ms);}}
 [NonSerialized] public long bytes,total;
 public string Temp {get{return path+"."+id+".parts";}}
 HttpWebResponse Open(RequestLease lease,long a,long b,string source=null){
 var q=(HttpWebRequest)WebRequest.Create(source??url);
 q.UserAgent="FastGo/2.3.26"; q.Timeout=15000;q.ReadWriteTimeout=20000;
 if(!string.IsNullOrEmpty(proxy))q.Proxy=new WebProxy(proxy);
 if(a>=0)q.AddRange(a,b);
 lease.Track(q);
 return (HttpWebResponse)q.GetResponse();
 }
 string Tag(HttpWebResponse r){var e=r.Headers["ETag"];return e!=null&&!e.StartsWith("W/")?e:r.Headers["Last-Modified"]??"";}
 void LegacyDownload(){
 long size=-1;string tag="";
 try{using(var lease=new RequestLease(this))using(var r=Open(lease,0,0)){
 var h=r.Headers["Content-Range"]??"";
 if((int)r.StatusCode==206&&h.StartsWith("bytes 0-0/"))size=long.Parse(h.Split('/')[1]);
 tag=Tag(r);
 }}catch(WebException e){if(e.Response==null)throw;e.Response.Close();}
 if(stop)return;
 Directory.CreateDirectory(Temp);
 int count=size>0?(int)Math.Min(threads,1+(size-1)/262144):1;
 string key=Temp+"\\version",v=size+"|"+tag+"|"+count;
 if(tag==""||tag.StartsWith("W/")||!File.Exists(key)||File.ReadAllText(key)!=v){
 foreach(var p in Directory.GetFiles(Temp,"*.seg"))File.Delete(p);
 File.WriteAllText(key,v);}
 total=size;bytes=0;canResume=size>0&&tag!="";
 chunks=new long[count];phases=Enumerable.Repeat("等待连接…",count).ToArray();
 Parallel.For(0,count,new ParallelOptions{MaxDegreeOfParallelism=threads},i=>{
 long start=size>0?size/count*i:0,end=i==count-1?size-1:size/count*(i+1)-1;
 using(var f=new FileStream(Temp+"\\"+i+".seg",FileMode.OpenOrCreate,FileAccess.Write)){
 if(size<=0||f.Length>end-start+1)f.SetLength(0);
 chunks[i]=f.Length;f.Position=f.Length;Interlocked.Add(ref bytes,f.Length);
 for(int k=0;k<4&&!stop;k++){
 if(size>0&&start+f.Length>end){phases[i]="完成";return;}
 try{
 if(size<=0){Interlocked.Add(ref bytes,-f.Length);f.SetLength(0);f.Position=0;}
 phases[i]=k==0?"正在连接…":"正在重试…";long pos=start+f.Length;
 using(var lease=new RequestLease(this))using(var r=Open(lease,size>0?pos:-1,end)){
 if(size>0&&((int)r.StatusCode!=206||r.Headers["Content-Range"]!="bytes "+pos+"-"+end+"/"+size||Tag(r)!=tag))throw new IOException("分段响应或文件版本变化");
 if(size<=0){if((int)r.StatusCode!=200)throw new IOException("响应不完整");total=r.ContentLength;}
 using(var s=r.GetResponseStream()){
 byte[] buf=new byte[65536];int n;
 phases[i]="正在接收数据…";while(!stop&&(n=ReadLimited(s,buf,buf.Length))>0){
 if(size>0&&f.Length+n>end-start+1)throw new IOException("分段超长");
 f.Write(buf,0,n);chunks[i]=f.Length;Interlocked.Add(ref downloaded,n);Interlocked.Add(ref bytes,n);}
 if(stop)return;
 if(total>=0&&f.Length!=(size>0?end-start+1:total))throw new IOException("数据不完整");
 phases[i]="完成";return;}}
 }catch{phases[i]="连接中断";if(k==3)throw;WaitForBudget(500*(k+1));}
 }
 }});
 if(stop)return;
 info="正在合并";string tmp=Temp+"\\output";
 using(var w=File.Create(tmp))for(int i=0;i<count;i++){
 if(stop)return;using(var f=File.OpenRead(Temp+"\\"+i+".seg"))f.CopyTo(w);}
 if(total>=0&&new FileInfo(tmp).Length!=total)throw new IOException("长度校验失败");
 File.Move(tmp,path);try{Directory.Delete(Temp,true);}catch{}
 }
 public void Video(){
 string root=AppDomain.CurrentDomain.BaseDirectory;
 string format=quality=="音频"?"-f ba/b -x --audio-format mp3":quality=="最佳"?"-f bv*+ba/b":"-f bv*[height<="+quality+"]+ba/b[height<="+quality+"]";
 chunks=new long[1];phases=new[]{"正在解析…"};
 string args=(LimitKB()>0?"--limit-rate "+LimitKB()+"K ":"")+"--progress-template \"download:FBDATA:%(progress.downloaded_bytes)s|%(progress.total_bytes)s|%(progress.total_bytes_estimate)s|%(progress.speed)s|%(progress.fragment_index)s\" --ignore-config --no-simulate --progress --print \"after_move:FASTGO:%(filepath)s\" --no-playlist --windows-filenames --no-overwrites --newline --encoding utf-8 --continue --abort-on-unavailable-fragments --merge-output-format mp4 --remux-video mp4 -N "+threads+" "+format+" --ffmpeg-location \""+root+"ffmpeg.exe\" "+(File.Exists(root+"deno.exe")?"--js-runtimes \"deno:"+root+"deno.exe\" ":"--js-runtimes \"node:"+root+"node.exe\" ")+(proxy==""?"":"--proxy \""+proxy+"\" ")+"-P \""+Path.GetDirectoryName(path).Replace("%","%%")+"\" -o \"%(title).120s [%(id)s].%(ext)s\" -- \""+url+"\"";
 var pi=new ProcessStartInfo(root+"yt-dlp.exe",args){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true,StandardOutputEncoding=System.Text.Encoding.UTF8,StandardErrorEncoding=System.Text.Encoding.UTF8};
 using(var p=new Process{StartInfo=pi}){
 p.OutputDataReceived+=(s,e)=>MediaLine(e.Data);
 p.ErrorDataReceived+=(s,e)=>{if(e.Data!=null)detail=e.Data;};
 p.Start();p.BeginOutputReadLine();p.BeginErrorReadLine();
 while(!p.WaitForExit(250))if(stop){try{Process.Start(new ProcessStartInfo(Environment.SystemDirectory+"\\taskkill.exe","/PID "+p.Id+" /T /F"){UseShellExecute=false,CreateNoWindow=true}).WaitForExit();}catch{if(!p.HasExited)p.Kill();}break;}
 p.WaitForExit();if(!stop&&p.ExitCode!=0)throw new Exception(detail==""?"视频解析失败":detail);}
 }
 public void Run(){
 try{Directory.CreateDirectory(Path.GetDirectoryName(path));WithRetry();
 if(!stop&&quality!="文件"&&File.Exists(actual)){bytes=total=new FileInfo(actual).Length;chunks[0]=bytes;phases[0]="完成";}state=stop&&(quality=="eD2k"?actual!=path:quality!="文件"||!File.Exists(path))?"暂停":"完成";if(!stop)info="100%";}
 catch(Exception e){detail=stop?"已暂停":e.GetBaseException().Message;state=stop?"暂停":"失败";info=detail;}
 }
}









using System;
using System.IO;
using System.Threading;
using System.Reflection;
using System.Diagnostics;
using System.Net;
using System.Linq;
using System.Security.Cryptography;
using System.Globalization;
class Bench {
 const int M=1048576;
 static byte[] block=new byte[M];
 static string sha,hash,host;static int port,mib;
 static string Hex(byte[] b){return BitConverter.ToString(b).Replace("-","");}
 static void Main(string[] args){
  CultureInfo.DefaultThreadCurrentCulture=CultureInfo.InvariantCulture;
  ServicePointManager.DefaultConnectionLimit=256;ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;WebRequest.DefaultWebProxy=null;
  
  host=args[0];port=int.Parse(args[1]);mib=int.Parse(args[2]);
  for(int i=0;i<M;i++)block[i]=(byte)i;
  using(var s=SHA256.Create()){
   for(int i=0;i<mib;i++)s.TransformBlock(block,0,M,null,0);
   s.TransformFinalBlock(block,0,0);sha=Hex(s.Hash);
  }
  bool local=host=="lab";
  if(local){
   host="http://127.0.0.1";
   var pin=File.ReadAllText("pin").Trim();
   ServicePointManager.ServerCertificateValidationCallback=(o,cert,chain,err)=>cert!=null&&Hex(SHA256.Create().ComputeHash(cert.GetRawCertData()))==pin;
   var type=typeof(Job).GetNestedType("Donkey",BindingFlags.NonPublic);
   var flags=BindingFlags.Static|BindingFlags.NonPublic;
   Func<byte[],int,byte[]> md=(b,n)=>(byte[])type.GetMethod("Digest",flags).Invoke(null,new object[]{b,n});
   var buf=new byte[9728000];for(int i=0;i<buf.Length;i++)buf[i]=(byte)i;
   var parts=new MemoryStream();
   for(long n=(long)mib*M;n>=0;n-=buf.Length)parts.Write(md(buf,(int)Math.Min(n,buf.Length)),0,16);
   var key=md(parts.ToArray(),(int)parts.Length);hash=Hex(key);
   File.WriteAllBytes("parts",parts.ToArray());File.WriteAllBytes("key",key);
   File.WriteAllText("hash.ready","1");var servers=(string[])type.GetField("Servers",flags).GetValue(null);
   for(int i=0;i<servers.Length;i++)servers[i]="127.0.0.1:"+(port+2);
   for(int i=0;!File.Exists("ready");i++){if(i>600)throw new Exception("Server startup timeout");Thread.Sleep(100);}
  }
  File.WriteAllText("raw.csv","Case,Round,MiB,Seconds,MiBps,FirstObservedMs,PeakMiBps,MinMiBps,ClientCPU,PeakWSMiB,Channels,Valid\n");
  int failures=0;
  foreach(string test in args[4].Split(',')){
   for(int r=0;r<=int.Parse(args[3]);r++){
    try{Run(test,r);}catch(Exception e){Console.WriteLine(test+" "+e.Message);failures++;break;}
   }
  }
  Environment.ExitCode=failures;
 }
 static void Run(string test,int round){
  var j=new Job{path=Path.GetFullPath(Guid.NewGuid()+".bin"),threads=16,state="下载中",quality="文件",proxy="",url=host+":"+port+"/bench.bin"};
  Job.Turbo=!test.Contains("eco");
  if(test.StartsWith("https")){j.url="https://127.0.0.1:"+(port+24)+"/bench.bin";j.threads=int.Parse(test.Substring(5));}else if(test.StartsWith("http"))j.threads=int.Parse(test.Substring(4));
  if(test=="limited"){j.url=host+":"+port+"/limited.bin";j.threads=16;}
  if(test=="ftp"||test=="ftps"){j.quality=test.ToUpperInvariant();j.account=new NetworkCredential("anonymous","test");j.url="ftp://127.0.0.1:"+(port+1)+"/bench.bin";}
  if(test.StartsWith("ed")){
   File.WriteAllText("scenario",test=="ed1"?"1 0 0":test=="ed5"?"5 0 0":test=="ed20"?"20 0 0":test=="edslow"?"20 40 700":"20 40 0");
   j.quality="eD2k";j.url="ed2k://|file|bench.bin|"+((long)mib*M)+"|"+hash+"|/";
  }
  if(test.StartsWith("bt")){
   j.quality="BT";j.url="magnet:?xt=urn:btih:"+File.ReadAllText("ready")+"&dn=bench.bin&xl="+((long)mib*M)+"&tr=http://127.0.0.1:1/announce";
   for(int k=0;k<(test=="bt1"?1:4);k++)j.url+="&x.pe=127.0.0.1:"+(port+30+k);
  }
  if(j.External)j.RestoreLinkSize();
  var p=Process.GetCurrentProcess();var cpu=p.TotalProcessorTime;
  bool memory=test=="memory",disk=test=="disk";
  if(memory){GC.Collect();GC.WaitForPendingFinalizers();GC.Collect();}
  byte[] ram=memory?new byte[checked(mib*M)]:null;
  Exception fault=null;
  var t=new Thread(new ThreadStart(()=>{
   if(!memory&&!disk){j.Run();return;}
   try{
    if(memory){
     using(var input=WebRequest.Create(j.url).GetResponse().GetResponseStream()){
      int n;while(j.downloaded<ram.Length&&(n=input.Read(ram,(int)j.downloaded,Math.Min(M,ram.Length-(int)j.downloaded)))>0)j.downloaded+=n;
      if(j.downloaded!=ram.Length||input.ReadByte()!=-1)throw new IOException("Length mismatch");
     }
    }else using(var f=File.Create(j.path)){
     for(int i=0;i<mib;i++){f.Write(block,0,M);j.downloaded+=M;}f.Flush(true);
    }
    j.state="完成";
   }catch(Exception e){fault=e;}
  })){IsBackground=true};
  var sw=Stopwatch.StartNew();double first=-1,prev=0,peak=0,low=double.MaxValue,ws=0;long last=0;int channels=0;
  t.Start();
  while(true){
   bool done=t.Join(10);double now=sw.Elapsed.TotalSeconds;
   long b=j.quality=="BT"?j.bytes:j.downloaded;
   if(b>0&&first<0)first=now*1000;
   channels=Math.Max(channels,j.liveThreads);
   p.Refresh();ws=Math.Max(ws,p.WorkingSet64/(double)M);
   if(now-prev>=.1){
    double speed=Math.Max(0,b-last)/(double)M/(now-prev);
    if(first>=0){peak=Math.Max(peak,speed);low=Math.Min(low,speed);}
    last=b;prev=now;
   }
   if(test.StartsWith("bt")&&j.peerStats!=null){
    var peers=System.Text.RegularExpressions.Regex.Match(j.peerStats,"[0-9]+");
    if(peers.Success)channels=Math.Max(channels,int.Parse(peers.Value));
   }
   if(done)break;
   if(now>90){j.stop=true;if(!t.Join(10000))Environment.Exit(10);break;}
  }
  if(prev==0){peak=low=-1;}if(test.StartsWith("bt")){var match=System.Text.RegularExpressions.Regex.Match(j.peerStats??"","[0-9]+");if(match.Success)channels=Math.Max(channels,int.Parse(match.Value));peak=low=-1;first=-1;}double elapsed=sw.Elapsed.TotalSeconds,usage=(p.TotalProcessorTime-cpu).TotalSeconds*100/elapsed/Environment.ProcessorCount;
  string file=j.quality=="BT"?Path.Combine(Path.GetDirectoryName(j.path),j.id,"bench.bin"):j.path;
  if(fault!=null)throw fault;
  bool valid=false;
  if(memory){using(var s=SHA256.Create())valid=Hex(s.ComputeHash(ram))==sha;}
  if(j.state=="完成"&&File.Exists(file))using(var s=SHA256.Create())using(var f=File.OpenRead(file))valid=Hex(s.ComputeHash(f))==sha;
  string row=string.Format("{0},{1},{2},{3:F4},{4:F2},{5:F1},{6:F2},{7:F2},{8:F2},{9:F1},{10},{11}",test,round,mib,elapsed,valid?mib/elapsed:0,first,peak,low==double.MaxValue?0:low,usage,ws,channels,valid);
  File.AppendAllText("raw.csv",row+"\n");Console.WriteLine(row);
  if(!valid)throw new Exception(j.state+" "+j.detail+" "+j.info);
  if(!memory)File.Delete(file);
 }
}







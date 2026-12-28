using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Diagnostics;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Security.Cryptography;
class Stress {
 [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
 struct Counts{public ulong Reads,Writes,Other,ReadBytes,WriteBytes,OtherBytes;}
 [System.Runtime.InteropServices.DllImport("kernel32.dll",SetLastError=true)]
 static extern bool GetProcessIoCounters(IntPtr process,out Counts counters);
 static Counts IO(Process p){
  Counts c;if(!GetProcessIoCounters(p.Handle,out c))throw new System.ComponentModel.Win32Exception();
  return c;
 }
 const int M=1048576;
 static byte[] payload=new byte[64*M+377];
 static int drops, requests;
 static void Serve(TcpClient c){
  using(c)try{
   var stream=c.GetStream();var r=new StreamReader(stream);
   string line=r.ReadLine();if(line==null)return;
   string range="";
   while(!string.IsNullOrEmpty(line=r.ReadLine()))if(line.StartsWith("Range:",StringComparison.OrdinalIgnoreCase))range=line;
   var m=Regex.Match(range,@"bytes=(\d+)-(\d+)");
   if(!m.Success)return;
   int from=int.Parse(m.Groups[1].Value),to=int.Parse(m.Groups[2].Value);
   if(from<0||to>=payload.Length||to<from)return;
   var header=Encoding.ASCII.GetBytes(string.Format("HTTP/1.1 206 Partial Content\r\nConnection: close\r\nETag: \"stress\"\r\nContent-Length: {0}\r\nContent-Range: bytes {1}-{2}/{3}\r\n\r\n",to-from+1,from,to,payload.Length));
   stream.Write(header,0,header.Length);
   bool drop=to-from>2*M&&Interlocked.Increment(ref requests)%11==0;
   for(int i=from;i<=to;i+=262144){
    stream.Write(payload,i,Math.Min(to-i+1,262144));
    if(drop&&i-from>=M){Interlocked.Increment(ref drops);return;}
    Thread.Sleep(2);
   }
  }catch(IOException){}catch(SocketException){}
 }
 static Thread Start(Job j){
  var t=new Thread(j.Run){IsBackground=true};t.Start();return t;
 }
 static int Main(string[] args){
  int count=int.Parse(args[0]);Job.Turbo=true;
  ServicePointManager.DefaultConnectionLimit=256;WebRequest.DefaultWebProxy=null;
  new Random(210).NextBytes(payload);var digest=SHA256.Create().ComputeHash(payload);
  var listener=new TcpListener(IPAddress.Loopback,0);listener.Start();
  int port=((IPEndPoint)listener.LocalEndpoint).Port;
  new Thread(()=>{while(true){var c=listener.AcceptTcpClient();new Thread(()=>Serve(c)){IsBackground=true}.Start();}}){IsBackground=true}.Start();
  File.WriteAllText("stress.csv","Round,Tasks,ResumedBytes,InjectedDisconnects,ElapsedMs,WorkingMiB,Threads,Handles,CpuMs,PeakWSMiB,ProcessReadMiB,ProcessWriteMiB,GC2\n");
  for(int k=1;k<=count;k++){
   Counts start;double cpu;int gc=GC.CollectionCount(2);
   using(var proc=Process.GetCurrentProcess()){start=IO(proc);cpu=proc.TotalProcessorTime.TotalMilliseconds;}
   var jobs=Enumerable.Range(0,4).Select(i=>new Job{threads=16,quality="文件",path=Path.GetFullPath(Guid.NewGuid()+".bin"),state="下载中",url="http://127.0.0.1:"+port+"/test.bin",proxy=""}).ToArray();
   var clock=Stopwatch.StartNew();int old=drops;
   var threads=jobs.Select(Start).ToArray();var first=jobs[0];
   while(first.bytes<M&&threads[0].IsAlive&&clock.ElapsedMilliseconds<15000)Thread.Sleep(4);
   first.stop=true;
   if(!threads[0].Join(20000)||first.state!="暂停"||first.bytes<M||!File.Exists(Path.Combine(first.Temp,"v2.map"))){Console.WriteLine("pause failed "+first.state+" "+first.detail);return 2;}
   long saved=first.bytes;
   first.stop=false;first.state="下载中";threads[0]=Start(first);
   foreach(var t in threads)if(!t.Join(60000))return 3;
   foreach(var j in jobs){
    if(j.state!="完成"){Console.WriteLine(j.state+" "+j.detail);return 4;}
    using(var f=File.OpenRead(j.path))using(var sha=SHA256.Create())if(!sha.ComputeHash(f).SequenceEqual(digest))return 5;
    File.Delete(j.path);
   }
   using(var p=Process.GetCurrentProcess()){
    var end=IO(p);
    string line=string.Join(",",k,4,saved,drops-old,clock.ElapsedMilliseconds,p.WorkingSet64/M,p.Threads.Count,p.HandleCount,(long)(p.TotalProcessorTime.TotalMilliseconds-cpu),p.PeakWorkingSet64/M,(end.ReadBytes-start.ReadBytes)/M,(end.WriteBytes-start.WriteBytes)/M,GC.CollectionCount(2)-gc);
    File.AppendAllText("stress.csv",line+"\n");Console.WriteLine(line);
   }
  }
  // Diagnostic only, after the last timed sample. Never force GC in FastGo.
  Thread.Sleep(1200);
  GC.Collect();GC.WaitForPendingFinalizers();GC.Collect();
  using(var p=Process.GetCurrentProcess()){
   string end="After GC: "+p.WorkingSet64/M+" MiB working, "+GC.GetTotalMemory(false)/M+" MiB managed, "+p.HandleCount+" handles";
   File.WriteAllText("after.txt",end);Console.WriteLine(end);
  }
  return 0;
 }
}


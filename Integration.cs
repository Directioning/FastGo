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
 static volatile bool slow,plain;static int broken,mirrored;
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
   int first=0,last=data.Length-1;
   while(!string.IsNullOrEmpty(line=reader.ReadLine())){
    if(line.StartsWith("GET /mirror"))Interlocked.Increment(ref mirrored);var range=Regex.Match(line,@"^Range: bytes=(\d+)-(\d+)",RegexOptions.IgnoreCase);
    if(range.Success){first=int.Parse(range.Groups[1].Value);last=int.Parse(range.Groups[2].Value);}
   }
   bool normal=plain;if(normal){first=0;last=data.Length-1;}
   int rate=slow&&first==0&&last>0?1:8;
   Thread.Sleep(20);
   byte[] head=Encoding.ASCII.GetBytes("HTTP/1.1 206 Partial Content\r\nContent-Range: bytes "+first+"-"+last+"/"+data.Length+"\r\nContent-Length: "+(last-first+1)+"\r\nETag: \"v1\"\r\nConnection: close\r\n\r\n");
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
    Until(slot); stream.Write(data,offset,size);offset+=size;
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
 static void Network(bool control){
  ServicePointManager.DefaultConnectionLimit=256;
  new Random(7).NextBytes(data);
  using(var ms=new MemoryStream(data))digest=Hash(ms);
  listener=new TcpListener(IPAddress.Loopback,0);
  listener.Start();port=((IPEndPoint)listener.LocalEndpoint).Port;
  new Thread(Listen){IsBackground=true}.Start();
  try{
   Trial(4,false);
   string p=Path.Combine(Environment.CurrentDirectory,"restart.bin");
   var j=new Job{url="http://127.0.0.1:"+port+"/test",path=p,threads=4,quality="文件",proxy=""};
   var task=System.Threading.Tasks.Task.Run(()=>j.FileDownload());
   if(!SpinWait.SpinUntil(()=>j.bytes>2*M,6000))throw new Exception("resume timeout");
   j.stop=true;task.Wait();long got=j.bytes;
   if(!File.Exists(Path.Combine(j.Temp,"v2.map"))||got>=data.Length)throw new Exception("checkpoint");
   j=new Job{url=j.url,path=p,threads=16,quality="文件",proxy="",id=j.id};
   Job.Turbo=true;j.FileDownload();
   using(var file=File.OpenRead(p))if(Hash(file)!=digest||got+j.downloaded!=data.Length)throw new Exception("resume data");
   Console.WriteLine("OK resume across profiles {0}+{1}",got,j.downloaded);File.Delete(p);
   broken=1;Trial(8,false);Console.WriteLine("OK interrupted response retry");
   plain=true;Trial(4,false);plain=false;Console.WriteLine("OK no Range");

   j=new Job{url=j.url,path=p,threads=4,quality="文件",proxy="",mirrors=new[]{j.url.Replace("/test","/mirror")},expected=BitConverter.ToString(Convert.FromBase64String(digest)).Replace("-","")};
   j.FileDownload();if(mirrored==0||!File.Exists(p))throw new Exception("mirror");File.Delete(p);
   j.expected=new string('0',64);
   try{j.FileDownload();throw new Exception("Bad hash accepted");}catch(InvalidOperationException ex){if(!ex.Message.Contains("SHA-256")||File.Exists(p))throw;}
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
  Application.EnableVisualStyles();
  var type=typeof(Job).Assembly.GetType("App");
  using(var app=(Form)Activator.CreateInstance(type,true)){
   type.GetField("watching",Hidden).SetValue(app,false);
   app.ShowInTaskbar=false;app.StartPosition=FormStartPosition.Manual;
   app.Location=new System.Drawing.Point(-12000,-12000);app.Show();
   var jobs=(List<Job>)type.GetField("jobs",Hidden).GetValue(app);
   var tick=type.GetMethod("Tick",Hidden);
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
    sample.Sort();Console.WriteLine("history={0},median_tick_ms={1:F2},p95_ms={2:F2}",size,sample[10],sample[19]);
   }
  }
 }
 [STAThread]static int Main(string[] args){
  try{if(args[0]=="ui")UI();else Network(args[0]=="base");return 0;}
  catch(Exception ex){Console.WriteLine(ex);return 1;}
 }
}





using System;
using System.IO;
using System.Diagnostics;
using System.Threading.Tasks;
public partial class Job {
 sealed class ShortRead:MemoryStream {
  public override int Read(byte[] b,int a,int n){return Math.Min(n,16384);}
 }
 static void Main(){
  foreach(bool shared in new[]{false,true}){
   GlobalKB=shared?6144:0;ReservedKB=1024;
   Job j=new Job{kbLimit=shared?8192:5120};
   var t=Stopwatch.StartNew();
   Parallel.For(0,16,i=>{
    var s=new ShortRead();var buf=new byte[65536];
    for(int left=1048576;left>0;){
     int want=Math.Min(buf.Length,left);
     left-=j.ReadLimited(s,buf,want);
    }
   });
   double rate=16/t.Elapsed.TotalSeconds;
   Console.WriteLine("shared={0} rate={1:F3} MiB/s",shared,rate);
   if(rate<4.8||rate>5.4)Environment.ExitCode=1;
  }
  GlobalKB=6144;ReservedKB=2048;ManagedCount=2;
  var jobs=new[]{new Job(),new Job()};
  var sums=new long[2];
  var clock=Stopwatch.StartNew();
  Parallel.For(0,2,i=>{
   var source=new ShortRead();var buf=new byte[65536];
   while(clock.ElapsedMilliseconds<3000)sums[i]+=jobs[i].ReadLimited(source,buf,buf.Length);
  });
  double ratio=(double)sums[0]/(sums[0]+sums[1]);
  double combined=(sums[0]+sums[1])/1048576.0/clock.Elapsed.TotalSeconds;
  Console.WriteLine("managed share={0:F2} combined={1:F2} MiB/s with 2 MiB/s reserved",ratio,combined);
  if(ratio<.4||ratio>.6||combined<3.6||combined>4.35)Environment.ExitCode=1;
 }
}

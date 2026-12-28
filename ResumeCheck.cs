using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
class ResumeCheck{
 static int Main(string[] args){
 const int part=9728000;
 long size=args.Length==0?part*4L+1:(1L<<32);
 var t=typeof(Job).GetNestedType("Donkey",BindingFlags.NonPublic);
 var flags=BindingFlags.NonPublic|BindingFlags.Instance;
 Func<byte[],byte[]> digest=x=>(byte[])t.GetMethod("Digest",BindingFlags.Static|BindingFlags.NonPublic).Invoke(null,new object[]{x,x.Length});
 var block=digest(new byte[part]);
 var table=Enumerable.Repeat(block,(int)(size/part)).SelectMany(x=>x).Concat(digest(new byte[(int)(size%part)])).ToArray();
 var j=new Job{url="ed2k://|file|fixture.bin|"+size+"|"+BitConverter.ToString(digest(table)).Replace("-","")+"|/",path=Path.GetFullPath("fixture.bin"),phases=new string[1],chunks=new long[1]};
 var name=j.path+"."+j.id+".ed2k.part";
 try{
 using(var f=File.Create(name))f.SetLength(size-1);
 File.WriteAllBytes(name+".hashes",table);
 var stamp=File.GetLastWriteTimeUtc(name);
 for(int i=0;i<4;i++){
 if(i==2)File.SetLastWriteTimeUtc(name,stamp.AddMinutes(-10));
 if(i==3){
  var before=File.GetLastWriteTimeUtc(name);
  using(var f=File.OpenWrite(name))f.WriteByte(1);
  File.SetLastWriteTimeUtc(name,before);
 }
 var obj=Activator.CreateInstance(t,new object[]{j});
 var sw=Stopwatch.StartNew();
 using(var f=new FileStream(name,FileMode.Open,FileAccess.ReadWrite,FileShare.Read)){
 t.GetMethod("Load",flags).Invoke(obj,new object[]{f});
 if((long)t.GetField("verifiedThrough",flags).GetValue(obj)!=(size-1)/part*part)return 1;
 }
 var deferred=(long)t.GetField("deferred",flags).GetValue(obj);
 Console.WriteLine("pass {0} {1:F2} ms, deferred={2}",i,sw.Elapsed.TotalMilliseconds,deferred);
 if((i%2==1)!=(deferred>0))return 2;
 if(i==1||i==3){
  using(var f=new FileStream(name,FileMode.Open,FileAccess.ReadWrite,FileShare.Read)){
   try{
    var timer=Stopwatch.StartNew();
    t.GetMethod("VerifyDeferred",flags).Invoke(obj,new object[]{f});
    Console.WriteLine("final verification {0} ms",timer.ElapsedMilliseconds);
    if(i==3)return 3;
   }catch(TargetInvocationException e){
    if(i!=3||!(e.InnerException is InvalidDataException)||f.Length!=0)throw;
    Console.WriteLine("PASS changed content with restored timestamp rejected");
   }
  }
 }
 if(i<3)t.GetMethod("RememberPrefix",flags).Invoke(obj,null);
 }
 return 0;
 }finally{File.Delete(name);File.Delete(name+".hashes");}
 }
}


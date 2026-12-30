using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Reflection;
using System.Threading;
class HeadGuardCheck {
 const BindingFlags F=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
 static Type D=typeof(Job).GetNestedType("Donkey",BindingFlags.NonPublic);
 static object Get(object o,string n){return o.GetType().GetField(n,F).GetValue(o);}
 static void Set(object o,string n,object v){o.GetType().GetField(n,F).SetValue(o,v);}
 static object Make(string n){return Activator.CreateInstance(D.GetNestedType(n,BindingFlags.NonPublic),true);}
 static void Run(string mode,bool expected){
  const int B=184320;
  bool pressure=mode=="pressure"||mode=="pressureRescue";
  bool full=mode=="full36"||mode=="early36";
  int len=pressure?40000000:full?40*B:2*B;
  var j=new Job{url="ed2k://|file|x.bin|"+len+"|1555B7DCA052B5958EE68DB58A42408D|/",path="guard",id="x",chunks=new long[1],phases=new string[1]};
  var d=Activator.CreateInstance(D,new object[]{j});
  var w=(IDictionary)Get(d,"window");
  var src=Make("Source");
  Set(src,"endpoint",new IPEndPoint(IPAddress.Loopback,1234));
  Set(src,"useful",mode=="new"?0L:mode=="belowBlock"?B-1L:(long)B);Set(src,"slow",mode=="slow");
  Job.Turbo=mode!="normal";j.kbLimit=mode=="limited"?99:0;
  var p=Make("Piece");
  Set(p,"start",0L);Set(p,"end",(long)B);Set(p,"owners",mode=="two"||mode=="pressure"?2:1);
  Set(p,"credited",mode=="partial"?1:0);
  w.Add(0L,p);
  long pos=B;long bytes=0;
  do{
   var tail=Make("Piece");Set(tail,"start",pos);
   int n=pressure?(int)Math.Min(3*B,9728000-pos%9728000):B;
   pos+=n;Set(tail,"end",pos);Set(tail,"owners",1);
   if(mode!="empty" && (!full || w.Count<=5)){Set(tail,"data",new byte[n]);bytes+=n;}
   w.Add(pos-n,tail);
  }while((pressure&&bytes<15000000)||(full&&w.Count<36));
  if(full && (w.Count!=36 || bytes!=5*B || pos>=len))throw new Exception("Full window fixture");
  Set(d,"windowBytes",bytes);
  if(mode=="lease"){
   ((HashSet<long>)Get(d,"failedParts")).Add(0);
   var other=Make("Source");Set(other,"endpoint",new IPEndPoint(IPAddress.Parse("127.0.0.2"),2345));
   D.GetMethod("CanClaim",F).Invoke(d,new object[]{other,0L});
  }
  // Claim releases sync on its first wait. Stop there rather than sleeping
  // until a negative case might accidentally reach the 800 ms fallback.
  object sync=Get(d,"sync");
  int owners=(int)Get(p,"owners");
  var stop=new Thread(()=>{lock(sync){j.stop=true;Monitor.PulseAll(sync);}});
  using(var file=new FileStream(Path.GetRandomFileName(),FileMode.CreateNew,FileAccess.ReadWrite,FileShare.None,4096,FileOptions.DeleteOnClose)){
   object result;
   lock(sync){
    stop.Start();
    Set(p,"since",DateTime.UtcNow.AddMilliseconds(mode=="fallback"?-900:mode=="early36"?0:-350));
    result=D.GetMethod("Claim",F).Invoke(d,new object[]{file,new byte[0],src,3*B});
   }
   stop.Join();
   if(result!=(expected?p:null) || (int)Get(p,"owners")!=owners+(expected?1:0))throw new Exception(mode);
   Console.WriteLine("PASS "+mode);
  }
 }
 static void Main(){
  Run("eligible",true);Run("full36",true);Run("early36",false);Run("belowBlock",false);
  foreach(string m in new[]{"partial","new","slow","two","limited","normal","empty","lease","pressure"})Run(m,false);
  Run("pressureRescue",true);Run("fallback",true);
 }
}

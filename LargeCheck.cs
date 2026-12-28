using System;using System.IO;using System.Net;using System.Net.Sockets;using System.Threading;using System.Reflection;using System.Diagnostics;using System.Linq;
class Simulation{
 static byte[] parts; static byte[] data=new byte[11300000],key;
 static TcpListener Listen(){var l=new TcpListener(IPAddress.Loopback,0);l.Start();return l;}
 static int Port(TcpListener l){return ((IPEndPoint)l.LocalEndpoint).Port;}
 static void Send(BinaryWriter w,int op,byte[] b){w.Write((byte)227);w.Write(b.Length+1);w.Write((byte)op);w.Write(b);}
 static void Server(TcpListener l,bool hub,int delay,int a,int b){
 new Thread(()=>{try{using(var c=l.AcceptTcpClient()){c.NoDelay=true;var r=new BinaryReader(c.GetStream());var w=new BinaryWriter(c.GetStream());
 while(true){r.ReadByte();int n=r.ReadInt32();int op=r.ReadByte();var buf=r.ReadBytes(n-1);
 if(hub){if(op==1)Send(w,64,new byte[4]);else{var m=new MemoryStream();var t=new BinaryWriter(m);t.Write(key);t.Write((byte)2);foreach(int p in new[]{a,b}){t.Write(new byte[]{127,0,0,1});t.Write((ushort)p);}Send(w,66,m.ToArray());}}
 else if(op==1)Send(w,76,new byte[0]);else if(op==88)Send(w,89,key);else if(op==79)Send(w,80,key.Concat(new byte[]{0,0}).ToArray());else if(op==81)Send(w,82,key.Concat(new byte[]{2,0}).Concat(parts).ToArray());else if(op==84)Send(w,85,new byte[0]);else if(op==71){
 Thread.Sleep(delay);for(int i=2;i>=0;i--){int x=BitConverter.ToInt32(buf,16+i*4),y=BitConverter.ToInt32(buf,28+i*4);if(y==0)continue;if(x<prefix)throw new InvalidDataException("Requested retained bytes");
 var m=new MemoryStream();var t=new BinaryWriter(m);t.Write(key);t.Write(x);t.Write(y);t.Write(data,x,y-x);Send(w,70,m.ToArray());}}
 }}}catch(IOException){}}){IsBackground=true}.Start();}
 static int prefix;static int Main(string[] args){new Random(2).NextBytes(data);var type=typeof(Job).GetNestedType("Donkey",BindingFlags.NonPublic);var flags=BindingFlags.Static|BindingFlags.NonPublic;
 Func<byte[],byte[]> digest=x=>(byte[])type.GetMethod("Digest",flags).Invoke(null,new object[]{x,x.Length});parts=digest(data.Take(9728000).ToArray()).Concat(digest(data.Skip(9728000).ToArray())).ToArray();key=digest(parts);var servers=(string[])type.GetField("Servers",flags).GetValue(null);
 var h=Listen();var a=Listen();var b=Listen();for(int i=0;i<servers.Length;i++)servers[i]="127.0.0.1:"+Port(h);
 Server(h,true,0,Port(a),Port(b));Server(a,false,170,0,0);Server(b,false,12,0,0);
 var j=new Job{url="ed2k://|file|example.bin|"+data.Length+"|"+BitConverter.ToString(key).Replace("-","")+"|/",quality="eD2k",path=Path.GetFullPath(Guid.NewGuid()+".bin")};
 Job.Turbo=true;var part=j.path+"."+j.id+".ed2k.part";string scenario=args.Length==0?"valid":args[0];
 prefix=scenario=="valid"?711112:scenario=="complete"?data.Length:10485760;
 File.WriteAllBytes(part,data.Take(prefix).ToArray());
 if(scenario=="valid"||scenario=="resume")File.WriteAllBytes(part+".hashes",parts);
 if(scenario=="resume"){
  var instance=Activator.CreateInstance(type,new object[]{j});
  var hidden=BindingFlags.Instance|BindingFlags.NonPublic;
  j.phases=new string[1];j.chunks=new long[1];
  using(var stream=File.OpenRead(part))type.GetMethod("Load",hidden).Invoke(instance,new object[]{stream});
  type.GetMethod("RememberPrefix",hidden).Invoke(instance,null);
 }
 if(scenario=="corrupt")File.WriteAllBytes(part+".hashes",new byte[32]);
 Console.Write(scenario+" ");var sw=Stopwatch.StartNew();j.Run();Console.WriteLine(j.state+" "+j.detail+" "+sw.ElapsedMilliseconds+"ms");if(!File.Exists(j.path)||!File.ReadAllBytes(j.path).SequenceEqual(data))return 1;File.Delete(j.path);return 0;}
}


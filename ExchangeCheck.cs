using System;using System.IO;using System.Net;using System.Net.Sockets;using System.Threading;using System.Reflection;using System.Diagnostics;using System.Linq;
class Simulation{
 static byte[] data=new byte[3600000],key;
 static TcpListener Listen(){var l=new TcpListener(IPAddress.Loopback,0);l.Start();return l;}
 static int Port(TcpListener l){return ((IPEndPoint)l.LocalEndpoint).Port;}
 static void Send(BinaryWriter w,int op,byte[] b){w.Write((byte)227);w.Write(b.Length+1);w.Write((byte)op);w.Write(b);}
 static void Server(TcpListener l,bool hub,int delay,int a,int b){
 new Thread(()=>{try{using(var c=l.AcceptTcpClient()){c.NoDelay=true;var r=new BinaryReader(c.GetStream());var w=new BinaryWriter(c.GetStream());
 while(true){r.ReadByte();int n=r.ReadInt32();int op=r.ReadByte();var buf=r.ReadBytes(n-1);
 if(hub){if(op==1)Send(w,64,new byte[4]);else{var m=new MemoryStream();var t=new BinaryWriter(m);t.Write(key);t.Write((byte)2);foreach(int p in new[]{a,a}){t.Write(new byte[]{127,0,0,1});t.Write((ushort)p);}Send(w,66,m.ToArray());}}
  else if(op==1){
    var hello=new byte[40];hello[22]=1;hello[26]=0x83;hello[27]=0xfe;hello[29]=4;
    Send(w,76,a>0?hello:new byte[0]);
 }else if(op==131&&a>0&&buf.Length==19&&buf[0]==4&&buf.Skip(3).SequenceEqual(key)){
    var m=new MemoryStream();var t=new BinaryWriter(m);
    t.Write((byte)4);t.Write(key);t.Write((ushort)1);t.Write(new byte[]{1,0,0,127});
    t.Write((ushort)a);t.Write(new byte[23]);
        var wrong=m.ToArray();wrong[1]^=1;
    var blocked=m.ToArray();blocked[47]=4;blocked[23]=0;blocked[24]=80;
    var mixed=blocked.Concat(m.ToArray().Skip(19)).ToArray();mixed[17]=2;
    var low=m.ToArray();low[22]=0;
    foreach(var packet in new[]{wrong,low.Take(23).ToArray(),mixed}){
      w.Write((byte)197);w.Write(packet.Length+1);w.Write((byte)132);w.Write(packet);
    }
    return;
 }else if(a>0)continue;else if(op==88)Send(w,89,key);else if(op==84)Send(w,85,new byte[0]);else if(op==71){
 Thread.Sleep(delay);for(int i=2;i>=0;i--){int x=BitConverter.ToInt32(buf,16+i*4),y=BitConverter.ToInt32(buf,28+i*4);if(y==0)continue;
 var m=new MemoryStream();var t=new BinaryWriter(m);t.Write(key);t.Write(x);t.Write(y);t.Write(data,x,y-x);Send(w,70,m.ToArray());}}
 }}}catch(IOException){}}){IsBackground=true}.Start();}
 static int Main(){new Random(2).NextBytes(data);var type=typeof(Job).GetNestedType("Donkey",BindingFlags.NonPublic);var flags=BindingFlags.Static|BindingFlags.NonPublic;
 key=(byte[])type.GetMethod("Digest",flags).Invoke(null,new object[]{data,data.Length});var servers=(string[])type.GetField("Servers",flags).GetValue(null);
 var h=Listen();var a=Listen();var b=Listen();for(int i=0;i<servers.Length;i++)servers[i]="127.0.0.1:"+Port(h);
 Server(h,true,0,Port(a),Port(b));Server(a,false,170,Port(b),0);Server(b,false,12,0,0);
 var j=new Job{url="ed2k://|file|example.bin|"+data.Length+"|"+BitConverter.ToString(key).Replace("-","")+"|/",quality="eD2k",path=Path.GetFullPath(Guid.NewGuid()+".bin")};
 Job.Turbo=true;var sw=Stopwatch.StartNew();j.Run();Console.WriteLine(j.state+" "+j.detail+" "+sw.ElapsedMilliseconds+"ms");if(!j.peerStats.EndsWith("交换 1")||!File.Exists(j.path)||!File.ReadAllBytes(j.path).SequenceEqual(data))return 1;File.Delete(j.path);return 0;}
}




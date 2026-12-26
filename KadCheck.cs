using System;
using System.Linq;
using System.Net;
using System.IO;
using System.Reflection;
using System.Collections.Generic;
class KadCheck {
 static object Invoke(string method,params object[] args){
  var type=typeof(Job).GetNestedType("Donkey",BindingFlags.NonPublic);
  return type.GetMethod(method,BindingFlags.NonPublic|BindingFlags.Static).Invoke(null,args);
 }
 static void Main(){
  var id=new byte[16];var key=Enumerable.Range(0,16).Select(x=>(byte)x).ToArray();
  var target=(byte[])Invoke("WireKey",key);
  if(target[0]!=3||target[15]!=12)throw new Exception();
  using(var m=new MemoryStream())using(var w=new BinaryWriter(m)){
   w.Write((ushort)0x3be4);w.Write(id);w.Write(target);w.Write((ushort)1);w.Write(id);
   w.Write(new byte[]{3,9,1,0,255,1,3,1,0,254,8,8,8,8,8,1,0,253});w.Write((ushort)4662);
   var b=m.ToArray();
   if(((List<IPEndPoint>)Invoke("ParseKad",b,target,id)).Single().Port!=4662)throw new Exception();
   b[b.Length-7]=10;
   if(((List<IPEndPoint>)Invoke("ParseKad",b,target,id)).Count!=0)throw new Exception();
   b[b.Length-7]=8;b[18]^=1;
   if(((List<IPEndPoint>)Invoke("ParseKad",b,target,id)).Count!=0)throw new Exception();
   Console.WriteLine("OK Kad2 packet, private IP and wrong target");
  }
 }
}

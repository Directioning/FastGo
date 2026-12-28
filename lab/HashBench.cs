using System;
using System.Security.Cryptography;
using System.Diagnostics;
class HashBench{
 static void Main(){
  byte[] buf=new byte[131072];new Random(123).NextBytes(buf);
  string expected=null;
  foreach(var h in new HashAlgorithm[]{SHA256.Create(),new SHA256Cng(),new SHA256CryptoServiceProvider()}){
   using(h){
    var sw=Stopwatch.StartNew();
    for(int i=0;i<2048;i++)h.TransformBlock(buf,0,buf.Length,null,0);
    h.TransformFinalBlock(buf,0,0);
    var value=Convert.ToBase64String(h.Hash);
    if(expected!=null&&expected!=value)throw new Exception();
    expected=value;
    Console.WriteLine(h.GetType().Name+" "+sw.ElapsedMilliseconds+"ms");
   }
  }
 }
}

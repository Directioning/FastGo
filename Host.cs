using System;
using System.IO;
using System.Windows.Forms;
using System.Diagnostics;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;
using System.Linq;
class FastGoHost {
 public class Mail{public string url{get;set;} public string kind{get;set;} public string page{get;set;}}
 static string spool=Path.Combine(Application.StartupPath,"inbox");

 static bool WebAddress(string link,out Uri u){return Uri.TryCreate(link,UriKind.Absolute,out u)&&(u.Scheme=="https"||u.Scheme=="http")&&u.UserInfo==""&&!link.Any(Char.IsControl);}
 [STAThread]static void Main(string[] args){
 if(args.Length==1&&args[0]=="--lifetime"){Console.OpenStandardInput().ReadByte();return;}
 if(args.Length==0||args[0]!="chrome-extension://memmfgejnelbjifolhapmjggejbadcfp/")return;
 bool ok=false;string reason="invalid_frame";
 try{
 var reader=new BinaryReader(Console.OpenStandardInput());int len=reader.ReadInt32();
 if(len<1||len>65536)throw new IOException();
 byte[] payload=reader.ReadBytes(len);if(payload.Length!=len)throw new IOException();
 reason="invalid_payload";
 var m=new JavaScriptSerializer().Deserialize<Mail>(Encoding.UTF8.GetString(payload));Uri u;
 reason="invalid_request";
 if(m==null||!WebAddress(m.url,out u)||(m.kind!="file"&&m.kind!="video"))throw new IOException();
 reason="inbox_unavailable";
 Directory.CreateDirectory(spool);
 string p=Path.Combine(spool,Guid.NewGuid().ToString("N"));
 using(var file=new FileStream(p+".tmp",FileMode.CreateNew,FileAccess.Write))file.Write(payload,0,len);
 File.Move(p+".tmp",p+".msg");
 reason="launch_failed";
 try{
 if(!Process.GetProcessesByName("FastGo").Any(x=>x.Id!=Process.GetCurrentProcess().Id)){
 dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application"));
 shell.ShellExecute(Path.Combine(Application.StartupPath,"FastGo.exe"),"",Application.StartupPath,"open",1);}
 }catch{Process.Start(Path.Combine(Application.StartupPath,"FastGo.exe"));}
 reason="receiver_timeout";
 for(int n=0;n<300;n++){
 if(File.Exists(p+".ok")||File.Exists(p+".no"))break;
 Thread.Sleep(100);}
 // Race the receiver with an atomic rename. Never revoke a claimed job.
 if(File.Exists(p+".msg")){
  try{File.Move(p+".msg",p+".expired");File.Delete(p+".expired");}catch(IOException){}
 }
 for(int n=0;n<600&&File.Exists(p+".busy");n++)Thread.Sleep(100);
 ok=File.Exists(p+".ok");
 if(!ok)reason=File.Exists(p+".no")?"rejected":File.Exists(p+".busy")?"receiver_busy":"receiver_timeout";
 File.Delete(p+".ok");File.Delete(p+".no");
 }catch(Exception ex){Trace.TraceWarning(reason+" "+ex.GetType().Name);}
 try{
  var output=new BinaryWriter(Console.OpenStandardOutput());
  var bytes=Encoding.UTF8.GetBytes(ok?"{\"ok\":true}":new JavaScriptSerializer().Serialize(new{ok=false,reason=reason}));
  output.Write(bytes.Length);output.Write(bytes);output.Flush();
 }catch(IOException){Trace.TraceWarning("Native messaging output closed");}
 }
}



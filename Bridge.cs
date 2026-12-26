using System;
using System.IO;
using System.Windows.Forms;
using System.Diagnostics;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;
using System.Linq;
partial class App {
 public class Mail{public string url{get;set;} public string kind{get;set;} public string page{get;set;}}
 static string spool=Path.Combine(Application.StartupPath,"inbox");
 bool receiving;
 void Inbox(){
 if(receiving||!Directory.Exists(spool))return;
 foreach(var f in Directory.GetFiles(spool,"*.msg").Take(3)){
 if(DateTime.UtcNow-File.GetLastWriteTimeUtc(f)>TimeSpan.FromSeconds(14))continue;
 string p=Path.ChangeExtension(f,".busy");try{File.Move(f,p);}catch{continue;}
 string oldText=links.Text;int oldMode=mode.SelectedIndex;int before=jobs.Count;bool ok=false;
 receiving=true;
 try{
 Mail m=json.Deserialize<Mail>(File.ReadAllText(p));Uri u;
 if(!WebAddress(m.url,out u)||m.url.Length>16384||m.url.Contains("\"")||m.url.Contains("\\")||m.url.EndsWith("/.."))throw new IOException();
 links.Text=u.AbsoluteUri;mode.SelectedIndex=m.kind=="file"?1:2;
 Add();var j=jobs.Last();if(m.kind=="video"&&m.page!=null&&WebAddress(m.page,out u))j.sourcePage=u.AbsoluteUri;
 Save();ok=jobs.Count==before+1;
 RestoreMain();
 }catch{if(!ok&&jobs.Count>before){jobs.RemoveAt(before);Rebuild();}}
 finally{links.Text=oldText;mode.SelectedIndex=oldMode;receiving=false;try{File.Move(p,Path.ChangeExtension(p,ok?".ok":".no"));}catch{}}
 }}
}



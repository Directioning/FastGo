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
 static bool IsDownloadLink(string s){
  return !string.IsNullOrEmpty(s)&&s.Length<=16384&&!s.Any(char.IsControl)&&!s.Contains("\"")&&
   (s.StartsWith("magnet:?",StringComparison.OrdinalIgnoreCase)||s.StartsWith("ed2k://|file|",StringComparison.OrdinalIgnoreCase));
 }
 static void SubmitLink(string s){
  if(!IsDownloadLink(s))throw new ArgumentException("Invalid magnet or eD2k link.");
  Directory.CreateDirectory(spool);
  string temp=Path.Combine(spool,Guid.NewGuid().ToString("N")+".tmp");
  File.WriteAllText(temp,new JavaScriptSerializer().Serialize(new Mail{url=s,kind="protocol"}));
  File.Move(temp,Path.ChangeExtension(temp,".msg"));
 }
 bool receiving;
 void Inbox(){
 if(receiving||!Directory.Exists(spool))return;
 string[] pending;
 try{pending=Directory.GetFiles(spool,"*.msg");}
 catch(IOException){return;}catch(UnauthorizedAccessException){return;}
 int claimed=0;
 foreach(var f in pending){
 if(claimed>=3)break;
 try{
  var age=DateTime.UtcNow-File.GetLastWriteTimeUtc(f);
  if(age>=TimeSpan.FromSeconds(30)){
   Guid id;
   if(Guid.TryParseExact(Path.GetFileNameWithoutExtension(f),"N",out id))File.Delete(f);
   continue;
  }
 }catch(IOException){continue;}catch(UnauthorizedAccessException){continue;}
 string p=Path.ChangeExtension(f,".busy");try{File.Move(f,p);}catch{continue;}
 claimed++;
 string oldText=links.Text;int oldMode=mode.SelectedIndex;int before=jobs.Count;bool ok=false;
 receiving=true;
 try{
 Mail m=json.Deserialize<Mail>(File.ReadAllText(p));Uri u;
 if(m.kind=="protocol"){
  File.Delete(p);
  if(!IsDownloadLink(m.url)||SplitLinks(m.url).Length!=1)continue;
  RestoreMain();
  if(MessageBox.Show(this,m.url.Length>400?m.url.Substring(0,400)+"…":m.url,
   english?"Add download?":"添加下载任务？",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)==DialogResult.Yes){
   links.Text=m.url;mode.SelectedIndex=0;Add();
  }
  continue;
 }
 if(!WebAddress(m.url,out u)||m.url.Length>16384||m.url.Contains("\"")||m.url.Contains("\\")||m.url.EndsWith("/.."))throw new IOException();
 links.Text=u.AbsoluteUri;mode.SelectedIndex=m.kind=="file"?1:2;
 Add();if(jobs.Count!=before+1)continue;
 var j=jobs.Last();if(m.kind=="video"&&m.page!=null&&WebAddress(m.page,out u))j.sourcePage=u.AbsoluteUri;
 Save();ok=jobs.Count==before+1;
 RestoreMain();
 }catch{if(!ok&&jobs.Count>before){jobs.RemoveAt(before);Rebuild();}}
 finally{links.Text=oldText;mode.SelectedIndex=oldMode;receiving=false;try{File.Move(p,Path.ChangeExtension(p,ok?".ok":".no"));}catch{}}
 }}
}



using System;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Windows.Forms;
using System.Reflection;
using Microsoft.Win32;
[assembly:AssemblyTitle("卸载 FastGo")]
[assembly:AssemblyVersion("2.0.5.0")]
public class RemoveFastGo {
 static bool Same(string a,string b){return string.Equals(a,b,StringComparison.OrdinalIgnoreCase);}
 static void CheckDir(string path){
  if(Directory.Exists(path)&&(File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)throw new IOException("检测到目录链接，已停止卸载："+path);
 }
 static void Clean(string dir){
  CheckDir(dir);
  if(!File.Exists(Path.Combine(dir,"FastGo.exe"))&&!File.Exists(Path.Combine(dir,"SHA256.txt")))return;
  using(var reader=new StreamReader(Assembly.GetExecutingAssembly().GetManifestResourceStream("files.txt"))){
   string file;
   while((file=reader.ReadLine())!=null){
    string full=Path.GetFullPath(Path.Combine(dir,file));
    if(!full.StartsWith(dir+"\\",StringComparison.OrdinalIgnoreCase))throw new IOException("安装路径异常");
    for(string p=Path.GetDirectoryName(full);!Same(p,dir);p=Path.GetDirectoryName(p))CheckDir(p);
    if(File.Exists(full))File.Delete(full);
   }
  }
  foreach(var name in new[]{@"lt\libtorrent",@"lt\libtorrent-2.1.3.dist-info","lt",@"licenses\sources","licenses","aria2","Extension","Firefox","cache","inbox",""}){
   string p=Path.Combine(dir,name);
   if(Directory.Exists(p)&&!Directory.EnumerateFileSystemEntries(p).Any())Directory.Delete(p,false);
  }
 }
 public static void Remove(string dir,string desktop,string key,bool live){
  CheckDir(Path.GetDirectoryName(dir));CheckDir(dir);
  using(var k=Registry.CurrentUser.OpenSubKey(key)){
   if(k==null||!Same(k.GetValue("InstallLocation") as string,dir))throw new IOException("未找到匹配的安装记录。");
  }
  if(live){
   Registration.RemoveLinks(dir);
   if(!Same(dir,Registration.Home))throw new IOException();
   if(Process.GetProcessesByName("FastGo").Length!=0||Process.GetProcessesByName("FastGoHost").Length!=0)throw new IOException("请从托盘退出 FastGo，等下载组件关闭后重试。");
   foreach(string host in new[]{@"Google\Chrome",@"Microsoft\Edge"}){
    string reg=@"Software\"+host+@"\NativeMessagingHosts\com.fastbox.desktop";
    using(var k=Registry.CurrentUser.OpenSubKey(reg,true)){
     if(k!=null&&Same(k.GetValue("") as string,Path.Combine(dir,"native-host.json")))k.DeleteValue("",false);
    }
   }
   foreach(var backup in Directory.GetDirectories(Path.GetDirectoryName(dir),"previous-*")){
    Guid id;if(Guid.TryParseExact(Path.GetFileName(backup).Substring(9),"N",out id))Clean(backup);
   }
  }
  foreach(string link in new[]{Path.Combine(desktop,"FastGo 2.0.lnk"),Path.Combine(desktop,"FastGo 2.1.lnk"),Path.Combine(desktop,"FastGo 2.2.lnk"),Path.Combine(desktop,"FastGo 2.3.lnk")})
  if(File.Exists(link)){
   dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
   if(Same((string)shell.CreateShortcut(link).TargetPath,Path.Combine(dir,"FastGo.exe")))File.Delete(link);
  }
  Clean(dir);
  Registry.CurrentUser.DeleteSubKey(key,false);
 }
 [STAThread]static int Main(string[] args){
  Application.EnableVisualStyles();
  try{
   if(args.Length==0){
    if(MessageBox.Show("卸载 FastGo 和其安装组件？\r\n\r\n下载文件、未完成的数据、队列和个人设置将保留。浏览器中手动加载的扩展需单独移除。","卸载 FastGo",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return 0;
    string temp=Path.Combine(Path.GetTempPath(),"FastGo-Uninstall-"+Guid.NewGuid().ToString("N")+".exe");
    File.Copy(Application.ExecutablePath,temp);
    Process.Start(new ProcessStartInfo(temp,"--finish "+Process.GetCurrentProcess().Id){WorkingDirectory=Path.GetTempPath()});return 0;
   }
   if(args.Length!=2||args[0]!="--finish"||!Path.GetFileName(Application.ExecutablePath).StartsWith("FastGo-Uninstall-"))return 1;
   try{using(var p=Process.GetProcessById(int.Parse(args[1])))p.WaitForExit(5000);}catch(ArgumentException){}
   Remove(Registration.Home,Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),Registration.Key,true);
   MessageBox.Show("FastGo 已卸载。已保留下载文件、任务记录和设置。","FastGo");return 0;
  }catch(Exception ex){MessageBox.Show(ex.Message,"FastGo 未完成卸载",MessageBoxButtons.OK,MessageBoxIcon.Warning);return 1;}
 }
}

using System;
using System.IO;
using System.Diagnostics;
using Microsoft.Win32;
public static class Registration {
 static string LinkCommand(string dir){return "\""+Path.Combine(dir,"FastGo.exe")+"\" --link \"%1\"";}
 static readonly string[] Schemes={"magnet","ed2k"};
 public static void AddLinks(string dir){
  foreach(string scheme in Schemes){
   using(var existing=Registry.ClassesRoot.OpenSubKey(scheme))
   using(var choice=Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\Shell\Associations\UrlAssociations\"+scheme+@"\UserChoice"))
    if(existing!=null||choice!=null)continue;
   using(var k=Registry.CurrentUser.CreateSubKey(@"Software\Classes\"+scheme)){
    if(k.ValueCount!=0||k.SubKeyCount!=0)continue;
    k.SetValue("","URL:FastGo "+scheme);k.SetValue("URL Protocol","");
    using(var c=k.CreateSubKey(@"shell\open\command"))c.SetValue("",LinkCommand(dir));
   }
  }
 }
 public static void RemoveLinks(string dir){
  foreach(string scheme in Schemes){
   string path=@"Software\Classes\"+scheme;
   using(var k=Registry.CurrentUser.OpenSubKey(path))
   using(var c=Registry.CurrentUser.OpenSubKey(path+@"\shell\open\command")){
    if(k==null||c==null||(string)k.GetValue("")!="URL:FastGo "+scheme||
      !string.Equals(c.GetValue("") as string,LinkCommand(dir),StringComparison.OrdinalIgnoreCase))continue;
   }
   using(var k=Registry.CurrentUser.OpenSubKey(path,true)){
    k.DeleteValue("",false);k.DeleteValue("URL Protocol",false);
    using(var c=k.OpenSubKey(@"shell\open\command",true))c.DeleteValue("",false);
   }
   foreach(var suffix in new[]{@"\shell\open\command",@"\shell\open",@"\shell",""}){
    using(var k=Registry.CurrentUser.OpenSubKey(path+suffix))
     if(k==null||k.ValueCount!=0||k.SubKeyCount!=0)break;
    Registry.CurrentUser.DeleteSubKey(path+suffix,false);
   }
  }
 }
 public const string Key=@"Software\Microsoft\Windows\CurrentVersion\Uninstall\FastGo";
 public static string Home {get{return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Programs","FastGo-2.0","FastGo");}}
 public static void Register(string dir,string key){
  string exe=Path.Combine(dir,"FastGo.exe"),remove=Path.Combine(dir,"Uninstall.exe");
  if(!File.Exists(exe)||!File.Exists(remove))throw new IOException("安装组件不完整");
  var version=FileVersionInfo.GetVersionInfo(exe).FileVersion;
  using(var k=Registry.CurrentUser.CreateSubKey(key)){
   k.SetValue("UninstallString","\""+remove+"\"");
   k.SetValue("DisplayVersion",version);
   k.SetValue("InstallLocation",dir);
   k.SetValue("DisplayIcon","\""+exe+"\",0");
   k.SetValue("Publisher","FastGo");
   k.SetValue("NoModify",1);k.SetValue("NoRepair",1);
   k.SetValue("DisplayName","FastGo 飞速下载器");
  }
 }
}

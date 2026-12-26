using System;
using System.IO;
using System.Diagnostics;
using Microsoft.Win32;
public static class Registration {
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

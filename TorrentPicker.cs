using System;
using System.IO;
using System.Text;
using System.Diagnostics;
using System.Linq;
using System.Drawing;
using System.Windows.Forms;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

static class TorrentPicker {
 internal static string[] Read(string file){
  if(!File.Exists(Job.Engine))throw new FileNotFoundException("请先在工具与设置中安装 BT 组件");
  using(var p=Process.Start(new ProcessStartInfo(Job.Engine,"--no-conf=true --show-files=true -- \""+Path.GetFullPath(file)+"\""){
   UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,StandardOutputEncoding=Encoding.UTF8})){
   var reading=p.StandardOutput.ReadToEndAsync();
   if(!p.WaitForExit(8000)){p.Kill();throw new Exception("读取种子超时");}
   if(p.ExitCode!=0)throw new Exception("无法解析种子文件，请检查文件是否完整");
   var names=Regex.Matches(reading.Result,@"(?m)^[ ]*(\d+)\|(.+?)\r?$").Cast<Match>()
             .Select(m=>m.Groups[1].Value+"  "+m.Groups[2].Value).ToArray();
   if(names.Length==0)throw new Exception("未识别种子文件列表");
   return names;
  }
 }
 public static string Pick(Form app,string file){
  var names=Read(file);if(names.Length==1)return null;
  using(var f=new Form{Text="FastGo · 选择种子内的文件",Icon=app.Icon,StartPosition=FormStartPosition.CenterParent,ClientSize=new Size(610,408),Font=app.Font,FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false}){
   var list=new CheckedListBox{CheckOnClick=true,Left=18,Top=18,Width=574,Height=326,HorizontalScrollbar=true};
   foreach(var name in names)list.Items.Add(name,true);
   var all=new Button{Text="全选 / 清空",Left=18,Top=353,Width=120,Height=36};
   all.Click+=(s,e)=>{bool check=list.CheckedIndices.Count!=names.Length;for(int i=0;i<names.Length;i++)list.SetItemChecked(i,check);};
   f.Controls.AddRange(new Control[]{list,all,new Button{Text="下载所选文件",Left=438,Top=353,Width=154,Height=36,DialogResult=DialogResult.OK}});
   if(f.ShowDialog(app)!=DialogResult.OK||list.CheckedItems.Count==0)throw new OperationCanceledException("已取消添加");
   if(list.CheckedItems.Count==names.Length)return null;
   string ids=string.Join(",",list.CheckedItems.Cast<string>().Select(x=>x.Split(' ')[0]));
   if(ids.Length>14000)throw new Exception("选择的文件过多，请缩小范围或全选");
   return ids;
  }
 }
}

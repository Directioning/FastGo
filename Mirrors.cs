using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using System.Drawing;

partial class App {
 void MirrorOptions(){
  var j=Selected().FirstOrDefault();
  if(j==null||j.quality!="文件"||(j.state!="暂停"&&j.state!="失败"))throw new Exception("请先暂停一个 HTTP 文件任务，或选择失败的文件。");
  if(File.Exists(Path.Combine(j.Temp,"version")))throw new Exception("请将旧版分段任务下载完成，或新建 2.0 任务。");
  using(var f=new Form{Text="FastGo · 镜像来源与文件校验",Icon=Icon,StartPosition=FormStartPosition.CenterParent,ClientSize=new Size(636,365),Font=Font,FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false,MinimizeBox=false}){
   var hash=new TextBox{Left=20,Top=48,Width=596,Text=j.expected??""};
   var links=new TextBox{Left=20,Top=128,Width=596,Height=114,Multiline=true,ScrollBars=ScrollBars.Vertical,Lines=j.mirrors??new string[0]};
   f.Controls.AddRange(new Control[]{
    new Label{Left=20,Top=18,Width=590,Text="发布者提供的 SHA-256（64 位十六进制）"},hash,
    new Label{Left=20,Top=94,Width=590,Text="可选的同一文件镜像，每行一个 HTTP(S) 地址，最多 5 个"},links,
    new Label{Left=20,Top=252,Width=590,Height=53,Text="添加镜像必须提供校验值。支持分段的任务会尝试多个来源，校验通过才保存。清空两项可恢复单一来源。"},
    new Button{Text="保存",Left=497,Top=312,Width=118,Height=36,DialogResult=DialogResult.OK}});
   if(f.ShowDialog(this)!=DialogResult.OK)return;
   var urls=links.Lines.Select(s=>s.Trim()).Where(s=>s!=""&&s!=j.url).Distinct().ToArray();
   string sum=hash.Text.Trim();
   if((urls.Length>0||sum!="")&&!Regex.IsMatch(sum,"^[a-fA-F0-9]{64}$"))throw new Exception("需要发布者提供的完整 SHA-256");
   Uri u;
   if(urls.Length>5||urls.Any(x=>!WebAddress(x,out u)||x.Contains("\"")))throw new Exception("请检查镜像地址和数量");
   if(j.expected!=sum&&File.Exists(Path.Combine(j.Temp,"v2.map"))&&MessageBox.Show(this,"更改校验要求后需要重新下载，确定继续？","FastGo",MessageBoxButtons.YesNo)!=DialogResult.Yes)return;
   j.expected=sum.ToUpperInvariant();j.mirrors=urls;Save();
  }
 }
}
public partial class Job {
 public string expected;
 public string[] mirrors;
 void VerifyExpected(string file){
  if(string.IsNullOrEmpty(expected))return;
  info="正在校验 SHA-256";
  using(var input=File.OpenRead(file))using(var sha=SHA256.Create()){
   var buf=new byte[262144];int n;
   while(!stop&&(n=input.Read(buf,0,buf.Length))>0)sha.TransformBlock(buf,0,n,buf,0);
   if(stop)return;
   sha.TransformFinalBlock(buf,0,0);
   if(!string.Equals(BitConverter.ToString(sha.Hash).Replace("-",""),expected,StringComparison.OrdinalIgnoreCase)){
    string map=Path.Combine(Temp,"v2.map");if(File.Exists(map))File.Delete(map);
    throw new InvalidOperationException("SHA-256 校验失败，未发布文件。请检查来源及校验值后重试。");
   }
  }
 }
}

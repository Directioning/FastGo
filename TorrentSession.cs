using System;
using System.IO;
using System.Diagnostics;
public partial class Job{
 public bool useAriaForMagnet;
 sealed class BtUnavailable:IOException { public BtUnavailable(string reason):base(reason){} }
 void TorrentSession(string output){
  string dir=Path.Combine(rootDir,"lt");
  var si=new ProcessStartInfo(Path.Combine(dir,"python.exe"),"-I -B -X utf8 "+Q(Path.Combine(dir,"engine.py"))+" "+Q(url)+" "+Q(output)+" "+LimitKB()){
   UseShellExecute=false,CreateNoWindow=true,StandardErrorEncoding=System.Text.Encoding.UTF8,RedirectStandardOutput=true,RedirectStandardError=true,RedirectStandardInput=true,WorkingDirectory=dir};
  using(var p=new Process{StartInfo=si}){
   info="正在获取种子信息";canResume=true;
   p.OutputDataReceived+=(sender,e)=>{
    if(e.Data==null)return;
    string[] a=e.Data.Split(' ');long b,t,r;
    if(a.Length!=8||!long.TryParse(a[1],out b)||!long.TryParse(a[2],out t)||!long.TryParse(a[3],out r))return;
    peerStats="LT · 连接 "+a[4]+" · 种子 "+a[5];
    bytes=chunks[0]=b;if(t>0)total=t;rate=r;
    phases[0]=peerStats;
    info=t<=0?"获取元数据":b==0?"等待数据":((double)b/t).ToString("P1");
   };
   p.ErrorDataReceived+=(sender,e)=>{if(!string.IsNullOrWhiteSpace(e.Data))detail=e.Data;};
   try{p.Start();}catch(System.ComponentModel.Win32Exception ex){throw new BtUnavailable("BT 引擎启动失败 · "+ex.Message);}
   p.BeginOutputReadLine();p.BeginErrorReadLine();
   while(!p.WaitForExit(250)){
    if(stop){info="正在保存 BT 进度";p.StandardInput.Close();if(!p.WaitForExit(15000))p.Kill();break;}
   }
   p.WaitForExit();
   if(stop)return;
   string code="0x"+p.ExitCode.ToString("X8");
   if(p.ExitCode==71||code=="0xC0000135"||code=="0xC000007B"||code=="0xC0000139")
    throw new BtUnavailable("BT 组件加载失败 "+code+" "+detail);
   if(p.ExitCode!=0)throw new IOException("BT 引擎退出 "+code+" "+detail);
   if(total<=0||bytes!=total)throw new IOException("BT 完成状态异常 · "+bytes+" / "+total+" 字节");
   rate=0;
  }
 }
}

using System;
using System.IO;
using System.Diagnostics;
public partial class Job{
 public bool useAriaForMagnet;
 public bool btMultiPort;
 sealed class BtUnavailable:IOException { public BtUnavailable(string reason):base(reason){} }
 void TorrentSession(string output){
  int sent=LimitKB();
  string dir=Path.Combine(rootDir,"lt");
  var si=new ProcessStartInfo(Path.Combine(dir,"python.exe"),"-I -B -X utf8 "+Q(Path.Combine(dir,"engine.py"))+" "+Q(url)+" "+Q(output)+" "+sent){
   UseShellExecute=false,CreateNoWindow=true,StandardErrorEncoding=System.Text.Encoding.UTF8,RedirectStandardOutput=true,RedirectStandardError=true,RedirectStandardInput=true,WorkingDirectory=dir};
  si.EnvironmentVariables.Remove("FASTGO_BT_MIRROR");
  si.EnvironmentVariables.Remove("FASTGO_BT_MULTIPORT");
  if(btMultiPort)si.EnvironmentVariables["FASTGO_BT_MULTIPORT"]="1";
  if(mirrors!=null&&mirrors.Length==1)si.EnvironmentVariables["FASTGO_BT_MIRROR"]=mirrors[0];
  using(var p=new Process{StartInfo=si}){
   info="正在获取种子信息";canResume=true;
   int recoveries=0;string web="";
   p.OutputDataReceived+=(sender,e)=>{
    if(e.Data==null)return;
    string[] a=e.Data.Split(' ');long b,t,r;
    if(a.Length==2&&a[0]=="WEB"){
     web=a[1]=="ACTIVE"?" · HTTP 传输":a[1]=="SKIP"?" · 镜像不适用":" · 镜像待命";return;
    }
    if(a.Length==2&&a[0]=="RECOVER"){int.TryParse(a[1],out recoveries);return;}
    if((a.Length!=8&&a.Length!=9)||!long.TryParse(a[1],out b)||!long.TryParse(a[2],out t)||!long.TryParse(a[3],out r))return;
    peerStats="LT · 连接 "+a[4]+(a.Length==9?" · 传输 "+a[8]:"")+" · 种子 "+a[5]+web+(recoveries>0?" · 重连 "+recoveries:"");
    bytes=chunks[0]=b;if(t>0)total=t;rate=r;
    phases[0]=peerStats;
    info=t<=0?"获取元数据":b==0?"等待数据":((double)b/t).ToString("P1");
   };
   p.ErrorDataReceived+=(sender,e)=>{if(!string.IsNullOrWhiteSpace(e.Data))detail=e.Data;};
   try{p.Start();}catch(System.ComponentModel.Win32Exception ex){throw new BtUnavailable("BT 引擎启动失败 · "+ex.Message);}
   p.BeginOutputReadLine();p.BeginErrorReadLine();
   liveBt=true;
   try{
   while(!p.WaitForExit(250)){
    int next=LimitKB();
    if(!stop&&sent!=next){
     try{
      p.StandardInput.WriteLine("LIMIT "+next);
      p.StandardInput.Flush();
      sent=next;
     }catch(IOException){if(!p.WaitForExit(1000))throw;}
    }
    if(stop){info="正在保存 BT 进度";p.StandardInput.Close();if(!p.WaitForExit(15000))p.Kill();break;}
   }
   }finally{liveBt=false;}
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



using System;
using System.IO;
using System.Diagnostics;
public partial class Job{
 public bool useAriaForMagnet;
 public bool btMultiPort;
 public sealed class BtMessage{
  public int v{get;set;}
  public string @event{get;set;}
  public string[] fields{get;set;}
 }
 public static string[] BtFields(string line){
  if(string.IsNullOrEmpty(line)||line.Length>4096)return null;
  if(line[0]!='{')return line.Split(' ');
  try{
   var message=new System.Web.Script.Serialization.JavaScriptSerializer{MaxJsonLength=4096,RecursionLimit=5}.Deserialize<BtMessage>(line);
   if(message==null||message.v!=1||message.fields==null)return null;
   var fields=message.fields;
   if(message.@event=="progress"&&fields.Length==10)return fields;
   if(fields.Length==1&&(message.@event=="WEB"||message.@event=="RECOVER"||message.@event=="resume"))return new[]{message.@event,fields[0]};
  }catch(Exception){return null;}
  return null;
 }
 [System.Web.Script.Serialization.ScriptIgnore] public volatile long[][] btSources;
 public static long[][] DecodeSources(string sample){
  if(string.IsNullOrEmpty(sample)||sample=="-"||sample.Length>2048)return null;
  string[] lines=sample.Split(';');
  if(lines.Length>12)return null;
  long[][] result=new long[lines.Length][];
  for(int i=0;i<lines.Length;i++){
   string[] parts=lines[i].Split(',');
   if(parts.Length!=6&&parts.Length!=7)return null;
   var row=new long[parts.Length];
   for(int k=0;k<parts.Length;k++)if(!long.TryParse(parts[k],out row[k])||row[k]<0)return null;
   if(row[2]==0||row[5]>1)return null;
   result[i]=row;
  }
  return result;
 }
 sealed class BtUnavailable:IOException { public BtUnavailable(string reason):base(reason){} }
 public static bool ValidProgress(string[] fields,out long b,out long t,out long r){
  b=t=r=0;
  if(fields==null||fields.Length<8||fields.Length>10)return false;
  long value;
  for(int i=0;i<Math.Min(fields.Length,9);i++){
   if(!long.TryParse(fields[i],out value)||value<0)return false;
   if(i==1)b=value;if(i==2)t=value;if(i==3)r=value;
  }
  return b<=t;
 }
 sealed class EngineInterrupted:IOException{public EngineInterrupted(string message):base(message){}}
 void TorrentSession(string output){
  try{RunBtEngine(output,false);}
  catch(EngineInterrupted){
   if(stop)return;
   rate=0;peerStats="";info="BT 引擎意外退出，正在重新校验…";
   for(int i=0;i<10&&!stop;i++)System.Threading.Thread.Sleep(100);
   if(stop)return;
   detail="";
   RunBtEngine(output,true);
  }
 }
 void RunBtEngine(string output,bool restarted){
  if(stop)return;
  bool received=false,complete=false;
  int sent=LimitKB();
  string dir=Path.Combine(rootDir,"lt");
  var si=new ProcessStartInfo(Path.Combine(dir,"python.exe"),"-I -B -X utf8 "+Q(Path.Combine(dir,"engine.py"))+" "+Q(url)+" "+Q(output)+" "+sent){
   UseShellExecute=false,CreateNoWindow=true,StandardErrorEncoding=System.Text.Encoding.UTF8,RedirectStandardOutput=true,RedirectStandardError=true,RedirectStandardInput=true,WorkingDirectory=dir};
  si.EnvironmentVariables["FASTGO_BT_PROTOCOL"]="1";
  si.EnvironmentVariables["FASTGO_BT_TURBO"]=Turbo?"1":"0";
  si.EnvironmentVariables.Remove("FASTGO_BT_MIRROR");
  si.EnvironmentVariables.Remove("FASTGO_BT_MULTIPORT");
  if(btMultiPort)si.EnvironmentVariables["FASTGO_BT_MULTIPORT"]="1";
  if(mirrors!=null&&mirrors.Length==1)si.EnvironmentVariables["FASTGO_BT_MIRROR"]=mirrors[0];
  using(var p=new Process{StartInfo=si}){
   info="正在获取种子信息";canResume=true;
   int recoveries=0;string web="";
   p.OutputDataReceived+=(sender,e)=>{
    if(e.Data==null)return;
    string[] a=BtFields(e.Data);if(a==null)return;long b,t,r;
    if(a.Length==2&&a[0]=="resume"){info="正在恢复已校验分块";return;}
    if(a.Length==2&&a[0]=="WEB"){
     web=a[1]=="ACTIVE"?" · HTTP 传输":a[1]=="SKIP"?" · 镜像不适用":" · 镜像待命";return;
    }
    if(a.Length==2&&a[0]=="RECOVER"){int.TryParse(a[1],out recoveries);return;}
    if(!ValidProgress(a,out b,out t,out r))return;
    received|=b>0;
    complete=t>0&&b==t;
    btSources=a.Length==10?DecodeSources(a[9]):null;
    peerStats=(restarted?"LT 已重启 · 连接 ":"LT · 连接 ")+a[4]+(a.Length>=9?" · 传输 "+a[8]:"")+" · 种子 "+a[5]+web+(recoveries>0?" · 重连 "+recoveries:"");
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
      p.StandardInput.WriteLine("{\"v\":1,\"limit\":"+next+"}");
      p.StandardInput.Flush();
      sent=next;
     }catch(IOException){if(!p.WaitForExit(1000))throw;}
    }
    if(stop){info="正在保存 BT 进度";p.StandardInput.Close();if(!p.WaitForExit(15000))p.Kill();break;}
   }
   }finally{liveBt=false;btSources=null;rate=0;}
   p.WaitForExit();btSources=null;rate=0;
   if(stop)return;
   string code="0x"+p.ExitCode.ToString("X8");
   if(p.ExitCode==71||code=="0xC0000135"||code=="0xC000007B"||code=="0xC0000139")
    throw new BtUnavailable("BT 组件加载失败 "+code+" "+detail);
   // Exit 1 is an engine-reported error, 2 is cancellation, 71 is missing runtime.
   if(!restarted&&received&&!complete&&File.Exists(output+".fastgo.torrent")&&(p.ExitCode<0||p.ExitCode>2))
    throw new EngineInterrupted("BT 引擎意外退出 "+code);
   if(p.ExitCode!=0)throw new IOException("BT 引擎退出 "+code+" "+detail);
   if(!complete||total<=0||bytes!=total)throw new IOException("BT 完成状态异常 · "+bytes+" / "+total+" 字节");
   rate=0;
  }
 }
}






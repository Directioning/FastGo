using System;
using System.IO;
using System.Net;
using System.Text;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Text.RegularExpressions;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Web.Script.Serialization;
public partial class Job{
 public long startTicks;
 public string sourcePage;
 [ScriptIgnore] public NetworkCredential account;
 [ScriptIgnore] public bool External{get{return quality=="eD2k"||quality=="BT"||quality=="FTP"||quality=="FTPS"||quality=="SFTP";}}
 static readonly object locker=new object();
 static string rootDir=AppDomain.CurrentDomain.BaseDirectory;
 public static string Engine{get{return Path.Combine(rootDir,"aria2c.exe");}}
 public static void InstallEngine(){
 lock(locker){
 if(File.Exists(Engine))return;
 string z=Path.GetTempFileName(),tmp=Engine+"."+Guid.NewGuid().ToString("N");
 try{
 using(var web=new WebClient())web.DownloadFile("https://github.com/aria2/aria2/releases/download/release-1.37.0/aria2-1.37.0-win-64bit-build1.zip",z);
 using(var sha=SHA256.Create())using(var fs=File.OpenRead(z))
 if(BitConverter.ToString(sha.ComputeHash(fs)).Replace("-","")!="67D015301EEF0B612191212D564C5BB0A14B5B9C4796B76454276A4D28D9B288")throw new Exception("aria2 校验失败");
 using(var archive=ZipFile.OpenRead(z))archive.Entries.Single(e=>e.Name=="aria2c.exe").ExtractToFile(tmp);
 File.Move(tmp,Engine);
 }finally{File.Delete(z);if(File.Exists(tmp))File.Delete(tmp);}
 }}
 void Ftp(){
 if(account==null)throw new Exception("请右键设置 FTP 账号再继续");
 Uri u=new Uri(url);var b=new UriBuilder(u){Scheme="ftp",Port=u.Port<1?21:u.Port};
 var q=(FtpWebRequest)WebRequest.Create(b.Uri);q.Method=WebRequestMethods.Ftp.DownloadFile;
 q.EnableSsl=quality=="FTPS";q.Credentials=account;q.UsePassive=true;q.KeepAlive=false;q.Proxy=null;q.Timeout=20000;q.ReadWriteTimeout=20000;
 string temp=path+"."+id+".part";bytes=0;
 using(var lease=new RequestLease(this)){
 lease.Track(q);
 using(var r=(FtpWebResponse)q.GetResponse())using(var input=r.GetResponseStream()){
 if(stop)return;
 total=r.ContentLength;
 if(total>0)CheckSpace(path,Math.Max(0,total-(File.Exists(temp)?new FileInfo(temp).Length:0)));
 using(var output=new FileStream(temp,FileMode.OpenOrCreate,FileAccess.Write,FileShare.None)){
 var buf=new byte[65536];int n;phases[0]="正在接收数据…";
 while(!stop&&(n=ReadLimited(input,buf,buf.Length))>0){
 output.Write(buf,0,n);bytes+=n;chunks[0]=bytes;downloaded+=n;info=total>0?((double)bytes/total).ToString("P1"):bytes/1024+" KB";}
 if(stop)return;if(total>=0&&total!=bytes)throw new IOException("FTP 长度不符");
 output.SetLength(bytes);output.Flush(true);
 }}}
 if(stop)return;
 File.Move(temp,path);actual=path;
 }
 static string Q(string s){if(s.IndexOfAny(new[]{'"','\r','\n','\0'})>=0||s.EndsWith("\\"))throw new ArgumentException("非法参数");return "\""+s+"\"";}
 static long Units(string n,string unit){
 double v;double.TryParse(n,System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture,out v);
 return (long)(v*Math.Pow(1024,Math.Max(0," KMGT".IndexOf(unit.Length==0?' ':unit[0]))));}
 public long declaredSize;
 public static string DisplaySize(long n){
 return n>=1073741824?(n/1073741824d).ToString("0.00")+" GiB":n>=1048576?(n/1048576d).ToString("0.00")+" MiB":n+" B";}
 public void RestoreLinkSize(){
 if(quality!="BT"||string.IsNullOrEmpty(url)||!url.StartsWith("magnet:?",StringComparison.OrdinalIgnoreCase))return;
 var m=Regex.Match(url,@"[?&]xl=([0-9]+)(&|$)",RegexOptions.IgnoreCase);
 long value;if(m.Success&&long.TryParse(m.Groups[1].Value,out value)&&value>0){
 declaredSize=value;if(total<=0)total=value;if(state=="排队")info="预计 "+DisplaySize(value);}}
 public void SetEdPath(string folder,System.Collections.Generic.IEnumerable<Job> others){
 string dir=Path.Combine(Path.GetFullPath(folder),"eD2k");
 string name=Path.GetFileName(path);
 string target=Path.Combine(dir,name);
 int count=1;
 while(File.Exists(target)||others.Any(j=>j!=this&&string.Equals(j.path,target,StringComparison.OrdinalIgnoreCase)))
 target=Path.Combine(dir,Path.GetFileNameWithoutExtension(name)+" ("+(count++)+")"+Path.GetExtension(name));
 path=target;
 }
 public static Job MuleLink(string raw){
 if(raw.Length>4096||raw.Any(Char.IsControl)||raw.Contains("\""))throw new Exception("无效的电驴链接");
 var m=Regex.Match(raw,@"^ed2k://\|file\|([^|]+)\|([0-9]+)\|([0-9A-F]{32})\|/$",RegexOptions.IgnoreCase);
 long size;
 if(!m.Success||!long.TryParse(m.Groups[2].Value,out size)||size<=0)throw new Exception("请使用标准 ed2k 文件链接（文件名、大小、32 位哈希）");
 string name=Uri.UnescapeDataString(m.Groups[1].Value);
 if(name.Length>155||name.TrimEnd(' ','.')!=name||Regex.IsMatch(name,@"^(con|aux|prn|nul|lpt\d|com\d)(\.|$)",RegexOptions.IgnoreCase)||name.IndexOfAny(Path.GetInvalidFileNameChars())>=0||name.Trim(' ','.')=="")throw new Exception("电驴文件名无效");
 return new Job{quality="eD2k",url=raw,path=name,total=size,declaredSize=size,info="预计 "+DisplaySize(size)};}
 void ParseAria(string line){
 if(string.IsNullOrWhiteSpace(line))return;
 if(line.Contains("Exception caught while loading DHT routing table")||line.Contains("DHTRoutingTableDeserializer")&&line.Contains("Failed to load DHT routing table"))return;
 if(line.Contains("ERROR")||line.Contains("errorCode")){detail=line;return;}
 var peers=Regex.Match(line,@"CN:(\d+)");
  if(peers.Success){
  var seeds=Regex.Match(line,@"SD:(\d+)");
  peerStats=(useAriaForMagnet?"aria2 · ":"")+"连接 "+peers.Groups[1].Value+" · 种子 "+(seeds.Success?seeds.Groups[1].Value:"—");
 }
 if(peers.Success&&bytes==0){info="寻找节点 · 已连接 "+peers.Groups[1].Value+(declaredSize>0?" · "+DisplaySize(declaredSize):"");phases[0]=info;}
 if(line.Contains("METADATA"))return;
 var m=Regex.Match(line,@"([\d.]+)([KMGT]?)i?B/([\d.]+)([KMGT]?)i?B\((\d+)%\).*?DL:([\d.]+)([KMGT]?)i?B");
 if(!m.Success)return;
 long reported=Units(m.Groups[3].Value,m.Groups[4].Value);if(reported<=0)return;
 bytes=Units(m.Groups[1].Value,m.Groups[2].Value);total=reported;if(bytes==0){rate=0;info="等待数据 · "+peerStats;phases[0]=info;return;}
 rate=Units(m.Groups[6].Value,m.Groups[7].Value);chunks[0]=bytes;info=m.Groups[5].Value+"%";phases[0]="BT · "+peerStats;
 }
 void Transfer(){
 chunks=new long[1];phases=new[]{"正在连接…"};total=-1;bytes=0;canResume=false;
 if(quality=="FTP"||quality=="FTPS"){Ftp();return;}
 bool bt=quality=="BT";
 Process lifetime=null;string route=null; string exe,args,partial=path+"."+id+".part",batch=null;
 if(bt){
 total=declaredSize>0?declaredSize:-1;info="检查 BT 组件…";if(stop)return;
 string output=Path.Combine(Path.GetDirectoryName(path),id);Directory.CreateDirectory(output);actual=output;
 string src=url;
 bool magnet=src.StartsWith("magnet:?",StringComparison.OrdinalIgnoreCase);
 bool cached=File.Exists(output+".fastgo.torrent");
 bool fresh=!Directory.EnumerateFileSystemEntries(output).Any();
 bool whole=string.IsNullOrWhiteSpace(btFiles);
 bool torrent=whole&&(File.Exists(src)||src.StartsWith("http://",StringComparison.OrdinalIgnoreCase)||src.StartsWith("https://",StringComparison.OrdinalIgnoreCase));
 if(!useAriaForMagnet&&whole&&(cached||(Turbo&&fresh&&(magnet||torrent)))){
    if(declaredSize>0&&!Directory.EnumerateFileSystemEntries(output).Any())CheckSpace(output,declaredSize);
    try{
     if(!File.Exists(Path.Combine(rootDir,"lt","engine.py")))throw new BtUnavailable("BT 引擎脚本缺失");
     TorrentSession(output);return;
    }catch(BtUnavailable ex){
     if(stop)return;
     if(Directory.EnumerateFileSystemEntries(output).Any()||File.Exists(output+".fastgo.torrent"))
      throw new IOException("已保留 BT 进度，请修复安装 · "+ex.Message);
     useAriaForMagnet=true;detail="";peerStats=info="BT 组件不可用，已切换 aria2";
    }
 }
 InstallEngine();if(stop)return;
 if(!url.StartsWith("magnet:",StringComparison.OrdinalIgnoreCase)&&!url.StartsWith("http://")&&!url.StartsWith("https://")&&!File.Exists(url))throw new Exception("找不到种子文件");
 string cache=Path.Combine(rootDir,"cache");Directory.CreateDirectory(cache);
 // Bootstrap fresh DHT tables. Keep explicit trackers and torrent files untouched.
 bool bareMagnet=src.StartsWith("magnet:?",StringComparison.OrdinalIgnoreCase)
     && !Regex.IsMatch(src,@"[?&]tr(?:\.\d+)?=[^&]+",RegexOptions.IgnoreCase);
 string discovery=bareMagnet
     ? "--dht-entry-point=router.bittorrent.com:6881 --bt-tracker=udp://tracker.opentrackr.org:1337/announce,udp://open.stealth.si:80/announce,http://tracker.opentrackr.org:1337/announce "
     : "";
 route=Path.Combine(cache,id+".dht");
 string bootstrap=Path.Combine(cache,"dht.dat");
 if(!File.Exists(route)&&File.Exists(bootstrap))try{File.Copy(bootstrap,route);}catch(IOException){}
 string policy=Turbo?"":"--disk-cache=8M --bt-max-peers=40 ";

 if(!string.IsNullOrWhiteSpace(btFiles)&&Regex.IsMatch(btFiles,@"^\d+(,\d+)*$"))policy+="--select-file="+btFiles+" ";
 args=policy+discovery+"--enable-dht=true --enable-peer-exchange=true --dht-file-path="+Q(route)+" --no-conf=true --seed-time=0 --enable-color=false --summary-interval=1 --show-console-readout=true --allow-overwrite=false --file-allocation=none --bt-enable-lpd=false --dir="+Q(output)+" "+(LimitKB()>0?"--max-download-limit="+LimitKB()+"K ":"")+"-- "+Q(src);
 exe=Engine;info="正在获取种子信息"+(declaredSize>0?" · "+DisplaySize(declaredSize):"…");canResume=true;
 }else{
 Uri u=new Uri(url);
 if(!Regex.IsMatch(u.UserInfo,@"^[a-zA-Z0-9_][a-zA-Z0-9_.-]*$")||!Regex.IsMatch(u.Host,@"^[a-zA-Z0-9][a-zA-Z0-9.-]*$"))throw new Exception("格式 sftp://用户名@主机/文件");
 string remote=Uri.UnescapeDataString(u.AbsolutePath);
 if(remote.IndexOfAny(new[]{'\n','\r','"','\\','\0','*','?','[',']'})>=0)throw new Exception("SFTP 路径含不支持字符");
 exe=Path.Combine(Environment.SystemDirectory,@"OpenSSH\sftp.exe");
 if(!File.Exists(exe))throw new Exception("请在 Windows 可选功能中安装 OpenSSH 客户端");
 batch=Path.GetTempFileName();File.WriteAllText(batch,"get "+Q(remote)+" "+Q(partial.Replace('\\','/'))+"\n",new UTF8Encoding(false));
 args="-oBatchMode=yes -oStrictHostKeyChecking=yes -oConnectTimeout=20 -P "+(u.Port<1?22:u.Port)+" "+(LimitKB()>0?"-l "+(LimitKB()*8L)+" ":"")+"-b "+Q(batch)+" "+u.UserInfo+"@"+u.Host;
 }
 try{
 if(bt){
  if(declaredSize>0&&!Directory.EnumerateFileSystemEntries(actual).Any()&&string.IsNullOrEmpty(btFiles))CheckSpace(actual,declaredSize);
  lifetime=Process.Start(new ProcessStartInfo(Path.Combine(rootDir,"FastGoHost.exe"),"--lifetime"){UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true});
  args="--stop-with-process="+lifetime.Id+" "+args;
 }
 var si=new ProcessStartInfo(exe,args){UseShellExecute=false,CreateNoWindow=true,RedirectStandardError=true,RedirectStandardOutput=true};
 using(var p=new Process{StartInfo=si}){
 p.OutputDataReceived+=(sender,ev)=>{if(bt)ParseAria(ev.Data);};p.ErrorDataReceived+=(sender,ev)=>{if(bt)ParseAria(ev.Data);else if(ev.Data!=null)detail=ev.Data;};
 p.Start();p.BeginOutputReadLine();p.BeginErrorReadLine();
 while(!p.WaitForExit(350)){
 if(stop){
 if(bt){info="正在保存 BT 进度";lifetime.StandardInput.Close();p.WaitForExit(10000);}
 try{if(!p.HasExited)p.Kill();}catch(InvalidOperationException){}break;}
 if(bt&&bytes==0&&p.StartTime.AddSeconds(45)<DateTime.Now)phases[0]="等待来源 · "+peerStats+" · 可检查网络或 Tracker";if(!bt&&File.Exists(partial)){long size=new FileInfo(partial).Length;downloaded+=Math.Max(0,size-bytes);chunks[0]=bytes=size;info=size/1024+" KB";}
 }
 p.WaitForExit();if(stop)return;
 if(p.ExitCode!=0)throw new Exception(string.IsNullOrEmpty(detail)?quality+" 退出码 "+p.ExitCode:detail);
 }
 if(!bt){File.Move(partial,path);actual=path;}
 else{
 var received=Directory.GetFiles(actual,"*",SearchOption.AllDirectories).Where(f=>!f.EndsWith(".aria2",StringComparison.OrdinalIgnoreCase)&&!Regex.IsMatch(Path.GetFileName(f),@"^[0-9a-f]{40}\.torrent$",RegexOptions.IgnoreCase)).ToArray();
 if(received.Length==0)throw new Exception("未收到 BT 文件");
 total=bytes=received.Sum(f=>new FileInfo(f).Length);detail="";}
  }finally{
  if(lifetime!=null){try{lifetime.StandardInput.Close();lifetime.WaitForExit(1500);}finally{lifetime.Dispose();}}
  if(route!=null&&File.Exists(route))try{lock(locker){File.Copy(route,Path.Combine(Path.GetDirectoryName(route),"dht.dat"),true);}}catch(IOException){}
  if(batch!=null)File.Delete(batch);
 }
 }
 void ExecuteJob(){
 if(quality=="eD2k")new Donkey(this).Run();else if(External)Transfer();else if(quality=="文件")FileDownload();else Video();
 }
 void WithRetry(){
 for(int pass=0;;pass++){
 try{ExecuteJob();return;}
 catch(Exception ex){
 var we=ex.GetBaseException() as WebException;
 var response=we==null?null:we.Response as HttpWebResponse;
 bool expired=(response!=null&&new[]{401,403,404,410}.Contains((int)response.StatusCode))||Regex.IsMatch(ex.Message+" "+detail,@"403|410|expired|过期",RegexOptions.IgnoreCase);
 if(stop||External||!expired||pass>=1)throw;
 if(quality!="文件"&&!string.IsNullOrEmpty(sourcePage))url=sourcePage;
 if(quality=="文件"){
 var address=new Uri(url);
 if(address.Host=="huggingface.co"&&address.AbsolutePath.Contains("/resolve/")&&address.Query=="")url=address.GetLeftPart(UriPartial.Path)+"?download=true";
 }
 if(quality=="文件"&&Regex.IsMatch(new Uri(url).Host,@"(^|\.)(githubusercontent\.com|cloudfront\.net)$")&&url.Contains("?"))throw new Exception("直链可能过期，请右键更新下载地址");
 info="重新请求原始地址…";Thread.Sleep(1500);if(stop)return;
 }
 }}
}








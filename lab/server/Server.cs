using System;
using System.Windows.Forms;
using System.Net;
using System.Net.NetworkInformation;
using System.Drawing;
using System.Linq;
using System.IO;
using System.IO.Compression;
using System.Diagnostics;
using System.Reflection;
using System.Threading.Tasks;
[assembly:AssemblyVersion("1.5.0.0")]
[assembly:AssemblyProduct("FastGo Benchmark Server")]
class Server:Form{
 static string root;
 static Process Launch(string args,Action<string> log){
  var si=new ProcessStartInfo(Path.Combine(root,@"runtime\python.exe"),"-I -B -X utf8 runtime\\service.py "+args){WorkingDirectory=root,CreateNoWindow=true,UseShellExecute=false,RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true,StandardOutputEncoding=System.Text.Encoding.UTF8,StandardErrorEncoding=System.Text.Encoding.UTF8};
  var p=new Process{StartInfo=si};
  p.OutputDataReceived+=(s,e)=>{if(e.Data!=null)log(e.Data);};
  p.ErrorDataReceived+=(s,e)=>{if(e.Data!=null&&!e.Data.Contains("DeprecationWarning")&&!e.Data.StartsWith("  "))log("ERR "+e.Data);};
  p.Start();p.BeginOutputReadLine();p.BeginErrorReadLine();return p;
 }
 static void Extract(){
  root=Path.Combine(Path.GetTempPath(),"FastGoLab-"+Guid.NewGuid().ToString("N"));
  Directory.CreateDirectory(root);
  using(var z=new ZipArchive(Assembly.GetExecutingAssembly().GetManifestResourceStream("runtime.zip")))z.ExtractToDirectory(root);
 }
 static void Stop(Process p){
  if(p==null)return;
  if(!p.HasExited){p.StandardInput.Close();if(!p.WaitForExit(3500))p.Kill();}
  p.WaitForExit();p.Dispose();
 }
 [STAThread]static int Main(string[] args){
  Application.EnableVisualStyles();
  bool test=args.Length>0&&args[0]=="--test";
  try{
   Extract();
   if(test){
    var p=Launch("127.0.0.1 127.0.0.1 16 4 0 0 127.0.0.1 "+(args.Length>1&&args[1]=="4"?"4":"1"),Console.WriteLine);
    try{Console.ReadLine();}finally{Stop(p);}return 0;
   }
   using(var ui=new Server()){Application.Run(ui);}return 0;
  }catch(Exception e){if(test)Console.WriteLine(e);else MessageBox.Show(e.Message,"FastGo Server");return 1;}
  finally{try{if(root!=null&&Directory.Exists(root)&&!new DirectoryInfo(root).Attributes.HasFlag(FileAttributes.ReparsePoint))Directory.Delete(root,true);}catch{}}
 }
 ComboBox ip=new ComboBox(),size=new ComboBox();
 TextBox external=new TextBox(),client=new TextBox{Text=""},pin=new TextBox{ReadOnly=true};
 NumericUpDown nodes=new NumericUpDown{Minimum=1,Maximum=4,Value=1},delay=new NumericUpDown{Maximum=2000},limit=new NumericUpDown{Maximum=1000};
 Button start,copy,all;Label status,meter;
 ListBox links=new ListBox{HorizontalScrollbar=true,IntegralHeight=false};
 Process worker;int generation;
 Color ink=Color.FromArgb(19,36,68);
 T Put<T>(T c,int x,int y,int w,int h)where T:Control{c.SetBounds(x,y,w,h);Controls.Add(c);return c;}
 Label L(string s,int x,int y,int w){return Put(new Label{Text=s,TextAlign=ContentAlignment.MiddleLeft},x,y,w,26);}
 Button B(string s,int x,int y,int w,Action action){
  var b=Put(new Button{Text=s,FlatStyle=FlatStyle.Flat,BackColor=Color.FromArgb(42,80,220),ForeColor=Color.White},x,y,w,37);
  b.FlatAppearance.BorderSize=0;b.Click+=(o,e)=>action();return b;
 }
 Server(){
  Font=new Font("Microsoft YaHei UI",9.5f);AutoScaleMode=AutoScaleMode.Dpi;AutoScaleDimensions=new SizeF(96,96);
  Text="FastGo · 公网测速服务 1.5";ClientSize=new Size(800,610);FormBorderStyle=FormBorderStyle.FixedSingle;MaximizeBox=false;StartPosition=FormStartPosition.CenterScreen;
  BackColor=Color.FromArgb(244,247,253);ForeColor=ink;Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
  var title=Put(new Label{Text="    FastGo    /    公网测速服务      ·      WAN",BackColor=ink,ForeColor=Color.White,Font=new Font(Font.FontFamily,15,FontStyle.Bold),TextAlign=ContentAlignment.MiddleLeft},0,0,800,68);
  L("服务端网卡地址",24,83,210);L("客户端出口公网 IPv4",257,83,200);L("测试大小 (MiB)",480,83,140);
  Put(ip,24,113,213,30);ip.DropDownStyle=ComboBoxStyle.DropDownList;
  foreach(var nic in NetworkInterface.GetAllNetworkInterfaces().Where(n=>n.OperationalStatus==OperationalStatus.Up).OrderByDescending(n=>n.NetworkInterfaceType==NetworkInterfaceType.Ethernet))
   foreach(var u in nic.GetIPProperties().UnicastAddresses)if(Private(u.Address))ip.Items.Add(u.Address.ToString());
  if(ip.Items.Count>0)ip.SelectedIndex=0;
  Put(client,257,113,204,30);Put(size,480,113,122,30);size.DropDownStyle=ComboBoxStyle.DropDownList;
  size.Items.AddRange(new object[]{"64","256","512","1024","2048"});size.SelectedIndex=1;
  start=B("启动服务",622,108,154,Toggle);
  L("BT 节点数",24,158,120);Put(nodes,24,187,110,27);
  L("响应延迟 (ms)",154,158,142);Put(delay,154,187,126,27);
  L("限速 (MiB/s) · 0 不限",300,158,200);Put(limit,300,187,150,27);
  L("专线出口公网 IPv4 · 手动停止",472,158,304);Put(external,472,187,304,30);
  meter=Put(new Label{Text="    0.00 MiB/s      ·      0 个连接      ·      已发送 0 MiB",Font=new Font(Font.FontFamily,12,FontStyle.Bold),TextAlign=ContentAlignment.MiddleLeft,BackColor=Color.FromArgb(213,247,239)},24,235,752,50);
  L("测速地址 · 双击复制",24,302,250);
  copy=B("复制选中",512,296,120,()=>Copy(false));all=B("复制全部",646,296,130,()=>Copy(true));
  Put(links,24,344,752,174);links.DoubleClick+=(s,e)=>Copy(false);
  L("TLS 指纹",24,528,86);Put(pin,110,529,666,28);pin.Font=new Font("Consolas",9);
  status=L("请选择服务器地址，核对客户端 IP 后启动。首次启动会生成测试文件。",24,569,752);status.AutoEllipsis=true;
  FormClosing+=(s,e)=>Shutdown();
 }
 static bool Private(IPAddress a){if(a==null)return false;var b=a.GetAddressBytes();return b.Length==4&&(b[0]==10||b[0]==172&&b[1]>=16&&b[1]<32||b[0]==192&&b[1]==168);}
 void Copy(bool every){
  if(links.SelectedIndex<0)return;
  try{Clipboard.SetText(every?string.Join(Environment.NewLine,links.Items.Cast<string>()):links.SelectedItem.ToString());status.Text="已复制。各协议请分开测试，避免带宽竞争。";}catch(Exception ex){status.Text=ex.Message;}
 }
 void ControlsOn(bool on){foreach(Control c in new Control[]{ip,size,client,external,nodes,limit,delay})c.Enabled=on;start.Text=on?"启动服务":"停止服务";}
 void Shutdown(){generation++;var old=worker;worker=null;Stop(old);ControlsOn(true);links.Items.Clear();status.Text="服务已停止";meter.Text="    0.00 MiB/s     ·     已停止";}
 void Toggle(){
  if(worker!=null){Shutdown();return;}
  IPAddress addr;
  if(ip.SelectedIndex<0||!IPAddress.TryParse(client.Text.Trim(),out addr)||addr.AddressFamily!=System.Net.Sockets.AddressFamily.InterNetwork||Private(addr)||IPAddress.IsLoopback(addr)){status.Text="请选择有效网卡，并填写公网客户端 IPv4 地址。";return;}
  IPAddress wan;if(!IPAddress.TryParse(external.Text.Trim(),out wan)||wan.AddressFamily!=System.Net.Sockets.AddressFamily.InterNetwork||Private(wan)||IPAddress.IsLoopback(wan)){status.Text="请填写服务器公网 IPv4";return;}pin.Clear();int token=++generation;string error="";
  ControlsOn(false);status.Text="正在校验测试文件和启动服务，请稍候…";
  try{
   worker=Launch(string.Join(" ",ip.Text,addr.ToString(),size.Text,4,delay.Value,limit.Value,wan.ToString(),nodes.Value),line=>{
    if(IsDisposed||token!=generation)return;
    try{BeginInvoke(new Action(()=>{
     if(token!=generation)return;
     if(line.StartsWith("LINK ")){links.Items.Add(line.Substring(5));links.SelectedIndex=0;}
     if(line.StartsWith("PIN "))pin.Text=line.Substring(4);
     if(line.StartsWith("ERR "))error=line.Substring(4);
     if(line=="READY")status.Text="服务已启动 · eD2k 固定 4 来源 · BT TCP 18910"+(nodes.Value>1?"–"+(18909+nodes.Value):"")+" · 手动停止";
     if(line.StartsWith("METER ")){var v=line.Split(' ');meter.Text="    "+v[1]+" MiB/s     ·     "+v[2]+" 个连接     ·     已发送 "+v[3]+" MiB";}
    }));}catch(InvalidOperationException){}
   });
   var p=worker;
   Task.Run(()=>{try{p.WaitForExit();if(token==generation)BeginInvoke(new Action(()=>{if(token==generation){Shutdown();status.Text="服务已停止。请检查客户端公网 IP 和端口。"+error;}}));}catch(InvalidOperationException){}});
  }catch(Exception ex){Shutdown();status.Text=ex.Message;}
 }
}







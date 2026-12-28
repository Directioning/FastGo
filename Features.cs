using System;
using System.IO;
using System.Net;
using System.Linq;
using System.Windows.Forms;
using System.Drawing;
using System.Diagnostics;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
partial class App {
 static bool night;
 static Color PanelColor{get{return night?Color.FromArgb(33,41,56):Color.White;}}
 static Color Sheet{get{return night?Color.FromArgb(21,27,39):Color.FromArgb(243,246,251);}}
 static Color Field{get{return night?Color.FromArgb(49,60,81):Color.FromArgb(244,247,252);}}
 string prefs=Path.Combine(Application.StartupPath,"theme.dark");
 bool watching,armed,working;

 DateTime deadline=DateTime.MaxValue;
 Label power=new Label{TextAlign=ContentAlignment.MiddleCenter,ForeColor=Color.Firebrick};
 Graph graph=new Graph();
 DateTime schedule;
 class Graph:Control {
 readonly Queue<float> values=new Queue<float>();int idleSamples;
 public Graph(){DoubleBuffered=true;}
 public void Record(double speed){if(!Visible||FindForm().WindowState==FormWindowState.Minimized)return;if(speed>0)idleSamples=0;else if(idleSamples>=120)return;else idleSamples++;values.Enqueue((float)(speed/1048576));while(values.Count>120)values.Dequeue();Invalidate();}
 protected override void OnPaint(PaintEventArgs e){
 var g=e.Graphics;g.Clear(Navy);float peak=values.Count==0?0:values.Max();
 int n=0;var points=values.Select(v=>new PointF(2+(120-values.Count+n++)*(Width-5)/119f,Height-4-v/Math.Max(.01f,peak)*(Height-28))).ToArray();
 if(points.Length>1){
 using(var shade=new System.Drawing.Drawing2D.LinearGradientBrush(ClientRectangle,Color.FromArgb(105,Mint),Color.FromArgb(0,Mint),90f))g.FillPolygon(shade,points.Concat(new[]{new PointF(points[points.Length-1].X,Height),new PointF(points[0].X,Height)}).ToArray());
 using(var pen=new Pen(Mint,2))g.DrawLines(pen,points);}
 Txt(g,"↓  "+(values.Count==0?0:values.Last()).ToString("F2")+(english?" MiB/s    Peak ":" MiB/s    峰值 ")+peak.ToString("F2"),Font,Color.White,new Rectangle(3,0,Width,19));
 }}
 void Theme(){
 Ink=night?Color.WhiteSmoke:Color.FromArgb(26,40,65);Muted=night?Color.LightSteelBlue:Color.FromArgb(91,108,135);
 Soft=night?Color.FromArgb(46,70,107):Color.FromArgb(236,242,255);
 Line=night?Color.FromArgb(63,77,100):Color.FromArgb(223,230,241);
 ForeColor=Ink;BackColor=Sheet;
 foreach(Control c in Controls){
 c.BackColor=c==status?Sheet:PanelColor;
 c.ForeColor=c==status?Muted:c==power?Color.IndianRed:c.Text=="移除记录"?Color.IndianRed:Ink;
 }
 foreach(var w in windows.Values)w.Theme(night);
 HeaderStyle();Invalidate(true);}
 void Features(){
 night=File.Exists(prefs);
 Btn("打开种子",747,105,104,Seeds);
 Put(graph,314,14,245,53);Put(power,416,110,262,26);
 power.Click+=(s,e)=>{armed=false;deadline=DateTime.MaxValue;power.Text="";};power.Cursor=Cursors.Hand;
 Theme();}
 void Seeds(){
 using(var f=new OpenFileDialog{Filter="BT 种子|*.torrent",Multiselect=true})if(f.ShowDialog()==DialogResult.OK){
 links.Lines=f.FileNames;Add();}
 }
 void Tools(){
 var menu=new ContextMenuStrip{Font=Font};
 Action<string,Action> item=(name,run)=>menu.Items.Add(Tr(name),null,(s,e)=>Act(run));
 item(english?"主界面语言 · 简体中文":"主界面语言 · English",()=>{opts.English=!english;SetLocale();StoreSettings();});item("下载限速",LimitSettings);
 item(opts.Tray?"关闭托盘常驻（点 × 退出）":"开启托盘常驻（点 × 隐藏）",()=>{opts.Tray=!opts.Tray;StoreSettings();});
 item(opts.Notify?"关闭完成通知":"开启完成通知",()=>{opts.Notify=!opts.Notify;StoreSettings();});
 item("浏览器扩展",()=>Process.Start("explorer.exe","\""+Application.StartupPath+"\\Extension\""));
 item("更新视频组件",Components);
 item(night?"切换浅色模式":"切换深色模式",()=>{night=!night;if(night)File.WriteAllText(prefs,"1");else File.Delete(prefs);Theme();});
 item(watching?"关闭剪贴板下载提示":"开启剪贴板下载提示",ToggleCapture);
 item("定时添加输入框里的任务",()=>{if(links.Text.Trim()=="")throw new Exception("请先填入链接");DateTime d=PickTime();if(d>DateTime.Now){schedule=d;try{Add();}finally{schedule=DateTime.MinValue;}}});
 item(armed?"取消自动关机":"当前队列全部完成后关机",()=>{
 if(armed){armed=false;deadline=DateTime.MaxValue;return;}
 if(jobs.Any(j=>j.state=="暂停"||j.state=="失败"))throw new Exception("请先处理暂停或失败的任务");if(!jobs.Any(j=>j.state=="排队"||j.state=="下载中"||j.state=="定时"))throw new Exception("请先添加下载任务");
 if(MessageBox.Show(this,Tr("全部任务成功后将倒计时 60 秒关机。请先保存其他工作。点击红色提示可取消。"),Tr("仅本次生效"),MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)==DialogResult.Yes){working=true;armed=true;}});
 item("安装 / 检查 BT 组件",InstallBT);
 item("查看当前安装目录",()=>Process.Start("explorer.exe","\""+Application.StartupPath+"\""));
 item("退出 FastGo",()=>{quitting=true;Close();});
 menu.Closed+=(s,e)=>BeginInvoke(new Action(()=>menu.Dispose()));menu.Show(toolsButton,0,toolsButton.Height);}
 async void InstallBT(){
 try{await Task.Run(()=>Job.InstallEngine());MessageBox.Show(Tr("aria2 已就绪"));}catch(Exception ex){MessageBox.Show(Tr(ex.Message));}}
 DateTime PickTime(){
 using(var f=new Form{Text="本地时间 · 到点时请保持程序运行",StartPosition=FormStartPosition.CenterParent,ClientSize=new Size(385,120),Font=Font}){
 var d=new DateTimePicker{Left=18,Top=16,Width=344,Format=DateTimePickerFormat.Custom,CustomFormat="yyyy-MM-dd HH:mm:ss",Value=DateTime.Now.AddMinutes(10)};
 var ok=new Button{Text="确定",Left=255,Top=65,Width=108,Height=36,DialogResult=DialogResult.OK};f.Controls.AddRange(new Control[]{d,ok});
 if(f.ShowDialog(this)!=DialogResult.OK)return DateTime.MinValue;if(d.Value<=DateTime.Now)throw new Exception("请选择未来的时间");return d.Value;}}
 NetworkCredential Account(){
 using(var f=new Form{Text="FTP 登录 · 仅本次运行使用",Font=Font,ClientSize=new Size(410,184),StartPosition=FormStartPosition.CenterParent}){
 var user=new TextBox{Left=96,Top=22,Width=278,Text="anonymous"};var pass=new TextBox{Left=96,Top=61,Width=278,UseSystemPasswordChar=true};
 f.Controls.AddRange(new Control[]{new Label{Left=20,Top=24,Text="用户名",Width=72},user,new Label{Left=20,Top=63,Text="密码",Width=72},pass,new Label{Left=20,Top=99,Width=370,Text="普通 FTP 明文传输，建议使用显式 FTPS。"},new Button{Left=252,Top=131,Width=122,Height=34,Text="确定",DialogResult=DialogResult.OK}});
 if(f.ShowDialog(this)!=DialogResult.OK)throw new Exception("已取消登录");return new NetworkCredential(user.Text,pass.Text);}}
 void ChangeTime(){
 var d=PickTime();if(d==DateTime.MinValue)return;
 foreach(var j in Selected())if(j.state!="完成"&&j.state!="下载中"){j.startTicks=d.Ticks;j.state="定时";j.info=d.ToString("MM-dd HH:mm:ss");}Save();}
 void ReplaceLink(){
 var j=Selected().FirstOrDefault();if(j==null||j.quality=="eD2k"||j.External||j.state=="下载中"||j.state=="完成")throw new Exception("请选择一个暂停或失败的网页 / 文件任务");
 string s=Clipboard.GetText().Trim();Uri u;if(!WebAddress(s,out u))throw new Exception("请先复制新的 HTTP(S) 地址");
 if(MessageBox.Show(this,Tr("使用剪贴板中的地址重新下载？旧分段将保留，不与新地址混用。\n")+u.Host,Tr("更新地址"),MessageBoxButtons.YesNo)!=DialogResult.Yes)return;
 j.url=u.AbsoluteUri;j.mirrors=null;j.expected=null;j.sourcePage=null;j.id=Guid.NewGuid().ToString("N");j.bytes=j.total=0;j.startTicks=0;j.state="排队";Save();}
 static bool WebAddress(string link,out Uri u){return Uri.TryCreate(link,UriKind.Absolute,out u)&&(u.Scheme=="https"||u.Scheme=="http")&&u.UserInfo==""&&!link.Any(Char.IsControl);}
 bool Extra(string raw){
 if(raw.StartsWith("ed2k:",StringComparison.OrdinalIgnoreCase)){
 var mule=Job.MuleLink(raw);
 ConfirmEd();
 mule.SetEdPath(folder.Text,jobs);
 QueueNew(mule);return true;}
 bool online=raw.StartsWith("bturl:https://")||raw.StartsWith("bturl:http://");if(online)raw=raw.Substring(6);
 bool magnet=raw.StartsWith("magnet:?",StringComparison.OrdinalIgnoreCase);
 bool torrent=raw.EndsWith(".torrent",StringComparison.OrdinalIgnoreCase)&&Regex.IsMatch(raw,@"^[a-zA-Z]:\\");
 Uri u=null;bool remote=Uri.TryCreate(raw,UriKind.Absolute,out u)&&new[]{"ftp","ftps","sftp"}.Contains(u.Scheme);
 if(!remote&&!online&&!magnet&&!torrent)return false;
 if(raw.Any(Char.IsControl)||raw.Contains("\""))throw new Exception("地址格式错误");
 if(magnet&&!Regex.IsMatch(raw,@"[?&]xt=urn:btih:([a-f0-9]{40}|[a-z2-7]{32})(&|$)",RegexOptions.IgnoreCase))throw new Exception("需要有效的 BT v1 磁力链接");
 if(torrent&&!File.Exists(raw))throw new Exception("种子文件不存在");
 if(!remote&&!btApproved){
 if(MessageBox.Show(this,Tr("无 Tracker 的磁力链接会使用公共 Tracker。BT 下载会向其他节点公开 IP，并在下载时上传数据。完成后停止做种。全速磁力任务使用 libtorrent，其他任务使用 aria2。继续吗？"),Tr("BT 下载"),MessageBoxButtons.YesNo)!=DialogResult.Yes)throw new Exception("已取消 BT 任务");btApproved=true;}
 var j=new Job{url=raw,threads=(int)threads.Value,quality=remote?u.Scheme.ToUpperInvariant():"BT"};
 string n="磁力任务 "+j.id.Substring(0,8);
 if(magnet){j.RestoreLinkSize();var m=Regex.Match(raw,@"[?&]dn=([^&]+)");if(m.Success)n=Uri.UnescapeDataString(m.Groups[1].Value);}
 if(torrent){n=Path.GetFileName(raw);j.btFiles=TorrentPicker.Pick(this,raw);}if(online)n=Path.GetFileName(u.AbsolutePath);
 if(remote){
 if(u.UserInfo.Contains(":")||u.Scheme!="sftp"&&u.UserInfo!="")throw new Exception("请勿把密码放在地址中，FTP 用户名在弹窗输入");
 if(u.Query!=""||u.Fragment!=""||u.AbsolutePath.EndsWith("/"))throw new Exception("需要完整的单个文件地址");
 n=Uri.UnescapeDataString(u.Segments.Last());
 if(u.Scheme!="sftp")j.account=Account();}
 foreach(char ch in Path.GetInvalidFileNameChars())n=n.Replace(ch,'_');
 n=n.Trim(' ','.');n=ShortFileName(n);
 if(n==""||Regex.IsMatch(n,@"^(con|aux|prn|nul|lpt\d|com\d)(\.|$)",RegexOptions.IgnoreCase))n="file-"+j.id;
 j.path=Path.Combine(Path.GetFullPath(folder.Text),j.quality,n);
 if(File.Exists(j.path)||jobs.Any(x=>x.path.Equals(j.path,StringComparison.OrdinalIgnoreCase)))j.path=Path.Combine(Path.GetDirectoryName(j.path),j.id.Substring(0,6)+"-"+n);
 QueueNew(j);return true;}
 bool btApproved,muleApproved;
 void ConfirmEd(){
 if(muleApproved)return;
 if(MessageBox.Show(this,Tr("FastGo 将连接电驴服务器查询来源，并直接从资源节点下载。服务器和节点可看到你的 IP 和文件标识。本功能不上传文件，不使用代理框。是否继续？"),Tr("电驴下载"),MessageBoxButtons.YesNo,MessageBoxIcon.Information,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)
 throw new Exception("已取消电驴任务");
 muleApproved=true;
 }
 static bool P2P(Job j){return j.quality=="BT"||j.quality=="eD2k";}
 bool Conflict(Job target,bool queue){
  if(!P2P(target))return false;
  string key=LinkKey(target.url);
  return jobs.Any(j=>j!=target&&!j.remove&&P2P(j)&&(j.state=="下载中"||queue&&j.state=="排队")&&LinkKey(j.url)==key);
 }
 void QueueNew(Job j){
 if(Conflict(j,true))throw new Exception("同一资源已在下载或排队，请查看已有任务。");
 if(schedule>DateTime.Now){j.startTicks=schedule.Ticks;j.state="定时";j.info=schedule.ToString("MM-dd HH:mm:ss");}
 jobs.Add(j);Row(j);if(!receiving&&links.Lines.Count(x=>x.Trim()!="")==1&&j.state!="定时")ShowTransfer(j);}
 void Pulse(double speed){
 graph.Record(speed);if(closing)return;
 PollClipboard();
 Inbox();
 if(!armed){power.Text="";return;}
 if(jobs.Count==0||jobs.Any(x=>x.remove||x.state=="失败"||x.state=="暂停")){armed=false;deadline=DateTime.MaxValue;power.Text="已取消自动关机";return;}
 if(jobs.Any(j=>j.state!="完成")){deadline=DateTime.MaxValue;power.Text="完成后关机已开启 · 点击取消";return;}
 if(deadline==DateTime.MaxValue)deadline=DateTime.Now.AddSeconds(60);
 int left=(int)Math.Ceiling((deadline-DateTime.Now).TotalSeconds);
 power.Text=left+" 秒后关机 · 点击取消";
 if(left<=0&&working){armed=false;working=false;deadline=DateTime.MaxValue;Act(()=>Process.Start(Path.Combine(Environment.SystemDirectory,"shutdown.exe"),"/s /t 0"));}}
}


partial class App {
 static readonly Regex Separator=new Regex(
  @"[\r\n]+|(?<![\s,，;；])[ \t,，;；]+(?=(?:https?|ftps?|sftp|ed2k)://|magnet:\?|bturl:https?://|[a-z]:\\|FastBoxVideo:https?://)",
  RegexOptions.IgnoreCase|RegexOptions.CultureInvariant,TimeSpan.FromMilliseconds(250));
 internal static string[] SplitLinks(string text){
  text=Normalize(text);
  return Separator.Split(text.Trim()).Select(v=>v.Trim().Trim('"')).Where(v=>v.Length>0).ToArray();
 }
 internal static string LinkKey(string raw){
  if(string.IsNullOrEmpty(raw))return "";
  if(raw.StartsWith("magnet:?",StringComparison.OrdinalIgnoreCase)){
   var m=Regex.Match(raw,@"[?&]xt=urn:btih:([a-f0-9]{40}|[a-z2-7]{32})(&|$)",RegexOptions.IgnoreCase);
   if(m.Success)return "bt:"+m.Groups[1].Value.ToUpperInvariant();
  }
  if(raw.StartsWith("ed2k:",StringComparison.OrdinalIgnoreCase)){
   var parts=raw.Split('|');if(parts.Length>=5)return "ed:"+parts[4].ToUpperInvariant();
  }
  Uri u;if(WebAddress(raw,out u))return u.Host=="huggingface.co"?u.AbsoluteUri.Replace("/blob/","/resolve/"):u.AbsoluteUri;
  return raw;
 }
 HashSet<string> KnownKeys(){return new HashSet<string>(jobs.Where(j=>!j.remove).Select(j=>LinkKey(j.url)));}
 internal static bool Supported(string raw){
  if(raw.Length>16384||raw.Contains("\"")||raw.Any(Char.IsControl))return false;
  if(raw.StartsWith("magnet:?",StringComparison.OrdinalIgnoreCase))return LinkKey(raw).StartsWith("bt:");
  if(raw.StartsWith("ed2k:",StringComparison.OrdinalIgnoreCase)){
   try{Job.MuleLink(raw);return true;}catch{return false;}
  }
  if(Regex.IsMatch(raw,@"^[a-zA-Z]:\\.*\.torrent$",RegexOptions.IgnoreCase))return true;
  if(raw.Any(Char.IsWhiteSpace))return false;
  Uri u;
  if(raw.StartsWith("bturl:"))return WebAddress(raw.Substring(6),out u);
  if(WebAddress(raw,out u))return true;
  return Uri.TryCreate(raw,UriKind.Absolute,out u)&&new[]{"ftp","ftps","sftp"}.Contains(u.Scheme)
   &&u.Host!=""&&u.Query==""&&u.Fragment==""&&!u.AbsolutePath.EndsWith("/")
   &&(u.UserInfo==""||u.Scheme=="sftp"&&!u.UserInfo.Contains(":"));
 }
 void AppendLinks(string text){
  var rows=SplitLinks(text);if(rows.Length==0)return;
  links.AppendText((links.TextLength>0?Environment.NewLine:"")+string.Join(Environment.NewLine,rows));
  links.Focus();
 }
 void RetryFailed(){
  var failed=jobs.Where(j=>j.state=="失败"&&!j.remove).ToArray();
  if(failed.Length==0){MessageBox.Show(this,Tr("没有需要重试的失败任务。"),"FastGo");return;}
  if(failed.Any(j=>j.quality=="eD2k"))ConfirmEd();
  foreach(var j in failed)j.state="排队";
  Save();
 }
 [System.Runtime.InteropServices.DllImport("user32.dll")]
 static extern uint GetClipboardSequenceNumber();
 [System.Runtime.InteropServices.DllImport("user32.dll")]
 static extern IntPtr GetClipboardOwner();
 uint sequence;
 readonly HashSet<string> notified=new HashSet<string>();
 readonly Queue<string> notifiedOrder=new Queue<string>();
 bool checkedClipboard;
 readonly string captureOff=Path.Combine(Application.StartupPath,"clipboard.off");
 Review prompt;
 Pill capture;
 void SetupCapture(){
  watching=!File.Exists(captureOff);
  capture=new Pill{Font=small,BackColor=PanelColor,ForeColor=Ink};
  capture.Click+=(s,e)=>Act(ToggleCapture);
  Put(capture,865,106,166,30);capture.Anchor=AnchorStyles.Top|AnchorStyles.Right;
  UpdateCapture();
  links.KeyDown+=(s,e)=>{if(e.Control&&e.KeyCode==Keys.Enter){e.SuppressKeyPress=true;Act(Add);}};
  foreach(Control c in new Control[]{this,links,list}){
   c.AllowDrop=true;
   c.DragEnter+=(s,e)=>{if(e.Data.GetDataPresent(DataFormats.FileDrop)||e.Data.GetDataPresent(DataFormats.UnicodeText))e.Effect=DragDropEffects.Copy;};
   c.DragDrop+=(s,e)=>Act(()=>{
    var files=e.Data.GetData(DataFormats.FileDrop) as string[];
    AppendLinks(files!=null?string.Join(Environment.NewLine,files.Where(f=>f.EndsWith(".torrent",StringComparison.OrdinalIgnoreCase))):(string)e.Data.GetData(DataFormats.UnicodeText)??"");
   });
  }
  FormClosed+=(s,e)=>{if(prompt!=null)prompt.Close();};
 }
 void ToggleCapture(){
  if(watching)File.WriteAllText(captureOff,"1");else File.Delete(captureOff);
  watching=!watching;checkedClipboard=false;
  if(!watching&&prompt!=null)prompt.Close();
  UpdateCapture();
 }
 void UpdateCapture(){capture.Text=watching?"剪贴板下载提示  ·  开":"剪贴板下载提示  ·  关";}
 static string Normalize(string text){
  text=text.Replace("\u200b","").Replace("\ufeff","").Replace("\u2060","").Replace("&amp;","&");
  text=Regex.Replace(text,@"(?i)ed2k://%7cfile%7c[^\s]+",m=>Regex.Replace(m.Value,"%7c","|",RegexOptions.IgnoreCase));
  return Regex.Replace(text,@"(?i)(?<=[a-z0-9/|])(?=ed2k://\|file\||magnet:\?xt=)", "\n");
 }
 static string LabelFor(string s){
  if(s.StartsWith("ed2k:",StringComparison.OrdinalIgnoreCase))return "[电驴 eD2k] ";
  if(s.StartsWith("magnet:",StringComparison.OrdinalIgnoreCase)||s.StartsWith("bturl:")||s.EndsWith(".torrent",StringComparison.OrdinalIgnoreCase))return "[BT] ";
  return "";
 }
 [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool AddClipboardFormatListener(IntPtr h);
 [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool RemoveClipboardFormatListener(IntPtr h);
 protected override void OnHandleCreated(EventArgs e){base.OnHandleCreated(e);AddClipboardFormatListener(Handle);}
 protected override void OnHandleDestroyed(EventArgs e){RemoveClipboardFormatListener(Handle);base.OnHandleDestroyed(e);}
 protected override void WndProc(ref Message m){
  base.WndProc(ref m);
  if(m.Msg==0x31D&&watching&&!closing&&IsHandleCreated&&!IsDisposed)
   BeginInvoke(new Action(()=>{if(!closing&&!IsDisposed)PollClipboard();}));
 }
 static readonly Regex embedded=new Regex(@"ed2k://\|file\|[^|\r\n]+\|\d+\|[a-f0-9]{32}\|/|magnet:\?[^\s<>""，。；、）】]+|(?:https?|s?ftp|ftps)://[^\s<>""，。；、）】]+",RegexOptions.IgnoreCase,TimeSpan.FromMilliseconds(250));
 internal static string[] CaptureItems(string text){
  var result=new List<string>();
  foreach(string line in SplitLinks(text)){
   if(Supported(line)&&(!line.StartsWith("magnet:",StringComparison.OrdinalIgnoreCase)||!line.Any(Char.IsWhiteSpace))){result.Add(line);continue;}
   foreach(Match m in embedded.Matches(line)){
    string value=m.Value.TrimEnd('，','。','；','”','》');
    if(Supported(value))result.Add(value);
   }
  }
  return result.ToArray();
 }
 void PollClipboard(){
  if(!watching||!Enabled||receiving||capture==null||closing)return;
  uint current=GetClipboardSequenceNumber();
  if(checkedClipboard&&sequence==current)return;
  try{
   string text="";
   {
    if(Clipboard.ContainsFileDropList())text=string.Join(Environment.NewLine,Clipboard.GetFileDropList().Cast<string>().Where(f=>f.EndsWith(".torrent",StringComparison.OrdinalIgnoreCase)));
    if(text.Length==0&&Clipboard.ContainsText())text=Clipboard.GetText().Trim();
   }
   if(current!=GetClipboardSequenceNumber())return;
   if(text.Length==0||text.Length>1048576)return;
   sequence=current;checkedClipboard=true;
   bool video=text.StartsWith("FastBoxVideo:http");
   if(video)text=text.Substring(13);
   var items=CaptureItems(text);
   if(items.Length==0)return;
   // The clipboard sequence can change even when Windows or another app repeats the same links.
   var keys=items.Select(LinkKey).Distinct().OrderBy(x=>x,StringComparer.Ordinal).ToArray();
   string signature;
   using(var sha=System.Security.Cryptography.SHA256.Create())
    signature=Convert.ToBase64String(sha.ComputeHash(System.Text.Encoding.UTF8.GetBytes(string.Join("\n",keys))));
   if(signature==opts.LastClipboardBatch)return;
   var known=KnownKeys();
   items=items.Where(x=>!known.Contains(LinkKey(x))&&!notified.Contains(LinkKey(x))).ToArray();
   if(items.Length==0)return;
   opts.LastClipboardBatch=signature;
   foreach(var item in items){
    string k=LinkKey(item);
    if(notified.Add(k))notifiedOrder.Enqueue(k);
    if(notifiedOrder.Count>512)notified.Remove(notifiedOrder.Dequeue());
   }
   try{StoreSettings();}catch(IOException){}catch(UnauthorizedAccessException){}
   if(prompt!=null){prompt.Include(items,video);if(prompt.WindowState==FormWindowState.Minimized)prompt.WindowState=FormWindowState.Normal;prompt.BringToFront();return;}
   var box=new Review(this,items,true);
   prompt=box;if(video)box.Video=true;
   box.FormClosed+=(s,e)=>{prompt=null;};
   box.Show();
  }catch(System.Runtime.InteropServices.ExternalException){checkedClipboard=false;}catch(RegexMatchTimeoutException){}
 }
 void AcceptCapture(string[] items,bool video,bool edit){
  RestoreMain();
  if(edit){AppendLinks(string.Join(Environment.NewLine,items));if(video)mode.SelectedIndex=2;return;}
  string draft=links.Text;int previous=mode.SelectedIndex;
  try{
   links.Lines=items;mode.SelectedIndex=video?2:0;
   try{CommitInput();}catch{if(links.TextLength>0)draft+=(draft.Length==0?"":Environment.NewLine)+links.Text;throw;}
  }finally{links.Text=draft;mode.SelectedIndex=previous;}
 }
 sealed class Review:Form {
  readonly App app;
  readonly bool automatic;
  readonly CheckedListBox rows=new CheckedListBox{CheckOnClick=true,HorizontalScrollbar=true,IntegralHeight=false,BorderStyle=BorderStyle.FixedSingle};
  readonly List<string> urls=new List<string>();
  readonly HashSet<string> keys=new HashSet<string>();
  readonly Label summary=new Label{AutoEllipsis=true};
  readonly Pill submit=new Pill{primary=true};
  readonly CheckBox video=new CheckBox{Text="视频模式"};
  int duplicates,existing,selectedCount;
  public bool Video{get{return video.Checked;}set{video.Checked=value;}}
  public string[] Selection{get{return rows.CheckedIndices.Cast<int>().Select(i=>urls[i]).ToArray();}}
  protected override bool ShowWithoutActivation{get{return automatic;}}
  public Review(App owner,string[] input,bool auto){
   app=owner;automatic=auto;
   Text=auto?"FastGo  ·  检测到剪贴板链接，是否下载？":"FastGo  ·  确认批量下载";
   Icon=owner.Icon;Font=owner.Font;BackColor=PanelColor;ForeColor=Ink;
   FormBorderStyle=FormBorderStyle.FixedDialog;MaximizeBox=false;MinimizeBox=false;
   ClientSize=new Size(560,264);StartPosition=FormStartPosition.CenterParent;
   if(auto){
    TopMost=true;StartPosition=FormStartPosition.Manual;
    var area=Screen.FromPoint(Cursor.Position).WorkingArea;
    Location=new Point(Math.Max(area.Left,area.Right-Width-16),Math.Max(area.Top,area.Bottom-Height-16));
   }
   summary.SetBounds(16,13,530,26);Controls.Add(summary);
   rows.SetBounds(16,43,528,121);rows.BackColor=Field;rows.ForeColor=Ink;Controls.Add(rows);
   Controls.Add(new Label{Text="保存到  "+owner.folder.Text,AutoEllipsis=true,ForeColor=Muted,Left=16,Top=174,Width=528,Height=26});
   Action<Button,string,int,int,Action> button=(b,title,x,w,action)=>{
    b.Text=title;b.SetBounds(x,211,w,36);b.Font=owner.small;b.BackColor=PanelColor;b.ForeColor=Ink;
    b.Click+=(s,e)=>action();Controls.Add(b);
   };
   button(new Pill(),"全选 / 清空",16,90,()=>{
    bool check=rows.CheckedItems.Count!=rows.Items.Count;
    for(int i=0;i<rows.Items.Count;i++)rows.SetItemChecked(i,check);
   });
   if(auto){
    video.SetBounds(119,212,94,34);Controls.Add(video);
    button(new Pill(),"填入编辑",232,90,()=>Finish(true));
   }
   var cancel=new Pill();button(cancel,auto?"忽略":"取消",332,80,Close);CancelButton=cancel;
   button(submit,"添加下载",422,122,()=>Finish(false));
   rows.ItemCheck+=(s,e)=>{if(e.CurrentValue!=e.NewValue)selectedCount+=e.NewValue==CheckState.Checked?1:-1;RefreshCount(selectedCount);};
   Include(input,false);
  }
  void RefreshCount(int count){
   summary.Text="识别 "+urls.Count+" 条   ·   合并重复 "+duplicates+" 条   ·   已在列表 "+existing+" 条";
   submit.Text="添加下载 ("+count+")";submit.Enabled=count>0;
  }
  public void Include(string[] items,bool asVideo){
   var known=app.KnownKeys();rows.BeginUpdate();
   try{
    foreach(string url in items){
     string key=LinkKey(url);
     if(!keys.Add(key)){duplicates++;rows.TopIndex=Math.Max(0,urls.FindIndex(x=>LinkKey(x)==key));continue;}
     bool found=known.Contains(key);if(found)existing++;
     urls.Add(url);rows.Items.Add(LabelFor(url)+(found?"[已有]  ":"")+url,!found);
    }
    if(asVideo)Video=true;if(rows.Items.Count>5)rows.TopIndex=rows.Items.Count-1;
   }finally{rows.EndUpdate();}
   RefreshCount(rows.CheckedItems.Count);
  }
  void Finish(bool edit){
   var selected=Selection;if(selected.Length==0||(automatic&&!app.Enabled))return;
   if(!automatic){DialogResult=DialogResult.OK;return;}
   bool asVideo=Video;
   Close();app.Act(()=>app.AcceptCapture(selected,asVideo,edit));
  }
 }
}











using System;
using System.Drawing;
using System.Linq.Expressions;
using System.IO;
using System.Linq;
using System.Net;
using System.Windows.Forms;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Diagnostics;
using System.Text.RegularExpressions;
[assembly:System.Reflection.AssemblyVersion("2.4.0.0")]
[assembly:System.Reflection.AssemblyProduct("FastGo 飞速下载器")]
[assembly:System.Reflection.AssemblyTitle("FastGo 2.4.0")]
partial class App:Form {
 List<Job> jobs=new List<Job>();
 ListView list=new Grid{View=View.Details,FullRowSelect=true,HideSelection=false,ShowItemToolTips=true,BorderStyle=BorderStyle.None};
 TextBox links=new TextBox{Multiline=true,AcceptsReturn=true,MaxLength=1048576,ScrollBars=ScrollBars.Vertical},proxy=new TextBox(),folder=new TextBox{Text=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),"Downloads","FastGo")};
 ComboBox mode=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList};
 NumericUpDown threads=new NumericUpDown{Minimum=1,Maximum=64,Value=8},limit=new NumericUpDown{Minimum=1,Maximum=10,Value=3};
 Label status=new Label();
 string db=Path.Combine(Application.StartupPath,"queue.json");
 JavaScriptSerializer json=new JavaScriptSerializer{MaxJsonLength=67108864};
 static Color Ink=Color.FromArgb(26,40,65),Muted=Color.FromArgb(91,108,135),Blue=Color.FromArgb(45,79,234),Soft=Color.FromArgb(236,242,255),Line=Color.FromArgb(223,230,241);
 static Font Fn(float n,bool bold=false){return new Font("Microsoft YaHei UI",n,bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel);}
 Font small=Fn(13),strong=Fn(14,true);
 class Grid:ListView {public Grid(){DoubleBuffered=true;}}
 static void Round(Graphics g,Color c,int x,int y,int w,int h,int rad){
 if(w<1||h<1)return;
 using(var b=new SolidBrush(c))using(var p=new System.Drawing.Drawing2D.GraphicsPath()){
 int d=Math.Min(Math.Min(w,h),rad*2);if(d<2){g.FillRectangle(b,x,y,w,h);return;}
 p.AddArc(x,y,d,d,180,90);p.AddArc(x+w-d,y,d,d,270,90);p.AddArc(x+w-d,y+h-d,d,d,0,90);p.AddArc(x,y+h-d,d,d,90,90);p.CloseFigure();g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;g.FillPath(b,p);}}
 static void Txt(Graphics g,string s,Font f,Color c,Rectangle r,bool center=false){TextRenderer.DrawText(g,s,f,r,c,TextFormatFlags.VerticalCenter|TextFormatFlags.NoPrefix|TextFormatFlags.EndEllipsis|TextFormatFlags.SingleLine|(center?TextFormatFlags.HorizontalCenter:TextFormatFlags.Left));}
 class Pill:Button{
 public bool primary,hover,darkButton,active;
 public Pill(){SetStyle(ControlStyles.UserPaint|ControlStyles.OptimizedDoubleBuffer,true);FlatStyle=FlatStyle.Flat;FlatAppearance.BorderSize=0;Cursor=Cursors.Hand;BackColor=Color.White;}
 protected override void OnMouseEnter(EventArgs e){base.OnMouseEnter(e);hover=true;Invalidate();}
 protected override void OnMouseLeave(EventArgs e){base.OnMouseLeave(e);hover=false;Invalidate();}
 protected override void OnPaint(PaintEventArgs e){var g=e.Graphics;g.Clear(BackColor);Round(g,darkButton?(active?Mint:hover?Color.FromArgb(60,76,126):HeaderButton):primary?(hover?Color.RoyalBlue:Blue):hover?Soft:Field,0,0,Width,Height,8);Txt(g,english&&Text=="暂停"?"Pause":Tr(Text),Font,darkButton?ForeColor:primary?Color.White:hover?Blue:ForeColor,ClientRectangle,true);if(Focused)ControlPaint.DrawFocusRectangle(g,new Rectangle(3,3,Width-6,Height-6));}}
 void Put(Control c,int x,int y,int w,int h){c.SetBounds(x,y,w,h);Controls.Add(c);}
 void Act(Action a){try{a();}catch(Exception ex){MessageBox.Show(this,Tr(ex.Message),"FastGo");}}
 void Btn(string t,int x,int y,int w,Action a){
 var b=new Pill{Text=t,primary=t.Contains("添加下载"),Font=t.Contains("添加下载")?strong:small,ForeColor=t=="移除记录"?Color.IndianRed:Ink};
 b.Click+=(s,e)=>Act(a);Put(b,x,y,w,b.primary?44:34);if(x>=600)b.Anchor=AnchorStyles.Top|AnchorStyles.Right;}
 Dictionary<string,string> known=new Dictionary<string,string>();
 string Actual(Job j){string p;if(!string.IsNullOrEmpty(j.actual))return j.actual;if(j.id!=null&&known.TryGetValue(j.id,out p))return p;return j.path;}
 void Reveal(){
 var j=Selected().FirstOrDefault();string f=j==null?null:Actual(j);if(f!=null&&Directory.Exists(f)){Process.Start("explorer.exe","\""+f+"\"");return;}
 if(f!=null&&File.Exists(f)){Process.Start("explorer.exe","/select,\""+Path.GetFullPath(f)+"\"");return;}
 string dir=f==null?folder.Text:Path.GetDirectoryName(f);
 if(!Directory.Exists(dir)){MessageBox.Show(Tr("目录不存在或暂时无法访问。\n")+dir);return;}
 Process.Start("explorer.exe","\""+Path.GetFullPath(dir)+"\"");}
 Dictionary<Job,TransferWindow> windows=new Dictionary<Job,TransferWindow>();
 void ShowTransfer(Job j){
 TransferWindow w;
 if(!windows.TryGetValue(j,out w)||w.IsDisposed){
 w=new TransferWindow(j,()=>Actual(j),()=>Pause(j),()=>{if(j.quality=="eD2k")ConfirmEd();});
 windows[j]=w;w.FormClosed+=(s,e)=>windows.Remove(j);w.Theme(night);w.Show(this);
 }else{w.WindowState=FormWindowState.Normal;w.Activate();}
 }
 void Details(){foreach(var j in Selected())ShowTransfer(j);}
 void ResumeJobs(){foreach(var j in Selected())if(j.state=="暂停"||j.state=="失败"||j.state=="定时"){if(j.quality=="eD2k")ConfirmEd();j.state="排队";}}
 void PauseJobs(){foreach(var j in Selected())Pause(j);}
 
 void SetupMenu(){
 var m=new ContextMenuStrip{Font=Font,ShowImageMargin=false};
 Action<string,Action> add=(t,a)=>m.Items.Add(t,null,(s,e)=>Act(a));
 add("打开文件位置",Reveal);add("复制文件路径",()=>Clipboard.SetText(Actual(Selected().First())));add("复制下载链接",()=>Clipboard.SetText(string.Join(Environment.NewLine,Selected().Select(j=>j.url))));
 m.Items.Add(new ToolStripSeparator());add("继续 / 重试",ResumeJobs);add("暂停",PauseJobs);add("任务详情",Details);add("优先下载 / 恢复普通顺序",()=>{foreach(var j in Selected())j.priority=1-j.priority;Save();list.Invalidate();});add("镜像来源与校验…",MirrorOptions);add("查看 SHA-256",HashSelected);add("定时下载",ChangeTime);add("更新下载地址（从剪贴板）",ReplaceLink);add("设置 FTP 账号",()=>{foreach(var j in Selected())if(j.quality=="FTP"||j.quality=="FTPS")j.account=Account();});add("删除",DeleteJobs);
 list.MouseDown+=(s,e)=>{if(e.Button!=MouseButtons.Right)return;var r=list.GetItemAt(e.X,e.Y);if(r==null){list.SelectedIndices.Clear();return;}if(!r.Selected)list.SelectedIndices.Clear();r.Selected=true;r.Focused=true;};
 m.Opening+=(s,e)=>e.Cancel=list.SelectedIndices.Count==0;list.ContextMenuStrip=m;
 list.DoubleClick+=(s,e)=>Act(Reveal);list.KeyDown+=(s,e)=>{if(e.Control&&e.KeyCode==Keys.A)for(int i=0;i<view.Count;i++)list.SelectedIndices.Add(i);if(e.KeyCode==Keys.Enter)Act(Reveal);if(e.KeyCode==Keys.Delete)Act(DeleteJobs);};}
 void Cell(object sender,DrawListViewSubItemEventArgs e){
 var g=e.Graphics;var r=e.Bounds;int x=r.X,y=r.Y,w=r.Width,h=r.Height,cy=y+h/2;var j=(Job)e.Item.Tag;
 var color=j.state=="完成"?Color.FromArgb(4,145,111):j.state=="失败"?Color.Firebrick:j.state=="下载中"?Blue:Muted;
 using(var b=new SolidBrush(e.Item.Selected?Soft:PanelColor))g.FillRectangle(b,r);
 using(var p=new Pen(Line))g.DrawLine(p,x,r.Bottom-1,r.Right,r.Bottom-1);
 string val=e.SubItem.Text;
 if(e.ColumnIndex==0){
 bool file=j.quality=="文件";Round(g,file?Soft:Color.FromArgb(242,238,255),x+12,cy-16,32,32,8);
 Txt(g,file?"↓":j.quality=="BT"?"BT":j.quality=="eD2k"?"ED":j.quality=="音频"?"♫":"▶",strong,file?Blue:Color.FromArgb(110,77,208),new Rectangle(x+12,cy-16,32,32),true);
 bool peers=j.state=="下载中"&&!string.IsNullOrEmpty(j.peerStats);
 Txt(g,(j.priority>0?"↑  ":"")+Path.GetFileName(j.quality=="BT"?j.path:Actual(j)),Font,Ink,new Rectangle(x+52,y,w-60,peers?29:h));if(peers)Txt(g,j.peerStats+(j.quality=="eD2k"?" · 通道 "+j.liveThreads:""),small,Muted,new Rectangle(x+52,y+26,w-60,23));}
 else if(e.ColumnIndex==2){
 Round(g,Color.FromArgb(24,color),x+8,cy-13,70,26,13);Txt(g,Tr(j.state=="完成"?"已完成":j.state),small,color,new Rectangle(x+8,cy-13,70,26),true);}
 else if(e.ColumnIndex==3){
 var match=Regex.Match(val,@"(\d+(?:[.,]\d+)?)\s*%");double v;
 if(match.Success&&double.TryParse(match.Groups[1].Value.Replace(',','.'),System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture,out v)){
 int width=w-88;Round(g,Line,x+12,cy-3,width,6,3);Round(g,color,x+12,cy-3,(int)(width*Math.Min(v,100)/100),6,3);Txt(g,v.ToString("0.#")+"%",small,Ink,new Rectangle(x+w-71,y,68,h),true);}
 else Txt(g,val,small,Muted,new Rectangle(x+10,y,w-20,h));}
 else Txt(g,string.IsNullOrEmpty(val)?"—":Tr(val),small,Muted,new Rectangle(x+10,y,w-14,h));}
 protected override void OnPaint(PaintEventArgs e){
 base.OnPaint(e);var g=e.Graphics;int W=ClientSize.Width,H=ClientSize.Height;
 using(var brush=new SolidBrush(Navy))g.FillRectangle(brush,0,0,W,82);
 g.DrawIcon(mark??Icon,new Rectangle(33,16,50,50));
 using(var title=new Font("Segoe UI",27,FontStyle.Bold,GraphicsUnit.Pixel))Txt(g,"FastGo",title,Color.White,new Rectangle(91,6,131,42));
 Txt(g,Tr("飞速下载器   /   2.4.0"),small,Color.FromArgb(166,192,234),new Rectangle(92,43,175,25));
 Round(g,PanelColor,24,100,W-48,176,16);Round(g,PanelColor,24,292,W-48,H-342,16);
 Round(g,Blue,44,117,4,17,2);Txt(g,Tr("新建下载"),strong,Ink,new Rectangle(56,110,90,30));
 Txt(g,Tr("批量分隔：换行、空格、逗号或分号"),small,Muted,new Rectangle(149,110,270,30));
 foreach(Control c in new Control[]{links,folder,proxy,search}){
  var a=c.Bounds;a.Inflate(10,7);Round(g,c.Focused?Blue:Line,a.X,a.Y,a.Width,a.Height,8);Round(g,PanelColor,a.X+1,a.Y+1,a.Width-2,a.Height-2,7);}
 Txt(g,Tr("保存到"),small,Muted,new Rectangle(44,221,60,36));Txt(g,Tr("代理"),small,Muted,new Rectangle(W-346,221,52,36));
 Txt(g,Tr("分段"),small,Muted,new Rectangle(W-378,180,46,37));Txt(g,Tr("并行"),small,Muted,new Rectangle(W-252,180,48,37));
 using(var pen=new Pen(Muted,1.6f)){g.DrawEllipse(pen,171,312,10,10);g.DrawLine(pen,180,321,185,326);}
 Txt(g,Tr(Job.Turbo?"全速模式":"低占用模式"),small,Muted,new Rectangle(W-152,H-48,120,42),true);
 }
 IEnumerable<Job> Selected(){return list.SelectedIndices.Cast<int>().Where(i=>i>=0&&i<view.Count).Select(i=>view[i]).ToArray();}
 App(){
 Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);Text="FastGo 2.4.0  ·  飞速下载器";Font=Fn(14);DoubleBuffered=true;ResizeRedraw=true;BackColor=Color.FromArgb(243,246,251);ForeColor=Ink;ClientSize=new Size(1080,700);MinimumSize=new Size(1050,650);StartPosition=FormStartPosition.CenterScreen;
 string iconPath=Path.Combine(Application.StartupPath,"FastGo.ico");if(File.Exists(iconPath))mark=new Icon(iconPath,48,48);
 string map=Path.Combine(Application.StartupPath,"locations.json");known=ReadLocations(map);
 InitShell();
 Shown+=(s,e)=>links.Focus();links.BorderStyle=folder.BorderStyle=proxy.BorderStyle=BorderStyle.None;
 Put(links,56,159,524,47);links.Anchor=AnchorStyles.Left|AnchorStyles.Top|AnchorStyles.Right;
 Btn("粘贴",606,166,76,()=>AppendLinks(Clipboard.GetText()));
 mode.Items.AddRange(new object[]{"自动","文件","最佳","2160","1080","720","480","音频"});mode.SelectedIndex=0;
 Put(mode,704,148,216,30);Btn("＋ 添加下载",933,156,101,Add);
 Put(threads,754,186,60,26);Put(limit,874,186,48,26);
 Put(folder,114,229,476,24);folder.Anchor=links.Anchor;
 Btn("选择目录",614,222,92,()=>{using(var d=new FolderBrowserDialog()){if(Directory.Exists(folder.Text))d.SelectedPath=folder.Text;if(d.ShowDialog()==DialogResult.OK)folder.Text=d.SelectedPath;}});
 Put(proxy,790,229,232,24);
 foreach(Control c in new Control[]{mode,threads,limit,proxy})c.Anchor=AnchorStyles.Right|AnchorStyles.Top;
 foreach(Control c in new Control[]{links,folder,proxy}){c.GotFocus+=(s,e)=>Invalidate();c.LostFocus+=(s,e)=>Invalidate();}
 Btn("重试失败项",462,302,104,RetryFailed); Btn("继续 / 重试",  602,302,98,ResumeJobs);Btn("暂停",708,302,62,PauseJobs);Btn("打开文件位置",778,302,102,Reveal);Btn("详情",888,302,54,Details);Btn("移除记录",950,302,84,()=>Act(DeleteJobs));
 list.OwnerDraw=true;list.HeaderStyle=ColumnHeaderStyle.Nonclickable;list.SmallImageList=new ImageList{ImageSize=new Size(1,54)};
 list.DrawColumnHeader+=(s,e)=>{var r=e.Bounds;using(var b=new SolidBrush(Field))e.Graphics.FillRectangle(b,r);r.X+=10;Txt(e.Graphics,Tr(e.Header.Text),small,Muted,r);};
 list.DrawItem+=(s,e)=>{};list.DrawSubItem+=Cell;
 int i=0;foreach(var c in new[]{"文件名","类型","状态","下载进度","速度","剩余时间"})list.Columns.Add(c,new[]{355,80,110,236,120,126}[i++]);
 Put(list,40,352,1000,277);list.Anchor=(AnchorStyles)15;
 Action fit=()=>{int room=list.ClientSize.Width-436;list.Columns[0].Width=room*59/100;list.Columns[3].Width=room-room*59/100;};
 list.Resize+=(s,e)=>fit();list.ColumnWidthChanging+=(s,e)=>{e.Cancel=true;e.NewWidth=list.Columns[e.ColumnIndex].Width;};Shown+=(s,e)=>fit();SetupMenu();
 Put(status,36,652,875,42);status.ForeColor=Muted;status.Font=small;status.TextAlign=ContentAlignment.MiddleLeft;status.Anchor=AnchorStyles.Bottom|AnchorStyles.Left;


 Features();if(File.Exists(db)||File.Exists(db+".bak")||File.Exists(db+".new")){jobs=StartupQueue();foreach(var j in jobs){if(j.url!=null&&j.url.StartsWith("ed2k://|file|",StringComparison.OrdinalIgnoreCase))j.quality="eD2k";else if(j.url!=null&&j.url.StartsWith("magnet:?",StringComparison.OrdinalIgnoreCase))j.quality="BT";j.RestoreLinkSize();
 if(j.quality=="eD2k"&&!Path.IsPathRooted(j.path)){
 j.SetEdPath(folder.Text,jobs);j.state="暂停";j.info="旧任务 · 请确认原客户端已停止，再继续";j.actual=null;}
 if(j.state!="完成"&&j.state!="定时"&&j.state!="失败")j.state="暂停";if(j.state=="暂停"&&j.total>0&&j.bytes>0)j.info=((double)j.bytes/j.total).ToString("P1");Row(j);}}
 SetupCapture();HeaderStyle();EmptyState();
 NativeHint(links.Handle,0x1501,new IntPtr(1),"粘贴或拖入链接，按 Ctrl + Enter 添加");NativeHint(search.Handle,0x1501,new IntPtr(1),"搜索文件或地址");
 if(!TestMode)Shown+=(s,e)=>{
  if(ClearExitWarning(ExitLogDir()))MessageBox.Show(this,english?
   "Settings could not be saved on the last exit. Check free space and folder permissions.":
   "上次退出时设置未保存成功，请检查磁盘空间和目录权限。","FastGo");
 };
 SetLocale();timer.Interval=400;timer.Tick+=(s,e)=>ClockTick();timer.Start();
 FormClosing+=(s,e)=>{
 if(!closing&&!quitting&&!TestMode&&opts.Tray&&e.CloseReason==CloseReason.UserClosing){
  e.Cancel=true;Hide();tray.ShowBalloonTip(1900,"FastGo 正在后台运行","双击托盘图标恢复，右键可完全退出。",ToolTipIcon.Info);return;}
 closing=true;
 try{StoreSettings();ClearExitWarning(ExitLogDir());}
 catch(Exception ex){RecordExitFailure(ExitLogDir(),ex);}
 armed=false;foreach(var j in jobs)Pause(j);
 try{Save();}catch(IOException ex){
  e.Cancel=true;closing=false;
  MessageBox.Show(this,(english?"Could not save the queue. Check disk space and retry. ":"任务列表保存失败，请检查磁盘空间及权限后重新退出。")+ex.GetBaseException().Message,"FastGo");
  return;
 }
 if(jobs.Any(j=>j.state=="下载中")){e.Cancel=true;closing=true;status.Text="等待下载停止…";}};
 }
 [System.Runtime.InteropServices.DllImport("user32.dll",CharSet=System.Runtime.InteropServices.CharSet.Unicode,EntryPoint="SendMessageW")]
 static extern IntPtr NativeHint(IntPtr handle,int message,IntPtr wParam,string lParam);
 Icon mark;
 bool closing;
 void Pause(Job j){if(j.state=="排队"||(!closing&&j.state=="定时"))j.state="暂停";if(j.state=="下载中")j.stop=true;}
 // Compile once against the same public fields as JavaScriptSerializer.
 // Temp is the only computed persisted property and is derived from path and id.
 static Func<Job,Job,bool> QueueComparer(){
  var x=Expression.Parameter(typeof(Job),"x");var y=Expression.Parameter(typeof(Job),"y");
  Expression same=Expression.Constant(true);
  foreach(var field in typeof(Job).GetFields(System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.Public)){
   if(field.IsDefined(typeof(ScriptIgnoreAttribute),true)||field.Name=="mirrors")continue;
   same=Expression.AndAlso(same,Expression.Equal(Expression.Field(x,field),Expression.Field(y,field)));
  }
  return Expression.Lambda<Func<Job,Job,bool>>(same,x,y).Compile();
 }
 static readonly Func<Job,Job,bool> SameFields=QueueComparer();
 sealed class QueueRow{
  public Job snapshot;
  public string data;
  public bool Matches(Job current){
   if(!SameFields(current,snapshot))return false;
   var a=current.mirrors;var b=snapshot.mirrors;
   return a==b||(a!=null&&b!=null&&a.SequenceEqual(b));
  }
 }
 QueueRow[] savedRows,pendingRows;
 readonly object queueLock=new object();
 volatile Task queueWriter;
 volatile Exception queueError;
 void FlushQueue(){
  var worker=queueWriter;
  if(worker!=null)worker.GetAwaiter().GetResult();
  if(queueError!=null)throw new IOException("Queue save failed",queueError);
 }
 void DrainQueue(){
  for(;;){
   QueueRow[] work;
   lock(queueLock){
    work=pendingRows;pendingRows=null;
    if(work==null){queueWriter=null;return;}
   }
   try{WriteQueue(work);queueError=null;}
   catch(Exception ex){
    queueError=ex;
    if(work.Length<256)continue;
    try{BeginInvoke(new Action(()=>{
     if(queueError!=null&&!closing)MessageBox.Show(this,(english?"Queue save failed. ":"任务列表保存失败。")+ex.Message,"FastGo");
    }));}catch(InvalidOperationException){}
   }
  }
 }
 void Save(){
  var previous=savedRows;
  bool changed=queueError!=null||previous==null||previous.Length!=jobs.Count||!File.Exists(db);
  var rows=new QueueRow[jobs.Count];
  Dictionary<string,QueueRow> byId=null;
  for(int i=0;i<rows.Length;i++){
   var j=jobs[i];
   var old=previous!=null&&i<previous.Length?previous[i]:null;
   if(previous!=null&&j.id!=null&&(old==null||old.snapshot.id!=j.id)){
    if(byId==null){
     byId=new Dictionary<string,QueueRow>();
     foreach(var item in previous)if(item.snapshot.id!=null)byId[item.snapshot.id]=item;
    }
    byId.TryGetValue(j.id,out old);
    changed=true;
   }
   if(old!=null&&old.Matches(j))rows[i]=old;
   else{
    rows[i]=new QueueRow{snapshot=j.QueueSnapshot()};
    changed=true;
   }
  }
  if(changed){
   lock(queueLock){
    pendingRows=rows;
    if(queueWriter==null)queueWriter=Task.Run((Action)DrainQueue);
   }
   savedRows=rows;
  }
  // Extension acknowledgements and closing must wait for the on-disk copy.
  if(closing||receiving||rows.Length<256)FlushQueue();
 }
 Dictionary<string,string> ReadLocations(string path){
  // Read-only compatibility index. Modern jobs store actual paths in queue.json.
  foreach(string file in new[]{path,path+".bak"}){
   try{
    if(!File.Exists(file)||new FileInfo(file).Length>json.MaxJsonLength)continue;
    var values=json.Deserialize<Dictionary<string,string>>(File.ReadAllText(file));
    if(values!=null&&values.Values.All(x=>!string.IsNullOrWhiteSpace(x)&&x.IndexOfAny(Path.GetInvalidPathChars())<0))return values;
   }catch(IOException){}catch(UnauthorizedAccessException){}catch(ArgumentException){}
    catch(InvalidOperationException){}catch(FormatException){}catch(OverflowException){}
  }
  return new Dictionary<string,string>();
 }
 List<Job> StartupQueue(){
  try{return LoadQueue();}
  catch(InvalidDataException){
   // Only malformed copies reach here. Never reset the queue after a read/permission failure.
   string archive=db+".damaged-"+Guid.NewGuid().ToString("N");
   Directory.CreateDirectory(archive);
   foreach(string file in new[]{db,db+".new",db+".bak"}){
    if(File.Exists(file))File.Copy(file,Path.Combine(archive,Path.GetFileName(file)),false);
   }
   string temp=archive+".empty";
   WriteDurable(temp,"[]");
   if(File.Exists(db))File.Replace(temp,db,null);else File.Move(temp,db);
   if(!TestMode)Shown+=(s,e)=>MessageBox.Show(this,(opts.English?
    "Queue unreadable. Started with an empty list. Original copies saved in ":"任务列表损坏，已启动空列表。下载文件未删除，原记录已保存在 ")+archive,"FastGo");
   return new List<Job>();
  }
 }
 static string ExitLogDir(){
  return TestMode?Path.Combine(Application.StartupPath,"test-log"):
   Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"FastGo","log");
 }
 static void RecordExitFailure(string dir,Exception error){
  try{
   Directory.CreateDirectory(dir);
   var cause=error.GetBaseException();
   // Keep one diagnostic, without paths, URLs or serialized preferences.
   string line=DateTime.UtcNow.ToString("o")+" StoreSettings "+cause.GetType().Name+" 0x"+cause.HResult.ToString("X8");
   File.WriteAllText(Path.Combine(dir,"exit.pending"),line);
   File.WriteAllText(Path.Combine(dir,"exit.log"),line);
  }catch(Exception ex){Trace.TraceWarning("Exit diagnostic unavailable: "+ex.GetType().Name);}
 }
 static bool ClearExitWarning(string dir){
  try{
   string pending=Path.Combine(dir,"exit.pending");
   if(!File.Exists(pending))return false;
   File.Delete(pending);
   return true;
  }catch(Exception ex){Trace.TraceWarning("Exit marker unavailable: "+ex.GetType().Name);return false;}
 }
 static void WriteDurable(string file,string text){
  using(var stream=new FileStream(file,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
   var data=System.Text.Encoding.UTF8.GetBytes(text);
   stream.Write(data,0,data.Length);stream.Flush(true);
  }
 }
 List<Job> LoadQueue(){
  foreach(string file in new[]{db,db+".new",db+".bak"}){
   if(!File.Exists(file))continue;
   string text=File.ReadAllText(file);
   List<Job> items;
   try{items=json.Deserialize<List<Job>>(text);}
   catch(ArgumentException){continue;}
   catch(InvalidOperationException){continue;}
   catch(FormatException){continue;}
   catch(OverflowException){continue;}
   if(items==null||items.Any(x=>x==null||string.IsNullOrEmpty(x.url)||string.IsNullOrEmpty(x.path)||x.path.IndexOfAny(Path.GetInvalidPathChars())>=0||string.IsNullOrEmpty(x.id)))continue;
   if(file!=db){
    foreach(var item in items)if(item.state!="完成"&&item.state!="失败")item.state="暂停";
    string temp=db+".recovery-"+Guid.NewGuid().ToString("N");
    WriteDurable(temp,json.Serialize(items));
    if(File.Exists(db))File.Replace(temp,db,db+".damaged-"+Guid.NewGuid().ToString("N"));
    else File.Move(temp,db);
   }
   return items;
  }
  throw new InvalidDataException(opts.English?"Cannot read the queue. Original files retained.":"下载列表无法恢复，原文件已保留。");
 }
 void WriteQueue(QueueRow[] rows){
  var serializer=new JavaScriptSerializer{MaxJsonLength=67108864};
  long length=2;
  for(int i=0;i<rows.Length;i++){
   if(rows[i].data==null)rows[i].data=serializer.Serialize(rows[i].snapshot);
   length+=rows[i].data.Length+(i==0?0:1);
  }
  if(length>serializer.MaxJsonLength)throw new IOException("Queue exceeds the supported JSON size.");
  using(var output=new StreamWriter(db+".new",false,new System.Text.UTF8Encoding(false),65536)){
   output.Write('[');
   for(int i=0;i<rows.Length;i++){if(i!=0)output.Write(',');output.Write(rows[i].data);}
   output.Write(']');output.Flush();((FileStream)output.BaseStream).Flush(true);
  }
  if(File.Exists(db))File.Replace(db+".new",db,db+".bak");else File.Move(db+".new",db);
  // Clearing the list must not bring back old tasks after a later recovery.
  if(rows.Length==0)File.WriteAllText(db+".bak","[]");
 }
 static string ShortFileName(string name){
  if(name.Length<=115)return name;
  string suffix=Path.GetExtension(name);
  if(suffix.Length>32)suffix="";
  int cut=115-9-suffix.Length;
  if(char.IsHighSurrogate(name[cut-1]))cut--;
  return name.Substring(0,cut).TrimEnd(' ','.')+"-"+Guid.NewGuid().ToString("N").Substring(0,8)+suffix;
 }
 void Add(){
 if(receiving){CommitInput();return;}
 var items=SplitLinks(links.Text);
 if(items.Length==0){links.Focus();return;}
 if(items.Length>1||KnownKeys().Contains(LinkKey(items[0]))){
 using(var review=new Review(this,items,false)){
 if(review.ShowDialog(this)!=DialogResult.OK)return;
 links.Lines=review.Selection;}
 }
 CommitInput();
 }
 void CommitInput(){
 string px=proxy.Text.Trim();
 if(px!=""&&!Regex.IsMatch(px,@"^(http|socks5)://[\w.-]+:\d{1,5}$"))throw new Exception("代理示例 http://127.0.0.1:7890");
 var rejected=new List<string>();var errors=new List<string>();int line=0;
 foreach(string raw in receiving ? links.Lines : SplitLinks(links.Text)){
 line++;
 try{
 if(raw.Trim()==""||Extra(raw.Trim()))continue;
 Uri u;if(!Uri.TryCreate(raw.Trim(),UriKind.Absolute,out u)||!new[]{"http","https"}.Contains(u.Scheme)||u.UserInfo!="")throw new Exception("请检查地址 "+raw);
 if(!receiving&&u.AbsolutePath.EndsWith(".torrent",StringComparison.OrdinalIgnoreCase)&&mode.SelectedItem.ToString()=="自动"){
 if(MessageBox.Show(Tr("将链接交给 BT 组件下载内容？选否仅保存种子文件。"),"FastGo",MessageBoxButtons.YesNo)==DialogResult.Yes){Extra("bturl:"+u.AbsoluteUri);continue;}}
 string url=u.AbsoluteUri;if(u.Host=="huggingface.co")url=url.Replace("/blob/","/resolve/");
 string name=Uri.UnescapeDataString(u.Segments.Last());foreach(char ch in Path.GetInvalidFileNameChars())name=name.Replace(ch,'_');
 name=name.Trim(' ','.');if(name==""||Regex.IsMatch(name,@"^(con|prn|aux|nul|com\d|lpt\d)(\.|$)",RegexOptions.IgnoreCase))name="download.bin";
 name=ShortFileName(name);
 string ext=Path.GetExtension(name).ToLowerInvariant(),q=mode.SelectedItem.ToString();
 if(q=="自动")q=ext==".m3u8"||ext==".mpd"||Regex.IsMatch(u.Host,@"(^|\.)(youtube\.com|youtu\.be|x\.com|twitter\.com|bilibili\.com|b23\.tv|tiktok\.com|reddit\.com|vimeo\.com|twitch\.tv)$")?"最佳":"文件";
 if(q=="文件"&&px.StartsWith("socks"))throw new Exception("普通文件请使用 HTTP 代理");
 string cat=q=="音频"?"音乐":q!="文件"?"视频":Regex.IsMatch(ext,@"^\.(mp4|mkv|avi|mov|webm)$")?"视频":Regex.IsMatch(ext,@"^\.(mp3|wav|flac|m4a)$")?"音乐":Regex.IsMatch(ext,@"^\.(exe|msi)$")?"程序":Regex.IsMatch(ext,@"^\.(zip|7z|rar|gz)$")?"压缩包":Regex.IsMatch(ext,@"^\.(gguf|safetensors)$")?"模型":"其他";
 string dir=Path.Combine(Path.GetFullPath(folder.Text),cat);if(q!="文件")name=u.Host.Substring(0,Math.Min(45,u.Host.Length))+" - "+name;
 string path=Path.Combine(dir,name);int n=1;while(File.Exists(path)||jobs.Any(j=>string.Equals(j.path,path,StringComparison.OrdinalIgnoreCase)))path=Path.Combine(dir,Path.GetFileNameWithoutExtension(name)+" ("+(n++)+")"+ext);
 var job=new Job{url=url,path=path,quality=q,proxy=px,threads=(int)threads.Value};QueueNew(job);
 }catch(Exception ex){
 if(receiving)throw;
 rejected.Add(raw);
 errors.Add("第 "+line+" 行 · "+(ex.Message.StartsWith("请检查地址")?"无法识别链接":ex.Message));
 }}
 links.Lines=rejected.ToArray();Save();
 if(errors.Count>0)throw new Exception("未添加 "+errors.Count+" 行，已保留在输入框中。"+Environment.NewLine+string.Join(Environment.NewLine,errors.Take(6)));}
 void Components(){Process.Start(new ProcessStartInfo("cmd.exe","/d /c setup.cmd"){WorkingDirectory=Application.StartupPath,UseShellExecute=false});}
 static void ConfigureNetwork(){
  ServicePointManager.DefaultConnectionLimit=256;
  ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;
  // Legacy Framework builds can reject SystemDefault at handshake time.
  // Schannel supports TLS 1.3 starting with Server 2022 and Windows 11.
  SecurityProtocolType tls13;
  if(!Enum.TryParse("Tls13",out tls13))return;
  try{
   int build;
   var value=Microsoft.Win32.Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows NT\CurrentVersion","CurrentBuildNumber",null);
   if(int.TryParse(value as string,out build)&&build>=20348)
    ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12|tls13;
  }catch(Exception ex){
   if(!(ex is IOException||ex is UnauthorizedAccessException||ex is System.Security.SecurityException||ex is NotSupportedException||ex is ArgumentException))throw;
   Trace.WriteLine(ex.Message);
  }
 }
 static System.Threading.EventWaitHandle showSignal;
 [STAThread]static void Main(string[] args){
 Environment.CurrentDirectory=Application.StartupPath;
 ConfigureNetwork();
 using(var m=new System.Threading.Mutex(false,"FastBox_q_v13"))
 using(showSignal=new System.Threading.EventWaitHandle(false,System.Threading.EventResetMode.AutoReset,"FastGo_Show_2")){
  bool acquired=false;
  try{acquired=m.WaitOne(0);}catch(System.Threading.AbandonedMutexException){acquired=true;}
  if(args.Length==2&&args[0]=="--link"){
   try{SubmitLink(args[1]);}catch(Exception ex){MessageBox.Show(ex.Message,"FastGo");return;}
  }
  if(!acquired){
   if(Process.GetProcessesByName("FastGo").Length>1)showSignal.Set();
   else MessageBox.Show("请先退出旧版 FastBox。","FastGo");
   return;
  }
  Application.EnableVisualStyles();
  try{Application.Run(new App());}catch(Exception e){MessageBox.Show(e.Message,"FastGo");}
 }
 }
}



















partial class App {
 readonly Dictionary<Job,string[]> erasePlans=new Dictionary<Job,string[]>();
 static void CheckLocalPath(string path){
  for(var d=new DirectoryInfo(Path.GetDirectoryName(Path.GetFullPath(path)));d!=null;d=d.Parent)
   if(d.Exists&&(d.Attributes&FileAttributes.ReparsePoint)!=0)throw new IOException("文件夹包含链接，请手动处理："+d.FullName);
 }
 static IEnumerable<string> TorrentData(string root){
  if(!Directory.Exists(root))yield break;
  CheckLocalPath(Path.Combine(root,"entry"));
  foreach(var f in Directory.EnumerateFiles(root))yield return f;
  foreach(var d in Directory.EnumerateDirectories(root))
   foreach(var f in TorrentData(d))yield return f;
 }
 IEnumerable<string> FilesFor(Job j){
  if(!Regex.IsMatch(j.id??"","^[a-fA-F0-9]{32}$")||!Path.IsPathRooted(j.path))yield break;
  if(j.quality=="BT"){
   string root=Path.Combine(Path.GetDirectoryName(j.path),j.id);
   foreach(var f in TorrentData(root))yield return f;
   yield return root+".fastgo.torrent";yield return root+".fastresume";yield return root+".fastresume.new";yield break;
  }
  if(j.state=="完成")yield return Actual(j);
  string part=j.path+"."+j.id;
  if(j.quality=="eD2k"){
   yield return part+".ed2k.part";yield return part+".ed2k.part.hashes";
  }else if(j.quality=="文件"&&Directory.Exists(j.Temp)){
   CheckLocalPath(Path.Combine(j.Temp,"entry"));
   foreach(var f in Directory.GetFiles(j.Temp))
    if(Regex.IsMatch(Path.GetFileName(f),@"^(\d+\.seg|version|output|fastgo\.part|v2\.map(\.new)?)$"))yield return f;
  }else if(j.External)yield return part+".part";
 }
 string[] FilePlan(Job j){
  return FilesFor(j).Where(File.Exists).Select(Path.GetFullPath).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
 }
 void EraseConfirmed(Job j){
  string[] files;if(!erasePlans.TryGetValue(j,out files))return;
  erasePlans.Remove(j);
  var current=FilePlan(j);
  if(current.Except(files,StringComparer.OrdinalIgnoreCase).Any())throw new IOException("任务文件已变化，请重新确认删除。");
  foreach(var f in current){
   CheckLocalPath(f);
   if((File.GetAttributes(f)&FileAttributes.ReparsePoint)!=0||jobs.Any(other=>other!=j&&string.Equals(Actual(other),f,StringComparison.OrdinalIgnoreCase)))
    throw new IOException("文件为链接或被其他任务引用："+f);
  }
  foreach(var f in current)File.Delete(f);
 }
 void DeleteJobs(){
  var selected=Selected().Where(j=>!j.remove).ToArray();if(selected.Length==0)return;
  using(var dialog=new Form{Text="删除下载任务",ClientSize=new Size(540,290),StartPosition=FormStartPosition.CenterParent,FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false,MinimizeBox=false,ShowInTaskbar=false,Font=Font}){
   var title=new Label{Text="确定删除选中的 "+selected.Length+" 个任务吗？",Bounds=new Rectangle(20,16,505,28)};
   var check=new CheckBox{Text="同时删除已下载的文件（含未完成的数据）",Bounds=new Rectangle(20,49,510,30)};
   var hint=new Label{Text="仅移除任务记录，保留磁盘上的文件。",Bounds=new Rectangle(20,83,510,26)};
   var preview=new TextBox{Multiline=true,ReadOnly=true,ScrollBars=ScrollBars.Both,WordWrap=false,Bounds=new Rectangle(20,112,500,110)};
   var ok=new Button{Text="删除",ForeColor=Color.Firebrick,DialogResult=DialogResult.OK,Bounds=new Rectangle(314,238,98,36)};
   var cancel=new Button{Text="取消",DialogResult=DialogResult.Cancel,Bounds=new Rectangle(422,238,98,36)};
   var plans=new Dictionary<Job,string[]>();
   var names=selected.Select(j=>Actual(j)).ToArray();preview.Lines=names;
   check.CheckedChanged+=(s,e)=>{
    plans.Clear();ok.Enabled=true;preview.Lines=names;
    hint.ForeColor=check.Checked?Color.Firebrick:ForeColor;
    hint.Text="仅移除任务记录，保留磁盘上的文件。";
    if(!check.Checked)return;
    try{
     foreach(var j in selected)plans[j]=FilePlan(j);
     preview.Lines=plans.Values.SelectMany(x=>x).ToArray();
     hint.Text=preview.Lines.Length==0?"未找到可删除的文件，仅移除记录。":"将永久删除下列文件，请核对路径。此操作无法撤销。";
    }catch(Exception ex){hint.Text="无法列出文件，请取消勾选或重试。";preview.Text=ex.Message;ok.Enabled=false;}
   };
   dialog.Controls.AddRange(new Control[]{title,check,hint,preview,ok,cancel});dialog.CancelButton=cancel;dialog.ActiveControl=cancel;
   if(dialog.ShowDialog(this)!=DialogResult.OK)return;
   foreach(var j in selected){
    if(check.Checked)erasePlans[j]=plans[j];
    Pause(j);j.remove=true;
   }
  }
 }
}


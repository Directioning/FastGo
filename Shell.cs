using System;
using System.Drawing;
using System.Diagnostics;
using System.Threading.Tasks;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using System.Security.Cryptography;

partial class App {
 static readonly Color Navy=Color.FromArgb(18,29,61),Mint=Color.FromArgb(54,237,192);
 static readonly Color HeaderButton=Color.FromArgb(41,55,91);
 static readonly Color Accent=Color.FromArgb(45,79,234);
 readonly Pill eco=new Pill(),fast=new Pill(),toolsButton=new Pill();
 readonly TextBox search=new TextBox{BorderStyle=BorderStyle.None};
 readonly ComboBox filter=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList};
 readonly Label placeholder=new Label{TextAlign=ContentAlignment.MiddleCenter,AllowDrop=true};
 readonly ToolTip tips=new ToolTip();
 readonly List<Job> view=new List<Job>();
 readonly Dictionary<Job,string> states=new Dictionary<Job,string>();
 readonly NotifyIcon tray=new NotifyIcon();
 readonly Timer timer=new Timer();
 bool quitting,profileChange;
 readonly string profilePath=Path.Combine(Application.StartupPath,"preferences.json");
 public sealed class Prefs{
  public bool English,Full,Tray=true,Notify=true;
  public int Workers=4,Parallel=2,Limit;
  public string Folder="",LastClipboardBatch="";
 }
 Prefs opts=new Prefs();
 void StoreSettings(){
  opts.Full=Job.Turbo;opts.Workers=(int)threads.Value;opts.Parallel=(int)limit.Value;
  opts.Limit=Job.GlobalKB;opts.Folder=folder.Text;
  AtomicSave(profilePath,json.Serialize(opts));
 }
 static void AtomicSave(string name,string data){
  string pending=name+"."+Guid.NewGuid().ToString("N")+".new";
  WriteDurable(pending,data);
  try{
   if(File.Exists(name))File.Replace(pending,name,name+".bak");else File.Move(pending,name);
  }finally{if(File.Exists(pending))File.Delete(pending);}
 }
 void Profile(bool turbo){
  Job.Turbo=turbo;profileChange=true;
  threads.Value=turbo?16:4;limit.Value=turbo?4:2;
  profileChange=false;HeaderStyle();StoreSettings();Invalidate();
  if(Visible&&jobs.Any(j=>j.state=="下载中"))tips.Show(english?"Pause and resume active tasks to apply new connection settings.":"正在下载的任务暂停再继续后，使用新的连接和缓存设置。",turbo?fast:eco,0,40,5000);
 }
 void HeaderStyle(){
  foreach(var c in new[]{eco,fast,toolsButton}){
   c.BackColor=Navy;c.darkButton=true;
   c.active=c==(Job.Turbo?fast:eco);
   c.ForeColor=c.active?Navy:Color.White;c.Invalidate();
  }
  graph.BackColor=Navy;
  placeholder.ForeColor=Muted;placeholder.BackColor=PanelColor;
 }
 void TopButton(Pill p,string name,int x,int w,Action a){
  p.Text=name;p.Font=strong;p.Click+=(s,e)=>Act(a);
  Put(p,x,23,w,36);p.Anchor=AnchorStyles.Top|AnchorStyles.Right;
 }
 void InitShell(){
  foreach(string file in new[]{profilePath,profilePath+".bak"}){
   if(!File.Exists(file))continue;
   try{
    var loaded=json.Deserialize<Prefs>(File.ReadAllText(file));
    if(loaded!=null){opts=loaded;break;}
   }catch(Exception ex){Trace.WriteLine(ex.GetType().Name);}
  }
  Job.Turbo=opts.Full;Job.GlobalKB=Math.Max(0,Math.Min(1048576,opts.Limit));
  if(!string.IsNullOrWhiteSpace(opts.Folder))folder.Text=opts.Folder;
  threads.Value=Math.Min(64,Math.Max(1,opts.Workers));limit.Value=Math.Min(10,Math.Max(1,opts.Parallel));
  TopButton(eco,"低占用",690,102,()=>Profile(false));TopButton(fast,"全速",796,90,()=>Profile(true));
  TopButton(toolsButton,"工具与设置",906,130,Tools);
  tips.SetToolTip(eco,"4 个分段，2 个并行任务，较小缓存。分段和缓存用于下次启动的任务。");
  tips.SetToolTip(fast,"最多 16 个分段，4 个并行任务。运行中的任务暂停再继续后使用新的连接与缓存配置。");
  tips.SetToolTip(threads,"普通文件连接上限或视频分片并发数。调整后下次启动任务生效。");
  tips.SetToolTip(limit,"同时下载的任务上限。调低时已开始的任务仍继续。");
  threads.ValueChanged+=ParametersChanged;limit.ValueChanged+=ParametersChanged;
  filter.Items.AddRange(new object[]{"全部任务","下载中","排队","暂停","完成","失败","定时","BT","文件","媒体","eD2k"});
  filter.SelectedIndex=0;
  Put(filter,42,306,114,32);Put(search,204,311,185,24);
  search.Anchor=AnchorStyles.Left|AnchorStyles.Right|AnchorStyles.Top;
  filter.SelectedIndexChanged+=(s,e)=>Rebuild();
  search.TextChanged+=(s,e)=>Rebuild();search.GotFocus+=(s,e)=>Invalidate();search.LostFocus+=(s,e)=>Invalidate();
  tips.SetToolTip(search,"搜索文件名、下载地址或类型  ·  Ctrl+F");
  KeyPreview=true;KeyDown+=(s,e)=>{if(e.Control&&e.KeyCode==Keys.F){search.Focus();search.SelectAll();e.SuppressKeyPress=true;}};
  Put(placeholder,75,416,930,144);placeholder.Anchor=(AnchorStyles)15;placeholder.Font=Fn(15);
  placeholder.Click+=(s,e)=>links.Focus();
  placeholder.DragEnter+=(s,e)=>{if(e.Data.GetDataPresent(DataFormats.FileDrop)||e.Data.GetDataPresent(DataFormats.UnicodeText))e.Effect=DragDropEffects.Copy;};
  placeholder.DragDrop+=(s,e)=>Act(()=>{var files=e.Data.GetData(DataFormats.FileDrop) as string[];
   AppendLinks(files==null?(string)e.Data.GetData(DataFormats.UnicodeText)??"":string.Join(Environment.NewLine,files.Where(x=>x.EndsWith(".torrent",StringComparison.OrdinalIgnoreCase))));});
  list.VirtualMode=true;
  list.RetrieveVirtualItem+=(s,e)=>e.Item=e.ItemIndex<view.Count?MakeItem(view[e.ItemIndex]):new ListViewItem(new string[6]);
  Shown+=(s,e)=>{if(!TestMode)tray.Visible=true;};
  tray.Icon=Icon;tray.Text="FastGo "+typeof(App).Assembly.GetName().Version.ToString(3)+" · 飞速下载器";
  var menu=new ContextMenuStrip();
  menu.Items.Add("显示 FastGo",null,(s,e)=>RestoreMain());
  menu.Items.Add("暂停所有任务",null,(s,e)=>{foreach(var j in jobs)if(j.state!="定时")Pause(j);});
  menu.Items.Add("退出 FastGo",null,(s,e)=>{quitting=true;Close();});
  tray.ContextMenuStrip=menu;tray.DoubleClick+=(s,e)=>RestoreMain();tray.BalloonTipClicked+=(s,e)=>RestoreMain();
  FormClosed+=(s,e)=>{if(mark!=null)mark.Dispose();timer.Dispose();tray.Visible=false;tray.Dispose();menu.Dispose();tips.Dispose();};
 }
 static bool TestMode{get{return !string.Equals(Path.GetFileName(Application.ExecutablePath),"FastGo.exe",StringComparison.OrdinalIgnoreCase);}}
 void ParametersChanged(object s,EventArgs e){if(!profileChange)Act(StoreSettings);}
 void RestoreMain(){Show();if(WindowState==FormWindowState.Minimized)WindowState=FormWindowState.Normal;Activate();}
 bool Accept(Job j){
  string s=search.Text.Trim();
  if(s.Length>0&&(j.path??"").IndexOf(s,StringComparison.OrdinalIgnoreCase)<0&&(j.url??"").IndexOf(s,StringComparison.OrdinalIgnoreCase)<0&&j.quality.IndexOf(s,StringComparison.OrdinalIgnoreCase)<0)return false;
  return filter.SelectedIndex<=0||filter.SelectedItem.ToString()==j.state||filter.SelectedItem.ToString()==j.quality||(filter.SelectedItem.ToString()=="媒体"&&!j.External&&j.quality!="文件");
 }
 void Row(Job j){
  states[j]=j.state;if(Accept(j)){view.Add(j);list.VirtualListSize=view.Count;}EmptyState();
 }
 void EmptyState(){
  placeholder.Visible=view.Count==0;
  if(view.Count==0)placeholder.Text=Tr(jobs.Count==0?"还没有下载任务\r\n\r\n复制链接，或将下载地址、种子文件拖到这里":"没有匹配的任务，试试其他关键词或筛选条件");
 }
 void Rebuild(){
  var selected=new HashSet<Job>(Selected());
  list.BeginUpdate();
  try{
   list.SelectedIndices.Clear();view.Clear();view.AddRange(jobs.Where(Accept));
   list.VirtualListSize=view.Count;
   if(selected.Count>0)for(int i=0;i<view.Count;i++)if(selected.Contains(view[i]))list.SelectedIndices.Add(i);
  }finally{list.EndUpdate();}
  list.Invalidate();EmptyState();
 }
 ListViewItem MakeItem(Job j){
  bool active=j.state=="下载中";
  long t=j.total,b=j.bytes;
  string progress=active&&t>0&&b<t&&(j.quality!="BT"||b>0)&&(j.quality!="eD2k"||j.info.StartsWith("正在下载"))?string.Format("{0:P1}",(double)b/t):j.info;
  if(active&&j.state=="下载中"&&j.info=="正在校验 SHA-256")progress=j.info;
  string eta=active?j.Remaining():"";if(english)eta=eta.Replace("天","d ").Replace("小时","h ").Replace("分","m ").Replace("秒","s");string rate=active?(j.rate/1048576).ToString("F2")+" MiB/s":"";
  var item=new ListViewItem(new[]{Path.GetFileName(j.path),j.quality,j.state,progress??"",rate,eta}){Tag=j};
  item.ToolTipText=Actual(j)+"\n"+j.SpeedStats()+"\n"+(j.state=="失败"?j.detail:j.info)+"   "+j.peerStats+(t>0?"   "+Job.DisplaySize(b)+" / "+Job.DisplaySize(t):"");return item;
 }
 void ClockTick(){
  timer.Stop();
  try{if(showSignal!=null&&showSignal.WaitOne(0))RestoreMain();Tick();}catch(Exception ex){status.Text="任务更新失败 · "+ex.Message;}
  finally{if(!IsDisposed){timer.Interval=!Visible||WindowState==FormWindowState.Minimized?1000:Job.Turbo?450:800;timer.Start();}}
 }
 void Dispatch(Job j,int budget){
  j.stop=false;j.peerStats="";j.liveThreads=0;j.info="连接中";j.detail="";j.rate=0;prev[j]=j.downloaded;
  j.threads=(int)threads.Value;j.runLimit=Job.GlobalKB==0?0:Math.Max(1,Job.GlobalKB/budget);
  j.state="下载中";
  Task.Run(()=>j.Run()).ContinueWith(t=>{
   if(IsDisposed||closing)return;
   try{BeginInvoke(new Action(()=>{
    if(j.remove||closing)return;
    if(j.state=="完成"){
     if(j.showFolder&&File.Exists(Actual(j)))Act(()=>Process.Start("explorer.exe","/select,\""+Actual(j)+"\""));
     if(j.closeWindow&&windows.ContainsKey(j))windows[j].Close();
     if(opts.Notify&&tray.Visible)tray.ShowBalloonTip(3500,"下载完成",Path.GetFileName(j.path),ToolTipIcon.Info);
    }
    if(!Visible&&j.state=="失败"&&tray.Visible)tray.ShowBalloonTip(3500,"下载失败",Path.GetFileName(j.path),ToolTipIcon.Warning);
   }));}catch(InvalidOperationException){}
  });
 }
 Dictionary<Job,long> prev=new Dictionary<Job,long>();
 DateTime then=DateTime.UtcNow;
 // Fixed engines keep their launch budget. Live BT shares what remains
 // with managed downloads, returning any unused per-task allowance.
 static int AllocateBandwidth(IEnumerable<Job> tasks,int total){
  int fixedKB=0,managed=0;
  List<Job> live=null;
  foreach(var j in tasks){
   if(j.state!="下载中")continue;
   if(j.liveBt){if(live==null)live=new List<Job>();live.Add(j);}
   else if(j.UsesEngine)fixedKB+=j.runLimit;
   else managed++;
  }
  Job.ManagedCount=managed;
  if(live==null)return total>0?fixedKB:0;
  if(total<=0){foreach(var j in live)j.runLimit=0;return 0;}
  int reserved=fixedKB,remaining=managed+live.Count;
  foreach(var j in live.OrderBy(x=>x.kbLimit>0?x.kbLimit:int.MaxValue)){
   int share=Math.Max(1,(total-reserved)/remaining--);
   j.runLimit=share;
   reserved+=j.LimitKB();
  }
  return reserved;
 }
 void Tick(){
  var now=DateTime.UtcNow;double dt=Math.Max(.01,(now-then).TotalSeconds);then=now;
  int busy=0,done=0,failed=0,queued=0;double speed=0;bool dirty=false;
  long ticks=DateTime.Now.Ticks;
  for(int i=jobs.Count-1;i>=0;i--){
   Job j=jobs[i];
   if(j.remove){
    armed=false;deadline=DateTime.MaxValue;
    if(j.state!="下载中"){
     if(windows.ContainsKey(j))windows[j].Close();
     try{EraseConfirmed(j);}catch(Exception ex){j.remove=false;string error=ex.Message;BeginInvoke(new Action(()=>MessageBox.Show(this,"删除未完成，任务已保留。"+error,"FastGo")));continue;}
     jobs.RemoveAt(i);states.Remove(j);prev.Remove(j);dirty=true;continue;
    }
   }
   if(!closing&&j.state=="定时"&&ticks>=j.startTicks)j.state="排队";
   if(j.state=="下载中"){busy++;}
   if(j.state=="排队")queued++;
  }
  if(!closing&&queued>0&&busy<limit.Value){
   int budget=Math.Max(1,(int)limit.Value);
   foreach(var j in jobs.Where(x=>x.state=="排队"&&!x.remove).OrderByDescending(x=>x.priority).ThenByDescending(x=>P2P(x)&&x.bytes>0?1:0).Take(budget-busy).ToArray()){
    if(Conflict(j,false)){j.state="暂停";j.info="相同资源正在下载";queued--;dirty=true;continue;}
    Dispatch(j,budget);busy++;queued--;
   }
  }
  Job.ReservedKB=AllocateBandwidth(jobs,Job.GlobalKB);
  foreach(var j in jobs){
   string state=j.state,was;
   if(!states.TryGetValue(j,out was)||was!=state){
    states[j]=state;dirty=true;
    if(state!="下载中"){prev.Remove(j);j.UpdateEstimate(0,dt);}
   }
   if(state=="完成"){done++;continue;}
   if(state=="失败"){failed++;continue;}
   if(state!="下载中")continue;
   long lastBytes;long value=j.downloaded;
   if(j.quality=="文件"||j.External&&j.quality!="BT")j.rate=prev.TryGetValue(j,out lastBytes)?Math.Max(0,value-lastBytes)/dt:0;
   prev[j]=value;j.UpdateEstimate(j.rate,dt);speed+=j.rate;
  }
  if(dirty){Rebuild();Save();}
  else if(busy>0&&Visible&&WindowState!=FormWindowState.Minimized)list.Invalidate();
  status.Text="共 "+jobs.Count+" 项      下载中 "+busy+"      排队 "+queued+"      已完成 "+done+"      失败 "+failed+"      ·      "+(speed/1048576).ToString("F2")+" MiB/s"+(Job.GlobalKB>0?"      限速 "+Job.GlobalKB+" KiB/s":"");
  if(english)status.Text="Total "+jobs.Count+"      Active "+busy+"      Queued "+queued+"      Done "+done+"      Failed "+failed+"     ·     "+(speed/1048576).ToString("F2")+" MiB/s"+(Job.GlobalKB>0?"    Limit "+Job.GlobalKB+" KiB/s":"");
  Pulse(speed);if(closing&&busy==0)Close();
 }
 void LimitSettings(){
  using(var f=new Form{Text="下载限速",Icon=Icon,StartPosition=FormStartPosition.CenterParent,ClientSize=new Size(490,210),Font=Font,FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false,MinimizeBox=false}){
   var num=new NumericUpDown{Left=24,Top=30,Width=150,Maximum=1048576,Value=Job.GlobalKB,ThousandsSeparator=true};
   f.Controls.AddRange(new Control[]{num,new Label{Left=188,Top=32,Width=270,Text="KiB/s    设为 0 即可取消限速"},new Label{Left=24,Top=78,Width=442,Height=72,Text="普通文件、FTP、电驴及 LT 引擎的 BT 任务按运行情况共享限额。其他 BT、视频及 SFTP 修改后请暂停再继续。"},new Button{Text="保存",DialogResult=DialogResult.OK,Left=346,Top=154,Width=116,Height=36}});
   if(f.ShowDialog(this)==DialogResult.OK){Job.GlobalKB=(int)num.Value;StoreSettings();}
  }
 }
 async void HashSelected(){
  var j=Selected().FirstOrDefault();if(j==null||j.state!="完成"||!File.Exists(Actual(j))){MessageBox.Show(this,"请选择已完成的单个文件。");return;}
  string path=Actual(j);
  try{
   status.Text="正在计算 SHA-256…";
   string hash=await Task.Run(()=>{using(var file=File.OpenRead(path))using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(file)).Replace("-","");});
   if(!IsDisposed&&MessageBox.Show(this,Path.GetFileName(path)+"\r\n\r\n"+hash+"\r\n\r\n复制校验值？","SHA-256",MessageBoxButtons.YesNo)==DialogResult.Yes)Clipboard.SetText(hash);
  }catch(Exception e){if(!IsDisposed)MessageBox.Show(this,e.Message);}
 }
}








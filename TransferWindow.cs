using System;
using System.IO;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using System.Diagnostics;
using System.Collections.Generic;

sealed class TransferWindow : Form {
 readonly Job job;
 readonly Func<string> path;
 readonly Action pause;
 readonly Timer refresh=new Timer{Interval=600};
 readonly Font bold=new Font("Microsoft YaHei UI",15,FontStyle.Bold,GraphicsUnit.Pixel);
 Color blue=Color.FromArgb(45,79,234);
 Color bg=Color.FromArgb(247,249,254);
 readonly List<Control> options=new List<Control>();
 readonly ListView rows=new Buffered{View=View.Details,FullRowSelect=true,GridLines=true,MultiSelect=false,HeaderStyle=ColumnHeaderStyle.Nonclickable};
 readonly Button main=new Button(),cancel=new Button();
 readonly LinkLabel fold=new LinkLabel(),source=new LinkLabel();
 readonly Button[] tabs=new Button[3];
 bool expanded=true;
 int page;
 class Buffered:ListView {public Buffered(){DoubleBuffered=true;}}
 void Place(Control c,int x,int y,int w,int h){
 c.SetBounds(x,y,w,h);Controls.Add(c);}
 void Option(Control c,int x,int y,int w,int h,int index){
 c.Tag=index;options.Add(c);Place(c,x,y,w,h);}
 readonly Action beforeResume;
 public TransferWindow(Job j,Func<string> location,Action stop,Action confirm){
 beforeResume=confirm;
 job=j;path=location;pause=stop;
 if(job.state=="完成"&&job.total<=0&&File.Exists(path())){try{job.bytes=job.total=new FileInfo(path()).Length;}catch(IOException){}}
 Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
 Font=new Font("Microsoft YaHei UI",15,FontStyle.Regular,GraphicsUnit.Pixel);
 AutoScaleMode=AutoScaleMode.None;BackColor=bg;DoubleBuffered=true;ResizeRedraw=true;
 StartPosition=FormStartPosition.CenterScreen;MaximizeBox=false;FormBorderStyle=FormBorderStyle.FixedSingle;
 ClientSize=new Size(760,660);
 for(int i=0;i<3;i++){
 int k=i;var b=new Button{Text=new[]{"下载状态","速度限制","下载完成选项"}[i],FlatStyle=FlatStyle.Flat,Cursor=Cursors.Hand};
 b.FlatAppearance.BorderSize=0;b.Click+=(s,e)=>SelectPage(k);tabs[i]=b;Place(b,14+106*i,7,i==2?148:106,36);}
 source.Text=j.url;source.AutoEllipsis=true;source.LinkColor=blue;source.LinkBehavior=LinkBehavior.HoverUnderline;
 source.LinkClicked+=(s,e)=>Safe(()=>Clipboard.SetText(job.url));Place(source,20,59,716,25);
 var tip=new ToolTip();tip.SetToolTip(source,"点击复制完整下载地址");
 fold.LinkColor=blue;fold.LinkBehavior=LinkBehavior.HoverUnderline;fold.LinkClicked+=(s,e)=>{expanded=!expanded;SelectPage(0);};Place(fold,20,403,170,27);
 Place(main,524,388,102,40);Place(cancel,638,388,102,40);
 main.Click+=(s,e)=>Safe(Primary);cancel.Click+=(s,e)=>{
 if(job.state=="下载中"||job.state=="排队"){
 if(MessageBox.Show(this,"停止本次下载？保留任务和可续传的数据。","取消下载",MessageBoxButtons.YesNo)!=DialogResult.Yes)return;
 pause();}
 Close();};
 rows.Columns.Add("  N.",47);rows.Columns.Add("  已经下载",150);rows.Columns.Add("  信息",493);
 rows.SmallImageList=new ImageList{ImageSize=new Size(1,26)};Place(rows,20,444,720,196);
 var cap=new NumericUpDown{Minimum=0,Maximum=1048576,Value=Math.Min(1048576,Math.Max(j.kbLimit,0)),ThousandsSeparator=true};
 Option(new Label{Text="最高下载速度",Font=bold},28,82,240,27,1);Option(cap,30,120,160,32,1);
 Option(new Label{Text="KiB/秒    （0 表示不限速）"},205,122,390,34,1);
 Option(new Label{Text=j.quality=="BT"?"LT 引擎支持运行中调速。其他 BT 任务请暂停后继续，新的限速才会生效。":(j.quality=="文件"||j.quality=="eD2k")?"限制当前任务所有分段的总速度，修改后即时生效。":"媒体任务由 yt-dlp 控制速度。修改后请暂停并继续，下一次启动时生效。"},30,176,680,70,1);
 cap.ValueChanged+=(s,e)=>job.kbLimit=(int)cap.Value;
 var reveal=new CheckBox{Text="下载完成后打开所在文件夹并选中文件",Checked=j.showFolder};
 var close=new CheckBox{Text="下载完成后自动关闭此进度窗口",Checked=j.closeWindow};
 reveal.CheckedChanged+=(s,e)=>job.showFolder=reveal.Checked;close.CheckedChanged+=(s,e)=>job.closeWindow=close.Checked;
 Option(reveal,30,82,600,36,2);Option(close,30,131,600,36,2);
 FormClosed+=(s,e)=>{refresh.Dispose();bold.Dispose();tip.Dispose();};
 refresh.Tick+=(s,e)=>{refresh.Interval=Job.Turbo?350:800;if(Visible&&WindowState!=FormWindowState.Minimized)UpdateView();};SelectPage(0);refresh.Start();
 }
 bool dark;
 public void Theme(bool on){
 dark=on;bg=on?Color.FromArgb(28,36,52):Color.FromArgb(247,249,254);blue=on?Color.LightSkyBlue:Color.FromArgb(45,79,234);
 BackColor=bg;ForeColor=on?Color.WhiteSmoke:Color.Black;
 foreach(Control c in Controls){c.BackColor=on?Color.FromArgb(42,53,72):bg;c.ForeColor=ForeColor;}
 fold.LinkColor=source.LinkColor=blue;SelectPage(page);Invalidate();}
 void Safe(Action a){try{a();}catch(Exception x){MessageBox.Show(this,x.Message,"FastGo");}}
 void Primary(){
 if(job.state=="完成"){
 var f=path();if(Directory.Exists(f)){Process.Start("explorer.exe","\""+f+"\"");return;}if(!File.Exists(f)){MessageBox.Show("文件已移动或不存在。");return;}
 if(MessageBox.Show(this,"打开此文件？请确认来源可信。\n"+f,"FastGo",MessageBoxButtons.OKCancel)==DialogResult.OK)Process.Start(new ProcessStartInfo(f){UseShellExecute=true});
 }else if(job.state=="暂停"||job.state=="失败"){beforeResume();job.state="排队";job.info="等待连接…";}
 else pause();UpdateView();}
 void SelectPage(int index){
 page=index;
 for(int k=0;k<3;k++){tabs[k].Font=k==index?bold:Font;tabs[k].ForeColor=k==index?blue:dark?Color.LightGray:Color.DimGray;tabs[k].BackColor=k==index?(dark?Color.FromArgb(52,63,90):Color.White):bg;}
 foreach(var c in options)c.Visible=(int)c.Tag==index;
 fold.Visible=source.Visible=index==0;rows.Visible=index==0&&expanded;
 fold.Text=expanded?"<< 隐藏细节":">> 显示细节";
 int h=Math.Min(660,Screen.FromControl(this).WorkingArea.Height-56);
 ClientSize=new Size(760,expanded&&index==0?Math.Max(485,h):444);
 rows.Height=Math.Max(30,ClientSize.Height-460);
 if(Visible)Top=Math.Max(Screen.FromControl(this).WorkingArea.Top,Math.Min(Top,Screen.FromControl(this).WorkingArea.Bottom-Height));
 UpdateView();}
 static string SizeText(long n){
 if(n<0)return "未知";
 if(n>=1073741824)return (n/1073741824d).ToString("0.00")+" GiB";
 if(n>=1048576)return (n/1048576d).ToString("0.00")+" MiB";
 if(n>=1024)return (n/1024d).ToString("0.00")+" KiB";return n+" B";}
 double Fraction(){return job.state=="完成"?1:job.total>0?Math.Min(1,Math.Max(0,(double)job.bytes/job.total)):0;}
 string Phase(){switch(job.state){
 case "完成":return "下载完成";case "失败":return job.detail??"失败";
 case "下载中":if(job.info=="正在校验 SHA-256")return job.info;if(job.quality=="BT"&&job.bytes>0&&!job.stop)return "BT 下载中  ·  "+job.peerStats;return (job.quality=="BT"||job.quality=="eD2k")&&!job.stop?job.info:job.stop?"正在暂停…":job.info=="正在合并"?job.info:job.bytes>0?"正在接收数据…":"正在连接…";
 default:return job.state;}}
 void UpdateView(){
 if(job.remove){Close();return;}
 string title="FastGo    ·    "+Fraction().ToString("0%")+"  "+Path.GetFileName(job.quality=="BT"?job.path:path());
 if(Text!=title)Text=title;
 main.Text=job.state=="完成"?"打开":job.state=="暂停"?"继续":job.state=="失败"?"重试":"暂停";
 main.Enabled=!(job.stop&&job.state=="下载中");cancel.Text=job.state=="暂停"||job.state=="失败"?"关闭":"取消";
 if(page!=0)return;
 long[] data=job.chunks;string[] phases=job.phases;
 var sources=job.quality=="BT"&&job.liveBt&&job.state=="下载中"?job.btSources:null;
 int count=sources!=null?sources.Length:data==null?1:data.Length;
 if(rows.Visible){
 rows.BeginUpdate();
 string heading=sources==null?"  信息":"  节点速度与请求状态（最多显示 12 个，按本次连接统计）";
 if(rows.Columns[2].Text!=heading){
  rows.Columns[2].Text=heading;
  rows.Columns[1].Text=sources==null?"  已经下载":"  节点已传";
 }
 while(rows.Items.Count>count)rows.Items.RemoveAt(rows.Items.Count-1);
 for(int i=0;i<count;i++){
 if(rows.Items.Count<=i)rows.Items.Add(new ListViewItem(new[]{"   "+(i+1),"",""}){BackColor=dark?bg:i%2==0?Color.White:Color.FromArgb(244,241,246)});
 var r=rows.Items[i];r.BackColor=dark?bg:i%2==0?Color.White:Color.FromArgb(244,241,246);r.ForeColor=ForeColor;
 if(sources!=null){
  var src=sources[i];
  r.Text=" "+src[2];
  r.SubItems[1].Text="  "+SizeText(src[1]);
  r.SubItems[2].Text="  "+SizeText(src[0])+"/秒  ·  "+(src[3]>0?src[3]+" ms":"延迟未知")+"  ·  待收 "+src[4]+(src[5]==1?"  ·  等待对方放行":src.Length>6&&src[6]>=3?"  ·  "+src[6]+" 秒无数据":"");
  continue;
 }
 r.Text="   "+(i+1);
 r.SubItems[1].Text="  "+SizeText(data==null?job.bytes:data[i]);
 r.SubItems[2].Text="  "+(job.state=="完成"?"完成":job.state!="下载中"||phases==null||phases.Length!=count?Phase():phases[i]);}
 rows.EndUpdate();}
 Invalidate(new Rectangle(0,85,760,300));
 }
 void Write(Graphics g,string s,int x,int y,int w,bool emph=false,bool center=false){
 TextRenderer.DrawText(g,s,emph?bold:Font,new Rectangle(x,y,w,28),emph?blue:dark&&y!=277?Color.WhiteSmoke:Color.FromArgb(32,32,36),TextFormatFlags.NoPrefix|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis|TextFormatFlags.SingleLine|(center?TextFormatFlags.HorizontalCenter:TextFormatFlags.Left));}
 void Fill(Graphics g,int x,int y,int w,bool green){
 if(w<1)return;var r=new Rectangle(x,y,w,26);
 using(var brush=new LinearGradientBrush(r,green?Color.FromArgb(110,241,209):Color.FromArgb(48,102,250),green?Color.FromArgb(37,207,182):Color.FromArgb(42,54,226),0f))g.FillRectangle(brush,r);}
 protected override void OnPaint(PaintEventArgs e){
 base.OnPaint(e);if(job==null)return;Graphics g=e.Graphics;g.DrawLine(Pens.LightGray,0,43,760,43);
 if(page!=0)return;
 double speed=job.state=="下载中"?job.rate:0;
 string eta=job.Remaining();
 var names=new[]{"下载状态：","文件大小","已经下载","传输速度","剩余时间","能否续传"};
 var values=new[]{Phase(),job.total>0||job.state=="完成"?SizeText(job.total):"未知",SizeText(job.bytes)+"  ("+Fraction().ToString("0.00%")+")",SizeText((long)speed)+"/秒    "+job.SpeedStats(),eta,job.External?(job.quality=="eD2k"?"支持分块校验":job.quality=="BT"?"依赖 BT 校验":"重新下载"):job.quality!="文件"?"由媒体源决定":job.canResume?"能够":job.total==0?"检测中":"不能"};
 for(int i=0;i<6;i++){Write(g,names[i],18,88+28*i,133);Write(g,values[i],154,88+28*i,582,i==0);}
 g.FillRectangle(Brushes.WhiteSmoke,20,277,720,28);Fill(g,21,278,(int)(718*Fraction()),true);
 g.DrawRectangle(Pens.DarkGray,20,277,719,27);Write(g,Fraction().ToString("0%"),20,277,720,false,true);
 Write(g,job.quality=="文件"?job.HttpStatus():job.quality=="eD2k"?(job.edDiagnostics??job.peerStats):job.quality=="BT"?job.peerStats:job.External?"当前任务进度":"当前媒体流下载进度",20,316,720,false,true);
 int y=346;g.FillRectangle(Brushes.Gainsboro,20,y,720,28);
 long[] a=job.chunks;int n=a==null?1:a.Length;long total=job.total;
 var gaps=job.gaps;
 if(gaps!=null&&total>0){
  Fill(g,21,y+1,718,false);
  if(job.state!="完成")for(int k=0;k+1<gaps.Length;k+=2){
   int x0=(int)(718.0*gaps[k]/total),x1=(int)(718.0*gaps[k+1]/total);
   g.FillRectangle(Brushes.Gainsboro,21+x0,y+1,Math.Max(1,x1-x0),26);
  }
 }else for(int i=0;i<n;i++){
 int x=21+718*i/n,w=718*(i+1)/n-718*i/n;
 long length=i==n-1?total-total/n*i:total/n;
 double ratio=job.state=="完成"?1:a==null?Fraction():length>0?Math.Min(1,(double)a[i]/length):0;
 if(ratio>=1)g.FillRectangle(Brushes.SeaGreen,x,y+1,w,26);else Fill(g,x,y+1,(int)(ratio*w),false);
 if(i>0)g.DrawLine(Pens.DarkGray,x,y+1,x,y+26);}
 g.DrawRectangle(Pens.DarkGray,20,y,719,27);
 }
}








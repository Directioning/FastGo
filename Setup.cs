using System;
using System.IO;
using System.Linq;
using System.Text;
using System.IO.Compression;
using System.Threading.Tasks;
using System.Reflection;
using System.Diagnostics;
using System.Security.Cryptography;
using System.Windows.Forms;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Web.Script.Serialization;
using Microsoft.Win32;
[assembly:AssemblyProduct("FastGo 飞速下载器")]
[assembly:AssemblyTitle("FastGo 2.2.0 安装程序")]
[assembly:AssemblyVersion("2.2.0.0")]
[assembly:AssemblyFileVersion("2.2.0.0")]
sealed class Setup:Form {
 const string Product="FastGo 2.2",VersionDir="FastGo-2.0";
 readonly static Color Navy=Color.FromArgb(17,29,66),Blue=Color.FromArgb(44,73,235),Gray=Color.FromArgb(86,104,134);
 readonly CheckBox migrate=new CheckBox(),browser=new CheckBox(),shortcut=new CheckBox();
 readonly Button start=new Button();
 readonly Label note=new Label(),title=new Label(),descr=new Label();
 readonly ProgressBar progress=new ProgressBar();
 readonly string programs,desktop,target;
 bool running,done;
 readonly Icon mark;
 static string Hash(Stream f){using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(f)).Replace("-","");}
 static string FindPrevious(string programs){
  foreach(var ver in new[]{"1.3.3","1.3.2","1.3.1","1.3","1.2.1","1.2"}){
   var dir=Path.Combine(programs,"FastBox-"+ver,"FastBox");
   if(File.Exists(Path.Combine(dir,"queue.json")))return dir;
  }
  return null;
 }
 static void Extract(string folder,Action<int,string> step){
  step(3,"正在校验安装包…");
  using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("FastGo.zip")){
   if(stream==null||Hash(stream)!=Package.Digest)throw new IOException("安装包校验失败，请重新获取完整安装包。");
   stream.Position=0;
   using(var zip=new ZipArchive(stream,ZipArchiveMode.Read)){
    long size=zip.Entries.Sum(e=>e.Length),current=0;
    if(new DriveInfo(Path.GetPathRoot(folder)).AvailableFreeSpace<size+10485760)throw new IOException("磁盘可用空间不足。");
    foreach(var entry in zip.Entries){
     string dst=Path.GetFullPath(Path.Combine(folder,entry.FullName));
     if(!dst.StartsWith(folder+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))throw new IOException("无效的文件名");
     Directory.CreateDirectory(Path.GetDirectoryName(dst));entry.ExtractToFile(dst);
     current+=entry.Length;step(10+(int)(65*current/size),"正在安装  "+entry.Name);
    }
   }
  }
  step(78,"正在核对组件完整性…");
  foreach(string line in File.ReadAllLines(Path.Combine(folder,"SHA256.txt"))){
   using(var f=File.OpenRead(Path.Combine(folder,line.Substring(66))))
    if(Hash(f)!=line.Substring(0,64))throw new IOException("组件校验失败 "+line.Substring(66));
  }
 }
 static string Install(string programs,string desktop,bool migrate,bool browser,bool shortcut,Action<int,string> step){
  string parent=Path.Combine(programs,VersionDir),dest=Path.Combine(parent,"FastGo");
  string stage=Path.Combine(parent,"stage-"+Guid.NewGuid().ToString("N"));
  Directory.CreateDirectory(stage);Extract(stage,step);
  string source=Directory.Exists(dest)?dest:migrate?FindPrevious(programs):null;
  if(source!=null){
   step(88,"正在保留任务和偏好设置…");
   foreach(string f in new[]{"queue.json","locations.json","theme.dark","preferences.json","clipboard.off",@"cache\dht.dat"}){
    if(!File.Exists(Path.Combine(source,f)))continue;
    Directory.CreateDirectory(Path.GetDirectoryName(Path.Combine(stage,f)));
    File.Copy(Path.Combine(source,f),Path.Combine(stage,f));
   }
  }
  string manifest=Path.Combine(dest,"native-host.json");
  string json=new JavaScriptSerializer().Serialize(new{name="com.fastbox.desktop",description="FastGo Desktop",path=Path.Combine(dest,"FastGoHost.exe"),type="stdio",allowed_origins=new[]{"chrome-extension://memmfgejnelbjifolhapmjggejbadcfp/"}});
  File.WriteAllText(Path.Combine(stage,"native-host.json"),json,new UTF8Encoding(false));
  string previous=Path.Combine(parent,"previous-"+Guid.NewGuid().ToString("N"));
  if(Directory.Exists(dest))Directory.Move(dest,previous);
  try{Directory.Move(stage,dest);}catch{if(Directory.Exists(previous)&&!Directory.Exists(dest))Directory.Move(previous,dest);throw;}
  step(93,"正在设置桌面和浏览器…");
  if(shortcut){
   Directory.CreateDirectory(desktop);
   dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
   dynamic link=shell.CreateShortcut(Path.Combine(desktop,Product+".lnk"));
   link.TargetPath=Path.Combine(dest,"FastGo.exe");link.WorkingDirectory=dest;link.IconLocation=Path.Combine(dest,"FastGo.ico")+",0";link.Description="FastGo 飞速下载器";link.Save();
  }
  if(browser)foreach(string name in new[]{@"Google\Chrome",@"Microsoft\Edge"}){
   using(var k=Registry.CurrentUser.CreateSubKey(@"Software\"+name+@"\NativeMessagingHosts\com.fastbox.desktop"))k.SetValue("",manifest);
  }
  if(string.Equals(dest,Registration.Home,StringComparison.OrdinalIgnoreCase))Registration.Register(dest,Registration.Key);
  step(100,"安装完成");
  return Path.Combine(dest,"FastGo.exe");
 }
 static Font Face(int size,bool bold=false){return new Font("Microsoft YaHei UI",size,bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel);}
 void Put(Control c,string text,int y,int height){c.Text=text;c.SetBounds(308,y,384,height);Controls.Add(c);}
 Setup(){
  programs=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Programs");
  desktop=Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
  target=Path.Combine(programs,VersionDir,"FastGo");
  Text="安装 FastGo 2.2.0";Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
  using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("FastGo.ico"))mark=new Icon(stream,128,128);
  Font=Face(14);ForeColor=Navy;BackColor=Color.White;DoubleBuffered=true;
  AutoScaleMode=AutoScaleMode.None;ClientSize=new Size(730,460);StartPosition=FormStartPosition.CenterScreen;FormBorderStyle=FormBorderStyle.FixedSingle;MaximizeBox=false;
  Put(title,"安装 FastGo 2.2.0",36,48);title.Font=Face(26,true);
  Put(descr,"默认低占用，随时切换全速。",91,42);descr.ForeColor=Gray;
  Put(shortcut,"创建桌面快捷方式",152,31);shortcut.Checked=true;
  Put(migrate,"复制旧版任务与设置（含定时任务）",194,31);
  migrate.Enabled=!Directory.Exists(target)&&FindPrevious(programs)!=null;migrate.Checked=migrate.Enabled;
  if(Directory.Exists(target))migrate.Text="检测到已有版本，将保留当前任务和设置";
  else if(!migrate.Enabled)migrate.Text="未检测到旧版下载记录";
  Put(browser,"连接 Chrome 和 Edge（需手动加载扩展）",236,31);
  Put(note,"安装到当前用户目录\r\n"+target,290,72);note.Font=Face(12);note.ForeColor=Gray;
  Put(progress,"",338,8);progress.Visible=false;
  Put(start,"安装 FastGo",370,52);start.Font=Face(16,true);start.ForeColor=Color.White;start.BackColor=Blue;start.FlatStyle=FlatStyle.Flat;start.FlatAppearance.BorderSize=0;start.Cursor=Cursors.Hand;
  start.Click+=(s,e)=>RunInstall();FormClosing+=(s,e)=>e.Cancel=running;
 }
 protected override void OnPaint(PaintEventArgs e){
  base.OnPaint(e);var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;
  using(var bg=new LinearGradientBrush(new Rectangle(0,0,266,460),Navy,Color.FromArgb(36,65,205),58f))g.FillRectangle(bg,0,0,266,460);
  for(int i=0;i<15;i++)using(var p=new Pen(Color.FromArgb(60+i*7,64,228,225),1.5f))g.DrawBezier(p,-10,308+i*8,107,222+i*10,182,499-i*9,266,285+i*9);
  g.DrawIcon(mark,new Rectangle(37,54,90,90));
  using(var titleFont=new Font("Segoe UI",38,FontStyle.Bold,GraphicsUnit.Pixel))g.DrawString("FastGo",titleFont,Brushes.White,32,151);
  using(var body=Face(16,true))g.DrawString("飞速下载器",body,Brushes.White,37,212);
  using(var small=Face(12))g.DrawString("WINDOWS   /   x64     •     2.2.0",small,Brushes.White,36,413);
 }
 async void RunInstall(){
  if(done){try{Process.Start(new ProcessStartInfo(Path.Combine(target,"FastGo.exe")){WorkingDirectory=target});Close();}catch(Exception ex){MessageBox.Show(this,ex.Message);}return;}
  if(Process.GetProcessesByName("FastGo").Length>0||Process.GetProcessesByName("FastBox").Length>0){MessageBox.Show(this,"请先从系统托盘完全退出 FastGo 和 FastBox，避免正在写入的任务记录丢失。");return;}
  bool copy=migrate.Checked,native=browser.Checked,link=shortcut.Checked;
  running=true;start.Enabled=migrate.Enabled=browser.Enabled=shortcut.Enabled=false;progress.Visible=true;start.Text="正在安装…";
  try{
   await Task.Run(()=>Install(programs,desktop,copy,native,link,(n,msg)=>BeginInvoke(new Action(()=>{progress.Value=n;note.Text=msg;}))));
   title.Text="FastGo 已准备就绪";descr.Text=native?"请在浏览器扩展管理页加载新目录中的 Extension 文件夹。":"复制下载链接，即可在 FastGo 中选择任务。";
   done=true;start.Text="启动 FastGo";
  }catch(Exception ex){
   MessageBox.Show(this,ex.Message,"安装失败",MessageBoxButtons.OK,MessageBoxIcon.Error);start.Text="重试安装";progress.Visible=false;shortcut.Enabled=browser.Enabled=true;migrate.Enabled=copy;
  }finally{running=false;start.Enabled=true;}
 }
 [STAThread]static int Main(string[] args){
  Application.EnableVisualStyles();
  if(args.Length==1&&args[0]=="--upgrade-current-user"){
   if(!File.Exists(Path.Combine(Registration.Home,"FastGo.exe")))return 2;
   if(Process.GetProcessesByName("FastGo").Length>0||Process.GetProcessesByName("FastBox").Length>0)return 3;
   try{Install(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Programs"),"",true,false,false,(n,msg)=>{});return 0;}
   catch{return 4;}
  }
  if(args.Length==2&&args[0]=="--test-install"){
   string root=Path.GetFullPath(args[1]);
   try{Install(Path.Combine(root,"Programs"),Path.Combine(root,"Desktop"),true,false,true,(n,msg)=>{});return 0;}
   catch(Exception ex){File.WriteAllText(Path.Combine(root,"error.txt"),ex.ToString());return 1;}
  }
  using(var f=new Setup()){
   if(args.Length==2&&args[0]=="--preview"){
    f.StartPosition=FormStartPosition.Manual;f.Location=new Point(-12000,-12000);f.ShowInTaskbar=false;f.Show();
    using(var bmp=new Bitmap(f.Width,f.Height)){f.DrawToBitmap(bmp,new Rectangle(Point.Empty,f.Size));bmp.Save(args[1],System.Drawing.Imaging.ImageFormat.Png);}return 0;
   }
   Application.Run(f);
  }return 0;
 }
}








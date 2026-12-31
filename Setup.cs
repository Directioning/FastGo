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
[assembly:AssemblyTitle("FastGo 2.4.1 安装程序")]
[assembly:AssemblyVersion("2.4.1.0")]
[assembly:AssemblyFileVersion("2.4.1.0")]
sealed class Setup:Form {
 const string VersionDir="FastGo-2.0"; // Keep the existing per-user installation path.
 static readonly string Product="FastGo "+typeof(Setup).Assembly.GetName().Version.ToString(2);
 readonly static Color Navy=Color.FromArgb(17,29,66),Blue=Color.FromArgb(44,73,235),Gray=Color.FromArgb(86,104,134);
 readonly CheckBox protocols=new CheckBox(),migrate=new CheckBox(),browser=new CheckBox(),shortcut=new CheckBox();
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
 // Only files created by this attempt are candidates for rollback cleanup.
 // Never enumerate a failed install or trust a manifest found on disk.
 sealed class StageFiles {
  readonly string root;
  readonly System.Collections.Generic.Dictionary<string,string> created=new System.Collections.Generic.Dictionary<string,string>();
  public StageFiles(string folder){root=folder;}
  public void Write(string path,Stream source){
   Directory.CreateDirectory(Path.GetDirectoryName(path));
   using(var output=new FileStream(path,FileMode.CreateNew,FileAccess.ReadWrite,FileShare.None)){
    try{source.CopyTo(output);}
    finally{
     // Capture even a partial extraction while we still own the file.
     try{output.Position=0;created[path]=Hash(output);}
     catch(IOException ex){Trace.WriteLine(ex.Message);}
    }
   }
  }
  public void Clean(){
   if(!Directory.Exists(root))return;
   foreach(var file in created){
    try{
     if(!file.Key.StartsWith(root+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))continue;
     string path=root;
     if(!Plain(Path.GetDirectoryName(root))||!Plain(root))return;
     bool safe=true;
     foreach(string part in file.Key.Substring(root.Length+1).Split('\\','/')){
      path=Path.Combine(path,part);
      if(!Plain(path)){safe=false;break;}
     }
     if(!safe||HashFile(path)!=file.Value)continue;
     File.Delete(path);
     for(string dir=Path.GetDirectoryName(path);dir!=root;dir=Path.GetDirectoryName(dir)){
      if(!Plain(dir)||Directory.EnumerateFileSystemEntries(dir).Any())break;
      Directory.Delete(dir,false);
     }
    }catch(Exception ex){Trace.WriteLine(ex.Message);}
   }
   try{if(Plain(root))Directory.Delete(root,false);}
   catch(Exception ex){Trace.WriteLine(ex.Message);}
  }
 }
 static void Extract(string folder,Action<int,string> step,StageFiles files){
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
     using(var input=entry.Open())files.Write(dst,input);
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
 static bool Plain(string path){return (File.GetAttributes(path)&FileAttributes.ReparsePoint)==0;}
 static void TrimDuplicates(string parent,string dest,string keep){
  // Keep one full rollback. Never recurse, never trust paths from old manifests.
  try{
   if(!Plain(parent)||!Plain(dest))return;
   var known=File.ReadAllLines(Path.Combine(dest,"SHA256.txt")).Where(x=>x.Length>66).ToArray();
   foreach(string old in Directory.GetDirectories(parent,"previous-*")){
    Guid id;
    if(old==keep||!Guid.TryParseExact(Path.GetFileName(old).Substring(9),"N",out id)||!Plain(old))continue;
    string marker=Path.Combine(old,".fastgo-rollback");
    if(!File.Exists(marker)||!Plain(marker)||File.ReadAllText(marker)!=Path.GetFileName(old))continue;
    string manifest=Path.Combine(old,"SHA256.txt"),exe=Path.Combine(old,"FastGo.exe");
    if(!File.Exists(manifest)||!Plain(manifest)||!File.Exists(exe)||!Plain(exe)||new FileInfo(manifest).Length>1048576)continue;
    var listed=new System.Collections.Generic.HashSet<string>(File.ReadAllLines(manifest));
    if(!listed.Contains(HashFile(exe)+"  FastGo.exe"))continue;
    foreach(string line in known){
     if(!listed.Contains(line))continue;
     string relative=line.Substring(66);
     if(relative=="FastGo.exe"||Path.IsPathRooted(relative)||relative.Contains("..")||relative.Contains(":"))continue;
     string path=old;
     bool safe=true;
     foreach(string part in relative.Split('\\','/')){
      path=Path.Combine(path,part);
      if(!File.Exists(path)&&!Directory.Exists(path)||!Plain(path)){safe=false;break;}
     }
     if(!safe||!File.Exists(path))continue;
     try{if(HashFile(path)==line.Substring(0,64)){
      File.Delete(path);
      // Only prune empty parents of verified duplicates. Never walk the backup tree.
      for(string dir=Path.GetDirectoryName(path);dir!=old&&dir.StartsWith(old+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase);dir=Path.GetDirectoryName(dir)){
       if(!Plain(dir)||Directory.EnumerateFileSystemEntries(dir).Any())break;
       Directory.Delete(dir,false);
      }
     }}catch(IOException){}catch(UnauthorizedAccessException){}
    }
   }
  }catch(Exception ex){Trace.WriteLine(ex.Message);}
 }
 static string HashFile(string path){using(var f=File.OpenRead(path))return Hash(f);}
 static string Install(string programs,string desktop,bool migrate,bool browser,bool shortcut,Action<int,string> step,bool associate=false){
  string parent=Path.Combine(programs,VersionDir),dest=Path.Combine(parent,"FastGo");
  string stage=Path.Combine(parent,"stage-"+Guid.NewGuid().ToString("N"));
  var files=new StageFiles(stage);
  Directory.CreateDirectory(stage);
  try{
  Extract(stage,step,files);
  string source=Directory.Exists(dest)?dest:migrate?FindPrevious(programs):null;
  if(source!=null){
   step(88,"正在保留任务和偏好设置…");
   foreach(string f in new[]{"queue.json","queue.json.bak","queue.json.new","locations.json","locations.json.bak","theme.dark","preferences.json","preferences.json.bak","clipboard.off",@"cache\dht.dat"}){
    if(!File.Exists(Path.Combine(source,f)))continue;
    using(var input=File.OpenRead(Path.Combine(source,f)))
     files.Write(Path.Combine(stage,f),input);
   }
  }
  string manifest=Path.Combine(dest,"native-host.json");
  string json=new JavaScriptSerializer().Serialize(new{name="com.fastbox.desktop",description="FastGo Desktop",path=Path.Combine(dest,"FastGoHost.exe"),type="stdio",allowed_origins=new[]{"chrome-extension://memmfgejnelbjifolhapmjggejbadcfp/"}});
  using(var input=new MemoryStream(Encoding.UTF8.GetBytes(json)))
   files.Write(Path.Combine(stage,"native-host.json"),input);
  string previous=Path.Combine(parent,"previous-"+Guid.NewGuid().ToString("N"));
  string shortcutPath=shortcut?Path.Combine(desktop,Product+".lnk"):null;
  byte[] oldLink=shortcut&&File.Exists(shortcutPath)?File.ReadAllBytes(shortcutPath):null;
  var undo=new System.Collections.Generic.Stack<Action>();
  if(Directory.Exists(dest))Directory.Move(dest,previous);
  bool moved=false;
  try{
   Directory.Move(stage,dest);moved=true;
  step(93,"正在设置桌面和浏览器…");
  if(shortcut){
   Directory.CreateDirectory(desktop);
   dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
   undo.Push(()=>{if(oldLink==null)File.Delete(shortcutPath);else File.WriteAllBytes(shortcutPath,oldLink);});
   dynamic link=shell.CreateShortcut(shortcutPath);
   link.TargetPath=Path.Combine(dest,"FastGo.exe");link.WorkingDirectory=dest;link.IconLocation=Path.Combine(dest,"FastGo.ico")+",0";link.Description="FastGo 飞速下载器";link.Save();
  }
  if(browser)foreach(string name in new[]{@"Google\Chrome",@"Microsoft\Edge"}){
   string key=@"Software\"+name+@"\NativeMessagingHosts\com.fastbox.desktop";
   using(var k=Registry.CurrentUser.CreateSubKey(key)){
    object old=k.GetValue("",null,RegistryValueOptions.DoNotExpandEnvironmentNames);
    var kind=old==null?RegistryValueKind.String:k.GetValueKind("");
    undo.Push(()=>{using(var prev=Registry.CurrentUser.CreateSubKey(key)){if(old==null)prev.DeleteValue("",false);else prev.SetValue("",old,kind);}});
    k.SetValue("",manifest);
   }
  }
  if(string.Equals(dest,Registration.Home,StringComparison.OrdinalIgnoreCase))Registration.Register(dest,Registration.Key);
  }catch{
   foreach(var restore in undo)try{restore();}catch(Exception ex){Trace.WriteLine(ex.Message);}
   if(moved)Directory.Move(dest,stage);
   if(Directory.Exists(previous)&&!Directory.Exists(dest))Directory.Move(previous,dest);
   if(string.Equals(dest,Registration.Home,StringComparison.OrdinalIgnoreCase)&&File.Exists(Path.Combine(dest,"Uninstall.exe"))){
    try{Registration.Register(dest,Registration.Key);}catch(Exception ex){Trace.WriteLine(ex.Message);}
   }
   throw;
  }
  if(associate)try{Registration.AddLinks(dest);}catch(Exception ex){MessageBox.Show("协议关联未完全设置。"+ex.Message,"FastGo");}
  if(Directory.Exists(previous)){
   try{
    if(Plain(previous)){
     using(var marker=new StreamWriter(new FileStream(Path.Combine(previous,".fastgo-rollback"),FileMode.CreateNew,FileAccess.Write)))
      marker.Write(Path.GetFileName(previous));
    }
   }catch(Exception ex){Trace.WriteLine(ex.Message);}
   TrimDuplicates(parent,dest,previous);
  }
  step(100,"安装完成");
  return Path.Combine(dest,"FastGo.exe");
  }catch{
   files.Clean();
   throw;
  }
 }
 static Font Face(int size,bool bold=false){return new Font("Microsoft YaHei UI",size,bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel);}
 void Put(Control c,string text,int y,int height){c.Text=text;c.SetBounds(308,y,384,height);Controls.Add(c);}
 Setup(){
  programs=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Programs");
  desktop=Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
  target=Path.Combine(programs,VersionDir,"FastGo");
  Text="安装 FastGo 2.4.1";Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
  using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("FastGo.ico"))mark=new Icon(stream,128,128);
  Font=Face(14);ForeColor=Navy;BackColor=Color.White;DoubleBuffered=true;
  AutoScaleMode=AutoScaleMode.None;ClientSize=new Size(730,460);StartPosition=FormStartPosition.CenterScreen;FormBorderStyle=FormBorderStyle.FixedSingle;MaximizeBox=false;
  Put(title,"安装 FastGo 2.4.1",36,48);title.Font=Face(26,true);
  Put(descr,"默认低占用，随时切换全速。",91,42);descr.ForeColor=Gray;
  Put(shortcut,"创建桌面快捷方式",152,31);shortcut.Checked=true;
  Put(migrate,"复制旧版任务与设置（含定时任务）",194,31);
  migrate.Enabled=!Directory.Exists(target)&&FindPrevious(programs)!=null;migrate.Checked=migrate.Enabled;
  if(Directory.Exists(target))migrate.Text="检测到已有版本，将保留当前任务和设置";
  else if(!migrate.Enabled)migrate.Text="未检测到旧版下载记录";
  Put(browser,"连接 Chrome 和 Edge（需手动加载扩展）",236,31);
  Put(protocols,"关联未被占用的 magnet 和 ed2k 链接",269,31);
  Put(note,"安装到当前用户目录\r\n"+target,301,45);note.Font=Face(12);note.ForeColor=Gray;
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
  using(var small=Face(12))g.DrawString("WINDOWS   /   x64     •     2.4.1",small,Brushes.White,36,413);
 }
 async void RunInstall(){
  if(done){try{Process.Start(new ProcessStartInfo(Path.Combine(target,"FastGo.exe")){WorkingDirectory=target});Close();}catch(Exception ex){MessageBox.Show(this,ex.Message);}return;}
  if(Process.GetProcessesByName("FastGo").Length>0||Process.GetProcessesByName("FastBox").Length>0){MessageBox.Show(this,"请先从系统托盘完全退出 FastGo 和 FastBox，避免正在写入的任务记录丢失。");return;}
  bool copy=migrate.Checked,native=browser.Checked,link=shortcut.Checked,associate=protocols.Checked;
  running=true;protocols.Enabled=false;start.Enabled=migrate.Enabled=browser.Enabled=shortcut.Enabled=false;progress.Visible=true;start.Text="正在安装…";
  try{
   await Task.Run(()=>Install(programs,desktop,copy,native,link,(n,msg)=>BeginInvoke(new Action(()=>{progress.Value=n;note.Text=msg;})),associate));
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











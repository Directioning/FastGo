using System;
using System.Drawing;
using System.Windows.Forms;
using System.Collections.Generic;

partial class App {
 static bool english;
 static readonly Dictionary<string,string> En=new Dictionary<string,string>{
  {"全部任务成功后将倒计时 60 秒关机。请先保存其他工作。点击红色提示可取消。","Shutdown starts 60 seconds after all downloads succeed. Save your work first. Click the red notice to cancel."},
  {"仅本次生效","This session only"},
  {"aria2 已就绪","aria2 is ready"},
  {"使用剪贴板中的地址重新下载？旧分段将保留，不与新地址混用。\n","Restart using the clipboard URL? Existing parts will be kept separate.\n"},
  {"更新地址","Update URL"},
  {"无 Tracker 的磁力链接会使用公共 Tracker。BT 下载会向其他节点公开 IP，并在下载时上传数据。完成后停止做种。全速磁力任务使用 libtorrent，其他任务使用 aria2。继续吗？","Trackerless magnets use public trackers. Peers see your IP and receive data during downloads. Seeding stops on completion. Full-speed magnets use libtorrent. Continue?"},
  {"BT 下载","BT download"},
  {"FastGo 将连接电驴服务器查询来源，并直接从资源节点下载。服务器和节点可看到你的 IP 和文件标识。本功能不上传文件，不使用代理框。是否继续？","FastGo contacts eD2k servers and downloads directly from peers. They see your IP and file ID. No files are uploaded. The proxy field does not apply. Continue?"},
  {"电驴下载","eD2k download"},
  {"没有需要重试的失败任务。","No failed downloads to retry."},
  {"目录不存在或暂时无法访问。\n","Folder missing or inaccessible.\n"},
  {"将链接交给 BT 组件下载内容？选否仅保存种子文件。","Download the contents using BT? Choose No to save only the torrent file."},
  {"请先填入链接","Enter a URL first."},
  {"请先处理暂停或失败的任务","Resolve paused or failed tasks first."},
  {"请先添加下载任务","Add a download first."},
  {"请选择未来的时间","Choose a future time."},
  {"地址格式错误","Invalid URL."},
  {"需要有效的 BT v1 磁力链接","Enter a valid BT v1 magnet link."},
  {"种子文件不存在","Torrent file not found."},
  {"已取消 BT 任务","BT download cancelled."},
  {"已取消电驴任务","eD2k download cancelled."},
  {"需要完整的单个文件地址","Enter a complete URL for one file."},
  {"请勿把密码放在地址中，FTP 用户名在弹窗输入","Remove credentials from the URL. Enter your FTP username when prompted."},
  {"同一资源已在下载或排队，请查看已有任务。","This download is already active or queued."},

  {"飞速下载器   /   2.3.26","DOWNLOADS   /   2.3.26"},{"低占用","Eco"},{"全速","Full speed"},{"工具与设置","Settings"},
  {"新建下载","New task"},{"批量分隔：换行、空格、逗号或分号","Split by line, space, comma or semicolon"},
  {"打开种子","Torrent"},{"剪贴板下载提示  ·  开","Clipboard  ·  On"},{"剪贴板下载提示  ·  关","Clipboard  ·  Off"},
  {"粘贴","Paste"},{"＋ 添加下载","＋ Add"},{"分段","Parts"},{"并行","Jobs"},{"保存到","Save to"},{"选择目录","Browse"},{"代理","Proxy"},
  {"全部任务","All tasks"},{"排队","Queued"},{"下载中","Active"},{"暂停","Paused"},{"完成","Done"},{"已完成","Done"},{"定时","Timed"},{"失败","Failed"},
  {"文件","File"},{"最佳","Best"},{"自动","Auto"},{"音频","Audio"},{"媒体","Media"},
  {"重试失败项","Retry failed"},{"继续 / 重试","Resume"},{"打开文件位置","Show folder"},{"详情","Details"},{"移除记录","Remove"},
  {"文件名","File name"},{"类型","Type"},{"状态","Status"},{"下载进度","Progress"},{"速度","Speed"},{"剩余时间","Time left"},
  {"全速模式","Full speed"},{"低占用模式","Eco mode"},{"下载限速","Speed limit"},{"浏览器扩展","Browser extension"},
  {"更新视频组件","Update media tools"},{"切换浅色模式","Light theme"},{"切换深色模式","Dark theme"},
  {"关闭剪贴板下载提示","Disable clipboard detection"},{"开启剪贴板下载提示","Enable clipboard detection"},
  {"关闭完成通知","Disable completion notifications"},{"开启完成通知","Enable completion notifications"},
  {"关闭托盘常驻（点 × 退出）","Exit when closed"},{"开启托盘常驻（点 × 隐藏）","Hide to tray when closed"},
  {"定时添加输入框里的任务","Schedule downloads"},{"取消自动关机","Cancel shutdown"},{"当前队列全部完成后关机","Shut down after downloads"},
  {"安装 / 检查 BT 组件","Check BT engine"},{"查看当前安装目录","Open installation folder"},{"退出 FastGo","Quit FastGo"},
  {"复制文件路径","Copy path"},{"复制下载链接","Copy link"},{"任务详情","Details"},{"优先下载 / 恢复普通顺序","Toggle priority"},
  {"镜像来源与校验…","Mirrors and verification"},{"查看 SHA-256","Show SHA-256"},{"定时下载","Schedule"},{"更新下载地址（从剪贴板）","Replace link from clipboard"},{"设置 FTP 账号","FTP credentials"},
  {"还没有下载任务\r\n\r\n复制链接，或将下载地址、种子文件拖到这里","No downloads yet\r\n\r\nCopy a link or drop a URL or torrent file here."},
  {"没有匹配的任务，试试其他关键词或筛选条件","No matching downloads. Change the filter or search term."}
 };
 static string Tr(string text){
  string value;
  return english&&text!=null&&En.TryGetValue(text,out value)?value:text;
 }
 void SetLocale(){
  english=opts.English;
  Text=english?"FastGo 2.3.26  ·  Download Manager":"FastGo 2.3.26  ·  飞速下载器";
  foreach(ComboBox box in new[]{filter,mode}){
   box.FormattingEnabled=true;box.Format-=FormatOption;box.Format+=FormatOption;box.Refresh();
  }
  foreach(ToolStripItem item in list.ContextMenuStrip.Items){
   if(item.Tag==null)item.Tag=item.Text;
   item.Text=Tr((string)item.Tag);
  }
  NativeHint(proxy.Handle,0x1501,new IntPtr(1),english?"HTTP files and media only":"仅 HTTP(S) 文件和媒体");
  tips.SetToolTip(proxy,english?"HTTP proxy for files. Media also supports SOCKS5. BT, eD2k, FTP, FTPS and SFTP ignore this field.":"普通文件支持 HTTP 代理，媒体另支持 SOCKS5。BT、电驴、FTP、FTPS、SFTP 不使用此代理框。");
  NativeHint(search.Handle,0x1501,new IntPtr(1),english?"Search files or URLs":"搜索文件或地址");
  EmptyState();Invalidate(true);
 }
 void FormatOption(object sender,ListControlConvertEventArgs e){e.Value=Tr(Convert.ToString(e.ListItem));}
}







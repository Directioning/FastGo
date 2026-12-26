using System;
using System.Drawing;
using System.Windows.Forms;
using System.Collections.Generic;

partial class App {
 static bool english;
 static readonly Dictionary<string,string> En=new Dictionary<string,string>{
  {"飞速下载器   /   2.2.0","DOWNLOADS   /   2.2.0"},{"低占用","Eco"},{"全速","Full speed"},{"工具与设置","Settings"},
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
  Text=english?"FastGo 2.2.0  ·  Download Manager":"FastGo 2.2.0  ·  飞速下载器";
  foreach(ComboBox box in new[]{filter,mode}){
   box.FormattingEnabled=true;box.Format-=FormatOption;box.Format+=FormatOption;box.Refresh();
  }
  foreach(ToolStripItem item in list.ContextMenuStrip.Items){
   if(item.Tag==null)item.Tag=item.Text;
   item.Text=Tr((string)item.Tag);
  }
  NativeHint(search.Handle,0x1501,new IntPtr(1),english?"Search files or URLs":"搜索文件或地址");
  EmptyState();Invalidate(true);
 }
 void FormatOption(object sender,ListControlConvertEventArgs e){e.Value=Tr(Convert.ToString(e.ListItem));}
}







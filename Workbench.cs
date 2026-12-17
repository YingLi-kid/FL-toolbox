using System.IO;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;

public partial class Tool{
 bool busy;
 readonly string rootDir=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),"FL Toolbox");
 string report="",fbStatus="尚未检测 Fastboot",rootStatus="检测只读取系统信息，不请求超级用户权限。";
 Snapshot backup; BootImage choice;
 string SafeDir(string kind){string dir=Path.Combine(rootDir,kind,DateTime.Now.ToString("yyyyMMdd-HHmmss")+"-"+Guid.NewGuid().ToString("N")[..6]);Directory.CreateDirectory(dir);return dir;}
 void Workbench(int n){
 var stack=new StackPanel{Margin=new Thickness(0,0,5,0)};
 Panel.Children.Add(new ScrollViewer{Content=stack,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled});
 void Section(string name,string sub,bool hero,params (string,Action)[] actions){
 var box=new StackPanel();var title=T(name,hero?21:16,hero?"White":ink,true);title.TextWrapping=TextWrapping.Wrap;box.Children.Add(title);
 var txt=T(sub,13,hero?"#E4E0FF":muted);txt.TextWrapping=TextWrapping.Wrap;txt.TextTrimming=TextTrimming.None;txt.LineHeight=22;txt.Margin=new Thickness(0,6,0,0);box.Children.Add(txt);
 if(actions.Length>0){var row=new WrapPanel();foreach(var (caption,action) in actions){
 bool risk=caption.StartsWith("写入")||caption.StartsWith("恢复");
 var b=Btn(caption,action,risk?"#FFE9E1":hero?"#C8FC9C":"#EDEAFF");b.Foreground=B(risk?"#A2371F":hero?"#273A1D":"#4938AD");b.FontSize=13;b.Margin=new Thickness(0,13,9,0);b.Padding=new Thickness(14,8,14,8);row.Children.Add(b);
 }box.Children.Add(row);}
 var card=Card(box);card.Margin=new Thickness(0,0,0,12);card.Padding=new Thickness(21,16,21,17);
 if(hero)card.Background=new LinearGradientBrush(B("#272245").Color,B("#5745B3").Color,16);stack.Children.Add(card);}
 string current=id==""?"ADB 未连接":$"{D("型号")}    /    {D("设备代号")}    ·    Android {D("Android")}    ·    {D("系统版本")}";
 string file=choice?.ToString()??"尚未选择镜像";
 if(n==5){
 Section("01    连接与模式",current+"\n"+fbStatus,true,("检测 Fastboot",()=>Job(DetectFb)),("进入 Bootloader",()=>Reboot("bootloader")),("进入 Recovery",()=>Reboot("recovery")),("重启到系统",()=>Reboot("")));
 Section("02    启动分区备份",backup==null?"读取当前槽的 boot 或 init_boot，需要手机已有 Root 并授权。备份可能已修补。":backup.Device.Label+"\n"+backup.Image.FileName,false,("备份当前槽",()=>Job(Backup)),("加载已有备份",()=>Job(LoadBackup)),("打开目录",Files));
 Section("03    刷写前检查",file+"\n仅支持已解锁的 A/B 设备。需核对同机同版本备份，写入前再次验证设备、活动槽、容量和哈希。",false,("选择 IMG",()=>Job(Choose)),("检查刷写条件",()=>Job(()=>Flash(false,false))),("写入当前槽",()=>Job(()=>Flash(true,false))),("恢复备份",()=>Job(()=>Flash(true,true))));
 Section("固件版本核对",backup==null?"备份记录会保存机型、版本与活动槽。Fastboot 无法自动判断 IMG 所属的系统版本。":("备份固件  "+backup.Device.Build+"    ·    ADB 当前固件  "+D("系统版本")+"。请用原厂固件信息核对版本。"),false,("核对 OTA 包",()=>Job(()=>Archive(false))),("镜像工具",()=>ShowPage(7)));
 }else if(n==6){
 Section("Root 环境",current+"\n"+rootStatus,true,("检测环境",()=>Job(ScanRoot)),("安装管理器 APK",Install),("打开 Magisk",()=>Job(LaunchManager)),("检查模块 ZIP",()=>Job(()=>Archive(true))));
 Section("01    准备原厂镜像","选择与当前系统版本完全一致的原厂镜像。已有 Root 的分区备份可能含补丁，请勿重复修补。\n"+file,false,("提取 ROM",()=>Job(Extract)),("选择 IMG",()=>Job(Choose)),("发送到手机下载目录",()=>Job(Push)));
 Section("02    在本机修补并回收","在手机 Magisk 中选择「安装 → 选择并修补一个文件」，完成后选择对应的输出。回收后不会自动刷写。",false,("取回修补镜像",()=>Job(Pull)),("前往刷机中心",()=>ShowPage(5)),("官方安装说明",()=>Open("https://topjohnwu.github.io/Magisk/install.html")));
 }else{
 Section("本地固件与镜像","读取 ZIP、TGZ 或 TAR.GZ 中独立的 boot.img 和 init_boot.img。不会运行固件内的刷机脚本。",true,("提取启动镜像",()=>Job(Extract)),("检查单个 IMG",()=>Job(Choose)),("核对 OTA 包",()=>Job(()=>Archive(false))),("打开工作目录",Files));
 Section("已选镜像",choice==null?file:file+"\n"+choice.FileName+"\nSHA-256   "+choice.Hash,false,("复制哈希",()=>{if(choice!=null){Clipboard.SetText(choice.Hash);Note("已复制 SHA-256");}else Note("请先选择 IMG");}),("比对 SHA-256",()=>Job(Compare)),("前往 Root 管理",()=>ShowPage(6)));
 Section("校验说明","镜像头可判断基本类型，SHA-256 可与可信来源比对。两者都无法单独证明镜像适配你的机型和系统版本。",false);
 }
 if(report!=""){Section("最近结果",report,false);var result=stack.Children[stack.Children.Count-1];stack.Children.Remove(result);stack.Children.Insert(1,result);}
 }
 void Open(string path){try{Process.Start(new ProcessStartInfo(path){UseShellExecute=true});}catch(Exception ex){Note(ex.Message);}}
 void Files(){Directory.CreateDirectory(rootDir);Open(rootDir);}
 void Done(string result){report=result;Note(result.Replace("\n","  ·  "));}
 async void Job(Func<Task> work){
 if(busy||working||polling){Note("正在执行其他操作，请稍后再试");return;}
 busy=true;Nav.IsEnabled=Panel.IsEnabled=Refresh.IsEnabled=Devices.IsEnabled=false;Note("正在处理，请稍候…");report="";
 try{await work();if(report=="")Note("操作已取消");}catch(Exception ex){Done("未完成  ·  "+ex.Message);MessageBox.Show(this,report,"FL 工具箱",MessageBoxButton.OK,MessageBoxImage.Warning);}
 finally{busy=false;Nav.IsEnabled=Panel.IsEnabled=Refresh.IsEnabled=Devices.IsEnabled=true;ShowPage(page);}
 }
 bool Confirm(string text)=>MessageBox.Show(this,text,"请核对设备和操作",MessageBoxButton.YesNo,MessageBoxImage.Warning,MessageBoxResult.No)==MessageBoxResult.Yes;
 string Input(string title,string prompt,string[] options=null){
 var w=new Window{Owner=this,Width=570,SizeToContent=SizeToContent.Height,WindowStartupLocation=WindowStartupLocation.CenterOwner,Title=title,ResizeMode=ResizeMode.NoResize,FontFamily=FontFamily};
 var box=new StackPanel{Margin=new Thickness(22)};w.Content=box;var t=T(prompt);t.TextWrapping=TextWrapping.Wrap;t.TextTrimming=TextTrimming.None;t.LineHeight=23;box.Children.Add(t);
 var field=new TextBox{Padding=new Thickness(8)};var select=new ComboBox{ItemsSource=options,Padding=new Thickness(8)};
 Control c=options==null?field:select;c.Margin=new Thickness(0,15,0,15);box.Children.Add(c);
 var row=Row();row.Children.Add(Btn("取消",()=>w.DialogResult=false));row.Children.Add(Btn("确认",()=>w.DialogResult=true));box.Children.Add(row);
 return w.ShowDialog()==true?(options==null?field.Text.Trim():select.SelectedItem as string):null;
 }
 string Pick(string filter){var p=new OpenFileDialog{Filter=filter};return p.ShowDialog(this)==true?p.FileName:null;}
 string Serial()=>id!=""?id:throw new Exception(message);
}


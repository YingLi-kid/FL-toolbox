using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Input;
using System.Windows.Threading;
using System.Windows.Media.Imaging;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Win32;

public partial class Tool: Window {
 const string ink="#201F3D",muted="#676C83",green="#5943CE";
 readonly string folder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures),"FL 工具箱");
 string[] pages={"设备概览","应用管理","屏幕工具","设备信息","操作记录","刷机中心","Root 管理","镜像工具","关于与开源"};
 string[] glyphs={"overview","apps","screen","chip","history","flash","root","rom","about"};
 List<string> log=new();
 Dictionary<string,string> data=new();
 string id="",last="",message="请通过 USB 连接手机";
 int page=0,tick=0,revision=0;
 bool polling=false,working=false;
 DispatcherTimer timer=new(){Interval=TimeSpan.FromSeconds(4)};
 static SolidColorBrush B(string s)=>new((Color)ColorConverter.ConvertFromString(s));
 static TextBlock T(string s,double size=14,string color=ink,bool bold=false)=>new(){Text=s,FontSize=size,Foreground=B(color),FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal,VerticalAlignment=VerticalAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis};
 static Button Btn(string text,Action a,string bg="#EBE9FE"){
 var b=new Button{Content=text,Background=B(bg),Margin=new Thickness(0,0,10,0)};b.Click+=(_,_)=>a();return b;}
 static StackPanel Row()=>new(){Orientation=Orientation.Horizontal};
 static Border Card(UIElement child)=>new(){Child=child,Background=Brushes.White,CornerRadius=new CornerRadius(14),Padding=new Thickness(20)};
 public Tool(){
 InitializeComponent();SetupBrand();
 MaxHeight=SystemParameters.WorkArea.Height;
 Height=Math.Min(Height,MaxHeight-10);
 foreach(int i in new[]{0,1,2,3,5,6,7,4,8}){
 int n=i;var b=Btn("",()=>ShowPage(n));b.Tag=n;b.HorizontalContentAlignment=HorizontalAlignment.Left;b.Margin=new Thickness(0,i==5||i==4?9:0,0,4);b.Padding=new Thickness(14,9,0,9);Nav.Children.Add(b);
 }
 Quick("screen","实时投屏","用电脑操作手机",Mirror);
 Quick("camera","保存截图","原图保存至电脑",()=>Run(Capture));
 Quick("install","安装 APK","选择本地安装包",Install);
 Quick("apps","应用列表","查看第三方应用",()=>ShowPage(1));
 Quick("chip","硬件信息","系统与内核版本",()=>ShowPage(3));
 Quick("folder","截图文件夹","打开本地目录",OpenDir);
 Devices.SelectionChanged+=(_,_)=>{if(Devices.SelectedItem is string s && s!=id && !polling){id=s;data.Clear();ShowPage(page);_=Poll(true);}};
 Closing+=(_,e)=>{if(busy){e.Cancel=true;Note("操作执行中，请稍候");}};ShowPage(0);Draw();timer.Tick+=async(_,_)=>await Poll(false);
 Loaded+=async(_,_)=>{await Poll(true);timer.Start();if(Environment.GetCommandLineArgs().Contains("--device"))ShowPage(3);if(Environment.GetCommandLineArgs().Contains("--cpu-test")){await CpuTest();return;}if(Environment.GetCommandLineArgs().Contains("--system")){filterIndex=1;ShowPage(1);}if(Environment.GetCommandLineArgs().Contains("--apps"))ShowPage(1);if(Environment.GetCommandLineArgs().Contains("--about"))ShowPage(8);if(Environment.GetCommandLineArgs().Contains("--flash"))ShowPage(5);if(Environment.GetCommandLineArgs().Contains("--check"))await Check();};
 }
 void Quick(string icon,string name,string sub,Action a){
 var r=Row();r.Children.Add(new Border{Child=Glyph(icon,green,19),Background=B("#F0EDFF"),CornerRadius=new CornerRadius(11),Width=41,Height=41,Margin=new Thickness(0,0,13,0)});
 var s=new StackPanel{VerticalAlignment=VerticalAlignment.Center};s.Children.Add(T(name,15,ink,true));var t=T(sub,12,muted);t.Margin=new Thickness(0,4,0,0);s.Children.Add(t);r.Children.Add(s);
 var b=Btn("",a,"White");b.Content=r;b.HorizontalContentAlignment=HorizontalAlignment.Left;b.Padding=new Thickness(16,16,4,16);b.Margin=new Thickness(6);Actions.Children.Add(b);}
 void Note(string s){Status.Text=s;Status.ToolTip=s;log.Insert(0,DateTime.Now.ToString("HH:mm:ss")+"     "+s);if(log.Count>100)log.RemoveAt(100);if(page==4)ShowPage(4);}
 async Task<string> Adb(string[] args,int sec=10,Stream output=null){
 var info=new ProcessStartInfo(adb){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true,StandardOutputEncoding=Encoding.UTF8,StandardErrorEncoding=Encoding.UTF8};
 foreach(var a in args)info.ArgumentList.Add(a);
 using var p=Process.Start(info);
 var err=p.StandardError.ReadToEndAsync();var result=output==null?p.StandardOutput.ReadToEndAsync():Task.FromResult("");var copy=output==null?Task.CompletedTask:p.StandardOutput.BaseStream.CopyToAsync(output);
 using var token=new CancellationTokenSource(TimeSpan.FromSeconds(sec));
 try{await p.WaitForExitAsync(token.Token);}catch(OperationCanceledException){try{p.Kill();}catch{}throw new Exception("等待手机响应超时");}
 await copy;var s=(await result).Trim();var e=(await err).Trim();if(p.ExitCode!=0)throw new Exception(e.Length>0?e:s);return s;}
 const string probe="getprop ro.product.model; getprop ro.product.device; getprop ro.build.version.incremental; getprop ro.build.version.release; uname -r; wm size; df -k /data | tail -1; dumpsys battery | grep -E 'level|temperature|status'; grep -E 'MemTotal|MemAvailable' /proc/meminfo; echo flmarket=$(getprop ro.vivo.market.name); echo flpublic=$(getprop ro.product.marketname); echo flsoc=$(getprop ro.soc.model); echo flvendor=$(getprop ro.vendor.soc.model); echo flchip=$(getprop ro.hardware.chipname); echo flmaker=$(getprop ro.soc.manufacturer); echo flboard=$(getprop ro.board.platform); echo flhardware=$(grep -m1 '^Hardware' /proc/cpuinfo | cut -d: -f2); getprop ro.build.version.security_patch; getprop ro.product.cpu.abi";
 async Task Poll(bool force){
 if(polling||busy)return;polling=true;Refresh.IsEnabled=false;
 try{
 var devices=await Adb(["devices"]);
 var serials=Regex.Matches(devices,@"(?m)^(\S+)\s+device\r?$").Select(x=>x.Groups[1].Value).ToArray();
 var s=serials.Contains(id)?id:serials.FirstOrDefault()??"";
 message=devices.Contains("unauthorized")?"请在手机上允许 USB 调试":devices.Contains("offline")?"设备离线，请重新连接":"请通过 USB 连接手机";
 bool changed=s!=last;id=s;
 if(changed){ClearApps();rootStatus="请重新检测当前设备。";fbStatus="尚未检测 Fastboot";data.Clear();last=id;Note(s==""?"设备已断开":"已连接设备  ·  "+id);}
 if(serials.Length>1){Devices.ItemsSource=serials;Devices.SelectedItem=id;}Devices.Visibility=serials.Length>1?Visibility.Visible:Visibility.Collapsed;
 if(id!=""&&(force||changed||tick++%3==0||data.Count==0)){
 var output=await Adb(["-s",id,"shell",probe]);Parse(output);
 if(force)Note("设备信息已刷新    ·    "+DateTime.Now.ToString("HH:mm:ss"));
 }else if(id==""&&(force||Status.Text.StartsWith("正在")))Note(message);
 Draw();if(changed||force||page==3)ShowPage(page);
 }catch(Exception ex){data.Clear();id=last="";message="请检查 ADB 和 USB 连接";Note(ex.Message);Draw();if(page!=4)ShowPage(page);}
 finally{polling=false;Refresh.IsEnabled=true;}
 }
 void Parse(string raw){
 var lines=raw.Replace("\r","").Split('\n');if(lines.Length<7)throw new Exception("设备信息不完整");
 string Match(string pattern)=>Regex.Match(raw,pattern).Groups[1].Value;
 double Num(string k)=>double.TryParse(Match(k+@":\s*(-?\d+)"),out var v)?v:double.NaN;
 var disk=Regex.Match(raw,@"(?m)^\S+\s+(\d+)\s+(\d+)\s+(\d+)\s+\d+%");
 string gb(int i)=>disk.Success?(double.Parse(disk.Groups[i].Value)/1048576).ToString("0.0")+" GiB":"—";
 string Field(string key)=>Match(@"(?m)^fl"+key+@"=([^\r\n]*)").Trim();
 string First(params string[] keys)=>keys.Select(Field).FirstOrDefault(v=>v!=""&&!Regex.IsMatch(v,"^(unknown|none|n/a|null)$",RegexOptions.IgnoreCase))??"";
 var market=lines[1]=="venus"?"小米 11":First("market","public");
 var cpu=Cpu(First("soc","vendor","chip"),Field("maker"),Field("board"),Field("hardware"));
 data=new(){["设备名称"]=market==""?lines[0]:market,["型号"]=lines[0],["设备代号"]=lines[1],["CPU 型号"]=cpu,["系统版本"]=lines[2],["Android"]=lines[3],["内核版本"]=lines[4],["屏幕分辨率"]=Match(@"Physical size:\s*(\d+x\d+)").Replace("x"," × "),["处理器架构"]=lines[^1],["安全补丁"]=lines[^2],["内存总量"]=Num("MemTotal") is double mem&&!double.IsNaN(mem)?$"{mem/1048576:0.0} GiB":"—",["数据分区"]=gb(1),["可用存储"]=gb(3),["电池电量"]=double.IsNaN(Num("level"))?"—":Num("level")+"%",["电池温度"]=double.IsNaN(Num("temperature"))?"—":$"{Num("temperature")/10:0.0} °C",["电池状态"]=Num("status") switch{2=>"充电中",3=>"使用中",4=>"未充电",5=>"已充满",_=>"电池电量"}};
 }
 string D(string k)=>data.GetValueOrDefault(k,"—");
 void Draw(){
 bool ok=id!="";Clock.Text=DateTime.Now.ToString("HH:mm");Side.Text=ok?"●   ADB 已连接":"○   等待连接";
 Badge.Text=ok?"●   已连接    /    ADB":"○   未连接";
 Model.Text=!ok?"连接 Android 设备":D("设备名称");
 Spec.Text=ok?$"{D("型号")}    ·    Android {D("Android")}    ·    {D("系统版本")}":message;
 Primary.Content=ok?"启动投屏":"连接指南";Secondary.Content=ok?"查看设备信息":"重新检测";
 Metrics.Children.Clear();
 Metric("battery",ok?D("电池状态"):"电池电量",D("电池电量"),"#0A8971");
 Metric("heat","电池温度",D("电池温度"),"#BE6B2C");
 Metric("disk","可用存储",D("可用存储"),"#466EB7");
 }
 void Metric(string icon,string name,string val,string c){
 var s=new StackPanel();var r=Row();r.Children.Add(Glyph(icon,c,17));var title=T(name,13,muted);title.Margin=new Thickness(9,0,0,0);r.Children.Add(title);s.Children.Add(r);var v=T(val,24,ink,true);v.Margin=new Thickness(0,7,0,0);s.Children.Add(v);var card=Card(s);card.Margin=new Thickness(6);card.Padding=new Thickness(19,15,10,15);Metrics.Children.Add(card);}


 void ShowPage(int n){
 page=n;int rev=++revision;TitleText.Text=pages[n];Panel.Children.Clear();
 foreach(Button b in Nav.Children){int i=(int)b.Tag;bool active=i==n;string c=active?"#503BCA":"#565973";b.Background=B(active?"#ECEAFF":"Transparent");var r=Row();r.Children.Add(Glyph(glyphs[i],c,17));var t=T(pages[i],14,c,active);t.Margin=new Thickness(14,0,0,0);r.Children.Add(t);b.Content=r;}
 Home.Visibility=n==0?Visibility.Visible:Visibility.Collapsed;Panel.Visibility=n==0?Visibility.Collapsed:Visibility.Visible;if(n==0)return;
 if(n==8){About();return;}if(n>=5){Workbench(n);return;}var dock=new DockPanel();Panel.Children.Add(Card(dock));var top=new StackPanel();DockPanel.SetDock(top,Dock.Top);dock.Children.Add(top);
 if(n==1){AppPanel(dock,top,rev);
 }else if(n==2){
 top.Children.Add(T("实时投屏与截图",19,ink,true));var desc=T("投屏在独立窗口打开。截图以手机原始分辨率保存为 PNG。",14,muted);desc.Margin=new Thickness(0,14,0,24);top.Children.Add(desc);
 var r=Row();r.Children.Add(Btn("启动投屏",Mirror));r.Children.Add(Btn("保存截图",()=>Run(Capture)));r.Children.Add(Btn("打开截图文件夹",OpenDir));top.Children.Add(r);
 var p=T(folder,13,muted);p.Margin=new Thickness(0,22,0,10);top.Children.Add(p);
 }else{
 var items=new StackPanel();dock.Children.Add(new ScrollViewer{Content=items,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
 if(n==3&&id=="")items.Children.Add(T(message));
 if(n==3)foreach(var pair in data){var r=Row();r.Margin=new Thickness(5,8,0,8);var key=T(pair.Key,14,muted);key.Width=165;r.Children.Add(key);r.Children.Add(T(pair.Value,14,ink,true));items.Children.Add(r);}
 if(n==4)foreach(string line in log){var t=T(line,14,ink);t.TextWrapping=TextWrapping.Wrap;t.Margin=new Thickness(4,8,0,8);items.Children.Add(t);}
 }}
 bool Ready(){if(id!="")return true;Guide();return false;}
 void Guide()=>MessageBox.Show(this,message+"\n\n1. 用支持数据传输的 USB 线连接手机。\n2. 在开发者选项中开启 USB 调试。\n3. 解锁手机，确认允许这台电脑调试。\n\n工具箱每 4 秒自动检测。","连接手机");
 async void Run(Func<string,Task> action){if(busy||!Ready()||working)return;working=true;try{await action(id);}catch(Exception ex){Note("操作失败  ·  "+ex.Message);}finally{working=false;}}
 void OpenDir(){try{Directory.CreateDirectory(folder);Process.Start(new ProcessStartInfo(folder){UseShellExecute=true});}catch(Exception ex){Note(ex.Message);}}
 void Mirror()=>Run(async serial=>{
 string path=mirror;
 var info=new ProcessStartInfo(path){UseShellExecute=false,CreateNoWindow=true,WorkingDirectory=Path.GetDirectoryName(path)};
 info.Environment["ADB"]=adb;info.Environment["SCRCPY_ICON_DIR"]=Asset("brand");info.Environment["SCRCPY_SERVER_PATH"]=Asset("cast","scrcpy-server");info.ArgumentList.Add("-s");info.ArgumentList.Add(serial);info.ArgumentList.Add("--window-title=FL 工具箱 · 实时投屏");
 using var p=Process.Start(info);Note("正在启动投屏…");await Task.Delay(1800);Note(p.HasExited?"投屏已退出，请检查连接与手机授权":"投屏进程已启动");});
 async Task Capture(string s){
 Directory.CreateDirectory(folder);var name=Path.Combine(folder,"FL_"+DateTime.Now.ToString("yyyyMMdd_HHmmss_fff")+".png");
 Note("正在读取手机屏幕…");using var ms=new MemoryStream();await Adb(["-s",s,"exec-out","screencap","-p"],20,ms);
 ms.Position=0;var png=new PngBitmapDecoder(ms,BitmapCreateOptions.None,BitmapCacheOption.OnLoad);
 await File.WriteAllBytesAsync(name,ms.ToArray());Note($"已保存 {png.Frames[0].PixelWidth} × {png.Frames[0].PixelHeight}    ·    "+name);}
 void Install(){if(busy||!Ready()||working)return;var serial=id;var picker=new OpenFileDialog{Filter="Android 安装包|*.apk"};if(picker.ShowDialog(this)!=true)return;
 if(MessageBox.Show(this,$"将 {picker.SafeFileName} 安装到 {serial}？\n同包名应用可能被更新，请确认来源可信。","确认安装",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes||serial!=id)return;
 Run(async s=>{Note("安装中，请查看手机确认提示…");string result=await Adb(["-s",s,"install","-r",picker.FileName],150);Note(result.Contains("Success")?"安装成功  ·  "+picker.SafeFileName:result);cache=null;if(page==1)ShowPage(1);});}
 void MainAction(object o,RoutedEventArgs e){if(Ready())Mirror();}
 void SecondAction(object o,RoutedEventArgs e){if(id=="")RefreshNow(o,e);else ShowPage(3);}
 async void RefreshNow(object o,RoutedEventArgs e){cache=null;await Poll(true);}
 async Task CpuTest(){
  timer.Stop();
  try{
   foreach(var pair in new[]{("SM8350","888"),("SM8550","8 Gen 2"),("SM8550-AB","8 Gen 2"),("SM8650","8 Gen 3"),("SM9999","SM9999")})
    if(!Cpu(pair.Item1,"QTI","","").Contains(pair.Item2))throw new Exception(pair.Item1);
   if(!Cpu("unknown","QTI","lahaina","Venus based on Qualcomm Technologies, Inc SM8350").Contains("888"))throw new Exception("fallback");
   string shot="M2011K2C\nvenus\nv14\n13\n5.4\nflsoc=SM8350\nflmaker=QTI\n2023-12-01\narm64-v8a";
   var saved=data;
   Parse(shot);if(!D("CPU 型号").Contains("888"))throw new Exception("venus");
   Parse("V2243A\nPD2243\nv1\n14\n5.15\nflsoc=SM8550\nflmarket=iQOO 11\nflmaker=QTI\n2024-01-01\narm64-v8a");
   if(!D("CPU 型号").Contains("Gen 2")||D("设备名称")!="iQOO 11")throw new Exception("switch");
   data=saved;
   ShowPage(3);await Task.Delay(300);UpdateLayout();
   var root=(FrameworkElement)Content;var bmp=new RenderTargetBitmap((int)root.ActualWidth,(int)root.ActualHeight,96,96,PixelFormats.Pbgra32);bmp.Render(root);
   var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(bmp));using var file=File.Create("preview3.png");encoder.Save(file);
   File.WriteAllText("cpu-test.txt","PASS  "+D("设备名称")+"  "+D("型号")+"  "+D("CPU 型号"));
  }catch(Exception ex){File.WriteAllText("cpu-test.txt",ex.ToString());}Close();
 }
 async Task Check(){
 try{
 await Task.Delay(550);var output=new List<string>{D("型号"),D("电池电量"),D("可用存储")};
 foreach(int i in new[]{0,1,2,3,4,5,6,7,8}){
 if(i==6&&id!="")await ScanRoot();ShowPage(i);if(i==1)await appTask;await Task.Delay(250);UpdateLayout();
 if(i==1&&id!=""){
 output.Add("CPU="+D("CPU 型号"));
 if(cache==null)throw new Exception("no list");
 output.Add($"icons={cache.Count(x=>x.Icon!=null)} system={cache.Count(x=>x.System)} system icons={cache.Count(x=>x.System&&x.Icon!=null)}");
 foreach(var pkg in new[]{"com.tencent.mm","com.tencent.mobileqq"})if(cache.FirstOrDefault(x=>x.Package==pkg) is {} entry)output.Add($"{entry.Name}: {entry.Icon?.PixelWidth}px");
 var dock=(DockPanel)((Border)Panel.Children[0]).Child;output.Add("packages="+((ListBox)dock.Children[1]).Items.Count); ((TextBox)((Grid)((StackPanel)((StackPanel)dock.Children[0]).Children[0]).Children[0]).Children[0]).Text="com.tencent";UpdateLayout();}
 if(i==0||i==1||i==3||i>=5){
 var root=(FrameworkElement)Content;var bmp=new RenderTargetBitmap((int)root.ActualWidth,(int)root.ActualHeight,96,96,PixelFormats.Pbgra32);bmp.Render(root);
 var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(bmp));using var file=File.Create("preview"+i+".png");encoder.Save(file);
 if(i==1&&id!=""){
 var top=(StackPanel)((DockPanel)((Border)Panel.Children[0]).Child).Children[0];
 var input=(TextBox)((Grid)((StackPanel)top.Children[0]).Children[0]).Children[0];
 var list=(ListBox)((DockPanel)((Border)Panel.Children[0]).Child).Children[1];
 input.Text="微信";output.Add("WeChat search="+list.Items.Count);input.Text="com.tencent.mobileqq";output.Add("QQ search="+list.Items.Count);input.Text="";
 ((Button)((StackPanel)top.Children[1]).Children[1]).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
 UpdateLayout();output.Add("system tab="+list.Items.Count);
 var system=cache.Where(x=>x.System).ToArray();
 output.Add($"catalog={Catalog.Value.Count}, matched={system.Count(x=>Catalog.Value.ContainsKey(x.Package))}, descriptions={system.Count(x=>x.Details.Length>0)}, unconfirmed={system.Count(x=>x.Pending==Visibility.Visible)}");
 foreach(string search in new[]{"来电","蓝牙","耗电","待确认","com.android.systemui"}){
 input.Text=search;output.Add(search+"="+list.Items.Count);
 }
 if(system.Any(x=>x.Details.Length==0||x.Icon!=null)||SystemEntry("unrecognized.package",false,"","").Pending!=Visibility.Visible||!SystemEntry("com.android.incallui",false,"","").Matches("免提"))throw new Exception("系统说明校验失败");
 input.Text="";await Task.Delay(400);UpdateLayout();
 var frame=new RenderTargetBitmap((int)root.ActualWidth,(int)root.ActualHeight,96,96,PixelFormats.Pbgra32);frame.Render(root);var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(frame));using var sf=File.Create("system-preview.png");png.Save(sf);
 }}
 }
 await RunCheck();foreach(var e in Sources())if(e.Length!=7||e[6]!="-"&&!File.Exists(Asset(e[6])))throw new Exception("source link: "+e[1]);for(int x=1;x<=3;x++){category=x;ShowPage(8);UpdateLayout();}output.Add("PASS: all About tabs, local notices, component hashes");output.Add(await Tests()); if(Environment.GetCommandLineArgs().Contains("--png")){using var mem=new MemoryStream();await Adb(["-s",id,"exec-out","screencap","-p"],20,mem);mem.Position=0;var frame=new PngBitmapDecoder(mem,BitmapCreateOptions.None,BitmapCacheOption.OnLoad).Frames[0];output.Add($"PNG: {frame.PixelWidth} x {frame.PixelHeight}");} File.WriteAllLines("check.txt",output);
 }catch(Exception ex){File.WriteAllText("check.txt",ex.ToString());}Close();}
 [STAThread] public static void Main(){
  var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
  try{
   if(!Terms.Ask()){app.Shutdown();return;}
  }catch(Exception ex){MessageBox.Show("无法打开用户协议，程序将退出。\n"+ex.GetBaseException().Message,"FL 工具箱",MessageBoxButton.OK,MessageBoxImage.Error);app.Shutdown();return;}
  var main=new Tool();app.MainWindow=main;app.ShutdownMode=ShutdownMode.OnMainWindowClose;app.Run(main);
 }
}







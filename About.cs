using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
public partial class Tool{
 int category;
 static string[][] Sources()=>File.ReadLines(Asset("SOURCES.tsv")).Where(x=>!string.IsNullOrWhiteSpace(x)).Select(x=>x.Split('\t')).ToArray();
 static TextBlock Wrap(string text,int size,string color){
 var t=T(text,size,color);t.TextWrapping=TextWrapping.Wrap;t.TextTrimming=TextTrimming.None;t.LineHeight=size+8;return t;}
 void License(string name){
 var text=File.ReadAllText(Asset(name));
 var area=new TextBox{IsReadOnly=true,FontFamily=new FontFamily("Consolas"),FontSize=14,Padding=new Thickness(22),TextWrapping=TextWrapping.Wrap,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Text=text};
 new Window{Owner=this,Title=Path.GetFileName(name)+"   ·   FL 工具箱",Width=Math.Min(810,ActualWidth-40),Height=ActualHeight-60,WindowStartupLocation=WindowStartupLocation.CenterOwner,Content=area}.ShowDialog();
 }
 async void Verify(Button b){
 b.IsEnabled=false;b.Content="正在校验…";try{await RunCheck();b.Content="文件与清单一致";Note("本地组件 SHA-256 校验通过");}
 catch(Exception ex){b.Content="校验失败";MessageBox.Show(this,ex.Message);}
 finally{b.IsEnabled=true;}}
 void About(){
 var dock=new DockPanel();Panel.Children.Add(dock);
 var top=new StackPanel();DockPanel.SetDock(top,Dock.Top);dock.Children.Add(top);
 var header=new DockPanel();
 var logo=Brand(58);logo.Margin=new Thickness(0,0,18,0);header.Children.Add(logo);
 var agreement=Btn("用户协议与风险告知",()=>{
 if(busy||working){Note("请等待当前操作结束后再查看协议");return;}
 timer.Stop();
 try{
  if(new TermsWindow(true,Terms.FileName){Owner=this}.ShowDialog()==true){Close();return;}
 }finally{if(IsVisible)timer.Start();}
 },"#EDEAFF");
 agreement.VerticalAlignment=VerticalAlignment.Center;agreement.Margin=new Thickness(9,0,0,0);
 DockPanel.SetDock(agreement,Dock.Right);header.Children.Add(agreement);
 var verify=Btn("校验本地组件",()=>{},"#C8FC9C");verify.Click+=(_,_)=>Verify(verify);verify.VerticalAlignment=VerticalAlignment.Center;verify.Margin=new Thickness(12,0,0,0);DockPanel.SetDock(verify,Dock.Right);header.Children.Add(verify);
 var summary=new StackPanel();summary.Children.Add(T("FL 工具箱   /   0.4.1",22,"White",true));
 summary.Children.Add(Wrap("Windows x64   ·   独立运行版   ·   Android 设备管理",13,"#DAD8FC"));header.Children.Add(summary);
 var hero=Card(header);hero.Background=new LinearGradientBrush(B("#242145").Color,B("#423884").Color,20);top.Children.Add(hero);
 var intro=Wrap("FL 独立设计了界面和图标，使用 C# 实现设备调度和镜像检查，使用 Java 读取应用图标。没有直接复制外部仓库源码。以下列出调用的程序、依赖库和参考资料。",13,muted);intro.Margin=new Thickness(2,14,4,14);top.Children.Add(intro);
 var tabs=Row();top.Children.Add(tabs);var categories=new[]{"程序组件","投屏依赖","参考资料","许可证与校验"};
 for(var i=0;i<categories.Length;i++){
 int idx=i;bool active=i==category;var b=Btn(categories[i],()=>{category=idx;ShowPage(8);},active?"#5543D6":"White");b.Padding=new Thickness(15,9,15,9);b.Foreground=B(active?"White":ink);b.FontSize=13;tabs.Children.Add(b);}
 var items=new StackPanel{Margin=new Thickness(0,0,6,0)};dock.Children.Add(new ScrollViewer{Content=items,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,Margin=new Thickness(0,14,0,0)});
 void Add(string title,string details,string url,string file){
 var s=new DockPanel();var links=Row();DockPanel.SetDock(links,Dock.Right);links.VerticalAlignment=VerticalAlignment.Center;
 void Link(string label,Action act){var b=Btn(label,act,"#F0EFFF");b.Padding=new Thickness(11,8,11,8);b.FontSize=12;b.Foreground=B("#4C3CB4");b.Margin=new Thickness(7,0,0,0);links.Children.Add(b);}
 if(title.StartsWith("topjohnwu/Magisk"))Link("仓库 ↗",()=>Open("https://github.com/topjohnwu/Magisk"));
 if(title.StartsWith("tiann/KernelSU"))Link("仓库 ↗",()=>Open("https://github.com/tiann/KernelSU"));
 if(url!="-")Link(url.Contains("github.com")||url.Contains("googlesource")||url.Contains("videolan")?"仓库 ↗":"来源 ↗",()=>Open(url));
 if(file!="-")Link(file.EndsWith(".txt",StringComparison.OrdinalIgnoreCase)&&file.Contains("sha256")?"查看清单":"许可文本",()=>License(file));
 s.Children.Add(links);
 var labels=new StackPanel{Margin=new Thickness(0,0,10,0)};var name=T(title,14,ink,true);name.TextWrapping=TextWrapping.Wrap;labels.Children.Add(name);
 var desc=Wrap(details,13,muted);desc.Margin=new Thickness(0,5,0,0);labels.Children.Add(desc);s.Children.Add(labels);var card=Card(s);card.Padding=new Thickness(17,14,17,14);card.Margin=new Thickness(0,0,0,9);items.Children.Add(card);}
 if(category<3)foreach(var entry in Sources().Where(e=>e[0]==categories[category])){
 Add(entry[1]+"   ·   "+entry[2],entry[3]+"    /    "+entry[4],entry[5],entry[6]);}
 else{
 Add("组件校验清单","核对随附工具、声明和图标与打包时是否一致。此检查无法替代发布者签名。","-","sha256.txt");
 Add("scrcpy 5.1  ·  Windows x64","GitHub 官方 ZIP，已核对发布页 SHA-256。","https://github.com/Genymobile/scrcpy/releases/tag/v5.1","cast/LICENSE.txt");
 Add("Android Platform-Tools 37.0.3","Google 官方稳定渠道，已核对 SDK 仓库清单的 SHA-1。","https://developer.android.com/tools/releases/platform-tools","android/NOTICE.txt");
 Add(".NET Runtime","第三方声明","https://github.com/dotnet/runtime","licenses/thirdparty-runtime.txt");
 Add("Windows Presentation Foundation","第三方声明","https://github.com/dotnet/wpf","licenses/thirdparty-wpf.txt");
 var r=Row();r.Children.Add(Btn("打开许可目录",()=>Open(Asset("licenses"))));r.Children.Add(Btn("查看分发记录",()=>License("ORIGINS.txt")));items.Children.Add(r);}
 }
}


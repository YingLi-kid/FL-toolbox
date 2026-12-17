using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media.Imaging;
using System.Windows.Media;
using System.Windows.Threading;
using System.Security.Cryptography;

public partial class Tool {
 public record PhoneEntry(string Package,string Name,bool System,BitmapSource Icon){
  public string Kind{get;init;}="";
  public string Details{get;init;}="";
  public string Origin{get;init;}="";
  public string SystemLabel{get;init;}="";
  public string Hint=>Origin+(SystemLabel==""?"":"\n手机中的名称  "+SystemLabel)+"\n"+Package;
  public Visibility Pending=>Origin.StartsWith("待确认")?Visibility.Visible:Visibility.Collapsed;
  public bool Matches(string term)=>new[]{Package,Name,Details,Kind,SystemLabel,Pending==Visibility.Visible?"待确认":"",Aliases.GetValueOrDefault(Package,"")}.Any(x=>x.Contains(term,StringComparison.OrdinalIgnoreCase));
  public string Initial=>System?"":global::System.Globalization.StringInfo.GetNextTextElement(string.IsNullOrWhiteSpace(Name)?Package:Name).ToUpperInvariant();
  public Visibility FallbackVisible=>!System&&Icon==null?Visibility.Visible:Visibility.Collapsed;
  public Visibility ImageVisible=>Icon==null?Visibility.Collapsed:Visibility.Visible;
  public Visibility SystemVisible=>System?Visibility.Visible:Visibility.Collapsed;
  public Visibility LabelVisible=>System?Visibility.Collapsed:Visibility.Visible;
 }
 static readonly Dictionary<string,string> Aliases=new(){
  ["com.tencent.mm"]="微信",["com.tencent.mobileqq"]="QQ",["com.tencent.tim"]="TIM",
  ["com.tencent.qqlite"]="QQ 轻聊版",["com.eg.android.AlipayGphone"]="支付宝",
  ["com.taobao.taobao"]="淘宝",["com.ss.android.ugc.aweme"]="抖音",["tv.danmaku.bili"]="哔哩哔哩",
  ["com.sina.weibo"]="微博",["com.xingin.xhs"]="小红书",["com.jingdong.app.mall"]="京东",
  ["com.netease.cloudmusic"]="网易云音乐",["com.tencent.qqmusic"]="QQ 音乐",["com.android.chrome"]="Chrome"
 };
 static readonly Dictionary<string,string> SocNames=new(StringComparer.OrdinalIgnoreCase){
  ["SM8350"]="888",["SM8350-AC"]="888+",["SM8450"]="8 Gen 1",["SM8475"]="8+ Gen 1",
  ["SM8550"]="8 Gen 2",["SM8650"]="8 Gen 3",["SM8750"]="8 Elite",["SM8850"]="8 Elite Gen 5"
 };
 static string Cpu(string soc,string maker,string board,string hardware){
  static bool Empty(string x)=>string.IsNullOrWhiteSpace(x)||Regex.IsMatch(x,@"^(unknown|null|n/a|none|unavailable)$",RegexOptions.IgnoreCase);
  string code=soc.Trim();
  string Key(string text)=>Regex.Match(text,@"\b(?:SM\d{4}(?:-[A-Za-z0-9]+)?|MSM\d{4}|MT\d{4}\w*|SDM\d{3})\b",RegexOptions.IgnoreCase).Value.ToUpperInvariant();
  if(Empty(code))code=Key(hardware);
  if(Empty(code))code=Key(board);
  string number=Key(code);
  if(number.Length>0&&(SocNames.TryGetValue(number,out string name)||SocNames.TryGetValue(number.Split('-')[0],out name)))
   return $"高通骁龙 {name}  ({number})";
  if(Empty(code))return !Empty(hardware)?hardware:!Empty(board)?"平台代号 "+board+"（型号未报告）":"设备未报告";
  if(maker is "QTI" or "Qualcomm Technologies, Inc")maker="高通";
  return Empty(maker)||code.StartsWith(maker,StringComparison.OrdinalIgnoreCase)?code:maker+" "+code;
 }
 static bool PackageName(string name)=>Regex.IsMatch(name,@"^[a-zA-Z0-9_]+(\.[a-zA-Z0-9_]+)*$");
 static int SystemOrder(string pkg)=>pkg switch {
  "com.android.systemui"=>3,"com.android.settings"=>4,"com.android.incallui"=>5,"com.android.bluetooth"=>6,"com.android.providers.contacts"=>7,"com.google.android.gms"=>8,"com.android.vending"=>9,"android"=>10,_=>11};
 static PhoneEntry[] ParseEntries(string lines){
  var result=new Dictionary<string,PhoneEntry>();
  foreach(string line in lines.Split('\n')){
   if(!line.StartsWith("FL1\t"))continue;
   string[] p=line.TrimEnd('\r').Split('\t');if(p.Length<3||!PackageName(p[1]))continue;
   string pkg=p[1];
   if(p[2]!="user"){result[pkg]=SystemEntry(pkg,p[2]=="app",DecodeText(p,3),DecodeText(p,5));continue;}
   string name=Aliases.GetValueOrDefault(pkg,"");BitmapImage icon=null;
   try{
    if(p.Length>=4&&p[3].Length>0)name=Encoding.UTF8.GetString(Convert.FromBase64String(p[3])).Replace('\n',' ').Trim();
    if(p.Length>=5&&p[4].Length is >0 and <100000){
     var image=new BitmapImage();using var stream=new MemoryStream(Convert.FromBase64String(p[4]));
     image.BeginInit();image.CacheOption=BitmapCacheOption.OnLoad;image.DecodePixelWidth=64;image.StreamSource=stream;image.EndInit();image.Freeze();icon=image;
    }
   }catch(Exception){icon=null;}
   result[pkg]=new(pkg,name==pkg?"":name,false,icon);
  }
  return result.Values.OrderBy(e=>e.System?SystemOrder(e.Package):e.Package=="com.tencent.mm"?0:e.Package=="com.tencent.mobileqq"?1:2).ThenBy(e=>e.Package).ToArray();
 }
 async Task<string> QueryEntries(string serial){
  var file=Asset("phone","apps.jar");var remote="/data/local/tmp/fl-apps-"+Guid.NewGuid().ToString("N")+".jar";
  using var held=File.OpenRead(file);
  var expected=File.ReadLines(Asset("sha256.txt")).Single(l=>l.EndsWith(@"phone\apps.jar"));
  if(Convert.ToHexString(await SHA256.HashDataAsync(held))!=expected[..64])throw new Exception("应用读取组件校验失败");
  try{
   await Adb(["-s",serial,"push",file,remote],10);
   return await Adb(["-s",serial,"shell",$"chmod 444 {remote} && CLASSPATH={remote} app_process /system/bin PhoneApps"],35);
  }finally{try{await Adb(["-s",serial,"shell","rm","-f",remote]);}catch{Note("设备已断开，临时文件可能未清理："+remote);}}
 }
 async Task<string> FallbackEntries(string serial){
  var lines=await Adb(["-s",serial,"shell","pm list packages -3; echo ==system; pm list packages -s; echo ==launcher; cmd package query-activities --brief -a android.intent.action.MAIN -c android.intent.category.LAUNCHER"]);
  var parts=lines.Replace("\r","").Split(["==system","==launcher"],StringSplitOptions.None);
  if(parts.Length!=3)throw new Exception("未能读取应用列表");
  var launch=parts[2].Split('\n').Select(x=>x.Trim().Split('/')[0]).ToHashSet();
  var result=new StringBuilder();
  for(int n=0;n<2;n++)foreach(var row in parts[n].Split('\n').Where(l=>l.StartsWith("package:"))){
   string pkg=row[8..].Trim();result.AppendLine("FL1\t"+pkg+"\t"+(n==0?"user":launch.Contains(pkg)?"app":"service"));
  }
  return result.ToString();
 }
 Task appTask=Task.CompletedTask;
 string cacheFor="";PhoneEntry[] cache;
 int filterIndex=0;string query="";
 void ClearApps(){cache=null;cacheFor="";query="";filterIndex=0;}
 void AppPanel(DockPanel dock,StackPanel top,int rev){
  var actions=Row();var search=new TextBox{Width=275,FontSize=14,Padding=new Thickness(10,8,10,8),BorderBrush=B("#D8D9E9"),VerticalContentAlignment=VerticalAlignment.Center,ToolTip="按包名、中文名称或功能用途搜索",Text=query};
  var hint=T("搜索名称、包名或用途",13,"#81859D");hint.Margin=new Thickness(12,0,0,0);hint.IsHitTestVisible=false;
  var frame=new Grid{Margin=new Thickness(0,0,12,0)};frame.Children.Add(search);frame.Children.Add(hint);
  actions.Children.Add(frame);actions.Children.Add(Btn("安装本地 APK",Install,"#EBE9FF"));top.Children.Add(actions);
  var tabs=Row();tabs.Margin=new Thickness(0,15,0,0);top.Children.Add(tabs);
  var info=T(id==""?message:"正在从手机读取名称与图标…",13,muted);info.Margin=new Thickness(0,12,0,10);top.Children.Add(info);
  var style=new Style(typeof(ListBoxItem));style.Setters.Add(new Setter(Control.PaddingProperty,new Thickness(9,4,9,4)));style.Setters.Add(new Setter(Control.HorizontalContentAlignmentProperty,HorizontalAlignment.Stretch));
  var list=new ListBox{ItemContainerStyle=style,ItemTemplate=(DataTemplate)FindResource("PhoneRow"),BorderThickness=new Thickness(0),Foreground=B(ink)};
  ScrollViewer.SetHorizontalScrollBarVisibility(list,ScrollBarVisibility.Disabled);
  VirtualizingPanel.SetVirtualizationMode(list,VirtualizationMode.Recycling);
  dock.Children.Add(list);
  string serial=id;PhoneEntry[] entries=null;string[] names=["第三方应用","系统应用与组件","全部"];
  void Filter(){
   hint.Visibility=search.Text.Length==0?Visibility.Visible:Visibility.Collapsed;
   var term=search.Text.Trim();
   for(int i=0;i<3;i++){
    var b=(Button)tabs.Children[i];bool active=filterIndex==i;b.Background=B(active?"#5642D5":"#F2F2F9");b.Foreground=B(active?"White":ink);
   }
   if(entries==null)return;
   var selected=entries.Where(x=>(filterIndex==2||x.System==(filterIndex==1))&&x.Matches(term)).ToArray();
   list.ItemsSource=selected;if(selected.Length>0)list.ScrollIntoView(selected[0]);info.Text=selected.Length==0?"没有匹配的应用":$"{selected.Length} 项    ·    双击打开手机上的应用详情"+(filterIndex==1?"    ·    悬停查看说明来源，搜索「待确认」可筛选推测项":entries.All(x=>x.Icon==null)?"    ·    当前设备未提供图标":"");
  }
  for(int i=0;i<3;i++){int idx=i;var b=Btn(names[i],()=>{filterIndex=idx;Filter();});b.FontSize=13;b.Padding=new Thickness(14,8,14,8);tabs.Children.Add(b);}
  search.TextChanged+=(_,_)=>{query=search.Text;Filter();};Filter();
  list.MouseDoubleClick+=(_,e)=>{
   if(serial==id&&ItemsControl.ContainerFromElement(list,e.OriginalSource as DependencyObject) is ListBoxItem item&&item.Content is PhoneEntry app)
    Run(async s=>{await Adb(["-s",s,"shell","am","start","-a","android.settings.APPLICATION_DETAILS_SETTINGS","-d","package:"+app.Package]);Note("已请求查看 "+app.Package);});
  };
  async Task Populate(){
   try{
    if(cacheFor!=serial||cache==null){
     PhoneEntry[] apps;
     try{var raw=await QueryEntries(serial);apps=await Task.Run(()=>ParseEntries(raw));if(apps.Length==0)throw new Exception("无应用信息");}
     catch{if(rev!=revision||serial!=id)return;apps=ParseEntries(await FallbackEntries(serial));}
     if(rev!=revision||serial!=id)return;cacheFor=serial;cache=apps;
    }
    entries=cache;
    for(int i=0;i<3;i++)((Button)tabs.Children[i]).Content=names[i]+"   "+entries.Count(x=>i==2||x.System==(i==1));
    Filter();
   }catch(Exception ex){info.Text=ex.Message;}
  }
  if(serial!="")appTask=Populate();
 }
}



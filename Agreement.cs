using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Input;
using System.Windows.Automation;

internal static class Terms {
 internal const string Version="1.0";
 internal static string FileName=>Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"FLToolbox","agreement.json");
 internal static readonly string Body=Read();
 static string Read(){
  using var stream=typeof(Terms).Assembly.GetManifestResourceStream("FL.Agreement.txt")??throw new InvalidDataException("未找到内置协议。");
  using var reader=new StreamReader(stream,Encoding.UTF8);
  var text=reader.ReadToEnd().Replace("\r\n","\n").Trim();
  if(!text.StartsWith("FL 工具箱用户协议")||!text.Contains("协议版本 "+Version)||!text.Contains("#11 ")||!text.Contains("#阅读完毕"))throw new InvalidDataException("协议内容不完整。");
  return text;
 }
 internal static readonly string Digest=Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(Body)));
 public record Approval(string Version,string SHA256,DateTimeOffset AcceptedUtc);
 internal static bool Accepted(string path){
  try{
   if(!File.Exists(path)||new FileInfo(path).Length>4096)return false;
   var r=JsonSerializer.Deserialize<Approval>(File.ReadAllText(path));
   return r!=null&&r.Version==Version&&r.SHA256==Digest&&r.AcceptedUtc!=default;
  }catch{return false;}
 }
 internal static void Save(string path){
  Directory.CreateDirectory(Path.GetDirectoryName(path)!);
  var temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
  try{
   File.WriteAllText(temp,JsonSerializer.Serialize(new Approval(Version,Digest,DateTimeOffset.UtcNow)),Encoding.UTF8);
   File.Move(temp,path,true);
   if(!Accepted(path))throw new IOException("未能验证同意记录。");
  }finally{if(File.Exists(temp))File.Delete(temp);}
 }
 internal static bool Ask(){
  if(Accepted(FileName))return true;
  return new TermsWindow(false,FileName).ShowDialog()==true;
 }
}

internal sealed class TermsWindow:Window {
 internal readonly ScrollViewer Reader=new(){VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,Focusable=true};
 internal readonly CheckBox Consent=new(),Risk=new();
 internal readonly Button Yes=new(),No=new(),Reset=new();
 readonly TextBlock indicator=new();
 readonly bool review;
 readonly string path;
 bool bottom;
 static SolidColorBrush ColorOf(string hex)=>new((Color)ColorConverter.ConvertFromString(hex));
 static TextBlock Label(string text,double size,string color,bool bold=false)=>new(){Text=text,TextWrapping=TextWrapping.Wrap,FontSize=size,LineHeight=size+8,Foreground=ColorOf(color),FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal};
 static void StyleButton(Button button,string text,bool primary=false){
  button.Content=text;button.Padding=new Thickness(18,10,18,10);button.MinWidth=120;
  button.Background=ColorOf(primary?"#5543D6":"#EEEDF6");button.Foreground=ColorOf(primary?"White":"#3D395D");button.BorderThickness=new Thickness(0);button.Cursor=Cursors.Hand;
  button.FontSize=14;button.Margin=new Thickness(10,0,0,0);
  var template=new ControlTemplate(typeof(Button));
  var border=new FrameworkElementFactory(typeof(Border));border.SetValue(Border.CornerRadiusProperty,new CornerRadius(9));
  border.SetValue(Border.BackgroundProperty,new TemplateBindingExtension(Control.BackgroundProperty));border.SetValue(Border.PaddingProperty,new TemplateBindingExtension(Control.PaddingProperty));
  var content=new FrameworkElementFactory(typeof(ContentPresenter));content.SetValue(FrameworkElement.HorizontalAlignmentProperty,HorizontalAlignment.Center);content.SetValue(FrameworkElement.VerticalAlignmentProperty,VerticalAlignment.Center);border.AppendChild(content);template.VisualTree=border;
  foreach(var (prop,val,opacity) in new[]{(IsMouseOverProperty,true,.87),(IsEnabledProperty,false,.42),(Button.IsPressedProperty,true,.68)}){
   var t=new Trigger{Property=prop,Value=val};t.Setters.Add(new Setter(OpacityProperty,opacity));template.Triggers.Add(t);}
  button.Template=template;
 }
 internal TermsWindow(bool readOnly,string recordPath){
  review=readOnly;path=recordPath;
  Title=review?"FL 工具箱   ·   用户协议与风险告知":"FL 工具箱   ·   首次使用确认";
  WindowStartupLocation=review?WindowStartupLocation.CenterOwner:WindowStartupLocation.CenterScreen;
  var work=SystemParameters.WorkArea;
  Width=Math.Min(815,work.Width-12);Height=Math.Min(858,work.Height-14);
  MinWidth=Math.Min(650,Width);MinHeight=Math.Min(610,Height);
  Background=Brushes.White;FontFamily=new FontFamily("Microsoft YaHei UI");UseLayoutRounding=true;TextOptions.SetTextFormattingMode(this,TextFormattingMode.Display);
  var lines=Terms.Body.Split('\n');var container=new DockPanel();Content=new Border{Background=Brushes.White,Padding=new Thickness(27,17,27,20),Child=container};
  var header=new StackPanel();DockPanel.SetDock(header,Dock.Top);container.Children.Add(header);
  var pair=new DockPanel();var status=Label(lines[1],12,"#625C83");status.VerticalAlignment=VerticalAlignment.Center;DockPanel.SetDock(status,Dock.Right);pair.Children.Add(status);
  pair.Children.Add(Label("FL 工具箱    /    "+(review?"协议查阅":"首次启动"),13,"#5543D6",true));header.Children.Add(pair);
  var heading=Label("用户协议、隐私说明与风险告知",23,"#21203E",true);heading.Margin=new Thickness(0,5,0,10);header.Children.Add(heading);
  header.Children.Add(new Border{CornerRadius=new CornerRadius(9),Background=ColorOf("#FFF0E9"),Padding=new Thickness(14,10,14,10),Margin=new Thickness(0,0,0,12),Child=Label(lines[2][1..],14,"#9C3515",true)});
  var footer=new StackPanel();DockPanel.SetDock(footer,Dock.Bottom);container.Children.Add(footer);
  var actions=new DockPanel{Margin=new Thickness(0,14,0,0)};
  if(!review){
   void AddCheck(CheckBox check,string text){
    check.Content=Label(text,14,"#282443");check.Margin=new Thickness(1,9,0,0);check.VerticalContentAlignment=VerticalAlignment.Center;check.IsChecked=false;check.IsThreeState=false;
    check.Checked+=(_,_)=>UpdateChoice();check.Unchecked+=(_,_)=>UpdateChoice();AutomationProperties.SetName(check,text);footer.Children.Add(check);
   }
   AddCheck(Consent,"我已阅读并同意用户协议和隐私说明。");
   AddCheck(Risk,"我理解刷写、恢复和 Root 的风险，高风险操作前会另行备份并核对设备。");
   StyleButton(Yes,"同意并进入",true);Yes.IsEnabled=false;
   Yes.Click+=(_,_)=>{
    if(!bottom||Consent.IsChecked!=true||Risk.IsChecked!=true)return;
    try{Terms.Save(path);DialogResult=true;}
    catch(Exception ex){MessageBox.Show(this,"无法保存同意记录，尚未连接设备。\n"+ex.Message,"请检查本地存储权限",MessageBoxButton.OK,MessageBoxImage.Warning);}
   };
   DockPanel.SetDock(Yes,Dock.Right);actions.Children.Add(Yes);
  }else{
   StyleButton(Reset,"清除同意记录并退出");
   Reset.Click+=(_,_)=>{
    if(MessageBox.Show(this,"清除本账户的同意记录并退出当前工具箱？下次启动需要重新确认。不会删除备份或撤销手机授权。","清除记录",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
    try{File.Delete(path);DialogResult=true;}catch(Exception ex){MessageBox.Show(this,ex.Message,"未能清除记录");}
   };
   DockPanel.SetDock(Reset,Dock.Right);actions.Children.Add(Reset);
  }
  StyleButton(No,review?"返回":"不同意并退出");No.IsCancel=true;No.Click+=(_,_)=>DialogResult=false;
  DockPanel.SetDock(No,Dock.Right);actions.Children.Add(No);
  indicator.VerticalAlignment=VerticalAlignment.Center;indicator.FontSize=13;indicator.TextWrapping=TextWrapping.Wrap;indicator.Foreground=ColorOf("#605B80");actions.Children.Add(indicator);
  footer.Children.Add(actions);
  var paper=new StackPanel{Margin=new Thickness(16,3,18,14)};
  foreach(string line in lines.Skip(3)){
   if(string.IsNullOrWhiteSpace(line))continue;
   bool title=line[0]=='#',warning=line[0]=='!';
   var t=Label(title||warning?line[1..]:line,title?16:14,title?"#4437AD":warning?"#9C3515":"#36384C",title||warning);
   t.Margin=new Thickness(0,title?13:7,0,0);paper.Children.Add(t);
  }
  Reader.Content=paper;AutomationProperties.SetName(Reader,"协议全文，可使用方向键和翻页键阅读");
  container.Children.Add(new Border{BorderBrush=ColorOf("#E3E2F2"),Background=ColorOf("#FAFAFE"),BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(10),Padding=new Thickness(0,4,4,4),Child=Reader});
  Reader.ScrollChanged+=(_,_)=>UpdateChoice();ContentRendered+=(_,_)=>{Reader.Focus();UpdateChoice();};
  PreviewKeyDown+=(_,e)=>{if(e.Key==Key.Escape){e.Handled=true;DialogResult=false;}};
  UpdateChoice();
 }
 void UpdateChoice(){
  if(Reader.ViewportHeight>0&&Reader.ExtentHeight>0&&Reader.VerticalOffset>=Reader.ScrollableHeight-1)bottom=true;
  int pc=Reader.ScrollableHeight<=0?0:Math.Clamp((int)(100*Reader.VerticalOffset/Reader.ScrollableHeight),0,100);
  indicator.Text=bottom?(review?"已到正文末尾":Consent.IsChecked==true&&Risk.IsChecked==true?"进入后将检测设备":"请分别确认以上两项"):$"请阅读至末尾    {pc}%";
  Yes.IsEnabled=bottom&&Consent.IsChecked==true&&Risk.IsChecked==true;
 }
}


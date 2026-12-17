using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Diagnostics;
using System.Security.Cryptography;
public partial class Tool{
 static string Asset(params string[] parts)=>Path.Combine([AppContext.BaseDirectory,"resources",..parts]);
 static readonly string adb=Asset("android","adb.exe"),fastboot=Asset("android","fastboot.exe"),mirror=Asset("cast","scrcpy.exe");
 static readonly Dictionary<string,string> Shapes=new(){
 ["overview"]="M3,4 H10 V12 H3 Z M14,4 H21 V8 H14 Z M3,16 H10 V20 H3 Z M14,12 H21 V20 H14 Z",
 ["apps"]="M4,3 H10 V9 H4 Z M16,2 L21,7 17,11 12,6 Z M4,14 H10 V20 H4 Z M14,14 H20 V20 H14 Z",
 ["screen"]="M11,17 H4 Q2,17 2,15 V6 Q2,4 4,4 H19 Q21,4 21,6 V8 M8,21 H11 M10,17 V21 M14,11 H22 V21 H14 Z M17,18 H19",
 ["chip"]="M6,5 H18 Q19,5 19,6 V18 Q19,19 18,19 H6 Q5,19 5,18 V6 Q5,5 6,5 M9,9 H15 V15 H9 Z M9,2 V5 M15,2 V5 M9,19 V22 M15,19 V22 M2,9 H5 M2,15 H5 M19,9 H22 M19,15 H22",
 ["history"]="M3,6 V11 H8 M3,11 A9,9 0 1 1 5,18 M12,7 V12 L16,14",
 ["flash"]="M4,9 V5 Q4,3 6,3 H10 M14,3 H18 Q20,3 20,5 V9 M4,15 V19 Q4,21 6,21 H10 M14,21 H18 Q20,21 20,19 V15 M13,6 L8,13 H12 L11,18 16,11 H12 Z",
 ["root"]="M15,13 A6,6 0 1 0 11,9 L3,17 V21 H7 V18 H10 V15 Z M16,7 L17,8",
 ["rom"]="M2,7 L12,2 22,7 12,12 Z M2,12 L12,17 22,12 M2,17 L12,22 22,17",
 ["about"]="M12,2 A10,10 0 1 1 11.99,2 M10,11 H12 V17 M10,17 H14 M12,7 V7.7",
 ["camera"]="M4,7 H7 L9,4 H15 L17,7 H20 Q22,7 22,9 V18 Q22,20 20,20 H4 Q2,20 2,18 V9 Q2,7 4,7 M12,9 A4,4 0 1 1 11.99,9",
 ["install"]="M12,2 V14 M7,9 L12,14 17,9 M3,14 V19 Q3,21 5,21 H19 Q21,21 21,19 V14",
 ["folder"]="M2,8 V6 Q2,4 4,4 H9 L12,7 H19 Q21,7 21,9 V10 M2,10 H22 L20,20 H4 Z",
 ["battery"]="M4,6 H18 Q20,6 20,8 V16 Q20,18 18,18 H4 Q2,18 2,16 V8 Q2,6 4,6 M22,10 V14 M6,10 V14 M10,10 V14 M14,10 V14",
 ["heat"]="M9,14 V5 A3,3 0 0 1 15,5 V14 A5,5 0 1 1 9,14 M12,17 V9 M18,5 H21 M18,9 H20",
 ["disk"]="M3,15 L6,5 H18 L21,15 V19 H3 Z M3,14 H21 M16,16.5 H18",
 ["refresh"]="M3,10 A9,9 0 0 1 20,8 L21,9 M21,4 V9 H16 M21,14 A9,9 0 0 1 4,16 L3,15 M3,20 V15 H8"
 };
 static FrameworkElement Glyph(string key,string c,int size=18){
 var canvas=new Canvas{Width=24,Height=24};
 canvas.Children.Add(new System.Windows.Shapes.Path{Data=Geometry.Parse(Shapes[key]),Stroke=B(c),StrokeThickness=1.9,StrokeLineJoin=PenLineJoin.Round,StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round});
 return new Viewbox{Width=size,Height=size,Child=canvas,VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Center};
 }
 static Image Brand(int size)=>new(){Source=new BitmapImage(new Uri(Asset("brand","scrcpy.png"))),Width=size,Height=size};
 void SetupBrand(){
 BrandBox.Child=Brand(36);RefreshMark.Child=Glyph("refresh",ink,17);
 }
 static async Task RunCheck(){
 var lines=await File.ReadAllLinesAsync(Asset("sha256.txt"));
 foreach(var line in lines){
 var path=Asset(line[66..]);using var f=File.OpenRead(path);
 if(Convert.ToHexString(await SHA256.HashDataAsync(f))!=line[..64])throw new Exception("文件校验失败  "+Path.GetFileName(path));
 }
 }
}

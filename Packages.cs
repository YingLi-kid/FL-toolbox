using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Windows;
public partial class Tool{
 internal static string ReadArchive(string path,bool module,string product,string build){
 using var file=File.OpenRead(path);
 using var zip=new ZipArchive(file,ZipArchiveMode.Read,true);
 string key=module?"module.prop":"META-INF/com/android/metadata";
 var entry=zip.Entries.SingleOrDefault(x=>x.FullName==key)??throw new Exception("压缩包内未找到 "+key);
 if(entry.Length>65536)throw new Exception("元数据过大");
 using var s=entry.Open();var buf=new byte[(int)entry.Length];s.ReadExactly(buf);
 var lines=System.Text.Encoding.UTF8.GetString(buf).TrimStart('\uFEFF').Split('\n',StringSplitOptions.TrimEntries);
 string Get(string name)=>lines.SingleOrDefault(x=>x.StartsWith(name+"="))?[(name.Length+1)..]??"—";
 string info;
 if(module){
 string[] known={"customize.sh","post-fs-data.sh","service.sh","action.sh","uninstall.sh","system.prop","sepolicy.rule","zygisk/","system/"};
 var present=known.Where(name=>zip.Entries.Any(e=>name.EndsWith('/')?e.FullName.StartsWith(name):e.FullName==name));
 info=$"模块  {Get("name")}    ·    {Get("version")}\n标识  {Get("id")}    ·    作者  {Get("author")}\n说明  {Get("description")}\n包含组件  {string.Join("  ",present)}\n仅查看声明和文件名，未运行脚本，无法据此证明安全。";
 }else{
 string device=Get("pre-device"),pre=Get("pre-build-incremental");
 string match=product=="—"?"请连接 ADB 后核对":!device.Split('|').Contains(product)?"代号不匹配或缺失":pre!="—"&&!pre.Split('|').Contains(build)?"起始版本不匹配":"已列出的代号和起始版本未发现冲突";
 info=$"OTA 类型  {Get("ota-type")}    ·    设备  {device}\n起始版本  {pre}\n目标版本  {Get("post-build-incremental")}\n包含 payload.bin  {(zip.GetEntry("payload.bin")!=null?"是":"否")}\n{match}。未验证签名、防回滚或完整适配性。";
 }
 file.Position=0;return info+"\nSHA-256  "+Convert.ToHexString(SHA256.HashData(file));
 }
 async Task Archive(bool module){
 var path=Pick("ZIP 文件|*.zip");if(path==null)return;
 var product=D("设备代号");var build=D("系统版本");
 var info=await Task.Run(()=>ReadArchive(path,module,product,build));
 Done(info);MessageBox.Show(this,info.Length>1050?info[..1050]+"…":info,module?"模块信息":"OTA 信息",MessageBoxButton.OK,MessageBoxImage.Information);
 }
}

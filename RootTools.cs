using System.IO;
using System.Text.RegularExpressions;
using System.Text.Json;
public partial class Tool{
 async Task Choose(){string p=Pick("启动镜像|*.img");if(p==null)return;choice=await Task.Run(()=>BootImage.Inspect(p));Done(choice.ToString());}
 async Task Extract(){
 var path=Pick("固件包|*.zip;*.tgz;*.tar.gz");if(path==null)return;
 var dir=SafeDir("ROM");Note("正在读取固件，大文件可能需要几分钟…");var files=await Task.Run(()=>BootImage.Extract(path,dir));choice=files.Count==1?files[0]:null;
 Done(string.Join("\n",files.Select(x=>x.ToString()))+"\n"+dir+(choice==null?"\n发现多个镜像，请手动选择。":""));
 }
 async Task Compare(){if(choice==null)throw new Exception("请选择 IMG");string h=Input("验证 SHA-256","粘贴可信来源给出的 64 位 SHA-256");if(h==null)return;
 var now=await Task.Run(()=>BootImage.Inspect(choice.FileName));if(now!=choice||!string.Equals(now.Hash,h,StringComparison.OrdinalIgnoreCase))throw new Exception("哈希不匹配");Done("SHA-256 一致");}
 async Task<Target> TargetNow(){
 string serial=Serial();
 var s=(await Adb(["-s",serial,"shell","getprop ro.product.device; getprop ro.build.version.incremental; getprop ro.boot.slot_suffix; ls /dev/block/by-name | grep -E '^(init_boot|boot)_[ab]$'"])).Replace("\r","").Split('\n');
 if(s.Length<4||s[2] is not ("_a" or "_b")||s[1]==""||s[0]=="")throw new Exception("无法确认 A/B 设备及活动槽");
 var part=s.Contains("init_boot"+s[2])?"init_boot":"boot";
 if(!s.Contains(part+s[2]))throw new Exception("无法识别启动分区");return new(serial,s[0],s[1],s[2][1..],part);
 }
 async Task ScanRoot(){
 var result=await Adb(["-s",Serial(),"shell","command -v su; getprop ro.boot.slot_suffix; ls /dev/block/by-name | grep -E '^(init_boot|boot|vendor_boot|recovery)_[ab]$'"]);
 var list=result.Split('\n',StringSplitOptions.TrimEntries);
 rootStatus=$"内核 {D("内核版本")}    ·    "+(list.Any(x=>x.EndsWith("/su"))?"可见 su 入口，未验证授权":"未发现可见 su 入口")+"\n活动槽 "+list.FirstOrDefault(x=>x is "_a" or "_b")+"    ·    "+string.Join("  ",list.Where(x=>x.EndsWith("_a")||x.EndsWith("_b")).Where(x=>x.Length>2));
 if(D("内核版本").StartsWith("5.4."))rootStatus+="\n5.4 内核不能直接套用 GKI 2.0 通用模块。";
 Done("环境检测完成。未请求 Root 权限。");
 }
 async Task LaunchManager(){
 string s=Serial();
 string cfg=Path.Combine(rootDir,"manager.txt");
 if(File.Exists(cfg)){
 var parts=(await File.ReadAllTextAsync(cfg)).Trim().Split(' ');
 if(parts.Length==2&&parts[0]==s&&Regex.IsMatch(parts[1],@"^[a-zA-Z0-9_.]+/[a-zA-Z0-9_.]+$")){
 string name=parts[1].Split('/')[0];string activity=await Adb(["-s",s,"shell","cmd","package","resolve-activity","--brief",name]);
 if(activity.EndsWith(parts[1])&&Confirm("打开本地配置的管理器 "+name+" ？")){
 var response=await Adb(["-s",s,"shell","am","start","-n",parts[1]]);
 if(response.Contains("Error"))throw new Exception(response);Done("已请求打开管理器");return;}
 if(activity.EndsWith(parts[1]))return;
 }}
 var pkg=await Adb(["-s",s,"shell","pm","list","packages","com.topjohnwu.magisk"]);
 if(!pkg.Split('\n',StringSplitOptions.TrimEntries).Contains("package:com.topjohnwu.magisk"))throw new Exception("未找到默认包名的 Magisk。若已重命名，请在手机上手动打开。");
 await Adb(["-s",s,"shell","monkey","-p","com.topjohnwu.magisk","-c","android.intent.category.LAUNCHER","1"]);Done("已请求打开 Magisk");}
 async Task Push(){
 var d=await TargetNow();var img=choice??throw new Exception("请先选择原厂 IMG");
 if(img.Part!=d.Part||img.Hash==backup?.Image.Hash)throw new Exception("请选择匹配该设备的原厂 "+d.Part+".img");
 if(!Confirm($"{d.Label}\n{img.FileName}\n请确认是该机当前版本的原厂镜像。仅发送到 Download，不写分区。"))return;
 using var held=File.OpenRead(img.FileName);if(await Task.Run(()=>BootImage.Inspect(img.FileName))!=img)throw new Exception("文件已变化");
 string dest="/sdcard/Download/FL_"+img.Part+"_"+Guid.NewGuid().ToString("N")[..8]+".img";
 await Adb(["-s",d.Serial,"push",img.FileName,dest],120);var hash=await Adb(["-s",d.Serial,"shell","sha256sum",dest]);if(!hash.StartsWith(img.Hash,StringComparison.OrdinalIgnoreCase))throw new Exception("传输校验失败");Done("传输成功  "+dest);
 }
 async Task Pull(){
 var d=await TargetNow();var paths=(await Adb(["-s",d.Serial,"shell","ls -1t /sdcard/Download/"])).Split('\n',StringSplitOptions.TrimEntries).Where(x=>Regex.IsMatch(x,@"^magisk_patched[-_a-zA-Z0-9.]+\.img$")).ToArray();
 if(paths.Length==0)throw new Exception("Download 下未找到 magisk_patched 镜像");
 var name=Input("选择修补结果","请核对本次生成的文件名，旧版本不可混用。",paths);if(name==null)return;
 string src="/sdcard/Download/"+name;string path=Path.Combine(SafeDir("Patched"),name);
 await Adb(["-s",d.Serial,"pull",src,path],120);var img=await Task.Run(()=>BootImage.Inspect(path));string hash=await Adb(["-s",d.Serial,"shell","sha256sum",src]);
 if(img.Part!=d.Part||!hash.StartsWith(img.Hash,StringComparison.OrdinalIgnoreCase))throw new Exception("下载校验或分区类型不匹配");
 choice=img;Done("已核验下载文件  "+path);
 }
 async Task Backup(){
 var d=await TargetNow();
 if(!Confirm($"将读取 {d.Label} 的启动分区到电脑。\n会向手机请求 ADB Shell 的 Root 权限，请仅授权本次。不会写入分区。"))return;
 string block="/dev/block/by-name/"+d.Block;
 string dir=SafeDir("Backups");string file=Path.Combine(dir,"partition.img");
 using(var dest=new FileStream(file,FileMode.CreateNew))await Adb(["-s",d.Serial,"exec-out","su","-c","cat "+block],120,dest);
 var img=await Task.Run(()=>BootImage.Inspect(file));
 string hash=await Adb(["-s",d.Serial,"shell","su -c 'sha256sum "+block+"'"],120);
 if(img.Part!=d.Part||!hash.StartsWith(img.Hash,StringComparison.OrdinalIgnoreCase)||await TargetNow()!=d)throw new Exception("分区读取校验失败，不能作为备份");
 var snap=new Snapshot(d,img);
 await File.WriteAllTextAsync(Path.Combine(dir,"backup.json"),JsonSerializer.Serialize(snap));backup=snap;Done("已核验分区备份  "+dir);
 }
 async Task LoadBackup(){
 var path=Pick("FL 备份记录|backup.json");if(path==null)return;
 var snap=JsonSerializer.Deserialize<Snapshot>(await File.ReadAllTextAsync(path));
 var file=Path.Combine(Path.GetDirectoryName(path),"partition.img");
 var img=await Task.Run(()=>BootImage.Inspect(file));
 if(snap?.Device==null||snap.Image==null||img!=(snap.Image with{FileName=file})||snap.Device.Part!=img.Part||snap.Device.Slot is not ("a" or "b")||!Regex.IsMatch(snap.Device.Serial,@"^[a-zA-Z0-9_.-]+$"))throw new Exception("备份记录无效或文件改变");
 if(id!=""&&await TargetNow()!=snap.Device)throw new Exception("当前手机版本或槽位与备份不符");
 backup=new(snap.Device,img);Done("已加载并核验备份。请单独确认当前固件版本。");
 }
}


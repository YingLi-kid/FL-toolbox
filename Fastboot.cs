using System.Diagnostics;
using System.IO;
using System.Text.RegularExpressions;
public partial class Tool{
 static async Task<string> Fast(params string[] args){
 var start=new ProcessStartInfo(fastboot){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true};
 foreach(var a in args)start.ArgumentList.Add(a);
 using var p=Process.Start(start);var output=p.StandardOutput.ReadToEndAsync();var errors=p.StandardError.ReadToEndAsync();
 if(args.Contains("flash"))await p.WaitForExitAsync();
 else{using var t=new CancellationTokenSource(12000);try{await p.WaitForExitAsync(t.Token);}catch(OperationCanceledException){try{p.Kill();}catch{}throw new Exception("Fastboot 等待超时，请检查驱动和连接");}}
 string text=((await output)+"\n"+(await errors)).Trim();
 if(p.ExitCode!=0||text.Contains("FAILED",StringComparison.OrdinalIgnoreCase))throw new Exception(text.Length==0?"Fastboot 执行失败":text);
 return text;
 }
 async Task<string> One(){
 var rows=(await Fast("devices")).Split('\n',StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries);
 if(rows.Length!=1||!Regex.IsMatch(rows[0],@"^[\w.-]+\s+fastboot$"))throw new Exception("需要且只能连接一台 Fastboot 设备。请检查模式与驱动。");
 return Regex.Split(rows[0],@"\s+")[0];}
 static string Value(string text,string key){
 var m=Regex.Match(text,@"(?im)^(?:\(bootloader\)\s*)?"+Regex.Escape(key)+@":\s*([^\s]+)\s*$");
 if(!m.Success)throw new Exception("无法读取 "+key);return m.Groups[1].Value;
 }
 async Task<string> Var(string s,string key)=>Value(await Fast("-s",s,"getvar",key),key);
 async Task DetectFb(){
 fbStatus="未确认 Fastboot 设备";string serial=await One();
 fbStatus="Fastboot   ·   "+serial+"    /    "+await Var(serial,"product")+"    ·    槽 "+await Var(serial,"current-slot")+"    ·    已解锁 "+await Var(serial,"unlocked");Done(fbStatus);
 }
 async Task<Fb> InspectFb(Target d){
 var s=await One();if(d.Serial!=s)throw new Exception("设备序列号与备份不符");
 string product=await Var(s,"product");string slot=await Var(s,"current-slot");
 bool unlocked=await Var(s,"unlocked")=="yes";bool bootloader=await Var(s,"is-userspace")=="no";
 var size=await Var(s,"partition-size:"+d.Block);
 long capacity=size.StartsWith("0x",StringComparison.OrdinalIgnoreCase)?Convert.ToInt64(size,16):long.Parse(size);
 return new(s,product,slot,unlocked,capacity,bootloader);
 }
 void Reboot(string mode)=>Job(async()=>{
 if(id!=""){
 string label=mode switch{"bootloader"=>"Bootloader","recovery"=>"Recovery",_=>"系统"};
 if(mode=="bootloader" && backup!=null && await TargetNow()!=backup.Device)throw new Exception("当前设备与已加载备份的机型、版本或槽不符，请先备份当前设备。");
 if(!Confirm($"重启 {id} 到{label}？投屏会断开，请先保存工作。"))return;
 await Adb(mode==""?["-s",id,"reboot"]:["-s",id,"reboot",mode],25);
 }else{
 if(mode!="")throw new Exception("请先连接 ADB 设备");var s=await One();
 if(!Confirm("将 Fastboot 设备 "+s+" 重启到系统？"))return;await Fast("-s",s,"reboot");}
 fbStatus="模式切换后请重新检测";Done("已发送重启请求");});
 async Task Flash(bool write,bool restore){
 var snap=backup??throw new Exception("请先创建或加载同机启动分区备份");
 var d=snap.Device;var img=restore?snap.Image:choice??throw new Exception("请先选择启动镜像");
 if(id!="")throw new Exception("当前有 ADB 设备在线。请先核对备份与版本，在 Bootloader 模式下执行检查。");
 var phone=await InspectFb(d);FlashPlan.Validate(snap,img,phone);
 if(await Task.Run(()=>BootImage.Inspect(img.FileName)!=img||BootImage.Inspect(snap.Image.FileName)!=snap.Image))throw new Exception("文件已变动");
 string summary=$"{d.Label}\n{img.FileName}\nSHA-256  {img.Hash}";
 if(!write){Done("通过基础检查，需另行确认固件版本及来源。未写入。\n"+summary);return;}
 if(Input("核对当前系统版本","请输入手机实际安装的完整版本号，并核对镜像来自相同版本。若无法确认，请取消。")!=d.Build)throw new Exception("未确认当前系统版本，已取消写入");
 var action=restore?"恢复":"写入";string phrase=action+" "+d.Block+" "+d.Serial;
 if(Input(action+"前确认",summary+"\n\n将覆盖当前启动分区，错误镜像可能无法开机。Fastboot 无法验证系统版本，请自行核对固件、备份来源与电量。\n确认请完整输入   "+phrase)!=phrase)return;
 Note("正在"+action+"，请勿断开 USB 或关闭电脑…");
 await FlashPlan.Execute(snap,img,()=>InspectFb(d),async args=>{var result=await Fast(args);if(!result.Contains("OKAY"))throw new Exception("未收到成功响应，请检查分区状态");});
 Done(action+"命令成功，未自动重启。尚未验证开机状态。");
 }
}


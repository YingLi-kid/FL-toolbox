using System.IO;
using System.Formats.Tar;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

record BootImage(string FileName,string Part,long Size,string Hash,int Header){
 public override string ToString()=>$"{Path.GetFileName(FileName)}   ·   {Part}   /   v{Header}   ·   {Size/1048576.0:0.0} MiB";
 public static BootImage Inspect(string path){
 using var f=File.OpenRead(path);
 if(f.Length<4096||f.Length>536870912)throw new Exception("镜像尺寸异常");
 using var r=new BinaryReader(f);
 if(Encoding.ASCII.GetString(r.ReadBytes(8))!="ANDROID!")throw new Exception("仅支持标准 Android boot / init_boot 镜像");
 uint kernel=r.ReadUInt32();f.Position=40;uint version=r.ReadUInt32();
 if(version>4)throw new Exception("未知启动镜像版本");
 f.Position=version>=3?12:16;uint ram=r.ReadUInt32();
 f.Position=36;long page=version>=3?4096:r.ReadUInt32();
 if(page<2048||page>65536||(page&(page-1))!=0||kernel==0&&(ram==0||version!=4))throw new Exception("启动镜像头无效");
 long Aligned(long n)=>(n+page-1)/page*page;
 if(page+Aligned(kernel)+Aligned(ram)>f.Length)throw new Exception("镜像内容不完整");
 f.Position=0;return new(path,kernel==0?"init_boot":"boot",f.Length,Convert.ToHexString(SHA256.HashData(f)),(int)version);
 }
 public static List<BootImage> Extract(string archive,string dir){
 var result=new List<BootImage>();using var file=File.OpenRead(archive);
 bool Wanted(string name)=>Regex.IsMatch(name,@"(^|/)(init_boot|boot)\.img$")&&!result.Any(x=>Path.GetFileName(x.FileName)==Path.GetFileName(name));
 void Save(string name,long size,Stream input){
 if(size<4096||size>536870912)throw new Exception("压缩包内的镜像大小异常");
 var path=Path.Combine(dir,Path.GetFileName(name));Directory.CreateDirectory(dir);
 using(var dest=new FileStream(path,FileMode.CreateNew)){
 var buf=new byte[131072];while(size>0){int n=input.Read(buf,0,(int)Math.Min(size,buf.Length));if(n==0)throw new EndOfStreamException();dest.Write(buf,0,n);size-=n;}
 if(input.ReadByte()!=-1)throw new Exception("长度不匹配");}
 var img=Inspect(path);if(img.Part+".img"!=Path.GetFileName(path))throw new Exception("文件名与启动镜像类型不匹配");result.Add(img);
 }
 if(archive.EndsWith(".zip",StringComparison.OrdinalIgnoreCase)){
 using var zip=new ZipArchive(file,ZipArchiveMode.Read);
 foreach(var entry in zip.Entries.Where(e=>Wanted(e.FullName))){using var input=entry.Open();Save(entry.FullName,entry.Length,input);}
 }else{
 using var gz=new GZipStream(file,CompressionMode.Decompress);using var tar=new TarReader(gz);
 while(tar.GetNextEntry() is {} e){if(e.DataStream!=null&&e.EntryType is TarEntryType.RegularFile or TarEntryType.V7RegularFile && Wanted(e.Name)){Save(e.Name,e.Length,e.DataStream);if(result.Count==2)break;}}
 }
 if(result.Count==0)throw new Exception("未找到独立 boot.img 或 init_boot.img。暂不支持 payload.bin 增量包。");return result;
 }
}
record Target(string Serial,string Product,string Build,string Slot,string Part){
 public string Block=>Part+"_"+Slot;
 public string Label=>$"{Product}    ·    {Build}    ·    {Block}    ·    {Serial}";
}
record Snapshot(Target Device,BootImage Image);
record Fb(string Serial,string Product,string Slot,bool Unlocked,long Capacity,bool Bootloader);
static class FlashPlan {
 public static void Validate(Snapshot copy,BootImage chosen,Fb phone){
 var d=copy.Device;
 if(!phone.Bootloader||!phone.Unlocked)throw new Exception("需要明确报告已解锁的 Bootloader 模式");
 if(d.Serial!=phone.Serial||d.Product!=phone.Product||d.Slot!=phone.Slot||d.Slot is not ("a" or "b"))throw new Exception("序列号、设备代号或活动槽与备份不匹配");
 if(d.Part is not ("boot" or "init_boot")||d.Part!=copy.Image.Part||chosen.Part!=d.Part||chosen.Header!=copy.Image.Header)throw new Exception("分区类型或镜像头版本不一致");
 if(phone.Capacity!=copy.Image.Size||chosen.Size>phone.Capacity)throw new Exception("分区容量与镜像不匹配");
 }
 public static async Task Execute(Snapshot copy,BootImage image,Func<Task<Fb>> probe,Func<string[],Task> writer){
 using var guard=File.OpenRead(image.FileName);using var backupGuard=File.OpenRead(copy.Image.FileName);
 if(await Task.Run(()=>BootImage.Inspect(image.FileName)!=image||BootImage.Inspect(copy.Image.FileName)!=copy.Image))throw new Exception("文件已变化，取消写入");
 Validate(copy,image,await probe());
 await writer(["-s",copy.Device.Serial,"flash",copy.Device.Block,image.FileName]);
 }
}

using System.IO;
using System.IO.Compression;
using System.Formats.Tar;
public partial class Tool {
 async Task<string> Tests(){
 string real="offline";
 if(id!=""){var target=await TargetNow();await ScanRoot();real=target.Product+" "+target.Block;}
 var dir=Directory.CreateTempSubdirectory("FLTests");
 try{
 string PathOf(string file)=>Path.Combine(dir.FullName,file);
 byte[] bytes=new byte[12288];"ANDROID!"u8.CopyTo(bytes);BitConverter.GetBytes(4096).CopyTo(bytes,8);BitConverter.GetBytes(4096).CopyTo(bytes,12);BitConverter.GetBytes(4).CopyTo(bytes,40);
 File.WriteAllBytes(PathOf("boot.img"),bytes);var img=BootImage.Inspect(PathOf("boot.img"));
 using(var z=ZipFile.Open(PathOf("rom.zip"),ZipArchiveMode.Create))z.CreateEntryFromFile(img.FileName,"test/images/boot.img");
 using(var f=File.Create(PathOf("rom.tgz")))using(var g=new GZipStream(f,CompressionMode.Compress))using(var t=new TarWriter(g))t.WriteEntry(img.FileName,"images/boot.img");
 foreach(var ext in new[]{"zip","tgz"})if(BootImage.Extract(PathOf("rom."+ext),PathOf(ext)).Single().Hash!=img.Hash)throw new Exception(ext);
 using(var z=ZipFile.Open(PathOf("info.zip"),ZipArchiveMode.Create)){void Entry(string name,string text){using var w=new StreamWriter(z.CreateEntry(name).Open());w.Write(text);} Entry("module.prop","name=Test\nid=demo");Entry("META-INF/com/android/metadata","pre-device=venus\npre-build-incremental=1");}
 if(!ReadArchive(PathOf("info.zip"),true,"venus","1").Contains("Test")||!ReadArchive(PathOf("info.zip"),false,"venus","2").Contains("起始版本不匹配"))throw new Exception("metadata");
 var d=new Target("test","venus","build","a","boot");var snap=new Snapshot(d,img);var ok=new Fb("test","venus","a",true,img.Size,true);
 if(Value("(bootloader) partition-size:boot_a: 0x00003000\nFinished.","partition-size:boot_a")!="0x00003000")throw new Exception("fastboot parse");
 int calls=0,rejected=0;
 Task Writer(string[] args){calls++;if(!args.SequenceEqual(new[]{"-s","test","flash","boot_a",img.FileName}))throw new Exception("wrong target");return Task.CompletedTask;}
 async Task Reject(Fb fb,BootImage selected){
 bool blocked=false;try{await FlashPlan.Execute(snap,selected,()=>Task.FromResult(fb),Writer);}catch{blocked=true;}
 if(!blocked||calls>1)throw new Exception("unexpected write");rejected++;}
 await FlashPlan.Execute(snap,img,()=>Task.FromResult(ok),Writer);
 if(calls!=1)throw new Exception("writer");
 foreach(var bad in new[]{ok with{Unlocked=false},ok with{Slot="b"},ok with{Serial="other"},ok with{Product="other"},ok with{Capacity=80},ok with{Bootloader=false}})await Reject(bad,img);
 BitConverter.GetBytes(0).CopyTo(bytes,8);File.WriteAllBytes(PathOf("init_boot.img"),bytes);
 var init=BootImage.Inspect(PathOf("init_boot.img"));await Reject(ok,init);
 File.WriteAllBytes(img.FileName,bytes);await Reject(ok,img);
 if((await Fast("devices")).Trim()!="")real+=" fastboot present";
 return $"PASS: {real}; ZIP/TGZ; module/OTA; Fastboot parser; mock writes={calls}; rejected={rejected}";
 }finally{dir.Delete(true);}
 }
}


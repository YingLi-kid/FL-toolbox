using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Media;
public partial class Tool {
 static readonly Lazy<Dictionary<string,(string Title,string Body)>> Catalog=new(()=>{
  var db=new Dictionary<string,(string,string)>(StringComparer.Ordinal);
  string path=Asset("SystemApps.tsv");
  if(File.Exists(path))foreach(var line in File.ReadLines(path)){
   var p=line.Split('\t');
   if(p.Length==3&&PackageName(p[0])&&p[1].Length>0&&p[2].Length>0)db[p[0]]=(p[1],p[2]);
  }
  return db;
 });
 static string DecodeText(string[] row,int i){
  if(i>=row.Length||row[i].Length>12000)return "";
  try{return Regex.Replace(Encoding.UTF8.GetString(Convert.FromBase64String(row[i])),@"[\s\p{Cc}]+"," ").Trim();}
  catch(FormatException){return "";}
 }
 static PhoneEntry SystemEntry(string pkg,bool launcher,string label,string description){
  if(label==pkg||label.StartsWith(pkg+".")||label.Length>64)label="";
  string title,body,source;
  if(Catalog.Value.TryGetValue(pkg,out var known)){
   title=known.Title;body=known.Body;source="FL 离线说明 · 按包名匹配，具体功能以本机系统为准。";
   if(title=="动态壁纸"&&label!="")title+=" · "+label;
   if(body.StartsWith('?')){body=body[1..];source="待确认 · 根据包名和系统标签推测，缺少明确的功能说明。";}
  }else if(description!=""&&description!=label&&description!=pkg){
   title=label==""?"系统服务":label;
   body=description.Length<=200?description:description[..200]+"…";source="手机系统提供的说明";
  }else if(Regex.IsMatch(pkg,@"(^|\.)(overlay|rro)(\.|$)")){
   title=label==""?"资源适配包":label;
   body="可能用于调整界面文字、图标或默认配置，具体目标尚未确认。";source="待确认 · 根据资源包命名推测。";
  }else{
   title=label==""?"未命名系统包":label;
   body=launcher?"有桌面启动入口，手机未提供具体用途。":"未发现桌面启动入口，手机未提供具体用途。";
   source="待确认 · 暂无对应的离线说明。";
  }
  return new(pkg,title,true,null){
   Kind=launcher?"系统 APP":"系统组件",Details=body,SystemLabel=label,Origin=source
  };
 }
}

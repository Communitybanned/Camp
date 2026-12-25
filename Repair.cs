using System;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Security.Cryptography;

partial class Camp {
 const string baseJson="versions/1.20.1/1.20.1.json",baseJar="versions/1.20.1/1.20.1.jar";
 const string baseHash="2FD6966AB8F75942995164E4E50E748E235869145C80A1B40A6B7E8819810FC4";
 const string clientHash="56B71336D2B4FDFFD197F56595B0DA93E32A946F78F382A299B8F4B92758BB0F";
 const string forgeJson="versions/"+forgeId+"/"+forgeId+".json";
 static string GameFile(string path){return Path.Combine(mc,path.Replace('/','\\'));}
 static bool NeedForge(){
  if(!File.Exists(GameFile(forgeJson)))return true;
  string folder="libraries/net/minecraftforge/forge/1.20.1-47.4.10/forge-1.20.1-47.4.10-";
  if(!File.Exists(GameFile(folder+"client.jar"))||!File.Exists(GameFile(folder+"universal.jar")))return true;
  var f=new JavaScriptSerializer().Deserialize<ForgeVersion>(File.ReadAllText(GameFile(forgeJson)));
  return f.libraries.Any(l=>!File.Exists(GameFile("libraries/"+l.downloads.artifact.path)));
 }
 static bool WindowsLib(Library l){
  return !l.name.StartsWith("ca.weblite:")&&(!l.name.Contains(":natives-")||l.name.EndsWith(":natives-windows"));
 }
 static bool NeedsRepair(){
  if(!File.Exists(GameFile(baseJson))||!File.Exists(GameFile(baseJar))||!File.Exists(GameFile("assets/indexes/5.json"))||NeedForge())return true;
  var v=new JavaScriptSerializer().Deserialize<BaseVersion>(File.ReadAllText(GameFile(baseJson)));
  return v.libraries.Where(WindowsLib).Any(l=>!File.Exists(GameFile("libraries/"+l.downloads.artifact.path)));
 }
 static void AddMissing(string source,string dst){
  if(File.Exists(dst))return;
  Directory.CreateDirectory(Path.GetDirectoryName(dst));
  string temp=dst+"."+Guid.NewGuid().ToString("N")+".tmp";
  try{File.Copy(source,temp);File.Move(temp,dst);}
  finally{if(File.Exists(temp))File.Delete(temp);}
 }
 static void MojangFile(string path,string url,string hash){
  string dest=GameFile(path);
  if(File.Exists(dest))return;
  if(!url.StartsWith("https://libraries.minecraft.net/")&&!url.StartsWith("https://piston-meta.mojang.com/"))throw new IOException("Неизвестный источник библиотеки.");
  string cache=Path.GetFullPath(".camp/repair/"+hash);
  Directory.CreateDirectory(Path.GetDirectoryName(cache));
  using(var web=new UpdateWeb())web.DownloadFile(url,cache);
  using(var sha=SHA1.Create())using(var stream=File.OpenRead(cache))
   if(BitConverter.ToString(sha.ComputeHash(stream)).Replace("-","").ToLowerInvariant()!=hash)throw new IOException("Не удалось проверить "+path);
  AddMissing(cache,dest);
 }
 static void RepairGame(string java,Action<string> progress){
  System.Net.ServicePointManager.SecurityProtocol|=System.Net.SecurityProtocolType.Tls12;
  progress("Восстановление Minecraft 1.20.1…");
  if(!File.Exists(GameFile(baseJson)))AddMissing(Fetch("https://piston-meta.mojang.com/v1/packages/7d22ec1fc932b4fcd0606ad7d076e47c31bb98c9/1.20.1.json",".camp/repair/1.20.1.json",baseHash),GameFile(baseJson));
  if(!File.Exists(GameFile(baseJar))){
   string local=Directory.GetFiles(GameFile("versions"),"*.jar",SearchOption.AllDirectories).FirstOrDefault(p=>new FileInfo(p).Length==23028853&&Matches(p,clientHash));
   AddMissing(local??Fetch("https://piston-data.mojang.com/v1/objects/0c3ec587af28e5a785c0b4a7b8a30f9a8f78f838/client.jar",".camp/repair/client.jar",clientHash),GameFile(baseJar));
  }
  var meta=Matches(GameFile(baseJson),baseHash)?GameFile(baseJson):Fetch("https://piston-meta.mojang.com/v1/packages/7d22ec1fc932b4fcd0606ad7d076e47c31bb98c9/1.20.1.json",".camp/repair/1.20.1.json",baseHash);
  var v=new JavaScriptSerializer().Deserialize<BaseVersion>(File.ReadAllText(meta));
  MojangFile("assets/indexes/5.json","https://piston-meta.mojang.com/v1/packages/ef481936bccc3dc35f79e95357c2e5d8ea968935/5.json","ef481936bccc3dc35f79e95357c2e5d8ea968935");
  progress("Проверка библиотек Minecraft…");
  Parallel.ForEach(v.libraries.Where(WindowsLib),new ParallelOptions{MaxDegreeOfParallelism=4},l=>{
   var a=l.downloads.artifact;MojangFile("libraries/"+a.path,a.url,a.sha1);
  });
  if(!NeedForge())return;
  progress("Установка Forge 47.4.10. Это может занять несколько минут…");
  string installer=Path.GetFullPath(Fetch("https://maven.minecraftforge.net/net/minecraftforge/forge/1.20.1-47.4.10/forge-1.20.1-47.4.10-installer.jar",".camp/repair/forge.jar","1912760B4CB6B803D8A826DE603C9076B1DA71EC2765E9A1F8C1CA78F65278E3"));
  string stage=Path.GetFullPath(".camp/repair/forge-client");
  Directory.CreateDirectory(stage);
  File.WriteAllText(stage+"/launcher_profiles.json","{\"profiles\":{}}");
  AddMissing(GameFile(baseJar),Path.Combine(stage,baseJar));
  AddMissing(meta,Path.Combine(stage,baseJson));
  var start=new ProcessStartInfo(java,"-jar \""+installer+"\" --installClient ."){WorkingDirectory=stage,UseShellExecute=false,CreateNoWindow=true};
  using(var p=Process.Start(start)){
   p.WaitForExit();
   if(p.ExitCode!=0||!File.Exists(Path.Combine(stage,forgeJson)))throw new IOException("Forge не установился. Проверь .camp/repair/forge-client/installer.log и повтори запуск.");
  }
  foreach(string file in Directory.GetFiles(Path.Combine(stage,"libraries"),"*.jar",SearchOption.AllDirectories))
   AddMissing(file,GameFile(file.Substring(stage.Length+1)));
  AddMissing(Path.Combine(stage,forgeJson),GameFile(forgeJson));
  if(NeedForge())throw new IOException("Установка Forge неполная. Повтори запуск.");
 }
}

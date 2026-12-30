using System;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Security.Cryptography;

partial class Camp {
 static string ForgeInstaller(string version){
  string hash=version=="47.4.29"?"A60F4E219ABC6AE5AB5C9C0458741FBB8ABA15DEAF444810FF61BF3E94E907F4":"1912760B4CB6B803D8A826DE603C9076B1DA71EC2765E9A1F8C1CA78F65278E3";
  string forge="1.20.1-"+version;
  return Path.GetFullPath(Fetch("https://maven.minecraftforge.net/net/minecraftforge/forge/"+forge+"/forge-"+forge+"-installer.jar",".camp/repair/forge-"+version+".jar",hash));
 }
 const string baseJson="versions/1.20.1/1.20.1.json",baseJar="versions/1.20.1/1.20.1.jar";
 const string baseHash="2FD6966AB8F75942995164E4E50E748E235869145C80A1B40A6B7E8819810FC4";
 const string clientHash="56B71336D2B4FDFFD197F56595B0DA93E32A946F78F382A299B8F4B92758BB0F";
 const string requirements="config/camp-runtime.txt";
 const string classic="minecraft=1.20.1 forge=47.4.10 java=17";
 const string modern="minecraft=1.20.1 forge=47.4.29 java=17";
 static bool IsRunecraft(string dir){
  return File.Exists(Path.Combine(dir,"..","runecraft-47.4.29"))||
   (Directory.Exists(dir+"/mods")&&Directory.EnumerateFiles(dir+"/mods","runecraftcore-*.jar").Any());
 }
 static string RequiredForge(string dir){return Platform.Read(dir).Version;}
 static void WriteRequirements(string src,string dest){Platform.Read(src).Save(dest);}
 static string RuntimeRoot(string version){
  string local=Path.GetFullPath(".camp/rc/forge");
  return version=="47.4.29"&&File.Exists(Path.Combine(local,ForgeJson(version)))?local:mc;
 }
 static string ForgeJson(string version){
  string id="1.20.1-forge-"+version;
  return "versions/"+id+"/"+id+".json";
 }
 static string JavaBin(){
  foreach(string root in new[]{GameFile("runtime/java-runtime-gamma/windows/java-runtime-gamma"),Path.GetFullPath(".camp/runtime/temurin17")}){
   if(File.Exists(root+"/bin/java.exe")&&File.Exists(root+"/bin/javaw.exe")&&File.Exists(root+"/release")&&
    File.ReadLines(root+"/release").Any(l=>l.StartsWith("JAVA_VERSION=\"17.")))return Path.Combine(root,"bin");
  }
  return null;
 }
 static string EnsureJava(Action<string> progress){
  System.Net.ServicePointManager.SecurityProtocol|=System.Net.SecurityProtocolType.Tls12;
  var bin=JavaBin();
  if(bin!=null)return bin;
  if(!Environment.Is64BitOperatingSystem)throw new IOException("Для сборки требуется 64-разрядная Windows.");
  progress("Установка Java 17 для Camp…");
  string zip=Fetch("https://github.com/adoptium/temurin17-binaries/releases/download/jdk-17.0.21.1%2B2/OpenJDK17U-jre_x64_windows_hotspot_17.0.21.1_2.zip",".camp/repair/java17.zip","739D8F2FD286DC2736D55CC8C9260980BAEFD275AD48CDA242335BB0F08E0795");
  string dest=Path.GetFullPath(".camp/runtime/temurin17"),temp=dest+"-"+Guid.NewGuid().ToString("N");
  try{
   System.IO.Compression.ZipFile.ExtractToDirectory(zip,temp);
   var jre=Directory.GetDirectories(temp).Single();
   if(Directory.Exists(dest))Directory.Move(dest,temp+"-old");
   Directory.Move(jre,dest);
  }finally{if(Directory.Exists(temp))Directory.Delete(temp,true);}
  bin=JavaBin();
  if(bin==null)throw new IOException("Не удалось установить Java 17.");
  return bin;
 }
 class GameAsset {public string hash{get;set;}public long size{get;set;}}
 class GameIndex {public System.Collections.Generic.Dictionary<string,GameAsset> objects{get;set;}}
 static void PrepareAssets(Action<string> progress,string id="5"){
  var index=new JavaScriptSerializer().Deserialize<GameIndex>(File.ReadAllText(GameFile("assets/indexes/"+id+".json")));
  var missing=index.objects.Values.GroupBy(a=>a.hash).Select(g=>g.First()).Where(a=>{
   if(!System.Text.RegularExpressions.Regex.IsMatch(a.hash,@"\A[a-f0-9]{40}\z"))throw new IOException("Повреждён индекс ресурсов.");
   var file=new FileInfo(GameFile("assets/objects/"+a.hash.Substring(0,2)+"/"+a.hash));
   return !file.Exists||file.Length!=a.size;
  }).ToArray();
  int done=0;
  if(missing.Length==0)return;
  var service=System.Net.ServicePointManager.FindServicePoint(new Uri("https://resources.download.minecraft.net/"));
  service.ConnectionLimit=Math.Max(service.ConnectionLimit,8);
  progress("Загрузка ресурсов Minecraft…");
  Parallel.ForEach(missing,new ParallelOptions{MaxDegreeOfParallelism=8},a=>{
   string part=a.hash.Substring(0,2)+"/"+a.hash;
   string path="assets/objects/"+part;
   MojangFile(path,"https://resources.download.minecraft.net/"+part,a.hash,true);
   int n=System.Threading.Interlocked.Increment(ref done);
   if(n==1||n%20==0||n==missing.Length)progress("Ресурсы Minecraft   "+n+" / "+missing.Length);
  });
 }
 static bool ReadableIndex(string path){
  try{
   var data=new JavaScriptSerializer().Deserialize<GameIndex>(File.ReadAllText(path));
   return data!=null&&data.objects!=null&&data.objects.Count>0&&data.objects.Values.All(a=>a!=null&&a.size>=0&&System.Text.RegularExpressions.Regex.IsMatch(a.hash??"",@"\A[a-f0-9]{40}\z"));
  }catch(ArgumentException){return false;}catch(InvalidOperationException){return false;}
 }
 static void PrepareGame(string dir,Action<string> progress){
  System.Net.ServicePointManager.SecurityProtocol|=System.Net.SecurityProtocolType.Tls12;
  var platform=Platform.Read(dir);
  if(!platform.Forge){SetupModernClient(platform,Path.Combine(JavaFor(platform,progress),"java.exe"),progress);return;}
  string version=platform.Version;
  string java=Path.Combine(EnsureJava(progress),"java.exe");
  if(File.Exists(GameFile(baseJar))&&!Matches(GameFile(baseJar),clientHash)){
   progress("Восстановление повреждённого клиента Minecraft…");
   GetChecked("https://piston-data.mojang.com/v1/objects/0c3ec587af28e5a785c0b4a7b8a30f9a8f78f838/client.jar",GameFile(baseJar),clientHash);
  }
  const string indexHash="ef481936bccc3dc35f79e95357c2e5d8ea968935";
  string indexFile=GameFile("assets/indexes/5.json");
  if(File.Exists(indexFile)&&!ReadableIndex(indexFile))
   MojangFile("assets/indexes/5.json","https://piston-meta.mojang.com/v1/packages/"+indexHash+"/5.json",indexHash,true);
  if(NeedsRepair(version))RepairGame(java,version,progress);
  PrepareAssets(progress);
 }

 static string GameFile(string path){return Path.Combine(mc,path.Replace('/','\\'));}
 static bool NeedForge(string version){
  string root=RuntimeRoot(version);
  if(!File.Exists(Path.Combine(root,ForgeJson(version))))return true;
  string folder="libraries/net/minecraftforge/forge/1.20.1-"+version+"/forge-1.20.1-"+version+"-";
  if(!File.Exists(Path.Combine(root,folder+"client.jar"))||!File.Exists(Path.Combine(root,folder+"universal.jar")))return true;
  if(!File.Exists(Path.Combine(root,"libraries/net/minecraft/client/1.20.1-20230612.114412/client-1.20.1-20230612.114412-extra.jar")))return true;
  var f=new JavaScriptSerializer().Deserialize<ForgeVersion>(File.ReadAllText(Path.Combine(root,ForgeJson(version))));
  return f.libraries.Any(l=>!File.Exists(Path.Combine(root,"libraries/"+l.downloads.artifact.path)));
 }
 static bool WindowsLib(Library l){
  return !l.name.StartsWith("ca.weblite:")&&(!l.name.Contains(":natives-")||l.name.EndsWith(":natives-windows"));
 }
 static bool NeedsRepair(string version){
  if(!File.Exists(GameFile(baseJson))||!File.Exists(GameFile(baseJar))||!File.Exists(GameFile("assets/indexes/5.json"))||NeedForge(version))return true;
  var v=new JavaScriptSerializer().Deserialize<BaseVersion>(File.ReadAllText(GameFile(baseJson)));
  string root=RuntimeRoot(version);
  return v.libraries.Where(WindowsLib).Any(l=>!File.Exists(Path.Combine(root,"libraries/"+l.downloads.artifact.path)));
 }
 static void AddMissing(string source,string dst){
  if(File.Exists(dst))return;
  Directory.CreateDirectory(Path.GetDirectoryName(dst));
  string temp=dst+"."+Guid.NewGuid().ToString("N")+".tmp";
  try{File.Copy(source,temp);File.Move(temp,dst);}
  finally{if(File.Exists(temp))File.Delete(temp);}
 }
 static void MojangFile(string path,string url,string hash,bool replace=false){
  string dest=GameFile(path);
  if(!replace&&File.Exists(dest))return;
  if(!url.StartsWith("https://resources.download.minecraft.net/")&&!url.StartsWith("https://libraries.minecraft.net/")&&!url.StartsWith("https://piston-meta.mojang.com/"))throw new IOException("Неизвестный источник библиотеки.");
  Directory.CreateDirectory(Path.GetDirectoryName(dest));
  string cache=dest+"."+Guid.NewGuid().ToString("N")+".tmp";
  try{
   for(int attempt=0;;attempt++){
    try{using(var web=new UpdateWeb())web.DownloadFile(url,cache);break;}
    catch(System.Net.WebException){if(attempt>=2)throw;System.Threading.Thread.Sleep(500*(attempt+1));}
   }
   using(var sha=SHA1.Create())using(var stream=File.OpenRead(cache))
    if(BitConverter.ToString(sha.ComputeHash(stream)).Replace("-","").ToLowerInvariant()!=hash)throw new IOException("Не удалось проверить "+path);
   if(replace&&File.Exists(dest))File.Replace(cache,dest,null);
   else if(!File.Exists(dest))File.Move(cache,dest);
  }finally{if(File.Exists(cache))File.Delete(cache);}
 }
 static void RepairGame(string java,string version,Action<string> progress){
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
  string root=RuntimeRoot(version);
  if(root!=mc)foreach(var l in v.libraries.Where(WindowsLib)){
   string rel="libraries/"+l.downloads.artifact.path;
   AddMissing(GameFile(rel),Path.Combine(root,rel));
  }
  if(!NeedForge(version))return;
  progress("Установка Forge "+version+"…");
  string installer=LoaderInstaller(new Platform("1.20.1","Forge",version));
  string stage=Path.GetFullPath(".camp/repair/forge-client-"+version);
  Directory.CreateDirectory(stage);
  File.WriteAllText(stage+"/launcher_profiles.json","{\"profiles\":{}}");
  AddMissing(GameFile(baseJar),Path.Combine(stage,baseJar));
  AddMissing(meta,Path.Combine(stage,baseJson));
  var start=new ProcessStartInfo(java,"-jar \""+installer+"\" --installClient ."){WorkingDirectory=stage,UseShellExecute=false,CreateNoWindow=true};
  using(var p=Process.Start(start)){
   p.WaitForExit();
   if(p.ExitCode!=0||!File.Exists(Path.Combine(stage,ForgeJson(version))))throw new IOException("Forge не установился. Проверь .camp/repair/forge-client-"+version+"/installer.log и повтори запуск.");
  }
  foreach(string file in Directory.GetFiles(Path.Combine(stage,"libraries"),"*.jar",SearchOption.AllDirectories))
   AddMissing(file,Path.Combine(root,file.Substring(stage.Length+1)));
  AddMissing(Path.Combine(stage,ForgeJson(version)),Path.Combine(root,ForgeJson(version)));
  if(NeedForge(version))throw new IOException("Установка Forge неполная. Повтори запуск.");
 }
}

using System;
using System.IO;
using System.Linq;
using System.IO.Compression;
using System.Diagnostics;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Security.Cryptography;
using System.Text.RegularExpressions;

partial class Camp {
 static string JavaFor(Platform p,Action<string> progress){
  if(p.External)throw new IOException("Для этого профиля доступен экспорт в Prism Launcher. Сервер Camp не поддерживается.");
  if(p.Java=="17")return EnsureJava(progress);
  System.Net.ServicePointManager.SecurityProtocol|=System.Net.SecurityProtocolType.Tls12;
  string dest=Path.GetFullPath(".camp/runtime/temurin21");
  foreach(string root in new[]{GameFile("runtime/java-runtime-delta/windows/java-runtime-delta"),dest})
   if(File.Exists(root+"/bin/java.exe")&&File.Exists(root+"/bin/javaw.exe")&&File.Exists(root+"/release")&&File.ReadLines(root+"/release").Any(l=>l.StartsWith("JAVA_VERSION=\"21.")))return Path.Combine(root,"bin");
  progress("Установка Java 21 для Minecraft 1.21.1…");
  string zip=Fetch("https://github.com/adoptium/temurin21-binaries/releases/download/jdk-21.0.13.1%2B2/OpenJDK21U-jre_x64_windows_hotspot_21.0.13.1_2.zip",".camp/repair/java21.zip","E15EE1E54A5A3B38027A09CEDFA87BC3348D7DD3CE50866DD3D9671D7FFFC6C1");
  string stage=dest+"-"+Guid.NewGuid().ToString("N");
  try{
   ZipFile.ExtractToDirectory(zip,stage);
   var jre=Directory.GetDirectories(stage).Single();
   if(Directory.Exists(dest))Directory.Move(dest,stage+"-old");
   Directory.Move(jre,dest);
  }finally{if(Directory.Exists(stage))Directory.Delete(stage,true);}
  return Path.Combine(dest,"bin");
 }
 static string FileDigest(string path,int bits){
  using(HashAlgorithm alg=bits==512?(HashAlgorithm)SHA512.Create():bits==256?(HashAlgorithm)SHA256.Create():SHA1.Create())
  using(var src=File.OpenRead(path))return BitConverter.ToString(alg.ComputeHash(src)).Replace("-","").ToLowerInvariant();
 }
 static string GetChecked(string url,string file,string hash){
  hash=hash.Trim().ToLowerInvariant();
  if(!Regex.IsMatch(hash,@"\A(?:[a-f0-9]{40}|[a-f0-9]{64}|[a-f0-9]{128})\z"))throw new IOException("Некорректная контрольная сумма для "+Path.GetFileName(file));
  if(File.Exists(file)&&FileDigest(file,hash.Length*4)==hash)return file;
  Directory.CreateDirectory(Path.GetDirectoryName(file));
  string temp=Path.Combine(Path.GetDirectoryName(file),Path.GetRandomFileName());
  try{
   for(int attempt=0;;attempt++)try{using(var web=FreshWeb())web.DownloadFile(url,temp);break;}catch(System.Net.WebException){if(attempt==2)throw;System.Threading.Thread.Sleep(500*(attempt+1));}
   if(FileDigest(temp,hash.Length*4)!=hash)throw new IOException("Не удалось проверить "+Path.GetFileName(file));
   if(File.Exists(file))File.Replace(temp,file,null);else File.Move(temp,file);
   return file;
  }finally{if(File.Exists(temp))File.Delete(temp);}
 }
 static string LoaderInstaller(Platform p){
  if(p.Forge&&(p.Version=="47.4.10"||p.Version=="47.4.29"))return ForgeInstaller(p.Version);
  string url=p.Neo?"https://maven.neoforged.net/releases/net/neoforged/neoforge/"+p.Version+"/neoforge-"+p.Version+"-installer.jar":
   "https://maven.minecraftforge.net/net/minecraftforge/forge/"+p.Game+"-"+p.Version+"/forge-"+p.Game+"-"+p.Version+"-installer.jar";
  string hash="055ACC0E97AB089923F47359A3D1395E11A5E571FE152ACE0AF1F27745D3696C";
  if(!p.Neo||p.Version!="21.1.269")using(var w=FreshWeb())hash=w.DownloadString(url+".sha1").Trim().Split(' ')[0];
  return Path.GetFullPath(GetChecked(url,".camp/repair/"+p.Id+".jar",hash));
 }
 static string FabricUrl(Platform p){return "https://meta.fabricmc.net/v2/versions/loader/"+p.Game+"/"+p.Version+"/";}
 static void SetupFabricServer(Platform p,string stage,Action<string> progress){
  progress("Установка сервера "+p.Label+"…");
  string url=FabricUrl(p)+"2.0.1/server/jar";
  string path=Path.Combine(stage,p.Args);
  if(p.Version=="0.20.1")GetChecked(url,path,p.Game=="1.20.1"?"EE1449A256A6F2F206B18832A08E79D6381BC1617D078A5911DDEE79C13C1601":"7B79632F2BD798383FA26C982AC29D85E9C0B0D638AEA610932C332A1A6DB8D1");
  else using(var w=FreshWeb())w.DownloadFile(url,path);
  using(var z=ZipFile.OpenRead(path))if(z.GetEntry("META-INF/MANIFEST.MF")==null)throw new IOException("Повреждён загрузчик Fabric.");
 }
 static string RuntimeDir(Platform p){return p.Forge?RuntimeRoot(p.Version):Path.GetFullPath(".camp/runtime/"+p.Id);}
 static string ProfileJson(Platform p){return "versions/"+p.Id+"/"+p.Id+".json";}
 static string VanillaPath(Platform p,string ext){return "versions/"+p.Game+"/"+p.Game+ext;}
 static void SetupFabricClient(Platform p,string root){
  var json=new JavaScriptSerializer();
  string path=Path.Combine(root,ProfileJson(p));
  if(File.Exists(path)){
   var prior=json.Deserialize<ForgeVersion>(File.ReadAllText(path));
   if(prior.libraries.All(l=>File.Exists(Path.Combine(root,"libraries",l.downloads.artifact.path))))return;
  }
  using(var w=FreshWeb()){
   var data=json.Deserialize<ForgeVersion>(w.DownloadString(FabricUrl(p)+"profile/json"));
   foreach(var l in data.libraries){
    var v=l.name.Split(':');
    if(v.Length!=3||v.Any(x=>!Regex.IsMatch(x,@"\A[\w-][\w.+-]*\z")))throw new IOException("Неизвестный формат библиотеки Fabric.");
    string rel=v[0].Replace('.','/')+"/"+v[1]+"/"+v[2]+"/"+v[1]+"-"+v[2]+".jar";
    string url="https://maven.fabricmc.net/"+rel;
    string sha=l.sha1??w.DownloadString(url+".sha1").Trim().Split(' ')[0];
    GetChecked(url,Path.Combine(root,"libraries",rel),sha);
    l.downloads=new Downloads{artifact=new Artifact{path=rel,sha1=sha,url=url}};
   }
   Directory.CreateDirectory(Path.GetDirectoryName(path));
   File.WriteAllText(path,json.Serialize(data));
  }
 }
 static void SetupModernClient(Platform p,string java,Action<string> progress){
  string root=RuntimeDir(p);
  string metaHash=p.Game=="1.20.1"?"1b7bc59c96a8f0461b9adc15cbe7d3985b2d6004":"46a0d7e24a0c94496e0390bbe6e6c416d1ee16be";
  progress("Подготовка Minecraft "+p.Game+"…");
  string meta=GetChecked("https://piston-meta.mojang.com/v1/packages/"+metaHash+"/"+p.Game+".json",Path.Combine(root,VanillaPath(p,".json")),metaHash);
  var v=new JavaScriptSerializer().Deserialize<BaseVersion>(File.ReadAllText(meta));
  string hash=p.Game=="1.20.1"?"0c3ec587af28e5a785c0b4a7b8a30f9a8f78f838":"30c73b1c5da787909b2f73340419fdf13b9def88";
  string game=Path.Combine(root,VanillaPath(p,".jar"));
  var old=GameFile(VanillaPath(p,".jar"));
  if(!File.Exists(game)&&File.Exists(old)&&FileDigest(old,160)==hash)AddMissing(old,game);
  GetChecked("https://piston-data.mojang.com/v1/objects/"+hash+"/client.jar",game,hash);
  string index="assets/indexes/"+v.assets+".json";
  MojangFile(index,v.assetIndex.url,v.assetIndex.sha1,!File.Exists(GameFile(index))||FileDigest(GameFile(index),160)!=v.assetIndex.sha1);
  progress("Установка библиотек "+p.Loader+"…");
  Parallel.ForEach(v.libraries.Where(WindowsLib),new ParallelOptions{MaxDegreeOfParallelism=5},l=>{
   var a=l.downloads.artifact;
   string lib=Path.Combine(root,"libraries",a.path);
   if(!File.Exists(lib)){
    string src=GameFile("libraries/"+a.path);
    if(File.Exists(src)&&FileDigest(src,160)==a.sha1)AddMissing(src,lib);
    else GetChecked(a.url,lib,a.sha1);
   }
  });
  if(p.Fabric)SetupFabricClient(p,root);
  else{
   string file=Path.Combine(root,ProfileJson(p));
   if(!File.Exists(file)||new JavaScriptSerializer().Deserialize<ForgeVersion>(File.ReadAllText(file)).libraries.Any(l=>!File.Exists(Path.Combine(root,"libraries",l.downloads.artifact.path)))){
    progress("Установка "+p.Loader+" "+p.Version+"…");
    File.WriteAllText(Path.Combine(root,"launcher_profiles.json"),"{\"profiles\":{}}");
    using(var proc=Process.Start(new ProcessStartInfo(java,"-jar \""+LoaderInstaller(p)+"\" --installClient ."){WorkingDirectory=root,UseShellExecute=false,CreateNoWindow=true})){
     proc.WaitForExit();
     if(proc.ExitCode!=0||!File.Exists(file))throw new IOException("Ошибка установки "+p.Label+". Журнал: "+root+"\\installer.log");
    }
   }
  }
  PrepareAssets(progress,v.assets);
 }
}
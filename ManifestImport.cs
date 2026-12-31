using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Collections.Generic;
using System.Net;
using System.Web.Script.Serialization;
using System.Threading.Tasks;
using System.Text.RegularExpressions;
using System.Windows.Forms;

partial class Camp {
 class ModrinthIndex {
  public string game{get;set;} public int formatVersion{get;set;}
  public Dictionary<string,string> dependencies{get;set;}
  public PackFile[] files{get;set;}
 }
 class PackFile {
  public Dictionary<string,string> hashes{get;set;} public Dictionary<string,string> env{get;set;}
  public string path{get;set;} public string[] downloads{get;set;} public long fileSize{get;set;}
 }
 class CurseIndex {
  public CurseGame minecraft{get;set;} public CurseRef[] files{get;set;}
  public string overrides{get;set;} public string manifestType{get;set;}
 }
 class CurseGame {public string version{get;set;} public CurseLoader[] modLoaders{get;set;}}
 class CurseLoader {public string id{get;set;} public bool primary{get;set;}}
 class CurseRef {public int projectID{get;set;} public int fileID{get;set;} public bool? required{get;set;}}
 class CurseResult {public CurseFile data{get;set;}}
 class CurseFile {
  public int id{get;set;} public int modId{get;set;} public string fileName{get;set;}
  public string downloadUrl{get;set;} public long fileLength{get;set;}
  public CurseHash[] hashes{get;set;}
 }
 class CurseHash {public int algo{get;set;}public string value{get;set;}}
 static bool ModHost(string url){
  Uri u;
  return Uri.TryCreate(url,UriKind.Absolute,out u)&&u.Scheme=="https"&&u.IsDefaultPort&&u.UserInfo==""&&
   (u.Host=="cdn.modrinth.com"||u.Host=="cdn-raw.modrinth.com"||u.Host.EndsWith(".forgecdn.net",StringComparison.OrdinalIgnoreCase));
 }
 static void DownloadMod(string url,string dest,string hash,long size){
  if(size<1||size>MaxPack||string.IsNullOrEmpty(hash)||!Regex.IsMatch(hash,@"\A(?:[a-fA-F0-9]{40}|[a-fA-F0-9]{128})\z"))
   throw new IOException("Нет контрольной суммы или размера для "+Path.GetFileName(dest));
  Directory.CreateDirectory(Path.GetDirectoryName(dest));
  for(int n=0;n<4&&ModHost(url);n++){
   var req=(HttpWebRequest)WebRequest.Create(url);
   req.AllowAutoRedirect=false;req.Timeout=45000;req.ReadWriteTimeout=60000;req.UserAgent="Communitybanned/Camp/"+Installed.ToString(3);
   using(var resp=(HttpWebResponse)req.GetResponse()){
    if((int)resp.StatusCode>=300&&resp.Headers["Location"]!=null){url=new Uri(req.RequestUri,resp.Headers["Location"]).AbsoluteUri;continue;}
    long total=0;
    using(var input=resp.GetResponseStream())using(var output=new FileStream(dest,FileMode.CreateNew,FileAccess.Write)){
     byte[] b=new byte[81920];int read;
     while((read=input.Read(b,0,b.Length))!=0){if((total+=read)>size)throw new IOException("Неверный размер файла сборки.");output.Write(b,0,read);}
    }
    if(total!=size||FileDigest(dest,hash.Length*4)!=hash.ToLowerInvariant())throw new IOException("Не удалось проверить "+Path.GetFileName(dest));
    return;
   }
  }
  throw new IOException("Источник файла не поддерживается. Установи сборку через приложение автора и выбери «Из папки».");
 }
 static void ExtractOverrides(ZipArchive z,string prefix,string dir,ref long total){
  if(string.IsNullOrWhiteSpace(prefix)||prefix.Contains("..")||prefix.IndexOfAny(new[]{':','\\'})>=0)throw new IOException("Некорректная папка настроек.");
  prefix=prefix.TrimEnd('/')+"/";
  foreach(var entry in z.Entries){
   string path=entry.FullName.Replace('\\','/');
   if(!path.StartsWith(prefix,StringComparison.Ordinal)||path.EndsWith("/"))continue;
   string rel=path.Substring(prefix.Length);
   if(!parts.Contains(rel.Split('/')[0]))continue;
   string file=Path.Combine(dir,SafePart(rel));
   if((total=checked(total+entry.Length))>MaxPack)throw new IOException("Сборка больше 6 ГБ.");
   Directory.CreateDirectory(Path.GetDirectoryName(file));entry.ExtractToFile(file,true);
  }
 }
 static Platform LoadManifest(string source,string stage,Action<string> progress){
  if(Directory.Exists(source))return null;
  var json=new JavaScriptSerializer{MaxJsonLength=8388608};
  using(var zip=ZipFile.OpenRead(source)){
   var mr=zip.GetEntry("modrinth.index.json");var cf=zip.GetEntry("manifest.json");
   if(mr==null&&cf==null)return null;
   if(zip.Entries.Count>100000)throw new IOException("Слишком много файлов.");
   string client=stage+"/client",extra=stage+"/server-overrides";
   long total=0;int done=0;
   Directory.CreateDirectory(client+"/mods");
   ServicePointManager.SecurityProtocol|=SecurityProtocolType.Tls12;
   if(mr!=null){
    var index=json.Deserialize<ModrinthIndex>(EntryText(mr,8388608));
    if(index.game!="minecraft"||index.formatVersion!=1||index.dependencies==null||index.files==null||index.files.Length>10000)throw new IOException("Ошибка формата Modrinth.");
    var dep=index.dependencies;
    string key=new[]{"fabric-loader","forge","neoforge","quilt-loader"}.SingleOrDefault(dep.ContainsKey);
    if(key==null||!dep.ContainsKey("minecraft"))throw new IOException("В .mrpack не найден поддерживаемый загрузчик.");
    var platform=new Platform(dep["minecraft"],key=="fabric-loader"?"Fabric":key=="forge"?"Forge":key=="quilt-loader"?"Quilt":"NeoForge",dep[key]);
    var excluded=new List<string>();
    foreach(var item in index.files){
     progress("Modrinth   •   "+(++done)+" из "+index.files.Length+"   "+Path.GetFileName(item.path));
     if(!parts.Contains(item.path.Replace('\\','/').Split('/')[0]))continue;
     string path=SafePart(item.path);
     bool server=item.env==null||!item.env.ContainsKey("server")||item.env["server"]!="unsupported";
     bool local=item.env==null||!item.env.ContainsKey("client")||item.env["client"]!="unsupported";
     if(!server&&!local)continue;
     if(!server&&path.StartsWith("mods\\"))excluded.Add(Path.GetFileName(path));
     string url=(item.downloads??new string[0]).FirstOrDefault(ModHost);
     if(url==null||item.hashes==null)throw new IOException("Нет доступной ссылки для "+item.path+". Импортируй установленную сборку из папки.");
     if(item.fileSize<=0||(total=checked(total+item.fileSize))>MaxPack)throw new IOException("Некорректный размер сборки или превышено 6 ГБ.");
     DownloadMod(url,Path.Combine(local?client:extra,path),item.hashes.ContainsKey("sha512")?item.hashes["sha512"]:item.hashes["sha1"],item.fileSize);
    }
    ExtractOverrides(zip,"overrides",client,ref total);
    ExtractOverrides(zip,"client-overrides",client,ref total);
    ExtractOverrides(zip,"server-overrides",extra,ref total);
    Directory.CreateDirectory(client+"/config");
    File.WriteAllLines(client+"/config/camp-client-only.txt",excluded);
    return platform;
   }
   var pack=json.Deserialize<CurseIndex>(EntryText(cf,8388608));
   if(pack.manifestType!="minecraftModpack")return null;
   if(pack.minecraft==null||pack.files==null||pack.files.Length>10000||pack.minecraft.modLoaders==null)throw new IOException("Повреждён манифест CurseForge.");
   var loader=pack.minecraft.modLoaders.OrderByDescending(x=>x.primary).FirstOrDefault();
   var match=Regex.Match(loader==null?"":loader.id,@"^(forge|fabric|neoforge)-([0-9.]+)$");
   if(!match.Success)throw new IOException("Загрузчик CurseForge не поддерживается.");
   string kind=match.Groups[1].Value;
   var result=new Platform(pack.minecraft.version,kind=="forge"?"Forge":kind=="fabric"?"Fabric":"NeoForge",match.Groups[2].Value);
   string api=Environment.GetEnvironmentVariable("CAMP_CURSEFORGE_API_KEY");
   foreach(var item in pack.files.Where(x=>x.required!=false)){
    if(string.IsNullOrWhiteSpace(api))throw new IOException("В ZIP CurseForge есть ссылки вместо модов. Установи сборку в CurseForge, затем выбери «Сборки → Из папки» и укажи её каталог. Для прямого импорта можно задать свой ключ CAMP_CURSEFORGE_API_KEY.");
    if(item.projectID<=0||item.fileID<=0)throw new IOException("Некорректный номер файла CurseForge.");
    progress("CurseForge   •   "+(++done)+" из "+pack.files.Length);
    var req=(HttpWebRequest)WebRequest.Create("https://api.curseforge.com/v1/mods/"+item.projectID+"/files/"+item.fileID);
    req.AllowAutoRedirect=false;req.Headers["x-api-key"]=api;req.Timeout=30000;
    CurseFile file;
    using(var resp=req.GetResponse())using(var reader=new StreamReader(resp.GetResponseStream()))file=json.Deserialize<CurseResult>(reader.ReadToEnd()).data;
    if(file==null||file.id!=item.fileID||file.modId!=item.projectID||!ModHost(file.downloadUrl)||file.hashes==null)throw new IOException("Файл CurseForge недоступен. Используй «Из папки» после установки у автора.");
    var hash=file.hashes.FirstOrDefault(x=>x.algo==1);
    if(hash==null||file.fileLength<1||(total=checked(total+file.fileLength))>MaxPack)throw new IOException("Проверь размер и контрольные суммы файлов CurseForge.");
    string folder=file.fileName.EndsWith(".jar",StringComparison.OrdinalIgnoreCase)?"mods":"resourcepacks";
    DownloadMod(file.downloadUrl,Path.Combine(client,SafePart(folder+"/"+file.fileName)),hash.value,file.fileLength);
   }
   ExtractOverrides(zip,pack.overrides??"overrides",client,ref total);
   return result;
  }
 }
 async Task<bool> ImportProfile(string source,string name){
  string stage=Path.GetFullPath(".camp/import-"+Guid.NewGuid().ToString("N"));
  Directory.CreateDirectory(stage);
  try{
   string dir=stage+"/client",note="Версия игры и загрузчик указаны в манифесте сборки.";
   var p=await Task.Run(()=>{
    var manifest=LoadManifest(source,stage,msg=>BeginInvoke((Action)(()=>status.Text=msg)));
    if(manifest!=null)return manifest;
    ImportContent(source,dir);
    return GuessPlatform(dir,out note);
   });
   Enabled=true;
   var selected=ChooseRuntime(p,note);
   if(selected==null)return false;
   Enabled=false;
   if(p!=null&&p.Spec!=selected.Spec&&File.Exists(dir+"/"+ServerPlan))File.Delete(dir+"/"+ServerPlan);
   selected.Save(dir);
   Platform.Read(dir);
   if(selected.Forge)ApplyRussian(dir);
   File.WriteAllText(stage+"/custom","1");
   Directory.Move(stage,Path.GetFullPath("Packs/"+name));
   return true;
  }finally{if(Directory.Exists(stage))Directory.Delete(stage,true);}
 }
}
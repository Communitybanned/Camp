using System;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Collections.Generic;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using System.Text;
using System.Security.Cryptography;

partial class Camp {
 class Artifact {public string url {get;set;} public string sha1 {get;set;} public string path {get;set;}}
 class Downloads {public Artifact artifact {get;set;}}
 class Library {public string sha1 {get;set;} public string name {get;set;} public Downloads downloads {get;set;}}
 class Arguments {public string[] jvm {get;set;} public string[] game {get;set;}}
 class BaseVersion {public Artifact assetIndex {get;set;} public Library[] libraries {get;set;} public string assets {get;set;}}
 class ForgeVersion:BaseVersion {public Arguments arguments {get;set;} public string mainClass {get;set;}}
 static string Existing(string path){
  if(!File.Exists(path))throw new IOException("Не найден файл. Проверь установку игры, загрузчика и Java.\n"+path);
  return path;
 }
 static string OfflineId(string nick){
  using(var md=MD5.Create()){
   var b=md.ComputeHash(Encoding.UTF8.GetBytes("OfflinePlayer:"+nick));
   b[6]=(byte)((b[6]&15)|48);b[8]=(byte)((b[8]&63)|128);
   return BitConverter.ToString(b).Replace("-","").ToLowerInvariant();
  }
 }
 static Process RunClient(string dir,string host,int memory,string world=null){
  var nickFile=Path.Combine(dir,"camp-character.txt");
  string nick=File.Exists(nickFile)?File.ReadLines(nickFile).FirstOrDefault():"Player";
  ValidateNick(nick??"");
  var platform=Platform.Read(dir);
  string runtime=RuntimeDir(platform),vanilla=platform.Forge?mc:runtime;
  string java=LaunchJava(dir,platform);
  var json=new JavaScriptSerializer();
  var v=json.Deserialize<BaseVersion>(File.ReadAllText(Existing(Path.Combine(vanilla,VanillaPath(platform,".json")))));
  bool runecraft=IsRunecraft(dir);
  string selectedForge=platform.Id;


  var f=json.Deserialize<ForgeVersion>(File.ReadAllText(Existing(Path.Combine(runtime,"versions",selectedForge,selectedForge+".json"))));
  var lib=Path.Combine(runtime,"libraries");
  var assets=Path.Combine(mc,"assets");
  Existing(Path.Combine(assets,"indexes",v.assets+".json"));
  var cp=new List<string>();
  var seen=new HashSet<string>();
  foreach(var l in f.libraries.Concat(v.libraries)){
   var fields=l.name.Split(':');
   if(l.name.StartsWith("ca.weblite:")||(l.name.Contains(":natives-")&&!l.name.EndsWith(":natives-windows")))continue;
   if(!seen.Add(fields[0]+":"+fields[1]+":"+string.Join(":",fields.Skip(3))))continue;
   cp.Add(Existing(Path.Combine(lib,l.downloads.artifact.path.Replace('/','\\'))));
  }
  cp.Add(Existing(Path.Combine(vanilla,VanillaPath(platform,".jar"))));
  var args=new List<string>{"-Xms1G","-Xmx"+memory+"G","-Djava.library.path="+Path.Combine(vanilla,"versions",platform.Game,"natives")};
  if(platform.Forge&&!runecraft){PrepareSkin(dir,nick);Localize(dir);}
  if(platform.Forge&&Directory.GetFiles(Path.Combine(dir,"mods"),"Essential_*.jar").Length>0){
   string language=Path.GetFullPath(".camp/language-050.jar");
   WriteResource("CampLanguage.jar",language);
   args.Add("-javaagent:"+language);
  }
  args.AddRange(f.arguments.jvm.Select(a=>a.Replace("${library_directory}",lib.Replace('\\','/')).Replace("${classpath_separator}",";").Replace("${version_name}",platform.Game)));
  args.AddRange(new[]{"-cp",string.Join(";",cp),f.mainClass,"--username",nick,"--version",selectedForge,"--gameDir",dir,"--assetsDir",assets,"--assetIndex",v.assets,"--uuid",OfflineId(nick),"--accessToken","0","--userType","legacy","--versionType","release"});
  args.AddRange(f.arguments.game);GameDisplay(dir,args);
  if(world!=null){
   if(!SoloSaves(dir+"/saves").Contains(world))throw new IOException("Мир не найден.");
   args.AddRange(new[]{"--quickPlaySingleplayer",world});
  }
  if(host!=null)args.AddRange(new[]{"--quickPlayMultiplayer",host+":25565"});
  var start=new ProcessStartInfo(java,string.Join(" ",args.Select(a=>"\""+a+"\""))){WorkingDirectory=dir,UseShellExecute=false};
  start.EnvironmentVariables.Remove("CAMP_CURSEFORGE_API_KEY");
  return Process.Start(start);
 }
 Process game;
 void LaunchGame(){LaunchGameAt(null);}
 async void LaunchGameAt(string host,string world=null,bool safe=false){
  Action restore=null;
  try{
  if(game!=null&&!game.HasExited){status.Text="Minecraft уже запущен.";return;}
  var dir=Client;
  if(Platform.Read(dir).External){await ExportPrism(dir);return;}
  if(world!=null&&SoloSaves(dir+"/saves").Contains(world)){
   string saved=WorldVersion(dir+"/saves/"+world+"/level.dat");
   if(saved!=""&&saved!=Platform.Read(dir).Game&&CampMessage.Show(this,"Версия мира "+saved+", сборки "+Platform.Read(dir).Game+". Есть риск потери данных. Сделай копию перед запуском. Продолжить?","Версия мира",MessageBoxButtons.YesNo)!=DialogResult.Yes)return;
  }
  Enabled=false;
  status.Text="Диагностика модов…";
  if(!await Preflight(dir,false))return;
  status.Text="Проверка компонентов игры…";
  await System.Threading.Tasks.Task.Run(()=>PrepareGame(dir,msg=>BeginInvoke((Action)(()=>status.Text=msg))));
  status.Text="Проверка модов перед запуском…";
  if(Platform.Read(dir).Forge&&!IsRunecraft(dir))await System.Threading.Tasks.Task.Run(()=>PatchRift(dir));
  if(safe)restore=SafeGraphics(dir);
  var started=game=RunClient(dir,host,GameRam(dir),world);
  TrackPlay(packs.Text,started,world);if(host==null)TrayMode();
  status.Text="Minecraft запускается • "+packs.Text+" • "+ProfileLabel(dir);
  var timer=new Timer{Interval=1500};
  timer.Tick+=delegate{
   if(started.HasExited){
    if(tray!=null&&tray.Visible)RestoreWindow();
    if(restore!=null)try{restore();}catch(Exception err){CampMessage.Show(this,err.Message,"Шейдеры");}
    status.Text=started.ExitCode==0?"Игра закрыта.":"Ошибка запуска. Проверь logs/latest.log в папке игры.";
    timer.Stop();timer.Dispose();LastSave();if(started.ExitCode!=0)Diagnose(dir,"");
   }else if(started.MainWindowHandle!=IntPtr.Zero&&status.Text.StartsWith("Minecraft запускается"))status.Text="Minecraft запущен.";
  };
  timer.Start();
  }catch(Exception ex){if(restore!=null&&(game==null||game.HasExited))restore();status.Text="Не удалось запустить игру.";CampMessage.Show(this,ex.GetBaseException().Message,"Camp");}finally{Enabled=true;}
 }
}

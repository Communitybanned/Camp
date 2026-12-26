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
 class Library {public string name {get;set;} public Downloads downloads {get;set;}}
 class Arguments {public string[] jvm {get;set;} public string[] game {get;set;}}
 class BaseVersion {public Library[] libraries {get;set;} public string assets {get;set;}}
 class ForgeVersion:BaseVersion {public Arguments arguments {get;set;} public string mainClass {get;set;}}
 const string forgeId="1.20.1-forge-47.4.10";
 static string Existing(string path){
  if(!File.Exists(path))throw new IOException("Не найден файл. Проверь установку Minecraft 1.20.1, Forge 47.4.10 и Java 17.\n"+path);
  return path;
 }
 static string OfflineId(string nick){
  using(var md=MD5.Create()){
   var b=md.ComputeHash(Encoding.UTF8.GetBytes("OfflinePlayer:"+nick));
   b[6]=(byte)((b[6]&15)|48);b[8]=(byte)((b[8]&63)|128);
   return BitConverter.ToString(b).Replace("-","").ToLowerInvariant();
  }
 }
 static Process RunClient(string dir,string host,int memory){
  var nickFile=Path.Combine(dir,"camp-character.txt");
  string nick=File.Exists(nickFile)?File.ReadLines(nickFile).FirstOrDefault():"Player";
  ValidateNick(nick??"");
  string java=Existing(Path.Combine(mc,@"runtime\java-runtime-gamma\windows\java-runtime-gamma\bin\javaw.exe"));
  var json=new JavaScriptSerializer();
  var v=json.Deserialize<BaseVersion>(File.ReadAllText(Existing(Path.Combine(mc,@"versions\1.20.1\1.20.1.json"))));
  var f=json.Deserialize<ForgeVersion>(File.ReadAllText(Existing(Path.Combine(mc,"versions",forgeId,forgeId+".json"))));
  var lib=Path.Combine(mc,"libraries");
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
  cp.Add(Existing(Path.Combine(mc,@"versions\1.20.1\1.20.1.jar")));
  var args=new List<string>{"-Xms1G","-Xmx"+memory+"G","-Djava.library.path="+Path.Combine(mc,"versions","1.20.1","natives")};
  PrepareSkin(dir,nick);
  Localize(dir);
  if(Directory.GetFiles(Path.Combine(dir,"mods"),"Essential_*.jar").Length>0){
   string language=Path.GetFullPath(".camp/language-050.jar");
   WriteResource("CampLanguage.jar",language);
   args.Add("-javaagent:"+language);
  }
  args.AddRange(f.arguments.jvm.Select(a=>a.Replace("${library_directory}",lib.Replace('\\','/')).Replace("${classpath_separator}",";").Replace("${version_name}","1.20.1")));
  args.AddRange(new[]{"-cp",string.Join(";",cp),f.mainClass,"--username",nick,"--version",forgeId,"--gameDir",dir,"--assetsDir",assets,"--assetIndex",v.assets,"--uuid",OfflineId(nick),"--accessToken","0","--userType","legacy","--versionType","release"});
  args.AddRange(f.arguments.game);
  if(host!=null)args.AddRange(new[]{"--quickPlayMultiplayer",host+":25565"});
  var start=new ProcessStartInfo(java,string.Join(" ",args.Select(a=>"\""+a+"\""))){WorkingDirectory=dir,UseShellExecute=false};
  return Process.Start(start);
 }
 Process game;
 void LaunchGame(){LaunchGameAt(null);}
 async void LaunchGameAt(string host){
  try{
  if(game!=null&&!game.HasExited){status.Text="Minecraft уже запущен.";return;}
  var dir=Client;
  string java=Existing(Path.Combine(mc,@"runtime\java-runtime-gamma\windows\java-runtime-gamma\bin\java.exe"));
  if(NeedsRepair()){
   if(MessageBox.Show(this,"Camp может добавить недостающие файлы Minecraft 1.20.1 и при необходимости запустить установщик Forge 47.4.10. Сборка и миры сохранятся. Продолжить?","Восстановление игры",MessageBoxButtons.YesNo)!=DialogResult.Yes)return;
   Enabled=false;
   await System.Threading.Tasks.Task.Run(()=>RepairGame(java,msg=>BeginInvoke((Action)(()=>status.Text=msg))));
  }
  Enabled=false;
  status.Text="Проверка модов перед запуском…";
  await System.Threading.Tasks.Task.Run(()=>PatchRift(dir));
  var started=game=RunClient(dir,host,GameRam(dir));
  status.Text="Minecraft запускается • "+packs.Text+" • Forge 47.4.10";
  var timer=new Timer{Interval=1500};
  timer.Tick+=delegate{
   if(started.HasExited){
    status.Text=started.ExitCode==0?"Игра закрыта.":"Ошибка запуска. Проверь logs/latest.log в папке игры.";
    timer.Stop();timer.Dispose();if(started.ExitCode!=0)Diagnose(dir,"");
   }else if(started.MainWindowHandle!=IntPtr.Zero&&status.Text.StartsWith("Minecraft запускается"))status.Text="Minecraft запущен.";
  };
  timer.Start();
  }catch(Exception ex){status.Text="Не удалось запустить игру.";MessageBox.Show(this,ex.GetBaseException().Message,"Camp");}finally{Enabled=true;}
 }
}

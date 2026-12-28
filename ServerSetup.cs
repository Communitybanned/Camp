using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text.RegularExpressions;

partial class Camp {
 const string FlightSetting="allow-flight=true";
 static string[] WithFlight(string[] lines){
  return lines.Where(line=>!Regex.IsMatch(line,@"^\s*allow-flight(?:[\s:=]|$)")).Concat(new[]{FlightSetting}).ToArray();
 }
 const string ServerPlan="config/camp-server-mods.txt";
 static string ServerArgs(string version){return "libraries/net/minecraftforge/forge/1.20.1-"+version+"/win_args.txt";}
 static string JarDigest(string path){
  CheckPlain(path);
  return BitConverter.ToString(HashPack(path)).Replace("-","");
 }
 static void ShareServerPlan(string name,string snapshotDir){
  string root=ServerRoot(name),plan=Path.Combine(snapshotDir,ServerPlan);
  if(!CanHost(name))return;
  if(File.Exists(plan))File.Delete(plan);
  if(!Directory.Exists(root+"/mods"))return;
  var version=RequiredForge(snapshotDir);
  if(!File.Exists(Path.Combine(root,ServerArgs(version))))return;
  var hashes=new List<string>();
  foreach(string jar in Directory.GetFiles(root+"/mods","*.jar").OrderBy(x=>x)){
   string peer=Path.Combine(snapshotDir,"mods",Path.GetFileName(jar));
   if(!File.Exists(peer))return;
   var digest=JarDigest(jar);
   if(!Matches(peer,digest))return;
   hashes.Add(digest);
  }
  if(hashes.Count==0)return;
  Directory.CreateDirectory(snapshotDir+"/config");
  File.WriteAllLines(plan,hashes);
 }
 static bool HasPlan(string client){
  return File.Exists(client+"/"+ServerPlan);
 }
 static void FromSharedClient(string client,string stage,Action<string> progress){
  var mods=Directory.GetFiles(client+"/mods","*.jar");
  string plan=client+"/"+ServerPlan;
  Directory.CreateDirectory(stage+"/mods");
  if(mods.Length==0&&!File.Exists(plan))return;
  if(!File.Exists(plan)||new FileInfo(plan).Length>1024*1024)throw new IOException("Нет списка серверных модов. Обнови сборку по коду или выбери серверный комплект.");
  CheckPlain(plan);
  var lines=File.ReadAllLines(plan);
  var wanted=new HashSet<string>(lines,StringComparer.Ordinal);
  if(lines.Length==0||wanted.Count!=lines.Length||lines.Any(x=>!Regex.IsMatch(x,@"\A[0-9A-F]{64}\z")))throw new IOException("Список серверных модов повреждён. Обнови сборку.");
  int i=0;
  CheckPlain(client+"/mods");
  foreach(string jar in mods){
   if(i++%20==0)progress("Проверка модов: "+i+" из "+mods.Length);
   if(wanted.Remove(JarDigest(jar)))File.Copy(jar,Path.Combine(stage,"mods",Path.GetFileName(jar)));
  }
  if(wanted.Count!=0)throw new IOException("Часть модов отсутствует или изменилась. Обнови сборку у владельца.");
  progress("Копирование настроек сборки…");
  foreach(string sub in new[]{"config","defaultconfigs","kubejs","scripts","patchouli_books"})
   if(Directory.Exists(client+"/"+sub))CopyTree(client+"/"+sub,stage+"/"+sub);
  File.Delete(stage+"/"+ServerPlan);
 }
 static void PrepareServer(string name,string source,Action<string> progress){
  string profile=Path.GetFullPath("Packs/"+name),client=profile+"/client";
  string target=profile+"/server";
  if(!Directory.Exists(client+"/mods")||Directory.Exists(target)||CanHost(name))throw new IOException("Сервер уже существует или сборка недоступна. Существующие миры не изменены.");
  var version=RequiredForge(client);
  string stage=Path.GetFullPath(".camp/setup-"+Guid.NewGuid().ToString("N"));
  Directory.CreateDirectory(stage);
  try{
   if(source==null)FromSharedClient(client,stage,progress);
   else{
    progress("Импорт серверного комплекта…");
    ImportContent(source,stage);
    if((File.Exists(stage+"/"+requirements)||IsRunecraft(stage))&&RequiredForge(stage)!=version)
     throw new IOException("Серверный комплект не соответствует Forge "+version+" выбранной сборки.");
   }
   string java=Path.Combine(EnsureJava(progress),"java.exe");
   progress("Загрузка установщика Forge "+version+"…");
   var installer=ForgeInstaller(version);
   progress("Установка сервера Forge "+version+". Это может занять несколько минут…");
   var start=new ProcessStartInfo(java,"-jar \""+installer+"\" --installServer"){
    WorkingDirectory=stage,UseShellExecute=false,CreateNoWindow=true
   };
   using(var process=Process.Start(start)){
    process.WaitForExit();
    if(process.ExitCode!=0||!File.Exists(Path.Combine(stage,ServerArgs(version)))){
     string log=Directory.GetFiles(stage,"*.log").FirstOrDefault();
     if(log!=null)File.Copy(log,".camp/server-setup.log",true);
     throw new IOException("Forge не установился. Проверь интернет и повтори установку."+(log==null?"":" Журнал: .camp/server-setup.log"));
    }
   }
   File.WriteAllText(stage+"/start-server.cmd","@echo off\r\necho Start this server from Camp.\r\n");
   File.WriteAllText(stage+"/server.properties","level-name=world\r\nserver-ip=127.0.0.1\r\nserver-port=25565\r\nwhite-list=true\r\nenforce-whitelist=true\r\n"+FlightSetting+"\r\n");
   File.WriteAllText(stage+"/whitelist.json","[]");
   File.WriteAllText(stage+"/eula.txt","eula=false\r\n");
   Directory.Move(stage,target);
  }finally{if(Directory.Exists(stage))Directory.Delete(stage,true);}
 }
}

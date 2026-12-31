using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Windows.Forms;
using System.Text.RegularExpressions;

partial class Camp {
 sealed class Platform {
  public readonly string Game,Loader,Version;
  public bool Fabric {get{return Loader=="Fabric";}}
  public bool Neo {get{return Loader=="NeoForge";}}
  public bool Forge {get{return Loader=="Forge";}}
  public bool External {get{return Loader=="Quilt"||Game!="1.20.1"&&Game!="1.21.1";}}
  public string Java {get{return Game=="1.12.2"||Game=="1.16.5"?"8":Game=="1.21.1"?"21":"17";}}
  public string Label {get{return Game+"  /  "+Loader+" "+Version;}}
  public string Spec {get{return "minecraft="+Game+" "+Loader.ToLowerInvariant()+"="+Version+" java="+Java;}}
  public string Id {get{return Fabric?"fabric-loader-"+Version+"-"+Game:Neo?"neoforge-"+Version:Game+"-forge-"+Version;}}
  public string Args {get{return Fabric?"fabric-server-launch.jar":Neo?"libraries/net/neoforged/neoforge/"+Version+"/win_args.txt":ServerArgs(Version);}}
  public Platform(string game,string loader,string version){
   Game=game;Loader=loader;Version=version;
   if(External){
    int i=Array.IndexOf(new[]{"1.12.2","1.16.5","1.18.2","1.19.2","1.20.1","1.21.1"},game);
    if(i>=0&&i<4&&Forge&&version.StartsWith(new[]{"14.23.","36.","40.","43."}[i])&&Regex.IsMatch(version,@"^\d+(\.\d+){2,3}\z"))return;
    if((Fabric&&i>=1||loader=="Quilt"&&i>=2)&&Regex.IsMatch(version,@"^0\.\d{1,2}\.\d{1,3}\z"))return;
    throw new IOException("Недоступный профиль Prism: "+Label);
   }
   if(!((game=="1.20.1"||game=="1.21.1")&&Fabric&&Regex.IsMatch(version,@"\A0\.\d{1,2}\.\d{1,3}\z")||
    game=="1.20.1"&&Forge&&Regex.IsMatch(version,@"\A47\.\d{1,2}\.\d{1,3}\z")||
    game=="1.21.1"&&Neo&&Regex.IsMatch(version,@"\A21\.1\.\d{1,4}\z")))
     throw new IOException("Camp не поддерживает "+Label+". Выбери Minecraft 1.20.1 с Forge или Fabric либо 1.21.1 с Fabric или NeoForge.");
  }
  public void Save(string dir){
   Directory.CreateDirectory(dir+"/config");
   File.WriteAllText(Path.Combine(dir,requirements),Spec);
  }
  public static Platform Read(string dir){
   string file=Path.Combine(dir,requirements);
   if(!File.Exists(file))return new Platform("1.20.1","Forge",IsRunecraft(dir)?"47.4.29":"47.4.10");
   CheckPlain(file);
   if(new FileInfo(file).Length>256)throw new IOException("Повреждены требования сборки.");
   string value=File.ReadAllText(file).Trim();
   var m=Regex.Match(value,@"\Aminecraft=(\d+\.\d+\.\d+) (forge|fabric|neoforge|quilt)=(\d+\.\d+\.\d+(?:\.\d+)?) java=(8|17|21)\z");
   if(m.Success){
    var p=new Platform(m.Groups[1].Value,m.Groups[2].Value=="forge"?"Forge":m.Groups[2].Value=="fabric"?"Fabric":m.Groups[2].Value=="quilt"?"Quilt":"NeoForge",m.Groups[3].Value);
    if(p.Spec==value&&(!IsRunecraft(dir)||p.Forge&&p.Version=="47.4.29"))return p;
   }
   throw new IOException("Несовместимые требования сборки. Проверь config/camp-runtime.txt.");
  }
 }
 static Platform[] Runtimes(){
  return new[]{new Platform("1.20.1","Forge","47.4.10"),new Platform("1.20.1","Forge","47.4.29"),
   new Platform("1.20.1","Fabric","0.20.1"),new Platform("1.21.1","Fabric","0.20.1"),new Platform("1.21.1","NeoForge","21.1.269"),
   new Platform("1.12.2","Forge","14.23.5.2860"),new Platform("1.16.5","Forge","36.2.42"),new Platform("1.18.2","Forge","40.2.21"),new Platform("1.19.2","Forge","43.4.0"),
   new Platform("1.16.5","Fabric","0.16.14"),new Platform("1.18.2","Fabric","0.16.14"),new Platform("1.19.2","Fabric","0.16.14"),
   new Platform("1.20.1","Quilt","0.26.4"),new Platform("1.21.1","Quilt","0.26.4")};
 }
 static string ProfileLabel(string dir){
  try{return Platform.Read(dir).Label;}catch(IOException){return "Проверь версию сборки";}
 }
 Platform ChooseRuntime(Platform detected,string note){
  var options=Runtimes().ToList();
  if(detected!=null&&!options.Any(x=>x.Spec==detected.Spec))options.Insert(0,detected);
  using(var f=new Form{Text="Версия игры и загрузчик",ClientSize=new Size(568,322),Font=Font,BackColor=ink}){
   Txt(f,detected==null?"Выбери версию для этой сборки":"Проверь параметры сборки",24,15,520,45,16,bright,true);
   Txt(f,note,25,61,516,61,10,muted);
   var select=Put(f,new CampSelect{AccessibleName="Профиль Minecraft",DropDownStyle=ComboBoxStyle.DropDownList,FlatStyle=FlatStyle.Flat,BackColor=tile,ForeColor=Color.White},25,137,518,35);
   foreach(var p in options)select.Items.Add(p.Label+"    •    Java "+p.Java+(p.External?" • Prism":""));
   select.SelectedIndex=detected==null?0:options.FindIndex(x=>x.Spec==detected.Spec);
   Txt(f,"Для профилей Prism доступен экспорт ZIP. Запуск игры — в Prism Launcher. Локальный сервер Camp для них недоступен.",25,180,520,60,10,muted);
   Tap(f,"Отмена",25,254,182,45,()=>f.Close());
   Tap(f,"Продолжить",220,254,323,45,()=>f.DialogResult=DialogResult.OK,true);
   return Popup(f)==DialogResult.OK?options[select.SelectedIndex]:null;
  }
 }
 void NewProfile(){
  var p=ChooseRuntime(null,"Установи моды для выбранной версии Minecraft и загрузчика через вкладку «Моды».");
  if(p==null)return;
  string name=NameDialog("Название сборки","");
  if(name==null)return;
  CheckPackName(name);
  string dir="Packs/"+name;
  Directory.CreateDirectory(dir+"/client/mods");
  File.WriteAllText(dir+"/custom","1");p.Save(dir+"/client");
  packs.Items.Add(name);packs.SelectedItem=name;side.Checked=false;Navigate(2);
  status.Text="Добавь моды или перейди в «Сервер» для создания мира.";
 }
}
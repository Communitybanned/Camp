using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Drawing;
using System.Windows.Forms;
using System.Threading.Tasks;
using System.Text.RegularExpressions;
using System.Net;
using System.Net.Sockets;

partial class Camp {
 static void CheckPackName(string n){
  if(!Regex.IsMatch(n,@"\A[\p{L}\d_-][\p{L}\d _-]{0,39}\z")||
    Regex.IsMatch(n,@"^(CON|PRN|AUX|NUL|COM\d|LPT\d|Survival|CampFriends|RIFTBORN RU)$",RegexOptions.IgnoreCase)
    ||Directory.Exists("Packs/"+n)||File.Exists("Packs/"+n))throw new IOException("Выбери свободное имя до 40 знаков. Подойдут буквы, цифры, пробелы, дефис и подчёркивание.");
 }
 string NameDialog(string title,string suggestion){
  using(var f=new Form{Text=title,ClientSize=new Size(465,144),StartPosition=FormStartPosition.CenterParent,FormBorderStyle=FormBorderStyle.FixedDialog,BackColor=ink,ForeColor=Color.White,Font=Font,MaximizeBox=false}){
   var field=Put(f,new TextBox{Text=suggestion,BackColor=tile,ForeColor=Color.White,MaxLength=40},22,26,420,32);
   f.AcceptButton=Tap(f,"Готово",252,78,190,43,()=>f.DialogResult=DialogResult.OK,true);
   Tap(f,"Отмена",22,78,158,43,()=>f.DialogResult=DialogResult.Cancel);
   return f.ShowDialog(this)==DialogResult.OK?field.Text.Trim():null;
  }
 }
 static bool HasMods(string dir){
  return Directory.Exists(dir+"/mods")&&Directory.EnumerateFiles(dir+"/mods","*.jar").Any();
 }
 static void ImportContent(string src,string dest){
  if(Directory.Exists(src)){
   CheckPlain(src);
   if(!HasMods(src)&&Directory.EnumerateFiles(src,"*.jar").Any()){
    Directory.CreateDirectory(dest+"/mods");
    foreach(var file in Directory.EnumerateFiles(src,"*.jar")){CheckPlain(file);File.Copy(file,Path.Combine(dest,"mods",Path.GetFileName(file)));}
    return;
   }
   if(!HasMods(src)){
    var roots=Directory.GetDirectories(src).Where(HasMods).ToArray();
    if(roots.Length!=1)throw new IOException("Выбери папку сборки с JAR в каталоге mods.");
    src=roots[0];CheckPlain(src);
   }
   CopyPack(src,dest);
  }else{
   using(var zip=ZipFile.OpenRead(src)){
    if(zip.Entries.Count>100000)throw new IOException("В архиве слишком много файлов.");
    var roots=zip.Entries.Select(e=>e.FullName.Replace('\\','/'))
     .Where(p=>Regex.IsMatch(p,@"(^|/)mods/[^/]+\.jar$",RegexOptions.IgnoreCase))
     .Select(p=>p.Substring(0,p.LastIndexOf('/',p.LastIndexOf('/')-1)+1)).Distinct().ToArray();
    bool plain=roots.Length==0;
    if(plain)roots=zip.Entries.Select(e=>e.FullName.Replace('\\','/')).Where(p=>p.EndsWith(".jar",StringComparison.OrdinalIgnoreCase)).Select(p=>p.Substring(0,p.LastIndexOf('/')+1)).Distinct().ToArray();
    if(roots.Length!=1)throw new IOException("В ZIP нужна одна готовая сборка с папкой mods и файлами JAR. Для нескольких сборок распакуй ZIP и выбери одну папку.");
    long total=0;
    foreach(var e in zip.Entries){
     string path=e.FullName.Replace('\\','/');
     if(!path.StartsWith(roots[0],StringComparison.Ordinal)||path.EndsWith("/"))continue;
     path=path.Substring(roots[0].Length);
     if(plain){
      if(path.Contains("/")||!path.EndsWith(".jar",StringComparison.OrdinalIgnoreCase))continue;
      path="mods/"+path;
     }
     if(!parts.Contains(path.Split('/')[0]))continue;
     string target=Path.Combine(dest,SafePart(path));
     if((total=checked(total+e.Length))>MaxPack)throw new IOException("Сборка больше 6 ГБ.");
     Directory.CreateDirectory(Path.GetDirectoryName(target));e.ExtractToFile(target);
    }
   }
  }
  if(!HasMods(dest))throw new IOException("Папка mods пуста.");
 }
 static void InstallBundle(string source,string name,bool host){
  string stage=Path.GetFullPath(".camp/import-"+Guid.NewGuid().ToString("N"));
  string target="Packs/"+name+(host?"/server":"");
  try{
   if(host){
    var baseDir=Path.GetFullPath("Server/Riftborn");
    Existing(baseDir+"/libraries/net/minecraftforge/forge/1.20.1-47.4.10/win_args.txt");
    ImportContent(source,stage);
    CopyTree(baseDir+"/libraries",stage+"/libraries");
    File.WriteAllText(stage+"/start-server.cmd","@echo off\r\necho Start this server from Camp.\r\n");
    File.WriteAllText(stage+"/server.properties","level-name=world\r\nserver-ip=127.0.0.1\r\nserver-port=25565\r\nwhite-list=true\r\nenforce-whitelist=true\r\n");
    File.WriteAllText(stage+"/eula.txt","eula=false\r\n");
    if(File.Exists(baseDir+"/whitelist.json"))File.Copy(baseDir+"/whitelist.json",stage+"/whitelist.json");
   }else{
    ImportContent(source,stage+"/client");
    ApplyRussian(stage+"/client");
    File.WriteAllText(stage+"/custom","1");
   }
   Directory.CreateDirectory("Packs");
   Directory.Move(stage,target);
  }finally{if(Directory.Exists(stage))Directory.Delete(stage,true);}
 }
 async void ImportPack(bool zip,bool host){
  try{
   if(host&&(managed!=null||backingUp||!CustomPack||Directory.Exists("Packs/"+packs.Text+"/server")))throw new IOException("Выбери новую сборку без сервера и останови запущенный сервер.");
   string source;
   if(zip){
    using(var d=new OpenFileDialog{Title=host?"Серверная сборка Forge 1.20.1":"Готовая сборка Forge 1.20.1",Filter="ZIP|*.zip"}){
     if(d.ShowDialog(this)!=DialogResult.OK)return;source=d.FileName;
    }
   }else{
    using(var d=new FolderBrowserDialog{Description="Выбери папку с каталогом mods (Forge 1.20.1)"}){
     if(d.ShowDialog(this)!=DialogResult.OK)return;source=d.SelectedPath;
    }
   }
   string name=host?packs.Text:NameDialog("Название сборки Forge 1.20.1",Path.GetFileNameWithoutExtension(source));
   if(name==null)return;
   if(!host)CheckPackName(name);
   if(host&&MessageBox.Show(this,"Нужен серверный комплект для Forge 47.4.10 с папкой mods. Camp создаст отдельный мир и скопирует белый список RIFTBORN. Консольные скрипты, миры и настройки входа из архива не импортируются. Продолжить?","Отдельный сервер",MessageBoxButtons.YesNo)!=DialogResult.Yes)return;
   Enabled=false;status.Text="Импорт файлов сборки…";
   await Task.Run(()=>InstallBundle(source,name,host));
   if(!host){packs.Items.Add(name);packs.SelectedItem=name;}
   Navigate(host?3:0);
   status.Text=host?"Сервер создан. Перед запуском проверь белый список.":"Сборка добавлена. Для передачи открой «Друзья».";
  }catch(Exception e){MessageBox.Show(this,e.GetBaseException().Message,"Импорт");status.Text="Импорт не завершён.";}
  finally{Enabled=true;}
 }
 bool CustomPack {get{return File.Exists("Packs/"+packs.Text+"/custom")||File.Exists("Packs/"+packs.Text+"/origin");}}
 string Origin {get{return packs.Text=="CampFriends"?".camp/friend":"Packs/"+packs.Text+"/origin";}}
 bool Guest {get{return packs.Text=="CampFriends"||CustomPack&&!File.Exists(server+"/start-server.cmd");}}
 string FriendAddress(){
  string path="Packs/"+packs.Text+"/address";
  string address=File.Exists(path)?File.ReadAllText(path):File.Exists(Origin)?File.ReadAllText(Origin).Split('#')[0]:"";
  IPAddress ip;
  return IPAddress.TryParse(address,out ip)&&ip.AddressFamily==AddressFamily.InterNetwork&&ip.GetAddressBytes()[0]==26?ip.ToString():null;
 }
 static string ParseFriendIp(string input){
  string value=input.Trim();
  if(value.EndsWith(":25565",StringComparison.Ordinal))value=value.Substring(0,value.Length-6);
  IPAddress parsed;
  if(IPAddress.TryParse(value,out parsed)&&parsed.AddressFamily==AddressFamily.InterNetwork&&parsed.GetAddressBytes()[0]==26&&parsed.ToString()==value)return value;
  throw new IOException("Введи адрес Radmin вида 26.x.x.x или 26.x.x.x:25565.");
 }
 void AddressDialog(){
  string ip=NameDialog("Адрес Radmin VPN (можно с портом :25565)",FriendAddress()??"");
  if(ip==null)return;
  string path="Packs/"+packs.Text+"/address";
  if(ip.Trim()=="")File.Delete(path);else File.WriteAllText(path,ParseFriendIp(ip));
  RefreshControls();Probe();status.Text="Адрес сервера сохранён для "+packs.Text;
 }
 Button setupZip,setupFolder,setAddress,refreshOrigin;
 ComboBox sharedPack;
 void ChooseShare(){
  if(listener!=null)return;
  string selected=sharedPack.Text;
  sharedPack.Items.Clear();
  foreach(string name in packs.Items)sharedPack.Items.Add(name);
  sharedPack.SelectedItem=sharedPack.Items.Contains(selected)?selected:packs.Text;
 }
 void FriendPage(Panel page){
  Txt(page,"Получить сборку",0,58,620,43,15,Color.White,true);
  Txt(page,"Вставь код владельца. Новый профиль сохранит остальные сборки.",0,102,765,34,11,muted);
  code.UseSystemPasswordChar=true;code.BackColor=tile;code.ForeColor=Color.White;
  Put(page,code,0,151,358,31);
  Tap(page,"Вставить код",370,143,148,44,()=>code.Text=Clipboard.GetText());
  Tap(page,"Скачать сборку",530,143,242,44,()=>DownloadTo(true),true);
  refreshOrigin=Tap(page,"Обновить профиль",0,196,357,43,()=>DownloadTo(false));
  Tap(page,"Обновить CampFriends",370,196,402,43,()=>DownloadTo(false,true));
  Put(page,transfer,0,250,772,12);transfer.Visible=false;
  Txt(page,"Поделиться сборкой",0,299,290,39,15,Color.White,true);
  sharedPack=Put(page,new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList,BackColor=tile,ForeColor=Color.White,FlatStyle=FlatStyle.Flat},303,305,469,33);
  Txt(page,"Публикуй только разрешённые для группы файлы. Проверь config и скрипты. Подключитесь к одной сети Radmin VPN.",0,338,756,58,11,muted);
  Tap(page,"Опубликовать",0,407,195,46,Publish,true);
  copyInvite=Tap(page,"Скопировать код",208,407,201,46,CopyInvite);
  copyInvite.Enabled=false;
  Tap(page,"Остановить",423,407,155,46,StopShare);
 }
}

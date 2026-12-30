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
  if(string.IsNullOrWhiteSpace(n)||n.Length>40||n.Trim()!=n||n.EndsWith(".")||n.IndexOfAny(Path.GetInvalidFileNameChars())>=0||
    Regex.IsMatch(n,@"[\u202A-\u202E\u2066-\u2069]")||Regex.IsMatch(n,@"\A(CON|PRN|AUX|NUL|CONIN\$|CONOUT\$|COM[0-9¹²³]|LPT[0-9¹²³]) *(?:\.|\z)",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant))
   throw new IOException("До 40 знаков. Можно по-русски, с пробелами и символами. Нельзя использовать служебные имена Windows, точку в конце и знаки \\ / : * ? \" < > |");
  if(Regex.IsMatch(n,@"\A(Survival|CampFriends|RIFTBORN RU)\z",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant)||Directory.Exists("Packs/"+n)||File.Exists("Packs/"+n))
   throw new IOException("Название уже занято или зарезервировано. Выбери другое.");
 }
 static string CustomCover(string name){return Path.Combine("Packs",name,"camp-cover.png");}
 static byte[] ReadCover(string path){
  if(new FileInfo(path).Length>20971520)throw new IOException("Выбери изображение до 20 МБ.");
  using(var src=Image.FromFile(path)){
   if((long)src.Width*src.Height>32000000||src.Width<2||src.Height<2)throw new IOException("Выбери изображение до 32 мегапикселей.");
   double scale=Math.Min(1,1600.0/Math.Max(src.Width,src.Height));
   using(var bmp=new Bitmap(src,Math.Max(2,(int)(src.Width*scale)),Math.Max(2,(int)(src.Height*scale))))
   using(var stream=new MemoryStream()){bmp.Save(stream,System.Drawing.Imaging.ImageFormat.Png);return stream.ToArray();}
  }
 }
 static byte[] PickCover(Form owner){
  using(var d=new OpenFileDialog{Title="Обложка сборки • главный объект по центру",Filter="Изображения|*.png;*.jpg;*.jpeg;*.bmp"}){
   return d.ShowDialog(owner)==DialogResult.OK?ReadCover(d.FileName):null;
  }
 }
 void ApplyCover(string name,byte[] bytes){
  string path=CustomCover(name);
  if(bytes==null)File.Delete(path);
  else{
   string tmp=path+"."+Guid.NewGuid().ToString("N");
   try{File.WriteAllBytes(tmp,bytes);if(File.Exists(path))File.Replace(tmp,path,null);else File.Move(tmp,path);}
   finally{if(File.Exists(tmp))File.Delete(tmp);}
  }
  cachedPlayer=null;shownCover[2]=shownCover[3]=null;
 }
 void ImportedCover(string name,byte[] bytes){
  if(bytes==null)return;
  try{ApplyCover(name,bytes);}catch(Exception e){CampMessage.Show(this,"Сборка добавлена, но обложка не сохранилась. "+e.Message,"Camp");}
 }
 void ChooseCover(string name){
  using(var f=new Form{Text="Обложка • "+name,ClientSize=new Size(525,330),BackColor=ink,Font=Font}){
   var wide=Put(f,new PictureBox{Image=PackArt(name,327,200)},20,20,327,200);
   var tall=Put(f,new PictureBox{Image=PackArt(name,133,286)},369,20,133,286);
   f.Disposed+=delegate{wide.Image.Dispose();tall.Image.Dispose();};
   Tap(f,"Выбрать файл",20,238,168,50,()=>{
    var data=PickCover(f);if(data==null)return;ApplyCover(name,data);f.DialogResult=DialogResult.OK;
   },true);
   Tap(f,"Сбросить",199,238,148,50,()=>{ApplyCover(name,null);f.DialogResult=DialogResult.OK;}).Enabled=File.Exists(CustomCover(name));
   if(Popup(f)==DialogResult.OK)RefreshHome();
  }
 }
 string NameDialog(string title,string suggestion,Action<byte[]> cover=null){
  using(var f=new Form{Text=title,ClientSize=new Size(465,cover==null?144:202),StartPosition=FormStartPosition.CenterParent,FormBorderStyle=FormBorderStyle.FixedDialog,BackColor=ink,ForeColor=Color.White,Font=Font,MaximizeBox=false}){
   var field=Put(f,new TextBox{Text=suggestion,BackColor=tile,ForeColor=Color.White,MaxLength=40},22,26,420,32);
   int row=cover==null?78:136;
   if(cover!=null){
    Button pick=null;
    pick=Tap(f,"Выбрать обложку (необязательно)",22,73,420,42,()=>{
     var data=PickCover(f);if(data!=null){cover(data);pick.Text="Обложка выбрана • заменить";}
    });
   }
   f.AcceptButton=Tap(f,"Готово",252,row,190,43,()=>f.DialogResult=DialogResult.OK,true);
   Tap(f,"Отмена",22,row,158,43,()=>f.DialogResult=DialogResult.Cancel);
   return Popup(f)==DialogResult.OK?field.Text.Trim():null;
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
   foreach(string part in parts)if(Directory.Exists(Path.Combine(src,part)))CopyTree(Path.Combine(src,part),Path.Combine(dest,part));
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
 async void ImportPack(bool zip,bool host){
  try{
   if(host&&(managed!=null||backingUp||CanHost(HostPack)||Directory.Exists("Packs/"+HostPack+"/server")))throw new IOException("Выбери новую сборку без сервера и останови запущенный сервер.");
   string source;
   if(zip){
    using(var d=new OpenFileDialog{Title=host?"Серверный комплект":"Готовая сборка или манифест",Filter=host?"ZIP|*.zip":"Сборки ZIP и Modrinth|*.zip;*.mrpack"}){
     if(d.ShowDialog(this)!=DialogResult.OK)return;source=d.FileName;
    }
   }else{
    using(var d=new FolderBrowserDialog{Description="Выбери папку с каталогом mods"}){
     if(d.ShowDialog(this)!=DialogResult.OK)return;source=d.SelectedPath;
    }
   }
   byte[] cover=null;string name=host?HostPack:NameDialog("Название сборки",Path.GetFileNameWithoutExtension(source),b=>cover=b);
   if(name==null)return;
   if(!host)CheckPackName(name);
   if(host&&CampMessage.Show(this,"Установить сервер "+ProfileLabel("Packs/"+name+"/client")+" с новым миром и пустым белым списком? Моды выполняют код на ПК. Продолжай, только если доверяешь источнику.","Отдельный сервер",MessageBoxButtons.YesNo)!=DialogResult.Yes)return;
   Enabled=false;status.Text="Импорт файлов сборки…";
   if(host)Installing(true);
   if(host)await Task.Run(()=>PrepareServer(name,source,ServerProgress));else if(!await ImportProfile(source,name))return;
   if(!host){ImportedCover(name,cover);packs.Items.Add(name);packs.SelectedItem=name;}
   Navigate(host?3:0);if(host){SwitchMode(false);SelectHost(name);BeginInvoke((Action)ServerGuide);}
   status.Text=host?"Сервер создан. Перед запуском проверь белый список.":"Сборка добавлена. Для передачи открой «Друзья».";
  }catch(Exception e){CampMessage.Show(this,e.GetBaseException().Message,"Импорт");status.Text="Импорт не завершён.";}
  finally{Enabled=true;if(host)Installing(false);}
 }
 bool CustomPack {get{return IsCustom(packs.Text);}}
 string Origin {get{return packs.Text=="CampFriends"?".camp/friend":"Packs/"+packs.Text+"/origin";}}
 bool Guest {get{return File.Exists(ModePath(packs.Text))||(RemoteProfile(packs.Text)&&File.Exists(Origin));}}
 string FriendAddress(){return FriendAddressFor(packs.Text);}
 static string FriendAddressFor(string name){
  string path="Packs/"+name+"/address",origin=name=="CampFriends"?".camp/friend":"Packs/"+name+"/origin";
  string address=File.Exists(path)?File.ReadAllText(path):File.Exists(origin)?File.ReadAllText(origin).Split('#')[0]:"";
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
  string ip=NameDialog("Адрес Radmin VPN (можно с портом :25565)",FriendAddressFor(HostPack)??"");
  if(ip==null)return;
  string path="Packs/"+HostPack+"/address";
  if(ip.Trim()=="")File.Delete(path);else File.WriteAllText(path,ParseFriendIp(ip));
  RefreshControls();Probe();status.Text="Адрес сервера сохранён для "+HostPack;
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
  Txt(page,"Вставь код друга, чтобы скачать сборку в отдельный профиль.",0,102,765,34,11,muted);
  code.UseSystemPasswordChar=true;code.BackColor=tile;code.ForeColor=Color.White;
  Put(page,code,0,151,358,31);
  Tap(page,"Вставить код",370,143,148,44,()=>code.Text=Clipboard.GetText());
  Tap(page,"Скачать сборку",530,143,242,44,()=>DownloadTo(true),true);
  refreshOrigin=Tap(page,"Обновить профиль",0,196,357,43,()=>DownloadTo(false));
  Tap(page,"Обновить CampFriends",370,196,402,43,()=>DownloadTo(false,true));
  Put(page,transfer,0,250,772,12);transfer.Visible=false;
  Txt(page,"Поделиться сборкой",0,299,290,39,15,Color.White,true);
  sharedPack=Put(page,new CampSelect{DropDownStyle=ComboBoxStyle.DropDownList,BackColor=tile,ForeColor=Color.White,FlatStyle=FlatStyle.Flat},303,305,469,33);
  shareHint=Txt(page,"",0,338,756,58,11,muted);
  publishButton=Tap(page,"Опубликовать",0,407,226,46,Publish);
  Tap(page,"Скопировать код",238,407,262,46,()=>{if(listener==null)Publish();else CopyInvite();},true);
  stopSharing=Tap(page,"Остановить раздачу",512,407,260,46,StopShare);
  ShowSharing(false);
 }
}

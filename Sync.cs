using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Threading.Tasks;
using System.IO.Compression;
using System.Windows.Forms;
using System.Text.RegularExpressions;

partial class Camp {
 static readonly string[] parts={"mods","config","defaultconfigs","kubejs","scripts","resourcepacks","shaderpacks","patchouli_books"};
 static byte[] RandomBytes(){
  byte[] b=new byte[32];using(var r=RandomNumberGenerator.Create())r.GetBytes(b);return b;
 }
 static byte[] Sign(byte[] key,byte[] data){
  using(var h=new HMACSHA256(key))return h.ComputeHash(data);
 }
 static byte[] Read32(Stream s){
  byte[] b=new BinaryReader(s).ReadBytes(32);
  if(b.Length!=32)throw new IOException("Соединение прервано. Проверь код.");
  return b;
 }
 static void Check(byte[] a,byte[] b){
  int diff=0;for(int i=0;i<32;i++)diff|=a[i]^b[i];
  if(diff!=0)throw new IOException("Неверный код или повреждённая сборка.");
 }
 static void Serve(TcpClient c,string file,byte[] key,string client){
  using(c){
   c.SendTimeout=c.ReceiveTimeout=30000;
   var s=c.GetStream();var nonce=RandomBytes();s.Write(nonce,0,32);
   var proof=Read32(s);
   if(proof.SequenceEqual(Sign(key,nonce.Concat(new byte[]{1}).ToArray()))){SkinServer(s,client,nonce,key);return;}
   Check(proof,Sign(key,nonce));
   var challenge=Read32(s);
   using(var f=File.OpenRead(file))using(var h=SHA256.Create()){
    var tag=Sign(key,challenge.Concat(h.ComputeHash(f)).ToArray());
    s.Write(tag,0,32);f.Position=0;f.CopyTo(s);
   }
  }
 }
 static bool Receive(IPAddress ip,int port,byte[] key,string root){
  Directory.CreateDirectory(root);
  string temp=Path.Combine(root,Guid.NewGuid().ToString("N"));
  Directory.CreateDirectory(temp);
  try{
   string file=temp+"/pack.zip";
   using(var c=new TcpClient()){
    if(!c.ConnectAsync(ip,port).Wait(10000))throw new IOException("Нет связи. Проверь Radmin VPN и публикацию.");
    c.ReceiveTimeout=c.SendTimeout=60000;
    var s=c.GetStream();var challenge=RandomBytes();
    var proof=Sign(key,Read32(s));s.Write(proof,0,32);s.Write(challenge,0,32);
    var tag=Read32(s);
    using(var f=File.Create(file))using(var h=SHA256.Create()){
     byte[] b=new byte[81920];int n;
     while((n=s.Read(b,0,b.Length))>0){
      if(f.Length+n>3L*1024*1024*1024)throw new IOException("Архив больше 3 ГБ.");
      f.Write(b,0,n);
     }
     f.Position=0;Check(tag,Sign(key,challenge.Concat(h.ComputeHash(f)).ToArray()));
    }
   }
   string stage=temp+"/stage";
   Directory.CreateDirectory(stage+"/mods");
   using(var z=ZipFile.OpenRead(file)){
    long total=0;
    foreach(var e in z.Entries){
     string[] p=e.FullName.Replace('\\','/').TrimEnd('/').Split('/');
     if(!parts.Contains(p[0])||p.Any(v=>v.Length==0||v.Trim()!=v||v.EndsWith(".")||v.IndexOfAny(Path.GetInvalidFileNameChars())>=0||Regex.IsMatch(v,@"^(CON|PRN|AUX|NUL|COM\d|LPT\d)(\.|$)",RegexOptions.IgnoreCase)))throw new IOException("Недопустимый путь в архиве.");
     if((total=checked(total+e.Length))>6L*1024*1024*1024)throw new IOException("Сборка больше 6 ГБ.");
     if(e.Name.Length==0||e.FullName.EndsWith("/"))continue;
     if(p.Length<2)throw new IOException("Ошибка структуры сборки.");
     string dst=Path.Combine(stage,Path.Combine(p));
     Directory.CreateDirectory(Path.GetDirectoryName(dst));e.ExtractToFile(dst);
    }
   }
   Swap(root,stage);return true;
  }finally{Directory.Delete(temp,true);}
 }
 static void Swap(string root,string stage){
  string live=root+"/client",backup=root+"/backup-"+Guid.NewGuid().ToString("N");
  Directory.CreateDirectory(live);Directory.CreateDirectory(backup);
  var undo=new System.Collections.Generic.Stack<Action>();
  try{
   foreach(string p in parts){
    string src=stage+"/"+p,dst=live+"/"+p,old=backup+"/"+p;
    if(Directory.Exists(dst)){Directory.Move(dst,old);undo.Push(()=>Directory.Move(old,dst));}
    if(Directory.Exists(src)){Directory.Move(src,dst);undo.Push(()=>Directory.Move(dst,src));}
   }
  }catch{while(undo.Count>0)undo.Pop()();throw;}
 }
 TcpListener listener;
 string snapshot;
 Label status=new Label();
 TextBox code=new TextBox();
 const int Port=25576;
 const string group="Packs/CampFriends";
 static IPAddress Vpn(){
  var net=System.Net.NetworkInformation.NetworkInterface.GetAllNetworkInterfaces().FirstOrDefault(i=>i.Name=="Radmin VPN"&&i.OperationalStatus==System.Net.NetworkInformation.OperationalStatus.Up);
  if(net==null)throw new IOException("Включи Radmin VPN.");
  return net.GetIPProperties().UnicastAddresses.Select(a=>a.Address).First(a=>a.AddressFamily==AddressFamily.InterNetwork);
 }
 async Task Listen(TcpListener host,string file,byte[] key,string client){
  while(listener==host){
   try{
    var c=await host.AcceptTcpClientAsync();
    await Task.Run(()=>Serve(c,file,key,client));
   }catch(Exception e){if(listener==host)status.Text=e.GetBaseException().Message;}
  }
 }
 void StopShare(){
  if(listener!=null){listener.Stop();listener=null;}
  if(snapshot!=null){try{File.Delete(snapshot);}catch(IOException){}snapshot=null;}
  status.Text="Раздача остановлена";
 }
 async void Publish(){
  if(MessageBox.Show("Поделиться клиентом «"+packs.Text+"» через Radmin VPN? Проверь config и скрипты на личные данные. Для новой версии повтори публикацию.","Camp",MessageBoxButtons.YesNo)!=DialogResult.Yes)return;
  Enabled=false;
  try{
   var ip=Vpn();string src=Client;
   StopShare();status.Text="Упаковка сборки…";
   string dir=Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString("N"));
   snapshot=dir+".zip";
   await Task.Run(()=>{try{CopyPack(src,dir);ZipFile.CreateFromDirectory(dir,snapshot,CompressionLevel.NoCompression,false);}
    finally{if(Directory.Exists(dir))Directory.Delete(dir,true);}});
   Directory.CreateDirectory(".camp");
   string path=".camp/host.key";
   if(!File.Exists(path))File.WriteAllBytes(path,RandomBytes());
   byte[] key=File.ReadAllBytes(path);
   listener=new TcpListener(ip,Port);listener.Start();
   var running=Listen(listener,snapshot,key,src);
   string invite=ip+"#"+Convert.ToBase64String(key);
   code.Text=invite;Clipboard.SetText(invite);
   status.Text="Раздаётся «"+packs.Text+"». Код скопирован. Оставь Camp открытым.";
  }catch(Exception e){StopShare();MessageBox.Show(e.GetBaseException().Message);}
  finally{Enabled=true;}
 }
 async void DownloadPack(){
  Enabled=false;
  try{
   string invite=code.Text.Trim();var fields=invite.Split('#');
   IPAddress ip=IPAddress.Parse(fields[0]);
   if(fields.Length!=2||ip.AddressFamily!=AddressFamily.InterNetwork||ip.GetAddressBytes()[0]!=26||Convert.FromBase64String(fields[1]).Length!=32)throw new IOException("Вставь код от владельца сборки.");
   Vpn();
   if(listener!=null)throw new IOException("Сначала останови свою раздачу.");
   if(!File.Exists(".camp/friend")||File.ReadAllText(".camp/friend")!=invite){
    if(MessageBox.Show("Доверяешь отправителю? Моды могут исполнять код на ПК. Обновление заменит моды и настройки профиля CampFriends. Закрой игру.","Camp",MessageBoxButtons.YesNo)!=DialogResult.Yes)return;
   }
   status.Text="Загрузка и проверка сборки…";
   await Task.Run(()=>Receive(ip,Port,Convert.FromBase64String(fields[1]),group));
   Directory.CreateDirectory(".camp");File.WriteAllText(".camp/friend",invite);
   if(!packs.Items.Contains("CampFriends"))packs.Items.Add("CampFriends");
   packs.SelectedItem="CampFriends";side.Checked=false;LoadMods();
   status.Text="CampFriends обновлён. Предыдущие файлы сохранены в папке профиля.";
  }catch(Exception e){status.Text="Ошибка обновления";MessageBox.Show(e.GetBaseException().Message);}
  finally{Enabled=true;}
 }
 void SyncPanel(){
  Title("Сборка для друзей",24,517,14);
  code.UseSystemPasswordChar=true;
  if(File.Exists(".camp/friend"))code.Text=File.ReadAllText(".camp/friend");
  Place(code,310,520,465,30);
  Btn("Опубликовать",24,562,150,Publish,true);
  Btn("Остановить",182,562,118,StopShare);
  Btn("Вставить код",310,562,155,()=>code.Text=Clipboard.GetText());
  Btn("Обновить CampFriends",475,562,300,DownloadPack,true);
  status.Text="Владелец публикует сборку. Друзья вставляют код и обновляют CampFriends.";
  Place(status,24,616,750,36);
  FormClosing+=delegate(object sender,FormClosingEventArgs e){if(!Enabled)e.Cancel=true;else StopShare();};
 }
 static void TestSync(){
  string root=Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString("N"));
  Directory.CreateDirectory(root+"/client/saves");Directory.CreateDirectory(root+"/client/mods");
  File.WriteAllText(root+"/client/saves/world","world");File.WriteAllText(root+"/client/mods/old.jar","old");
  Directory.CreateDirectory(root+"/src/mods");File.WriteAllText(root+"/src/mods/new.jar","new");
  bool ru=Directory.Exists(".camp/source/overrides/patchouli_books")&&Directory.Exists(".camp/Riftborn-RU");
  if(ru){
   foreach(string part in new[]{"config","kubejs","patchouli_books"})CopyTree(".camp/source/overrides/"+part,root+"/src/"+part);
   if(!ApplyRussian(root+"/src"))throw new Exception("Localization failed");
  }
  CopyPack(root+"/src",root+"/export");
  ZipFile.CreateFromDirectory(root+"/export",root+"/test.zip");
  var key=RandomBytes();var host=new TcpListener(IPAddress.Loopback,0);host.Start();
  try{
   var send=Task.Run(()=>Serve(host.AcceptTcpClient(),root+"/test.zip",key,root+"/src"));
   Receive(IPAddress.Loopback,((IPEndPoint)host.LocalEndpoint).Port,key,root);send.Wait();TestSkins(root,host,key);
   if(ru)foreach(string file in Directory.GetFiles(".camp/Riftborn-RU","*",SearchOption.AllDirectories)){
    var target=Path.Combine(root+"/client",file.Substring(".camp/Riftborn-RU".Length+1));
    if(!File.ReadAllBytes(file).SequenceEqual(File.ReadAllBytes(target)))throw new Exception(target);
   }
   if(File.Exists(root+"/client/mods/old.jar")||File.ReadAllText(root+"/client/mods/new.jar")!="new"||!File.Exists(root+"/client/saves/world")||!File.Exists(Directory.GetDirectories(root,"backup-*")[0]+"/mods/old.jar"))throw new Exception("sync failed");
  }finally{host.Stop();Directory.Delete(root,true);}
 }
}

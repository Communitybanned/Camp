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
  static readonly byte[] Marker=System.Text.Encoding.ASCII.GetBytes("Camp05-size:");
 static byte[] HashPack(string file){
  using(var f=File.OpenRead(file))using(var h=SHA256.Create())return h.ComputeHash(f);
 }
 static void Serve(TcpClient c,string file,byte[] key,string client,byte[] digest=null){
  using(c){
   c.SendTimeout=c.ReceiveTimeout=30000;
   var s=c.GetStream();var nonce=RandomBytes();s.Write(nonce,0,32);
   var proof=Read32(s);
   if(proof.SequenceEqual(Sign(key,nonce.Concat(new byte[]{1}).ToArray()))){SkinServer(s,client,nonce,key);return;}
   Check(proof,Sign(key,nonce));
   var challenge=Read32(s);
   using(var f=File.OpenRead(file))using(var h=SHA256.Create()){
    if(challenge.Take(Marker.Length).SequenceEqual(Marker)){
     byte[] header=new byte[32];Marker.CopyTo(header,0);BitConverter.GetBytes(f.Length).CopyTo(header,16);
     s.Write(header,0,32);
    }
    var tag=Sign(key,challenge.Concat(digest??h.ComputeHash(f)).ToArray());
    s.Write(tag,0,32);f.Position=0;f.CopyTo(s);
   }
  }
 }
 static bool Receive(IPAddress ip,int port,byte[] key,string root,Action<int,string> report=null){if(report==null)report=(v,t)=>{};
  Directory.CreateDirectory(root);
  string temp=Path.Combine(root,Guid.NewGuid().ToString("N"));
  Directory.CreateDirectory(temp);
  try{
   string file=temp+"/pack.zip";
   using(var c=new TcpClient()){
    if(!c.ConnectAsync(ip,port).Wait(10000))throw new IOException("Нет связи. Проверь Radmin VPN и публикацию.");
    c.ReceiveTimeout=c.SendTimeout=60000;
    var s=c.GetStream();var challenge=RandomBytes();Marker.CopyTo(challenge,0);
    var proof=Sign(key,Read32(s));s.Write(proof,0,32);s.Write(challenge,0,32);
    report(-1,"Подключено. Ожидание ответа владельца…");
    var tag=Read32(s);long length=0;
    if(tag.Take(Marker.Length).SequenceEqual(Marker)){
     length=BitConverter.ToInt64(tag,16);
     if(length<=0||length>3L*1024*1024*1024)throw new IOException("Недопустимый размер сборки.");
     tag=Read32(s);
    }
    var clock=System.Diagnostics.Stopwatch.StartNew();long last=-300;
    using(var f=File.Create(file))using(var h=SHA256.Create()){
     byte[] b=new byte[81920];int n;
     while((n=s.Read(b,0,b.Length))>0){
      if(f.Length+n>3L*1024*1024*1024)throw new IOException("Архив больше 3 ГБ.");
      f.Write(b,0,n);
      if(clock.ElapsedMilliseconds-last>=250){
       last=clock.ElapsedMilliseconds;
       int percent=length==0?-1:(int)Math.Min(100,f.Length*100/length);
       report(percent,"Загрузка    "+(percent<0?"":percent+"%    ")+(f.Length/1048576d).ToString("F1")+(length>0?" из "+(length/1048576d).ToString("F1"):"")+" МБ    •    "+(f.Length/1048576d/Math.Max(.1,clock.Elapsed.TotalSeconds)).ToString("F1")+" МБ/с");
      }
     }
     if(length>0&&f.Length!=length)throw new IOException("Загрузка прервалась. Повтори попытку.");report(-1,"Проверка целостности архива…");f.Position=0;Check(tag,Sign(key,challenge.Concat(h.ComputeHash(f)).ToArray()));
    }
   }
   string stage=temp+"/stage";
   Directory.CreateDirectory(stage+"/mods");
   using(var z=ZipFile.OpenRead(file)){
    long total=0;int index=0;
    foreach(var e in z.Entries){
     if(index++%10==0)report(index*100/z.Entries.Count,"Распаковка    "+index+" из "+z.Entries.Count);
     string[] p=e.FullName.Replace('\\','/').TrimEnd('/').Split('/');
     if(!parts.Contains(p[0])||p.Any(v=>v.Length==0||v.Trim()!=v||v.EndsWith(".")||v.IndexOfAny(Path.GetInvalidFileNameChars())>=0||Regex.IsMatch(v,@"^(CON|PRN|AUX|NUL|COM\d|LPT\d)(\.|$)",RegexOptions.IgnoreCase)))throw new IOException("Недопустимый путь в архиве.");
     if((total=checked(total+e.Length))>6L*1024*1024*1024)throw new IOException("Сборка больше 6 ГБ.");
     if(e.Name.Length==0||e.FullName.EndsWith("/"))continue;
     if(p.Length<2)throw new IOException("Ошибка структуры сборки.");
     string dst=Path.Combine(stage,Path.Combine(p));
     Directory.CreateDirectory(Path.GetDirectoryName(dst));e.ExtractToFile(dst);
    }
   }
   report(100,"Сохранение профиля…");Swap(root,stage);return true;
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
 string activeInvite;
 Button copyInvite;
 void CopyInvite(){
  if(listener==null||string.IsNullOrEmpty(activeInvite))return;
  Clipboard.SetText(activeInvite);
  status.Text="Код скопирован. Отправь его друзьям лично и оставь Camp открытым.";
 }
 Label status=new Label();
 TextBox code=new TextBox();
 const int Port=25576;
 const string group="Packs/CampFriends";
 static IPAddress Vpn(){
  var net=System.Net.NetworkInformation.NetworkInterface.GetAllNetworkInterfaces().FirstOrDefault(i=>i.Name=="Radmin VPN"&&i.OperationalStatus==System.Net.NetworkInformation.OperationalStatus.Up);
  if(net==null)throw new IOException("Включи Radmin VPN.");
  return net.GetIPProperties().UnicastAddresses.Select(a=>a.Address).First(a=>a.AddressFamily==AddressFamily.InterNetwork);
 }
 readonly System.Threading.SemaphoreSlim slots=new System.Threading.SemaphoreSlim(4);
 async Task SendPack(TcpListener host,TcpClient peer,string file,byte[] key,string client,byte[] digest){
  try{await Task.Run(()=>Serve(peer,file,key,client,digest));}
  catch(Exception e){if(listener==host)status.Text=e.GetBaseException().Message;}
  finally{slots.Release();}
 }
 async Task Listen(TcpListener host,string file,byte[] key,string client,byte[] digest){
  while(listener==host){
   try{
    await slots.WaitAsync();TcpClient c;try{c=await host.AcceptTcpClientAsync();}catch{slots.Release();throw;}var sending=SendPack(host,c,file,key,client,digest);
   }catch(Exception e){if(listener==host)status.Text=e.GetBaseException().Message;}
  }
 }
 void StopShare(){
  activeInvite=null;
  copyInvite.Enabled=false;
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
   await Task.Run(()=>{try{PatchRift(src);CopyPack(src,dir);ZipFile.CreateFromDirectory(dir,snapshot,CompressionLevel.NoCompression,false);}
    finally{if(Directory.Exists(dir))Directory.Delete(dir,true);}});
   Directory.CreateDirectory(".camp");
   string path=".camp/host.key";
   if(!File.Exists(path))File.WriteAllBytes(path,RandomBytes());
   byte[] key=File.ReadAllBytes(path);
   var digest=await Task.Run(()=>HashPack(snapshot));listener=new TcpListener(ip,Port);listener.Start();
   var running=Listen(listener,snapshot,key,src,digest);
   activeInvite=ip+"#"+Convert.ToBase64String(key);
   copyInvite.Enabled=true;
   try{
    CopyInvite();
    status.Text="Раздаётся «"+packs.Text+"». Код скопирован. Оставь Camp открытым.";
   }catch(System.Runtime.InteropServices.ExternalException){
    status.Text="Раздача запущена. Буфер обмена занят, нажми «Скопировать код» ещё раз.";
   }
  }catch(Exception e){StopShare();MessageBox.Show(e.GetBaseException().Message);}
  finally{transfer.Visible=false;Enabled=true;}
 }
 ProgressBar transfer=new ProgressBar();
 void Report(int percent,string message){
  transfer.Visible=true;
  transfer.Style=percent<0?ProgressBarStyle.Marquee:ProgressBarStyle.Continuous;
  if(percent>=0)transfer.Value=Math.Min(100,percent);
  status.Text=message;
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
   Report(-1,"Подключение к владельцу…");
   await Task.Run(()=>Receive(ip,Port,Convert.FromBase64String(fields[1]),group,(v,t)=>BeginInvoke((Action)(()=>Report(v,t)))));
   Directory.CreateDirectory(".camp");File.WriteAllText(".camp/friend",invite);
   if(!packs.Items.Contains("CampFriends"))packs.Items.Add("CampFriends");
   packs.SelectedItem="CampFriends";side.Checked=false;LoadMods();RefreshHome();
   status.Text="CampFriends обновлён. Предыдущие файлы сохранены в папке профиля.";
  }catch(Exception e){status.Text="Ошибка обновления";MessageBox.Show(e.GetBaseException().Message);}
  finally{transfer.Visible=false;Enabled=true;}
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

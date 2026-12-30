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
 static void Serve(TcpClient c,string file,byte[] key,string client,byte[] digest=null,byte[] index=null){
  using(c){
   c.SendTimeout=c.ReceiveTimeout=30000;
   var s=c.GetStream();var nonce=RandomBytes();if(index!=null)Delta.CopyTo(nonce,0);s.Write(nonce,0,32);
   var proof=Read32(s);
   if(proof.SequenceEqual(Sign(key,nonce.Concat(new byte[]{1}).ToArray()))){SkinServer(s,client,nonce,key);return;}
   Check(proof,Sign(key,nonce));
   var challenge=Read32(s);
   if(index!=null&&challenge.Take(Delta.Length).SequenceEqual(Delta)){
    c.ReceiveTimeout=300000;SendChanges(s,file,key,challenge,index);return;
   }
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
 static bool Receive(IPAddress ip,int port,byte[] key,string root,Action<int,string> report=null){
  return ReceiveWithClock(ip,port,key,root,report,new DownloadClock());
 }
 static bool ReceiveWithClock(IPAddress ip,int port,byte[] key,string root,Action<int,string> report,DownloadClock meter){if(report==null)report=(v,t)=>{};
  Directory.CreateDirectory(root);
  string temp=Path.Combine(root,Guid.NewGuid().ToString("N"));
  Directory.CreateDirectory(temp);
  try{
   string file=temp+"/pack.zip";
   using(var c=new TcpClient()){
    if(!c.ConnectAsync(ip,port).Wait(10000))throw new IOException("Нет связи. Проверь Radmin VPN и публикацию.");
    c.ReceiveTimeout=c.SendTimeout=60000;
    var s=c.GetStream();var challenge=RandomBytes();Marker.CopyTo(challenge,0);
    var nonce=Read32(s);
    bool delta=nonce.Take(Delta.Length).SequenceEqual(Delta);
    if(delta)Delta.CopyTo(challenge,0);
    var proof=Sign(key,nonce);s.Write(proof,0,32);s.Write(challenge,0,32);
    if(delta){ReceiveChanges(s,root,temp,key,challenge,report,meter);return true;}
    report(-1,"Подключено. Ожидание ответа владельца…");
    var tag=Read32(s);long length=0;
    if(tag.Take(Marker.Length).SequenceEqual(Marker)){
     length=BitConverter.ToInt64(tag,16);
     if(length<=0||length>3L*1024*1024*1024)throw new IOException("Недопустимый размер сборки.");
     tag=Read32(s);
    }
    meter.Start(length);
    var clock=System.Diagnostics.Stopwatch.StartNew();long last=-300;
    using(var f=File.Create(file))using(var h=SHA256.Create()){
     byte[] b=new byte[81920];int n;
     while((n=s.Read(b,0,b.Length))>0){
      if(f.Length+n>3L*1024*1024*1024)throw new IOException("Архив больше 3 ГБ.");
      f.Write(b,0,n);meter.Add(n);
      if(clock.ElapsedMilliseconds-last>=250){
       last=clock.ElapsedMilliseconds;
       int percent=length==0?-1:(int)Math.Min(100,f.Length*100/length);
       report(percent,"Загрузка    "+(percent<0?"":percent+"%    ")+(f.Length/1048576d).ToString("F1")+(length>0?" из "+(length/1048576d).ToString("F1"):"")+" МБ    •    "+(f.Length/1048576d/Math.Max(.1,clock.Elapsed.TotalSeconds)).ToString("F1")+" МБ/с");
      }
     }
     meter.Stop();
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
  Platform.Read(stage);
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
 Button lobbyCopyInvite,publishButton,stopSharing;
 Label shareHint,lobbyShareName;
 void ShowSharing(bool live){
  sharedPack.Enabled=!live;
  lobbyCopyInvite.Visible=lobbyShareName.Visible=stopSharing.Visible=live;
  RefreshPosters();
  publishButton.Text=live?"Обновить раздачу":"Опубликовать";
  lobbyShareName.Text=live?"Раздача  •  "+sharedPack.Text:"";
  shareHint.Text=live?"Идёт раздача. Код можно копировать сколько угодно, пока Camp открыт. Отправляй его только друзьям.":"Подключись к Radmin VPN, нажми «Скопировать код» и подтверди раздачу.";
 }
 void CopyInvite(){
  if(listener==null||string.IsNullOrEmpty(activeInvite))return;
  try{
   Clipboard.SetDataObject(activeInvite,true,5,80);
   status.Text="Код сборки «"+sharedPack.Text+"» скопирован. Отправь его друзьям лично.";
   shareHint.Text="Код скопирован. Вставь его в чат с другом через Ctrl+V. Повторно публиковать сборку не нужно.";
  }catch(System.Runtime.InteropServices.ExternalException){
   status.Text=shareHint.Text="Буфер обмена занят. Раздача работает. Нажми «Скопировать код» ещё раз.";
  }
 }
 Label status=new Label();
 TextBox code=new TextBox();
 const int Port=25576;
 [System.Runtime.InteropServices.DllImport("kernel32.dll",SetLastError=true)]
 static extern bool SetHandleInformation(IntPtr handle,uint mask,uint flags);
 static TcpListener StartSharingSocket(IPAddress ip,int port){
  var host=new TcpListener(ip,port);
  try{
   // Java inherits the redirected console handles, but must never keep the share socket alive.
   if(!SetHandleInformation(host.Server.Handle,1,0))throw new System.ComponentModel.Win32Exception(System.Runtime.InteropServices.Marshal.GetLastWin32Error());
   host.Start();
   return host;
  }catch(SocketException ex){
   host.Stop();
   if(ex.SocketErrorCode==SocketError.AddressAlreadyInUse)
    throw new IOException("Порт раздачи "+port+" занят. Проверь другие окна Camp. Если раздача уже идёт, скопируй код в том окне.",ex);
   throw;
  }catch{host.Stop();throw;}
 }
 const string group="Packs/CampFriends";
 static IPAddress Vpn(){
  var net=System.Net.NetworkInformation.NetworkInterface.GetAllNetworkInterfaces().FirstOrDefault(i=>i.Name=="Radmin VPN"&&i.OperationalStatus==System.Net.NetworkInformation.OperationalStatus.Up);
  if(net==null)throw new IOException("Включи Radmin VPN.");
  return net.GetIPProperties().UnicastAddresses.Select(a=>a.Address).First(a=>a.AddressFamily==AddressFamily.InterNetwork);
 }
 readonly System.Threading.SemaphoreSlim slots=new System.Threading.SemaphoreSlim(4);
 async Task SendPack(TcpListener host,TcpClient peer,string file,byte[] key,string client,byte[] digest,byte[] manifest){
  try{await Task.Run(()=>Serve(peer,file,key,client,digest,manifest));}
  catch(Exception e){if(listener==host)status.Text=e.GetBaseException().Message;}
  finally{slots.Release();}
 }
 async Task Listen(TcpListener host,string file,byte[] key,string client,byte[] digest,byte[] manifest){
  while(listener==host){
   try{
    await slots.WaitAsync();TcpClient c;try{c=await host.AcceptTcpClientAsync();}catch{slots.Release();throw;}var sending=SendPack(host,c,file,key,client,digest,manifest);
   }catch(Exception e){if(listener==host)status.Text=e.GetBaseException().Message;}
  }
 }
 void StopShare(){
  activeInvite=null;
  if(listener!=null){listener.Stop();listener=null;}
  ShowSharing(false);
  if(snapshot!=null){try{File.Delete(snapshot);}catch(IOException){}snapshot=null;}
  status.Text="Раздача остановлена";
 }
 async void Publish(){
  string share=sharedPack.Text;
  if(!packs.Items.Contains(share))return;
  using(var dialog=ShareDialog(share))if(dialog.ShowDialog(this)!=DialogResult.Yes)return;
  Enabled=false;
  try{
   var ip=Vpn();string root=Path.GetFullPath("Packs/"+share),src=Path.Combine(root,"client");
   StopShare();status.Text="Упаковка сборки…";
   string dir=Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString("N"));
   snapshot=dir+".zip";
   await Task.Run(()=>{try{if(Platform.Read(src).Forge&&!IsRunecraft(src))PatchRift(src);CopyPack(src,dir);ShareServerPlan(share,dir);ZipFile.CreateFromDirectory(dir,snapshot,CompressionLevel.NoCompression,false);}
    finally{if(Directory.Exists(dir))Directory.Delete(dir,true);}});
   Directory.CreateDirectory(".camp");
   string path=File.Exists(root+"/custom")||File.Exists(root+"/origin")?root+"/share.key":".camp/host.key";
   if(!File.Exists(path))File.WriteAllBytes(path,RandomBytes());
   byte[] key=File.ReadAllBytes(path);
   var manifest=await Task.Run(()=>IndexPack(snapshot));
   var digest=await Task.Run(()=>HashPack(snapshot));listener=StartSharingSocket(ip,Port);
   var running=Listen(listener,snapshot,key,src,digest,manifest);
   activeInvite=ip+"#"+Convert.ToBase64String(key);
   ShowSharing(true);CopyInvite();
  }catch(Exception e){StopShare();CampMessage.Show(e.GetBaseException().Message);}
  finally{transfer.Visible=false;Enabled=true;}
 }
 ProgressBar transfer=new ProgressBar();
 void Report(int percent,string message){
  transfer.Visible=true;
  transfer.Style=percent<0?ProgressBarStyle.Marquee:ProgressBarStyle.Continuous;
  if(percent>=0)transfer.Value=Math.Min(100,percent);
  status.Text=message;
 }
 async void DownloadTo(bool create,bool legacy=false){
  if(backingUp||managed!=null){status.Text="Дождись остановки сервера и сохранения мира.";return;}
  byte[] cover=null;string name=legacy?"CampFriends":packs.Text;
  if(create){
   name=NameDialog("Название сборки • например, Магия 2.0 +","Сборка друга",b=>cover=b);
   if(name==null)return;
   try{CheckPackName(name);}catch(Exception e){CampMessage.Show(this,e.Message,"Camp");return;}
  }
  string target="Packs/"+name;
  string origin=name=="CampFriends"?".camp/friend":target+"/origin";
  if(!legacy&&!create&&!File.Exists(origin))return;
  Enabled=false;
  try{
   if(game!=null&&!game.HasExited)throw new IOException("Закрой Minecraft перед обновлением.");
   string invite=code.Text.Trim();
   if(legacy&&packs.Text!="CampFriends"&&File.Exists(Origin)&&File.ReadAllText(Origin)==invite)invite="";
   if(legacy&&invite==""&&File.Exists(origin))invite=File.ReadAllText(origin);
   if(!create&&!legacy&&invite=="")invite=File.ReadAllText(origin);var fields=invite.Split('#');
   IPAddress ip;
   if(!IPAddress.TryParse(fields[0],out ip))throw new IOException("Сначала вставь код от владельца сборки.");
   if(fields.Length!=2||ip.AddressFamily!=AddressFamily.InterNetwork||ip.GetAddressBytes()[0]!=26||Convert.FromBase64String(fields[1]).Length!=32)throw new IOException("Вставь код от владельца сборки.");
   Vpn();
   if(listener!=null)throw new IOException("Сначала останови свою раздачу.");
   if(!File.Exists(origin)||File.ReadAllText(origin)!=invite){
    if(CampMessage.Show("Доверяешь отправителю? Моды могут исполнять код на ПК. Обновление заменит моды и настройки профиля «"+name+"». Закрой игру.","Camp",MessageBoxButtons.YesNo)!=DialogResult.Yes)return;
   }
   RecordActivity(name+" • скачивание по коду");countdown.Start();
   Report(-1,"Подключение к владельцу…");
   string incoming=create?Path.GetFullPath(".camp/receive-"+Guid.NewGuid().ToString("N")):target;
   try{
    await Task.Run(()=>ReceiveWithClock(ip,Port,Convert.FromBase64String(fields[1]),incoming,(v,t)=>BeginInvoke((Action)(()=>Report(v,t))),download));
    FinishCountdown();
    if(create){
     File.WriteAllText(incoming+"/origin",invite);
     Directory.Move(incoming,target);ImportedCover(name,cover);
    }
   }finally{if(create&&Directory.Exists(incoming))Directory.Delete(incoming,true);}
   Directory.CreateDirectory(".camp");if(!create)File.WriteAllText(origin,invite);
   if(!packs.Items.Contains(name))packs.Items.Add(name);
   packs.SelectedItem=name;side.Checked=false;LoadMods();RefreshHome();
   RecordActivity(name+" • сборка получена");
   string received=Path.GetFullPath(target+"/client");
   Report(-1,"Проверка компонентов игры…");
   try{
    await Task.Run(()=>PrepareGame(received,msg=>BeginInvoke((Action)(()=>Report(-1,msg)))));
    status.Text="Готово: "+name+"  •  "+ProfileLabel(received);
   }catch(Exception ex){
    status.Text="Сборка скачана. При запуске Camp повторит установку компонентов.";
    CampMessage.Show(this,ex.GetBaseException().Message,"Camp");
   }
  }catch(Exception e){RecordActivity(name+" • ошибка загрузки");status.Text="Ошибка обновления";CampMessage.Show(e.GetBaseException().Message);}
  finally{FinishCountdown();transfer.Visible=false;Enabled=true;}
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
  if(RequiredForge(root+"/src")!="47.4.10")throw new Exception("legacy runtime");
  File.WriteAllText(root+"/runecraft-47.4.29","1");
  CopyPack(root+"/src",root+"/export");
  File.Delete(root+"/runecraft-47.4.29");
  ZipFile.CreateFromDirectory(root+"/export",root+"/test.zip");
  var key=RandomBytes();var host=new TcpListener(IPAddress.Loopback,0);host.Start();
  try{
   var send=Task.Run(()=>Serve(host.AcceptTcpClient(),root+"/test.zip",key,root+"/src"));
   Receive(IPAddress.Loopback,((IPEndPoint)host.LocalEndpoint).Port,key,root);send.Wait();TestSkins(root,host,key);
   if(RequiredForge(root+"/client")!="47.4.29")throw new Exception("runtime transfer");
   Directory.CreateDirectory(root+"/invalid/config");
   File.WriteAllText(root+"/invalid/"+requirements,"minecraft=unknown forge=unknown java=unknown");
   try{Swap(root,root+"/invalid");throw new Exception("unsupported runtime accepted");}
   catch(IOException){if(!File.Exists(root+"/client/mods/new.jar"))throw new Exception("lost client");}
   TestChanges(root,host,key);
   if(ru)foreach(string file in Directory.GetFiles(".camp/Riftborn-RU","*",SearchOption.AllDirectories)){
    var target=Path.Combine(root+"/client",file.Substring(".camp/Riftborn-RU".Length+1));
    if(!File.ReadAllBytes(file).SequenceEqual(File.ReadAllBytes(target)))throw new Exception(target);
   }
   if(File.Exists(root+"/client/mods/old.jar")||File.ReadAllText(root+"/client/mods/new.jar")!="new"||!File.Exists(root+"/client/saves/world")||!File.Exists(Directory.GetDirectories(root,"backup-*")[0]+"/mods/old.jar"))throw new Exception("sync failed");
  }finally{host.Stop();Directory.Delete(root,true);}
 }
}

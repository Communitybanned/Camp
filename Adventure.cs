using System;
using System.IO;
using System.Text;
using System.Linq;
using System.Windows.Forms;
using System.Threading.Tasks;
using System.Net;
using System.Net.Sockets;
using System.Diagnostics;
using System.Drawing;
using System.Web.Script.Serialization;

partial class Camp {
 static void WriteVar(Stream s,int n){
  while(n>=128){s.WriteByte((byte)(n|128));n>>=7;}
  s.WriteByte((byte)n);
 }
 static int ReadVar(Stream s){
  int value=0;
  for(int i=0;i<5;i++){
   int b=s.ReadByte();if(b<0)throw new EndOfStreamException();
   value|=(b&127)<<(7*i);
   if(b<128 && value>=0)return value;
  }
  throw new InvalidDataException();
 }
 class Online {public Players players{get;set;}}
 class Players {public int online{get;set;}public int max{get;set;}}
 static string Query(string ip,int port=25565){
  try{
   var watch=Stopwatch.StartNew();
   using(var c=new TcpClient()){
    if(!c.ConnectAsync(IPAddress.Parse(ip),port).Wait(2200))return null;
    c.ReceiveTimeout=2500;c.SendTimeout=2500;
    var stream=c.GetStream();
    using(var packet=new MemoryStream()){
     WriteVar(packet,0);WriteVar(packet,763);
     byte[] name=Encoding.ASCII.GetBytes(ip);
     WriteVar(packet,name.Length);packet.Write(name,0,name.Length);
     packet.WriteByte((byte)(port>>8));packet.WriteByte((byte)port);WriteVar(packet,1);
     WriteVar(stream,(int)packet.Length);packet.Position=0;packet.CopyTo(stream);
    }
    stream.Write(new byte[]{1,0},0,2);
    int size=ReadVar(stream);if(size>1048576||ReadVar(stream)!=0)return null;
    int length=ReadVar(stream);if(length>size)return null;
    var json=Encoding.UTF8.GetString(new BinaryReader(stream).ReadBytes(length));
    var info=new JavaScriptSerializer().Deserialize<Online>(json);
    return "В сети   •   "+(info.players==null?"":info.players.online+" / "+info.players.max+"   •   ")+watch.ElapsedMilliseconds+" мс";
   }
  }catch(Exception){return null;}
 }
 bool SoloProfile {get{return packs.Text=="Runecraft solo" && IsRunecraft(Client);}}
 string TargetIp(){
  if(SoloProfile)return null;
  if(Guest)return FriendAddress();
  if(managed!=null&&managedRoot==server)return bind;
  if(!File.Exists(server+"/start-server.cmd"))return null;
  if(!vpn.Checked)return "127.0.0.1";
  try{return Vpn().ToString();}catch{return null;}
 }
 Button lobbyCopyIp,serverCopyIp;
 void CopyServerAddress(){CopyAddress(TargetIp(),Guest);}
 void CopyAddress(string ip,bool guest){
  if(ip==null){status.Text=guest?"Укажи адрес друга на вкладке «Сервер».":"Проверь подключение к Radmin VPN.";return;}
  if(ip=="127.0.0.1"){status.Text="Для друзей запусти сервер с включённым Radmin VPN.";return;}
  string address=ip+":25565";
  try{
   Clipboard.SetText(address);
   status.Text="Адрес скопирован: "+address+"   •   Вставь через Ctrl+V.";
  }catch(System.Runtime.InteropServices.ExternalException){status.Text="Буфер обмена занят. Повтори попытку.";}
 }
 bool probing;
 async void Probe(){
  if(SoloProfile||probing||IsDisposed||!IsHandleCreated)return;
  probing=true;
  try{
   string ip=TargetIp();
   string result=ip==null?null:await Task.Run(()=>Query(ip));
   if(IsDisposed||SoloProfile||ip!=TargetIp())return;
   bool here=managed!=null&&managedRoot==server&&!Guest;
   var state=here&&!readyToJoin?(stopping?"Остановка…":"Запуск сервера…"):result;
   presence.Text=state??(ip==null?(Guest?"Нужен код сборки":"Нет адреса"):"Нет ответа");
   presence.ForeColor=result!=null?Color.FromArgb(110,226,183):muted;
   addressLabel.Text=ip==null?"Открыть настройки":ip+":25565";
  }finally{probing=false;}
 }
 async void Adventure(){
  if(SoloProfile){LaunchGame();return;}
  if(managed==null&&!Guest&&!CanHost(packs.Text)){SelectHost(packs.Text);Navigate(3);ServerGuide();return;}
  if(game!=null&&!game.HasExited){status.Text="Minecraft уже открыт. Скопируй адрес и вставь его в «Прямое подключение».";return;}
  bool friend=Guest;
  if(managed!=null&&!friend&&managedRoot!=server){Navigate(3);status.Text="Уже запущен сервер «"+HostPack+"». Выбери эту сборку в библиотеке для входа.";return;}
  if(managed==null)SelectHost(packs.Text);
  if(!friend&&managed!=null&&managedRoot==server){
   if(stopping)return;
   if(readyToJoin)LaunchGameAt(bind);
   else{joinWhenReady=true;status.Text="Игра запустится после подготовки сервера.";}
   return;
  }
  string ip=TargetIp();
  if(ip==null){Navigate(3);status.Text=friend?"Укажи адрес сервера Radmin или добавь серверную сборку.":"Проверь сервер и подключение к Radmin VPN.";return;}
  string answer;
  try{
   Enabled=false;status.Text="Проверяю доступность сервера…";
   answer=await Task.Run(()=>Query(ip));
  }finally{Enabled=true;}
  if(answer!=null){LaunchGameAt(ip);return;}
  if(friend){status.Text="Сервер не отвечает. Проверь Radmin VPN и попроси владельца запустить сервер.";return;}
  if(acceptFor!=null){Navigate(3);status.Text="Прочитай EULA. После принятия ещё раз нажми «Начать приключение».";return;}
  if(managed!=null){Navigate(3);return;}
  BeginHost(true);
 }
 static string Diagnosis(string log){
  string s=log.ToLowerInvariant();
  if(s.Contains("outofmemoryerror")||s.Contains("could not reserve enough space"))return "Не хватает памяти. Проверь лимит ОЗУ и свободную память Windows.";
  if(s.Contains("failed to bind to port")||s.Contains("address already in use"))return "Адрес недоступен или порт 25565 занят. Проверь Radmin VPN и другие серверы.";
  if(s.Contains("locked by another process")||s.Contains("session.lock"))return "Мир занят. Дождись завершения другого сервера.";
  if(s.Contains("payload may not be larger"))return "Превышен размер пакета. Проверь Packet Fixer у всех игроков и на сервере.";
  if(s.Contains("missing or unsupported mandatory dependencies")||s.Contains("requires mod")||s.Contains("missing mandatory dependencies"))return "Не хватает зависимости мода или не совпадает её версия. Сверь моды сборки.";
  if(s.Contains("duplicate mods"))return "Найдены дубликаты модов. Проверь папку mods.";
  if(s.Contains("incompatible mod set")||s.Contains("incompatible mods found")||s.Contains("mod resolution encountered an incompatible mod set"))return "Конфликт версий Fabric. Открой «Моды → Анализатор» и сверь зависимости с выбранной версией Minecraft.";
  if(s.Contains("invalid dist dedicated_server")||s.Contains("invalid dist dedicated server"))return "Мод пытается загрузить графику на сервере. Проверь «Моды сервера» и исключи клиентские моды интерфейса и графики.";
  if(s.Contains("unsupportedclassversionerror"))return "Версия Java несовместима с одним из модов. Проверь выбранную версию Minecraft и требования мода.";
  if(s.Contains("not white-listed"))return "Сервер отклонил вход. Сверь ник и UUID игрока с белым списком.";
  return "Причину не удалось определить автоматически. Проверь последние строки журнала.";
 }
 static string TailLog(string path){
  try{
   using(var f=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite)){
    f.Position=Math.Max(0,f.Length-262144);
    return new StreamReader(f).ReadToEnd();
   }
  }catch(IOException){return "";}
 }
 void Diagnose(string root,string extra){
  string file=Path.Combine(root,"logs/latest.log");
  string log=TailLog(file);
  string message=Diagnosis(log+"\n"+extra);
  status.Text=message;
  if(root==Client&&File.Exists(file)){
   using(var f=new Form{Text="Диагностика игры",ClientSize=new Size(612,298),Font=Font,BackColor=ink}){
    Txt(f,message,24,17,562,105,12,bright,true);
    Tap(f,"Анализатор",24,136,270,53,()=>{f.Close();BeginInvoke((Action)(()=>{Navigate(2);side.Checked=false;ScanPack(true);}));},true);
    Tap(f,"Причины сбоя",307,136,279,53,()=>{f.Close();BeginInvoke((Action)Workshop);});
    Tap(f,"Версии сборки",24,209,270,50,()=>{f.Close();BeginInvoke((Action)(()=>ToolsFor(packs.Text)));});
    Tap(f,"Открыть журнал",307,209,279,50,()=>Process.Start("notepad.exe","\""+file+"\""));
    Popup(f);
   }
   return;
  }
  if(File.Exists(file)&&CampMessage.Show(this,message+"\n\nОткрыть журнал?","Диагностика Camp",MessageBoxButtons.YesNo)==DialogResult.Yes)
   Process.Start("notepad.exe","\""+file+"\"");
  else if(!File.Exists(file))CampMessage.Show(this,message,"Диагностика Camp");
 }
 int GameRam(string dir){
  int n;string file=Path.Combine(dir,"camp-ram.txt");
  return File.Exists(file)&&int.TryParse(File.ReadAllText(file),out n)&&n>=2&&n<=32?n:SuggestedRam(dir);
 }
 void Settings(){
  string dir=Client;
  using(var f=new Form{Text="Camp   /   Параметры игры",ClientSize=new Size(490,590),BackColor=ink,ForeColor=Color.White,Font=Font,StartPosition=FormStartPosition.CenterParent,FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false}){
   Txt(f,"Память Minecraft   /   "+packs.Text,22,15,450,42,15,Color.White,true);
   var size=Put(f,new NumericUpDown{Minimum=2,Maximum=32,Value=GameRam(dir),BackColor=tile,ForeColor=Color.White},26,76,88,36);
   Txt(f,"ГБ   •   для игры при следующем запуске",125,72,360,35,10,muted);
   int recommended=SuggestedRam(dir);
   Txt(f,"ОЗУ ПК: "+PhysicalGB()+" ГБ   •   потоков: "+Environment.ProcessorCount,24,114,270,60,10,muted);
   Tap(f,"Авто: "+recommended+" ГБ",300,121,165,44,()=>size.Value=recommended);
   Txt(f,"Интерфейс Camp",24,180,246,35,12,bright,true);Tap(f,"Language / 语言",264,176,197,42,()=>LanguageMenu(f));
   var animate=Put(f,new CheckBox{Text="Анимация вкладок, персонажа и обложек",Checked=motion,ForeColor=bright},24,222,445,36);
   var factor=Put(f,new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList},24,270,115,36);
   factor.Items.AddRange(new[]{"100%","110%","125%"});factor.SelectedIndex=zoom>1.2?2:zoom>1?1:0;
   Txt(f,"Масштаб после перезапуска, если окно помещается на экране",153,257,310,60,10,muted);
   Tap(f,"Оформление",243,332,218,43,()=>{f.Close();BeginInvoke((Action)Appearance);});
   Tap(f,"Первые шаги",24,332,200,43,()=>{f.Close();BeginInvoke((Action)FirstSteps);});
   Tap(f,"Очистить кэш",24,522,202,45,CacheTools);Tap(f,"Discord",243,522,218,45,DiscordSettings);
   Tap(f,"Производительность и Java",24,464,437,45,()=>{f.Close();BeginInvoke((Action)Performance);});
   Tap(f,"Диагностика игры",24,396,202,46,()=>Diagnose(dir,""));
   Tap(f,"Сохранить",243,396,218,46,()=>{Directory.CreateDirectory(".camp");File.WriteAllLines(preferences,new[]{factor.Text.TrimEnd('%'),animate.Checked?"motion":"still"});motion=animate.Checked;StartBackground();File.WriteAllText(Path.Combine(dir,"camp-ram.txt"),size.Value.ToString());f.Close();},true);
   Popup(f);
  }
  RefreshHome();
 }
}

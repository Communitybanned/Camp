using System;
using System.IO;
using System.Drawing;
using System.Windows.Forms;
using System.Linq;

partial class Camp {
 Button myMode,friendMode,createHost,joinFriend,hostLog,readTerms;
 Panel setupCard,friendCard,installCard;
 Label setupTitle,setupHint,remoteAddress,installText,worldCaption;
 ProgressBar installProgress;
 static string ModePath(string name){return "Packs/"+name+"/use-friend";}
 bool FriendMode {get{return managed==null&&File.Exists(ModePath(HostPack));}}
 void SwitchMode(bool friend){
  if(managed!=null||backingUp)return;
  string path=ModePath(HostPack);
  if(friend)File.WriteAllText(path,"1");else if(File.Exists(path))File.Delete(path);
  RefreshHome();Probe();
  status.Text=friend?"Сервер друга   /   "+HostPack:"Мой сервер   /   "+HostPack;
 }
 void JoinFriend(){
  if(!FriendMode||backingUp)return;
  if(FriendAddressFor(HostPack)==null){AddressDialog();return;}
  packs.SelectedItem=HostPack;
  if(SoloProfile){status.Text="Для сетевой игры выбери серверную сборку.";return;}
  Adventure();
 }
 void CreateHere(){
  if(managed!=null||backingUp||FriendMode||CanHost(HostPack))return;
  string client="Packs/"+HostPack+"/client";
  if(HasPlan(client)||!Directory.EnumerateFiles(client+"/mods","*.jar").Any()){AutoServer(HostPack);return;}
  packs.SelectedItem=HostPack;Navigate(4);
  status.Text=File.Exists(Origin)?"Вставь код новой раздачи и обнови профиль «"+HostPack+"».":"Вставь код владельца и нажми «Скачать сборку».";
 }
 void Installing(bool show){
  installCard.Visible=show;
  if(show){
   setupCard.Visible=false;friendCard.Visible=false;
   installText.Text="Подготовка файлов сервера…";
   installCard.BringToFront();
   installProgress.Style=ProgressBarStyle.Marquee;
  }else{
   installProgress.Style=ProgressBarStyle.Blocks;
   if(hostPack.SelectedIndex>=0)RefreshControls();
  }
 }
 void BuildModes(Panel host){
  myMode=Tap(host,"Мой сервер",183,6,171,39,()=>SwitchMode(false));
  friendMode=Tap(host,"Сервер друга",361,6,183,39,()=>SwitchMode(true));
  setupCard=Block(host,2,128,769,364,rail,0);
  Txt(setupCard,"СВОЙ МИР",25,17,660,28,10,ember,true);
  setupTitle=Txt(setupCard,"",24,47,725,45,17,bright,true);
  setupHint=Txt(setupCard,"",25,95,714,66,11,muted);
  createHost=Tap(setupCard,"Создать сервер из сборки",24,173,720,54,CreateHere,true);
  Txt(setupCard,"Готовый комплект от автора",25,249,695,30,11,bright,true);
  setupZip=Tap(setupCard,"Сервер из ZIP",24,290,353,47,()=>ImportPack(true,true));
  setupFolder=Tap(setupCard,"Сервер из папки",389,290,355,47,()=>ImportPack(false,true));
  friendCard=Block(host,2,128,769,310,rail,0);
  Txt(friendCard,"СОВМЕСТНАЯ ИГРА",25,19,710,29,10,ember,true);
  Txt(friendCard,"Подключение через Radmin VPN",24,52,730,45,17,bright,true);
  Txt(friendCard,"Подключитесь к одной сети Radmin VPN. Попроси друга запустить сервер и прислать адрес. Мир и сохранения останутся на его компьютере.",25,105,708,75,11,muted);
  joinFriend=Tap(friendCard,"Присоединиться",24,201,446,54,JoinFriend,true);
  setAddress=Tap(friendCard,"Изменить адрес",482,201,261,54,AddressDialog);
  remoteAddress=Txt(host,"",397,74,375,35,11,bright,true);
  installCard=Block(host,2,128,769,364,rail,0);
  Txt(installCard,"Установка сервера",25,59,700,45,18,bright,true);
  installText=Txt(installCard,"",26,118,715,65,11,bright);
  installProgress=Put(installCard,new ProgressBar{MarqueeAnimationSpeed=24},27,195,711,14);
  Txt(installCard,"Не закрывай Camp. После установки откроется выбор мира.",26,230,715,60,11,muted);
  installCard.Visible=false;
 }
 void RefreshModes(bool local,bool active){
  bool friend=FriendMode,setup=!friend&&!local&&!active,ready=!friend&&(active||local);
  myMode.BackColor=friend?tile:hot;friendMode.BackColor=friend?hot:tile;
  myMode.Enabled=friendMode.Enabled=!active&&!backingUp;
  worldCaption.Text=friend?"Адрес сервера":"Мир для запуска";
  hostWorld.Visible=!friend;
  remoteAddress.Visible=friend;
  string ip=friend?FriendAddressFor(HostPack):null;
  remoteAddress.Text=ip==null?"Адрес не указан":ip+":25565";
  joinFriend.Text=ip==null?"Указать адрес друга":"Присоединиться";
  joinFriend.Enabled=setAddress.Enabled=!backingUp;
  setupCard.Visible=setup;friendCard.Visible=friend;
  serverCopyIp.Visible=ready||friend;
  serverCopyIp.Enabled=!friend||ip!=null;
  foreach(Control c in new Control[]{serverFolder,worldButton,vpn,autoCopy,launchServer,stopHost,restartHost,saveHost,command,sendCommand,console,hostLog,readTerms,eulaStatus})c.Visible=ready;
  if(setup){
   string client="Packs/"+HostPack+"/client";
   bool linked=File.Exists(HostPack=="CampFriends"?".camp/friend":"Packs/"+HostPack+"/origin");
   bool plan=HasPlan(client),plain=!plan&&Directory.Exists(client+"/mods")&&!Directory.EnumerateFiles(client+"/mods","*.jar").Any();
   setupTitle.Text=plain?"Сервер без модов":plan?"Сборка готова к установке":"Нужен список серверных модов";
   setupHint.Text=plan||plain?"Camp подготовит Java и Forge"+(plan?", проверит и скопирует серверные моды":"")+". Затем выбери мир и пригласи друзей. Сохранения других игроков не переносятся.":!linked?"Скачай сборку по коду владельца во вкладке «Друзья» и выбери новый профиль. Или установи серверный комплект от автора.":"Попроси владельца сервера заново опубликовать сборку. Обнови профиль по коду и вернись сюда. Если нужны отдельные моды, используй комплект автора.";
   createHost.Text=plan||plain?"Создать сервер из сборки":linked?"Обновить сборку по коду":"Получить сборку по коду";
   createHost.Enabled=setupZip.Enabled=setupFolder.Enabled=!backingUp;
  }
 }
}

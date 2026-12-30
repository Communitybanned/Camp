using System;
using System.IO;
using System.Drawing;
using System.Windows.Forms;
using System.Linq;
using System.Threading.Tasks;
using System.Diagnostics;
using System.Text.RegularExpressions;

partial class Camp {
 void ServerProgress(string message){
  BeginInvoke((Action)(()=>{installText.Text=status.Text=message;console.AppendText("\r\n"+message);}));
 }
 async void AutoServer(string name,string[] selected=null){
  if(managed!=null||backingUp||HostPack!=name)return;
  if(CampMessage.Show(this,"Создать отдельный сервер для «"+name+"»? Camp установит "+ProfileLabel("Packs/"+name+"/client")+" и подготовит новый мир с пустым белым списком. Моды выполняют код на ПК. Продолжай, только если доверяешь сборке.","Установка сервера",MessageBoxButtons.YesNo)!=DialogResult.Yes)return;
  try{
   Installing(true);Enabled=false;console.Clear();status.Text="Подготовка сервера…";
   await Task.Run(()=>SetupServer(name,null,ServerProgress,selected));
   SelectHost(name);
   BeginInvoke((Action)ServerGuide);
  }catch(Exception e){status.Text="Установка не завершена.";CampMessage.Show(this,e.GetBaseException().Message,"Установка сервера");}
  finally{Enabled=true;Installing(false);}
 }
 ComboBox GuideChoice(Form f,ComboBox source,int y,string caption){
  Txt(f,caption,24,y,155,36,11,bright,true);
  var c=Put(f,new CampSelect{AccessibleName=caption,DropDownStyle=ComboBoxStyle.DropDownList,FlatStyle=FlatStyle.Flat,BackColor=tile,ForeColor=Color.White},184,y,442,36);
  c.Items.AddRange(source.Items.Cast<object>().ToArray());
  c.SelectedIndex=source.SelectedIndex;
  return c;
 }
 void NewPlainServer(){
  var platform=ChooseRuntime(null,"Сервер без модов. У всех игроков должны совпадать версии игры и загрузчика.");
  if(platform==null)return;
  string name=NameDialog("Сервер без модов","Мой сервер");
  if(name==null)return;
  CheckPackName(name);
  string dir="Packs/"+name;
  Directory.CreateDirectory(dir+"/client/mods");
  platform.Save(dir+"/client");File.WriteAllText(dir+"/custom","1");
  packs.Items.Add(name);packs.SelectedItem=name;
  SelectHost(name);ServerGuide();
 }
 void ServerGuide(){
  if(FriendMode&&!backingUp)SwitchMode(false);
  if(backingUp){status.Text="Дождись завершения копирования мира.";return;}
  RefreshHome();
  string name=HostPack,client="Packs/"+name+"/client";
  bool active=managed!=null,local=CanHost(name);
  Action next=null;
  using(var f=new Form{Text="Мастер сервера",ClientSize=new Size(650,418),Font=Font,BackColor=ink}){
   Action<Action> go=a=>{next=a;f.Close();};
   string[] steps={"01    Установка","02    Мир и запуск","03    Игроки"};
   for(int i=0;i<3;i++){
    bool current=i==(active?2:local?1:0);
    var bar=Block(f,24+204*i,16,194,41,current?hot:tile,0);
    Txt(bar,steps[i],12,1,178,38,10,current?Color.White:muted,true);
   }
   var choice=GuideChoice(f,hostPack,77,"Сборка");
   choice.Enabled=!active;
   if(!active)choice.Items.Add("+   Новый сервер без модов");
   choice.SelectedIndexChanged+=delegate{if(choice.SelectedIndex==hostPack.Items.Count){go(NewPlainServer);return;}string selected=choice.Text;go(()=>{SelectHost(selected);ServerGuide();});};
   if(active){
    var running=managed;
    bool online=bind!="127.0.0.1";
    var state=Txt(f,"",24,126,602,38,14,bright,true);
    Txt(f,"Если включён белый список, добавь сначала свой ник, затем ники друзей по одному. Ответ сервера появится в консоли.",24,166,602,54,10,muted);
    var input=Put(f,new TextBox{AccessibleName="Ник игрока",Font=new Font("Segoe UI",12),BackColor=ink,ForeColor=bright},24,232,330,32);
    var result=Txt(f,"",24,270,602,26,10,bright);
    var add=Tap(f,"Добавить в белый список",367,225,259,40,()=>{
     string nick=input.Text.Trim();
     if(!Regex.IsMatch(nick,@"\A[A-Za-z0-9_]{1,16}\z")){result.Text="Ник должен содержать 1–16 латинских букв, цифр или _.";return;}
     if(managed!=running||running.HasExited||!readyToJoin||stopping)return;
     SendLine("whitelist add "+nick);result.Text="Запрос отправлен для "+nick+". Проверь ответ в консоли.";input.Clear();
    });
    Txt(f,online?"Друзьям нужна та же сборка и общая сеть Radmin VPN. В игре откройте «Сетевая игра» → «Прямое подключение» и вставьте адрес.":"Сейчас войти можно только с этого ПК. Для игры с друзьями останови сервер и выбери Radmin VPN на шаге 2.",24,297,602,56,10,muted);
    Tap(f,"К консоли",24,359,138,41,()=>f.Close());
    var join=Tap(f,"Войти в мир",172,359,175,41,()=>{
     if(managed!=running||running.HasExited||!readyToJoin||stopping)return;
     f.Close();
     BeginInvoke((Action)(()=>{
      if(managed==running&&readyToJoin&&!stopping){packs.SelectedItem=name;Adventure();}
     }));
    },true);
    var copy=Tap(f,"Скопировать адрес",358,359,268,41,()=>{CopyHostAddress();result.Text=status.Text;},true);
    using(var timer=new Timer{Interval=500}){
     Action update=()=>{
      if(managed!=running){f.Close();return;}
      add.Enabled=readyToJoin&&!stopping;copy.Enabled=online&&add.Enabled;join.Enabled=add.Enabled;
      state.Text=stopping?"Сервер останавливается…":readyToJoin?"Мир готов   •   "+bind+":25565":"Мир загружается. Дождись готовности…";
     };
     timer.Tick+=delegate{update();};update();timer.Start();Popup(f);
    }
    return;
   }
   if(local){
    var world=GuideChoice(f,hostWorld,131,"Мир");
    world.SelectedIndexChanged+=delegate{hostWorld.SelectedItem=world.SelectedItem;};
    var network=Put(f,new CheckBox{Text="Играть с друзьями через Radmin VPN",Checked=vpn.Checked,ForeColor=bright},24,185,375,37);
    Tap(f,"Управление мирами",404,183,222,39,()=>go(Worlds));
    Txt(f,"Для совместной игры войдите в одну сеть Radmin VPN. Без галочки сервер доступен только на этом ПК. При первом запуске мир создастся автоматически.",24,228,602,68,10,muted);
    bool accept=acceptFor!=null;
    Txt(f,accept?"Прочитай EULA Minecraft. Продолжай, только если согласен.":"После запуска мастер поможет добавить игроков.",24,302,602,44,10,bright,true);
    Tap(f,"Читать EULA",24,359,182,41,()=>Process.Start(new ProcessStartInfo("https://aka.ms/MinecraftEULA"){UseShellExecute=true}));
    Tap(f,accept?"Принимаю EULA и запускаю":"Запустить сервер",319,359,307,41,()=>{
     if(network.Checked)Vpn();
     vpn.Checked=network.Checked;
     go(()=>{if(HostPack==name&&(accept||acceptFor==null))BeginHost(false,true);});
    },true).Enabled=world.SelectedIndex>=0;
   }else{
    bool installed=Directory.Exists(client+"/mods");
    bool plain=installed&&!HasPlan(client)&&Directory.GetFiles(client+"/mods","*.jar").Length==0;
    bool automatic=plain||HasPlan(client);
    Txt(f,plain?"Сервер без модов":automatic?"Можно создать сервер автоматически":installed?"Проверь серверные моды":"Сначала установи сборку",24,135,602,44,14,bright,true);
    Txt(f,plain?"Код от друга не нужен. Camp подготовит Java и "+ProfileLabel(client)+" через интернет. Затем выбери мир и включи Radmin VPN, чтобы пригласить друзей.":automatic?"Camp проверит моды, подготовит Java и установит "+ProfileLabel(client)+". Нужен интернет. Создание сервера может занять несколько минут. Мир и список игроков владельца останутся у него.":installed?"Проверь список модов. Camp исключит помеченные клиентские моды. Если автор не указал назначение, сними галочку вручную.":"Установи профиль через «Сборки» или скачай его по коду во вкладке «Друзья». Затем выбери его в мастере.",24,187,602,100,11,muted);
    if(installed){
     Txt(f,plain?"Для обычной игры нажми «Создать без модов». ZIP и папка нужны только для готового серверного комплекта.":"Есть серверный комплект от автора? Выбери ZIP или папку с mods. Обычная клиентская сборка может содержать несовместимые моды.",24,286,602,60,10,muted);
     Tap(f,"Из ZIP",24,359,133,41,()=>go(()=>ImportPack(true,true)));
     Tap(f,"Из папки",167,359,145,41,()=>go(()=>ImportPack(false,true)));
    }
    if(automatic)Tap(f,plain?"Создать без модов":"Создать сервер",331,359,295,41,()=>go(()=>AutoServer(name)),true);
    else if(installed)Tap(f,"Подобрать моды",331,359,295,41,()=>go(()=>ReviewMods(name,true)),true);
    else Tap(f,"Перейти к друзьям",331,359,295,41,()=>go(()=>Navigate(4)),true);
   }
   Popup(f);
  }
  if(next!=null)next();
 }
}

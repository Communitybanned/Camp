using System;
using System.IO;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using System.Linq;
using System.Diagnostics;
using System.Runtime.InteropServices;

partial class Camp {
 static Color ink=Color.FromArgb(16,17,24),rail=Color.FromArgb(23,24,33),tile=Color.FromArgb(32,34,46),muted=Color.FromArgb(168,173,195),hot=Color.FromArgb(247,78,56);
 readonly Panel[] screens=new Panel[5];
 readonly Button[] navigation=new Button[5];
 readonly CheckBox vpn=new CheckBox();
 readonly TextBox filter=new TextBox();
 Button profile,launchServer,serverFolder;
 Label eulaStatus;
 string acceptFor;
 Label headline,summary,modsTotal,shaderTotal,serverInfo,heroVersion,heroTag;
 Panel packList;
 int current;
 [DllImport("user32.dll")]static extern bool ReleaseCapture();
 [DllImport("user32.dll")]static extern IntPtr SendMessage(IntPtr h,int m,int w,int l);
 void DragWindow(object sender,MouseEventArgs e){if(e.Button==MouseButtons.Left){ReleaseCapture();SendMessage(Handle,161,2,0);}}
 static void Round(Control a,int r){
  using(var p=new GraphicsPath()){
   int d=r*2,w=a.Width-1,h=a.Height-1;
   p.AddArc(0,0,d,d,180,90);p.AddArc(w-d,0,d,d,270,90);p.AddArc(w-d,h-d,d,d,0,90);p.AddArc(0,h-d,d,d,90,90);p.CloseFigure();
   a.Region=new Region(p);
  }
 }
 static T Put<T>(Control parent,T child,int x,int y,int w,int h) where T:Control{
  child.SetBounds(x,y,w,h);parent.Controls.Add(child);return child;
 }
 static Panel Block(Control parent,int x,int y,int w,int h,Color bg,int radius=14){
  var box=Put(parent,new Panel{BackColor=bg},x,y,w,h);if(radius>0)Round(box,radius);return box;
 }
 static Label Txt(Control parent,string text,int x,int y,int w,int h,float size,Color color,bool bold=false){
  return Put(parent,new Label{Text=text,Font=new Font("Segoe UI",size,bold?FontStyle.Bold:FontStyle.Regular),BackColor=Color.Transparent,ForeColor=color,TextAlign=ContentAlignment.MiddleLeft,AutoEllipsis=true},x,y,w,h);
 }
 Button Tap(Control parent,string text,int x,int y,int w,int h,Action action,bool primary=false){
  var b=Put(parent,new Button{Text=text,BackColor=primary?hot:tile,ForeColor=Color.White,Font=new Font("Segoe UI",10,FontStyle.Bold),Cursor=Cursors.Hand,FlatStyle=FlatStyle.Flat},x,y,w,h);
  b.FlatAppearance.BorderSize=0;b.FlatAppearance.MouseOverBackColor=primary?Color.Tomato:Color.FromArgb(52,54,71);Round(b,9);
  b.Click+=delegate{try{action();}catch(Exception e){MessageBox.Show(this,e.Message,"Camp");}};
  return b;
 }
 void Navigate(int page){
  current=page;
  for(int i=0;i<screens.Length;i++){
   screens[i].Visible=i==page;navigation[i].BackColor=i==page?Color.FromArgb(63,35,39):rail;
   navigation[i].ForeColor=i==page?Color.FromArgb(255,111,85):muted;
  }
  if(page!=2)side.Checked=false;
  LoadMods();RefreshHome();
 }
 void RefreshHome(){
  if(packs.SelectedIndex<0||profile==null||headline==null)return;
  bool r=packs.Text==Rift;
  profile.Text="  "+packs.Text+"    ▾";
  headline.Text=r?"RIFTBORN":packs.Text;
  heroTag.Text=r?"◆    DARK FANTASY     /     RU":"◆    MINECRAFT JAVA";
  summary.Text=r?"Пепел Иггдрасиля":"Личная сборка";
  heroVersion.Text=r?"1.20.1     •     Forge 47.4.10     •     Сага в 6 актах":"1.20.1     •     Forge     •     Java 17";
  modsTotal.Text=Directory.GetFiles(Path.Combine(Client,"mods"),"*.jar").Length.ToString();
  string shaders=Path.Combine(Client,"shaderpacks");
  shaderTotal.Text=Directory.Exists(shaders)?Directory.GetFiles(shaders,"*.zip").Length.ToString():"0";
  bool ready=File.Exists(server+"/start-server.cmd");
  launchServer.Enabled=serverFolder.Enabled=worldButton.Enabled=ready;
  string eula=Path.Combine(server,"eula.txt");
  acceptFor=ready&&!Accepted(eula)?eula:null;
  launchServer.Text=acceptFor==null?"Запустить сервер":"Принимаю EULA и запускаю";
  eulaStatus.Text=!ready?"Сервер запускает владелец сборки.":acceptFor!=null
   ?"Прочитай соглашение Minecraft. Если согласен, нажми «Принимаю EULA и запускаю».\nCamp сохранит твой выбор для этого сервера."
   :"EULA принята для этого сервера. Для остановки введи stop в консоли сервера.";
  serverInfo.Text=ready?(r?"RIFTBORN RU   /   Forge 47.4.10":"Общий сервер   /   Forge 47.4.22"):"На этом ПК нет файлов сервера";
  if(ready && File.Exists(server+"/server.properties"))serverInfo.Text+="   /   "+WorldName(server);
  if(current==1){
   while(packList.Controls.Count>0)packList.Controls[0].Dispose();
   int y=0;
   foreach(string item in packs.Items){
    string name=item;
    var n=Directory.GetFiles(Path.Combine("Packs",name,"client","mods"),"*.jar").Length;
    var btn=Tap(packList,"    "+name+"      /      Модов: "+n+(name==packs.Text?"        ✓":""),0,y,744,54,()=>{packs.SelectedItem=name;Navigate(0);},name==packs.Text);
    btn.TextAlign=ContentAlignment.MiddleLeft;if(name==packs.Text){btn.BackColor=Color.FromArgb(63,35,39);btn.ForeColor=Color.FromArgb(255,132,110);}y+=63;
   }
  }
 }
 void SetupUi(){
  SuspendLayout();DoubleBuffered=true;AutoScaleMode=AutoScaleMode.None;
  Font=new Font("Segoe UI",10);BackColor=ink;ForeColor=Color.White;
  FormBorderStyle=FormBorderStyle.None;ClientSize=new Size(1040,642);StartPosition=FormStartPosition.CenterScreen;
  Text="Camp   /   Minecraft Java";Round(this,16);MouseDown+=DragWindow;
  var bar=Block(this,0,0,208,642,rail,0);bar.MouseDown+=DragWindow;
  var logo=Block(bar,23,23,39,39,hot,10);
  logo.Paint+=(o,e)=>{e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;e.Graphics.FillPolygon(Brushes.White,new[]{new Point(5,30),new Point(19,6),new Point(33,30),new Point(25,30),new Point(19,19),new Point(13,30)});};
  Txt(bar,"CAMP",71,17,126,47,19,Color.White,true).MouseDown+=DragWindow;
  Txt(bar,"МЕНЮ",26,91,130,21,8,muted,true);
  string[] titles={"Главная","Сборки","Моды","Сервер","Друзья"};
  string[] icons={"\uE80F","\uE8B7","\uE74C","\uE968","\uE716"};
  for(int i=0;i<5;i++){
   int idx=i;
   var b=navigation[i]=Tap(bar,"           "+titles[i],13,124+i*51,182,44,()=>Navigate(idx));
   b.TextAlign=ContentAlignment.MiddleLeft;
   b.Paint+=delegate(object o,PaintEventArgs e){using(var font=new Font("Segoe MDL2 Assets",13))TextRenderer.DrawText(e.Graphics,icons[idx],font,new Point(13,12),b.ForeColor);};
   screens[i]=Block(this,236,78,776,516,ink,0);
  }
  Tap(bar,"Персонаж",17,529,174,48,()=>{Character();LoadMods();RefreshHome();});
  Txt(bar,"CAMP    /    "+Installed.ToString(3),29,592,154,26,8,muted,true);
  Txt(this,"ПРОФИЛЬ",238,20,91,36,8,muted,true).MouseDown+=DragWindow;
  profile=Tap(this,"",327,18,215,39,()=>Navigate(1));
  updateButton=Tap(this,"Проверить обновления",602,18,303,39,UpdateClick);
  Tap(this,"—",920,18,41,38,()=>WindowState=FormWindowState.Minimized);
  var close=Tap(this,"×",968,18,43,38,Close);close.Font=new Font("Segoe UI",16);
  var home=screens[0];
  var cover=Block(home,0,0,776,297,ink,16);
  using(var stream=typeof(Camp).Assembly.GetManifestResourceStream("Hero.png"))
  using(var image=Image.FromStream(stream))cover.BackgroundImage=new Bitmap(image);
  cover.BackgroundImageLayout=ImageLayout.Stretch;
  heroTag=Txt(cover,"",32,30,355,25,9,Color.FromArgb(255,164,125),true);
  headline=Txt(cover,"",26,57,478,76,37,Color.White,true);
  headline.Font=new Font("Segoe UI Black",37);
  summary=Txt(cover,"",32,126,404,35,16,Color.White,true);
  heroVersion=Txt(cover,"",33,164,405,30,10,Color.FromArgb(218,220,236));
  Tap(cover,"▶     Играть",34,218,206,49,LaunchGame,true);
  Tap(cover,"Папка игры",251,218,132,49,()=>Process.Start(Client));
  Txt(home,"Моя сборка",0,315,340,43,15,Color.White,true);
  var modCard=Block(home,0,371,245,137,tile);
  var shaderCard=Block(home,262,371,245,137,tile);
  var friendCard=Block(home,524,371,252,137,tile);
  modsTotal=Txt(modCard,"",19,12,140,62,27,Color.White,true);
  shaderTotal=Txt(shaderCard,"",19,12,140,62,27,Color.White,true);
  Txt(friendCard,"Кооператив",18,16,213,50,16,Color.White,true);
  Txt(modCard,"Моды",21,75,182,38,12,muted,true);
  Txt(shaderCard,"Шейдеры",21,75,185,38,12,muted,true);
  Txt(friendCard,"Обмен сборкой",20,75,195,38,11,muted,true);
  Action<Panel,Action> link=(box,go)=>{
   Txt(box,"↗",box.Width-50,13,39,42,18,Color.Coral,true);
   box.Cursor=Cursors.Hand;box.Click+=delegate{go();};
   foreach(Control c in box.Controls)c.Click+=delegate{go();};
  };
  link(modCard,()=>Navigate(2));link(shaderCard,()=>{string d=Path.Combine(Client,"shaderpacks");Directory.CreateDirectory(d);Process.Start(d);});link(friendCard,()=>Navigate(4));
  for(int i=1;i<5;i++)Txt(screens[i],titles[i],0,0,540,54,23,Color.White,true);
  var lib=screens[1];
  Tap(lib,"+  Создать",0,71,146,43,()=>{Create(false);RefreshHome();});
  Tap(lib,"Из папки",156,71,145,43,()=>{Create(true);RefreshHome();});
  Tap(lib,"Экспорт в ZIP",311,71,164,43,Export);
  Tap(lib,Directory.Exists("Packs/"+Rift)?"RIFTBORN RU":"Установить RIFTBORN",556,71,218,43,InstallRift,true);
  packList=Block(lib,0,139,775,364,ink,0);packList.AutoScroll=true;
  var mp=screens[2];
  count.ForeColor=muted;count.TextAlign=ContentAlignment.MiddleRight;Put(mp,count,490,12,279,32);
  filter.BackColor=tile;filter.ForeColor=Color.White;filter.BorderStyle=BorderStyle.FixedSingle;
  Txt(mp,"Поиск",0,68,72,30,10,muted);Put(mp,filter,74,71,294,30);filter.TextChanged+=delegate{LoadMods();};
  side.Text="Моды сервера";side.Visible=File.Exists("Server/start-server.cmd");Put(mp,side,527,66,235,34);
  mods.BackColor=rail;mods.ForeColor=Color.White;mods.BorderStyle=BorderStyle.None;mods.HorizontalScrollbar=true;
  Put(mp,mods,0,118,774,330);
  Tap(mp,"+ Добавить JAR",0,460,189,44,AddMods,true);
  Tap(mp,"Папка mods",203,460,167,44,()=>Process.Start(Mods));
  Tap(mp,"Обновить",616,460,157,44,()=>{LoadMods();RefreshHome();});
  var host=screens[3];
  var card=Block(host,0,77,773,257,tile);
  serverInfo=Txt(card,"",26,21,685,43,16,Color.White,true);
  Txt(card,"Без VPN сервер доступен на этом ПК по адресу localhost:25565.",28,71,699,38,11,muted);
  vpn.Text="Играть через Radmin VPN";Put(card,vpn,30,121,480,36);
  launchServer=Tap(card,"Запустить сервер",27,181,269,47,StartServer,true);
  serverFolder=Tap(card,"Папка сервера",318,181,180,47,()=>Process.Start(server));
  worldButton=Tap(card,"Управление мирами",510,181,238,47,Worlds);
  eulaStatus=Txt(host,"",1,350,770,67,11,muted);
  Tap(host,"Прочитать EULA  ↗",1,430,200,44,()=>Process.Start(new ProcessStartInfo("https://aka.ms/MinecraftEULA"){UseShellExecute=true}));
  var friends=screens[4];
  Txt(friends,"Получить сборку",0,74,541,40,15,Color.White,true);
  Txt(friends,"Вставь код владельца. Закрой игру перед обновлением CampFriends.",0,118,771,32,11,muted);
  code.UseSystemPasswordChar=true;code.BackColor=tile;code.ForeColor=Color.White;
  if(File.Exists(".camp/friend"))code.Text=File.ReadAllText(".camp/friend");
  Put(friends,code,0,174,355,31);
  Tap(friends,"Вставить код",372,164,148,44,()=>code.Text=Clipboard.GetText());
  Tap(friends,"Обновить CampFriends",533,164,240,44,DownloadPack,true);
  Put(friends,transfer,0,229,773,15);transfer.Visible=false;
  Txt(friends,"Поделиться профилем",0,270,611,45,15,Color.White,true);
  Txt(friends,"Подключись к Radmin VPN. После публикации код скопируется автоматически.",0,321,770,49,11,muted);
  Tap(friends,"Опубликовать",0,396,198,45,Publish,true);
  copyInvite=Tap(friends,"Скопировать код",213,396,200,45,CopyInvite);
  copyInvite.Enabled=false;
  Tap(friends,"Остановить",428,396,157,45,StopShare);
  status.ForeColor=muted;status.Text="Локальный профиль   •   Java 17";Put(this,status,236,597,777,42);
  FormClosing+=delegate(object sender,FormClosingEventArgs e){if(!Enabled)e.Cancel=true;else StopShare();};
  side.CheckedChanged+=delegate{LoadMods();};packs.SelectedIndexChanged+=delegate{LoadMods();RefreshHome();};
  Directory.CreateDirectory("Packs/Survival/client/mods");
  foreach(string p in Directory.GetDirectories("Packs"))if(Directory.Exists(p+"/client/mods"))packs.Items.Add(Path.GetFileName(p));
  packs.SelectedIndex=0;if(packs.Items.Contains(Rift))packs.SelectedItem=Rift;else if(packs.Items.Contains("CampFriends")&&File.Exists(".camp/friend"))packs.SelectedItem="CampFriends";
  Navigate(0);ResumeLayout();
 }
}

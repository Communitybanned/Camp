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
 Button gameOnly;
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
 Form ShareDialog(string pack){
  var f=new Form{Text="Camp — Публикация сборки",FormBorderStyle=FormBorderStyle.None,
   StartPosition=FormStartPosition.CenterParent,ShowInTaskbar=false,BackColor=tile,
   ClientSize=new Size(500,350),AutoScaleMode=AutoScaleMode.None};
  Round(f,17);
  var body=Block(f,1,1,498,348,ink,16);
  var title=Txt(body,"CAMP    /    ДРУЗЬЯ",26,15,398,30,9,hot,true);
  MouseEventHandler drag=delegate(object s,MouseEventArgs e){
   if(e.Button==MouseButtons.Left){ReleaseCapture();SendMessage(f.Handle,161,2,0);}
  };
  title.MouseDown+=drag;body.MouseDown+=drag;
  var close=Tap(body,"×",442,14,32,32,()=>f.DialogResult=DialogResult.Cancel);
  close.AccessibleName="Закрыть";close.TabStop=false;
  Txt(body,"Поделиться сборкой?",24,50,450,42,19,Color.White,true);
  var card=Block(body,26,105,446,72,rail,11);
  Txt(card,pack,16,6,414,32,12,Color.White,true).UseMnemonic=false;
  Txt(card,"Клиент Minecraft   •   Radmin VPN",16,36,414,26,10,muted);
  Txt(body,"Проверь, нет ли личных данных в папке config и скриптах.",26,188,448,46,10,Color.White);
  Txt(body,"После обновления сборку нужно опубликовать заново.",26,234,448,28,10,muted);
  var cancel=Tap(body,"Отмена",146,280,130,44,()=>f.DialogResult=DialogResult.Cancel);
  var share=Tap(body,"Поделиться",288,280,184,44,()=>f.DialogResult=DialogResult.Yes,true);
  cancel.TabIndex=0;share.TabIndex=1;f.CancelButton=cancel;f.ActiveControl=cancel;
  return f;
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
 Panel cover;
 string coverPath;
 void RefreshCover(bool rc){
  string path=Path.Combine(Client,"..","cover.png");
  if(!File.Exists(path)&&rc)path=Path.Combine(Client,"config/fancymenu/slideshows/runecraft_realms/images",SoloProfile?"08_archwood_watchtower.png":"01_thornkeep_at_dusk.png");
  if(!File.Exists(path))path="";
  if(path==coverPath)return;
  Bitmap next=null;
  if(path!=""){
   try{
    using(var src=Image.FromFile(path)){
     next=new Bitmap(776,297);
     using(var g=Graphics.FromImage(next))
     using(var shade=new LinearGradientBrush(new Rectangle(0,0,776,297),Color.FromArgb(240,10,12,22),Color.Transparent,0f)){
      g.InterpolationMode=InterpolationMode.HighQualityBicubic;
      float scale=Math.Max(776f/src.Width,297f/src.Height);
      float w=src.Width*scale,h=src.Height*scale;
      g.DrawImage(src,(776-w)/2,(297-h)/2,w,h);
      shade.Blend=new Blend{Positions=new[]{0f,.4f,.82f,1f},Factors=new[]{0f,.23f,.97f,1f}};
      g.FillRectangle(shade,0,0,776,297);
     }
    }
   }catch(Exception e){
    if(!(e is IOException||e is ArgumentException||e is OutOfMemoryException||e is UnauthorizedAccessException||e is ExternalException))throw;
    if(next!=null)next.Dispose();
    next=null;
   }
  }
  if(next==null){
   using(var stream=typeof(Camp).Assembly.GetManifestResourceStream("Hero.png"))
   using(var image=Image.FromStream(stream))next=new Bitmap(image);
  }
  var previous=cover.BackgroundImage;
  cover.BackgroundImage=next;
  coverPath=path;
  if(previous!=null)previous.Dispose();
 }

 void RefreshHome(){
  if(packs.SelectedIndex<0||profile==null||headline==null)return;
  bool r=packs.Text==Rift,rc=IsRunecraft(Client);
  RefreshCover(rc);
  profile.Text="  "+packs.Text+"    ▾";
  headline.Text=r?"RIFTBORN":packs.Text;
  float titleSize=headline.Text.Length>18?17:headline.Text.Length>11?25:37;
  if(headline.Font.Size!=titleSize){var oldFont=headline.Font;headline.Font=new Font("Segoe UI Black",titleSize);oldFont.Dispose();}
  heroTag.Text=rc?"◆    RUNECRAFT    /    BETA 4":r?"◆    DARK FANTASY     /     RU":"◆    MINECRAFT JAVA";
  summary.Text=rc?(Guest?"Одиночное приключение":"Совместное приключение"):r?"Пепел Иггдрасиля":File.Exists(Origin)?"Сборка друга":"Личная сборка";
  heroVersion.Text=rc?"1.20.1     •     Forge 47.4.29     •     Java 17":r?"1.20.1     •     Forge 47.4.10     •     Сага в 6 актах":"1.20.1     •     Forge     •     Java 17";
  modsTotal.Text=Directory.GetFiles(Path.Combine(Client,"mods"),"*.jar").Length.ToString();
  string shaders=Path.Combine(Client,"shaderpacks");
  shaderTotal.Text=Directory.Exists(shaders)?Directory.GetFiles(shaders,"*.zip").Length.ToString():"0";
  bool ready=!Guest&&File.Exists(server+"/start-server.cmd");
  launchServer.Enabled=serverFolder.Enabled=worldButton.Enabled=ready;
  string eula=Path.Combine(server,"eula.txt");
  acceptFor=ready&&!Accepted(eula)?eula:null;
  launchServer.Text=acceptFor==null?"Запустить сервер":"Принимаю EULA и запускаю";
  eulaStatus.Text=!ready?"Сервер запускает владелец сборки.":acceptFor!=null
   ?"Прочитай соглашение Minecraft. Если согласен, нажми «Принимаю EULA и запускаю».\nCamp сохранит твой выбор для этого сервера."
   :"Мир сохраняется при остановке. Копии хранятся в CampBackups. Без Radmin VPN играть можно только на этом ПК.";
  serverInfo.Text=ready?(r||CustomPack?packs.Text+"   /   Forge "+(rc?"47.4.29":"47.4.10"):"Общий сервер   /   Forge 47.4.22"):"На этом ПК нет файлов сервера";
  if(ready && File.Exists(server+"/server.properties"))serverInfo.Text+="   /   "+WorldName(server);
  side.Visible=ready;
  RefreshControls();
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
  Tap(bar,"Память и журнал",17,473,174,44,Settings);
  Tap(bar,"Персонаж",17,529,174,48,()=>{Character();LoadMods();RefreshHome();});
  Txt(bar,"CAMP    /    "+Installed.ToString(3),29,592,154,26,8,muted,true);
  Txt(this,"ПРОФИЛЬ",238,20,91,36,8,muted,true).MouseDown+=DragWindow;
  profile=Tap(this,"",327,18,215,39,()=>Navigate(1));
  updateButton=Tap(this,"Проверить обновления",602,18,303,39,UpdateClick);
  Tap(this,"—",920,18,41,38,()=>WindowState=FormWindowState.Minimized);
  var close=Tap(this,"×",968,18,43,38,Close);close.Font=new Font("Segoe UI",16);
  var home=screens[0];
  cover=Block(home,0,0,776,297,ink,16);
  cover.Disposed+=delegate{if(cover.BackgroundImage!=null)cover.BackgroundImage.Dispose();};
  cover.BackgroundImageLayout=ImageLayout.Stretch;
  heroTag=Txt(cover,"",32,30,355,25,9,Color.FromArgb(255,164,125),true);
  headline=Txt(cover,"",26,57,478,76,37,Color.White,true);
  headline.Font=new Font("Segoe UI Black",37);
  headline.AutoEllipsis=true;
  summary=Txt(cover,"",32,126,404,35,16,Color.White,true);
  heroVersion=Txt(cover,"",33,164,405,30,10,Color.FromArgb(218,220,236));
  adventure=Tap(cover,"",30,218,235,49,Adventure,true);
  gameOnly=Tap(cover,"Только игра",276,218,139,49,LaunchGame);
  Txt(home,"Моя сборка",0,315,306,43,15,Color.White,true);
  homeVpn=Put(home,new CheckBox{Text="Radmin VPN",ForeColor=muted},427,319,166,35);
  homeVpn.CheckedChanged+=delegate{vpn.Checked=homeVpn.Checked;};
  vpn.CheckedChanged+=delegate{homeVpn.Checked=vpn.Checked;Probe();};
  Tap(home,"Папка игры",604,315,171,42,()=>Process.Start(Client));
  var modCard=Block(home,0,371,245,137,tile);
  var shaderCard=Block(home,262,371,245,137,tile);
  var friendCard=Block(home,524,371,252,137,tile);
  modsTotal=Txt(modCard,"",19,12,140,62,27,Color.White,true);
  shaderTotal=Txt(shaderCard,"",19,12,140,62,27,Color.White,true);
  presence=Txt(friendCard,"Проверка…",15,19,220,43,11,Color.White,true);
  Txt(modCard,"Моды",21,75,182,38,12,muted,true);
  Txt(shaderCard,"Шейдеры",21,75,185,38,12,muted,true);
  addressLabel=Txt(friendCard,"Сервер",16,75,227,38,10,muted,true);
  Action<Panel,Action> link=(box,go)=>{
   Txt(box,"↗",box.Width-50,13,39,42,18,Color.Coral,true);
   box.Cursor=Cursors.Hand;box.Click+=delegate{go();};
   foreach(Control c in box.Controls)c.Click+=delegate{go();};
  };
  link(modCard,()=>Navigate(2));link(shaderCard,()=>{string d=Path.Combine(Client,"shaderpacks");Directory.CreateDirectory(d);Process.Start(d);});link(friendCard,()=>{
   if(!SoloProfile){Navigate(3);return;}
   var saves=Path.Combine(Client,"saves");
   Directory.CreateDirectory(saves);Process.Start(saves);
  });
  for(int i=1;i<5;i++)Txt(screens[i],titles[i],0,0,540,54,23,Color.White,true);
  var lib=screens[1];
  Tap(lib,"+ Создать",0,71,114,43,()=>{Create(false);RefreshHome();});
  Tap(lib,"Из папки",124,71,116,43,()=>ImportPack(false,false));
  Tap(lib,"Из ZIP",250,71,99,43,()=>ImportPack(true,false));
  Tap(lib,"Экспорт ZIP",359,71,147,43,Export);
  Tap(lib,Directory.Exists("Packs/"+Rift)?"RIFTBORN RU":"Установить RIFTBORN",516,71,258,43,InstallRift,true);
  packList=Block(lib,0,139,775,364,ink,0);packList.AutoScroll=true;
  var mp=screens[2];
  count.ForeColor=muted;count.TextAlign=ContentAlignment.MiddleRight;Put(mp,count,490,12,279,32);
  filter.BackColor=tile;filter.ForeColor=Color.White;filter.BorderStyle=BorderStyle.FixedSingle;
  Txt(mp,"Поиск",0,68,72,30,10,muted);Put(mp,filter,74,71,294,30);filter.TextChanged+=delegate{LoadMods();};
  side.Text="Моды сервера";side.Visible=false;Put(mp,side,527,66,235,34);
  mods.BackColor=rail;mods.ForeColor=Color.White;mods.BorderStyle=BorderStyle.None;mods.HorizontalScrollbar=true;
  Put(mp,mods,0,118,774,330);
  Tap(mp,"+ Добавить JAR",0,460,189,44,AddMods,true);
  Tap(mp,"Папка mods",203,460,167,44,()=>Process.Start(Mods));
  Tap(mp,"Обновить",616,460,157,44,()=>{LoadMods();RefreshHome();});
  var host=screens[3];
  BuildHost(host);
  FriendPage(screens[4]);
  status.ForeColor=muted;status.Text="Локальный профиль   •   Java 17";Put(this,status,236,597,777,42);
  SetupCountdown();
  FormClosing+=CloseHost;
  side.CheckedChanged+=delegate{LoadMods();};packs.SelectedIndexChanged+=delegate{side.Checked=false;if(managed==null)console.Text="Здесь появится журнал сервера, запущенного через Camp.";code.Text=File.Exists(Origin)?File.ReadAllText(Origin):"";LoadMods();RefreshHome();Probe();};
  Directory.CreateDirectory("Packs/Survival/client/mods");
  foreach(string p in Directory.GetDirectories("Packs"))if(Directory.Exists(p+"/client/mods"))packs.Items.Add(Path.GetFileName(p));
  packs.SelectedIndex=0;if(packs.Items.Contains(Rift))packs.SelectedItem=Rift;else if(packs.Items.Contains("CampFriends")&&File.Exists(".camp/friend"))packs.SelectedItem="CampFriends";
  Navigate(0);ResumeLayout();
 }
}

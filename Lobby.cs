using System;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using System.Collections.Generic;

partial class Camp {
 const int CW=1080;
 static Color ember=Color.FromArgb(255,176,77);
 Avatar player;
 Label nickPlate;
 Button playerButton;
 PictureBox profileImage;
 Bitmap night,artwork,heroImage;
 Label modCount,shadeCount;
 TextBox librarySearch;
 string cachedPlayer;
 static Bitmap ResourceImage(string name){
  using(var stream=typeof(Camp).Assembly.GetManifestResourceStream(name))
  using(var img=Image.FromStream(stream))return new Bitmap(img);
 }
 static Bitmap CropScene(Image src,Rectangle area,int width,int height,float focus=.5f){
  var output=new Bitmap(width,height);
  using(var g=Graphics.FromImage(output)){
   g.InterpolationMode=InterpolationMode.HighQualityBicubic;
   float ratio=Math.Max(width/(float)area.Width,height/(float)area.Height);
   int w=(int)(width/ratio),h=(int)(height/ratio);
   g.DrawImage(src,new Rectangle(0,0,width,height),area.X+(int)((area.Width-w)*focus),area.Y+(area.Height-h)/2,w,h,GraphicsUnit.Pixel);
  }
  return output;
 }
 Bitmap Landscape(int id,int width,int height){
  int w=artwork.Width/2,h=artwork.Height/2;
  return CropScene(artwork,new Rectangle(id%2*w+3,id/2*h+3,w-6,h-6),width,height);
 }
 Bitmap PackArt(string name,int w,int h){
  string root=Path.Combine("Packs",name),file=Path.Combine(root,"cover.png");
  string custom=CustomCover(name);
  if(File.Exists(custom)){
   try{using(var img=Image.FromFile(custom))return CropScene(img,new Rectangle(Point.Empty,img.Size),w,h);}
   catch(Exception ex){Debug.WriteLine(ex.Message);}
  }
  if(!File.Exists(file)&&name.StartsWith("Runecraft"))
   file=Path.Combine(root,"client/config/fancymenu/slideshows/runecraft_realms/images",name=="Runecraft solo"?"08_archwood_watchtower.png":"01_thornkeep_at_dusk.png");
  if(File.Exists(file)){
   try{using(var img=Image.FromFile(file))return CropScene(img,new Rectangle(Point.Empty,img.Size),w,h);}
   catch(Exception ex){Debug.WriteLine(ex.Message);}
  }
  if(name==Rift)return CropScene(heroImage,new Rectangle(Point.Empty,heroImage.Size),w,h,.96f);
  if(name=="Arcania 2.3")return Landscape(0,w,h);
  if(name=="Survival")return Landscape(2,w,h);
  if(name=="Runecraft solo")return Landscape(1,w,h);
  if(name=="Runecraft server")return Landscape(3,w,h);
  return Landscape(name.Aggregate(0,(v,c)=>(v*31+c)%4),w,h);
 }
 static void StepEdge(Control c,int n){
  int w=c.Width,h=c.Height;
  using(var path=new GraphicsPath()){
   path.AddPolygon(new[]{new Point(n,0),new Point(w-n,0),new Point(w-n,n),new Point(w,n),new Point(w,h-n),new Point(w-n,h-n),new Point(w-n,h),new Point(n,h),new Point(n,h-n),new Point(0,h-n),new Point(0,n),new Point(n,n)});
   var old=c.Region;c.Region=new Region(path);if(old!=null)old.Dispose();
  }
 }
 static void Bevel(Button b){
  StepEdge(b,4);
  b.Paint+=(s,e)=>{
   if(!b.Enabled){
    using(var bg=new SolidBrush(rail))e.Graphics.FillRectangle(bg,b.ClientRectangle);
    TextRenderer.DrawText(e.Graphics,b.Text,b.Font,b.ClientRectangle,Color.FromArgb(141,150,173),rowFlags|TextFormatFlags.HorizontalCenter);
   }
   using(var top=new SolidBrush(Color.FromArgb(40,255,255,255)))
   using(var low=new SolidBrush(Color.FromArgb(65,0,0,0))){
    e.Graphics.FillRectangle(top,4,0,b.Width-8,3);
    e.Graphics.FillRectangle(low,4,b.Height-4,b.Width-8,4);
   }
  };
 }
 static void Border(Panel p,Color color,int width){
  p.Paint+=delegate(object sender,PaintEventArgs e){ControlPaint.DrawBorder(e.Graphics,p.ClientRectangle,color,width,ButtonBorderStyle.Solid,color,width,ButtonBorderStyle.Solid,color,width,ButtonBorderStyle.Solid,color,width,ButtonBorderStyle.Solid);};
 }
 static void ClickArea(Control panel,Action open){
  panel.Cursor=Cursors.Hand;
  EventHandler click=delegate{try{open();}catch(Exception ex){CampMessage.Show(ex.Message,"Camp");}};
  panel.Click+=click;
  foreach(Control child in panel.Controls)child.Click+=click;
 }
 static void AssignArt(PictureBox b,Image next){
  var old=b.Image;b.Image=next;if(old!=null)old.Dispose();
 }
 void OpenWardrobe(){Character();cachedPlayer=null;LoadMods();RefreshHome();}
 void SkinPreview(){
  string path=Client;
  if(cachedPlayer==path)return;
  cachedPlayer=path;
  var pref=Path.Combine(path,"camp-character.txt");
  string[] data=File.Exists(pref)?File.ReadAllLines(pref):new string[0];
  string nick=data.Length>0?data[0]:Tr("Игрок");
  Bitmap skin=null;
  bool slim=false;
  try{
   if(data.Length>0){
    ValidateNick(nick);
    foreach(var kind in new[]{"default","slim"}){
     string file=Path.Combine(path,skinRoot+kind+"/"+nick+".png");
     if(File.Exists(file)){skin=OpenSkin(file);slim=kind=="slim";break;}
    }
    if(skin==null&&data.Length>1&&Path.GetFileName(data[1])==data[1]){
     string file=Path.Combine(closet,data[1]+".png");
     if(File.Exists(file)){skin=OpenSkin(file);slim=File.Exists(file+".slim");}
    }
   }
  }catch(Exception e){Debug.WriteLine(e.Message);}
  if(player.Skin!=null)player.Skin.Dispose();
  player.Skin=skin??Avatar.CampGuest();player.Slim=slim;player.Invalidate();
  nickPlate.Text=nick;playerButton.Text="       "+nick;
  playerButton.Invalidate();
  if(sky==2&&wallpaper=="")UpdateSky();
  AssignArt(profileImage,PackArt(packs.Text,116,76));
 }
 void LobbyShell(){
  night=ResourceImage("CampNight.png");artwork=ResourceImage("CampLandscapes.png");heroImage=ResourceImage("Hero.png");
  var header=Block(this,0,0,CW,64,rail,0);header.MouseDown+=DragWindow;
  var brand=Put(header,new PictureBox{SizeMode=PictureBoxSizeMode.Zoom},16,7,50,50);
  using(var stream=typeof(Camp).Assembly.GetManifestResourceStream("Camp.ico"))
  using(var reader=new BinaryReader(stream)){
   stream.Position=4;int n=reader.ReadUInt16();
   stream.Position=6+(n-1)*16+8;
   int size=reader.ReadInt32();stream.Position=reader.ReadInt32();
   using(var bytes=new MemoryStream(reader.ReadBytes(size)))
   using(var art=Image.FromStream(bytes))brand.Image=new Bitmap(art);
   Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
  }
  var word=Txt(header,"CAMP",71,8,105,47,19,Color.White,true);word.Font=new Font("Segoe UI Black",18);word.MouseDown+=DragWindow;
  string[] tabs={"Лобби","Сборки","Моды","Сервер","Друзья"};
  for(int i=0;i<tabs.Length;i++){
   int idx=i;
   var tab=navigation[i]=Tap(header,tabs[i],182+i*105,8,100,48,()=>Navigate(idx));
   tab.BackColor=rail;tab.Region=null;tab.FlatAppearance.MouseOverBackColor=Color.FromArgb(47,45,59);
   tab.Paint+=(s,e)=>{var state=e.Graphics.Save();e.Graphics.ScaleTransform(zoom,zoom);
    using(var clear=new SolidBrush(tab.BackColor)){e.Graphics.FillRectangle(clear,0,0,100,3);e.Graphics.FillRectangle(clear,0,44,100,4);}
    if(current==idx)using(var pen=new SolidBrush(hot)){e.Graphics.FillRectangle(pen,50-tabWidth/2,44,tabWidth,3);e.Graphics.FillRectangle(pen,46,41,8,4);}e.Graphics.Restore(state);
   };
   screens[i]=i==0?Block(this,0,64,CW,556,ink,0):i==1?Block(this,25,76,1030,539,ink,0):Block(this,152,80,776,516,ink,0);
  }
  playerButton=Tap(header,"",710,12,149,41,OpenWardrobe);Literal(playerButton,"");playerButton.UseMnemonic=false;playerButton.AutoEllipsis=true;
  playerButton.Paint+=(s,e)=>{
   e.Graphics.ScaleTransform(zoom,zoom);
   if(player==null||player.Skin==null)return;
   var g=e.Graphics;g.InterpolationMode=InterpolationMode.NearestNeighbor;g.PixelOffsetMode=PixelOffsetMode.Half;
   foreach(int x in new[]{8,40})g.DrawImage(player.Skin,new Rectangle(10,8,25,25),x,8,8,8,GraphicsUnit.Pixel);
  };
  expand=Tap(header,"⛶",864,12,43,41,ToggleFull);expand.AccessibleName="Полный экран F11";expand.Font=new Font("Segoe UI Symbol",14);
  var settings=Tap(header,"\uE713",915,12,43,41,Settings);settings.Font=new Font("Segoe MDL2 Assets",14);settings.AccessibleName="Настройки Camp";
  Tap(header,"—",974,12,40,41,()=>WindowState=FormWindowState.Minimized).BackColor=rail;
  Tap(header,"×",1020,12,44,41,Close).Font=new Font("Segoe UI",16);
  var foot=Block(this,0,620,CW,56,rail,0);
  Txt(foot,"CAMP    "+Installed.ToString(3),24,9,119,38,9,muted,true);
  status.UseMnemonic=false;status.TextAlign=ContentAlignment.MiddleLeft;status.ForeColor=muted;status.Text="Локальный профиль";Put(foot,status,147,4,444,48);
  bell=Tap(foot,"Уведомления",599,9,175,38,Notices);
  updateButton=Tap(foot,"Проверить обновления",784,9,273,38,UpdateClick);
  var home=screens[0];
  var scene=Block(home,0,0,CW,440,ink,0);
  scene.BackgroundImage=CropScene(night,new Rectangle(Point.Empty,night.Size),CW,440);
  Fireflies(scene);
  var shortcuts=new[]{"Мои моды","Шейдеры","С друзьями"};
  for(int i=0;i<3;i++){
   var card=Block(scene,25,66+i*105,194,88,rail,0);StepEdge(card,5);
   var picture=Landscape(new[]{0,1,3}[i],194,88);
   using(var g=Graphics.FromImage(picture))
   using(var gradient=new LinearGradientBrush(new Rectangle(0,0,194,88),Color.FromArgb(248,9,14,30),Color.FromArgb(75,9,14,30),0f))g.FillRectangle(gradient,0,0,194,88);
   card.BackgroundImage=picture;Border(card,Color.FromArgb(85,101,132),2);
   Txt(card,shortcuts[i],15,13,170,34,13,Color.White,true);
   Txt(card,"›",166,22,22,39,16,ember,true);
   var count=Txt(card,"Обмен сборкой",16,45,165,27,10,Color.FromArgb(234,236,255),true);
   if(i==0){modCount=count;ClickArea(card,()=>Navigate(2));}
   if(i==1){shadeCount=count;ClickArea(card,()=>{var d=Path.Combine(Client,"shaderpacks");Directory.CreateDirectory(d);Process.Start(d);});}
   if(i==2)ClickArea(card,()=>Navigate(4));
   card.Disposed+=delegate{picture.Dispose();};
  }
  player=Put(scene,new Avatar{BackColor=Color.Transparent,Zoom=8.75f,Cursor=Cursors.SizeWE},407,53,266,315);
  int drag=0;
  player.MouseDown+=(o,e)=>{drag=e.X;};
  player.MouseMove+=(o,e)=>{if(e.Button==MouseButtons.Left){player.Angle+=e.X-drag;drag=e.X;player.Invalidate();}};
  nickPlate=Literal(Txt(scene,"",444,22,192,32,12,Color.White,true),"");
  nickPlate.BackColor=Color.FromArgb(175,10,12,24);nickPlate.TextAlign=ContentAlignment.MiddleCenter;nickPlate.UseMnemonic=false;
  var skin=Tap(scene,"Сменить скин",448,372,184,43,OpenWardrobe);
  skin.BackColor=Color.FromArgb(45,76,127);skin.FlatAppearance.MouseOverBackColor=Color.FromArgb(54,99,167);
  var serverCard=Block(scene,812,24,242,80,Color.FromArgb(18,26,44),0);StepEdge(serverCard,5);
  presence=Txt(serverCard,"Проверка…",15,9,215,32,11,Color.White,true);
  addressLabel=Txt(serverCard,"Сервер",15,40,218,28,10,muted);
  ClickArea(serverCard,()=>{if(!SoloProfile)Navigate(3);else{var saves=Path.Combine(Client,"saves");Directory.CreateDirectory(saves);Process.Start(saves);}});
  lobbyCopyIp=Tap(scene,"Копировать адрес",812,110,242,39,CopyServerAddress);
  lobbyCopyInvite=Tap(scene,"Скопировать код",812,156,242,42,CopyInvite,true);
  lobbyCopyInvite.Visible=false;
  lobbyShareName=Txt(scene,"",812,204,242,32,10,Color.White,true);
  lobbyShareName.UseMnemonic=false;lobbyShareName.TextAlign=ContentAlignment.MiddleCenter;
  lobbyShareName.BackColor=Color.FromArgb(18,26,44);lobbyShareName.Visible=false;
  Tap(scene,"Активность и загрузки",812,251,242,44,ActivityCenter);
  Tap(scene,"Мои миры",812,303,242,44,LocalWorlds);
  continueWorld=Tap(scene,"Продолжить",812,355,242,44,()=>LaunchGameAt(null,continueWorld.Tag as string),true);
  var strip=Block(home,0,440,CW,116,ink,0);
  var choice=Block(strip,24,16,383,84,tile,0);StepEdge(choice,5);
  profileImage=Put(choice,new PictureBox{SizeMode=PictureBoxSizeMode.StretchImage},4,4,116,76);
  headline=Literal(Txt(choice,"",135,7,235,38,14,Color.White,true),"");headline.UseMnemonic=false;
  heroVersion=Txt(choice,"",136,43,230,31,9,muted,true);
  ClickArea(choice,()=>Navigate(1));
  profile=Tap(strip,"Папка игры",425,34,130,48,()=>Process.Start(Client));
  homeVpn=Put(strip,new CheckBox{Text="Radmin VPN",ForeColor=muted},575,40,133,36);
  homeVpn.CheckedChanged+=delegate{vpn.Checked=homeVpn.Checked;};
  vpn.CheckedChanged+=delegate{homeVpn.Checked=vpn.Checked;Probe();};
  gameOnly=Tap(strip,"Только игра",710,31,127,54,LaunchGame);
  adventure=Tap(strip,"",849,31,207,54,Adventure,true);
  FormClosed+=delegate{
   if(player.Skin!=null)player.Skin.Dispose();
   if(profileImage.Image!=null)profileImage.Image.Dispose();
   night.Dispose();artwork.Dispose();heroImage.Dispose();scene.BackgroundImage.Dispose();brand.Image.Dispose();
  };
 }
}

using System;
using System.IO;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using System.Linq;
using System.Diagnostics;
using System.Runtime.InteropServices;

partial class Camp {
 static Color ink=Color.FromArgb(16,17,24),rail=Color.FromArgb(23,24,33),tile=Color.FromArgb(32,34,46),muted=Color.FromArgb(168,173,195),hot=Color.FromArgb(227,65,57);
 readonly Panel[] screens=new Panel[5];
 readonly Button[] navigation=new Button[5];
 readonly CheckBox vpn=new CheckBox();
 readonly TextBox filter=new TextBox();
 Button profile,launchServer,serverFolder;
 Label eulaStatus;
 string acceptFor;
 Button gameOnly;
 Label headline,heroVersion;
 Panel packList;
 int current;
 [DllImport("user32.dll")]static extern bool ReleaseCapture();
 [DllImport("user32.dll")]static extern IntPtr SendMessage(IntPtr h,int m,int w,int l);
 void DragWindow(object sender,MouseEventArgs e){if(full)return;if(e.Button==MouseButtons.Left){ReleaseCapture();SendMessage(Handle,161,2,0);}}
 static void Round(Control a,int r){
  using(var p=new GraphicsPath()){
   int d=r*2,w=a.Width-1,h=a.Height-1;
   p.AddArc(0,0,d,d,180,90);p.AddArc(w-d,0,d,d,270,90);p.AddArc(w-d,h-d,d,d,0,90);p.AddArc(0,h-d,d,d,90,90);p.CloseFigure();
   a.Region=new Region(p);
  }
 }
 static T Put<T>(Control parent,T child,int x,int y,int w,int h) where T:Control{
  child.SetBounds(x,y,w,h);parent.Controls.Add(child);BindTranslation(child);return child;
 }
 sealed class SmoothPanel:Panel {
  public SmoothPanel(){DoubleBuffered=true;ResizeRedraw=true;}
 }
 static Panel Block(Control parent,int x,int y,int w,int h,Color bg,int radius=14){
  var box=Put(parent,new SmoothPanel{BackColor=bg},x,y,w,h);if(radius>0)Round(box,radius);return box;
 }
 static Label Txt(Control parent,string text,int x,int y,int w,int h,float size,Color color,bool bold=false){
  return Put(parent,new Label{Text=text,Font=new Font("Segoe UI",size,bold?FontStyle.Bold:FontStyle.Regular),BackColor=Color.Transparent,ForeColor=color,TextAlign=ContentAlignment.MiddleLeft,AutoEllipsis=true},x,y,w,h);
 }
 Button Tap(Control parent,string text,int x,int y,int w,int h,Action action,bool primary=false){
  var b=Put(parent,new Button{Text=text,BackColor=primary?hot:tile,ForeColor=Color.White,Font=new Font("Segoe UI",10,FontStyle.Bold),Cursor=Cursors.Hand,FlatStyle=FlatStyle.Flat},x,y,w,h);
  b.FlatAppearance.BorderSize=0;b.FlatAppearance.MouseOverBackColor=primary?ControlPaint.Light(hot,.15f):Color.FromArgb(52,54,71);Bevel(b);
  b.Click+=delegate{try{if(clicks)System.Media.SystemSounds.Asterisk.Play();action();}catch(Exception e){CampMessage.Show(this,e.Message,"Camp");}};
  return b;
 }
 Form ShareDialog(string pack){
  var f=new Form{Text="Camp — Публикация сборки",FormBorderStyle=FormBorderStyle.None,
   StartPosition=FormStartPosition.CenterParent,ShowInTaskbar=false,BackColor=tile,
   ClientSize=new Size(500,350),AutoScaleMode=AutoScaleMode.None};
  StepEdge(f,7);
  var body=Block(f,1,1,498,348,ink,0);StepEdge(body,7);
  var title=Txt(body,"CAMP    /    ДРУЗЬЯ",26,15,398,30,9,hot,true);
  MouseEventHandler drag=delegate(object s,MouseEventArgs e){
   if(e.Button==MouseButtons.Left){ReleaseCapture();SendMessage(f.Handle,161,2,0);}
  };
  title.MouseDown+=drag;body.MouseDown+=drag;
  var close=Tap(body,"×",442,14,32,32,()=>f.DialogResult=DialogResult.Cancel);
  close.AccessibleName="Закрыть";close.TabStop=false;
  Txt(body,"Поделиться сборкой?",24,50,450,42,19,Color.White,true);
  var card=Block(body,26,105,446,72,rail,0);StepEdge(card,5);
  var cover=PackArt(pack,446,72);Shade(cover,Color.FromArgb(245,13,16,29),Color.FromArgb(68,13,16,29),0);SetArt(card,cover);
  Literal(Txt(card,pack,16,6,414,32,12,Color.White,true),pack).UseMnemonic=false;
  Txt(card,"Клиент Minecraft   •   Radmin VPN",16,36,414,26,10,muted);
  Txt(body,"Проверь, нет ли личных данных в папке config и скриптах.",26,188,448,46,10,Color.White);
  Txt(body,"После обновления сборку нужно опубликовать заново.",26,234,448,28,10,muted);
  var cancel=Tap(body,"Отмена",146,280,130,44,()=>f.DialogResult=DialogResult.Cancel);
  var share=Tap(body,"Поделиться",288,280,184,44,()=>f.DialogResult=DialogResult.Yes,true);
  cancel.TabIndex=0;share.TabIndex=1;f.CancelButton=cancel;f.ActiveControl=cancel;
  return f;
 }

 bool choosingMods;
 bool switching;
 void Navigate(int page){
  if(switching)return;
  switching=true;
  bool paint=Visible&&IsHandleCreated;
  if(paint)SendMessage(Handle,11,0,0);
  try{EndSlide();int before=current;SwitchPage(page);Transition(page,before);}
  finally{
   switching=false;
   if(paint){SendMessage(Handle,11,1,0);Invalidate(true);}
  }
 }
 void SwitchPage(int page){
  choosingMods=page==1&&current==2;
  current=page;
  for(int i=0;i<screens.Length;i++){
   screens[i].Visible=i==page;navigation[i].BackColor=i==page?Tint(hot):rail;
   navigation[i].ForeColor=i==page?ember:muted;
  }
  if(page!=2)side.Checked=false;
  if(page==1)ShowPacks();
  if(page==2){side.Visible=CanHost(packs.Text);LoadMods();ScanPack(false);}
  if(page==3)RefreshServerChoices();
  if(page==0||page==3||page==4)RefreshControls();
  if(page==4)ChooseShare();
  RefreshPosters();
 }

 void RefreshHome(){
  if(packs.SelectedIndex<0||profile==null||headline==null)return;
  bool r=packs.Text==Rift,rc=IsRunecraft(Client);
  headline.Text=packs.Text;
  try{heroVersion.Text=ProfileLabel(Client)+"    ▾";}catch(IOException){heroVersion.Text="Проверь версию";}
  modCount.Text="Установлено: "+Directory.GetFiles(Path.Combine(Client,"mods"),"*.jar").Length;
  string shaders=Path.Combine(Client,"shaderpacks");
  shadeCount.Text="В папке: "+(Directory.Exists(shaders)?Directory.GetFiles(shaders,"*.zip").Length:0);
  SkinPreview();LastSave();
  side.Visible=CanHost(packs.Text);
  RefreshServerChoices();
  RefreshControls();
  if(current==1&&!openingCard)ShowPacks();
  if(current==4)ChooseShare();
  RefreshPosters();
 }
 void SetupUi(){
  SuspendLayout();DoubleBuffered=true;AutoScaleMode=AutoScaleMode.None;
  Font=new Font("Segoe UI",10);BackColor=ink;ForeColor=Color.White;
  FormBorderStyle=FormBorderStyle.None;ClientSize=new Size(CW,676);StartPosition=FormStartPosition.CenterScreen;
  Text="Camp   /   Minecraft Java";Round(this,16);MouseDown+=DragWindow;
  LobbyShell();
  for(int i=2;i<5;i++)Txt(screens[i],new[]{"","","Список модов","Запуск","Обмен сборками"}[i],0,0,i==3?180:540,54,23,Color.White,true);
  BuildLibrary(screens[1]);
  var mp=screens[2];
  count.ForeColor=muted;count.TextAlign=ContentAlignment.MiddleRight;Put(mp,count,490,12,279,32);
  filter.BackColor=tile;filter.ForeColor=Color.White;filter.BorderStyle=BorderStyle.FixedSingle;
  Txt(mp,"Поиск",0,68,72,30,10,muted);Put(mp,filter,74,71,294,30);filter.TextChanged+=delegate{LoadMods();};
  Tap(mp,"Каталог",380,62,136,42,()=>{if(side.Checked)Catalog();else Market();},true);
  side.Text="Моды сервера";side.Visible=false;Put(mp,side,527,66,235,34);
  mods.BackColor=rail;mods.ForeColor=Color.White;mods.BorderStyle=BorderStyle.None;mods.HorizontalScrollbar=true;
  Put(mp,mods,0,118,774,330);
  Tap(mp,"+ Добавить JAR",0,460,189,44,AddMods,true);
  Tap(mp,"Папка mods",203,460,167,44,()=>Process.Start(Mods));
  analysis=Tap(mp,"Анализатор",382,460,220,44,()=>ScanPack(true));
  Tap(mp,"Менеджер",251,7,206,43,FileManager);
  Tap(mp,"Обновить",616,460,157,44,()=>{LoadMods();RefreshHome();ScanPack(true);});
  var host=screens[3];
  BuildHost(host);
  FriendPage(screens[4]);

  StylePages();
  SetupCountdown();
  FormClosing+=CloseHost;
  side.CheckedChanged+=delegate{if(!switching)LoadMods();};packs.SelectedIndexChanged+=delegate{side.Checked=false;if(managed==null)console.Text=Tr("Здесь появится журнал сервера, запущенного через Camp.");code.Text=File.Exists(Origin)?File.ReadAllText(Origin):"";LoadMods();RefreshHome();Probe();};
  Directory.CreateDirectory("Packs");
  if(!Directory.GetDirectories("Packs").Any(p=>Directory.Exists(p+"/client/mods")))Directory.CreateDirectory("Packs/Survival/client/mods");
  foreach(string p in Directory.GetDirectories("Packs"))if(Directory.Exists(p+"/client/mods"))packs.Items.Add(Path.GetFileName(p));
  string recent="";
  try{if(File.Exists(".camp/last-profile.txt"))recent=File.ReadAllText(".camp/last-profile.txt");}
  catch(IOException){}catch(UnauthorizedAccessException){}
  packs.SelectedItem=packs.Items.Contains(recent)?recent:packs.Items.Contains(Rift)?Rift:
   packs.Items.Contains("CampFriends")&&File.Exists(".camp/friend")?"CampFriends":packs.Items[0];
  FormClosed+=delegate{
   if(packs.SelectedIndex<0)return;
   try{Directory.CreateDirectory(".camp");File.WriteAllText(".camp/last-profile.txt",packs.Text);}
   catch(IOException){}catch(UnauthorizedAccessException){}
  };
  WatchMods();AnimateTabs();Navigate(0);ResumeLayout();DisplaySetup();ApplyStudio();StartBackground();FormClosed+=delegate{StopBackground();};
 }
}

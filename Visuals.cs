using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Windows.Forms;
using System.Collections.Generic;
partial class Camp {
 static readonly string[] palettes={"Костёр","Север","Изумруд","Аметист"};
 static readonly Color[] accents={Color.FromArgb(227,65,57),Color.FromArgb(38,105,205),Color.FromArgb(12,126,101),Color.FromArgb(134,74,201)};
 static readonly Color[] lights={Color.FromArgb(255,176,77),Color.FromArgb(94,205,255),Color.FromArgb(100,233,175),Color.FromArgb(212,158,255)};
 int palette,sky;
 Panel scenery;
 Button bell,expand;
 bool full;
 Rectangle windowBox;
 float normalZoom;
 readonly Dictionary<Control,Point> origins=new Dictionary<Control,Point>();
 readonly Timer glide=new Timer{Interval=16};
 int shift;
 Panel sliding;
 const string visualFile=".camp/appearance.txt";
 void ReadVisuals(){
  try{
   var data=File.ReadAllLines(visualFile);
   palette=Math.Max(0,Array.IndexOf(palettes,data.FirstOrDefault()));
   sky=Array.IndexOf(new[]{"night","land","cover"},data.LastOrDefault());
   if(sky<0)sky=0;
  }catch(IOException){}catch(UnauthorizedAccessException){}
  ReadStudio();hot=customAccent??accents[palette];ember=customAccent.HasValue?ControlPaint.Light(hot,.65f):lights[palette];
 }
 static Color Tint(Color c){return Color.FromArgb(20+c.R/6,20+c.G/6,29+c.B/6);}
 void ApplyPalette(Control parent,Color old,Color oldLight){
  foreach(Control c in parent.Controls){
   if(c.BackColor==old)c.BackColor=hot;
   if(c.BackColor==Color.FromArgb(52,36,43)||c.BackColor==Tint(old))c.BackColor=Tint(hot);
   if(c.ForeColor==oldLight)c.ForeColor=ember;
   var b=c as Button;
   if(b!=null&&b.BackColor==hot)b.FlatAppearance.MouseOverBackColor=ControlPaint.Light(hot,.15f);
   var check=c as CheckBox;
   if(check!=null)check.FlatAppearance.CheckedBackColor=hot;
   ApplyPalette(c,old,oldLight);
  }
 }
 void Appearance(){
  using(var f=new Form{Text="Оформление",ClientSize=new Size(604,558),Font=Font,BackColor=ink}){
   int selected=palette;string file=wallpaper;Color? accent=customAccent;
   var label=Txt(f,"Цвет акцента   /   "+palettes[selected],25,12,550,48,15,bright,true);
   for(int i=0;i<4;i++){
    int j=i;
    var b=Tap(f,palettes[i],24+i*140,68,132,52,()=>{selected=j;accent=null;label.Text="Цвет акцента   /   "+palettes[j];label.ForeColor=lights[j];});
    b.BackColor=accents[i];b.FlatAppearance.MouseOverBackColor=ControlPaint.Light(b.BackColor,.15f);
   }
   Txt(f,"Фон лобби",25,135,540,36,12,bright,true);
   var list=Put(f,new CampSelect{DropDownStyle=ComboBoxStyle.DropDownList,FlatStyle=FlatStyle.Flat,BackColor=tile,ForeColor=bright},25,179,550,35);
   list.Items.AddRange(new[]{"Ночной лагерь","Горный пейзаж","Обложка выбранной сборки"});list.SelectedIndex=sky;
   Txt(f,"Анимацию можно отключить в параметрах игры. Полный экран — F11.",25,218,550,52,10,muted);
   var custom=Tap(f,file==""?"Фото или видео":"Заменить фон",24,274,192,42,delegate{});
   custom.Click+=delegate{
    using(var d=new OpenFileDialog{Filter="Фон|*.jpg;*.jpeg;*.bmp;*.png;*.mp4;*.wmv"})if(d.ShowDialog(f)==DialogResult.OK){file=d.FileName;custom.Text=Path.GetFileName(file);}
   };
   Tap(f,"Сброс фона",225,274,150,42,()=>{file="";custom.Text="Фото или видео";});
   list.SelectedIndexChanged+=delegate{file="";custom.Text="Фото или видео";};
   Tap(f,"Свой цвет",383,274,195,42,()=>{using(var c=new ColorDialog{Color=accent??accents[selected],FullOpen=true})if(c.ShowDialog(f)==DialogResult.OK){accent=c.Color;label.Text="Свой цвет";label.ForeColor=c.Color;}});
   var audio=Put(f,new CheckBox{Text="Звуки кнопок",ForeColor=bright,Checked=clicks},24,328,185,39);
   var flip=Put(f,new CheckBox{Text="Сменить стороны",ForeColor=bright,Checked=mirror},211,328,184,39);
   var suit=Put(f,new CheckBox{Text="Примерка брони",ForeColor=bright,Checked=armor},400,328,180,39);
   Txt(f,"Непрозрачность окна, %",24,383,280,35,11,bright);
   var alpha=Put(f,new NumericUpDown{Minimum=80,Maximum=100,Value=opacityValue},310,383,110,35);
   Txt(f,"Видео воспроизводится без звука. Броня видна только в лобби.",24,425,554,44,10,muted);
   Tap(f,"Применить",25,486,550,48,()=>{
    Directory.CreateDirectory(".camp");
    File.WriteAllLines(visualFile,new[]{palettes[selected],new[]{"night","land","cover"}[list.SelectedIndex]});
    File.WriteAllLines(studio,new[]{audio.Checked?"yes":"no",flip.Checked?"yes":"no",suit.Checked?"yes":"no",alpha.Value.ToString(),file,accent.HasValue?accent.Value.ToArgb().ToString():""});customAccent=null;
    var old=hot;var oldLight=ember;ReadVisuals();ApplyPalette(this,old,oldLight);
    navigation[current].ForeColor=ember;libraryKey=null;ApplyStudio();UpdateSky();RefreshHome();StartBackground();Invalidate(true);f.Close();
   },true);
   Popup(f);
  }
 }
 void UpdateSky(){
  if(scenery==null||packs.SelectedIndex<0)return;
  var img=sky==2?PackArt(packs.Text,CW,440):sky==1?Landscape(2,CW,440):CropScene(night,new Rectangle(Point.Empty,night.Size),CW,440);
  if(sky!=0)Shade(img,Color.FromArgb(135,9,12,27),Color.FromArgb(80,9,12,27),90);
  var old=scenery.BackgroundImage;scenery.BackgroundImage=img;if(old!=null)old.Dispose();
 }
 void Fireflies(Panel scene){
  scenery=scene;double t=0;
  var timer=new Timer{Interval=50};
  scene.Paint+=(s,e)=>{
   if(!motion||current!=0)return;
   for(int i=0;i<46;i++){
    int x=(int)((i*173+18*Math.Sin(t*.4+i)+CW)%CW),y=440-(int)((i*79+t*(7+i%9))%440);
    int alpha=(int)(85+70*Math.Sin(t*1.6+i));
    using(var glow=new SolidBrush(Color.FromArgb(alpha/5,ember)))
    using(var spark=new SolidBrush(Color.FromArgb(alpha,ember))){
     e.Graphics.FillEllipse(glow,Px(x-3),Px(y-3),Px(9),Px(9));
     e.Graphics.FillRectangle(spark,Px(x),Px(y),Px(2+i%2),Px(2+i%2));
    }
   }
  };
  timer.Tick+=delegate{if(motion&&Visible&&Enabled&&current==0&&WindowState!=FormWindowState.Minimized){t+=.05;scene.Invalidate();}};
  timer.Start();Disposed+=delegate{timer.Dispose();glide.Dispose();};
  glide.Tick+=delegate{shift=shift*2/3;if(sliding!=null)sliding.Left=slideEnd+shift;if(shift==0)glide.Stop();};
 }
 int slideEnd;
 void EndSlide(){glide.Stop();if(sliding!=null)sliding.Left=slideEnd;sliding=null;}
 void Transition(int page,int previous){
  if(!motion||!Visible||previous==page)return;
  sliding=screens[page];slideEnd=sliding.Left;shift=Px(14)*(page>previous?1:-1);
  sliding.Left+=shift;glide.Start();
 }
 void ToggleFull(){
  if(WindowState!=FormWindowState.Normal||!Enabled)return;
  EndSlide();
  var area=Screen.FromControl(this).Bounds;
  SuspendLayout();
  try{
   if(!full){
    windowBox=Bounds;normalZoom=zoom;origins.Clear();
    foreach(Control c in Controls)origins[c]=c.Location;
    var edge=Region;Region=null;if(edge!=null)edge.Dispose();Bounds=area;full=true;
    float target=Math.Min(area.Width/1080f,area.Height/676f);
    zoom=target/normalZoom;
    foreach(Control c in Controls)ScaleTree(c,false);
    zoom=target;
    int x=(Width-Px(1080))/2,y=(Height-Px(676))/2;
    foreach(Control c in Controls)c.Location=new Point(c.Left+x,c.Top+y);
    BackgroundImageLayout=ImageLayout.Stretch;
    var bg=CropScene(night,new Rectangle(Point.Empty,night.Size),1080,676);
    Shade(bg,Color.FromArgb(205,7,9,21),Color.FromArgb(215,7,9,21),90);BackgroundImage=bg;
   }else{
    var bg=BackgroundImage;BackgroundImage=null;if(bg!=null)bg.Dispose();
    zoom=normalZoom/zoom;
    foreach(Control c in Controls){ScaleTree(c,false);if(origins.ContainsKey(c))c.Location=origins[c];}
    zoom=normalZoom;Bounds=windowBox;Round(this,16);full=false;
   }
   libraryKey=null;if(current==1)ShowPacks();
   player.Zoom=8.75f*zoom;
   expand.Text=full?"↙":"⛶";
  }finally{ResumeLayout();Invalidate(true);}
 }
 protected override bool ProcessCmdKey(ref Message msg,Keys key){
  if(key==Keys.F11||(full&&key==Keys.Escape)){ToggleFull();return true;}
  return base.ProcessCmdKey(ref msg,key);
 }
 const string history=".camp/releases.log";
 void VersionNotice(){
  try{
   Directory.CreateDirectory(".camp");
   var old=File.Exists(history)?File.ReadAllLines(history):new string[0];
   string version="Camp "+Installed.ToString(3);
   if(old.Length==0||!old[0].EndsWith(" • "+version)){
    File.WriteAllLines(history,new[]{DateTime.Now.ToString("dd.MM.yyyy HH:mm")+" • "+version}.Concat(old.Take(49)));
    RecordActivity(version+" • первый запуск версии");
   }
  }catch(IOException){}catch(UnauthorizedAccessException){}
 }
 void Notices(){
  using(var f=new Form{Text="Центр уведомлений",Font=Font,BackColor=ink,ClientSize=new Size(650,480)}){
   Txt(f,"События",24,12,600,42,15,bright,true);
   var feed=Put(f,new ListBox{HorizontalScrollbar=true,IntegralHeight=false,BackColor=rail,ForeColor=bright,BorderStyle=BorderStyle.None},24,61,602,185);
   feed.Items.AddRange(File.Exists(eventsFile)?File.ReadAllLines(eventsFile):new[]{"Новых событий нет"});
   Txt(f,"История версий на этом ПК",24,257,600,42,14,bright,true);
   var versions=Put(f,new ListBox{IntegralHeight=false,BackColor=rail,ForeColor=bright,BorderStyle=BorderStyle.None},24,308,602,90);
   if(File.Exists(history))versions.Items.AddRange(File.ReadAllLines(history));
   Tap(f,"Загрузки и обновления",24,418,602,43,()=>{f.Close();BeginInvoke((Action)ActivityCenter);},true);
   bell.Text="Уведомления";Popup(f);
  }
 }
}
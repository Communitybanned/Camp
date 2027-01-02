using System;
using System.IO;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;

partial class Camp {
 static readonly Color frameLine=Color.FromArgb(61,67,86),bright=Color.FromArgb(241,244,251);
 static readonly Color fieldInk=Color.FromArgb(26,30,43);
 const TextFormatFlags rowFlags=TextFormatFlags.NoPrefix|TextFormatFlags.SingleLine|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis;
 class CampSelect:ComboBox {
  public CampSelect(){
   DrawMode=DrawMode.OwnerDrawFixed;ItemHeight=26;
   FlatStyle=FlatStyle.Flat;BackColor=tile;ForeColor=bright;
   DropDownStyle=ComboBoxStyle.DropDownList;MaxDropDownItems=10;
  }
  protected override void OnDrawItem(DrawItemEventArgs e){
   bool sel=(e.State&DrawItemState.Selected)!=0&&(e.State&DrawItemState.ComboBoxEdit)==0;
   using(var fill=new SolidBrush(sel?Color.FromArgb(96,49,59):tile))e.Graphics.FillRectangle(fill,e.Bounds);
   if(e.Index>=0&&e.Index<Items.Count){
    var r=e.Bounds;r.Inflate(-8,0);
    TextRenderer.DrawText(e.Graphics,GetItemText(Items[e.Index]),Font,r,Enabled?bright:muted,rowFlags);
   }
  }
  protected override void WndProc(ref Message m){
   base.WndProc(ref m);
   if((m.Msg==15||m.Msg==791||m.Msg==792)&&IsHandleCreated&&Width>30){
    using(var g=m.Msg!=15&&m.WParam!=IntPtr.Zero?Graphics.FromHdc(m.WParam):Graphics.FromHwnd(Handle)){
     int w=ClientSize.Width,h=ClientSize.Height;
     using(var b=new SolidBrush(tile))g.FillRectangle(b,w-24,0,24,h);
     using(var p=new Pen(Enabled?ember:muted,2))g.DrawLines(p,new[]{new Point(w-18,h/2-2),new Point(w-14,h/2+2),new Point(w-10,h/2-2)});
     var edge=Focused?ember:frameLine;
     ControlPaint.DrawBorder(g,ClientRectangle,edge,ButtonBorderStyle.Solid);
     ControlPaint.DrawBorder(g,new Rectangle(1,1,w-2,h-2),edge,ButtonBorderStyle.Solid);
    }
   }
  }
 }
 static void DressFields(Control parent){
  foreach(Control c in parent.Controls){
   if(c is TextBox){
    var t=(TextBox)c;
    if(!t.Multiline){
     t.AutoSize=false;t.BorderStyle=BorderStyle.None;t.BackColor=tile;t.ForeColor=bright;
     int x=t.Left,y=t.Top,w=t.Width,h=t.Height;
     t.SetBounds(x+10,y+(h-t.Font.Height)/2,w-20,t.Font.Height+1);
     Rectangle border=new Rectangle(x,y-2,w,h+4);
     t.LocationChanged+=delegate{border=new Rectangle(t.Left-10,t.Top-(h-t.Font.Height)/2-2,t.Width+20,Math.Max(t.Height+6,h+4));};
     t.SizeChanged+=delegate{border.Width=t.Width+20;border.Height=Math.Max(t.Height+6,h+4);};
     parent.Paint+=(s,e)=>{if(!t.Visible)return;
      using(var b=new SolidBrush(tile))e.Graphics.FillRectangle(b,border);
      ControlPaint.DrawBorder(e.Graphics,border,t.Focused?ember:frameLine,ButtonBorderStyle.Solid);
     };
     t.VisibleChanged+=delegate{parent.Invalidate(border);};
     t.GotFocus+=delegate{parent.Invalidate(border);};t.LostFocus+=delegate{parent.Invalidate(border);};
    }
   }else if(c is CheckBox){
    CheckBox box=(CheckBox)c;box.FlatStyle=FlatStyle.Flat;box.ForeColor=bright;box.Cursor=Cursors.Hand;
    box.FlatAppearance.CheckedBackColor=hot;box.FlatAppearance.BorderColor=muted;
   }else if(c is NumericUpDown){
    var n=(NumericUpDown)c;n.BackColor=tile;n.ForeColor=bright;n.BorderStyle=BorderStyle.FixedSingle;
   }else if(c is Panel)DressFields(c);
  }
 }
 static void DrawRows(ListBox list,bool jar){
  list.DrawMode=DrawMode.OwnerDrawFixed;list.ItemHeight=jar?36:38;list.IntegralHeight=false;
  list.DrawItem+=(s,e)=>{
   if(e.Index<0||e.Index>=list.Items.Count)return;
   var r=e.Bounds;bool sel=(e.State&DrawItemState.Selected)!=0;
   using(var b=new SolidBrush(sel?Tint(hot):e.Index%2==0?tile:rail))e.Graphics.FillRectangle(b,r);
   if(sel)using(var b=new SolidBrush(hot))e.Graphics.FillRectangle(b,r.Left,r.Top,4,r.Height);
   int pad=jar?64:13;
   if(jar){
    var tag=new Rectangle(r.Left+12,r.Top+7,41,22);
    using(var b=new SolidBrush(Color.FromArgb(70,54,46)))e.Graphics.FillRectangle(b,tag);
    using(var f=new Font("Consolas",9,FontStyle.Bold))TextRenderer.DrawText(e.Graphics,"JAR",f,tag,ember,rowFlags|TextFormatFlags.HorizontalCenter);
   }
   TextRenderer.DrawText(e.Graphics,list.Items[e.Index].ToString(),list.Font,new Rectangle(r.Left+pad,r.Top,r.Width-pad-10,r.Height),bright,rowFlags);
  };
 }
 static void Shade(Bitmap image,Color first,Color last,float angle){
  using(var g=Graphics.FromImage(image))
  using(var b=new LinearGradientBrush(new Rectangle(Point.Empty,image.Size),first,last,angle))g.FillRectangle(b,0,0,image.Width,image.Height);
 }
 static void SetArt(Control c,Bitmap img){
  var old=c.BackgroundImage;c.BackgroundImage=img;
  if(old!=null)old.Dispose();else c.Disposed+=delegate{if(c.BackgroundImage!=null)c.BackgroundImage.Dispose();};
 }
 readonly Label[] railName=new Label[5],railDetail=new Label[5];
 void StylePages(){
  for(int i=2;i<=4;i++){
   int idx=i;
   var poster=Block(screens[i].Parent,0,0,240,516,rail,0);
   poster.Location=new Point(24,81);poster.Visible=false;
   screens[i].VisibleChanged+=delegate{poster.Visible=screens[idx].Visible;};
   StepEdge(poster,7);
   var pic=Landscape(new[]{0,0,0,1,3}[i],240,516);
   Shade(pic,Color.FromArgb(190,11,15,32),Color.FromArgb(0,11,15,32),90);
   using(var g=Graphics.FromImage(pic))
   using(var grad=new LinearGradientBrush(new Rectangle(0,226,240,291),Color.Transparent,Color.FromArgb(255,12,16,30),90f))g.FillRectangle(grad,0,227,240,289);
   SetArt(poster,pic);
   Txt(poster,new[]{"","","ИНВЕНТАРЬ","СВОЙ МИР","КООПЕРАТИВ"}[i],17,16,205,27,9,ember,true);
   Txt(poster,new[]{"","","Моды","Сервер","Друзья"}[i],15,40,212,51,23,Color.White,true);
   Txt(poster,i==2?"ПРОФИЛЬ":i==3?"СБОРКА СЕРВЕРА":"ДЛЯ ДРУЗЕЙ",17,337,205,27,9,ember,true);
   railName[i]=Txt(poster,"",15,365,212,35,13,Color.White,true);Literal(railName[i],"");railName[i].UseMnemonic=false;
   railDetail[i]=Txt(poster,"",16,403,210,35,10,bright);railDetail[i].UseMnemonic=false;
   if(i==3)Tap(poster,"Инструменты",16,275,208,44,ServerTools);
   if(i==3)Tap(poster,"Мастер сервера",16,453,208,44,ServerGuide,true);
   else Tap(poster,i==2?"Выбрать сборку":"К сборкам",16,453,208,44,()=>Navigate(1));
   screens[i].Left=282;
   DressFields(screens[i]);
  }
  hostWorld.SelectedIndexChanged+=delegate{RefreshPosters();};
  sharedPack.SelectedIndexChanged+=delegate{RefreshPosters();};
  count.TextChanged+=delegate{RefreshPosters();};
  DrawRows(mods,true);
  DressFields(screens[0]);DressFields(screens[1]);
  var banner=Landscape(2,297,51);Shade(banner,Color.FromArgb(250,16,17,24),Color.FromArgb(45,16,17,24),0);
  var title=screens[1].Controls.OfType<Label>().First(c=>c.Text==Tr("Библиотека"));
  title.Text="  Библиотека";StepEdge(title,5);SetArt(title,banner);
 }
 string[] shownCover=new string[5];
 void UpdatePoster(int i,string name){
  if(string.IsNullOrEmpty(name)||shownCover[i]==name)return;
  var pic=PackArt(name,240,516);
  Shade(pic,Color.FromArgb(190,11,15,32),Color.FromArgb(0,11,15,32),90);
  using(var g=Graphics.FromImage(pic))
  using(var grad=new LinearGradientBrush(new Rectangle(0,226,240,291),Color.Transparent,Color.FromArgb(255,12,16,30),90f))g.FillRectangle(grad,0,227,240,289);
  SetArt(railName[i].Parent,pic);shownCover[i]=name;
 }
 void RefreshPosters(){
  if(railName[4]==null||packs.SelectedIndex<0)return;
  UpdatePoster(2,packs.Text);UpdatePoster(3,HostPack);
  railName[2].Text=packs.Text;railDetail[2].Text=side.Checked?"Серверные моды":"Клиентские моды";
  railName[3].Text=HostPack;railDetail[3].Text=FriendMode?"Сервер друга":CanHost(HostPack)?"Мир   /   "+hostWorld.Text:"Создание сервера";
  railName[4].Text=sharedPack.Text;
  railDetail[4].Text=listener==null?"Раздача выключена":"Раздача активна";
 }
}

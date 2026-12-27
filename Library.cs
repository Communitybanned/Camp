using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using System.Diagnostics;

partial class Camp {
 Button riftInstall;
 void BuildLibrary(Panel lib){
  Txt(lib,"Библиотека",0,0,290,50,22,Color.White,true);
  Tap(lib,"+  Создать",321,4,125,43,()=>{Create(false);RefreshHome();});
  Tap(lib,"Из папки",456,4,121,43,()=>ImportPack(false,false));
  Tap(lib,"Из ZIP",587,4,99,43,()=>ImportPack(true,false));
  Tap(lib,"Экспорт ZIP",696,4,129,43,Export);
  riftInstall=Tap(lib,Directory.Exists("Packs/"+Rift)?"RIFTBORN RU":"Установить RIFTBORN",835,4,195,43,InstallRift,true);
  Txt(lib,"Поиск",1,60,67,33,10,muted,true);
  librarySearch=Put(lib,new TextBox{BackColor=tile,ForeColor=Color.White,BorderStyle=BorderStyle.FixedSingle},72,64,360,29);
  librarySearch.TextChanged+=delegate{ShowPacks();};
  Tap(lib,"Корзина сборок",835,59,195,39,PackBin);
  Txt(lib,"Нажми на карточку для выбора",448,59,370,37,10,muted);
  packList=Block(lib,0,107,1030,428,ink,0);packList.AutoScroll=true;
 }
 void ShowPacks(){
  riftInstall.Text=packs.Items.Contains(Rift)?"RIFTBORN RU":"Установить RIFTBORN";
  packList.SuspendLayout();
  try{
   while(packList.Controls.Count>0)packList.Controls[0].Dispose();
   packList.AutoScrollPosition=Point.Empty;
   int index=0;
   foreach(string item in packs.Items){
    if(item.IndexOf(librarySearch.Text.Trim(),StringComparison.OrdinalIgnoreCase)<0)continue;
    string name=item;
    string root=Path.Combine("Packs",name,"client");
    if(!Directory.Exists(Path.Combine(root,"mods")))continue;
    string version;
    try{version="Forge "+RequiredForge(root);}catch(IOException){version="Проверь Forge";}
    int n=Directory.GetFiles(Path.Combine(root,"mods"),"*.jar").Length;
    LibraryCard(index++,name,"1.20.1    /    "+version+"    /    Модов: "+n,name==packs.Text,()=>{
     packs.SelectedItem=name;Navigate(0);
    });
   }
   if(index==0)Txt(packList,"По этому запросу нет сборок",0,15,640,52,13,muted,true);
  }finally{packList.ResumeLayout();}
 }
 void LibraryCard(int i,string title,string description,bool active,Action open){
  var card=Block(packList,i%3*340,i/3*213,327,200,tile,0);
  StepEdge(card,6);
  var image=PackArt(title,327,200);
  using(var g=Graphics.FromImage(image))
  using(var shade=new LinearGradientBrush(new Rectangle(0,76,327,126),Color.FromArgb(0,10,14,24),Color.FromArgb(253,10,14,24),90f)){
   shade.Blend=new Blend{Positions=new[]{0f,.52f,1f},Factors=new[]{0f,.79f,1f}};
   g.FillRectangle(shade,0,77,327,123);
  }
  card.BackgroundImage=image;
  card.Disposed+=delegate{image.Dispose();};
  Txt(card,title,16,130,293,33,15,Color.White,true).UseMnemonic=false;
  Txt(card,description,17,163,298,27,10,Color.FromArgb(220,230,252));
  if(active){
   var badge=Txt(card,"ВЫБРАНО",14,12,101,28,9,ink,true);
   badge.TextAlign=ContentAlignment.MiddleCenter;badge.BackColor=ember;
  }
  card.Paint+=delegate(object s,PaintEventArgs e){
   bool hover=card.ClientRectangle.Contains(card.PointToClient(Cursor.Position));
   if(active||hover)using(var pen=new Pen(active?ember:Color.White,3))e.Graphics.DrawRectangle(pen,1,1,324,197);
  };
  foreach(Control c in card.Controls.Cast<Control>().Concat(new[]{card})){
   c.MouseEnter+=delegate{card.Invalidate();};c.MouseLeave+=delegate{card.Invalidate();};
  }
  ClickArea(card,open);
  var remove=Tap(card,"Удалить",213,12,100,32,()=>RemovePack(title));
  remove.ForeColor=Color.FromArgb(255,182,155);remove.AccessibleName="Удалить сборку "+title;
 }
}

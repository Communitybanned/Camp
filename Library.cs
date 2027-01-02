using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using System.Diagnostics;

partial class Camp {
 void ImportMenu(){
  Action next=null;
  using(var f=new Form{Text="Импорт сборки",ClientSize=new Size(448,170),Font=Font,BackColor=ink}){
   Tap(f,"Из ZIP или .mrpack",24,23,400,52,()=>{next=()=>ImportPack(true,false);f.Close();},true);
   Tap(f,"Установить RIFTBORN",24,92,400,52,()=>{next=InstallRift;f.Close();});
   Popup(f);
  }
  if(next!=null)next();
 }
 void BuildLibrary(Panel lib){
  Txt(lib,"Библиотека",0,0,290,50,22,Color.White,true);
  Tap(lib,"По коду",321,4,125,43,()=>{Navigate(4);code.Focus();code.SelectAll();});
  Tap(lib,"Из папки",456,4,121,43,()=>ImportPack(false,false));
  Tap(lib,"Импорт",587,4,99,43,ImportMenu);
  Tap(lib,"Экспорт ZIP",696,4,129,43,Export);
  Tap(lib,"+ Создать сборку",835,4,195,43,NewProfile,true);
  Txt(lib,"Поиск",1,60,67,33,10,muted,true);
  librarySearch=Put(lib,new TextBox{BackColor=tile,ForeColor=Color.White,BorderStyle=BorderStyle.FixedSingle},72,64,360,29);
  librarySearch.TextChanged+=delegate{ShowPacks();};
  Tap(lib,"Корзина сборок",835,59,195,39,PackBin);
  SortTools(lib);
  packList=Block(lib,0,107,1030,428,ink,0);packList.AutoScroll=true;
 }
 bool openingCard;
 string libraryKey;
 void ShowPacks(){
  var key=librarySearch.Text+"\0"+packs.Text+"\0"+string.Join("\0",packs.Items.Cast<string>().Select(name=>{
   string p="Packs/"+name+"/";
   return name+"|"+File.Exists(PlayFile(name))+"|"+PlaySeconds(name)/60+"|"+Directory.GetLastWriteTimeUtc(p+"client/mods").Ticks+"|"+File.GetLastWriteTimeUtc(p+"client/"+requirements).Ticks+"|"+File.GetLastWriteTimeUtc(p+"cover.png").Ticks+"|"+File.GetLastWriteTimeUtc(CustomCover(name)).Ticks;
  }));
  if(libraryKey==key)return;
  libraryKey=null;

  packList.SuspendLayout();
  try{
   while(packList.Controls.Count>0)packList.Controls[0].Dispose();
   packList.AutoScrollPosition=Point.Empty;
   int index=0;
   foreach(string item in SortedProfiles()){
    if(item.IndexOf(librarySearch.Text.Trim(),StringComparison.OrdinalIgnoreCase)<0)continue;
    string name=item;
    string root=Path.Combine("Packs",name,"client");
    if(!Directory.Exists(Path.Combine(root,"mods")))continue;
    string version;
    version=ProfileLabel(root);
    int n=Directory.GetFiles(Path.Combine(root,"mods"),"*.jar").Length;
    LibraryCard(index++,name,(order.SelectedIndex==4&&disk.ContainsKey(name)?Pretty(disk[name]):version)+"   •   "+n+" "+(locale==0?"мод.":Tr("модов")),name==packs.Text,()=>{
     bool modsView=choosingMods;
     openingCard=true;
     try{if(modsView)filter.Clear();packs.SelectedItem=name;}
     finally{openingCard=false;}
     Navigate(modsView?2:0);
    });
   }
   if(index==0)Txt(packList,"По этому запросу нет сборок",0,15,640,52,13,muted,true);
   libraryKey=key;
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
  card.BackgroundImage=image;HoverCover(card,image);
  card.Disposed+=delegate{image.Dispose();};
  long played=PlaySeconds(title);
  var time=Txt(card,!File.Exists(PlayFile(title))?"Нет данных":played<60?"Меньше минуты":played/3600+" ч "+played/60%60+" мин",16,98,138,26,9,Color.White,true);
  time.BackColor=Color.FromArgb(200,14,17,30);time.TextAlign=ContentAlignment.MiddleCenter;
  Literal(Txt(card,title,16,130,293,33,15,Color.White,true),title).UseMnemonic=false;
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
  Tap(card,"Обложка",109,12,99,32,()=>ChooseCover(title));
  Tap(card,Favorite(title)?"★ Настройки":"Настройки",184,94,126,32,()=>ToolsFor(title));
  var remove=Tap(card,"Удалить",213,12,100,32,()=>RemovePack(title));
  remove.ForeColor=Color.FromArgb(255,182,155);remove.AccessibleName="Удалить сборку "+title;ScaleTree(card,false);
 }
}

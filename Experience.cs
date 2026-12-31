using System;
using System.IO;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
partial class Camp {
 bool motion=true;
 float zoom=1;
 const string preferences=".camp/display.txt";
 void DisplaySetup(){
  try{
   if(File.Exists(preferences)){
    var lines=File.ReadAllLines(preferences);
    motion=!lines.Contains("still");
    zoom=lines.Contains("125")?1.25f:lines.Contains("110")?1.1f:1;
   }
  }catch(IOException){}
  var area=Screen.FromControl(this).WorkingArea;
  if(Width*zoom>area.Width||Height*zoom>area.Height)zoom=1;
  ScaleWindow(this);player.Zoom=8.75f*zoom;
 }
 void ScaleWindow(Form win){
  if(zoom==1||win.Width*zoom>Screen.FromControl(this).WorkingArea.Width||win.Height*zoom>Screen.FromControl(this).WorkingArea.Height)return;
  win.SuspendLayout();
  try{ScaleTree(win,true);}finally{win.ResumeLayout();}
 }
 void ScaleTree(Control c,bool root){
  if(zoom==1)return;
  var bounds=c.Bounds;
  var rows=c as ListBox;
  if(rows!=null&&rows.DrawMode==DrawMode.OwnerDrawFixed)rows.ItemHeight=Math.Max(1,Px(rows.ItemHeight));
  if(c.Region!=null){
   using(var m=new System.Drawing.Drawing2D.Matrix()){
    m.Scale(zoom,zoom);var old=c.Region;var shape=old.Clone();shape.Transform(m);c.Region=shape;old.Dispose();
   }
  }
  if(c.BackgroundImage!=null||c is SmoothPanel)c.BackgroundImageLayout=ImageLayout.Stretch;
  if(c is Label||c is Button||c is TextBox||c is CheckBox||c is ComboBox||c is ListBox||c is NumericUpDown)
   c.Font=new Font(c.Font.FontFamily,c.Font.Size*zoom,c.Font.Style);
  if(root)c.ClientSize=new Size(Px(bounds.Width),Px(bounds.Height));
  else c.SetBounds(Px(bounds.X),Px(bounds.Y),Px(bounds.Width),Px(bounds.Height));
  foreach(Control child in c.Controls)ScaleTree(child,false);
 }
 int Px(int n){return (int)Math.Round(n*zoom);}
 void FirstSteps(){
  using(var f=new Form{Text="Добро пожаловать в Camp",ClientSize=new Size(585,362),BackColor=ink,Font=Font}){
   Txt(f,"Как хочешь начать?",25,16,535,49,19,bright,true);
   string[] actions={"Выбрать сборку","Получить по коду","Создать сервер"};
   string[] hints={"Создай профиль или импортируй папку, ZIP или .mrpack.","Подключись к сети друга в Radmin VPN и вставь его код.","Выбери сборку и открой мастер своего сервера."};
   int target=-1;
   for(int i=0;i<3;i++){int j=i;
    Tap(f,actions[i],25,80+i*72,204,53,()=>{target=j;f.Close();},i==0);
    Txt(f,hints[i],245,73+i*72,315,65,10,bright);
   }
   Txt(f,"Эту подсказку можно открыть снова в настройках.",25,299,540,40,10,muted);
   Popup(f);
   if(target>=0){Navigate(new[]{1,4,3}[target]);if(target==1)code.Focus();if(target==2)ServerGuide();}
  }
 }
 void Welcome(){
  if(File.Exists(".camp/welcome.done")||Environment.GetCommandLineArgs().Length>1)return;
  try{Directory.CreateDirectory(".camp");File.WriteAllText(".camp/welcome.done","1");}
  catch(Exception){return;}
  FirstSteps();
 }
 void HoverCover(Panel card,Bitmap art){
  int step=0;
  var timer=new Timer{Interval=24};
  Func<bool> over=()=>motion&&card.Visible&&card.ClientRectangle.Contains(card.PointToClient(Cursor.Position));
  card.Paint+=(s,e)=>{
   if(step==0)return;
   e.Graphics.DrawImage(art,new Rectangle(-step,-step,card.Width+step*2,card.Height+step*2));
  };
  timer.Tick+=delegate{
   step=Math.Max(0,Math.Min(8,step+(over()?1:-1)));
   card.Invalidate(true);
   if(step==0||step==8)timer.Stop();
  };
  foreach(Control c in card.Controls.Cast<Control>().Concat(new[]{card})){
   c.MouseEnter+=delegate{if(motion)timer.Start();};
   c.MouseLeave+=delegate{timer.Start();};
  }
  card.VisibleChanged+=delegate{if(!card.Visible){timer.Stop();step=0;}};
  card.Disposed+=delegate{timer.Dispose();};
 }
}
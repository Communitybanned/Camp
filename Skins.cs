using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Drawing.Imaging;
using System.Windows.Forms;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

partial class Camp {
 const string skinRoot="CustomSkinLoader/Camp/", closet=".camp/wardrobe";
 const int pixels=64*64*4;
 static readonly object skinLock=new object();
 static void ValidateNick(string name){
  if(!Regex.IsMatch(name,@"\A[A-Za-z0-9_]{3,16}\z")||Regex.IsMatch(name,@"^(CON|PRN|AUX|NUL|COM\d|LPT\d)$",RegexOptions.IgnoreCase))
   throw new IOException("Ник должен содержать 3–16 латинских букв, цифр или знаков подчёркивания.");
 }
 static Bitmap OpenSkin(string file){
  if(new FileInfo(file).Length>1048576)throw new IOException("PNG должен быть меньше 1 МБ.");
  using(var b=new Bitmap(file)){
   if(b.Width!=64||b.Height!=64||b.RawFormat.Guid!=ImageFormat.Png.Guid)throw new IOException("Нужен PNG размером 64 × 64.");
   return b.Clone(new Rectangle(0,0,64,64),PixelFormat.Format32bppArgb);
  }
 }
 static byte[] Frame(string name,bool slim,Bitmap image){
  ValidateNick(name);
  using(var m=new MemoryStream())using(var w=new BinaryWriter(m)){
   w.Write(Encoding.ASCII.GetBytes(name.PadRight(16)));w.Write(slim);
   for(int y=0;y<64;y++)for(int x=0;x<64;x++)w.Write(image.GetPixel(x,y).ToArgb());
   return m.ToArray();
  }
 }
 static string NameOf(byte[] data){
  if(data.Length!=pixels+17||data[16]>1)throw new InvalidDataException();
  string name=Encoding.ASCII.GetString(data,0,16).TrimEnd(' ');ValidateNick(name);return name;
 }
 static void ApplySkin(string client,byte[] data){
  string name=NameOf(data);
  lock(skinLock){
   string dir=Path.Combine(client,skinRoot);
   string extra=Path.Combine(client,"CustomSkinLoader/ExtraList");
   Directory.CreateDirectory(extra);
   foreach(string model in new[]{"default","slim"}){
    Directory.CreateDirectory(Path.Combine(dir,model));
    string json="{\"name\":\"Camp-"+model+"\",\"type\":\"Legacy\",\"skin\":\"Camp/"+model+"/{USERNAME}.png\",\"model\":\""+model+"\"}";
    File.WriteAllText(Path.Combine(extra,"Camp-"+model+".json"),json);
   }
   string file=Path.Combine(dir,data[16]==1?"slim":"default",name+".png");
   string old=Path.Combine(dir,data[16]==0?"slim":"default",name+".png");
   using(var b=new Bitmap(64,64)){
    for(int i=0;i<4096;i++)b.SetPixel(i%64,i/64,Color.FromArgb(BitConverter.ToInt32(data,17+i*4)));
    b.Save(file+".tmp",ImageFormat.Png);
    File.Copy(file+".tmp",file,true);File.Delete(file+".tmp");
    if(File.Exists(old))File.Delete(old);
   }
  }
 }
 // Fixed-size raw pixels only. Remote peers cannot send paths or encoded images.
 static byte[] SkinTag(byte[] key,byte[] nonce,byte[] body){
  return Sign(key,Encoding.ASCII.GetBytes("CampSkin1").Concat(nonce).Concat(body).ToArray());
 }
 static void SkinServer(Stream s,string client,byte[] nonce,byte[] key){
  var r=new BinaryReader(s);var challenge=Read32(s);var tag=Read32(s);
  byte[] body=r.ReadBytes(pixels+17);Check(tag,SkinTag(key,nonce,body));
  string name=NameOf(body);
  byte[] result;
  lock(skinLock){
   string root=Path.Combine(client,skinRoot);
   var files=Directory.Exists(root)?Directory.GetFiles(root,"*.png",SearchOption.AllDirectories):new string[0];
   if(files.Length>=64&&!files.Any(f=>string.Equals(Path.GetFileNameWithoutExtension(f),name,StringComparison.OrdinalIgnoreCase)))throw new IOException("Лимит 64 скина.");
   ApplySkin(client,body);
   using(var m=new MemoryStream()){
    foreach(string model in new[]{"default","slim"})
     foreach(string f in Directory.GetFiles(Path.Combine(root,model),"*.png")){
      using(var b=OpenSkin(f)){
       byte[] frame=Frame(Path.GetFileNameWithoutExtension(f),model=="slim",b);
       m.Write(frame,0,frame.Length);
      }
     }
    result=m.ToArray();
   }
  }
  var w=new BinaryWriter(s);w.Write(result.Length);w.Write(SkinTag(key,challenge,result));w.Write(result);
 }
 static int Exchange(string client,IPAddress ip,int port,byte[] key,byte[] body){
  using(var c=new TcpClient()){
   if(!c.ConnectAsync(ip,port).Wait(10000))throw new IOException("Владелец недоступен.");
   c.SendTimeout=c.ReceiveTimeout=30000;
   var s=c.GetStream();var w=new BinaryWriter(s);var r=new BinaryReader(s);
   byte[] nonce=Read32(s),challenge=RandomBytes();
   w.Write(Sign(key,nonce.Concat(new byte[]{1}).ToArray()));w.Write(challenge);w.Write(SkinTag(key,nonce,body));w.Write(body);
   int n=r.ReadInt32();
   if(n<17+pixels||n%(17+pixels)!=0||n>64*(17+pixels))throw new InvalidDataException();
   byte[] tag=Read32(s),all=r.ReadBytes(n);
   if(all.Length!=n)throw new EndOfStreamException();
   Check(tag,SkinTag(key,challenge,all));
   for(int i=0;i<n;i+=pixels+17){
    var frame=new byte[pixels+17];Buffer.BlockCopy(all,i,frame,0,frame.Length);ApplySkin(client,frame);
   }
   return n/(pixels+17);
  }
 }
 const string jar="CustomSkinLoader_Universal-15.2.jar";
 static async Task InstallMod(string client){
  string dir=Path.Combine(client,"mods");Directory.CreateDirectory(dir);
  if(Directory.GetFiles(dir,"*CustomSkinLoader*.jar").Length>0)throw new IOException("CustomSkinLoader уже есть в этом профиле.");
  using(var web=new WebClient()){
   ServicePointManager.SecurityProtocol|=SecurityProtocolType.Tls12;
   web.Headers["User-Agent"]="Communitybanned/Camp/0.4.0";
   byte[] data=await web.DownloadDataTaskAsync("https://cdn.modrinth.com/data/idMHQ4n2/versions/MIqTJrm5/"+jar);
   using(var sha=SHA512.Create()){
    if(BitConverter.ToString(sha.ComputeHash(data)).Replace("-","").ToLowerInvariant()!="4b542f088a8b2ffc94c1e890895c344afd46fe94f089c46884007c02e4e4444906334b6c65e29412939e299fcd00b8b28b0166803a6269019bec20b6c0b53ca3")throw new IOException("Контрольная сумма мода не совпала.");
   }
   using(var file=File.Open(Path.Combine(dir,jar),FileMode.CreateNew))file.Write(data,0,data.Length);
  }
 }
 void Character(){
  Directory.CreateDirectory(closet);
  string client=Client;
  using(var f=new Form{Text="Camp   /   "+Tr("Персонаж")+"   •   "+packs.Text,ClientSize=new Size(714,514),BackColor=BackColor,ForeColor=ForeColor,Font=Font,StartPosition=FormStartPosition.CenterParent,FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false}){
   var view=new Avatar();view.SetBounds(18,18,292,423);f.Controls.Add(view);
   var backdrop=CropScene(night,new Rectangle(Point.Empty,night.Size),292,423,.51f);
   view.BackgroundImage=backdrop;StepEdge(view,6);view.Disposed+=delegate{backdrop.Dispose();};
   var angle=new TrackBar{Minimum=-180,Maximum=180,Value=22,TickStyle=TickStyle.None};angle.SetBounds(25,449,277,36);f.Controls.Add(angle);
   angle.ValueChanged+=delegate{view.Angle=angle.Value;view.Invalidate();};
   Action<string,int> label=(t,y)=>{var l=new Label{Text=t,ForeColor=ember};l.SetBounds(334,y,362,24);f.Controls.Add(l);BindTranslation(l);};
   label("Ник в игре",18);label("Гардероб   /   PNG 64 × 64",92);
   var nick=new TextBox{MaxLength=16};nick.SetBounds(334,45,177,30);f.Controls.Add(nick);
   var model=new CampSelect{DropDownStyle=ComboBoxStyle.DropDownList};model.Items.AddRange(new[]{"Steve • 4 px","Alex • 3 px"});model.SelectedIndex=0;model.SetBounds(522,44,174,30);f.Controls.Add(model);
   var list=new ListBox{BackColor=tile,ForeColor=Color.White,BorderStyle=BorderStyle.None};list.SetBounds(334,120,362,118);f.Controls.Add(list);
   list.DrawMode=DrawMode.OwnerDrawFixed;list.ItemHeight=38;
   list.DrawItem+=(sender,e)=>{
    if(e.Index<0)return;
    string item=list.Items[e.Index].ToString();
    var g=e.Graphics;var rect=e.Bounds;
    using(var brush=new SolidBrush((e.State&DrawItemState.Selected)!=0?Color.FromArgb(97,48,55):tile))g.FillRectangle(brush,rect);
    try{
     using(var face=OpenSkin(Path.Combine(closet,item+".png"))){
      g.InterpolationMode=System.Drawing.Drawing2D.InterpolationMode.NearestNeighbor;
      g.PixelOffsetMode=System.Drawing.Drawing2D.PixelOffsetMode.Half;
      foreach(int x in new[]{8,40})g.DrawImage(face,new Rectangle(8,rect.Top+5,28,28),x,8,8,8,GraphicsUnit.Pixel);
     }
    }catch(Exception err){System.Diagnostics.Debug.WriteLine(err.Message);}
    TextRenderer.DrawText(g,item,Font,new Rectangle(48,rect.Top,rect.Width-52,38),Color.White,TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|TextFormatFlags.EndEllipsis);
   };
   var info=new Label{Text="В RIFTBORN скин передаётся при входе на сервер Camp. После смены перезапусти игру."};info.SetBounds(334,433,362,76);f.Controls.Add(info);BindTranslation(info);
   var hint=new Label{Text="Вращение модели",TextAlign=ContentAlignment.MiddleCenter};hint.SetBounds(18,477,292,22);f.Controls.Add(hint);BindTranslation(hint);
   Func<string> selected=()=>Path.Combine(closet,(string)list.SelectedItem+".png");
   list.SelectedIndexChanged+=delegate{
    try{
     if(view.Skin!=null)view.Skin.Dispose();view.Skin=null;
     view.Skin=OpenSkin(selected());model.SelectedIndex=File.Exists(selected()+".slim")?1:0;view.Invalidate();
    }catch(Exception e){info.Text=e.Message;}
   };
   model.SelectedIndexChanged+=delegate{view.Slim=model.SelectedIndex==1;view.Invalidate();};
   foreach(string file in Directory.GetFiles(closet,"*.png"))list.Items.Add(Path.GetFileNameWithoutExtension(file));
   string pref=Path.Combine(client,"camp-character.txt");
   if(File.Exists(pref)){var p=File.ReadAllLines(pref);if(p.Length==2){nick.Text=p[0];list.SelectedItem=p[1];}}
   if(list.SelectedIndex<0&&list.Items.Count>0)list.SelectedIndex=0;
   bool busy=false;
   f.FormClosing+=delegate(object sender,FormClosingEventArgs e){e.Cancel=busy;};
   Action<string,int,int,int,Func<Task>> button=(text,x,y,width,work)=>{
    var b=new Button{Text=text,FlatStyle=FlatStyle.Flat,BackColor=y==292?hot:tile,ForeColor=Color.White};
    b.FlatAppearance.BorderSize=0;b.SetBounds(x,y,width,39);Bevel(b);f.Controls.Add(b);BindTranslation(b);
    b.Click+=async delegate{try{busy=true;await work();}catch(Exception e){info.Text=e.GetBaseException().Message;}finally{busy=false;f.Enabled=true;}};
   };
   button("+ Добавить PNG",334,243,176,async ()=>{
    using(var d=new OpenFileDialog{Filter="PNG|*.png"}){
     if(d.ShowDialog(f)!=DialogResult.OK)return;
     string n=Path.GetFileNameWithoutExtension(d.FileName);
     while(File.Exists(Path.Combine(closet,n+".png")))n+=" +";
     using(var img=OpenSkin(d.FileName))img.Save(Path.Combine(closet,n+".png"),ImageFormat.Png);
     list.Items.Add(n);list.SelectedItem=n;info.Text="Выбери модель и нажми «Применить».";
    }
    await Task.FromResult(0);
   });
   button("Установить мод",520,243,176,async ()=>{f.Enabled=false;info.Text="Загрузка CustomSkinLoader с Modrinth…";await InstallMod(client);info.Text="CustomSkinLoader 15.2 установлен в выбранный профиль.";});
   Func<byte[]> apply=()=>{
    if(view.Skin==null)throw new IOException("Добавь PNG и выбери скин.");
    var body=Frame(nick.Text,view.Slim,view.Skin);ApplySkin(client,body);
    File.WriteAllLines(pref,new[]{nick.Text,list.SelectedItem.ToString()});
    if(view.Slim)File.WriteAllText(selected()+".slim","1");else if(File.Exists(selected()+".slim"))File.Delete(selected()+".slim");
    return body;
   };
   button("Применить в профиле",334,292,362,()=>{apply();info.Text=Directory.GetFiles(Path.Combine(client,"mods"),"*CustomSkinLoader*.jar").Any()?"Сохранено. Перезапусти игру в этом профиле.":"Сохранено. В RIFTBORN войди на сервер Camp. Для других сборок установи мод.";return Task.FromResult(0);});
   button("Ручной обмен по коду сборки",334,341,362,async ()=>{
    if(listener!=null)throw new IOException("Владельцу достаточно применить скин в раздаваемом профиле. Друзья нажимают обмен у себя.");
    if(!File.Exists(Origin))throw new IOException("Сначала получи сборку CampFriends от владельца.");
    var fields=File.ReadAllText(Origin).Split('#');
    var body=apply();f.Enabled=false;info.Text="Обмен скинами…";
    int count=await Task.Run(()=>Exchange(client,IPAddress.Parse(fields[0]),Port,Convert.FromBase64String(fields[1]),body));
    info.Text="Получено скинов: "+count+". Перезапусти игру. Для новых скинов повтори обмен.";
   });
   var privacy=Path.Combine(client,".camp-skin-private");
   var auto=new CheckBox{Text="Показывать скин на серверах Camp",Checked=!File.Exists(privacy),ForeColor=Color.White};
   auto.SetBounds(334,389,371,36);f.Controls.Add(auto);BindTranslation(auto);
   auto.CheckedChanged+=delegate{
    try{
     if(auto.Checked)File.Delete(privacy);else File.WriteAllText(privacy,"private");
     info.Text="Настройка вступит в силу после перезапуска игры.";
    }catch(Exception e){info.Text=e.Message;}
   };
   Popup(f);if(view.Skin!=null)view.Skin.Dispose();
  }
 }
}
partial class Camp {
 static void TestSkins(string root,TcpListener host,byte[] key){
  using(var a=new Bitmap(64,64))using(var b=new Bitmap(64,64)){
   using(var g=Graphics.FromImage(a))g.Clear(Color.DarkOrange);
   using(var g=Graphics.FromImage(b))g.Clear(Color.DarkCyan);
   ApplySkin(root+"/src",Frame("Owner",false,a));
   foreach(bool slim in new[]{true,false}){
    var send=Task.Run(()=>Serve(host.AcceptTcpClient(),"",key,root+"/src"));
    int count=Exchange(root+"/client",IPAddress.Loopback,((IPEndPoint)host.LocalEndpoint).Port,key,Frame("Guest",slim,b));send.Wait();
    string dir=root+"/client/"+skinRoot;
    if(count!=2||File.Exists(dir+(slim?"default":"slim")+"/Guest.png"))throw new Exception("Skin count");
    using(var one=OpenSkin(dir+"default/Owner.png"))using(var two=OpenSkin(dir+(slim?"slim":"default")+"/Guest.png")){
     if(one.GetPixel(2,2).ToArgb()!=a.GetPixel(2,2).ToArgb()||two.GetPixel(2,2).ToArgb()!=b.GetPixel(2,2).ToArgb())throw new Exception("Pixels");
    }
    using(var view=new Avatar{Width=292,Height=423,Skin=b,Slim=slim})using(var screen=new Bitmap(292,423)){
     foreach(int degrees in new[]{-180,-90,0,22,90,180}){
      view.Angle=degrees;view.DrawToBitmap(screen,view.ClientRectangle);
      if(screen.GetPixel(146,200).ToArgb()==view.BackColor.ToArgb())throw new Exception("Preview");
     }
    }
   }
  }
 }
}

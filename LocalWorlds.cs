using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Drawing;
using System.Text;
using System.Windows.Forms;
using System.Threading.Tasks;
partial class Camp {
 static string[] SoloSaves(string dir){
  return WorldFolders(dir,false).OrderByDescending(n=>File.GetLastWriteTimeUtc(Path.Combine(dir,n,"level.dat"))).ToArray();
 }
 static string SeedText(string path){
  try{
   CheckPlain(path);
   using(var stream=new GZipStream(File.OpenRead(path),CompressionMode.Decompress))
   using(var buffer=new MemoryStream()){
    byte[] block=new byte[8192];int count;
    while(buffer.Length<8388608&&(count=stream.Read(block,0,block.Length))>0)buffer.Write(block,0,count);
    byte[] data=buffer.ToArray();string tags=Encoding.GetEncoding(28591).GetString(data);
    int pos=tags.IndexOf("\n\0\u0010WorldGenSettings",StringComparison.Ordinal);
    if(pos<0)return "—";
    int index=tags.IndexOf("\u0004\0\u0004seed",pos,StringComparison.Ordinal);
    if(index<0||index+15>data.Length)return "—";
    byte[] seed=data.Skip(index+7).Take(8).ToArray();if(BitConverter.IsLittleEndian)Array.Reverse(seed);
    return BitConverter.ToInt64(seed,0).ToString();
   }
  }catch{return "—";}
 }
 static string NewSavePath(string parent,string name){
  Directory.CreateDirectory(parent);CheckPlain(parent);
  if(name.Length==0||name.Trim()!=name||name.StartsWith(".")||name.EndsWith(".")||name.IndexOfAny(Path.GetInvalidFileNameChars())>=0)throw new IOException("Недопустимое имя мира.");
  var dest=Path.Combine(parent,name);
  if(Directory.Exists(dest)||File.Exists(dest))throw new IOException("Такой мир уже существует. Выбери другое имя.");
  return dest;
 }
 static void ImportWorldZip(string zip,string dest){
  string stage=Path.Combine(Path.GetDirectoryName(dest),".import-"+Guid.NewGuid().ToString("N"));
  using(var z=ZipFile.OpenRead(zip)){
   var levels=z.Entries.Where(x=>x.FullName=="level.dat"||x.FullName.EndsWith("/level.dat",StringComparison.Ordinal)).ToArray();
   if(levels.Length!=1||z.Entries.Count>80000)throw new IOException("В ZIP должен быть один мир с level.dat.");
   string prefix=levels[0].FullName.Substring(0,levels[0].FullName.Length-9);
   Directory.CreateDirectory(stage);
   try{
    long total=0;
    foreach(var item in z.Entries){
     if(!item.FullName.StartsWith(prefix,StringComparison.Ordinal)||item.Name==""||item.Name=="session.lock")continue;
     string rel=item.FullName.Substring(prefix.Length);
     string checkedName=SafePart("mods/"+rel);
     string target=Path.Combine(stage,checkedName.Substring(5));
     Directory.CreateDirectory(Path.GetDirectoryName(target));
     using(var input=item.Open())using(var output=new FileStream(target,FileMode.CreateNew)){
      byte[] b=new byte[65536];int n;
      while((n=input.Read(b,0,b.Length))>0){total+=n;if(total>8589934592L)throw new IOException("Мир превышает 8 ГБ.");output.Write(b,0,n);}
     }
    }
    if(!File.Exists(stage+"/level.dat"))throw new IOException("Не найден level.dat");
    Directory.Move(stage,dest);
   }finally{if(Directory.Exists(stage))Directory.Delete(stage,true);}
  }
 }
 Button continueWorld;
 void LastSave(){
  if(continueWorld==null||packs.SelectedIndex<0)return;
  try{
   string name=SoloSaves(Client+"/saves").FirstOrDefault();continueWorld.Tag=name;
   continueWorld.Text=name==null?"Создать мир в игре":"Продолжить • "+name;continueWorld.AutoEllipsis=true;continueWorld.UseMnemonic=false;
  }catch(IOException){continueWorld.Tag=null;continueWorld.Text="Открыть игру";}
 }
 void LocalWorlds(){
  string dir=Client+"/saves",backup=Path.GetFullPath("Packs/"+packs.Text+"/world-backups");
  using(var f=new Form{Text="Одиночные миры   /   "+packs.Text,Font=Font,BackColor=ink,ClientSize=new Size(741,476)}){
   var saved=Put(f,new CheckBox{Text="Резервные копии",ForeColor=bright},24,12,240,45);
   var list=Put(f,new ListBox{BackColor=rail,ForeColor=bright,IntegralHeight=false,BorderStyle=BorderStyle.None,HorizontalScrollbar=true},24,68,335,250);
   var picture=Put(f,new PictureBox{SizeMode=PictureBoxSizeMode.Zoom,BackColor=tile},380,68,116,116);
   var details=Txt(f,"",380,193,338,126,11,bright);details.UseMnemonic=false;
   var targets=Put(f,new CampSelect{DropDownStyle=ComboBoxStyle.DropDownList},24,343,333,34);
   string version=Platform.Read(Client).Game;
   foreach(string n in packs.Items)if(n!=packs.Text)try{if(Platform.Read("Packs/"+n+"/client").Game==version)targets.Items.Add(n);}catch(IOException){}
   if(targets.Items.Count>0)targets.SelectedIndex=0;
   bool busy=false;int generation=0;string launch=null;
   Func<string> folder=()=>saved.Checked?backup:dir;
   Action refresh=()=>{generation++;list.Items.Clear();if(picture.Image!=null){picture.Image.Dispose();picture.Image=null;}list.Items.AddRange(SoloSaves(folder()));if(list.Items.Count>0)list.SelectedIndex=0;else details.Text="Здесь пока нет миров.";};
   list.SelectedIndexChanged+=async delegate{
    if(list.SelectedIndex<0)return;
    int id=++generation;string src=Path.Combine(folder(),list.Text);
    if(picture.Image!=null){picture.Image.Dispose();picture.Image=null;}
    try{
     if(File.Exists(src+"/icon.png"))using(var image=Image.FromFile(src+"/icon.png"))picture.Image=new Bitmap(image);
     details.Text="Читаю данные мира…";
     string description=await Task.Run(()=>File.GetLastWriteTime(src+"/level.dat").ToString("dd.MM.yyyy HH:mm")+"\r\n"+Pretty(TreeBytes(src))+"\r\nСид: "+SeedText(src+"/level.dat"));
     if(!f.IsDisposed&&id==generation)details.Text=description;
    }catch(Exception e){if(!f.IsDisposed&&id==generation)details.Text=e.GetBaseException().Message;}
   };
   f.FormClosing+=(s,e)=>{if(busy)e.Cancel=true;};
   Action<Action> work=async job=>{
    try{CheckIdle();f.Enabled=false;busy=true;details.Text="Копирую…";await Task.Run(job);refresh();status.Text="Мир скопирован.";}
    catch(Exception e){details.Text=e.GetBaseException().Message;}finally{busy=false;f.Enabled=true;}
   };
   Tap(f,"Копировать в сборку",380,335,338,46,()=>{
    if(list.SelectedIndex<0||targets.SelectedIndex<0)return;
    if(CampMessage.Show(f,"Версия игры совпадает. Состав модов может отличаться. Создать отдельную копию?","Копирование",MessageBoxButtons.YesNo)!=DialogResult.Yes)return;
    string src=Path.Combine(folder(),list.Text),dest=NewSavePath("Packs/"+targets.Text+"/client/saves",list.Text);work(()=>CloneWorld(src,dest));
   }).Enabled=targets.Items.Count>0;
   var play=Tap(f,"Играть",24,403,165,47,()=>{if(list.SelectedIndex>=0){launch=list.Text;f.Close();}},true);
   var copy=Tap(f,"Создать копию",200,403,196,47,()=>{
    if(list.SelectedIndex<0)return;
    string src=Path.Combine(folder(),list.Text),dest=NewSavePath(saved.Checked?dir:backup,DateTime.Now.ToString("yyyyMMdd-HHmmss")+" "+list.Text);work(()=>CloneWorld(src,dest));
   });
   Tap(f,"Импорт ZIP",406,403,158,47,()=>{
    using(var d=new OpenFileDialog{Filter="Мир ZIP|*.zip"})if(d.ShowDialog(f)==DialogResult.OK){
     string file=d.FileName,target=NewSavePath(dir,Path.GetFileNameWithoutExtension(file));work(()=>ImportWorldZip(file,target));
    }
   });
   Tap(f,"Папка",575,403,143,47,()=>{Directory.CreateDirectory(folder());System.Diagnostics.Process.Start(folder());});
   saved.CheckedChanged+=delegate{play.Enabled=!saved.Checked;copy.Text=saved.Checked?"Восстановить":"Создать копию";refresh();};
   refresh();Popup(f);if(picture.Image!=null)picture.Image.Dispose();LastSave();if(launch!=null)LaunchGameAt(null,launch);
  }
 }
}
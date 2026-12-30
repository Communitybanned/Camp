using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using System.Threading.Tasks;

partial class Camp {
 Button worldButton;
 static readonly Encoding propEncoding=Encoding.GetEncoding(28591);
 static string WorldName(string root){
  string value=File.ReadAllLines(Path.Combine(root,"server.properties"),propEncoding)
   .LastOrDefault(line=>Regex.IsMatch(line,@"^\s*level-name\s*="));
  return value==null?"world":value.Substring(value.IndexOf('=')+1).Trim();
 }
 static string WorldPath(string root,string name){
  if(!Regex.IsMatch(name,@"\A[A-Za-z0-9_][A-Za-z0-9 _-]{0,88}\z") || name!=name.Trim() ||
     Regex.IsMatch(name,@"^(CON|PRN|AUX|NUL|COM\d|LPT\d)$",RegexOptions.IgnoreCase))
   throw new IOException("Имя папки мира должно состоять из латинских букв, цифр, пробелов, - или _.");
  string path=Path.Combine(root,name);
  if(Directory.Exists(path))CheckPlain(path);
  return path;
 }
 static void CheckPlain(string path){
  if((File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)
   throw new IOException("Ссылки в папке мира не поддерживаются: "+path);
 }
 static FileStream WorldGuard(string root){
  string path=Path.Combine(WorldPath(root,WorldName(root)),"session.lock");
  if(!File.Exists(path))return null;
  try{
   CheckPlain(path);
   return File.Open(path,FileMode.Open,FileAccess.ReadWrite,FileShare.None);
  }catch(IOException){throw new IOException("Мир занят. Введи stop в консоли сервера и дождись завершения сохранения.");}
 }
 static void SetWorld(string root,string name,string seed,bool create){
  string dir=WorldPath(root,name);
  if(create){
   if(Directory.Exists(dir)||File.Exists(dir))throw new IOException("Это имя уже занято.");
   if(!Regex.IsMatch(seed,@"\A[-+A-Za-z0-9_ ]{0,64}\z"))throw new IOException("Сид — число или текст латиницей до 64 знаков.");
   Directory.CreateDirectory(dir);
   File.WriteAllText(Path.Combine(dir,".camp-seed"),seed);
  }else if(!File.Exists(Path.Combine(dir,"level.dat"))){
   string pending=Path.Combine(dir,".camp-seed");
   if(!File.Exists(pending))throw new IOException("Мир не найден.");
   seed=File.ReadAllText(pending);
   if(!Regex.IsMatch(seed,@"\A[-+A-Za-z0-9_ ]{0,64}\z"))throw new IOException("Некорректный сид.");
  }else seed="";
  string file=Path.Combine(root,"server.properties"),tmp=file+"."+Guid.NewGuid().ToString("N");
  var lines=File.ReadAllLines(file,propEncoding).Where(s=>!Regex.IsMatch(s,@"^\s*level-(name|seed)\s*="));
  File.WriteAllLines(tmp,lines.Concat(new[]{"level-name="+name,"level-seed="+seed}).ToArray(),propEncoding);
  File.Replace(tmp,file,null);
 }
 static string BackupFolder(string selected){return DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss")+"_"+selected.Substring(0,Math.Min(60,selected.Length)).TrimEnd();}
 static string Backups(string root){return Path.Combine(root,"CampBackups");}
 static void CopyWorldTree(string src,string dest){
  CheckPlain(src);
  Directory.CreateDirectory(dest);
  foreach(string path in Directory.EnumerateFileSystemEntries(src)){
   CheckPlain(path);
   string name=Path.GetFileName(path),target=Path.Combine(dest,name);
   if(Directory.Exists(path))CopyWorldTree(path,target);
   else if(!name.Equals("session.lock",StringComparison.OrdinalIgnoreCase))File.Copy(path,target);
  }
 }
 static void CloneWorld(string src,string dest){
  if(!File.Exists(Path.Combine(src,"level.dat")))throw new IOException("Для копирования нужен созданный мир с level.dat.");
  if(Directory.Exists(dest)||File.Exists(dest))throw new IOException("Имя занято. Выбери другое.");
  string tmp=Path.Combine(Path.GetDirectoryName(dest),".partial-"+Guid.NewGuid().ToString("N"));
  CopyWorldTree(src,tmp);
  Directory.Move(tmp,dest);
 }
 static string[] WorldFolders(string root,bool pending){
  if(!Directory.Exists(root))return new string[0];
  CheckPlain(root);
  return Directory.GetDirectories(root).Where(d=>!Path.GetFileName(d).StartsWith(".") &&
   (File.GetAttributes(d)&FileAttributes.ReparsePoint)==0 &&
   (File.Exists(Path.Combine(d,"level.dat"))||(pending&&File.Exists(Path.Combine(d,".camp-seed")))))
   .Select(d=>Path.GetFileName(d)).OrderByDescending(n=>n).ToArray();
 }
 static void ManageWorld(string root,int op,string name,string seed,string selected,string backup){
  using(WorldGuard(root)){
   if(op==0){SetWorld(root,name,seed,true);return;}
   if(op==1){SetWorld(root,selected,"",false);return;}
   var store=Backups(root);
   Directory.CreateDirectory(store);CheckPlain(store);
   if(op==2){
    var src=WorldPath(root,selected);
    if(!string.Equals(selected,WorldName(root),StringComparison.OrdinalIgnoreCase) && File.Exists(Path.Combine(src,"session.lock"))){
     using(File.Open(Path.Combine(src,"session.lock"),FileMode.Open,FileAccess.ReadWrite,FileShare.None)){
      CloneWorld(src,WorldPath(store,BackupFolder(selected)));
     }
     return;
    }
    CloneWorld(src,WorldPath(store,BackupFolder(selected)));
   }else if(op==3){
    CloneWorld(WorldPath(store,backup),WorldPath(root,name));
    SetWorld(root,name,"",false);
   }
  }
 }
 void Worlds(){
  string root=HostRoot;
  string before=WorldName(root);
  using(var f=new Form{Text="Camp   /   Миры сервера",ClientSize=new Size(694,488),BackColor=ink,ForeColor=Color.White,Font=Font,StartPosition=FormStartPosition.CenterParent,FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false}){
   var title=Txt(f,"",24,12,646,42,16,Color.White,true);
   Txt(f,"Перед изменениями останови сервер командой stop. Мир сменится при запуске.",26,56,650,32,10,muted);
   var panel=Block(f,22,101,650,106,tile);
   Txt(panel,"Сохранённые миры",16,5,270,33,11,Color.White,true);
   var worlds=Put(panel,new CampSelect{DropDownStyle=ComboBoxStyle.DropDownList},16,49,264,31);
   Txt(f,"Имя новой папки мира",26,222,273,27,10,muted);
   Txt(f,"Сид • пусто для случайного",310,222,235,27,10,muted);
   var name=Put(f,new TextBox{MaxLength=48},26,255,262,32);
   var seed=Put(f,new TextBox{MaxLength=64},310,255,202,32);
   Txt(f,"Резервные копии",26,310,300,30,11,Color.White,true);
   var backups=Put(f,new CampSelect{DropDownStyle=ComboBoxStyle.DropDownList},26,347,383,32);
   var note=Txt(f,"При восстановлении без имени Camp создаст новый мир с датой и временем. Исходный мир сохранится.",26,396,640,71,10,muted);
   Action refresh=()=>{
    var currentName=WorldName(root);
    title.Text="Активный мир    /    "+currentName;
    worlds.Items.Clear();worlds.Items.AddRange(WorldFolders(root,true));
    worlds.SelectedItem=currentName;
    if(worlds.SelectedIndex<0 && worlds.Items.Count>0)worlds.SelectedIndex=0;
    backups.Items.Clear();backups.Items.AddRange(WorldFolders(Backups(root),false));
    if(backups.Items.Count>0)backups.SelectedIndex=0;
   };
   refresh();
   f.FormClosing+=(s,e)=>{if(!f.Enabled)e.Cancel=true;};
   Action<int> run=async op=>{
    string n=name.Text.Trim(),s=seed.Text.Trim(),chosen=worlds.Text,b=backups.Text;
    if(op==3&&n=="")n="Restored_"+DateTime.Now.ToString("yyyyMMdd_HHmmss");
    if(op==0&&n==""){note.Text="Укажи новое имя папки, например Adventure_2.";return;}
    if((op==1||op==2)&&chosen==""||op==3&&b==""){note.Text="Сначала выбери мир или резервную копию.";return;}
    try{
     f.Enabled=false;note.Text="Подготовка файлов…";
     await Task.Run(()=>ManageWorld(root,op,n,s,chosen,b));
     refresh();name.Clear();seed.Clear();
     note.Text=op==2?"Копия сохранена в CampBackups.":op==0?"Мир будет создан при следующем запуске сервера.":"Мир выбран. Запусти сервер через Camp.";
    }catch(Exception e){note.Text=e.GetBaseException().Message;}
    finally{f.Enabled=true;}
   };
   Tap(panel,"Выбрать",298,40,130,43,()=>run(1),true);
   Tap(panel,"Создать копию",440,40,194,43,()=>run(2)).BackColor=rail;
   Tap(f,"Создать мир",523,246,147,44,()=>run(0),true);
   Tap(f,"Восстановить как новый",422,339,248,44,()=>run(3));
   Popup(f);
   if(before!=WorldName(root))worldSource=null;
   RefreshHome();
  }
 }
}

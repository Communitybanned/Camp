using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Windows.Forms;
using System.Collections.Generic;
using System.Threading.Tasks;
partial class Camp {
 ComboBox order;
 readonly Dictionary<string,long> disk=new Dictionary<string,long>();
 static string Pretty(long size){return size>=1073741824? (size/1073741824d).ToString("F1")+" ГБ":(size/1048576d).ToString("F1")+" МБ";}
 static long TreeBytes(string path){
  CheckPlain(path);long size=0;
  foreach(var item in new DirectoryInfo(path).EnumerateFileSystemInfos()){
   if((item.Attributes&FileAttributes.ReparsePoint)!=0)continue;
   size+=item is DirectoryInfo?TreeBytes(item.FullName):((FileInfo)item).Length;
  }
  return size;
 }
 static bool Favorite(string name){return File.Exists("Packs/"+name+"/.star");}
 IEnumerable<string> SortedProfiles(){
  var all=packs.Items.Cast<string>();
  switch(order.SelectedIndex){
   case 1:return all.OrderBy(n=>n);
   case 2:return all.OrderByDescending(PlaySeconds);
   case 3:return all.OrderByDescending(n=>File.GetLastWriteTimeUtc(PlayFile(n)));
   case 4:return all.OrderByDescending(n=>disk.ContainsKey(n)?disk[n]:0);
   default:return all.OrderByDescending(Favorite).ThenBy(n=>n);
  }
 }
 void SortTools(Panel parent){
  order=Put(parent,new CampSelect{DropDownStyle=ComboBoxStyle.DropDownList},447,64,200,34);
  order.Items.AddRange(new[]{"★ Избранные","По названию","Время игры","Недавние","По размеру"});order.SelectedIndex=0;
  order.SelectedIndexChanged+=async delegate{
   if(order.SelectedIndex==4){
    string[] names=packs.Items.Cast<string>().ToArray();order.Enabled=false;
    try{var sizes=await Task.Run(()=>names.ToDictionary(n=>n,n=>TreeBytes("Packs/"+n)));disk.Clear();foreach(var pair in sizes)disk[pair.Key]=pair.Value;}
    catch(Exception ex){status.Text=ex.GetBaseException().Message;}
    finally{order.Enabled=true;}
   }
   libraryKey=null;ShowPacks();
  };
  Tap(parent,"Modrinth",659,59,162,39,Market);
 }
 static void CopySettings(string src,string dest){
  Directory.CreateDirectory(dest);
  foreach(string item in parts){
   var p=Path.Combine(src,item);
   if(Directory.Exists(p))CopyTree(p,Path.Combine(dest,item));
  }
  Directory.CreateDirectory(dest+"/mods");
 }
 static string Snapshot(string root){
  CheckPlain(root);string store=root+"/snapshots";Directory.CreateDirectory(store);CheckPlain(store);
  string id=DateTime.Now.ToString("yyyy-MM-dd HH-mm-ss")+" "+Guid.NewGuid().ToString("N").Substring(0,6);
  string temp=store+"/.building-"+id;
  CopySettings(root+"/client",temp);
  Directory.Move(temp,store+"/"+id);return id;
 }
 static void RestoreSnapshot(string root,string id){
  string store=root+"/snapshots";CheckPlain(store);
  if(!Directory.GetDirectories(store).Select(Path.GetFileName).Contains(id)||id.StartsWith("."))throw new IOException("Версия не найдена.");
  string src=store+"/"+id;CheckPlain(src);
  string stage=store+"/.swap-"+Guid.NewGuid().ToString("N");
  CopySettings(src,stage);
  string previous=store+"/"+DateTime.Now.ToString("yyyy-MM-dd HH-mm-ss")+" "+Guid.NewGuid().ToString("N").Substring(0,6);
  Directory.CreateDirectory(previous);
  var undo=new Stack<Action>();
  try{
   foreach(string part in parts){
    string a=root+"/client/"+part,b=previous+"/"+part,c=stage+"/"+part;
    if(Directory.Exists(a)){CheckPlain(a);Directory.Move(a,b);undo.Push(()=>Directory.Move(b,a));}
    if(Directory.Exists(c)){Directory.Move(c,a);undo.Push(()=>Directory.Move(a,c));}
   }
  }catch{while(undo.Count>0)undo.Pop()();throw;}
  Directory.Delete(stage,false);
 }
 static void DuplicateProfile(string root,string dest){
  string stage=Path.GetFullPath(".camp/duplicate-"+Guid.NewGuid().ToString("N"));
  CopySettings(root+"/client",stage+"/client");
  Platform.Read(root+"/client").Save(stage+"/client");
  foreach(string file in new[]{"cover.png","camp-cover.png","client/camp-ram.txt","client/options.txt","client/.camp-performance"})
   if(File.Exists(root+"/"+file)){CheckPlain(root+"/"+file);File.Copy(root+"/"+file,stage+"/"+file);}
  File.WriteAllText(stage+"/custom","1");Directory.Move(stage,dest);
 }
 void ToolsFor(string name){
  string root=DirectFolder("Packs",name,true);
  using(var f=new Form{Text="Сборка   /   "+name,Font=Font,BackColor=ink,ClientSize=new Size(604,488)}){
   var info=Txt(f,ProfileLabel(root+"/client")+"   •   считаю размер…",22,12,560,40,12,bright,true);
   f.Shown+=async delegate{try{long n=await Task.Run(()=>TreeBytes(root));if(!f.IsDisposed)info.Text=ProfileLabel(root+"/client")+"   •   "+Pretty(n);}catch{if(!f.IsDisposed)info.Text="Не удалось определить размер";}};
   Tap(f,Favorite(name)?"★ Убрать из избранного":"☆ В избранное",23,66,270,45,()=>{
    string file=root+"/.star";if(File.Exists(file))File.Delete(file);else File.WriteAllText(file,"1");libraryKey=null;f.Close();
   });
   Tap(f,"Параметры игры",304,66,275,45,()=>{f.Close();packs.SelectedItem=name;BeginInvoke((Action)Settings);});
   bool busy=false;
   f.FormClosing+=(s,e)=>{if(busy)e.Cancel=true;};
   Action<Action,Action> work=async (job,done)=>{
    try{CheckIdle();busy=true;f.Enabled=false;info.Text="Работа с файлами…";await Task.Run(job);busy=false;done();libraryKey=null;f.Close();}
    catch(Exception ex){info.Text=ex.GetBaseException().Message;}
    finally{busy=false;if(!f.IsDisposed)f.Enabled=true;}
   };
   Action<bool> change=clone=>{
    CheckIdle();string next=NameDialog(clone?"Копия без миров и сервера":"Новое название",clone?name+" копия":name);
    if(next==null||next==name)return;CheckPackName(next);string dest=DirectFolder("Packs",next,false);
    work(()=>{if(clone)DuplicateProfile(root,dest);else Directory.Move(root,dest);},()=>{
     packs.Items.Add(next);packs.SelectedItem=next;if(!clone)packs.Items.Remove(name);librarySearch.Clear();
    });
   };
   Tap(f,"Создать копию",23,124,270,45,()=>change(true),true);
   Tap(f,"Переименовать",304,124,275,45,()=>change(false)).Enabled=IsCustom(name)&&name!="CampFriends"&&name!=Rift&&!name.StartsWith("Runecraft");
   Txt(f,"Версии модов и настроек",23,188,548,39,14,bright,true);
   var versions=Put(f,new CampSelect{DropDownStyle=ComboBoxStyle.DropDownList},23,235,556,33);
   if(Directory.Exists(root+"/snapshots"))versions.Items.AddRange(Directory.GetDirectories(root+"/snapshots").Select(Path.GetFileName).Where(n=>!n.StartsWith(".")).OrderByDescending(n=>n).ToArray());
   if(versions.Items.Count>0)versions.SelectedIndex=0;
   Tap(f,"Сохранить версию",23,285,270,45,()=>work(()=>Snapshot(root),()=>status.Text="Версия сохранена."));
   Tap(f,"Восстановить",304,285,275,45,()=>{
    string id=versions.Text;
    if(CampMessage.Show(f,"Загрузить версию "+id+"? Текущие моды и настройки сохранятся отдельной версией.","Восстановление",MessageBoxButtons.YesNo)==DialogResult.Yes)
     work(()=>RestoreSnapshot(root,id),()=>{LoadMods();status.Text="Версия восстановлена.";});
   }).Enabled=versions.Items.Count>0;
   Txt(f,"Версии включают моды, конфигурацию, скрипты, шейдеры и ресурспаки клиента. Миры и сервер остаются без изменений.",24,342,556,70,10,muted);
   Tap(f,"Диагностика, проверка и резервные копии",23,421,556,45,()=>{f.Close();packs.SelectedItem=name;BeginInvoke((Action)Workshop);});
   Popup(f);RefreshHome();
  }
 }
}
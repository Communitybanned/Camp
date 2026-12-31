using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Drawing;
using System.Windows.Forms;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.IO.Compression;
partial class Camp {
 static Dictionary<string,string> Fingerprints(string dir){
  CheckPlain(dir);
  var map=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
  foreach(var file in Directory.GetFiles(dir,"*.jar")){
   CheckPlain(file);map[Path.GetFileName(file)]=FileDigest(file,256);
  }
  return map;
 }
 static string[] Changes(Dictionary<string,string> before,Dictionary<string,string> after){
  return before.Keys.Union(after.Keys,StringComparer.OrdinalIgnoreCase).OrderBy(n=>n)
   .Where(n=>!after.ContainsKey(n)||!before.ContainsKey(n)||before[n]!=after[n])
   .Select(n=>(!before.ContainsKey(n)?"+ Добавлен   ":!after.ContainsKey(n)?"− Удалён   ":"~ Изменён   ")+n).ToArray();
 }
 static Dictionary<string,string> ReadHashes(string path){
  var files=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
  foreach(var line in File.ReadAllLines(path)){
   if(line.Length<=65||line[64]!='\t'||!Regex.IsMatch(line.Substring(0,64),"^[a-f0-9]{64}$"))throw new IOException("Повреждён список контрольных сумм.");
   files.Add(line.Substring(65),line.Substring(0,64));
  }
  return files;
 }
 static string[] Seal(string root){
  var map=Fingerprints(root+"/client/mods");
  var lines=map.Select(k=>k.Value+"\t"+k.Key).ToArray();
  File.WriteAllLines(root+"/.camp-sha256",lines);
  return lines;
 }
 static string CompareSides(List<ModMeta> client,List<ModMeta> host){
  var result=new List<string>();
  foreach(var a in client.Where(m=>!m.ClientOnly&&m.Id!=null)){
   var b=host.FirstOrDefault(x=>x.Id==a.Id);
   if(b==null)result.Add("Только на клиенте • "+a.FileName);
   else if(a.FileName!=b.FileName)result.Add("Разные файлы • "+a.FileName+" / "+b.FileName);
  }
  foreach(var m in host.Where(m=>m.Id!=null&&!client.Any(x=>x.Id==m.Id)))result.Add("Только на сервере • "+m.FileName);
  return result.Count==0?"Различий по известным ID не найдено.":"Проверь стороны. Некоторые различия допустимы.\r\n"+string.Join("\r\n",result);
 }
 static string CrashHint(string text,IEnumerable<ModMeta> mods){
  var evidence=Regex.Split(text,@"\r?\n").Where(s=>Regex.IsMatch(s,@"(?i)failure message|suspected mod|mod file:|caused by:|mixin .*failed|from mod |modid:|mod id:")).Reverse().Take(50).ToArray();
  var suspects=mods.Where(m=>m.Id!=null&&m.Id.Length>=3&&evidence.Any(s=>s.IndexOf(m.FileName,StringComparison.OrdinalIgnoreCase)>=0||Regex.IsMatch(s,@"(?i)(?<![\w-])"+Regex.Escape(m.Id)+@"(?![\w-])"))).Select(m=>m.FileName).Distinct().Take(5);
  return Diagnosis(text)+"\r\nУпомянутые в ошибке моды (причина не доказана): "+(suspects.Any()?string.Join(", ",suspects):"не определены")+"\r\n"+string.Join("\r\n",evidence.Take(5).Select(s=>s.Substring(0,Math.Min(260,s.Length))));
 }
 static string ReadCrash(string dir){
  var path=dir+"/crash-reports";
  string latest=dir+"/logs/latest.log";
  var report=Directory.Exists(path)?Directory.GetFiles(path,"*.txt").OrderByDescending(File.GetLastWriteTimeUtc).FirstOrDefault():null;
  if(report!=null&&File.GetLastWriteTimeUtc(report)>=File.GetLastWriteTimeUtc(latest).AddMinutes(-5))return TailLog(report)+"\n"+TailLog(latest);
  return TailLog(latest);
 }
 static void RepairSelection(string root,string[] names){
  if(names.Length==0)throw new IOException("Нет подтверждённых кандидатов для отключения.");
  Snapshot(root);ToggleFiles(root+"/client/mods",names,false);
 }
 static void JournalMods(string root){
  string path=root+"/.camp-files",dir=root+"/client/mods";
  var files=Directory.GetFiles(dir,"*.jar").Select(Path.GetFileName).OrderBy(n=>n).ToArray();
  if(File.Exists(path)){
   var prior=File.ReadAllLines(path);
   if(prior.SequenceEqual(files))return;
   var delta=files.Except(prior).Select(x=>"+ "+x).Concat(prior.Except(files).Select(x=>"− "+x));
   File.AppendAllLines(root+"/.camp-changes",delta.Select(x=>DateTime.Now.ToString("yyyy-MM-dd HH:mm")+"   "+x));
  }
  File.WriteAllLines(path,files);
 }
 static void ExportFolder(string src,string zip,bool world){WriteArchive(src,zip,world,null);}
 static void WriteArchive(string src,string zip,bool world,Platform prism){
  if(Path.GetFullPath(zip).StartsWith(Path.GetFullPath(src).TrimEnd('\\','/')+"\\",StringComparison.OrdinalIgnoreCase))throw new IOException("Сохрани ZIP за пределами исходной папки.");
  CheckPlain(src);string tmp=zip+"."+Guid.NewGuid().ToString("N")+".partial";
  try{
   using(var z=ZipFile.Open(tmp,ZipArchiveMode.Create)){
    Action<string,string> add=null;
    add=(folder,prefix)=>{
     CheckPlain(folder);
     foreach(var file in Directory.GetFiles(folder)){
      CheckPlain(file);
      if(Path.GetFileName(file)!="session.lock")z.CreateEntryFromFile(file,prefix+Path.GetFileName(file),CompressionLevel.Fastest);
     }
     foreach(var child in Directory.GetDirectories(folder))add(child,prefix+Path.GetFileName(child)+"/");
    };
    if(prism!=null){
     var components=new System.Collections.Generic.List<object>{new{uid="net.minecraft",version=prism.Game}};
     if(!prism.Forge)components.Add(new{uid="net.fabricmc.intermediary",version=prism.Game});
     components.Add(new{uid=prism.Forge?"net.minecraftforge":prism.Fabric?"net.fabricmc.fabric-loader":"org.quiltmc.quilt-loader",version=prism.Version});
     using(var w=new StreamWriter(z.CreateEntry("Camp/mmc-pack.json").Open()))w.Write(new System.Web.Script.Serialization.JavaScriptSerializer().Serialize(new{formatVersion=1,components=components}));
     using(var w=new StreamWriter(z.CreateEntry("Camp/instance.cfg").Open()))w.Write("InstanceType=OneSix\nname="+Directory.GetParent(src).Name+"\n");
    }
    if(world)add(src,"");else foreach(string part in parts)if(Directory.Exists(src+"/"+part))add(src+"/"+part,(prism==null?"":"Camp/.minecraft/")+part+"/");
   }
   File.Move(tmp,zip);
  }finally{if(File.Exists(tmp))File.Delete(tmp);}
 }
 async Task ExportPrism(string dir){
  using(var d=new SaveFileDialog{Title="Экспорт для Prism Launcher",FileName="Camp-Prism.zip",Filter="ZIP|*.zip"}){
   if(d.ShowDialog(this)!=DialogResult.OK)return;
   string path=d.FileName;Enabled=false;
   await Task.Run(()=>WriteArchive(dir,path,false,Platform.Read(dir)));
   CampMessage.Show(this,"Архив готов. В Prism Launcher добавь сборку через импорт ZIP. Миры не включены.","Camp");
  }
 }
 void Workshop(){
  string name=packs.Text,dir=Client,root=Path.GetDirectoryName(dir),hostRoot=server;
  using(var f=new Form{Text="Диагностика и защита   /   "+name,Font=Font,BackColor=ink,ClientSize=new Size(822,546)}){
   var body=Put(f,new TextBox{ReadOnly=true,Multiline=true,BackColor=rail,ForeColor=bright,ScrollBars=ScrollBars.Vertical,BorderStyle=BorderStyle.None},24,69,773,257);
   Txt(f,ProfileLabel(dir)+"   •   Рекомендация: "+SuggestedRam(dir)+" ГБ из "+PhysicalGB()+" ГБ",24,12,770,42,13,bright,true);
   bool busy=false;f.FormClosing+=(s,e)=>{if(busy)e.Cancel=true;};
   Action<Func<string>> load=async get=>{
    if(busy)return;
    try{busy=true;f.Enabled=false;body.Text="Проверка…";body.Text=await Task.Run(get);body.SelectionStart=0;body.ScrollToCaret();}
    catch(Exception e){body.Text=e.GetBaseException().Message;}finally{busy=false;f.Enabled=true;}
   };
   Func<List<ModMeta>> inspect=()=>InspectAll(dir,Platform.Read(dir),true);
   Func<string> crash=()=>CrashHint(ReadCrash(dir),inspect());
   Tap(f,"Почему вылетело",24,343,186,45,()=>load(crash));
   Tap(f,"Сверить сервер",219,343,186,45,()=>load(()=>!CanHost(name)?"Для профиля нет локального сервера.":CompareSides(inspect(),InspectAll(hostRoot,Platform.Read(hostRoot),true))));
   Tap(f,"История модов",414,343,186,45,()=>load(()=>{JournalMods(root);var file=root+"/.camp-changes";return File.Exists(file)?string.Join("\r\n",File.ReadAllLines(file).Reverse().Take(300)):"Список сохранён. История появится после изменений."; }));
   Tap(f,"Проверить файлы",609,343,188,45,()=>load(()=>{
    string file=root+"/.camp-sha256";if(!File.Exists(file))return "Сначала создай эталон для проверенной сборки.";
    var d=Changes(ReadHashes(file),Fingerprints(dir+"/mods"));return d.Length==0?"Все активные JAR совпадают с эталоном SHA-256.":string.Join("\r\n",d);
   }));
   Tap(f,"Создать эталон",24,398,186,45,()=>{CheckIdle();if(CampMessage.Show(f,"Заменить эталон SHA-256 списком текущих JAR?","Контроль файлов",MessageBoxButtons.YesNo)==DialogResult.Yes)load(()=>"Записано файлов: "+Seal(root).Length);});
   Tap(f,"Сравнить версию",219,398,186,45,()=>{
    string store=root+"/snapshots";if(!Directory.Exists(store))throw new IOException("Сначала сохрани версию через настройки карточки.");
    using(var d=new FolderBrowserDialog{SelectedPath=store,Description="Выбери папку сохранённой версии для сравнения с текущей"}){
     if(d.ShowDialog(f)!=DialogResult.OK)return;string src=d.SelectedPath;
     if(!Directory.GetDirectories(store).Contains(src))throw new IOException("Выбери версию этого профиля.");
     load(()=>{var change=Changes(Fingerprints(src+"/mods"),Fingerprints(dir+"/mods"));return change.Length==0?"JAR совпадают.":string.Join("\r\n",change);});
    }
   });
   Tap(f,"Копия мира",414,398,186,45,()=>{
    CheckIdle();string source;
    using(var d=new FolderBrowserDialog{SelectedPath=dir+"/saves",Description="Выбери остановленный мир с level.dat"}){
     if(d.ShowDialog(f)!=DialogResult.OK)return;source=d.SelectedPath;
    }
    if(!File.Exists(source+"/level.dat"))throw new IOException("Папка не содержит level.dat.");
    using(var d=new FolderBrowserDialog{SelectedPath=Environment.GetEnvironmentVariable("OneDrive")??root,Description="Папка для ZIP. Для облака выбери синхронизируемую папку."}){
     if(d.ShowDialog(f)!=DialogResult.OK)return;
     var dest=Path.Combine(d.SelectedPath,Path.GetFileName(source)+"-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+".zip");
     if(dest.StartsWith(source+"\\",StringComparison.OrdinalIgnoreCase))throw new IOException("Выбери папку вне мира.");
     if(CampMessage.Show(f,"Сохранить мир вместе с данными игроков в "+dest+"? Облачная папка может синхронизироваться.","Резервная копия",MessageBoxButtons.YesNo)!=DialogResult.Yes)return;
     load(()=>{using(var guard=File.Exists(source+"/session.lock")?File.Open(source+"/session.lock",FileMode.Open,FileAccess.Read,FileShare.None):null)ExportFolder(source,dest,true);return "ZIP создан: "+dest;});
    }
   });
   Tap(f,"Исправить",609,398,188,45,async ()=>{
    try{
     CheckIdle();busy=true;f.Enabled=false;
     var list=await Task.Run(inspect);
     string[] bad=list.Where(x=>x.Issue!=null).Select(x=>x.FileName).ToArray();f.Enabled=true;
     if(bad.Length==0){body.Text="Нет однозначных исправлений. Выбери «Анализатор» для рекомендаций.";return;}
     if(CampMessage.Show(f,"Сохранить версию клиента и отключить эти JAR?\r\n"+string.Join("\r\n",bad.Take(12))+"\r\nВсего: "+bad.Length+". Сохранения не изменятся.","Исправить",MessageBoxButtons.YesNo)!=DialogResult.Yes)return;
     f.Enabled=false;await Task.Run(()=>RepairSelection(root,bad));body.Text="Отключено: "+bad.Length+". Откат — в настройках сборки.";scanKey=null;LoadMods();RefreshHome();
    }catch(Exception e){body.Text=e.GetBaseException().Message;}finally{busy=false;f.Enabled=true;}
   },true);
   Tap(f,"Анализатор",24,455,376,54,()=>{f.Close();BeginInvoke((Action)(()=>{Navigate(2);side.Checked=false;ScanPack(true);}));});
   Tap(f,"Обновить моды",410,455,387,54,()=>{f.Close();BeginInvoke((Action)BatchMods);},true);
   f.Shown+=delegate{load(crash);};Popup(f);
  }
 }
}
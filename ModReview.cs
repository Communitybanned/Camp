using System;
using System.IO;
using System.IO.Compression;
using System.Collections.Generic;
using System.Linq;
using System.Drawing;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using System.Threading.Tasks;

partial class Camp {
 class ModMeta {
  public string FileName,Id,Loader,Game,Issue;
  public bool ClientOnly;
  public string Version;
  public List<string> ClientNeeds=new List<string>();
  public List<Constraint> Rules=new List<Constraint>();
  public List<string> Names=new List<string>(),Needs=new List<string>();
  public override string ToString(){return (ClientOnly?"[клиент] ":Issue!=null?"[проверить] ":Loader==null?"[?] ":"")+FileName;}
 }
 class FabricMeta {
  public string version{get;set;} public Dictionary<string,object> breaks{get;set;} public Dictionary<string,object> conflicts{get;set;}
  public string id{get;set;}public string environment{get;set;}
  public string[] provides{get;set;}
  public Dictionary<string,object> depends{get;set;}
  public Dictionary<string,string>[] jars{get;set;}
 }
 static string EntryText(ZipArchiveEntry entry,int limit=1048576){
  if(entry==null)return null;
  if(entry.Length>limit)throw new IOException("Слишком большой файл описания "+entry.Name);
  using(var reader=new StreamReader(entry.Open()))return reader.ReadToEnd();
 }
 static string TomlField(string text,string key){
  return Regex.Match(text,@"(?im)^\s*"+key+@"\s*=\s*[""']?([^""'#\r\n]+)").Groups[1].Value.Trim();
 }
 static void FabricNames(ZipArchive z,FabricMeta data,ModMeta m,int depth){
  if(!string.IsNullOrEmpty(data.id))m.Names.Add(data.id);
  if(data.provides!=null)m.Names.AddRange(data.provides);
  if(data.jars==null||depth>0)return;
  foreach(var item in data.jars.Take(256)){
   string name;if(!item.TryGetValue("file",out name))continue;
   var e=z.GetEntry(name);if(e==null||e.Length>8000000)continue;
   using(var mem=new MemoryStream()){
    using(var input=e.Open())input.CopyTo(mem);
    mem.Position=0;
    using(var nested=new ZipArchive(mem,ZipArchiveMode.Read)){
     var meta=EntryText(nested.GetEntry("fabric.mod.json"));
     if(meta!=null)FabricNames(nested,new JavaScriptSerializer().Deserialize<FabricMeta>(meta),m,depth+1);
    }
   }
  }
 }
 static ModMeta InspectMod(string file,string prefer,bool full){
  var m=new ModMeta{FileName=Path.GetFileName(file)};
  try{
   CheckPlain(file);
   using(var z=ZipFile.OpenRead(file)){
    var fabric=z.GetEntry("fabric.mod.json");
    var neo=z.GetEntry("META-INF/neoforge.mods.toml");
    var forge=z.GetEntry("META-INF/mods.toml");
    if(prefer=="Forge"&&forge!=null)neo=null;
    if(prefer=="Forge"&&forge==null&&z.GetEntry("META-INF/services/net.minecraftforge.forgespi.locating.IModLocator")!=null||
       prefer=="NeoForge"&&neo==null&&z.GetEntry("META-INF/services/net.neoforged.neoforgespi.locating.IModLocator")!=null){
     m.Loader=prefer;m.Id=Path.GetFileNameWithoutExtension(file);return m;
    }
    if(full&&prefer!="Fabric"){
     long budget=32000000;
     foreach(var nested in z.Entries.Where(x=>x.FullName.StartsWith("META-INF/jarjar/")&&x.Name.EndsWith(".jar")).Take(64)){
      if(nested.Length>budget)continue;
      budget-=nested.Length;
      using(var mem=new MemoryStream()){
       using(var input=nested.Open()){
        byte[] chunk=new byte[65536];int n;while((n=input.Read(chunk,0,chunk.Length))>0){if(mem.Length+n>nested.Length)throw new IOException("Недопустимый размер библиотеки.");mem.Write(chunk,0,n);}
       }
       mem.Position=0;
       using(var jar=new ZipArchive(mem,ZipArchiveMode.Read)){
        string metadata=EntryText(jar.GetEntry("META-INF/mods.toml")??jar.GetEntry("META-INF/neoforge.mods.toml"));
        if(metadata!=null)foreach(string entry in Regex.Split(metadata,@"(?m)^\s*\[\["))if(entry.StartsWith("mods]]"))m.Names.Add(TomlField(entry,"modId"));
       }
      }
     }
    }
    if(fabric!=null&&(prefer=="Fabric"||neo==null&&forge==null)){
     var data=new JavaScriptSerializer().Deserialize<FabricMeta>(EntryText(fabric));
     m.Loader="Fabric";m.Id=data.id;m.Version=data.version;
     if(data.breaks!=null)foreach(var x in data.breaks)m.Rules.Add(new Constraint(x.Key,Spec(x.Value),"hard"));
     if(data.conflicts!=null)foreach(var x in data.conflicts)m.Rules.Add(new Constraint(x.Key,Spec(x.Value),"soft"));m.ClientOnly=data.environment=="client";
     if(full)FabricNames(z,data,m,0);
     if(data.depends!=null)foreach(var pair in data.depends){
      if(pair.Key=="minecraft")m.Game=pair.Value as string;
      else{m.Needs.Add(pair.Key);m.Rules.Add(new Constraint(pair.Key,Spec(pair.Value),"need"));}
     }
    }else if(neo!=null||forge!=null){
     m.Loader=neo!=null?"NeoForge":"Forge";
     var text=EntryText(neo??forge);
     foreach(var block in Regex.Split(text,@"(?m)^\s*\[\[")){
      if(block.StartsWith("mods]]")){
       string id=TomlField(block,"modId");if(id!=""){m.Names.Add(id);if(m.Id==null){m.Id=id;m.Version=TomlField(block,"version");}}
      }else if(block.StartsWith("dependencies.")){
       var id=TomlField(block,"modId");
       if(id=="minecraft")m.Game=TomlField(block,"versionRange");
       else if(id!=""){
        var type=TomlField(block,"type");string range=TomlField(block,"versionRange");
        if(range!=""&&char.IsDigit(range[0]))range=">="+range;
        if(type=="incompatible"||type=="discouraged")m.Rules.Add(new Constraint(id,range,type=="incompatible"?"hard":"soft"));
        else if(TomlField(block,"mandatory")=="true"||type=="required"){
         if(TomlField(block,"side")=="CLIENT")m.ClientNeeds.Add(id);else m.Needs.Add(id);
         m.Rules.Add(new Constraint(id,range,"need"));
        }
       }
      }
     }
    }
   }
  }catch(Exception e){m.Issue="Ошибка чтения JAR: "+e.Message;}
  return m;
 }
 static bool WrongGame(string spec,string game){
  Version actual=Version.Parse(game),required;
  var exact=Regex.Match(spec,@"^\s*[\[= ]*(1\.\d+\.\d+)\]?\s*$");
  if(exact.Success)return exact.Groups[1].Value!=game;
  var range=Regex.Match(spec,@"^\s*([\[(])\s*([\d.]*)\s*,\s*([\d.]*)\s*([\])])\s*$");
  if(range.Success){
   if(Version.TryParse(range.Groups[2].Value,out required)&&(actual<required||actual==required&&range.Groups[1].Value=="("))return true;
   if(Version.TryParse(range.Groups[3].Value,out required)&&(actual>required||actual==required&&range.Groups[4].Value==")"))return true;
  }
  if(Regex.IsMatch(spec,@"^\s*>=\s*\d+\.\d+\.\d+\s*$")&&Version.TryParse(spec.Trim().Substring(2).Trim(),out required))return actual<required;
  return false;
 }
 static List<ModMeta> InspectAll(string dir,Platform p,bool full){
  var list=new List<ModMeta>();
  if(!Directory.Exists(dir+"/mods"))return list;
  var excluded=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
  string exclusions=dir+"/config/camp-client-only.txt";
  if(File.Exists(exclusions)&&new FileInfo(exclusions).Length<1048576)excluded.UnionWith(File.ReadAllLines(exclusions));
  foreach(var file in Directory.GetFiles(dir+"/mods","*.jar").OrderBy(x=>x)){
   var m=InspectMod(file,p==null?null:p.Loader,full);
   if(excluded.Contains(m.FileName)||new[]{"sodium","iris","oculus","embeddium","rubidium","modmenu","entityculling","betterf3","reeses-sodium-options","sodium-extra"}.Contains(m.Id))m.ClientOnly=true;
   if(p!=null&&m.Loader!=null&&m.Loader!=p.Loader)m.Issue="Нужен "+m.Loader+", выбран "+p.Loader;
   if(p!=null&&m.Game!=null){
    if(WrongGame(m.Game,p.Game))m.Issue="Требуется Minecraft "+m.Game;
   }
   list.Add(m);
  }
  return list;
 }
 static Platform GuessPlatform(string dir,out string note){
  if(File.Exists(Path.Combine(dir,requirements))||IsRunecraft(dir)){
   note="Версия указана в сборке. Проверь её перед импортом.";return Platform.Read(dir);
  }
  var mods=InspectAll(dir,null,false);
  var votes=mods.Where(x=>x.Loader!=null).GroupBy(x=>x.Loader).OrderByDescending(x=>x.Count()).ToArray();
  note="Загрузчик не определён. Укажи версию из описания автора.";
  if(votes.Length==0)return null;
  string loader=votes[0].Key;
  note="По описаниям модов подходит "+loader+" ("+votes[0].Count()+" из "+mods.Count+"). "+(votes.Length>1?"Найдены разные загрузчики. Проверь совместимость.":"Проверь версию игры перед импортом.");
  if(loader=="Fabric")return Runtimes()[mods.Count(m=>m.Game!=null&&m.Game.Contains("1.21"))>mods.Count(m=>m.Game!=null&&m.Game.Contains("1.20"))?3:2];
  return Runtimes()[loader=="NeoForge"?4:1];
 }
 static string CheckMods(IEnumerable<ModMeta> selected){
  var mods=selected.ToArray();
  var ids=new HashSet<string>(new[]{"minecraft","forge","neoforge","fabricloader","java","javafml","fml","lowcodefml"},StringComparer.OrdinalIgnoreCase);
  var issues=new List<string>();
  foreach(var m in mods){
   if(m.Issue!=null)issues.Add(m.FileName+" — "+m.Issue);
   if(m.Id!=null&&!ids.Add(m.Id))issues.Add("Повторяется мод "+m.Id+" в "+m.FileName);
  }
  foreach(var m in mods)ids.UnionWith(m.Names);
  foreach(var m in mods)foreach(var need in m.Needs.Distinct())if(!ids.Contains(need))issues.Add((m.Id??m.FileName)+" → не найден "+need);
  return string.Join("\r\n",issues.Distinct().Take(200));
 }
 async void ReviewMods(string name,bool install){
  if(install&&(managed!=null||backingUp||CanHost(name)))return;
  string dir=install?"Packs/"+name+"/client":side.Checked?server:Client;
  try{
   Enabled=false;status.Text="Читаю описания модов…";
   Platform p=Platform.Read(dir);
   var list=await Task.Run(()=>InspectAll(dir,p,true));
   Enabled=true;
   if(list.Count==0){status.Text="В выбранной папке нет модов.";return;}
   using(var f=new Form{Text=install?"Моды для сервера":"Проверка модов",Font=Font,ClientSize=new Size(734,510),BackColor=ink}){
    Txt(f,p.Label,22,10,690,33,14,bright,true);
    Txt(f,install?"Сними галочки с модов интерфейса и графики. Не все авторы отмечают клиентские моды. [?] означает, что загрузчик не определён.":"Проверка читает описания JAR. Вложенные библиотеки и диапазоны версий распознаются не всегда. Меняй выбор для проверки без удаления файлов.",22,48,690,56,10,muted);
    var box=Put(f,new CheckedListBox{BackColor=rail,ForeColor=bright,BorderStyle=BorderStyle.None,CheckOnClick=true,HorizontalScrollbar=true},23,112,688,184);
    var report=Put(f,new TextBox{ReadOnly=true,Multiline=true,ScrollBars=ScrollBars.Vertical,BackColor=tile,ForeColor=bright,BorderStyle=BorderStyle.None},23,318,688,109);
    foreach(var m in list)box.Items.Add(m,!install||(!m.ClientOnly&&m.Issue==null));
    Action update=()=>{
     var issues=CheckMods(box.CheckedItems.Cast<ModMeta>());
     report.Text="Выбрано "+box.CheckedItems.Count+" из "+list.Count+"\r\n"+(issues==""?"Явных конфликтов в описаниях нет. Совместимость проверяется при запуске.":issues);
    };
    update();box.ItemCheck+=delegate{f.BeginInvoke(update);};
    Tap(f,install?"Отмена":"Закрыть",23,446,186,44,()=>f.Close());
    if(install)Tap(f,"Подготовить сервер",399,446,312,44,()=>{
     if(box.CheckedItems.Count==0){report.Text="Выбери хотя бы один мод.";return;}
     if(CheckMods(box.CheckedItems.Cast<ModMeta>())!=""&&CampMessage.Show(f,"Есть предупреждения. Сервер может не запуститься. Продолжить?","Проверка модов",MessageBoxButtons.YesNo)!=DialogResult.Yes)return;
     f.DialogResult=DialogResult.OK;
    },true);
    if(Popup(f)==DialogResult.OK&&install){
     var selected=box.CheckedItems.Cast<ModMeta>().Select(m=>m.FileName).ToArray();
     BeginInvoke((Action)(()=>AutoServer(name,selected)));
    }
   }
   status.Text="Проверено модов: "+list.Count;
  }catch(Exception e){CampMessage.Show(this,e.GetBaseException().Message,"Проверка модов");}
  finally{Enabled=true;}
 }
}
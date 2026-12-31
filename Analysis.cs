using System;
using System.IO;
using System.Drawing;
using System.Windows.Forms;
using System.Linq;
using System.Threading.Tasks;
using System.Collections.Generic;
using System.Text.RegularExpressions;
partial class Camp {
 class Constraint {
  public string Id,Range,Kind;
  public Constraint(string id,string range,string kind){Id=id;Range=range;Kind=kind;}
 }
 class Finding {
  public string File,Title,Advice,Search;
  public bool Error,Missing;
  public override string ToString(){return (Error?"Ошибка   •   ":"Проверить   •   ")+Title;}
 }
 static bool? Fits(string value,string spec){
  if(spec=="*"||spec=="")return true;
  if(string.IsNullOrEmpty(value)||spec==null)return null;
  value=value.Split('+')[0];
  Version have,want;
  if(!Version.TryParse(value,out have))return null;
  spec=spec.Trim();
  if(spec.Contains("||")){
   var tests=spec.Split(new[]{"||"},StringSplitOptions.None).Select(x=>Fits(value,x.Trim())).ToArray();
   if(tests.Contains(true))return true;if(tests.Contains(null))return null;return false;
  }
  var range=Regex.Match(spec,@"^([\[(])\s*([\d.]*)\s*,\s*([\d.]*)\s*([\])])$");
  if(range.Success){
   if(range.Groups[2].Length>0){if(!Version.TryParse(range.Groups[2].Value,out want))return null;if(have<want||have==want&&spec[0]=='(')return false;}
   if(range.Groups[3].Length>0){if(!Version.TryParse(range.Groups[3].Value,out want))return null;if(have>want||have==want&&spec.EndsWith(")"))return false;}
   return true;
  }
  if(spec.Contains(" ")){
   var tests=spec.Split(new[]{' '},StringSplitOptions.RemoveEmptyEntries).Select(x=>Fits(value,x)).ToArray();
   if(tests.Contains(false))return false;if(tests.Contains(null))return null;return true;
  }
  if(spec.EndsWith(".x")||spec.EndsWith(".*"))return value.StartsWith(spec.Substring(0,spec.Length-1),StringComparison.Ordinal);
  var m=Regex.Match(spec,@"^(>=|<=|>|<|=)?(\d+(?:\.\d+){1,3})$");
  if(!m.Success||!Version.TryParse(m.Groups[2].Value,out want))return null;
  switch(m.Groups[1].Value){case ">=":return have>=want;case "<=":return have<=want;case ">":return have>want;case "<":return have<want;default:return have==want;}
 }
 static string Spec(object value){
  var items=value as System.Collections.IEnumerable;
  return value is string?(string)value:items==null?null:string.Join("||",items.Cast<object>().Select(x=>x.ToString()));
 }
 static List<Finding> Analyze(List<ModMeta> mods,Platform p,bool host){
  var result=new List<Finding>();
  var known=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase){{"minecraft",p.Game},{"java",p.Java},{"fml",null},{"javafml",null},{"lowcodefml",null}};
  known[p.Fabric?"fabricloader":p.Loader.ToLowerInvariant()]=p.Version;
  foreach(var m in mods){
   foreach(string id in m.Names.Concat(new[]{m.Id}).Where(x=>!string.IsNullOrEmpty(x)))if(!known.ContainsKey(id)||id==m.Id)known[id]=id==m.Id?m.Version:null;
   if(m.Issue!=null)result.Add(new Finding{File=m.FileName,Error=true,Title=m.FileName+" — "+m.Issue,Advice="Проверь файл и замени его версией для "+p.Label+".",Search=m.Id});
   if(host&&m.ClientOnly)result.Add(new Finding{File=m.FileName,Title=m.FileName+" — вероятно, только для клиента",Advice="Отключи на сервере и проверь запуск. Клиентскую копию оставь."});
   if(m.Id==null&&m.Issue==null)result.Add(new Finding{File=m.FileName,Title=m.FileName+" — нет распознанного описания",Advice="Проверь страницу мода. Это может быть библиотека или неподдерживаемый загрузчик."});
  }
  foreach(var group in mods.Where(x=>x.Id!=null).GroupBy(x=>x.Id).Where(g=>g.Count()>1))
   result.Add(new Finding{File=string.Join(", ",group.Select(x=>x.FileName)),Title="Повторяется "+group.Key,Error=true,Advice="Оставь одну подходящую версию. Остальные можно выключить в менеджере."});
  foreach(var m in mods){
   foreach(string need in m.Needs.Concat(host?Enumerable.Empty<string>():m.ClientNeeds).Distinct().Where(x=>!known.ContainsKey(x)))
    result.Add(new Finding{File=m.FileName,Search=need,Missing=true,Title=(m.Id??m.FileName)+" → не найден "+need,Advice="Проверь отключённые файлы или найди "+need+" в каталоге для "+p.Label+". Встроенные библиотеки могут не распознаться."});
   foreach(var rule in m.Rules){
    string v;if(!known.TryGetValue(rule.Id,out v))continue;
    bool? match=Fits(v,rule.Range);
    bool need=rule.Kind=="need";
    if(need&&match!=false||!need&&match==false)continue;
    result.Add(new Finding{File=m.FileName,Search=rule.Id,Error=match.HasValue&&rule.Kind!="soft",Title=m.Id+(need?" требует ":match==null?" • проверить совместимость с ":" конфликтует с ")+rule.Id+" "+rule.Range,Advice="Установлено: "+(v??"версия неизвестна")+". "+(need?"Подбери совместимую версию зависимости.":match==null?"Проверь указанный диапазон вручную.":"Отключи один из модов или подбери другую версию.")});
   }
  }
  return result.OrderByDescending(x=>x.Error).ThenByDescending(x=>x.Missing).ToList();
 }
 void WatchMods(){
  var ticker=new Timer{Interval=1800};
  bool busy=false;
  ticker.Tick+=async delegate{
   if(busy||current!=2||!Enabled||!Visible||packs.SelectedIndex<0)return;
   busy=true;string dir=Mods;
   try{
    string stamp=await Task.Run(()=>string.Join("|",new DirectoryInfo(dir).EnumerateFiles("*.jar").Select(x=>x.Name+":"+x.Length+":"+x.LastWriteTimeUtc.Ticks).OrderBy(x=>x)));
    if(IsDisposed||!Enabled||current!=2||dir!=Mods)return;
    if(lastFolder==dir&&stamp!=lastStamp){
     scanKey=null;LoadMods();if(filter.Text!="")ScanPack(false);
    }
    lastStamp=stamp;lastFolder=dir;
   }catch(IOException){}catch(UnauthorizedAccessException){}finally{busy=false;}
  };
  ticker.Start();Disposed+=delegate{ticker.Dispose();};
 }
 string lastFolder,lastStamp;
 Button analysis;
 int scanId;
 string scanKey;
 List<Finding> report;
 async void ScanPack(bool show){
  if(analysis==null||current!=2||packs.SelectedIndex<0)return;
  string dir=side.Checked?server:Client;bool host=side.Checked;
  int id=++scanId;
  try{
   var p=Platform.Read(dir);
   string key=dir+p.Spec+Directory.GetLastWriteTimeUtc(dir+"/mods").Ticks;
   if(show||key!=scanKey||report==null){
    analysis.Text="Проверяю…";
    var result=await Task.Run(()=>{if(!host)try{lock(typeof(Camp))JournalMods(Directory.GetParent(dir).FullName);}catch(IOException){}return Analyze(InspectAll(dir,p,true),p,host);});
    if(id!=scanId||IsDisposed)return;
    report=result;scanKey=key;
   }
   analysis.Text=report.Count==0?"Анализатор • OK":"Анализатор • "+report.Count;
   analysis.ForeColor=report.Count==0?bright:ember;
   if(show&&Enabled&&current==2&&dir==(side.Checked?server:Client))ShowReport(report,p);
  }catch(Exception e){if(!IsDisposed&&id==scanId){analysis.Text="Анализатор";status.Text=e.GetBaseException().Message;}}
 }
 void ShowReport(List<Finding> items,Platform p){
  using(var f=new Form{Text="Анализатор   /   "+packs.Text,Font=Font,BackColor=ink,ClientSize=new Size(750,513)}){
   Txt(f,p.Label+"    •    Ошибки: "+items.Count(x=>x.Error)+"    •    Проверить: "+items.Count(x=>!x.Error),24,10,700,45,13,bright,true);
   var list=Put(f,new ListBox{HorizontalScrollbar=true,IntegralHeight=false,BackColor=rail,ForeColor=bright,BorderStyle=BorderStyle.None},24,68,700,194);
   var note=Txt(f,"По метаданным проблем не найдено. Ошибки во время игры могут проявиться только при запуске.",24,268,697,145,11,muted);
   var search=Tap(f,"Найти в каталоге",24,439,225,47,()=>{
    var item=(Finding)list.SelectedItem;f.Close();BeginInvoke((Action)(()=>Browse(false,item.Search)));
   },true);search.Enabled=false;
   Tap(f,"Управлять файлами",260,439,235,47,()=>{f.Close();BeginInvoke((Action)FileManager);});
   Tap(f,"Закрыть",507,439,217,47,()=>f.Close());
   list.SelectedIndexChanged+=delegate{var item=list.SelectedItem as Finding;if(item!=null){note.Text=item.File+"\r\n"+item.Advice;search.Enabled=!string.IsNullOrEmpty(item.Search);}};
   list.Items.AddRange(items.ToArray());if(items.Count>0)list.SelectedIndex=0;
   Popup(f);
  }
 }
}
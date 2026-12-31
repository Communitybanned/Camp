using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Windows.Forms;
using System.Web.Script.Serialization;
using System.Threading.Tasks;
using System.Text.RegularExpressions;
partial class Camp {
 class Results {public Hit[] hits{get;set;}}
 class Hit {
  public string id{get;set;}public string project_type{get;set;}public string icon_url{get;set;}public object[] gallery{get;set;}
  public long downloads{get;set;}public long follows{get;set;}public long followers{get;set;}
  public string project_id{get;set;}public string title{get;set;}public string author{get;set;}
  public string description{get;set;}public string server_side{get;set;}public string client_side{get;set;}
  public override string ToString(){return title+"   /   "+author;}
 }
 class ModRelease {public Dependency[] dependencies{get;set;}public string project_id{get;set;}public string id{get;set;}public string version_type{get;set;} public ModArtifact[] files{get;set;}public string[] loaders{get;set;}public string[] game_versions{get;set;}}
 class ModArtifact {public bool primary{get;set;}public string filename{get;set;}public string url{get;set;}public long size{get;set;}public System.Collections.Generic.Dictionary<string,string> hashes{get;set;}}
 static T Api<T>(string path){
  using(var w=FreshWeb())return new JavaScriptSerializer{MaxJsonLength=16000000}.Deserialize<T>(w.DownloadString("https://api.modrinth.com/v2/"+path));
 }
 static Hit[] FindMods(string query,Platform p,bool host,string category){
  var facets=new[]{new[]{"project_type:mod"},new[]{"versions:"+p.Game},new[]{"categories:"+p.Loader.ToLowerInvariant()}};
  if(category!="")facets=facets.Concat(new[]{new[]{"categories:"+category}}).ToArray();
  return Api<Results>("search?limit=30&query="+Uri.EscapeDataString(query)+"&facets="+Uri.EscapeDataString(new JavaScriptSerializer().Serialize(facets))).hits.Where(x=>(host?x.server_side:x.client_side)!="unsupported").ToArray();
 }
 static ModArtifact ResolveMod(string id,Platform p){
  if(!Regex.IsMatch(id,@"\A[a-zA-Z0-9]+\z"))throw new IOException("Некорректный проект.");
  string loader=p.Loader.ToLowerInvariant();
  var versions=Api<ModRelease[]>("project/"+id+"/version?loaders="+Uri.EscapeDataString("[\""+loader+"\"]")+"&game_versions="+Uri.EscapeDataString("[\""+p.Game+"\"]"));
  var file=versions.Where(x=>x.version_type=="release"&&x.loaders.Contains(loader)&&x.game_versions.Contains(p.Game)).SelectMany(x=>x.files.OrderByDescending(y=>y.primary)).FirstOrDefault(y=>y.filename.EndsWith(".jar")&&y.filename==Path.GetFileName(y.filename)&&ModHost(y.url)&&y.hashes.ContainsKey("sha512"));
  if(file==null)throw new IOException("Нет стабильного JAR для выбранной версии.");
  return file;
 }
 static void InstallCatalogMod(ModArtifact file,string folder,Platform p){
  string dest=Path.Combine(folder,SafePart("mods/"+file.filename));
  if(File.Exists(dest))throw new IOException("Этот файл уже установлен.");
  string tmp=Path.Combine(folder,"mods",Path.GetRandomFileName());
  try{
   DownloadMod(file.url,tmp,file.hashes["sha512"],file.size);
   var m=InspectMod(tmp,p.Loader,false);
   if(m.Issue!=null)throw new IOException(m.Issue);
   if(m.Id!=null&&Directory.GetFiles(folder+"/mods","*.jar").Any(x=>InspectMod(x,p.Loader,false).Id==m.Id))throw new IOException("Другая версия "+m.Id+" уже установлена. Проверь список модов.");
   File.Move(tmp,dest);
  }finally{if(File.Exists(tmp))File.Delete(tmp);}
 }
 void Catalog(){Browse(false);}
 void Browse(bool pack,string preset=""){
  bool host=!pack&&side.Checked;
  string folder=host?server:Client;
  var p=Platform.Read(folder);
  using(var f=new Form{Text="Каталог Modrinth",ClientSize=new Size(714,496),Font=Font,BackColor=ink}){
   Txt(f,pack?"СБОРКИ   /   Modrinth":(host?"СЕРВЕР":"КЛИЕНТ")+"    /    "+p.Label,24,10,334,38,10,ember,true);
   var categories=Put(f,new CampSelect{DropDownStyle=ComboBoxStyle.DropDownList},366,12,322,35);
   categories.Items.AddRange(new[]{"Все категории","Магия","Приключения","Оптимизация","Мир и биомы","Снаряжение","Технологии","Библиотеки"});
   categories.SelectedIndex=0;categories.Visible=!pack;
   var q=Put(f,new TextBox{MaxLength=100,BackColor=tile,ForeColor=bright,Font=new Font("Segoe UI",13)},25,64,495,39);
   var list=Put(f,new ListBox{BackColor=rail,ForeColor=bright,BorderStyle=BorderStyle.None,HorizontalScrollbar=true,Font=new Font("Segoe UI",11)},24,116,664,203);
   var info=Txt(f,"Введи название или нажми «Найти», чтобы увидеть популярные проекты.",25,322,660,93,10,muted);info.UseMnemonic=false;
   bool busy=false;
   var find=Tap(f,"Найти",536,56,152,45,delegate{},true);f.AcceptButton=find;
   var add=Tap(f,"Установить",411,430,277,46,delegate{},true);
   Tap(f,"Закрыть",24,430,179,46,()=>f.Close());
   Action refresh=()=>{find.Enabled=list.Enabled=!busy;add.Enabled=!busy&&list.SelectedItem!=null;};
   f.FormClosing+=(s,e)=>{if(busy)e.Cancel=true;};
   list.SelectedIndexChanged+=delegate{var h=list.SelectedItem as Hit;if(h!=null)info.Text=h.description;refresh();};
   find.Click+=async delegate{
    string query=q.Text.Trim(),category=new[]{"","magic","adventure","optimization","worldgen","equipment","technology","library"}[categories.SelectedIndex];busy=true;list.Items.Clear();refresh();info.Text="Поиск на Modrinth…";
    try{var items=await Task.Run(()=>pack?Api<Results>("search?limit=30&query="+Uri.EscapeDataString(query)+"&facets="+Uri.EscapeDataString("[[\"project_type:modpack\"]]")).hits:FindMods(query,p,host,category));list.Items.AddRange(items);if(items.Length>0)list.SelectedIndex=0;else info.Text="Совместимых модов не найдено.";}
    catch(Exception e){info.Text=e.GetBaseException().Message;}finally{busy=false;refresh();}
   };
   add.Click+=async delegate{
    var h=list.SelectedItem as Hit;if(h==null||busy)return;
    if(host&&managed!=null||!host&&game!=null&&!game.HasExited){info.Text="Останови сервер или закрой игру перед установкой.";return;}
    busy=true;refresh();info.Text="Поиск стабильной версии…";
    try{
     if(pack){
      var archive=await Task.Run(()=>Api<ModRelease[]>("project/"+h.project_id+"/version").Where(v=>v.version_type=="release"&&Runtimes().Any(r=>v.game_versions.Contains(r.Game)&&v.loaders.Contains(r.Loader.ToLowerInvariant()))).SelectMany(v=>v.files).FirstOrDefault(a=>a.filename.EndsWith(".mrpack")&&ModHost(a.url)&&a.hashes.ContainsKey("sha512")));
      if(archive==null)throw new IOException("Нет стабильной версии для поддерживаемых загрузчиков.");
      if(CampMessage.Show(f,"Загрузить "+archive.filename+"? Моды выполняют код. Устанавливай только доверенные сборки.","Modrinth",MessageBoxButtons.YesNo)!=DialogResult.Yes)return;
      string name=NameDialog("Название сборки",h.title);
      if(name==null)return;CheckPackName(name);
      string tmp=Path.GetFullPath(".camp/"+Guid.NewGuid().ToString("N")+".mrpack");
      try{
       info.Text="Загрузка сборки…";await Task.Run(()=>DownloadMod(archive.url,tmp,archive.hashes["sha512"],archive.size));
       if(await ImportProfile(tmp,name)){packs.Items.Add(name);packs.SelectedItem=name;busy=false;f.Close();RecordActivity("Установлена сборка "+name);}
      }finally{Enabled=true;if(File.Exists(tmp))File.Delete(tmp);}
      return;
     }
     CheckIdle();var plan=await Task.Run(()=>PlanMods(h.project_id,p,host));var file=plan.Last();
     info.Text=file.filename;
     if(CampMessage.Show(f,"Установить файлы и обязательные зависимости?\r\n"+string.Join("\r\n",plan.Select(x=>x.filename))+"\r\nВ "+(host?"сервер":"клиент")+" сборки «"+packs.Text+"»? Моды выполняют код. Устанавливай только доверенные файлы.","Modrinth",MessageBoxButtons.YesNo)!=DialogResult.Yes)return;
     info.Text="Загрузка и проверка SHA-512…";
     RecordActivity("Modrinth • загрузка "+file.filename);
     await Task.Run(()=>InstallPlan(plan,folder,p));
     RecordActivity("Modrinth • установлен "+file.filename);
     LoadMods();RefreshHome();info.Text="Установлен "+file.filename+". Проверь отчёт анализатора.";
    }catch(Exception e){info.Text=e.GetBaseException().Message;}finally{busy=false;refresh();}
   };
   q.Text=preset;refresh();if(preset!="")f.Shown+=delegate{find.PerformClick();};Popup(f);
  }
 }
}
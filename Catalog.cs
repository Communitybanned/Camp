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
  public string project_id{get;set;}public string title{get;set;}public string author{get;set;}
  public string description{get;set;}public string server_side{get;set;}public string client_side{get;set;}
  public override string ToString(){return title+"   /   "+author;}
 }
 class ModRelease {public string version_type{get;set;} public ModArtifact[] files{get;set;}public string[] loaders{get;set;}public string[] game_versions{get;set;}}
 class ModArtifact {public bool primary{get;set;}public string filename{get;set;}public string url{get;set;}public long size{get;set;}public System.Collections.Generic.Dictionary<string,string> hashes{get;set;}}
 static T Api<T>(string path){
  using(var w=FreshWeb())return new JavaScriptSerializer{MaxJsonLength=16000000}.Deserialize<T>(w.DownloadString("https://api.modrinth.com/v2/"+path));
 }
 static Hit[] FindMods(string query,Platform p,bool host){
  var facets=new[]{new[]{"project_type:mod"},new[]{"versions:"+p.Game},new[]{"categories:"+p.Loader.ToLowerInvariant()}};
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
 void Catalog(){
  bool host=side.Checked;
  string folder=host?server:Client;
  var p=Platform.Read(folder);
  using(var f=new Form{Text="Каталог Modrinth",ClientSize=new Size(714,496),Font=Font,BackColor=ink}){
   Txt(f,(host?"СЕРВЕР":"КЛИЕНТ")+"    /    "+p.Label,24,10,660,38,12,ember,true);
   var q=Put(f,new TextBox{MaxLength=100,BackColor=tile,ForeColor=bright,Font=new Font("Segoe UI",13)},25,64,495,39);
   var list=Put(f,new ListBox{BackColor=rail,ForeColor=bright,BorderStyle=BorderStyle.None,HorizontalScrollbar=true,Font=new Font("Segoe UI",11)},24,116,664,203);
   var info=Txt(f,"Введи название или нажми «Найти», чтобы увидеть популярные моды.",25,322,660,93,10,muted);info.UseMnemonic=false;
   bool busy=false;
   var find=Tap(f,"Найти",536,56,152,45,delegate{},true);f.AcceptButton=find;
   var add=Tap(f,"Установить",411,430,277,46,delegate{},true);
   Tap(f,"Закрыть",24,430,179,46,()=>f.Close());
   Action refresh=()=>{find.Enabled=list.Enabled=!busy;add.Enabled=!busy&&list.SelectedItem!=null;};
   f.FormClosing+=(s,e)=>{if(busy)e.Cancel=true;};
   list.SelectedIndexChanged+=delegate{var h=list.SelectedItem as Hit;if(h!=null)info.Text=h.description;refresh();};
   find.Click+=async delegate{
    string query=q.Text.Trim();busy=true;list.Items.Clear();refresh();info.Text="Поиск на Modrinth…";
    try{var items=await Task.Run(()=>FindMods(query,p,host));list.Items.AddRange(items);if(items.Length>0)list.SelectedIndex=0;else info.Text="Совместимых модов не найдено.";}
    catch(Exception e){info.Text=e.GetBaseException().Message;}finally{busy=false;refresh();}
   };
   add.Click+=async delegate{
    var h=list.SelectedItem as Hit;if(h==null||busy)return;
    if(host&&managed!=null||!host&&game!=null&&!game.HasExited){info.Text="Останови сервер или закрой игру перед установкой.";return;}
    busy=true;refresh();info.Text="Поиск стабильной версии…";
    try{
     var file=await Task.Run(()=>ResolveMod(h.project_id,p));
     info.Text=file.filename;
     if(CampMessage.Show(f,"Установить "+file.filename+" в "+(host?"сервер":"клиент")+" сборки «"+packs.Text+"»? Моды выполняют код. Устанавливай только доверенные файлы.","Modrinth",MessageBoxButtons.YesNo)!=DialogResult.Yes)return;
     info.Text="Загрузка и проверка SHA-512…";
     RecordActivity("Modrinth • загрузка "+file.filename);
     await Task.Run(()=>InstallCatalogMod(file,folder,p));
     RecordActivity("Modrinth • установлен "+file.filename);
     LoadMods();RefreshHome();info.Text="Установлен "+file.filename+". Проверь зависимости во вкладке «Моды».";
    }catch(Exception e){info.Text=e.GetBaseException().Message;}finally{busy=false;refresh();}
   };
   refresh();Popup(f);
  }
 }
}
using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.RegularExpressions;
using System.Drawing;
using System.Windows.Forms;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
partial class Camp {
 class Upgrade {
  public string Old;public ModArtifact New;public ModRelease Release;
  public override string ToString(){return Old+"   →   "+New.filename;}
 }
 static List<Upgrade> UpdatesFor(string dir,Platform p){
  var hashes=Fingerprints512(dir);
  var found=new List<Upgrade>();
  var json=new JavaScriptSerializer{MaxJsonLength=32000000};
  for(int i=0;i<hashes.Count;i+=50){
   var payload=new{hashes=hashes.Keys.Skip(i).Take(50).ToArray(),algorithm="sha512",loaders=new[]{p.Loader.ToLowerInvariant()},game_versions=new[]{p.Game}};
   using(var web=FreshWeb()){
    web.Headers["Content-Type"]="application/json";
    var result=json.Deserialize<Dictionary<string,ModRelease>>(web.UploadString("https://api.modrinth.com/v2/version_files/update",json.Serialize(payload)));
    foreach(var item in result){
     var v=item.Value;if(!hashes.ContainsKey(item.Key)||v.version_type!="release"||v.files.Any(x=>x.hashes["sha512"]==item.Key))continue;
     var file=v.files.OrderByDescending(x=>x.primary).FirstOrDefault(x=>x.filename.EndsWith(".jar")&&x.filename==Path.GetFileName(x.filename)&&ModHost(x.url)&&x.hashes.ContainsKey("sha512"));
     if(file!=null)found.Add(new Upgrade{Old=hashes[item.Key],New=file,Release=v});
    }
   }
  }
  return found;
 }
 static Dictionary<string,string> Fingerprints512(string dir){
  var files=new Dictionary<string,string>();
  foreach(string path in Directory.GetFiles(dir+"/mods","*.jar")){CheckPlain(path);files[FileDigest(path,512)]=Path.GetFileName(path);}
  return files;
 }
 static void BatchInstall(string root,Platform p,Upgrade[] chosen){
  string dir=root+"/client";
  var before=Analyze(InspectAll(dir,p,true),p,false).Where(x=>x.Error||x.Missing).Select(x=>x.Title).ToArray();
  var plan=chosen.Select(x=>x.New).ToList();
  foreach(var item in chosen){
   foreach(var dep in (item.Release.dependencies??new Dependency[0]).Where(x=>x.dependency_type=="required"&&x.version_id!=null))
    if(chosen.Any(x=>x.Release.project_id==dep.project_id&&x.Release.id!=dep.version_id))throw new IOException("Несовместимые зависимости. Обнови по отдельности.");
  }
  var id=Snapshot(root);
  try{
   ToggleFiles(dir+"/mods",chosen.Select(x=>x.Old).ToArray(),false);
   InstallPlan(plan,dir,p);
   var problems=Analyze(InspectAll(dir,p,true),p,false).Where(x=>x.Error||x.Missing).Select(x=>x.Title).Except(before).ToArray();
   if(problems.Length>0)throw new IOException(string.Join("\r\n",problems.Take(5)));
   foreach(var item in chosen)File.Delete(dir+"/mods/"+item.Old+".disabled");
  }catch(Exception e){
   RestoreSnapshot(root,id);
   throw new IOException("Обновление отменено, восстановлена предыдущая версия. "+e.GetBaseException().Message);
  }
  JournalMods(root);
 }
 void BatchMods(){
  CheckIdle();string dir=Client,root=Path.GetDirectoryName(dir);var p=Platform.Read(dir);
  using(var f=new Form{Text="Обновление модов • "+packs.Text,Font=Font,BackColor=ink,ClientSize=new Size(737,463)}){
   var note=Txt(f,"Для поиска Camp отправит Modrinth хеши SHA-512 активных JAR, версию игры и загрузчик. Сами файлы остаются на ПК.",24,12,688,80,11,bright);
   var list=Put(f,new CheckedListBox{CheckOnClick=true,HorizontalScrollbar=true,IntegralHeight=false,BackColor=rail,ForeColor=bright},24,100,688,265);
   bool busy=false;f.FormClosing+=(s,e)=>{if(busy)e.Cancel=true;};
   Action<Func<Task>> work=async action=>{
    try{CheckIdle();busy=true;f.Enabled=false;await action();}
    catch(Exception e){note.Text=e.GetBaseException().Message;}
    finally{busy=false;f.Enabled=true;}
   };
   Tap(f,"Найти обновления",24,391,213,46,()=>work(async ()=>{
    note.Text="Поиск стабильных версий…";list.Items.Clear();
    var items=await Task.Run(()=>UpdatesFor(dir,p));list.Items.AddRange(items.ToArray());
    note.Text="Подходящих обновлений: "+items.Count+". Проекты без совпадений по хешу не отображаются.";
   }));
   Tap(f,"Выделить все",248,391,190,46,()=>{bool on=list.CheckedItems.Count<list.Items.Count;for(int i=0;i<list.Items.Count;i++)list.SetItemChecked(i,on);});
   Tap(f,"Обновить выбранные",449,391,263,46,()=>{
    var items=list.CheckedItems.Cast<Upgrade>().ToArray();if(items.Length==0)return;
    if(CampMessage.Show(f,"Загрузить и заменить "+items.Length+" модов? Camp создаст копию настроек и модов. Устанавливай только доверенные проекты.","Modrinth",MessageBoxButtons.YesNo)!=DialogResult.Yes)return;
    work(async ()=>{note.Text="Сохранение версии и проверка файлов…";await Task.Run(()=>BatchInstall(root,p,items));scanKey=null;LoadMods();RefreshHome();list.Items.Clear();note.Text="Готово. Для возврата открой настройки сборки.";});
   },true);
   Popup(f);
  }
 }
 static Hit[] MarketSearch(string type,string game,string loader,string query){
  var filters=new List<string[]>{new[]{"project_type:"+type}};
  if(game!="")filters.Add(new[]{"versions:"+game});
  if(loader!="")filters.Add(new[]{"categories:"+loader});
  return Api<Results>("search?limit=40&query="+Uri.EscapeDataString(query)+"&facets="+Uri.EscapeDataString(new JavaScriptSerializer().Serialize(filters))).hits;
 }
 static string[] Stars(){return File.Exists(".camp/starred.txt")?File.ReadAllLines(".camp/starred.txt"):new string[0];}
 static Bitmap Gallery(Hit hit){
  var url=(hit.gallery??new object[0]).OfType<string>().Concat(new[]{hit.icon_url}).FirstOrDefault(s=>s!=null&&ModHost(s));
  if(url==null)return null;
  using(var web=FreshWeb())using(var src=web.OpenRead(url))using(var mem=new MemoryStream()){
   byte[] buffer=new byte[32768];int n;while((n=src.Read(buffer,0,buffer.Length))>0){if(mem.Length+n>6000000)return null;mem.Write(buffer,0,n);}
   mem.Position=0;using(var image=Image.FromStream(mem))return new Bitmap(image,310,175);
  }
 }
 void Market(){
  var p=Platform.Read(Client);string dir=Client;
  using(var f=new Form{Text=Tr("Каталог")+"   /   "+packs.Text,ClientSize=new Size(878,560),BackColor=ink,Font=Font}){
   Func<int,int,string[],ComboBox> combo=(x,w,items)=>{var c=Put(f,new CampSelect{DropDownStyle=ComboBoxStyle.DropDownList},x,21,w,36);c.Items.AddRange(items.Select(Tr).ToArray());c.SelectedIndex=0;return c;};
   var kind=combo(22,192,new[]{"Моды","Сборки","Шейдеры","Ресурспаки","Карты ZIP","★ Избранное"});
   var game=combo(224,164,new[]{"Все версии"}.Concat(Runtimes().Select(x=>x.Game).Distinct()).ToArray());game.SelectedItem=p.Game;
   var loader=combo(397,196,new[]{"Все загрузчики","Fabric","Forge","NeoForge","Quilt"});loader.SelectedItem=p.Loader;
   Tap(f,"Обновления модов",602,14,252,45,()=>{f.Close();BeginInvoke((Action)BatchMods);});
   var query=Put(f,new TextBox(),23,84,569,33);
   var list=Put(f,new ListBox{HorizontalScrollbar=true,BackColor=rail,ForeColor=bright,IntegralHeight=false,BorderStyle=BorderStyle.None},23,137,485,336);
   var pic=Put(f,new PictureBox{BackColor=rail,SizeMode=PictureBoxSizeMode.Zoom},530,137,322,175);
   var note=Txt(f,"Выбери категорию и нажми «Найти». Для карт выбери папку с ZIP.",530,318,322,156,10,bright);note.UseMnemonic=false;
   bool busy=false;int token=0;f.FormClosing+=(s,e)=>{if(busy)e.Cancel=true;};
   var star=Tap(f,"★ Избранное",23,492,224,45,()=>{
    var h=list.SelectedItem as Hit;if(h==null)return;
    var ids=Stars().ToList();if(!ids.Remove(h.project_id))ids.Add(h.project_id);
    Directory.CreateDirectory(".camp");File.WriteAllLines(".camp/starred.txt",ids);note.Text=ids.Contains(h.project_id)?"Добавлено в избранное":"Удалено из избранного";
   });
   list.SelectedIndexChanged+=async delegate{
    int id=++token;var h=list.SelectedItem as Hit;
    if(pic.Image!=null){pic.Image.Dispose();pic.Image=null;}
    if(h==null)return;
    star.Text=Stars().Contains(h.project_id)?"★ Убрать":"☆ В избранное";
    note.Text=h.title+"\r\n↓ "+h.downloads.ToString("N0")+"   •   ♥ "+Math.Max(h.follows,h.followers).ToString("N0")+"\r\n"+h.description;
    try{var img=await Task.Run(()=>Gallery(h));if(f.IsDisposed||id!=token){if(img!=null)img.Dispose();}else pic.Image=img;}catch(Exception){}
   };
   Action reset=()=>{token++;list.Items.Clear();if(pic.Image!=null){pic.Image.Dispose();pic.Image=null;}};
   kind.SelectedIndexChanged+=delegate{reset();loader.Enabled=kind.SelectedIndex<=1;game.Enabled=kind.SelectedIndex<4;note.Text=kind.SelectedIndex==4?"Нажми «Найти» и выбери папку с картами ZIP.":"Нажми «Найти».";};
   var find=Tap(f,"Найти",602,75,252,46,async ()=>{
    reset();int k=kind.SelectedIndex;
    try{
     if(k==4){
      using(var d=new FolderBrowserDialog{Description="Папка с картами ZIP"})if(d.ShowDialog(f)==DialogResult.OK){list.Items.AddRange(Directory.GetFiles(d.SelectedPath,"*.zip"));list.Tag=d.SelectedPath;}
      return;
     }
     string q=query.Text.Trim(),v=game.SelectedIndex>0?game.Text:"",l=k<2&&loader.SelectedIndex>0?loader.Text.ToLowerInvariant():"";
     busy=true;f.Enabled=false;note.Text="Поиск…";
     var hits=await Task.Run(()=>k==5?Stars().Where(x=>Regex.IsMatch(x,"^[a-zA-Z0-9]+$")).Take(100).Select(x=>Api<Hit>("project/"+x)).ToArray():MarketSearch(new[]{"mod","modpack","shader","resourcepack"}[k],v,l,q));
     foreach(var h in hits){if(h.project_id==null)h.project_id=h.id;list.Items.Add(h);}
     if(hits.Length>0)list.SelectedIndex=0;else note.Text="Ничего не найдено.";
    }catch(Exception e){note.Text=e.GetBaseException().Message;}finally{busy=false;f.Enabled=true;}
   },true);f.AcceptButton=find;
   Tap(f,"Страница проекта",257,492,251,45,()=>{var h=list.SelectedItem as Hit;if(h!=null&&Regex.IsMatch(h.project_id,"^[a-zA-Z0-9]+$"))System.Diagnostics.Process.Start("https://modrinth.com/"+(new[]{"mod","modpack","resourcepack","shader"}.Contains(h.project_type)?h.project_type:"project")+"/"+h.project_id);});
   Tap(f,"Установить",530,492,322,45,async ()=>{
    try{
     CheckIdle();if(list.SelectedIndex<0)return;
     var h=list.SelectedItem as Hit;
     if(h==null){
      string src=list.Text,dest=NewSavePath(dir+"/saves",Path.GetFileNameWithoutExtension(src));busy=true;f.Enabled=false;
      await Task.Run(()=>ImportWorldZip(src,dest));LastSave();note.Text="Карта импортирована.";return;
     }
     if(h.project_type=="mod"||h.project_type=="modpack"){
      f.Close();BeginInvoke((Action)(()=>Browse(h.project_type=="modpack",h.title)));return;
     }
     if(h.project_type!="resourcepack"&&h.project_type!="shader")throw new IOException("Этот тип контента не поддерживается.");
     busy=true;f.Enabled=false;
     var file=await Task.Run(()=>Api<ModRelease[]>("project/"+h.project_id+"/version").Where(x=>x.game_versions.Contains(p.Game)&&x.version_type=="release").SelectMany(x=>x.files).FirstOrDefault(x=>x.filename.EndsWith(".zip")&&Path.GetFileName(x.filename)==x.filename&&ModHost(x.url)));
     if(file==null)throw new IOException("Нет стабильного ZIP для "+p.Game);
     f.Enabled=true;if(CampMessage.Show(f,"Установить "+file.filename+" в "+packs.Text+"?","Modrinth",MessageBoxButtons.YesNo)!=DialogResult.Yes)return;
     f.Enabled=false;string target=Path.Combine(dir,SafePart((h.project_type=="shader"?"shaderpacks/":"resourcepacks/")+file.filename));
     string tmp=target+"."+Guid.NewGuid().ToString("N");
     try{await Task.Run(()=>DownloadMod(file.url,tmp,file.hashes["sha512"],file.size));File.Move(tmp,target);}finally{if(File.Exists(tmp))File.Delete(tmp);}
     note.Text="Установлено • "+file.filename;RefreshHome();
    }catch(Exception e){note.Text=e.GetBaseException().Message;}finally{busy=false;if(!f.IsDisposed)f.Enabled=true;}
   },true);
   Popup(f);if(pic.Image!=null)pic.Image.Dispose();
  }
 }
}
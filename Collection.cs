using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Windows.Forms;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.IO.Compression;
using System.Web.Script.Serialization;
using System.Text.RegularExpressions;
partial class Camp {
 class Dependency {public string project_id{get;set;}public string version_id{get;set;}public string dependency_type{get;set;}}
 static List<ModArtifact> PlanMods(string project,Platform p,bool host){
  var files=new List<ModArtifact>();var seen=new Dictionary<string,string>();
  Action<string,string> visit=null;
  visit=(id,version)=>{
   if(!Regex.IsMatch(id??"",@"^[A-Za-z0-9]+$")||version!=null&&!Regex.IsMatch(version,@"^[A-Za-z0-9]+$"))throw new IOException("Неизвестный мод в зависимостях.");
   if(seen.ContainsKey(id)){if(version!=null&&seen[id]!=version)throw new IOException("Разные требования к "+id);return;}
   if(seen.Count>=32)throw new IOException("Больше 32 зависимостей. Проверь вручную.");
   string loader=p.Loader.ToLowerInvariant();
   var data=Api<Hit>("project/"+id);
   if((host?data.server_side:data.client_side)=="unsupported")throw new IOException(data.title+" не поддерживает выбранную сторону.");
   var v=version!=null?Api<ModRelease>("version/"+version):Api<ModRelease[]>("project/"+id+"/version?loaders="+Uri.EscapeDataString("[\""+loader+"\"]")+"&game_versions="+Uri.EscapeDataString("[\""+p.Game+"\"]")).FirstOrDefault(x=>x.version_type=="release");
   if(v==null||v.project_id!=id||!v.loaders.Contains(loader)||!v.game_versions.Contains(p.Game))throw new IOException("Нет совместимой версии "+data.title);
   var a=v.files.OrderByDescending(x=>x.primary).FirstOrDefault(x=>x.filename.EndsWith(".jar")&&x.filename==Path.GetFileName(x.filename)&&ModHost(x.url)&&x.hashes.ContainsKey("sha512"));
   if(a==null)throw new IOException("Нет проверяемого файла "+data.title);
   seen[id]=v.id;
   foreach(var dep in (v.dependencies??new Dependency[0]).Where(x=>x.dependency_type=="required"))visit(dep.project_id,dep.version_id);
   files.Add(a);
  };
  visit(project,null);return files;
 }
 static void InstallPlan(List<ModArtifact> plan,string root,Platform p){
  string stage=Path.Combine(root,".camp-install-"+Guid.NewGuid().ToString("N"));
  Directory.CreateDirectory(stage+"/mods");Directory.CreateDirectory(root+"/mods");
  var installed=InspectAll(root,p,true);
  var added=new Stack<string>();
  try{
   foreach(var a in plan){
    string dest=Path.Combine(root,SafePart("mods/"+a.filename));
    if(File.Exists(dest)&&FileDigest(dest,512)==a.hashes["sha512"].ToLowerInvariant())continue;
    InstallCatalogMod(a,stage,p);
   }
   var incoming=InspectAll(stage,p,true);
   foreach(var m in incoming){
    if(m.Issue!=null)throw new IOException(m.FileName+" — "+m.Issue);
    if(m.Id!=null&&installed.Any(x=>x.Id==m.Id))throw new IOException("Уже есть версия "+m.Id+". Сначала проверь её в менеджере.");
   }
   var before=Analyze(installed,p,false).Where(x=>x.Error).Select(x=>x.Title);
   var problems=Analyze(installed.Concat(incoming).ToList(),p,false).Where(x=>x.Error).Select(x=>x.Title).Except(before).Take(4).ToArray();
   if(problems.Length>0)throw new IOException("Конфликт. Файлы не установлены.\r\n"+string.Join("\r\n",problems));
   foreach(string src in Directory.GetFiles(stage+"/mods","*.jar")){
    string dest=Path.Combine(root,"mods",Path.GetFileName(src));File.Move(src,dest);added.Push(dest);
   }
  }catch{while(added.Count>0){string file=added.Pop();File.Move(file,Path.Combine(stage,"mods",Path.GetFileName(file)));}throw;}
  finally{if(Directory.Exists(stage))Directory.Delete(stage,true);}
 }
 static void ToggleFiles(string dir,string[] names,bool enable){
  CheckPlain(dir);
  var undo=new Stack<Action>();
  try{
   foreach(string name in names){
    if(name!=Path.GetFileName(name)||name.EndsWith(".disabled")!=enable)continue;
    string a=Path.Combine(dir,name),b=enable?a.Substring(0,a.Length-9):a+".disabled";
    CheckPlain(a);File.Move(a,b);undo.Push(()=>File.Move(b,a));
   }
  }catch{while(undo.Count>0)undo.Pop()();throw;}
 }
 void FileManager(){
  bool host=side.Checked;string root=host?server:Client;
  using(var f=new Form{Text="Менеджер файлов   /   "+packs.Text,Font=Font,BackColor=ink,ClientSize=new Size(776,530)}){
   var kind=Put(f,new CampSelect{DropDownStyle=ComboBoxStyle.DropDownList},22,23,200,35);
   kind.Items.Add("Моды");if(!host)kind.Items.AddRange(new[]{"Шейдеры","Ресурспаки"});kind.SelectedIndex=0;
   var query=Put(f,new TextBox(),241,23,282,35);
   var list=Put(f,new CheckedListBox{CheckOnClick=true,BackColor=rail,ForeColor=bright,IntegralHeight=false,HorizontalScrollbar=true,BorderStyle=BorderStyle.None},23,79,730,250);
   var icon=Put(f,new PictureBox{SizeMode=PictureBoxSizeMode.Zoom},23,341,64,64);
   var info=Txt(f,"Отметь файлы. Отключённые хранятся рядом с расширением .disabled.",100,336,650,95,10,muted);
   info.UseMnemonic=false;
   Func<string> folder=()=>Path.Combine(root,new[]{"mods","shaderpacks","resourcepacks"}[kind.SelectedIndex]);
   var files=new List<string>();
   Action show=()=>{
    string dir=folder();Directory.CreateDirectory(dir);CheckPlain(dir);list.BeginUpdate();
    try{
     files=Directory.GetFiles(dir).Select(Path.GetFileName).Where(n=>Regex.IsMatch(n,kind.SelectedIndex==0?@"(?i)\.jar(\.disabled)?$":@"(?i)\.zip(\.disabled)?$")&&n.IndexOf(query.Text,StringComparison.OrdinalIgnoreCase)>=0).OrderByDescending(n=>new FileInfo(Path.Combine(dir,n)).Length).ToList();
     list.Items.Clear();foreach(var n in files)list.Items.Add((n.EndsWith(".disabled")?"[выкл] ":"[вкл] ")+Pretty(new FileInfo(Path.Combine(dir,n)).Length)+"    "+n);
    }finally{list.EndUpdate();}
   };
   kind.SelectedIndexChanged+=delegate{show();};query.TextChanged+=delegate{show();};
   list.SelectedIndexChanged+=delegate{
    if(icon.Image!=null){icon.Image.Dispose();icon.Image=null;}
    if(list.SelectedIndex<0)return;
    string path=Path.Combine(folder(),files[list.SelectedIndex]);
    try{
     info.Text=Path.GetFileName(path);
     using(var z=ZipFile.OpenRead(path)){
      var json=EntryText(z.GetEntry("fabric.mod.json"));string image="pack.png";
      if(json!=null){
       var data=new JavaScriptSerializer().Deserialize<Dictionary<string,object>>(json);
       foreach(string k in new[]{"name","description"})if(data.ContainsKey(k))info.Text+="   "+data[k];
       if(data.ContainsKey("icon")&&data["icon"] is string)image=(string)data["icon"];
      }else{
       var toml=EntryText(z.GetEntry("META-INF/mods.toml")??z.GetEntry("META-INF/neoforge.mods.toml"));
       if(toml!=null){image=TomlField(toml,"logoFile");info.Text=TomlField(toml,"displayName")+"   "+TomlField(toml,"description")+"   "+info.Text;}
      }
      var entry=z.GetEntry(image);
      if(entry!=null&&entry.Length<2000000)using(var s=entry.Open())using(var img=Image.FromStream(s))icon.Image=new Bitmap(img,64,64);
     }
    }catch{info.Text="Не удалось прочитать описание. "+Path.GetFileName(path);}
   };
   Tap(f,"Выделить все",539,16,214,44,()=>{bool all=list.CheckedItems.Count==list.Items.Count;for(int i=0;i<list.Items.Count;i++)list.SetItemChecked(i,!all);});
   Action<bool> toggle=on=>{CheckIdle();var selected=list.CheckedIndices.Cast<int>().Select(i=>files[i]).ToArray();if(selected.Length==0)return;ToggleFiles(folder(),selected,on);scanKey=null;show();LoadMods();RefreshHome();};
   Tap(f,"Включить",23,455,157,45,()=>toggle(true),true);
   Tap(f,"Отключить",189,455,159,45,()=>toggle(false));
   Tap(f,"Папка",357,455,126,45,()=>System.Diagnostics.Process.Start(folder()));
   bool busy=false;f.FormClosing+=(s,e)=>{if(busy)e.Cancel=true;};
   Tap(f,"Проверить обновление",493,455,260,45,async ()=>{
    if(list.SelectedIndex<0||kind.SelectedIndex!=0){info.Text="Выбери один мод в списке.";return;}
    string file=Path.Combine(folder(),files[list.SelectedIndex]);
    try{busy=true;f.Enabled=false;info.Text="Поиск по SHA-512 на Modrinth…";
     var result=await Task.Run(()=>{
      var currentRelease=Api<ModRelease>("version_file/"+FileDigest(file,512)+"?algorithm=sha512");
      var latest=ResolveMod(currentRelease.project_id,Platform.Read(root));
      return currentRelease.files.Any(a=>a.hashes["sha512"]==latest.hashes["sha512"])?"Установлена актуальная версия.":"Стабильная версия в каталоге: "+latest.filename;
     });info.Text=result;
    }catch(Exception e){info.Text="Проверка недоступна. "+e.GetBaseException().Message;}
    finally{busy=false;f.Enabled=true;}
   });
   show();Popup(f);if(icon.Image!=null)icon.Image.Dispose();
  }
 }
}
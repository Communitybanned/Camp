using System;
using System.IO;
using System.Text;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using System.Collections.Generic;
partial class Camp {
 NotifyIcon tray;
 static string[] videoModes={"По умолчанию","1280x720","1600x900","1920x1080","2560x1440"};
 static void SetLines(string path,Dictionary<string,string> values,char sep){
  var lines=File.Exists(path)?File.ReadAllLines(path).ToList():new List<string>();
  foreach(var pair in values){
   lines.RemoveAll(x=>x.TrimStart().StartsWith(pair.Key+sep,StringComparison.Ordinal));
   lines.Add(pair.Key+sep+pair.Value);
  }
  string tmp=path+"."+Guid.NewGuid().ToString("N");
  File.WriteAllLines(tmp,lines.ToArray(),new UTF8Encoding(false));
  if(File.Exists(path))File.Replace(tmp,path,null);else File.Move(tmp,path);
 }
 static void GraphicsProfile(string dir,int n){
  if(n<1||n>3)return;
  string file=dir+"/options.txt";
  if(File.Exists(file)){CheckPlain(file);File.Copy(file,file+".camp-before",true);}
  SetLines(file,new Dictionary<string,string>{{"renderDistance",new[]{"6","12","20"}[n-1]},{"simulationDistance",new[]{"5","8","12"}[n-1]},{"graphicsMode",n==1?"0":"1"},{"particles",new[]{"2","1","0"}[n-1]}},':');
 }
 void RestoreWindow(){
  if(tray!=null)tray.Visible=false;Show();WindowState=FormWindowState.Normal;Activate();
 }
 void TrayMode(){
  if(!File.Exists(".camp/tray")||managed!=null||listener!=null)return;
  if(tray==null){
   tray=new NotifyIcon{Icon=Icon,Text="Camp • открыть лаунчер"};
   tray.Click+=delegate{RestoreWindow();};
   FormClosed+=delegate{tray.Visible=false;tray.Dispose();};
  }
  tray.Visible=true;Hide();
 }
 static string JavaPref(string dir){return Path.Combine(dir,"..",".camp-java");}
 static string LaunchJava(string dir,Platform p){
  string file=JavaPref(dir);
  if(File.Exists(file)){
   string bin=File.ReadAllText(file);
   string trusted=Path.GetFullPath(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles))+"\\";
   if(Path.IsPathRooted(bin)&&Path.GetFullPath(bin).StartsWith(trusted,StringComparison.OrdinalIgnoreCase)&&File.Exists(Path.Combine(bin,"javaw.exe"))&&File.ReadLines(Path.Combine(bin,"..","release")).Any(x=>x.StartsWith("JAVA_VERSION=\""+p.Java+".")))return Path.Combine(bin,"javaw.exe");
   throw new IOException("Выбранная Java недоступна. Выбери автоматическую Java в параметрах.");
  }
  return Existing(Path.Combine(JavaFor(p,delegate{}),"javaw.exe"));
 }
 static void GameDisplay(string dir,List<string> args){
  string file=dir+"/.camp-performance";
  if(!File.Exists(file))return;
  string res=File.ReadAllText(file);
  if(videoModes.Skip(1).Contains(res)){var a=res.Split('x');args.AddRange(new[]{"--width",a[0],"--height",a[1]});}
 }
 Action SafeGraphics(string dir){
  var undo=new Stack<Action>();
  Action restore=()=>{while(undo.Count>0)undo.Pop()();};
  try{
   foreach(string item in new[]{"iris.properties","oculus.properties","optifine.properties"}){
    string file=Path.Combine(dir,"config",item);
    if(!File.Exists(file))continue;
    CheckPlain(file);
    string backup=file+".camp-safe";
    File.Copy(file,backup,false);
    undo.Push(()=>File.Replace(backup,file,null));
    SetLines(file,new Dictionary<string,string>{{"enableShaders","false"},{"shaderPack","OFF"}},'=');
   }
   return restore;
  }catch{restore();throw;}
 }
 void Performance(){
  string dir=Client;var platform=Platform.Read(dir);
  using(var f=new Form{Text="Производительность   /   "+packs.Text,Font=Font,ClientSize=new Size(633,543),BackColor=ink}){
   Txt(f,PhysicalGB()+" ГБ ОЗУ   •   "+Environment.ProcessorCount+" потоков   •   Java "+platform.Java,22,12,580,40,14,bright,true);
   var stats=Txt(f,"",23,57,580,36,10,ember,true);
   using(var t=new Timer{Interval=1200}){
    Action sample=()=>{if(game!=null&&!game.HasExited){game.Refresh();stats.Text="Minecraft • "+Pretty(game.WorkingSet64);}else stats.Text="Minecraft закрыт";};
    sample();t.Tick+=delegate{sample();};t.Start();
    Func<string,int,string[],ComboBox> choose=(title,y,items)=>{
     Txt(f,title,23,y,190,38,10,muted);
     var c=Put(f,new CampSelect{DropDownStyle=ComboBoxStyle.DropDownList},215,y,390,36);c.Items.AddRange(items);c.SelectedIndex=0;return c;
    };
    var preset=choose("Графика",108,new[]{"Без изменений","Производительность","Баланс","Качество"});
    var resolution=choose("Размер окна",159,videoModes);
    if(File.Exists(dir+"/.camp-performance"))resolution.SelectedItem=File.ReadAllText(dir+"/.camp-performance");
    var java=choose("Java для игры",210,new[]{"Автоматически"});
    string pref=JavaPref(dir);if(File.Exists(pref)){java.Items.Add(File.ReadAllText(pref));java.SelectedIndex=1;}
    Tap(f,"Найти Java",24,262,172,40,()=>{
     using(var d=new OpenFileDialog{Title="Java "+platform.Java+" из Program Files",Filter="Java|javaw.exe"}){
      if(d.ShowDialog(f)!=DialogResult.OK)return;
      string bin=Path.GetDirectoryName(d.FileName);
      if(!bin.StartsWith(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles)+"\\",StringComparison.OrdinalIgnoreCase)||!File.ReadLines(bin+"/../release").Any(x=>x.StartsWith("JAVA_VERSION=\""+platform.Java+".")))throw new IOException("Выбери Java "+platform.Java+" в Program Files.");
      java.Items.Add(bin);java.SelectedItem=bin;
     }
    });
    var minimize=Put(f,new CheckBox{Text="В трей после запуска одиночной игры",ForeColor=bright,Checked=File.Exists(".camp/tray")},215,263,390,38);
    Txt(f,"Графика меняет дальность, детализацию и частицы. Предыдущий options.txt сохраняется. Менеджер модов показывает размер JAR, а не нагрузку на процессор.",24,316,581,76,10,muted);
    Tap(f,"Вернуть графику",24,399,266,45,()=>{CheckIdle();File.Copy(dir+"/options.txt.camp-before",dir+"/options.txt",true);f.Close();}).Enabled=File.Exists(dir+"/options.txt.camp-before");
    Tap(f,"Запуск без шейдеров",304,399,300,45,()=>{CheckIdle();f.Close();BeginInvoke((Action)(()=>LaunchGameAt(null,null,true)));});
    Tap(f,"Сохранить",24,466,580,48,()=>{
     CheckIdle();Directory.CreateDirectory(".camp");
     GraphicsProfile(dir,preset.SelectedIndex);File.WriteAllText(dir+"/.camp-performance",resolution.Text);
     if(java.SelectedIndex==0)File.Delete(pref);else File.WriteAllText(pref,java.Text);
     if(minimize.Checked)File.WriteAllText(".camp/tray","1");else File.Delete(".camp/tray");
     f.Close();
    },true);
    Popup(f);
   }
  }
 }
}
using System;
using System.IO;
using System.IO.Compression;
using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;
using System.Linq;
using System.Text.RegularExpressions;

partial class Camp : Form {
 static string mc=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),".minecraft");
 string server {get{return ServerRoot(packs.Text);}}
 ComboBox packs=new ComboBox();
 ListBox mods=new ListBox();
 CheckBox side=new CheckBox();
 Label count=new Label();
 string Client {get{return Path.GetFullPath("Packs/"+packs.Text+"/client");}}
 string Mods {get{return Path.Combine(side.Checked?server:Client,"mods");}}

 void LoadMods(){
  if(packs.SelectedIndex<0)return;
  Directory.CreateDirectory(Mods);
  var names=Directory.GetFiles(Mods,"*.jar").Select(f=>Path.GetFileName(f)).Where(m=>m.IndexOf(filter.Text,StringComparison.OrdinalIgnoreCase)>=0).OrderBy(s=>s).ToArray();
  if(!mods.Items.Cast<string>().SequenceEqual(names)){
   mods.BeginUpdate();
   try{mods.Items.Clear();mods.Items.AddRange(names);}
   finally{mods.EndUpdate();}
  }
  if(current==2&&!switching&&filter.Text=="")ScanPack(false);
  count.Text=Tr(side.Checked?"Сервер":"Клиент")+"   /   "+Tr("модов")+" "+mods.Items.Count;
 }
 static void CopyPack(string root,string dest){
  if(!Directory.Exists(Path.Combine(root,"mods")))throw new Exception("Выбери папку сборки с каталогом mods и готовыми JAR.");
  foreach(string part in parts){
   string src=Path.Combine(root,part);
   if(Directory.Exists(src))CopyTree(src,Path.Combine(dest,part));
  }
  WriteRequirements(root,dest);
 }
 static bool ApplyRussian(string dest){
  if(!File.Exists(dest+"/patchouli_books/riftborn_codex/book.json"))return false;
  // Validate every source before writing any translated files.
  var pending=new System.Collections.Generic.Dictionary<string,string[]>();
  using(var sha=System.Security.Cryptography.SHA256.Create())
  using(var reader=new StreamReader(typeof(Camp).Assembly.GetManifestResourceStream("Riftborn.ru"))){
   string line;
   string[] lines=null;
   while((line=reader.ReadLine())!=null){
    if(line.StartsWith("@\t")){
     var fields=line.Split('\t');
     string file=Path.Combine(dest,fields[1]);
     if(!File.Exists(file))return false;
     byte[] bytes=File.ReadAllBytes(file);
     string hash=BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-","");
     if(!hash.Equals(fields[3],StringComparison.OrdinalIgnoreCase))return false;
     lines=System.Text.Encoding.UTF8.GetString(bytes).Split('\n');
     if(lines.Length!=int.Parse(fields[4]))throw new InvalidDataException(fields[1]);
     pending.Add(Path.Combine(dest,fields[2]),lines);
    }else{
     int tab=line.IndexOf('\t');
     lines[int.Parse(line.Substring(0,tab))]=line.Substring(tab+1);
    }
   }
  }
  foreach(var entry in pending){
   Directory.CreateDirectory(Path.GetDirectoryName(entry.Key));
   File.WriteAllText(entry.Key,string.Join("\n",entry.Value),new System.Text.UTF8Encoding(false));
  }
  return true;
 }
 static void CopyTree(string src,string dst){
  if((File.GetAttributes(src)&FileAttributes.ReparsePoint)!=0)throw new Exception("Ссылки в сборке не поддерживаются.");
  Directory.CreateDirectory(dst);
  foreach(string f in Directory.GetFiles(src)){CheckPlain(f);File.Copy(f,Path.Combine(dst,Path.GetFileName(f)));}
  foreach(string d in Directory.GetDirectories(src))CopyTree(d,Path.Combine(dst,Path.GetFileName(d)));
 }
 void Create(bool import){
  string src=null;
  if(import){
   var d=new FolderBrowserDialog{Description="Выбери распакованную сборку с папкой mods",SelectedPath=mc};
   if(d.ShowDialog()!=DialogResult.OK)return;
   src=d.SelectedPath;
  }
  string n=NameDialog("Название сборки","");
  if(n==null)return;
  string path="Packs/"+n;
  CheckPackName(n);
  if(import){
   CopyPack(src,path+"/client");
   if(ApplyRussian(path+"/client"))CampMessage.Show("Установлен перевод RIFTBORN 3.4.13. Выбери русский язык в игре и Forge 47.4.10.");
  }
  Directory.CreateDirectory(path+"/client/mods");
  packs.Items.Add(n);packs.SelectedItem=n;side.Checked=false;
 }
 void Export(){
  var save=new SaveFileDialog{Filter="ZIP|*.zip",FileName=packs.Text+".zip"};
  if(save.ShowDialog()!=DialogResult.OK)return;
  string tmp=Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString());
  try{CopyPack(Client,tmp);ZipFile.CreateFromDirectory(tmp,save.FileName);}
  finally{if(Directory.Exists(tmp))Directory.Delete(tmp,true);}
 }
 Camp(){locale=ReadLanguage();ReadVisuals();SetupUi();}
 static readonly Regex EulaLine=new Regex(@"^\s*eula\s*[:=]\s*(.*?)\s*$");
 static bool Accepted(string path){
  if(!File.Exists(path))return false;
  var last=File.ReadLines(path).Select(line=>EulaLine.Match(line)).LastOrDefault(m=>m.Success);
  return last!=null && last.Groups[1].Value.Equals("true",StringComparison.OrdinalIgnoreCase);
 }
 static void SaveAcceptance(string path){
  var encoding=System.Text.Encoding.GetEncoding(28591);
  var lines=File.Exists(path)?File.ReadAllLines(path,encoding):new string[0];
  string tmp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
  try{
   File.WriteAllLines(tmp,lines.Where(l=>!EulaLine.IsMatch(l)).Concat(new[]{"eula=true"}).ToArray(),encoding);
   if(File.Exists(path))File.Replace(tmp,path,null);
   else File.Move(tmp,path);
  }finally{if(File.Exists(tmp))File.Delete(tmp);}
 }
 void StartServer(){BeginHost(false);}
 async void BeginHost(bool play,bool guided=false){
  if(managed!=null||backingUp)return;
  if(play&&HostPack!=packs.Text)SelectHost(packs.Text);
  if(!CanHost(HostPack))return;
  try{
   string folder=HostRoot;
   string path=Path.Combine(folder,"eula.txt");
   if(!Accepted(path)){
    // A normal launch click must never accept a reset or different server's EULA.
    if(play||acceptFor!=path){RefreshHome();return;}
    SaveAcceptance(path);
    RefreshHome();
   }
   string requested=hostWorld.Text;
   using(WorldGuard(folder)){}
   Enabled=false;
   status.Text="Проверка модов сервера…";
   if(!await Preflight(folder,true))return;
   await System.Threading.Tasks.Task.Run(()=>{var platform=Platform.Read(folder);JavaFor(platform,msg=>BeginInvoke((Action)(()=>status.Text=msg)));if(platform.Forge)PatchRift(folder);});
   if(Platform.Read(folder).Forge)Localize(folder);
   string ip="127.0.0.1";
   if(vpn.Checked){
    var net=System.Net.NetworkInformation.NetworkInterface.GetAllNetworkInterfaces().FirstOrDefault(i=>i.Name=="Radmin VPN" && i.OperationalStatus==System.Net.NetworkInformation.OperationalStatus.Up);
    if(net==null)throw new Exception("Включи Radmin VPN.");
    ip=net.GetIPProperties().UnicastAddresses.Select(a=>a.Address).First(a=>a.AddressFamily==System.Net.Sockets.AddressFamily.InterNetwork).ToString();
    if(listener==null)try{Clipboard.SetText(ip+":25565");}catch(System.Runtime.InteropServices.ExternalException){}
    status.Text="Адрес сервера: "+ip+":25565";
   }
   ApplyServerWorld(folder,requested);
   string file=folder+"/server.properties";
   var lines=WithFlight(File.ReadAllLines(file,propEncoding)).Where(l=>!Regex.IsMatch(l,@"^\s*(server-ip|server-port|online-mode|enforce-secure-profile)\s*[:=]"));
   File.WriteAllLines(file,lines.Concat(new[]{"server-ip="+ip,"server-port=25565","online-mode=false","enforce-secure-profile=false"}).ToArray(),System.Text.Encoding.GetEncoding(28591));
   OpenConsole(folder,ip,play);
   if(guided)BeginInvoke((Action)(()=>{if(managed!=null)ServerGuide();}));
   status.Text="Сервер запускается…";
  }catch(Exception e){status.Text="Не удалось запустить сервер.";CampMessage.Show(e.GetBaseException().Message,"Camp");}
  finally{Enabled=true;}
 }
 void AddMods(){
   var d=new OpenFileDialog{Multiselect=true,Filter="Моды|*.jar",InitialDirectory=mc+@"/mods"};
   if(d.ShowDialog()==DialogResult.OK)foreach(string f in d.FileNames)File.Copy(f,Path.Combine(Mods,Path.GetFileName(f)));
  LoadMods();RefreshHome();
 }
 [STAThread] static void Main(string[] args){
  Directory.SetCurrentDirectory(AppDomain.CurrentDomain.BaseDirectory);
  Application.EnableVisualStyles();
  if(args.Contains("--localize")){Localize("Packs/RIFTBORN RU/client");Localize("Packs/CampFriends/client");Localize("Server/Riftborn");return;}
  if(args.Contains("--install-rift")){try{SetupRift(m=>{});}catch(Exception e){File.WriteAllText(".camp/setup-error.log",e.ToString());Environment.Exit(1);}return;}
  if(args.Contains("--sync-test")){try{TestSync();}catch(Exception e){File.WriteAllText("test-error.log",e.ToString());Environment.Exit(1);}return;} if(args.Contains("--ui-test")){using(var c=new Camp()){Directory.CreateDirectory(".camp");c.Show();if(c.packs.Items.Contains(Rift)){c.packs.SelectedItem="Survival";if(c.packs.Text!="Survival")Environment.Exit(4);c.packs.SelectedItem=Rift;c.filter.Text="ars_nouveau";if(c.mods.Items.Count!=Directory.GetFiles(c.Mods,"*ars_nouveau*.jar").Length)Environment.Exit(5);c.filter.Text="";}foreach(int i in new[]{0,1,2,3,4}){c.Navigate(i);Application.DoEvents();using(var b=new Bitmap(c.Width,c.Height)){c.DrawToBitmap(b,c.ClientRectangle);b.Save(".camp/ui"+i+".png");}}}return;} if(args.Contains("--test")){using(var c=new Camp()){c.side.Checked=true;c.LoadMods();}return;}
  var window=new Camp();window.Shown+=delegate{NotifyReady(args);window.StartPresence();window.VersionNotice();window.CheckUpdate();window.BeginInvoke((Action)window.Welcome);};try{Application.Run(window);}finally{if(window.discordPresence!=null)window.discordPresence.Dispose();}
 }
}

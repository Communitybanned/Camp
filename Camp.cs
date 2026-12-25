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
 static string server=Path.GetFullPath("Server");
 ComboBox packs=new ComboBox();
 ListBox mods=new ListBox();
 CheckBox side=new CheckBox();
 Label count=new Label();
 string Client {get{return Path.GetFullPath("Packs/"+packs.Text+"/client");}}
 string Mods {get{return Path.Combine(side.Checked?server:Client,"mods");}}
 static Color mint=Color.FromArgb(112,232,180);
 void Place(Control c,int x,int y,int w,int h){
  c.SetBounds(x,y,w,h); Controls.Add(c);
 }
 void Title(string t,int x,int y,int size){
  Place(new Label{Text=t,Font=new Font("Segoe UI",size,FontStyle.Bold),ForeColor=mint},x,y,410,40);
 }
 void Btn(string t,int x,int y,int w,Action action,bool green=false){
  var b=new Button{Text=t,FlatStyle=FlatStyle.Flat,BackColor=green?mint:Color.FromArgb(46,60,74),ForeColor=green?BackColor:Color.White,Cursor=Cursors.Hand};
  b.FlatAppearance.BorderSize=0;
  b.Click+=delegate{try{action();}catch(Exception e){MessageBox.Show(e.Message,"Camp");}finally{LoadMods();}};
  Place(b,x,y,w,40);
 }
 void LoadMods(){
  if(packs.SelectedIndex<0)return;
  Directory.CreateDirectory(Mods);
  mods.Items.Clear();
  mods.Items.AddRange(Directory.GetFiles(Mods,"*.jar").Select(f=>Path.GetFileName(f)).OrderBy(s=>s).ToArray());
  count.Text=(side.Checked?"Сервер":"Клиент")+"   /   модов "+mods.Items.Count;
 }
 static void CopyPack(string root,string dest){
  if(!Directory.Exists(Path.Combine(root,"mods")))throw new Exception("Выбери папку сборки с каталогом mods и готовыми JAR.");
  foreach(string part in parts){
   string src=Path.Combine(root,part);
   if(Directory.Exists(src))CopyTree(src,Path.Combine(dest,part));
  }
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
  foreach(string f in Directory.GetFiles(src))File.Copy(f,Path.Combine(dst,Path.GetFileName(f)));
  foreach(string d in Directory.GetDirectories(src))CopyTree(d,Path.Combine(dst,Path.GetFileName(d)));
 }
 void Create(bool import){
  string src=null;
  if(import){
   var d=new FolderBrowserDialog{Description="Выбери распакованную сборку с папкой mods",SelectedPath=mc};
   if(d.ShowDialog()!=DialogResult.OK)return;
   src=d.SelectedPath;
  }
  var dialog=new Form{Text="Название сборки",ClientSize=new Size(320,100),StartPosition=FormStartPosition.CenterParent};
  var name=new TextBox{Left=12,Top=12,Width=290};
  var ok=new Button{Text="Создать",DialogResult=DialogResult.OK,Left=185,Top=52,Width=116};
  dialog.Controls.AddRange(new Control[]{name,ok}); dialog.AcceptButton=ok;
  if(dialog.ShowDialog(this)!=DialogResult.OK)return;
  string n=name.Text.Trim(), path="Packs/"+n;
  if(!Regex.IsMatch(n,@"^[\p{L}\d_-][\p{L}\d _-]{0,39}$")||Directory.Exists(path))throw new Exception("Нужно новое имя до 40 символов. Допустимы буквы, цифры, пробел, дефис и подчёркивание.");
  if(import){
   CopyPack(src,path+"/client");
   if(ApplyRussian(path+"/client"))MessageBox.Show("Установлен перевод RIFTBORN 3.4.13. Выбери русский язык в игре и Forge 47.4.10.");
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
 Camp(){
  Text="Camp   /   Minecraft Java"; ClientSize=new Size(800,660); MaximizeBox=false;
  FormBorderStyle=FormBorderStyle.FixedSingle; StartPosition=FormStartPosition.CenterScreen;
  Font=new Font("Segoe UI",10);BackColor=Color.FromArgb(19,28,38);ForeColor=Color.White;
  Title("CAMP   /   Сборки",24,18,18);
  Place(new Label{Text="JAVA   1.20.1     •     FORGE"},510,30,270,24);
  packs.DropDownStyle=ComboBoxStyle.DropDownList;Place(packs,24,80,254,32);
  Btn("+ Создать",24,122,120,()=>Create(false));Btn("Из папки",152,122,126,()=>Create(true));
  Btn("Экспорт клиента в ZIP",24,171,254,Export);
  Btn("Папка клиента",24,220,254,()=>Process.Start(Client));
  Btn("Открыть лаунчер",24,269,254,()=>{
   Clipboard.SetText(Client);
   MessageBox.Show("Путь к сборке скопирован. Укажи его как папку игры и выбери Forge 1.20.1. Для возврата сохрани прежний путь.");
   if(File.Exists(Path.Combine(mc,"TLauncher.exe")))Process.Start(Path.Combine(mc,"TLauncher.exe"));
  },true);
  if(File.Exists(server+"/start-server.cmd")){
  Title("Общий сервер",24,331,14);
    var vpn=new CheckBox{Text="Играть через Radmin VPN"};
  Place(vpn,24,369,260,26);
  Btn("Папка сервера",24,402,254,()=>Process.Start(server));
  Btn("Запустить сервер",24,452,254,()=>{
   if(!File.ReadAllLines(server+"/eula.txt").Contains("eula=true")){
    MessageBox.Show("Сначала прочитай условия по ссылке в eula.txt. Если согласен, измени eula=false на eula=true и сохрани файл.");
    Process.Start("notepad.exe",Path.Combine(server,"eula.txt").Insert(0,"\"")+"\"");return;
   }
   string ip="127.0.0.1";
   if(vpn.Checked){
    var net=System.Net.NetworkInformation.NetworkInterface.GetAllNetworkInterfaces().FirstOrDefault(i=>i.Name=="Radmin VPN" && i.OperationalStatus==System.Net.NetworkInformation.OperationalStatus.Up);
    if(net==null)throw new Exception("Включи Radmin VPN.");
    ip=net.GetIPProperties().UnicastAddresses.Select(a=>a.Address).First(a=>a.AddressFamily==System.Net.Sockets.AddressFamily.InterNetwork).ToString();
    Clipboard.SetText(ip+":25565");
    MessageBox.Show("Адрес скопирован для друзей в Radmin VPN и для тебя: "+ip+":25565");
   }
   string file=server+"/server.properties";
   var lines=File.ReadAllLines(file,System.Text.Encoding.GetEncoding(28591)).Where(l=>!Regex.IsMatch(l,@"^\s*(server-ip|server-port|online-mode|enforce-secure-profile)\s*[:=]"));
   File.WriteAllLines(file,lines.Concat(new[]{"server-ip="+ip,"server-port=25565","online-mode=false","enforce-secure-profile=false"}).ToArray(),System.Text.Encoding.GetEncoding(28591));
   Process.Start(new ProcessStartInfo("cmd.exe","/d /k start-server.cmd"){WorkingDirectory=server,UseShellExecute=true,WindowStyle=ProcessWindowStyle.Normal});
  },true);
  side.Text="Показывать и менять моды общего сервера";Place(side,310,74,465,32);
  }else{
   Title("Подключение",24,331,14);
   Place(new Label{Text="1. Подключись к Radmin VPN.\n2. Вставь код от друга внизу.\n3. Обнови CampFriends.\n4. Выбери папку клиента в своём лаунчере."},24,376,258,128);
  }
  Place(count,310,118,460,26);
  mods.BackColor=Color.FromArgb(28,40,52);mods.ForeColor=ForeColor;mods.BorderStyle=BorderStyle.None;mods.HorizontalScrollbar=true;
  Place(mods,310,148,465,288);
  Btn("+ Добавить JAR",310,452,175,()=>{
   var d=new OpenFileDialog{Multiselect=true,Filter="Моды|*.jar",InitialDirectory=mc+@"/mods"};
   if(d.ShowDialog()==DialogResult.OK)foreach(string f in d.FileNames)File.Copy(f,Path.Combine(Mods,Path.GetFileName(f)));
  },true);
  Btn("Папка mods",495,452,145,()=>Process.Start(Mods));
  Btn("Обновить",650,452,125,LoadMods);
  side.CheckedChanged+=delegate{LoadMods();};packs.SelectedIndexChanged+=delegate{LoadMods();};
  Directory.CreateDirectory("Packs/Survival/client/mods");
  foreach(string p in Directory.GetDirectories("Packs"))if(Directory.Exists(p+"/client/mods"))packs.Items.Add(Path.GetFileName(p));
  packs.SelectedIndex=0; if(packs.Items.Contains("CampFriends")&&File.Exists(".camp/friend"))packs.SelectedItem="CampFriends"; SyncPanel();
 }
 [STAThread] static void Main(string[] args){
  Directory.SetCurrentDirectory(AppDomain.CurrentDomain.BaseDirectory);
  Application.EnableVisualStyles();
  if(args.Contains("--sync-test")){try{TestSync();}catch(Exception e){File.WriteAllText("test-error.log",e.ToString());Environment.Exit(1);}return;} if(args.Contains("--test")){using(var c=new Camp()){c.side.Checked=true;c.LoadMods();}return;}
  Application.Run(new Camp());
 }
}

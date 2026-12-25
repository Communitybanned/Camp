using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

partial class Camp {
 const string Rift="RIFTBORN RU";
 const string ArchiveHash="EA7147B0347DDC66C6BC8BDF0DE2D3882A64623BAA1C2B33FDD7DF2B8FB53206";
 static bool Matches(string file,string expected){
  if(!File.Exists(file))return false;
  using(var sha=SHA256.Create())using(var stream=File.OpenRead(file))
   return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-","")==expected;
 }
 static string Fetch(string url,string cache,string hash){
  if(Matches(cache,hash))return cache;
  Directory.CreateDirectory(Path.GetDirectoryName(cache));
  for(int n=0;;n++){
   string tmp=cache+"."+Guid.NewGuid().ToString("N");
   try{
    using(var web=new WebClient()){
     web.Headers["User-Agent"]="Communitybanned/Camp/0.4.0";
     web.DownloadFile(url,tmp);
    }
    if(!Matches(tmp,hash))throw new IOException("Файл отличается от проверенной версии: "+url);
    File.Copy(tmp,cache,true);return cache;
   }catch(WebException){if(n==2)throw;Thread.Sleep(1500*(n+1));}
   finally{if(File.Exists(tmp))File.Delete(tmp);}
  }
 }
 static void SetupRift(Action<string> progress){
  string dest=Path.GetFullPath("Packs/"+Rift);
  if(Directory.Exists(dest))throw new IOException("Профиль RIFTBORN RU уже существует. Выбери его в списке.");
  ServicePointManager.SecurityProtocol|=SecurityProtocolType.Tls12;
  ServicePointManager.DefaultConnectionLimit=6;
  progress("Скачивание RIFTBORN 3.4.13…");
  string archive=Fetch("https://www.curseforge.com/api/v1/mods/1660482/files/8703837/download",".camp/rift.zip",ArchiveHash);
  string[] rows;
  using(var r=new StreamReader(typeof(Camp).Assembly.GetManifestResourceStream("Riftborn.files")))
   rows=r.ReadToEnd().Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries);
  if(rows.Length!=154)throw new IOException("Неполный список файлов.");
  int done=0;
  Parallel.ForEach(rows,new ParallelOptions{MaxDegreeOfParallelism=5},row=>{
   var p=row.Split('|');
   Fetch("https://www.curseforge.com/api/v1/mods/"+p[0]+"/files/"+p[1]+"/download",".camp/files/"+p[1]+"/file.bin",p[2]);
   progress("Проверено файлов RIFTBORN: "+Interlocked.Increment(ref done)+" / "+rows.Length);
  });
  string temp=Path.GetFullPath(".camp/setup-"+Guid.NewGuid().ToString("N")),client=temp+"/client";
  Directory.CreateDirectory(client);
  try{
   progress("Установка модов и русского перевода…");
   using(var zip=ZipFile.OpenRead(archive))foreach(var e in zip.Entries){
    if(!e.FullName.StartsWith("overrides/")||e.FullName.EndsWith("/"))continue;
    string dst=Path.GetFullPath(Path.Combine(client,e.FullName.Substring(10)));
    if(!dst.StartsWith(Path.GetFullPath(client)+"\\",StringComparison.OrdinalIgnoreCase))throw new IOException("Неверный путь.");
    Directory.CreateDirectory(Path.GetDirectoryName(dst));e.ExtractToFile(dst);
   }
   foreach(string row in rows){
    var p=row.Split('|');string folder=Path.Combine(client,p[3]);
    Directory.CreateDirectory(folder);File.Copy(".camp/files/"+p[1]+"/file.bin",Path.Combine(folder,p[4]));
   }
   if(!ApplyRussian(client))throw new IOException("Не удалось проверить исходные файлы перевода.");
   progress("Проверка Packet Fixer и стартовых предметов…");
   PatchRift(client);
   File.WriteAllText(client+"/options.txt","lang:ru_ru\r\n");
   Directory.CreateDirectory("Packs");Directory.Move(temp,dest);
  }finally{if(Directory.Exists(temp))Directory.Delete(temp,true);}
 }
 async void InstallRift(){
  if(packs.Items.Contains(Rift)){packs.SelectedItem=Rift;side.Checked=false;Navigate(0);return;}
  if(MessageBox.Show("Скачать 154 файла с CurseForge и Packet Fixer с Modrinth и создать профиль RIFTBORN RU? Для игры нужны Forge 47.4.10 и Java 17.","Camp",MessageBoxButtons.YesNo)!=DialogResult.Yes)return;
  Enabled=false;
  try{
   await Task.Run(()=>SetupRift(msg=>BeginInvoke((Action)(()=>status.Text=msg))));
   packs.Items.Add(Rift);packs.SelectedItem=Rift;side.Checked=false;Navigate(0);
   status.Text="RIFTBORN установлен. Выбери Forge 47.4.10 и папку клиента в игровом лаунчере.";
  }catch(Exception e){status.Text="Установка прервана. Нажми ещё раз для продолжения.";MessageBox.Show(e.GetBaseException().Message);}
  finally{Enabled=true;}
 }
}

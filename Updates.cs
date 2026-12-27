using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Diagnostics;
using System.Net;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Web.Script.Serialization;
using System.Reflection;
using System.Text.RegularExpressions;

[assembly: AssemblyVersion("0.6.1.0")]
partial class Camp {
 static readonly Version Installed=typeof(Camp).Assembly.GetName().Version;
 const string Repo="Communitybanned/Camp";
 class Asset {public string name{get;set;} public string digest{get;set;} public long size{get;set;} }
 class Release {public string tag_name{get;set;} public Asset[] assets{get;set;} public bool draft{get;set;} public bool prerelease{get;set;} }
 class UpdateWeb:WebClient {
  protected override WebRequest GetWebRequest(Uri uri){
   var req=base.GetWebRequest(uri);req.Timeout=30000;return req;
  }
  public UpdateWeb(){
   ServicePointManager.SecurityProtocol|=SecurityProtocolType.Tls12;
   Headers["User-Agent"]="Camp/"+Installed.ToString(3);
  }
 }
 static Release Latest(){
  using(var web=new UpdateWeb()){
   var data=web.DownloadString("https://api.github.com/repos/"+Repo+"/releases/latest");
   var r=new JavaScriptSerializer().Deserialize<Release>(data);
   if(r==null||r.draft||r.prerelease||!Regex.IsMatch(r.tag_name??"",@"\Av\d+\.\d+\.\d+\z"))throw new InvalidDataException("Неизвестный формат версии GitHub.");
   return r;
  }
 }
 static Version Number(Release r){return new Version(r.tag_name.Substring(1)+".0");}
 static Asset Package(Release r){
  var a=r.assets.Single(x=>x.name=="CampFriends.zip");
  if(a.size<=0||a.size>67108864||!Regex.IsMatch(a.digest??"",@"\Asha256:[0-9a-f]{64}\z"))throw new InvalidDataException("Нет корректной контрольной суммы GitHub.");
  return a;
 }
 static void Unpack(Release r,string zip,string next){
  var a=Package(r);
  if(new FileInfo(zip).Length!=a.size||!Matches(zip,a.digest.Substring(7).ToUpperInvariant()))throw new InvalidDataException("Контрольная сумма обновления не совпала.");
  using(var archive=ZipFile.OpenRead(zip)){
   var exe=archive.Entries.Single(x=>x.FullName=="Camp.exe");
   if(exe.Length>67108864)throw new InvalidDataException();
   exe.ExtractToFile(next);
  }
  var meta=AssemblyName.GetAssemblyName(next);
  if(meta.Name!="Camp"||meta.Version!=Number(r))throw new InvalidDataException("Версия файла отличается от выпуска.");
 }
 static string Prepare(Release r){
  Package(r);
  string dir=Path.GetFullPath(".camp/update-"+Guid.NewGuid().ToString("N"));
  Directory.CreateDirectory(dir);
  string zip=dir+"/release.zip",next=dir+"/Camp.exe";
  using(var web=new UpdateWeb())web.DownloadFile("https://github.com/"+Repo+"/releases/download/"+r.tag_name+"/CampFriends.zip",zip);
  Unpack(r,zip,next);File.Delete(zip);return next;
 }
 static async Task ReplaceAndStart(string next,string target){
  string backup=Path.Combine(Path.GetDirectoryName(next),"previous.exe");
  using(var ready=new System.Threading.EventWaitHandle(false,System.Threading.EventResetMode.ManualReset,"Local\\Camp-"+Path.GetFileName(Path.GetDirectoryName(next)))){
   File.Replace(next,target,backup);
   try{
    var psi=new ProcessStartInfo(target,"--updated "+Path.GetFileName(Path.GetDirectoryName(next))){WorkingDirectory=Path.GetDirectoryName(target),UseShellExecute=false};
    using(var child=Process.Start(psi)){
     bool ok=await Task.Run(()=>{for(int i=0;i<100&&!child.HasExited;i++)if(ready.WaitOne(200))return true;return false;});
     if(!ok)throw new IOException("Новая версия не открылась.");
    }
   }catch{
    File.Replace(backup,target,null);
    throw;
   }
  }
 }
 static void NotifyReady(string[] args){
  if(args.Length!=2||args[0]!="--updated"||!Regex.IsMatch(args[1],@"\Aupdate-[0-9a-f]{32}\z"))return;
  try{using(var h=System.Threading.EventWaitHandle.OpenExisting("Local\\Camp-"+args[1]))h.Set();}
  catch(System.Threading.WaitHandleCannotBeOpenedException){}
 }
 Release available;
 Button updateButton;
 async void CheckUpdate(){
  updateButton.Enabled=false;updateButton.Text="Проверяю обновления…";
  try{
   var r=await Task.Run(()=>Latest());
   if(IsDisposed)return;
   if(Number(r)>Installed){
    Package(r);available=r;updateButton.BackColor=hot;updateButton.Text="Обновить и перезапустить";
    status.Text="Доступен Camp "+r.tag_name+".";
   }else updateButton.Text="Установлена последняя версия";
  }catch(Exception){if(!IsDisposed)updateButton.Text="Повторить проверку";}
  finally{if(!IsDisposed)updateButton.Enabled=true;}
 }
 async void UpdateClick(){
  if(managed!=null||backingUp){status.Text="Останови сервер и дождись сохранения перед обновлением.";return;}
  if(available==null){CheckUpdate();return;}
  if(listener!=null){MessageBox.Show(this,"Дождись завершения загрузок у друзей и останови раздачу перед обновлением.","Camp");return;}
  if(MessageBox.Show(this,"Установить Camp "+available.tag_name+" из GitHub и перезапустить Camp? Сборки, настройки и скины сохранятся.","Обновление Camp",MessageBoxButtons.YesNo)!=DialogResult.Yes)return;
  Enabled=false;
  try{
   status.Text="Загрузка и проверка обновления…";
   string next=await Task.Run(()=>Prepare(available));
   status.Text="Перезапуск Camp…";
   await ReplaceAndStart(next,Application.ExecutablePath);
   Enabled=true;Close();
  }catch(Exception ex){
   Enabled=true;status.Text="Не удалось обновить Camp. Можно повторить попытку.";
   MessageBox.Show(this,ex.GetBaseException().Message,"Обновление Camp");
  }
 }
}

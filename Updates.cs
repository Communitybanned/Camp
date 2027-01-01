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

[assembly: AssemblyVersion("1.12.1.0")]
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
 const string Releases="https://github.com/"+Repo+"/releases/";
 const int MaxUpdateBytes=67108864;
 static UpdateWeb FreshWeb(){
  var web=new UpdateWeb();
  web.CachePolicy=new System.Net.Cache.RequestCachePolicy(System.Net.Cache.RequestCacheLevel.NoCacheNoStore);
  web.Headers[HttpRequestHeader.CacheControl]="no-cache";
  web.Encoding=System.Text.Encoding.UTF8;
  return web;
 }
 static Release ReadRelease(string data){
  var r=new JavaScriptSerializer().Deserialize<Release>(data);
  Version v;
  if(r==null||r.draft||r.prerelease||!Regex.IsMatch(r.tag_name??"",@"\Av\d+\.\d+\.\d+\z")||
     !Version.TryParse(r.tag_name.Substring(1),out v))throw new InvalidDataException("Неизвестный формат версии GitHub.");
  Package(r);
  return r;
 }
 static Release FetchRelease(bool backup){
  string url=backup?Releases+"latest/download/CampUpdate.json":"https://api.github.com/repos/"+Repo+"/releases/latest";
  using(var web=FreshWeb())return ReadRelease(web.DownloadString(url+"?check="+Guid.NewGuid().ToString("N")));
 }
 static string UpdateError(Exception ex){
  var web=ex as WebException;
  if(web==null)return ex is InvalidDataException?ex.Message:"неверный ответ";
  var response=web.Response as HttpWebResponse;
  if(response!=null){
   if(response.Headers["X-RateLimit-Remaining"]=="0")return "исчерпан лимит запросов";
   return "HTTP "+(int)response.StatusCode;
  }
  switch(web.Status){
   case WebExceptionStatus.Timeout:return "истекло время ожидания";
   case WebExceptionStatus.NameResolutionFailure:return "ошибка DNS";
   case WebExceptionStatus.TrustFailure:
   case WebExceptionStatus.SecureChannelFailure:return "ошибка TLS";
   default:return "нет соединения";
  }
 }
 static Release Latest(){
  try{return FetchRelease(false);}
  catch(Exception api){
   try{return FetchRelease(true);}
   catch(Exception backup){
    throw new IOException("GitHub API — "+UpdateError(api)+". Резервная проверка — "+UpdateError(backup)+".");
   }
  }
 }
 static Version Number(Release r){return new Version(r.tag_name.Substring(1)+".0");}
 static Asset Package(Release r){
  var found=(r.assets??new Asset[0]).Where(x=>x!=null&&x.name=="CampFriends.zip").ToArray();
  if(found.Length!=1)throw new InvalidDataException("В выпуске должен быть один файл CampFriends.zip.");
  var a=found[0];
  if(a.size<=0||a.size>MaxUpdateBytes||!Regex.IsMatch(a.digest??"",@"\Asha256:[0-9a-f]{64}\z"))throw new InvalidDataException("Нет корректной контрольной суммы GitHub.");
  return a;
 }
 class MismatchedPackage:IOException {
  public MismatchedPackage():base("Размер или SHA-256 архива не совпадает с данными GitHub. Обновление отменено."){}
 }
 static void Unpack(Release r,string zip,string next){
  var a=Package(r);
  if(new FileInfo(zip).Length!=a.size||!Matches(zip,a.digest.Substring(7).ToUpperInvariant()))throw new MismatchedPackage();
  using(var archive=ZipFile.OpenRead(zip)){
   var exe=archive.Entries.Single(x=>x.FullName=="Camp.exe");
   if(exe.Length>MaxUpdateBytes)throw new InvalidDataException();
   exe.ExtractToFile(next);
  }
  var meta=AssemblyName.GetAssemblyName(next);
  if(meta.Name!="Camp"||meta.Version!=Number(r))throw new InvalidDataException("Имя или версия Camp.exe не соответствует "+r.tag_name+".");
 }
 static void DownloadPackage(Release r,string zip){
  string url=Releases+"download/"+r.tag_name+"/CampFriends.zip?sha256="+Package(r).digest.Substring(7);
  using(var web=FreshWeb())
  using(var input=web.OpenRead(url+"&request="+Guid.NewGuid().ToString("N")))
  using(var output=File.Create(zip)){
   byte[] buffer=new byte[65536];
   int n;
   while((n=input.Read(buffer,0,buffer.Length))>0){
    if(output.Length+n>MaxUpdateBytes)throw new InvalidDataException("Архив обновления слишком большой.");
    output.Write(buffer,0,n);
   }
  }
 }
 static string Prepare(Release r){
  return PrepareVerified(r,DownloadPackage,Latest);
 }
 static string PrepareVerified(Release r,Action<Release,string> download,Func<Release> refresh){
  Package(r);
  string dir=Path.GetFullPath(".camp/update-"+Guid.NewGuid().ToString("N"));
  Directory.CreateDirectory(dir);
  string zip=dir+"/release.zip",next=dir+"/Camp.exe";
  try{
   download(r,zip);
   try{Unpack(r,zip,next);}
   catch(MismatchedPackage){
    var fresh=refresh();
    if(fresh.tag_name!=r.tag_name)throw new IOException("На GitHub появился другой выпуск. Проверь обновления ещё раз.");
    download(fresh,zip);
    Unpack(fresh,zip,next);
   }
   File.Delete(zip);return next;
  }catch{try{Directory.Delete(dir,true);}catch(IOException){}catch(UnauthorizedAccessException){}throw;}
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
  available=null;updateButton.BackColor=tile;
  updateButton.Enabled=false;updateButton.Text="Проверяю обновления…";
  try{
   var r=await Task.Run(()=>Latest());
   if(IsDisposed)return;
   if(Number(r)>Installed){
    Package(r);available=r;updateButton.BackColor=hot;updateButton.Text="Обновить и перезапустить";
    status.Text="Доступен Camp "+r.tag_name+".";RecordActivity(status.Text);
   }else updateButton.Text="Установлена последняя версия";
  }catch(Exception ex){
   if(!IsDisposed){
    updateButton.Text="Повторить проверку";
    status.Text=ex.Message;
   }
  }
  finally{if(!IsDisposed)updateButton.Enabled=true;}
 }
 async void UpdateClick(){
  if(managed!=null||backingUp){status.Text="Останови сервер и дождись сохранения перед обновлением.";return;}
  if(available==null){CheckUpdate();return;}
  if(listener!=null){CampMessage.Show(this,"Дождись завершения загрузок у друзей и останови раздачу перед обновлением.","Camp");return;}
  if(CampMessage.Show(this,"Установить Camp "+available.tag_name+" из GitHub и перезапустить Camp? Сборки, настройки и скины сохранятся.","Обновление Camp",MessageBoxButtons.YesNo)!=DialogResult.Yes)return;
  Enabled=false;
  try{
   RecordActivity("Обновление Camp "+available.tag_name+" • загрузка");status.Text="Загрузка и проверка обновления…";
   string next=await Task.Run(()=>Prepare(available));
   RecordActivity("Camp "+available.tag_name+" • архив проверен");status.Text="Перезапуск Camp…";
   await ReplaceAndStart(next,Application.ExecutablePath);
   Enabled=true;Close();
  }catch(Exception ex){
   Enabled=true;available=null;updateButton.Text="Повторить проверку";updateButton.BackColor=tile;
   status.Text="Не удалось обновить Camp. Можно повторить проверку.";
   CampMessage.Show(this,ex.GetBaseException().Message,"Обновление Camp");
  }
 }
}

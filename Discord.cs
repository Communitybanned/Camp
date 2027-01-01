using System;
using System.IO;
using System.IO.Pipes;
using System.Text;

using System.Threading;
using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;
using System.Web.Script.Serialization;
partial class Camp {
 const string DiscordApp="1588598992240119974";
 const string discordConfig=".camp/discord.txt";
 Presence discordPresence;
 readonly long openedAt=(long)(DateTime.UtcNow-new DateTime(1970,1,1)).TotalSeconds;
 sealed class Presence:IDisposable {
  readonly string id,pipeName;
  readonly long start;
  readonly int pid=Process.GetCurrentProcess().Id;
  volatile bool done;
  volatile NamedPipeClientStream connection;
  public volatile string status="Ищу Discord…";
  public Presence(string app,long since,string pipe="discord-ipc-"){pipeName=pipe;id=app;start=since;new Thread(Loop){IsBackground=true}.Start();}
  public void Dispose(){done=true;var p=connection;if(p!=null)p.Dispose();}
  static void Send(Stream p,int op,string json){
   var bytes=Encoding.UTF8.GetBytes(json);
   var w=new BinaryWriter(p,Encoding.UTF8,true);
   w.Write(op);w.Write(bytes.Length);w.Write(bytes);w.Flush();
  }
  static string Read(Stream p){
   var r=new BinaryReader(p,Encoding.UTF8,true);
   while(true){
    int op=r.ReadInt32(),n=r.ReadInt32();
    if(n<0||n>1048576)throw new IOException();
    var b=r.ReadBytes(n);if(b.Length!=n)throw new EndOfStreamException();
    string s=Encoding.UTF8.GetString(b);
    if(op==3){Send(p,4,s);continue;}
    if(op!=1)throw new IOException();
    return s;
   }
  }
  sealed class Reply{public string evt{get;set;}public string nonce{get;set;}public string cmd{get;set;}}
  void Loop(){
   var json=new JavaScriptSerializer();
   while(!done){
    status="Ожидаю настольный Discord";
    for(int i=0;i<10&&!done;i++){
     try{
      using(var p=new NamedPipeClientStream(".",pipeName+i,PipeDirection.InOut,PipeOptions.Asynchronous,System.Security.Principal.TokenImpersonationLevel.Identification)){
       connection=p;if(done)return;
       p.Connect(150);status="Проверяю приложение…";
       using(var timeout=new System.Threading.Timer(o=>p.Dispose(),null,10000,Timeout.Infinite)){
        Send(p,0,json.Serialize(new{v=1,client_id=id}));
        if(json.Deserialize<Reply>(Read(p)).evt!="READY")throw new IOException();
        string nonce=Guid.NewGuid().ToString("N");
        Send(p,1,json.Serialize(new{cmd="SET_ACTIVITY",nonce=nonce,args=new{pid=pid,activity=new{details="В лаунчере CAMP",timestamps=new{start=start},assets=new{large_image="https://cdn.discordapp.com/app-icons/"+id+"/085d0288f4528a9d99c0ce296446649b.png?size=512",large_text="CAMP"}}}}));
        var answer=json.Deserialize<Reply>(Read(p));
        if(answer.nonce!=nonce||answer.cmd!="SET_ACTIVITY"||answer.evt=="ERROR")throw new IOException();
        timeout.Change(Timeout.Infinite,Timeout.Infinite);
       }
       status="Discord принял статус";
       while(!done)Read(p);
      }
     }catch(Exception){
      if(status=="Проверяю приложение…"){status="Проверь Application ID и Discord";break;}
      if(status=="Discord принял статус"){status="Связь потеряна, повторю подключение";break;}
     }finally{connection=null;}
    }
    for(int t=0;t<100&&!done;t++)Thread.Sleep(100);
   }
  }
 }
 string DiscordChoice(){
  try{return File.Exists(discordConfig)&&File.ReadAllText(discordConfig).Trim()=="off"?"off":DiscordApp;}catch(Exception){return "";}
 }
 void StartPresence(){
  if(discordPresence!=null)discordPresence.Dispose();discordPresence=null;
  string app=DiscordChoice();
  if(app==DiscordApp)discordPresence=new Presence(app,openedAt);
 }
 void DiscordSettings(){
  using(var f=new Form{Text="Camp   /   Discord",ClientSize=new Size(504,327),Font=Font,BackColor=ink})
  using(var timer=new System.Windows.Forms.Timer{Interval=500}){
   string choice=DiscordChoice();
   var show=Put(f,new CheckBox{Text="Показывать CAMP в активности Discord",Checked=choice!="off"&&choice!="",ForeColor=bright},24,12,458,42);
   Txt(f,"Значок и время с открытия Camp видны, пока лаунчер работает, в том числе в трее.",24,57,458,58,10,muted);
   Txt(f,"Нужен запущенный Discord для ПК. Видимость для друзей зависит от настроек активности в Discord.",24,120,454,70,10,muted);
   var label=Txt(f,"",24,196,455,40,10,bright);
   Action update=()=>label.Text=discordPresence==null?"Статус выключен":discordPresence.status;
   update();timer.Tick+=delegate{update();};timer.Start();
   Tap(f,"Закрыть",24,254,195,46,()=>f.Close());
   Tap(f,"Применить",230,254,249,46,()=>{
    Directory.CreateDirectory(".camp");File.WriteAllText(discordConfig,show.Checked?DiscordApp:"off");StartPresence();update();
   },true);
   Popup(f);
  }
 }
}

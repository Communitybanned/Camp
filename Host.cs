using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Text;
using System.Windows.Forms;
using System.Threading.Tasks;
using System.Diagnostics;
using System.Collections.Concurrent;
using System.Text.RegularExpressions;

partial class Camp {
 Process managed;
 string managedRoot,bind;
 bool readyToJoin,joinWhenReady,stopping,restartAfter,backingUp,exitAfter,sawReady;
 Button stopHost,restartHost,adventure,sendCommand,saveHost;
 Label presence,addressLabel;
 TextBox console,command;
 CheckBox autoCopy,homeVpn;
 readonly ConcurrentQueue<string> output=new ConcurrentQueue<string>();
 readonly Timer pulse=new Timer{Interval=300};
 int ticks;
 static ProcessStartInfo JavaServer(string root,string ip){
  string forge=File.Exists(Path.Combine(root,"libraries/net/minecraftforge/forge/1.20.1-47.4.29/win_args.txt"))?"47.4.29":Directory.Exists(Path.Combine(root,"libraries/net/minecraftforge/forge/1.20.1-47.4.10"))?"47.4.10":"47.4.22";
  string arg="libraries/net/minecraftforge/forge/1.20.1-"+forge+"/win_args.txt";
  Existing(Path.Combine(root,arg));
  var java=Existing(Path.Combine(EnsureJava(delegate{}),"java.exe"));
  return new ProcessStartInfo(java,"-Dfile.encoding=UTF-8 -Dsun.stdout.encoding=UTF-8 -Dsun.stderr.encoding=UTF-8 -Xms1G -Xmx"+(forge=="47.4.29"?8:forge=="47.4.10"?6:4)+"G @"+arg+" nogui"){
   WorkingDirectory=root,UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,
   RedirectStandardOutput=true,RedirectStandardError=true,StandardOutputEncoding=Encoding.UTF8,StandardErrorEncoding=Encoding.UTF8
  };
 }
 void OpenConsole(string root,string ip,bool play){
  var child=new Process{StartInfo=JavaServer(root,ip)};
  DataReceivedEventHandler line=(o,e)=>{if(e.Data!=null)output.Enqueue(e.Data);};
  child.OutputDataReceived+=line;child.ErrorDataReceived+=line;
  console.Clear();
  child.Start();
  managed=child;managedRoot=root;bind=ip;
  joinWhenReady=play;sawReady=readyToJoin=stopping=restartAfter=false;
  child.BeginOutputReadLine();child.BeginErrorReadLine();
  Navigate(3);Probe();
 }
 void RefreshControls(){
  bool active=managed!=null;
  bool local=!Guest&&File.Exists(server+"/start-server.cmd");
  launchServer.Enabled=local&&!active&&!backingUp;
  worldButton.Enabled=local&&!active&&!backingUp;
  serverFolder.Enabled=local;
  vpn.Enabled=homeVpn.Enabled=local&&!active&&!backingUp;
  homeVpn.Visible=local;
  stopHost.Enabled=active&&!stopping;
  restartHost.Enabled=saveHost.Enabled=sendCommand.Enabled=command.Enabled=active&&readyToJoin&&!stopping;
  bool solo=SoloProfile;
  lobbyCopyIp.Visible=serverCopyIp.Visible=!solo&&(local||Guest);
  gameOnly.Visible=!solo;
  if(solo){presence.Text="Мои миры";presence.ForeColor=Color.White;addressLabel.Text="Открыть папку";}
  adventure.Enabled=!backingUp&&!stopping&&(local||Guest);
  adventure.Text=solo?"▶   Играть соло":Guest?"▶   Присоединиться":active&&managedRoot==server?"▶   Войти в мир":"▶   Начать приключение";
  autoCopy.Enabled=!backingUp&&!stopping;
  if(active)serverInfo.Text="Сервер   /   "+WorldName(managedRoot)+"    •    "+bind+":25565";
  setupZip.Visible=setupFolder.Visible=CustomPack&&!local&&!active;
  setAddress.Visible=Guest&&!active;
  refreshOrigin.Enabled=File.Exists(Origin);
  refreshOrigin.Text="Обновить выбранный профиль";
  if(!local&&!active)eulaStatus.Text=CustomPack?"Для своего сервера добавь серверную сборку Forge 47.4.10. Для входа к другу укажи его адрес Radmin.":"Сервер запускает владелец сборки.";
  if(Guest&&!active)serverInfo.Text="Сервер группы   /   "+(FriendAddress()??"Адрес не указан");
  if(Guest&&!active){serverFolder.Visible=worldButton.Visible=vpn.Visible=autoCopy.Visible=false;}
  else serverFolder.Visible=worldButton.Visible=vpn.Visible=autoCopy.Visible=true;
  launchServer.Visible=stopHost.Visible=restartHost.Visible=saveHost.Visible=command.Visible=sendCommand.Visible=active||local;
  if(!active&&Guest){
   console.Text="Выбери «Адрес друга», если сервер запускает другой игрок. Затем нажми «Присоединиться» на главной."+
    (CustomPack?"\r\n\r\nДля своего сервера нужен отдельный серверный комплект от автора. Выбери «Сервер из ZIP» или «Сервер из папки».":"");
  }
  if(!active&&local&&File.Exists(server+"/server.properties"))serverInfo.Text=packs.Text+"   /   "+WorldName(server);
 }
 void Pump(){
  if(++ticks%20==1)Probe();
  if(managed==null)return;
  bool ended=managed.HasExited;
  if(ended)managed.WaitForExit();
  var buffer=new StringBuilder();string line;
  while((ended||buffer.Length<50000)&&output.TryDequeue(out line)){
   buffer.AppendLine(line);
   if(!sawReady&&Regex.IsMatch(line,@"\[Server thread/INFO\].*:\s*Done \([0-9.,]+s\)!")){
    sawReady=true;
    if(!stopping&&!ended){
     readyToJoin=true;status.Text="Мир готов. Адрес: "+bind+":25565";
     RefreshControls();Probe();
     if(joinWhenReady&&!Guest&&managedRoot==server){joinWhenReady=false;LaunchGameAt(bind);}
    }
   }
  }
  if(buffer.Length>0){
   if(console.TextLength+buffer.Length>115000){
    var all=console.Text+buffer.ToString();console.Text=all.Substring(Math.Max(0,all.Length-70000));
   }else console.AppendText(buffer.ToString());
   console.SelectionStart=console.TextLength;console.ScrollToCaret();
  }
  if(ended)FinishedHost();
 }
 async void FinishedHost(){
  string root=managedRoot;
  bool clean=sawReady&&managed.ExitCode==0;
  bool again=restartAfter&&clean,closing=exitAfter&&clean;
  managed.Dispose();managed=null;readyToJoin=stopping=joinWhenReady=exitAfter=restartAfter=false;
  backingUp=clean&&autoCopy.Checked;RefreshHome();
  if(!clean){
   Diagnose(root,console.Text);return;
  }
  status.Text="Сервер остановлен. Мир сохранён.";
  if(backingUp){
   status.Text="Сервер остановлен. Создаю копию мира…";
   try{
    await Task.Run(()=>ManageWorld(root,2,"","",WorldName(root),""));
    status.Text="Мир сохранён. Резервная копия в CampBackups.";
   }catch(Exception e){again=closing=false;status.Text="Ошибка резервной копии.";MessageBox.Show(this,e.GetBaseException().Message,"Camp");}
   finally{backingUp=false;RefreshHome();}
  }
  if(closing)Close();
  else if(again&&root==server)BeginHost(false);
 }
 void SendLine(string text){
  if(managed==null||managed.HasExited||stopping)return;
  string cmd=text.Trim().TrimStart('/');
  if(cmd.Length==0||cmd.Contains("\r")||cmd.Contains("\n"))return;
  managed.StandardInput.WriteLine(cmd);managed.StandardInput.Flush();
  if(cmd.Equals("stop",StringComparison.OrdinalIgnoreCase)){stopping=true;joinWhenReady=false;status.Text="Сервер сохраняет мир…";RefreshControls();}
 }
 void CloseHost(object sender,FormClosingEventArgs e){
  if(!Enabled||backingUp){e.Cancel=true;return;}
  if(managed==null){StopShare();return;}
  e.Cancel=true;
  if(stopping){exitAfter=true;restartAfter=false;return;}
  if(MessageBox.Show(this,"Остановить сервер, сохранить мир и закрыть Camp? Игроки будут отключены.","Сервер работает",MessageBoxButtons.YesNo)==DialogResult.Yes){
   exitAfter=true;restartAfter=false;SendLine("stop");
  }
 }
 void BuildHost(Panel host){
  serverInfo=Txt(host,"",2,44,556,34,12,Color.White,true);
  serverCopyIp=Tap(host,"Копировать адрес",565,38,207,37,CopyServerAddress);
  vpn.Text="Radmin VPN";Put(host,vpn,2,86,147,31);
  autoCopy=Put(host,new CheckBox{Text="Копия после остановки",Checked=!File.Exists(".camp/no-auto-copy")},156,86,241,31);
  autoCopy.CheckedChanged+=delegate{
   Directory.CreateDirectory(".camp");
   if(autoCopy.Checked)File.Delete(".camp/no-auto-copy");else File.WriteAllText(".camp/no-auto-copy","1");
  };
  worldButton=Tap(host,"Управление мирами",404,81,197,40,Worlds);
  serverFolder=Tap(host,"Папка сервера",610,81,162,40,()=>Process.Start(server));
  launchServer=Tap(host,"Запустить сервер",1,132,260,44,StartServer,true);
  stopHost=Tap(host,"Остановить",270,132,151,44,()=>SendLine("stop"));
  restartHost=Tap(host,"Перезапустить",430,132,167,44,()=>{restartAfter=true;SendLine("stop");});
  saveHost=Tap(host,"Сохранить мир",606,132,166,44,()=>SendLine("save-all flush"));
  console=Put(host,new TextBox{ReadOnly=true,Multiline=true,ScrollBars=ScrollBars.Vertical,BackColor=rail,ForeColor=Color.FromArgb(206,221,238),BorderStyle=BorderStyle.None,Font=new Font("Consolas",9),Text="Здесь появится журнал сервера, запущенного через Camp."},2,190,770,171);
  command=Put(host,new TextBox{BackColor=tile,ForeColor=Color.White,Font=new Font("Consolas",12),MaxLength=500},2,381,505,32);
  Action submit=()=>{SendLine(command.Text);command.Clear();};
  sendCommand=Tap(host,"Отправить",518,373,123,40,submit,true);
  command.KeyDown+=(s,e)=>{if(e.KeyCode==Keys.Enter){e.SuppressKeyPress=true;submit();}};
  Tap(host,"Журнал",650,373,122,40,()=>Diagnose(managed==null?server:managedRoot,console.Text));
  eulaStatus=Txt(host,"",1,422,578,85,10,muted);
  Tap(host,"Читать EULA ↗",596,442,175,40,()=>Process.Start(new ProcessStartInfo("https://aka.ms/MinecraftEULA"){UseShellExecute=true}));
  setupZip=Tap(host,"Сервер из ZIP",255,81,213,40,()=>ImportPack(true,true));
  setupFolder=Tap(host,"Сервер из папки",480,81,244,40,()=>ImportPack(false,true));
  setAddress=Tap(host,"Адрес друга",1,81,242,40,AddressDialog);
  pulse.Tick+=delegate{Pump();};Shown+=delegate{pulse.Start();};
  FormClosed+=delegate{pulse.Dispose();};
 }
}

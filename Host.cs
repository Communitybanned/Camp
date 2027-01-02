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
 Button center,stopHost,restartHost,adventure,sendCommand,saveHost;
 Label presence,addressLabel;
 TextBox console,command;
 CheckBox autoCopy,homeVpn;
 readonly ConcurrentQueue<string> output=new ConcurrentQueue<string>();
 readonly Timer pulse=new Timer{Interval=300};
 int ticks;
 static ProcessStartInfo JavaServer(string root,string ip){
  string forge=File.Exists(Path.Combine(root,"libraries/net/minecraftforge/forge/1.20.1-47.4.29/win_args.txt"))?"47.4.29":Directory.Exists(Path.Combine(root,"libraries/net/minecraftforge/forge/1.20.1-47.4.10"))?"47.4.10":"47.4.22";
  var platform=File.Exists(Path.Combine(root,requirements))?Platform.Read(root):new Platform("1.20.1","Forge",forge);
  string arg=platform.Args;forge=platform.Version;
  Existing(Path.Combine(root,arg));
  var java=Existing(Path.Combine(JavaFor(platform,delegate{}),"java.exe"));
  return new ProcessStartInfo(java,"-Dfile.encoding=UTF-8 -Dsun.stdout.encoding=UTF-8 -Dsun.stderr.encoding=UTF-8 -Xms1G -Xmx"+ServerRam(root)+"G "+(platform.Fabric?"-jar ":"@")+arg+" nogui"){
   WorkingDirectory=root,UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,
   RedirectStandardOutput=true,RedirectStandardError=true,StandardOutputEncoding=Encoding.UTF8,StandardErrorEncoding=Encoding.UTF8
  };
 }
 void OpenConsole(string root,string ip,bool play){
  var child=new Process{StartInfo=JavaServer(root,ip)};
  child.StartInfo.EnvironmentVariables.Remove("CAMP_CURSEFORGE_API_KEY");
  DataReceivedEventHandler line=(o,e)=>{if(e.Data!=null)output.Enqueue(e.Data);};
  child.OutputDataReceived+=line;child.ErrorDataReceived+=line;
  console.Clear();
  child.Start();
  startup.Restart();job=null;endpoints.Clear();mspt="—";generation++;roster=new string[0];tps="—";managed=child;managedRoot=root;bind=ip;
  joinWhenReady=play;sawReady=readyToJoin=stopping=restartAfter=false;
  child.BeginOutputReadLine();child.BeginErrorReadLine();
  Navigate(3);Probe();
 }
 void RefreshControls(){
  bool active=managed!=null;
  bool local=CanHost(HostPack),homeLocal=CanHost(packs.Text)&&!Guest;
  hostPack.Enabled=!active&&!backingUp;
  hostWorld.Enabled=local&&!active&&!backingUp&&hostWorld.Items.Count>0;
  launchServer.Enabled=local&&!active&&!backingUp&&hostWorld.SelectedIndex>=0;
  worldButton.Enabled=local&&!active&&!backingUp;
  serverFolder.Enabled=local;
  vpn.Enabled=local&&!active&&!backingUp;
  homeVpn.Enabled=homeLocal&&!active&&!backingUp;
  homeVpn.Visible=homeLocal;
  configButton.Visible=local&&!FriendMode;configButton.Enabled=!active&&!backingUp;
  center.Visible=active;center.Enabled=active&&readyToJoin&&!stopping;
  stopHost.Enabled=active&&!stopping;
  restartHost.Enabled=saveHost.Enabled=sendCommand.Enabled=command.Enabled=active&&readyToJoin&&!stopping;
  bool solo=SoloProfile;
  lobbyCopyIp.Visible=!solo&&(homeLocal||Guest);
  RefreshModes(local,active);
  gameOnly.Visible=!solo;
  if(solo){presence.Text="Мои миры";presence.ForeColor=Color.White;addressLabel.Text="Открыть папку";}
  adventure.Enabled=!backingUp&&!stopping&&(homeLocal||Guest||!active);
  adventure.Text=!homeLocal&&!Guest&&!solo?"Создать сервер":solo?"▶   Играть соло":Guest?"▶   Присоединиться":active&&managedRoot==server?"▶   Войти в мир":"▶   Начать приключение";
  autoCopy.Enabled=!backingUp&&!stopping;
  refreshOrigin.Enabled=File.Exists(Origin);
  refreshOrigin.Text="Обновить выбранный профиль";

 }
 void Pump(){
  if(++ticks%20==1)Probe();
  if(managed==null)return;
  bool ended=managed.HasExited;if(!ended)RunJob();
  if(ended)managed.WaitForExit();
  var buffer=new StringBuilder();string line;
  while((ended||buffer.Length<50000)&&output.TryDequeue(out line)){
   ObserveServerLine(line);buffer.AppendLine(line);
   if(!sawReady&&Regex.IsMatch(line,@"\[Server thread/INFO\].*:\s*Done \([0-9.,]+s\)!")){
    sawReady=true;
    if(!stopping&&!ended){
     startup.Stop();readyToJoin=true;RecordActivity("Мир готов • "+HostPack);status.Text="Мир готов • "+bind+":25565 • Добавь игроков в «Мастере сервера»";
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
  bool retry=ShouldRetry(root,managed.ExitCode,stopping||exitAfter);
  bool clean=sawReady&&managed.ExitCode==0;
  bool again=restartAfter&&clean,closing=exitAfter&&clean;
  managed.Dispose();managed=null;readyToJoin=stopping=joinWhenReady=exitAfter=restartAfter=false;
  backingUp=clean&&autoCopy.Checked;RefreshHome();
  if(!clean){
   RecordActivity(HostPack+" • сервер завершился с ошибкой");
   if(retry){
    int id=generation;
    status.Text="Сбой сервера. Повторный запуск через 10 секунд…";
    await System.Threading.Tasks.Task.Delay(10000);
    if(IsDisposed||Disposing||generation!=id||managed!=null)return;
    if(Enabled&&!backingUp&&HostRoot==root&&!FriendMode&&AutoRestart(root)&&Accepted(Path.Combine(root,"eula.txt")))StartServer();
    else status.Text="Автоперезапуск отменён.";
    return;
   }
   Diagnose(root,console.Text);return;
  }
  status.Text="Сервер остановлен. Мир сохранён.";RecordActivity(status.Text);
  if(backingUp){
   status.Text="Сервер остановлен. Создаю копию мира…";
   try{
    bool copied=await Task.Run(()=>{
     string world=WorldName(root);
     if(!BackupDue(root,world,BackupHours(root)))return false;
     ManageWorld(root,2,"","",world,"");return true;
    });
    if(copied)RecordActivity("Создана резервная копия мира");
    status.Text=copied?"Мир сохранён. Резервная копия в CampBackups.":"Мир сохранён. Есть недавняя копия.";
   }catch(Exception e){again=closing=false;status.Text="Ошибка резервной копии.";CampMessage.Show(this,e.GetBaseException().Message,"Camp");}
   finally{backingUp=false;RefreshHome();}
  }
  if(closing)Close();
  else if(again&&root==HostRoot)BeginHost(false);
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
  if(CampMessage.Show(this,"Остановить сервер, сохранить мир и закрыть Camp? Игроки будут отключены.","Сервер работает",MessageBoxButtons.YesNo)==DialogResult.Yes){
   exitAfter=true;restartAfter=false;SendLine("stop");
  }
 }
 void BuildHost(Panel host){
  BuildServerChoices(host);
  BuildModes(host);
  serverCopyIp=Tap(host,"Копировать адрес",565,7,207,37,CopyHostAddress);
  vpn.Text="Radmin VPN";Put(host,vpn,2,118,147,31);
  autoCopy=Put(host,new CheckBox{Text="Копия после остановки",Checked=!File.Exists(".camp/no-auto-copy")},156,118,241,31);
  autoCopy.CheckedChanged+=delegate{
   Directory.CreateDirectory(".camp");
   if(autoCopy.Checked)File.Delete(".camp/no-auto-copy");else File.WriteAllText(".camp/no-auto-copy","1");
  };
  worldButton=Tap(host,"Управление мирами",404,113,197,40,Worlds);
  serverFolder=Tap(host,"Папка сервера",610,113,162,40,()=>Process.Start(HostRoot));
  launchServer=Tap(host,"Запустить сервер",1,163,260,44,StartServer,true);
  stopHost=Tap(host,"Остановить",270,163,151,44,()=>SendLine("stop"));
  restartHost=Tap(host,"Перезапустить",430,163,167,44,()=>{restartAfter=true;SendLine("stop");});
  saveHost=Tap(host,"Сохранить мир",606,163,166,44,()=>SendLine("save-all flush"));
  console=Put(host,new TextBox{ReadOnly=true,Multiline=true,ScrollBars=ScrollBars.Vertical,BackColor=rail,ForeColor=Color.FromArgb(206,221,238),BorderStyle=BorderStyle.None,Font=new Font("Consolas",9),Text=Tr("Здесь появится журнал сервера, запущенного через Camp.")},2,219,770,142);
  command=Put(host,new TextBox{BackColor=tile,ForeColor=Color.White,Font=new Font("Consolas",12),MaxLength=500},2,381,505,32);
  Action submit=()=>{SendLine(command.Text);command.Clear();};
  sendCommand=Tap(host,"Отправить",518,373,123,40,submit,true);
  command.KeyDown+=(s,e)=>{if(e.KeyCode==Keys.Enter){e.SuppressKeyPress=true;submit();}};
  hostLog=Tap(host,"Журнал",650,373,122,40,()=>Diagnose(managed==null?HostRoot:managedRoot,console.Text));
  eulaStatus=Txt(host,"",1,422,387,85,10,muted);
  configButton=Tap(host,"Настройки",398,442,185,40,ServerOptions);
  readTerms=Tap(host,"Читать EULA ↗",596,442,175,40,()=>Process.Start(new ProcessStartInfo("https://aka.ms/MinecraftEULA"){UseShellExecute=true}));
  center=Tap(host,"Управление",596,442,175,40,ControlCenter,true);center.BringToFront();
  pulse.Tick+=delegate{Pump();};Shown+=delegate{pulse.Start();};
  FormClosed+=delegate{pulse.Dispose();};
 }
}

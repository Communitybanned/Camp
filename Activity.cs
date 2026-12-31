using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Windows.Forms;
using System.Threading.Tasks;
using System.Collections.Generic;
partial class Camp {
 const string eventsFile=".camp/downloads.log";
 void RecordActivity(string message){
  try{
   Directory.CreateDirectory(".camp");
   if(bell!=null)bell.Text="• Уведомления";
   var old=File.Exists(eventsFile)?File.ReadLines(eventsFile).Take(49).ToArray():new string[0];
   File.WriteAllLines(eventsFile,new[]{DateTime.Now.ToString("dd.MM HH:mm")+"   "+message}.Concat(old));
  }catch(Exception e){System.Diagnostics.Debug.WriteLine(e.Message);}
 }
 static string PlayFile(string name){return Path.Combine("Packs",name,".camp-time");}
 static long PlaySeconds(string name){
  try{long n;return long.TryParse(File.ReadAllText(PlayFile(name)),out n)&&n>=0?n:0;}catch(IOException){return 0;}
 }
 void TrackPlay(string name,System.Diagnostics.Process proc,string world){
  DateTime began=DateTime.Now;bool finished=false;
  var timer=new Timer{Interval=10000};var elapsed=System.Diagnostics.Stopwatch.StartNew();
  long prior=PlaySeconds(name);
  Action save=()=>{
   try{
    if(!Directory.Exists("Packs/"+name))return;
    long seconds=(long)elapsed.Elapsed.TotalSeconds;
    if(proc.HasExited)seconds=Math.Max(0,(long)(proc.ExitTime-proc.StartTime).TotalSeconds);
    File.WriteAllText(PlayFile(name),(prior+seconds).ToString());
   }catch(Exception e){System.Diagnostics.Debug.WriteLine(e.Message);}
  };
  Action complete=()=>{
   if(finished)return;finished=true;save();timer.Dispose();
   try{
    long len=Math.Max(0,PlaySeconds(name)-prior);
    File.AppendAllText(PlayFile(name)+".log",began.Ticks+"\t"+len+"\t"+(!proc.HasExited?"open":proc.ExitCode==0?"ok":"error")+"\t"+world+"\r\n");
   }catch(Exception e){System.Diagnostics.Debug.WriteLine(e.Message);}
  };
  FormClosedEventHandler finish=(s,e)=>complete();
  FormClosed+=finish;
  timer.Tick+=delegate{save();if(proc.HasExited){FormClosed-=finish;complete();}};
  save();RecordActivity("Запуск игры • "+name);timer.Start();
 }
 void ActivityCenter(){
  using(var f=new Form{Text="Camp   /   Активность",ClientSize=new Size(706,505),Font=Font,BackColor=ink}){
   Txt(f,"Последние запуски",24,12,250,40,16,bright,true);
   Tap(f,"Статистика",282,13,181,40,SessionStats);
   var recent=Put(f,new ListBox{BackColor=rail,ForeColor=bright,BorderStyle=BorderStyle.None,IntegralHeight=false},24,64,655,115);
   var names=packs.Items.Cast<string>().Where(n=>File.Exists(PlayFile(n))).OrderByDescending(n=>File.GetLastWriteTimeUtc(PlayFile(n))).ToArray();
   foreach(string n in names){
    long sec=PlaySeconds(n);
    recent.Items.Add(File.GetLastWriteTime(PlayFile(n)).ToString("dd.MM HH:mm")+"    •    "+sec/3600+" ч "+sec/60%60+" мин    •    "+n);
   }
   if(names.Length==0)recent.Items.Add("Здесь появятся запуски Minecraft через Camp.");
   int selected=-1;
   var open=Tap(f,"Выбрать сборку",474,13,205,40,()=>{selected=recent.SelectedIndex;f.Close();},true);
   open.Enabled=names.Length>0;if(open.Enabled)recent.SelectedIndex=0;
   Txt(f,"Загрузки и обновления",24,190,420,45,15,bright,true);
   Txt(f,updateButton.Text,25,240,648,34,10,muted);
   var events=Put(f,new ListBox{BackColor=rail,ForeColor=bright,HorizontalScrollbar=true,IntegralHeight=false,BorderStyle=BorderStyle.None},24,280,655,130);
   events.Items.AddRange(File.Exists(eventsFile)?File.ReadAllLines(eventsFile):new[]{"Журнал загрузок пока пуст."});
   Tap(f,"Соединение",24,435,202,45,()=>TestConnection(f));
   Tap(f,"Пригласить друга",239,435,211,45,()=>InviteFriend(f));
   Tap(f,"Обновления",463,435,216,45,()=>{f.Close();BeginInvoke((Action)UpdateClick);}).Enabled=updateButton.Enabled;
   Popup(f);
   if(selected>=0){packs.SelectedItem=names[selected];Navigate(0);}
  }
 }
 async void TestConnection(Form f){
  string ip=TargetIp();
  if(ip==null){CampMessage.Show(f,"Для выбранной сборки нет адреса. Открой «Сервер» и укажи адрес друга или настрой свой сервер.","Соединение");return;}
  f.Enabled=false;
  try{
   var result=await Task.Run(()=>Query(ip));
   if(!f.IsDisposed)CampMessage.Show(f,packs.Text+"   •   "+ip+":25565\r\n\r\n"+(result??"Нет ответа Minecraft. Проверь запуск сервера, адрес и подключение к одной сети Radmin VPN.")+(ip=="127.0.0.1"?"\r\nЭто адрес только для твоего ПК.":""),"Проверка соединения");
  }finally{if(!f.IsDisposed)f.Enabled=true;}
 }
 void InviteFriend(Form f){
  string ip=TargetIp();
  if(ip==null||ip=="127.0.0.1"||Guest||managed==null||managedRoot!=server||!readyToJoin){
   CampMessage.Show(f,"Выбери в лобби сборку запущенного сервера с Radmin VPN. Для передачи самой сборки открой «Друзья».","Приглашение");return;
  }
  Clipboard.SetText("Играем в "+packs.Text+" через Radmin VPN. Подключись к нашей сети и добавь сервер "+ip+":25565 в Minecraft.");
  CampMessage.Show(f,"Текст с адресом скопирован. Отправь его другу лично. Код скачивания сборки передаётся отдельно.","Приглашение");
 }
 static bool BackupDue(string root,string world,int hours){
  if(hours==0)return true;
  string suffix="_"+world.Substring(0,Math.Min(60,world.Length)).TrimEnd();
  return !WorldFolders(Backups(root),false).Any(n=>n.Length==19+suffix.Length&&n.EndsWith(suffix,StringComparison.OrdinalIgnoreCase)&&Directory.GetCreationTimeUtc(Path.Combine(Backups(root),n))>DateTime.UtcNow.AddHours(-hours));
 }
 static int BackupHours(string root){
  try{int n;return int.TryParse(File.ReadAllText(root+"/.camp-interval"),out n)&&(n==6||n==12||n==24)?n:0;}catch(IOException){return 0;}
 }
 void LoadChart(Form f){
  var plot=Block(f,24,541,685,65,rail,0);
  var cpu=new Queue<float>();var ram=new Queue<float>();
  var proc=managed;int total=Math.Max(1,PhysicalGB());
  var previous=proc.TotalProcessorTime;
  var watch=System.Diagnostics.Stopwatch.StartNew();
  var timer=new Timer{Interval=1000};
  plot.Paint+=(s,e)=>{
   Action<Queue<float>,Color> draw=(q,col)=>{
    if(q.Count<2)return;
    using(var pen=new Pen(col,2))e.Graphics.DrawLines(pen,q.Select((v,i)=>new PointF(i*(plot.Width-1)/59f,(1-Math.Min(1,v))*(plot.Height-4)+2)).ToArray());
   };
   draw(cpu,ember);draw(ram,Color.Turquoise);
  };
  Txt(f,"Процессор",24,607,130,30,9,ember,true);
  Txt(f,"Память Java от ОЗУ ПК",162,607,260,30,9,Color.Turquoise,true);
  Txt(f,"Последние 60 секунд",536,607,175,30,9,muted);
  timer.Tick+=delegate{
   if(managed!=proc||proc.HasExited){timer.Stop();return;}
   proc.Refresh();var now=proc.TotalProcessorTime;
   cpu.Enqueue((float)((now-previous).TotalMilliseconds/Math.Max(1,watch.ElapsedMilliseconds)/Environment.ProcessorCount));
   ram.Enqueue(proc.WorkingSet64/1073741824f/total);
   previous=now;watch.Restart();
   if(cpu.Count>60){cpu.Dequeue();ram.Dequeue();}plot.Invalidate();
  };
  f.Disposed+=delegate{timer.Dispose();};timer.Start();
 }
}
using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Windows.Forms;
using System.Text.RegularExpressions;
using System.Collections.Generic;
using System.Threading.Tasks;
partial class Camp {
 readonly Dictionary<string,string> endpoints=new Dictionary<string,string>();
 readonly System.Diagnostics.Stopwatch startup=new System.Diagnostics.Stopwatch();
 string mspt="—",job;
 TimeSpan interval;
 DateTime nextJob;
 void ServerMetrics(string line){
  var m=Regex.Match(line,@"Mean tick time:\s*([\d.,]+)\s*ms");
  if(m.Success)mspt=m.Groups[1].Value;
  m=Regex.Match(line,@"\]: (\w{1,16})\[/((?:26|127)(?:\.\d{1,3}){3}):\d+\] logged in with entity id ");
  System.Net.IPAddress ip;
  if(m.Success&&System.Net.IPAddress.TryParse(m.Groups[2].Value,out ip)&&ip.ToString()==m.Groups[2].Value)endpoints[m.Groups[1].Value]=ip.ToString();
  m=Regex.Match(line,@"\]: (\w{1,16}) left the game$");
  if(m.Success)endpoints.Remove(m.Groups[1].Value);
 }
 void RunJob(){
  if(job==null||stopping||!readyToJoin||DateTime.UtcNow<nextJob)return;
  nextJob=DateTime.UtcNow+interval;
  try{SendLine(job);}catch(Exception e){job=null;status.Text=e.Message;}
 }
 static async Task<string> Probe(string name,string address){
  try{using(var ping=new System.Net.NetworkInformation.Ping()){
   var r=await ping.SendPingAsync(address,1500);
   if(r.Status==System.Net.NetworkInformation.IPStatus.Success)return name+"   "+r.RoundtripTime+" мс";
  }}catch(Exception){}
  return name+"   нет ответа";
 }
 void ServerTools(){
  string root=HostRoot;int instance=generation;
  using(var f=new Form{Text="Camp   /   Инструменты сервера",ClientSize=new Size(650,460),Font=Font,BackColor=ink})
  using(var timer=new Timer{Interval=1000}){
   var info=Txt(f,"",22,12,606,66,11,bright,true);
   var output=Put(f,new TextBox{ReadOnly=true,Multiline=true,BackColor=rail,ForeColor=bright,ScrollBars=ScrollBars.Vertical,Text="ICMP для игроков Radmin и этого ПК с момента запуска. Это задержка сети, без обработки игры."},22,84,606,88);
   var measure=Tap(f,"Измерить пинг",22,182,285,42,async ()=>{
    var tests=endpoints.ToArray().Select(p=>Probe(p.Key,p.Value)).ToArray();
    output.Text=tests.Length==0?"Пока нет доступных адресов.":string.Join("\r\n",await Task.WhenAll(tests));
   });
   var refresh=Tap(f,"Запросить TPS Forge",320,182,308,42,()=>SendLine("forge tps"));
   Txt(f,"Повторять до остановки сервера каждые … минут",22,235,606,36,10,bright);
   var minutes=Put(f,new NumericUpDown{Minimum=1,Maximum=1440,Value=10},22,278,92,32);
   var actions=Put(f,new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList},130,278,300,32);
   actions.Items.AddRange(new[]{"Выключить","Сохранить мир","Установить день","Установить ночь","Очистить погоду","Включить дождь"});actions.SelectedIndex=0;
   var apply=Tap(f,"Применить",445,269,183,43,()=>{
    job=new[]{null,"save-all flush","time set day","time set night","weather clear","weather rain"}[actions.SelectedIndex];
    interval=TimeSpan.FromMinutes((double)minutes.Value);nextJob=DateTime.UtcNow+interval;
   },true);
   Txt(f,"Экспорт включает моды и настройки без миров. Перед передачей проверь конфиги на личные данные.",22,320,605,63,10,muted);
   Tap(f,"Экспорт сервера в ZIP",22,394,606,44,async ()=>{
    using(var d=new SaveFileDialog{Filter="ZIP|*.zip",FileName="Camp-server.zip"}){
     if(d.ShowDialog(f)!=DialogResult.OK)return;
     try{f.Enabled=false;string path=d.FileName;await Task.Run(()=>ExportFolder(root,path,false));output.Text="Готово  "+path;}
     catch(Exception e){output.Text=e.Message;}finally{f.Enabled=true;}
    }
   }).Enabled=Directory.Exists(root+"/mods");
   Action update=()=>{
    bool live=managed!=null&&managedRoot==root&&instance==generation&&!stopping;
    measure.Enabled=apply.Enabled=refresh.Enabled=live&&readyToJoin;
    info.Text=!live?"Запусти выбранный сервер через Camp.":(readyToJoin?"Запуск занял ":"Запуск… ")+(int)startup.Elapsed.TotalSeconds+" с     TPS "+tps+"     MSPT "+mspt+"\r\n"+(job==null?"Задания выключены":job+"  •  "+interval.TotalMinutes+" мин  •  "+nextJob.ToLocalTime().ToString("HH:mm:ss"));
   };
   update();timer.Tick+=delegate{update();};timer.Start();Popup(f);
  }
 }
}
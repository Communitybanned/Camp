using System;
using System.IO;
using System.Drawing;
using System.Windows.Forms;
using System.Text.RegularExpressions;
using System.Linq;
using System.Threading.Tasks;
partial class Camp {
 static int PhysicalGB(){
  try{return (int)Math.Round(new Microsoft.VisualBasic.Devices.ComputerInfo().TotalPhysicalMemory/1073741824.0);}catch{return 0;}
 }
 static int SuggestedRam(string dir){
  int total=PhysicalGB(),n=Directory.GetFiles(dir+"/mods","*.jar").Length;
  int target=n>=300?10:n>=100?8:n>=30?6:4;
  return total==0?4:Math.Max(2,Math.Min(total/2,target));
 }
 async Task<bool> Preflight(string folder,bool host){
  var warnings=await Task.Run(()=>{
   var mods=InspectAll(folder,Platform.Read(folder),true);
   var problems=mods.Where(x=>x.Issue!=null||host&&x.ClientOnly).Select(x=>x.FileName+" — "+(x.Issue??"только клиент"));
   return string.Join("\r\n",problems.Concat(mods.Where(x=>x.Id!=null).GroupBy(x=>x.Id).Where(g=>g.Count()>1).Select(g=>"Повторяется мод "+g.Key)).Take(8));
  });
  return warnings==""||CampMessage.Show(this,warnings+"\r\n\r\nПроверь сборку в «Моды → Проверить моды». Всё равно продолжить запуск?","Проверка перед запуском",MessageBoxButtons.YesNo)==DialogResult.Yes;
 }
 void ControlCenter(){
  var proc=managed;
  if(proc==null||!readyToJoin||stopping){status.Text="Для управления дождись запуска сервера.";return;}
  using(var f=new Form{Text="Управление сервером",Font=Font,ClientSize=new Size(734,643),BackColor=ink})
  using(var tick=new Timer{Interval=750}){
   Txt(f,HostPack+"   /   "+WorldName(managedRoot),23,9,680,43,16,bright,true);
   var stats=Txt(f,"",24,55,681,38,11,ember,true);
   var log=Put(f,new TextBox{ReadOnly=true,Multiline=true,BackColor=rail,ForeColor=bright,ScrollBars=ScrollBars.Vertical,BorderStyle=BorderStyle.None,Font=new Font("Consolas",9)},252,99,457,129);
   var nick=Put(f,new TextBox{MaxLength=16,AccessibleName="Ник",BackColor=tile,ForeColor=bright},24,265,215,32);
   PlayerList(f,nick);
   Txt(f,"Выбери игрока или введи ник",24,231,300,30,10,muted);
   Action<string> send=cmd=>{if(managed==proc&&!stopping&&readyToJoin)SendLine(cmd);};
   Action<string> playerCmd=cmd=>{
    if(!Regex.IsMatch(nick.Text,@"\A[A-Za-z0-9_]{1,16}\z")){nick.Focus();return;}
    if(cmd!="whitelist add"&&CampMessage.Show(f,"Выполнить "+cmd+" для "+nick.Text+"?","Управление игроком",MessageBoxButtons.YesNo)!=DialogResult.Yes)return;
    send(cmd+" "+nick.Text);
   };
   Tap(f,"Допустить",252,257,148,42,()=>playerCmd("whitelist add"),true);
   Tap(f,"Дать OP",408,257,143,42,()=>playerCmd("op"));
   Tap(f,"Снять OP",559,257,150,42,()=>playerCmd("deop"));
   string[] labels={"Игроки","Кик","Бан","Разбан","День","Ночь","Ясно","Дождь"};
   string[] cmds={"list","kick","ban","pardon","time set day","time set night","weather clear","weather rain"};
   for(int i=0;i<8;i++){int j=i;Tap(f,labels[i],24+174*(i%4),313+48*(i/4),163,40,()=>{if(j>=1&&j<=3)playerCmd(cmds[j]);else send(cmds[j]);});}
   Txt(f,"Сложность",24,419,125,40,10,muted,true);
   string[] levels={"peaceful","easy","normal","hard"};
   var choice=Put(f,new CampSelect{DropDownStyle=ComboBoxStyle.DropDownList,FlatStyle=FlatStyle.Flat,BackColor=tile,ForeColor=bright},150,422,295,36);
   choice.Items.AddRange(new[]{"Мирная","Лёгкая","Обычная","Сложная"});
   Tap(f,"Применить",459,415,250,45,()=>{if(choice.SelectedIndex>=0)send("difficulty "+levels[choice.SelectedIndex]);},true);
   Txt(f,"Белый список",24,469,350,22,10,muted,true);
   string[] wl={"Исключить","Белый список","Включить","Отключить","Перечитать"};
   string[] actions={"remove","list","on","off","reload"};
   for(int i=0;i<5;i++){int j=i;Tap(f,wl[i],24+138*i,491,134,42,()=>{
    if(j==0){playerCmd("whitelist remove");return;}
    if(j==3&&CampMessage.Show(f,"Отключить белый список? Подключаться смогут все, у кого есть доступ к серверу.","Белый список",MessageBoxButtons.YesNo)!=DialogResult.Yes)return;
    send("whitelist "+actions[j]);
   });}
   var platform=File.Exists(Path.Combine(managedRoot,requirements))?Platform.Read(managedRoot):new Platform("1.20.1","Forge","47.4.10");
   LoadChart(f);int polls=0;
   var last=proc.TotalProcessorTime;var clock=System.Diagnostics.Stopwatch.StartNew();
   tick.Tick+=delegate{
    if(managed!=proc||stopping||proc.HasExited){f.Close();return;}
    proc.Refresh();var cpu=proc.TotalProcessorTime;
    stats.Text=string.Format("Java    {0:F1} ГБ     •     Процессор    {1:F1} %     •     {2}:25565",proc.WorkingSet64/1073741824.0,(cpu-last).TotalMilliseconds*100/Math.Max(1,clock.ElapsedMilliseconds)/Environment.ProcessorCount,bind);
    stats.Text+="   •   TPS "+tps+"   •   Онлайн "+roster.Length;
    if(++polls%16==0){send("list");if(!platform.Fabric)send(platform.Neo?"neoforge tps":"forge tps");}
    last=cpu;clock.Restart();
    var lines=console.Text;var tail=lines.Substring(Math.Max(0,lines.Length-3000));
    if(log.Text!=tail){log.Text=tail;log.SelectionStart=log.TextLength;log.ScrollToCaret();}
   };
   send("list");if(!platform.Fabric)send(platform.Neo?"neoforge tps":"forge tps");tick.Start();Popup(f);
  }
 }
 int tabWidth=76;
 void AnimateTabs(){
  var anim=new Timer{Interval=18};
  anim.Tick+=delegate{tabWidth=Math.Min(76,tabWidth+8);navigation[current].Invalidate();if(tabWidth>=76)anim.Stop();};
  foreach(var tab in navigation)tab.Click+=delegate{if(motion){tabWidth=12;anim.Start();}else tabWidth=76;};
  var idle=new Timer{Interval=80};double phase=0;
  idle.Tick+=delegate{if(!motion||current!=0||WindowState==FormWindowState.Minimized||!Visible||player.Capture)return;phase+=0.1;int y=53+(int)Math.Round(3*Math.Sin(phase));if(player.Top!=Px(y))player.Top=Px(y);};
  idle.Start();
  FormClosed+=delegate{idle.Dispose();anim.Dispose();};
 }
}
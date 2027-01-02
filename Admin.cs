using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Windows.Forms;
using System.Text.RegularExpressions;
using System.Collections.Generic;
partial class Camp {
 Button configButton;
 int generation;
 string[] roster=new string[0];
 string tps="—";
 Dictionary<string,Queue<DateTime>> retries=new Dictionary<string,Queue<DateTime>>(StringComparer.OrdinalIgnoreCase);
 static bool AutoRestart(string root){return File.Exists(root+"/.camp-restart");}
 bool ShouldRetry(string root,int code,bool manual){
  if(manual||code==0||!AutoRestart(root))return false;
  Queue<DateTime> q;
  if(!retries.TryGetValue(root,out q))retries[root]=q=new Queue<DateTime>();
  var now=DateTime.UtcNow;
  while(q.Count>0&&now-q.Peek()>TimeSpan.FromMinutes(10))q.Dequeue();
  if(q.Count>=2)return false;
  q.Enqueue(now);return true;
 }
 static int ServerRam(string root){
  int n;string file=root+"/.camp-ram";
  if(File.Exists(file)&&int.TryParse(File.ReadAllText(file),out n)&&n>=2&&n<=64)return n;
  string path=root+"/libraries/net/minecraftforge/forge/1.20.1-";
  return File.Exists(path+"47.4.29/win_args.txt")?8:Directory.Exists(path+"47.4.10")?6:4;
 }
 static void SaveOptions(string root,string[] options,int ram,bool restart){
  using(WorldGuard(root)){
   string file=root+"/server.properties",tmp=file+"."+Guid.NewGuid().ToString("N");
   var lines=File.ReadAllLines(file,propEncoding).Where(s=>!Regex.IsMatch(s,@"^\s*(pvp|max-players|view-distance|simulation-distance)\s*[:=]"));
   try{
    File.WriteAllLines(tmp,lines.Concat(options).ToArray(),propEncoding);
    File.Replace(tmp,file,null);
   }finally{if(File.Exists(tmp))File.Delete(tmp);}
   File.WriteAllText(root+"/.camp-ram",ram.ToString());
   if(restart)File.WriteAllText(root+"/.camp-restart","1");else File.Delete(root+"/.camp-restart");
  }
 }
 void ServerOptions(){
  string root=HostRoot;
  var lines=File.ReadAllLines(root+"/server.properties",propEncoding);
  Func<string,string> get=k=>lines.Select(l=>Regex.Match(l,@"^\s*"+k+@"\s*[:=]\s*(.*?)\s*$")).Where(m=>m.Success).Select(m=>m.Groups[1].Value).LastOrDefault();
  using(var f=new Form{Text="Настройки сервера",Font=Font,ClientSize=new Size(525,530),BackColor=ink}){
   Literal(Txt(f,HostPack,24,10,470,40,15,bright,true),HostPack);
   var keys=new[]{"max-players","view-distance","simulation-distance","ram"};
   var labels=new[]{"Максимум игроков","Дальность обзора в чанках","Дальность симуляции в чанках","Память Java, ГБ (на ПК "+PhysicalGB()+")"};
   int[] low={1,3,3,2},high={10000,32,32,64},defaults={20,10,10,ServerRam(root)};
   var nums=new NumericUpDown[4];
   for(int i=0;i<4;i++){
    int v;if(i==3||!int.TryParse(get(keys[i]),out v))v=defaults[i];
    Txt(f,labels[i],24,55+44*i,350,34,11,bright);
    nums[i]=Put(f,new NumericUpDown{Minimum=low[i],Maximum=high[i],Value=Math.Max(low[i],Math.Min(high[i],v)),BackColor=tile,ForeColor=bright},380,60+44*i,116,32);
   }
   var pvp=Put(f,new CheckBox{Text="Разрешить PvP",Checked=!string.Equals(get("pvp"),"false",StringComparison.OrdinalIgnoreCase),ForeColor=bright},24,232,460,35);
   var auto=Put(f,new CheckBox{Text="Перезапускать после сбоя",Checked=AutoRestart(root),ForeColor=bright},24,272,460,35);
   Txt(f,"До двух попыток за 10 минут с паузой 10 секунд.\r\nИзменения вступят в силу при следующем запуске.",24,310,480,60,10,muted);
   Txt(f,"Копии после остановки",24,383,250,39,11,bright);
   var interval=Put(f,new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList},267,389,230,33);
   interval.Items.AddRange(new[]{"Каждый раз","Раз в 6 часов","Раз в 12 часов","Раз в сутки"});
   int[] hours={0,6,12,24};interval.SelectedIndex=Array.IndexOf(hours,BackupHours(root));
   Txt(f,"Действует при включённой «Копии после остановки».",24,423,480,28,9,muted);
   Tap(f,"Сохранить",24,464,473,44,()=>{
    if(PhysicalGB()>0&&nums[3].Value>=PhysicalGB()){CampMessage.Show(f,"Оставь память для Windows и игры.","Camp");return;}
    SaveOptions(root,keys.Take(3).Select((k,i)=>k+"="+nums[i].Value).Concat(new[]{"pvp="+(pvp.Checked?"true":"false")}).ToArray(),(int)nums[3].Value,auto.Checked);File.WriteAllText(root+"/.camp-interval",hours[interval.SelectedIndex].ToString());
    f.Close();
   },true);
   Popup(f);
  }
 }
 void ObserveServerLine(string line){
  if(!line.Contains("Server thread/INFO")||line.Contains("]: <"))return;
  var m=Regex.Match(line,@"\]: There are \d+ of a max of \d+ players online:\s*(.*)$");
  if(m.Success)roster=m.Groups[1].Value.Split(',').Select(s=>s.Trim()).Where(s=>Regex.IsMatch(s,@"\A[A-Za-z0-9_]{1,16}\z")).ToArray();
  ServerMetrics(line);var rate=Regex.Match(line,@"Overall.*?Mean TPS:\s*([\d.,]+)");
  if(rate.Success)tps=rate.Groups[1].Value;
 }
 void PlayerList(Form f,TextBox nick){
  var box=Put(f,new ListBox{DrawMode=DrawMode.OwnerDrawFixed,ItemHeight=31,IntegralHeight=false,BackColor=tile,ForeColor=bright,BorderStyle=BorderStyle.None},24,99,215,129);
  box.DrawItem+=(s,e)=>{
   if(e.Index<0)return;
   e.DrawBackground();string name=(string)box.Items[e.Index];int y=e.Bounds.Y+4;
   using(var b=new SolidBrush(Color.FromArgb(110+(name.GetHashCode()&127),129,75+(name.Length*10))))e.Graphics.FillRectangle(b,6,y,22,22);
   e.Graphics.FillRectangle(Brushes.Black,10,y+8,4,4);e.Graphics.FillRectangle(Brushes.Black,20,y+8,4,4);
   e.Graphics.FillRectangle(Brushes.Black,14,y+16,6,2);
   TextRenderer.DrawText(e.Graphics,name,box.Font,new Point(35,y+1),bright);
  };
  box.SelectedIndexChanged+=delegate{if(box.SelectedItem!=null)nick.Text=box.SelectedItem.ToString();};
  Action update=()=>{if(!box.Items.Cast<string>().SequenceEqual(roster)){box.Items.Clear();box.Items.AddRange(roster);}};
  update();
  var refresh=new Timer{Interval=750};refresh.Tick+=delegate{update();};f.Disposed+=delegate{refresh.Dispose();};refresh.Start();
 }
}
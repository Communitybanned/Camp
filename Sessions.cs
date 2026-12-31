using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Windows.Forms;
using System.Text;
using System.IO.Compression;
using System.Text.RegularExpressions;
partial class Camp {
 static string WorldVersion(string path){
  CheckPlain(path);
  using(var stream=new GZipStream(File.OpenRead(path),CompressionMode.Decompress))
  using(var buffer=new MemoryStream()){
   byte[] block=new byte[8192];int count;
   while(buffer.Length<8388608&&(count=stream.Read(block,0,block.Length))>0)buffer.Write(block,0,count);
   var m=Regex.Match(Encoding.GetEncoding(28591).GetString(buffer.ToArray()),@"\x0a\x00\x07Version[\s\S]{0,192}?\x08\x00\x04Name\x00[\x03-\x40](1\.\d+(?:\.\d+)?)");
   return m.Groups[1].Value;
  }
 }
 static long OverlapSeconds(DateTime start,DateTime end,DateTime from){
  return Math.Max(0,(long)(end-(start>from?start:from)).TotalSeconds);
 }
 static string DurationLabel(long seconds){return seconds/3600+" ч "+seconds/60%60+" мин";}
 static string SummaryText(string[] names){
  var text=new StringBuilder();DateTime today=DateTime.Today,month=new DateTime(today.Year,today.Month,1);
  long day=0,total=0;int runs=0,errors=0;
  foreach(string n in names.OrderByDescending(PlaySeconds)){
   string path=PlayFile(n)+".log";long seconds=PlaySeconds(n);
   text.AppendLine(n+"     •     "+DurationLabel(seconds)+(seconds>=360000?"     ★ 100 часов":seconds>=36000?"     ★ 10 часов":""));
   if(!File.Exists(path))continue;
   var worlds=new System.Collections.Generic.Dictionary<string,long>();
   foreach(var row in File.ReadLines(path)){
    var a=row.Split('\t');long ticks,len;
    if(a.Length<4||!long.TryParse(a[0],out ticks)||!long.TryParse(a[1],out len)||len<0||ticks<0||ticks>DateTime.MaxValue.Ticks||len>(DateTime.MaxValue.Ticks-ticks)/TimeSpan.TicksPerSecond)continue;
    var start=new DateTime(ticks);var end=start.AddTicks(len*TimeSpan.TicksPerSecond);
    day+=OverlapSeconds(start,end,today);total+=OverlapSeconds(start,end,month);runs++;if(a[2]=="error")errors++;
    if(a[3]!=""){long prev;worlds.TryGetValue(a[3],out prev);worlds[a[3]]=prev+len;}
   }
   foreach(var w in worlds.OrderByDescending(x=>x.Value))text.AppendLine("      ↳ "+w.Key+"     "+DurationLabel(w.Value));
  }
  return "Сегодня   "+DurationLabel(day)+"     /     В этом месяце   "+DurationLabel(total)+"\r\nСеансов   "+runs+"     /     Ненулевой код выхода   "+errors+"\r\n\r\nПо сборкам за всё время и быстрым запускам миров\r\n\r\n"+text;
 }
 void SessionStats(){
  using(var f=new Form{Text="Camp   /   Статистика",ClientSize=new Size(650,445),Font=Font,BackColor=ink}){
   Put(f,new TextBox{ReadOnly=true,Multiline=true,BackColor=rail,ForeColor=bright,ScrollBars=ScrollBars.Vertical,Text=SummaryText(packs.Items.Cast<string>().ToArray())},20,20,610,340);
   Txt(f,"Сеансы с версии 1.12.0 до закрытия Camp или игры. Время включает загрузку и меню. Мир учитывается при быстром запуске.",20,369,607,65,10,muted);
   Popup(f);
  }
 }
}
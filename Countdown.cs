using System;
using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;

partial class Camp {
 sealed class DownloadClock {
  readonly Stopwatch elapsed=new Stopwatch();
  long total,bytes,previous;
  double sampled,lastData,rate;
  public void Start(long size){
   lock(this){
    total=size;bytes=previous=0;sampled=lastData=rate=0;
    elapsed.Restart();
   }
  }
  public void Add(long count){
   lock(this){
    bytes+=count;
    if(count>0)lastData=elapsed.Elapsed.TotalSeconds;
   }
  }
  public void Stop(){lock(this)elapsed.Stop();}
  public string Read(){
   lock(this)return elapsed.IsRunning?Sample(elapsed.Elapsed.TotalSeconds):"";
  }
  static string Duration(double value){
   long seconds=(long)Math.Ceiling(value);
   if(seconds<60)return seconds+" с";
   if(seconds<3600)return seconds/60+" мин "+seconds%60+" с";
   return seconds/3600+" ч "+seconds/60%60+" мин";
  }
  // Sample on the UI timer so that slow or stalled reads also affect the estimate.
  public string Sample(double now){
   if(total>0&&bytes>=total)return "";
   double dt=now-sampled;
   if(dt>=1){
    double instant=Math.Max(0,bytes-previous)/dt;
    rate=rate<=0?instant:rate+(instant-rate)*(1-Math.Exp(-dt/6));
    previous=bytes;sampled=now;
   }
   string eta;
   if(now-lastData>=6)eta="Ожидание данных…";
   else if(total<=0)eta="Размер неизвестен";
   else if(now<2||rate<=0)eta="Оцениваю время…";
   else eta="Осталось ≈ "+Duration((total-bytes)/rate);
   double speed=now-lastData>=6?0:rate;
   return (total>0?Math.Min(99,bytes*100/total)+"%    ":"")+
    (bytes/1048576d).ToString("F1")+(total>0?" / "+(total/1048576d).ToString("F1"):"")+" МБ     •     "+
    (speed<104857.6?(speed/1024d).ToString("F0")+" КБ/с":(speed/1048576d).ToString("F1")+" МБ/с")+"|"+eta;
  }
 }
 readonly DownloadClock download=new DownloadClock();
 readonly Panel timing=new Panel();
 readonly Timer countdown=new Timer{Interval=400};
 string progressLine="";
 void SetupCountdown(){
  Put(this,timing,236,594,775,45);
  timing.BackColor=ink;timing.Visible=false;timing.BringToFront();
  timing.Paint+=(s,e)=>{
   var text=progressLine.Split('|');if(text.Length!=2)return;
   TextRenderer.DrawText(e.Graphics,text[0],Font,new Rectangle(0,0,500,timing.Height),Color.White,TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine);
   TextRenderer.DrawText(e.Graphics,text[1],Font,new Rectangle(495,0,277,timing.Height),Color.FromArgb(110,226,183),TextFormatFlags.Right|TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine);
  };
  countdown.Tick+=delegate{
   var line=download.Read();
   if(line==progressLine)return;
   progressLine=line;
   timing.Parent=current==4?(Control)screens[4]:this;
   timing.SetBounds(current==4?0:236,current==4?264:594,775,current==4?33:45);
   status.Visible=line.Length==0;
   timing.Visible=line.Length>0;timing.BringToFront();timing.Invalidate();
  };
  FormClosed+=delegate{countdown.Dispose();};
 }
 void FinishCountdown(){
  download.Stop();countdown.Stop();timing.Visible=false;status.Visible=true;progressLine="";
 }
}

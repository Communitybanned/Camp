using System;
using System.IO;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using System.Collections.Generic;
using Media=System.Windows.Media;
using Imaging=System.Windows.Media.Imaging;
partial class Camp {
 bool clicks,mirror,armor;
 int opacityValue=100;
 string wallpaper="";
 Color? customAccent;
 const string studio=".camp/studio.txt";
 void ReadStudio(){
  try{
   string[] data=File.ReadAllLines(studio);
   if(data.Length!=6)return;
   clicks=data[0]=="yes";mirror=data[1]=="yes";armor=data[2]=="yes";
   int n;if(int.TryParse(data[3],out n)&&n>=80&&n<=100)opacityValue=n;
   if(data[4]!=""&&Path.IsPathRooted(data[4])&&!data[4].StartsWith(@"\\")&&new[]{".mp4",".wmv",".jpg",".jpeg",".png",".bmp"}.Contains(Path.GetExtension(data[4]).ToLowerInvariant()))wallpaper=data[4];
   if(int.TryParse(data[5],out n))customAccent=Color.FromArgb(n);
  }catch(IOException){}catch(UnauthorizedAccessException){}
 }
 void ApplyStudio(){
  Opacity=opacityValue/100d;
  player.Armor=armor;player.Invalidate();
  foreach(Control c in scenery.Controls){
   if(c==player||c==nickPlate)continue;
   if(c is Panel||c is Button||c==lobbyShareName){
    if(c.AccessibleDescription==null)c.AccessibleDescription=((int)Math.Round(c.Left/zoom)).ToString();
    int original;
    if(int.TryParse(c.AccessibleDescription,out original))c.Left=mirror?scenery.Width-c.Width-Px(original):Px(original);
   }
  }
 }
 Media.MediaPlayer movie;
 Timer clockVideo;
 void StopBackground(){
  if(clockVideo!=null){clockVideo.Stop();clockVideo.Dispose();clockVideo=null;}
  if(movie!=null){movie.Close();movie=null;}
 }
 void StartBackground(){
  StopBackground();
  if(wallpaper==""||!File.Exists(wallpaper))return;
  try{
   if(!new[]{".mp4",".wmv"}.Contains(Path.GetExtension(wallpaper).ToLowerInvariant())){
    using(var img=Image.FromFile(wallpaper)){
     var still=CropScene(img,new Rectangle(Point.Empty,img.Size),CW,440);
     Shade(still,Color.FromArgb(110,8,12,25),Color.FromArgb(70,8,12,25),90);
     var old=scenery.BackgroundImage;scenery.BackgroundImage=still;old.Dispose();
    }
    return;
   }
   if(!motion)return;
   var media=movie=new Media.MediaPlayer{IsMuted=true,Volume=0};
   media.MediaEnded+=delegate{if(movie==media){media.Position=TimeSpan.Zero;media.Play();}};
   media.MediaFailed+=delegate{if(movie==media){StopBackground();status.Text="Не удалось воспроизвести фон. Проверь кодек Windows.";}};
   media.Open(new Uri(Path.GetFullPath(wallpaper)));media.Play();
   var timer=clockVideo=new Timer{Interval=66};bool running=true;
   timer.Tick+=delegate{
    bool play=Visible&&Enabled&&current==0&&WindowState!=FormWindowState.Minimized&&motion;
    if(play!=running){if(play)media.Play();else media.Pause();running=play;}
    if(!play||media.NaturalVideoWidth<1||media.NaturalVideoHeight<1)return;
    try{
     const int w=810,h=330;
     double scale=Math.Max(w/(double)media.NaturalVideoWidth,h/(double)media.NaturalVideoHeight);
     double a=scale*media.NaturalVideoWidth,b=scale*media.NaturalVideoHeight;
     var canvas=new Media.DrawingVisual();
     using(var g=canvas.RenderOpen()){g.DrawVideo(media,new System.Windows.Rect((w-a)/2,(h-b)/2,a,b));g.DrawRectangle(new Media.SolidColorBrush(Media.Color.FromArgb(95,9,12,30)),null,new System.Windows.Rect(0,0,w,h));}
     var frame=new Imaging.RenderTargetBitmap(w,h,96,96,Media.PixelFormats.Pbgra32);
     frame.Render(canvas);
     var bmp=new Bitmap(w,h,System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
     var bits=bmp.LockBits(new Rectangle(0,0,w,h),System.Drawing.Imaging.ImageLockMode.WriteOnly,bmp.PixelFormat);
     try{frame.CopyPixels(System.Windows.Int32Rect.Empty,bits.Scan0,bits.Stride*h,bits.Stride);}finally{bmp.UnlockBits(bits);}
     var old=scenery.BackgroundImage;scenery.BackgroundImageLayout=ImageLayout.Stretch;scenery.BackgroundImage=bmp;old.Dispose();
    }catch{StopBackground();status.Text="Видео недоступно. Выбери статичный фон.";}
   };
   timer.Start();
  }catch(Exception e){StopBackground();status.Text=e.GetBaseException().Message;}
 }
 void CacheTools(){
  CheckIdle();string dir=".camp/repair";
  if(!Directory.Exists(dir)){status.Text="Кэш установщиков пуст.";return;}
  CheckPlain(dir);
  var files=new DirectoryInfo(dir).GetFiles().Where(x=>new[]{"java17.zip","java21.zip","client.jar","1.20.1.json"}.Contains(x.Name)&&!x.Attributes.HasFlag(FileAttributes.ReparsePoint)).ToArray();
  if(files.Length==0){CampMessage.Show(this,"Кэш установщиков пуст.","Camp");return;}
  if(CampMessage.Show(this,"Удалить кэш установщиков ("+Pretty(files.Sum(x=>x.Length))+")? При необходимости Camp скачает файлы заново.","Очистка",MessageBoxButtons.YesNo)==DialogResult.Yes)
   foreach(var file in files)file.Delete();
 }
}
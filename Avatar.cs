using System;
using System.Drawing;
using System.Windows.Forms;
using System.Collections.Generic;
using System.Linq;

class Avatar:Panel {
 public Bitmap Skin;
 public bool Slim,Armor;
 public int Angle=22;
 double c,s;
 readonly List<Tuple<double,Action>> faces=new List<Tuple<double,Action>>();
 public float Zoom=11;
 public Avatar(){SetStyle(ControlStyles.SupportsTransparentBackColor,true);DoubleBuffered=true;BackColor=Color.FromArgb(27,41,54);}
 PointF Project(double x,double y,double z){
  return new PointF((float)(Width*.5+Zoom*(x*c+z*s)),(float)(Height*.5+Zoom*((y-16)*.986+(z*c-x*s)*.165)));
 }
 void Face(Graphics g,int u,int v,int w,int h,double x,double y,double z,double dx,double dz,double back,int light){
  double mx=x+w*dx/2,mz=z+w*dz/2+h*back/2;
  faces.Add(Tuple.Create<double,Action>(mz*c-mx*s-(y+(back==0?h*.5:0))*.167,delegate{
   for(int j=0;j<h;j++)for(int i=0;i<w;i++){
    var color=Skin.GetPixel(u+i,v+j);
    if(Armor&&((v>=8&&v<16&&u>=32&&(j<2||j==2&&(i<1||i>=w-1)))||(v>=36&&v<=40&&(u<36||j<4)&&(u>=16||j>=7))||(v>=52&&v<64&&u<16&&j>=7)||(v>=52&&u>=48&&j<4))){
     color=j==0||j==7?Color.Goldenrod:(i+j)%3==0?Color.SlateGray:Color.LightSteelBlue;
    }
    if(color.A==0)continue;
    double a=x+i*dx,b=y+(back==0?j:0),d=z+i*dz+j*back,dy=back==0?1:0;
    using(var brush=new SolidBrush(Color.FromArgb(color.A,color.R*light/100,color.G*light/100,color.B*light/100))){
     g.FillPolygon(brush,new[]{Project(a,b,d),Project(a+dx,b,d+dz),Project(a+dx,b+dy,d+dz+back),Project(a,b+dy,d+back)});
    }
   }
  }));
 }
 void Box(Graphics g,int u,int v,int ou,int ov,int x,int y,int w,int h,int d){
  for(int layer=0;layer<2;layer++){
   if(layer==1){u=ou;v=ov;}
   double pad=layer*(w==8&&h==8?.45:.2),z=d*.5+pad;
   if(c>=0)Face(g,u+d,v+d,w,h,x,y,z,1,0,0,100);
   else Face(g,u+d*2+w,v+d,w,h,x+w,y,-z,-1,0,0,92);
   if(s>0)Face(g,u,v+d,d,h,x-pad,y,-d*.5,0,1,0,78);
   else Face(g,u+d+w,v+d,d,h,x+w+pad,y,d*.5,0,-1,0,78);
   Face(g,u+d,v,w,d,x,y-pad,-d*.5,1,0,1,100);
  }
 }
 public static Bitmap CampGuest(){
  var img=new Bitmap(64,64);
  using(var g=Graphics.FromImage(img)){
   g.Clear(Color.Transparent);
   using(var baseColor=new SolidBrush(Color.FromArgb(49,43,77))){
    g.FillRectangle(baseColor,0,0,32,16);g.FillRectangle(baseColor,0,16,56,16);g.FillRectangle(baseColor,16,48,32,16);
   }
   g.FillRectangle(Brushes.MidnightBlue,8,8,8,8);
   g.FillRectangle(Brushes.Gold,9,11,2,2);g.FillRectangle(Brushes.Gold,13,11,2,2);
   g.FillRectangle(Brushes.Crimson,0,14,32,2);g.FillRectangle(Brushes.Crimson,16,20,24,2);
   g.FillRectangle(Brushes.Gold,23,23,2,2);
  }
  return img;
 }
 protected override void OnPaint(PaintEventArgs e){
  base.OnPaint(e);var g=e.Graphics;
  if(Skin==null){TextRenderer.DrawText(g,"Добавь скин в гардероб",Font,ClientRectangle,Color.White,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter);return;}
  c=Math.Cos(Angle*Math.PI/180);s=Math.Sin(Angle*Math.PI/180);faces.Clear();
  using(var shadow=new SolidBrush(Color.FromArgb(115,9,11,26)))g.FillEllipse(shadow,Width/2-8*Zoom,Height/2+14*Zoom,16*Zoom,3*Zoom);
  int arm=Slim?3:4;
  Box(g,0,0,32,0,-4,0,8,8,8);
  Box(g,16,16,16,32,-4,8,8,12,4);
  Box(g,40,16,40,32,-4-arm,8,arm,12,4);
  Box(g,32,48,48,48,4,8,arm,12,4);
  Box(g,0,16,0,32,-4,20,4,12,4);
  Box(g,16,48,0,48,0,20,4,12,4);
  foreach(var face in faces.OrderBy(f=>f.Item1))face.Item2();
 }
}

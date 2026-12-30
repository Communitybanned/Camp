using System;
using System.Drawing;
using System.Windows.Forms;
using System.Linq;
using System.Runtime.InteropServices;

partial class Camp {
 void FrameDialog(Form f,string caption=null){
  f.SuspendLayout();
  var size=f.ClientSize;
  f.AutoScaleMode=AutoScaleMode.None;f.FormBorderStyle=FormBorderStyle.None;
  f.StartPosition=FormStartPosition.CenterParent;f.ShowInTaskbar=false;
  f.BackColor=ink;f.ForeColor=bright;f.Icon=Icon;
  foreach(Control c in f.Controls)c.Top+=59;
  f.ClientSize=new Size(size.Width,size.Height+59);StepEdge(f,7);
  var top=Block(f,0,0,size.Width,58,rail,0);
  int variant=f.Text.Contains("Миры")?1:f.Text.Contains("Персонаж")?2:f.Text.Contains("Параметры")?0:3;
  var art=Landscape(variant,size.Width,58);
  Shade(art,Color.FromArgb(245,17,20,36),Color.FromArgb(98,17,20,36),0);
  SetArt(top,art);
  top.Paint+=(s,e)=>{using(var b=new SolidBrush(ember))e.Graphics.FillRectangle(b,19,21,5,17);};
  var title=Txt(top,caption??f.Text.Replace("Camp   /   ","").Replace("Camp — ",""),32,4,size.Width-95,49,13,Color.White,true);
  title.UseMnemonic=false;
  MouseEventHandler drag=(s,e)=>{if(e.Button==MouseButtons.Left){ReleaseCapture();SendMessage(f.Handle,161,2,0);}};
  top.MouseDown+=drag;title.MouseDown+=drag;
  var close=Tap(top,"×",size.Width-50,10,37,37,()=>f.DialogResult=DialogResult.Cancel);
  close.Font=new Font("Segoe UI",15);close.TabStop=false;close.AccessibleName="Закрыть";
  if(f.CancelButton==null)f.CancelButton=close;
  f.Paint+=(s,e)=>ControlPaint.DrawBorder(e.Graphics,f.ClientRectangle,frameLine,ButtonBorderStyle.Solid);
  DressFields(f);
  f.ResumeLayout();ScaleWindow(f);
 }
 DialogResult Popup(Form f){
  FrameDialog(f);
  return f.ShowDialog(this);
 }
 DialogResult Notice(Form owner,string message,string caption,MessageBoxButtons buttons){
  bool ask=buttons==MessageBoxButtons.YesNo;
  int height=Math.Max(88,Math.Min(315,TextRenderer.MeasureText(message,Font,new Size(456,2000),TextFormatFlags.WordBreak|TextFormatFlags.NoPrefix).Height+32));
  using(var f=new Form{Text=caption,Font=Font,ClientSize=new Size(520,height+92)}){
   var area=Block(f,22,14,476,height,ink,0);area.AutoScroll=true;
   var msg=Txt(area,message,1,1,452,height-4,10.5f,bright);
   msg.TextAlign=ContentAlignment.TopLeft;msg.UseMnemonic=false;msg.AutoEllipsis=false;
   msg.MaximumSize=new Size(451,0);msg.AutoSize=true;
   if(ask){
    var no=Tap(f,"Отмена",128,height+24,158,45,()=>f.DialogResult=DialogResult.No);
    f.CancelButton=no;f.ActiveControl=no;
   }
   var yes=Tap(f,ask?(caption=="Удаление сборки"?"В корзину":"Подтвердить"):"Понятно",299,height+24,197,45,()=>f.DialogResult=ask?DialogResult.Yes:DialogResult.OK,true);
   if(!ask)f.AcceptButton=yes;
   FrameDialog(f,caption=="Camp"?(ask?"Подтверждение":"Сообщение Camp"):caption);
   return f.ShowDialog(owner??this);
  }
 }
 static class CampMessage {
  public static DialogResult Show(string message,string caption="Camp",MessageBoxButtons buttons=MessageBoxButtons.OK){
   return Show(null,message,caption,buttons);
  }
  public static DialogResult Show(Form parent,string message,string caption,MessageBoxButtons buttons=MessageBoxButtons.OK,MessageBoxIcon icon=MessageBoxIcon.None,MessageBoxDefaultButton choice=MessageBoxDefaultButton.Button1){
   var app=parent as Camp??Application.OpenForms.OfType<Camp>().FirstOrDefault();
   if(app==null||app.artwork==null)return MessageBox.Show(message,caption,buttons,icon,choice);
   var active=Form.ActiveForm;
   return app.Notice(active!=null&&active.Enabled?active:parent,message,caption,buttons);
  }
 }
}

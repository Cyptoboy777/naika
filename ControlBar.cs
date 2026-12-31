using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

sealed class ControlBar:Form {
 readonly Action toggle;
 bool live;
 string caption="";
 public ControlBar(Action onClick){
  toggle=onClick;FormBorderStyle=FormBorderStyle.None;ShowInTaskbar=false;
  StartPosition=FormStartPosition.Manual;TopMost=true;BackColor=Color.Fuchsia;TransparencyKey=BackColor;
  ClientSize=new Size(438,89);
  var area=Screen.PrimaryScreen.WorkingArea;
  Location=new Point(area.Left+(area.Width-Width)/2,area.Top+8);
  DoubleBuffered=true;Cursor=Cursors.Hand;AccessibleName="Control computer. Toggle microphone";
  Text="NAIKA • Control computer";
  MouseClick+=(o,e)=>{if(e.Button==MouseButtons.Left&&e.Y<48&&e.X>=64&&e.X<=374)toggle();};
 }
 protected override bool ShowWithoutActivation {get{return true;}}
 protected override CreateParams CreateParams{get{var p=base.CreateParams;p.ExStyle|=0x08000000;return p;}}
 public void Display(bool listening,string message){
  if(IsDisposed)return;live=listening;caption=message??"";Invalidate();
 }
 static void Pill(Graphics g,int x,int y,int w,int h,Color c){
  using(var path=new GraphicsPath())using(var brush=new SolidBrush(c)){
   path.AddArc(x,y,h,h,90,180);path.AddArc(x+w-h,y,h,h,270,180);path.CloseFigure();g.FillPath(brush,path);
  }
 }
 protected override void OnPaint(PaintEventArgs e){
  base.OnPaint(e);var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;
  Pill(g,67,1,304,43,Color.FromArgb(52,54,59));
  Color accent=live?Color.FromArgb(102,246,196):Color.Gainsboro;
  using(var f=new Font("Segoe UI",11,FontStyle.Bold))using(var pen=new Pen(accent,1.8f)){
   TextRenderer.DrawText(g,"Control computer",f,new Rectangle(84,1,218,43),Color.WhiteSmoke,TextFormatFlags.VerticalCenter|TextFormatFlags.NoPrefix);
   if(live)using(var b=new SolidBrush(accent))g.FillEllipse(b,303,18,8,8);
   g.DrawArc(pen,341,11,8,8,180,180);g.DrawLine(pen,341,15,341,23);g.DrawLine(pen,349,15,349,23);
   g.DrawArc(pen,341,19,8,8,0,180);g.DrawArc(pen,337,14,16,16,0,180);g.DrawLine(pen,345,30,345,34);
  }
  if(caption.Length>0){
   using(var f=new Font("Segoe UI",10)){
    var w=Math.Min(434,Math.Max(130,TextRenderer.MeasureText(caption,f).Width+32));
    Pill(g,(438-w)/2,50,w,33,Color.FromArgb(50,53,58));
    TextRenderer.DrawText(g,caption,f,new Rectangle((438-w)/2+10,50,w-20,33),accent,TextFormatFlags.VerticalCenter|TextFormatFlags.HorizontalCenter|TextFormatFlags.EndEllipsis|TextFormatFlags.SingleLine|TextFormatFlags.NoPrefix);
   }
  }
 }
}
partial class App{
 ControlBar bar;
 void Caption(string value){if(bar!=null)bar.Display(Live,value);}
 void ControlClick(){
  if(!armed||gate.Stopped){Caption("ముందు Resume నొక్కండి");return;}
  if(!gate.Control&&!Live&&!agentActive){
   if(!Visible||WindowState==FormWindowState.Minimized){Show();WindowState=FormWindowState.Normal;}
   Activate();control.PerformClick();if(!gate.Control)return;
  }
  ToggleMic();
 }
}
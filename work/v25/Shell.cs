using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

[ComImport,Guid("56FDF344-FD6D-11D0-958A-006097C9A090")] class TaskbarClass{}
[ComImport,Guid("EA1AFB91-9E28-4B86-90E9-9E9F8A5EEFAF"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface ITaskbar3{
 void HrInit();void AddTab(IntPtr w);void DeleteTab(IntPtr w);void ActivateTab(IntPtr w);void SetActiveAlt(IntPtr w);
 void MarkFullscreenWindow(IntPtr w,int on);
 void SetProgressValue(IntPtr w,ulong n,ulong total);void SetProgressState(IntPtr w,uint state);
 void RegisterTab(IntPtr w,IntPtr owner);void UnregisterTab(IntPtr w);void SetTabOrder(IntPtr w,IntPtr before);void SetTabActive(IntPtr w,IntPtr owner,uint flags);
 void ThumbBarAddButtons(IntPtr w,uint n,IntPtr buttons);void ThumbBarUpdateButtons(IntPtr w,uint n,IntPtr buttons);void ThumbBarSetImageList(IntPtr w,IntPtr images);
 void SetOverlayIcon(IntPtr w,IntPtr icon,[MarshalAs(UnmanagedType.LPWStr)]string label);
}
static class Badges{
 [DllImport("user32.dll")]static extern bool DestroyIcon(IntPtr h);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)]public static extern int RegisterWindowMessage(string s);
 public static Bitmap Draw(int count){
  var img=new Bitmap(64,64);
  using(var g=Graphics.FromImage(img)){
   g.SmoothingMode=SmoothingMode.AntiAlias;g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
   g.FillEllipse(Brushes.White,0,0,63,63);
   using(var b=new SolidBrush(Color.FromArgb(233,45,65)))g.FillEllipse(b,3,3,57,57);
   using(var f=new Font("Segoe UI",count<10?44:count<100?33:24,FontStyle.Bold,GraphicsUnit.Pixel))
   using(var fmt=new StringFormat{FormatFlags=StringFormatFlags.NoWrap,Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center})
    g.DrawString(count>99?"99+":count.ToString(),f,Brushes.White,new RectangleF(-4,-2,72,64),fmt);
  }return img;
 }
 public static Icon Make(int count){
  using(var img=Draw(count)){
   IntPtr h=img.GetHicon();
   try{using(var icon=Icon.FromHandle(h))return (Icon)icon.Clone();}finally{DestroyIcon(h);}
  }
 }
}
class Surface:Panel{
 public int Radius=15;public Color Fill=Color.White;
 public Surface(){DoubleBuffered=true;}
 public static GraphicsPath Round(RectangleF r,float a){
  var path=new GraphicsPath();float d=Math.Max(1,Math.Min(Math.Min(r.Width,r.Height),a*2));
  path.AddArc(r.Left,r.Top,d,d,180,90);path.AddArc(r.Right-d,r.Top,d,d,270,90);
  path.AddArc(r.Right-d,r.Bottom-d,d,d,0,90);path.AddArc(r.Left,r.Bottom-d,d,d,90,90);path.CloseFigure();return path;
 }
 public static void PaintBox(Graphics g,Rectangle r,Color c,float a){
  g.SmoothingMode=SmoothingMode.AntiAlias;
  using(var p=Round(r,a))using(var b=new SolidBrush(c))g.FillPath(b,p);
 }
 protected override void OnPaint(PaintEventArgs e){e.Graphics.Clear(BackColor);PaintBox(e.Graphics,new Rectangle(0,0,Width-1,Height-1),Fill,Radius);}
}
class Soft:Button{
 public string Glyph="",Count="";public bool Active,LeftAlign,Warm;
 public Color Fill=Color.Transparent;
 bool hover,down;
 readonly Timer tween=new Timer{Interval=16};
 float light;
 void Fade(object sender,EventArgs e){
  float to=hover?1:0;light+=(to-light)*.36f;
  if(Math.Abs(to-light)<.04f){light=to;tween.Stop();}
  Invalidate();
 }
 protected override void Dispose(bool disposing){if(disposing)tween.Dispose();base.Dispose(disposing);}
 public Soft(){SetStyle(ControlStyles.ResizeRedraw|ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint,true);tween.Tick+=Fade;DoubleBuffered=true;FlatStyle=FlatStyle.Flat;FlatAppearance.BorderSize=0;Cursor=Cursors.Hand;}
 protected override void OnMouseEnter(EventArgs e){base.OnMouseEnter(e);hover=true;tween.Start();}
 protected override void OnMouseLeave(EventArgs e){base.OnMouseLeave(e);hover=down=false;tween.Start();}
 protected override void OnMouseDown(MouseEventArgs e){base.OnMouseDown(e);down=true;Invalidate();}
 protected override void OnMouseUp(MouseEventArgs e){base.OnMouseUp(e);down=false;Invalidate();}
 protected override void OnPaint(PaintEventArgs e){
  var g=e.Graphics;
  // ButtonBase may skip the background pass for flat owner-drawn buttons.
  // Reused WinForms paint buffers must be initialized even on transparent frames.
  g.Clear(Parent==null?SystemColors.Control:Parent.BackColor);
  float k=Font.Size/14f;
  Color bg=Active?Color.FromArgb(216,231,255):Fill;
  if(Warm&&Active)bg=Color.FromArgb(255,235,191);
  Color fg=Active?Color.FromArgb(22,91,209):Enabled?ForeColor:Color.FromArgb(154,164,177);
  if(Warm&&Active)fg=Color.FromArgb(136,72,0);
  var r=new Rectangle(0,0,Width-1,Height-1);
  if(down)r.Inflate(-1,-1);
  if(bg.A>0)Surface.PaintBox(g,r,bg,10*k);
  if(Enabled&&(light>0||down))Surface.PaintBox(g,r,Color.FromArgb(down?37:(int)(19*light),32,81,151),10*k);
  var fmt=TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix;
  int margin=(int)(12*k);
  if(Glyph!=""){
   using(var f=new Font("Segoe MDL2 Assets",16*k,GraphicsUnit.Pixel))TextRenderer.DrawText(g,Glyph,f,new Rectangle(Text==""?0:margin,0,Text==""?Width:(int)(21*k),Height),fg,fmt|TextFormatFlags.HorizontalCenter|TextFormatFlags.NoPadding);
   margin+=(int)(30*k);
  }
  if(Count!=""){
   int w=(int)((Count.Length>2?36:25)*k),h=(int)(21*k);
   var spot=new Rectangle(Width-w-10,(Height-h)/2,w,h);
   Surface.PaintBox(g,spot,Warm?Color.FromArgb(255,227,163):Color.FromArgb(232,51,74),h/2);
   using(var f=new Font("Segoe UI",12*k,FontStyle.Bold,GraphicsUnit.Pixel))TextRenderer.DrawText(g,Count,f,spot,Warm?Color.FromArgb(128,67,0):Color.White,fmt|TextFormatFlags.HorizontalCenter|TextFormatFlags.NoPadding);
  }
  if(LeftAlign){r.X+=margin;r.Width-=margin;}else fmt|=TextFormatFlags.HorizontalCenter;
  TextRenderer.DrawText(g,Text,Font,r,fg,fmt|TextFormatFlags.NoPadding);
  if(Focused&&ShowFocusCues)ControlPaint.DrawFocusRectangle(g,new Rectangle(4,4,Width-8,Height-8));
 }
}

using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Linq;
using System.IO;
using System.Reflection;
using System.Windows.Forms;
using System.Runtime.InteropServices;
using System.Collections.Generic;
class Compatibility{
 const BindingFlags Flags=BindingFlags.NonPublic|BindingFlags.Instance;
 static IEnumerable<Control> All(Control p){
  foreach(Control c in p.Controls){yield return c;foreach(Control d in All(c))yield return d;}
 }
 static void Paint(Soft b,Graphics g){
  var e=new PaintEventArgs(g,b.ClientRectangle);
  typeof(Soft).GetMethod("OnPaintBackground",Flags).Invoke(b,new object[]{e});
  typeof(Soft).GetMethod("OnPaint",Flags).Invoke(b,new object[]{e});
 }
 static byte[] Data(Bitmap bmp){
  var section=bmp.LockBits(new Rectangle(0,0,bmp.Width,bmp.Height),ImageLockMode.ReadOnly,PixelFormat.Format32bppArgb);
  try{byte[] result=new byte[section.Stride*section.Height];Marshal.Copy(section.Scan0,result,0,result.Length);return result;}
  finally{bmp.UnlockBits(section);}
 }
 static void Check(Soft b){
  using(var bmp=new Bitmap(b.Width,b.Height))using(var g=Graphics.FromImage(bmp)){
   g.Clear(b.Parent.BackColor);Paint(b,g);var first=Data(bmp);
   for(int i=0;i<8;i++){
    g.Clear(i%2==0?Color.Magenta:Color.Black);
    typeof(Soft).GetField("light",Flags).SetValue(b,0.67f);
    typeof(Soft).GetField("down",Flags).SetValue(b,true);
    Paint(b,g);
    typeof(Soft).GetField("down",Flags).SetValue(b,false);
    typeof(Soft).GetField("light",Flags).SetValue(b,0f);
    Paint(b,g);
    if(!first.SequenceEqual(Data(bmp)))throw new Exception("Frame residue "+b.Text);
   }
  }
 }
 [STAThread]static void Main(){
  Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
  foreach(float z in new[]{.86f,1f,1.25f,1.5f,1.75f,2f}){
   using(var h=new Home(true)){
    h.TopLevel=false;
    h.SuspendLayout();if(z!=1)h.ApplyScale(z);h.ResumeLayout();
    h.Visible=true;h.CreateControl();
    var db=(Library)typeof(Home).GetField("db",Flags).GetValue(h);
    var photo=db.Create("午后的湖畔","../photo.jpg",0,"","","摄影","2026-12-25 15:21:02");
    photo.name="山湖与帆船.jpg";photo.origin="A";photo.pin=1;db.Save(photo);
    var note=db.Create("周五带好相机，记得在教室试一下投影。","",0,"","","工作","2026-12-25 15:22:01");
    note.pin=1;db.Edit(note);
    var link=db.Create("旅行灵感 · https://example.org/album 整理素材","",0,"","","","2026-12-25 15:24:01");
    link.pin=link.star=1;db.Edit(link);
    db.Create("周末的拍摄清单","",0,"","","","2026-12-25 10:59:01");
    for(int n=0;n<24;n++)db.Create("备忘录 "+n,"",0,"","","","2026-12-24 10:00:00");
    var buttons=All(h).OfType<Soft>().ToArray();
    var nav=buttons.Where(b=>b.LeftAlign).ToArray();
    foreach(var a in nav)foreach(var b in nav)if(a!=b&&a.Bounds.IntersectsWith(b.Bounds))throw new Exception("intersect "+a.Text+"/"+b.Text);
    if(nav.Length!=14)throw new Exception("missing buttons: "+nav.Length);
    foreach(var a in nav)if(!a.Parent.ClientRectangle.Contains(a.Bounds))throw new Exception("outside "+a.Text);
    for(int i=0;i<24;i++)typeof(Home).GetMethod("Choose",Flags).Invoke(h,new object[]{i%3});
    typeof(Home).GetMethod("Choose",Flags).Invoke(h,new object[]{0});
    var list=(ListBox)typeof(Home).GetField("list",Flags).GetValue(h);
    list.SelectedIndex=1;
    if(list.Items.Count!=28)throw new Exception("missing rows");
    var checkboxes=All(h).OfType<CheckBox>().Where(b=>b.Text=="收藏"||b.Text=="置顶").ToList();
    if(checkboxes.Count!=2)throw new Exception("missing checkboxes");
    foreach(var box in checkboxes){
     var need=box.GetPreferredSize(Size.Empty);
     if(!box.Visible||box.Font.Size>Math.Ceiling(z*14)||need.Height>box.Height||need.Width>box.Width)
      throw new Exception("label overflow "+z+" "+box.Text+" bounds "+box.Size+" font "+box.Font.Size+" need "+need);
    }
    foreach(var b in buttons)Check(b);
    if(z==1.5f||z==2f||z==1.25f)using(var bmp=new Bitmap((int)Math.Ceiling(1076*z),(int)Math.Ceiling(742*z))){
     // The physical test display may be smaller than the simulated desktop.
     using(var g=Graphics.FromImage(bmp))g.Clear(h.BackColor);
     foreach(Control c in h.Controls)if(c.Visible){
      if(c.Bottom>bmp.Height+1||c.Right>bmp.Width+1)throw new Exception("Outside simulated window: "+c.Text);
      c.DrawToBitmap(bmp,c.Bounds);
     }
     bmp.Save("scale"+(int)(z*100)+".png",ImageFormat.Png);
    }
    Console.WriteLine("PASS {0}% {1} buttons, 24 switches, 8 press/hover/restore per button",Math.Round(z*100),buttons.Length);
    db.Dispose();
   }
  }
 }
}
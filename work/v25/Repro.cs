using System;
using System.Drawing;
using System.Windows.Forms;
using System.Net;
class TestButton:Soft{
 public void Draw(Graphics g){
   var e=new PaintEventArgs(g,ClientRectangle);
   OnPaintBackground(e);OnPaint(e);
 }
}
class Repro{
 [STAThread]static void Main(){
  Application.EnableVisualStyles();
  try{var all=Receiver.Networks();Console.WriteLine("Candidates: "+all.Length);
  if(all.Length>0)using(var socket=new System.Net.Sockets.Socket(System.Net.Sockets.AddressFamily.InterNetwork,System.Net.Sockets.SocketType.Stream,System.Net.Sockets.ProtocolType.Tcp)){
    socket.ExclusiveAddressUse=true;socket.Bind(new IPEndPoint(all[0].Ip,Receiver.Port));Console.WriteLine("Local TCP bind OK (not listening)");
  }}catch(Exception ex){Console.WriteLine(ex);}
  using(var p=new Panel{BackColor=Color.FromArgb(238,243,250)})
  using(var b=new TestButton{Size=new Size(264,59),Font=new Font("Microsoft YaHei UI",21,GraphicsUnit.Pixel),LeftAlign=true,Text="未读消息",Parent=p}){
   using(var bmp=new Bitmap(264,59))using(var g=Graphics.FromImage(bmp)){
    g.Clear(Color.Magenta);b.Draw(g);
    Console.WriteLine("Color after redraw: "+bmp.GetPixel(2,2)+" expected "+p.BackColor);
   }
  }
 }
}

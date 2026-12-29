using System;
using System.Drawing;
using System.Windows.Forms;
using System.Runtime.InteropServices;
using System.Reflection;

class ShellCheck{
 [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern IntPtr SendMessage(IntPtr hwnd,int msg,IntPtr flag,IntPtr point);
 static void Right(ListBox list,int i){
  var rect=list.GetItemRectangle(i);
  var pos=new IntPtr(((rect.Top+14)<<16)|44);
  SendMessage(list.Handle,0x204,new IntPtr(2),pos);
  SendMessage(list.Handle,0x205,IntPtr.Zero,pos);
 }
 static ToolStripItem Find(ContextMenuStrip menu,string label){
  foreach(ToolStripItem it in menu.Items)if(it.Text.StartsWith(label))return it;
  throw new Exception("missing "+label);
 }
 [STAThread]static void Main(){
  Application.EnableVisualStyles();
  var flags=BindingFlags.NonPublic|BindingFlags.Instance;
  using(var w=new Home(true)){
   var db=(Library)typeof(Home).GetField("db",flags).GetValue(w);
   var photo=db.Create("缩略图测试","../photo.jpg",0,"","","","2025-02-03 10:10:00");
   var sample=db.Create("任务栏未读测试","",0,"","","");sample.origin="A";db.Incoming(sample);
   var t=new Timer{Interval=550};int stage=0;
   var list=(ListBox)typeof(Home).GetField("list",flags).GetValue(w);
   var menu=list.ContextMenuStrip;
   typeof(Home).GetField("previewing",flags).SetValue(w,false);
   Action<string> run=n=>typeof(Home).GetMethod(n,flags).Invoke(w,null);
   w.Shown+=delegate{run("PrepareTray");run("RefreshFeed");t.Start();};
   t.Tick+=delegate{
    try{
     var bar=typeof(Home).GetField("shell",flags).GetValue(w);
     if(bar==null)throw new Exception("Taskbar unavailable");
     if(stage==0){
      if(!w.Text.StartsWith("(1)"))throw new Exception("missing count");
      w.WindowState=FormWindowState.Minimized;
     }else if(stage==1){
      w.WindowState=FormWindowState.Normal;run("ReadOne");
      if(w.Text.StartsWith("(1)")||db.Unread().Count!=0)throw new Exception("read");
     }else if(stage==2){
      var cached=(System.Collections.IDictionary)typeof(Home).GetField("tiles",flags).GetValue(w);
      if(!cached.Contains(photo.id)||cached[photo.id]==null)throw new Exception("missing async thumbnail");
      Right(list,1);
     }else if(stage==3){
      if(!menu.Visible||list.SelectedIndex!=1)throw new Exception("wrong right-click target");
      Find(menu,"查看大图");Find(menu,"复制文件");Find(menu,"复制图片");Find(menu,"删除");
      using(var img=new Bitmap(menu.Width,menu.Height)){
       menu.DrawToBitmap(img,new Rectangle(Point.Empty,img.Size));img.Save("menu.png",System.Drawing.Imaging.ImageFormat.Png);
      }
      Find(menu,"收藏").PerformClick();menu.Close();
      if(db.Find(photo.id).star!=1)throw new Exception("wrong favorite");
      Right(list,0);
     }else if(stage==4){
      if(!menu.Visible||list.SelectedIndex!=0)throw new Exception("text menu");
      Find(menu,"复制文字");Find(menu,"置顶");menu.Close();
      db.Trash(photo.id);
      typeof(Home).GetMethod("Choose",flags).Invoke(w,new object[]{3});Right(list,0);
     }else if(stage==5){
      if(!menu.Visible)throw new Exception("trash menu");
      Find(menu,"彻底删除");Find(menu,"恢复到收件箱").PerformClick();menu.Close();
      if(db.Count(true)!=0||db.Find(photo.id).star!=1)throw new Exception("failed restore");
      Console.WriteLine("PASS shell / async thumbnail / right-click image, text and trash / favorite and restore");w.Close();
     }
     stage++;
    }catch(Exception ex){Console.Error.WriteLine(ex.Message);Environment.ExitCode=1;w.Close();}
   };
   Application.Run(w);t.Dispose();run("EndTray");db.Dispose();
  }
 }
}

using System;using System.Reflection;using System.Windows.Forms;using System.Drawing;using System.IO;using System.Linq;
class Look{
 [STAThread] public static void Main(){
  try{
   Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
   using(var h=new Home(true)){
    h.TopLevel=false;h.Visible=true;h.CreateControl();
    var flags=BindingFlags.Instance|BindingFlags.NonPublic;
    var db=(Library)typeof(Home).GetField("db",flags).GetValue(h);
    Action<string> screen=name=>{using(var img=new Bitmap(h.Width,h.Height)){h.DrawToBitmap(img,new Rectangle(0,0,img.Width,img.Height));img.Save(name+".png",System.Drawing.Imaging.ImageFormat.Png);}};
    Action<int> view=n=>typeof(Home).GetMethod("Choose",flags).Invoke(h,new object[]{n});
    view(0);screen("empty");
    db.Create("https://github.com/","",0,"","灵感收藏","开发","2026-12-22 12:36:00");
    db.Create("周末拍摄清单：三脚架、滤镜、备用电池。","",0,"","周末准备","摄影","2026-12-23 09:50:27");
    var note=db.Create("把喜欢的封面排版整理成一套模板。","",0,"","收藏","灵感","2026-12-23 15:03:08");
    note.pin=1;db.Edit(note);
    var m=db.Create("下次做旅行封面，试试这个构图。","../photo.jpg",0,"","保留右侧的太阳和帆船","摄影  封面","2026-12-24 09:35:00");
    m.star=m.pin=1;m.name="山湖与帆船.jpg";db.Edit(m);
    var u=db.Create("周五记得带教案和相机。","",0,"","","","2026-12-23 17:03:08");u.origin="A";db.Incoming(u);
    typeof(Home).GetMethod("Badging",flags).Invoke(h,null);
    typeof(Home).GetMethod("RefreshFeed",flags).Invoke(h,null);
    foreach(Control a in h.Controls){var b=a.Handle;foreach(Control c in a.Controls){var d=c.Handle;}}
    var list=(ListBox)typeof(Home).GetField("list",flags).GetValue(h);
    list.SelectedIndex=1;screen("view");
    view(4);
    if(list.Items.Count!=2)throw new Exception("pinned only");
    screen("pins");
    view(1);screen("unread");
    if(!h.Text.Contains("(1)"))throw new Exception("badge");
    typeof(Home).GetMethod("ReadOne",flags).Invoke(h,null);
    if(db.Unread().Count!=0||h.Text.Contains("(1)"))throw new Exception("read");
    view(1);screen("caught");view(2);
    if(((ListBox)typeof(Home).GetField("list",flags).GetValue(h)).Items.Count!=1)throw new Exception("filter");
    view(0);
    Action<string,bool> change=(id,remove)=>typeof(Home).GetMethod("ChangeRecord",flags).Invoke(h,new object[]{id,remove});
    change(m.id,true);view(3);screen("trash");
    if(db.Count()!=4||db.Count(true)!=1||!File.Exists(m.path))throw new Exception("trash");
    change(m.id,false);
    if(db.Count()!=5||db.Count(true)!=0||!File.Exists(m.path))throw new Exception("restore");
    view(0);
    h.Scale(new SizeF(.86f,.86f));((ListBox)typeof(Home).GetField("list",flags).GetValue(h)).ItemHeight=62;
    typeof(Home).GetMethod("ScaleText",flags).Invoke(h,new object[]{h,.86f});view(0);screen("small");
    foreach(int n in new[]{1,10,103})using(var i=Badges.Make(n))using(var bmp=i.ToBitmap())bmp.Save("badge"+n+".png",System.Drawing.Imaging.ImageFormat.Png);
    db.Dispose();Console.WriteLine("PASS empty / unread / read / favorites / small / badge");
   }
  }catch(Exception e){Console.WriteLine(e);Environment.ExitCode=1;}
 }
}




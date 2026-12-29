using System;
using System.Drawing;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using System.Collections.Generic;
using System.Linq;
class ClickCheck{
 [DllImport("gdi32.dll")] static extern uint GetPixel(IntPtr dc,int x,int y);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern IntPtr SendMessage(IntPtr h,int msg,IntPtr w,IntPtr l);
 const BindingFlags Flags=BindingFlags.NonPublic|BindingFlags.Instance;
 [STAThread]static void Main(){
  Application.EnableVisualStyles();
  using(var h=new Home(true)){
   h.Text="SailDrop · 选中状态测试";h.Show();Application.DoEvents();
   var db=(Library)typeof(Home).GetField("db",Flags).GetValue(h);
   for(int i=0;i<28;i++){
    var m=db.Create("消息 "+i,"",0,"","","");if(i>=25){m.pin=1;db.Edit(m);}
   }
   var list=(ListBox)typeof(Home).GetField("list",Flags).GetValue(h);
   var log=new Dictionary<int,bool>();
   int mismatch=0,stale=0;
   list.DrawItem+=(o,e)=>{
    if(e.Index<0)return;
    bool state=(e.State&DrawItemState.Selected)!=0;
    if(state!=(list.SelectedIndex==e.Index))mismatch++;
    var dc=e.Graphics.GetHdc();
    try{log[e.Index]=GetPixel(dc,10,e.Bounds.Top+30)==0xfff2e8;}finally{e.Graphics.ReleaseHdc(dc);}
   };
   typeof(Home).GetMethod("RefreshFeed",Flags).Invoke(h,null);
   list.Refresh();Application.DoEvents();
   for(int i=0;i<120;i++){
    var r=list.GetItemRectangle(i%4);IntPtr l=new IntPtr(((r.Top+16)<<16)|50);
    SendMessage(list.Handle,513,new IntPtr(1),l);
    SendMessage(list.Handle,514,IntPtr.Zero,l);
    Application.DoEvents();
    if(log.Count(k=>k.Value)!=1||!log.ContainsKey(i%4)||!log[i%4])stale++;
    var selected=(Item)typeof(Home).GetProperty("Selected",Flags).GetValue(h,null);
    var details=(TextBox)typeof(Home).GetField("details",Flags).GetValue(h);
    if(selected==null||details.Text!=selected.body)throw new Exception("details mismatch");
    if(list.SelectedIndex!=i%4)throw new Exception("wrong selection");
   }
   Console.WriteLine("Actual selection: "+list.SelectedIndex+" / Draw state disagrees with SelectedIndex: "+mismatch+" / rows painted: "+log.Count+" / stale highlights: "+stale);
   if(stale!=0||log.Count<4)Environment.ExitCode=1;
   h.Close();db.Dispose();
  }
 }
}

using System;
using System.Drawing;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using System.Linq;
using System.IO;
using System.Collections.Generic;
class BatchCheck{
 [DllImport("user32.dll")]static extern IntPtr SendMessage(IntPtr hwnd,int msg,IntPtr w,IntPtr l);
 const BindingFlags Flags=BindingFlags.NonPublic|BindingFlags.Instance;
 static Home h;
 static T Field<T>(string field){return (T)typeof(Home).GetField(field,Flags).GetValue(h);}
 static void Call(string method,params object[] args){typeof(Home).GetMethod(method,Flags).Invoke(h,args);}
 static void Check(bool ok,string why){if(!ok)throw new Exception(why);}
 static void Run(string action){
  if(action=="trash"){
   foreach(bool accept in new[]{false,true}){
    bool safe=false;
    using(var timer=new Timer{Interval=120}){
     timer.Tick+=delegate{
      var dialog=Application.OpenForms.Cast<Form>().FirstOrDefault(w=>w.Text=="批量删除");
      if(dialog==null)return;
      timer.Stop();
      var option=dialog.Controls.OfType<RadioButton>().Single(b=>b.Checked);
      safe=option.Text.Contains("回收站");
      if(!accept)using(var img=new Bitmap(dialog.Width,dialog.Height)){
       dialog.DrawToBitmap(img,new Rectangle(Point.Empty,img.Size));img.Save("Confirm.png",System.Drawing.Imaging.ImageFormat.Png);
      }
      dialog.Controls.OfType<Button>().Single(b=>b.Text==(accept?"继续":"取消")).PerformClick();
     };
     timer.Start();Field<Button>("bulkDelete").PerformClick();
    }
    Check(safe,"default delete should be reversible");
    if(!accept)Check(Field<HashSet<string>>("picked").Count==43&&Field<Library>("db").Count(true)==0,"cancel keeps selection");
   }
   Console.WriteLine("PASS delete dialog: default trash, cancel keeps 43 checked, accept");
  }else Call("RunBatch",action);
  for(int i=0;i<600&&Field<bool>("busy");i++){Application.DoEvents();System.Threading.Thread.Sleep(10);}
  Check(!Field<bool>("busy"),"batch did not finish");
 }
 static void Shot(string file){
  Application.DoEvents();
  using(var bmp=new Bitmap(h.Width,h.Height)){
   h.DrawToBitmap(bmp,new Rectangle(Point.Empty,bmp.Size));
   bmp.Save(file,System.Drawing.Imaging.ImageFormat.Png);
  }
 }
 [STAThread]static void Main(){
  Application.EnableVisualStyles();
  using(h=new Home(true)){
   h.SuspendLayout();h.ApplyScale(1.25f);h.ResumeLayout();
   h.Show();Application.DoEvents();
   using(var db=Field<Library>("db")){
    string group=BatchKey.NewGroup(),t="2026-12-27 09:16:02";
    var set=new List<Item>();
    for(int i=0;i<46;i++){
     var m=db.Create("上午分享的照片","../photo.jpg",0,"","","",i==0?"2026-12-27 08:07:10":t,BatchKey.At(i==45?BatchKey.NewGroup():group,i));
     m.name="IMG_"+(1010+i)+".jpg";m.origin="A";m.peer="";m.ack=2;
     if(i==42)m.star=1;if(i==41)m.pin=1;db.Save(m);set.Add(m);
    }
    var list=Field<ListBox>("list");var picked=Field<HashSet<string>>("picked");
    Call("Choose",0);list.SelectedIndex=2;Call("FillRecordMenu");
    var menu=Field<ContextMenuStrip>("recordMenu");
    var match=menu.Items.Cast<ToolStripItem>().First(x=>x.Text.StartsWith("选择同批图片"));
    Check(match.Text.Contains("45"),"group count");match.PerformClick();
    Check(picked.Count==43&&!picked.Contains(set[42].id)&&!picked.Contains(set[41].id)&&!picked.Contains(set[45].id)&&picked.Contains(set[0].id),"exact group");
    Check(Field<Panel>("bulk").Visible&&!Field<Button>("send").Visible,"toolbar visible");Shot("Batch.png");
    var r=list.GetItemRectangle(1);var pos=new IntPtr(((r.Top+18)<<16)|46);
    SendMessage(list.Handle,513,new IntPtr(1),pos);SendMessage(list.Handle,514,IntPtr.Zero,pos);
    Check(picked.Count==42,"native click");
    Call("PickAll",true);Check(picked.Count==1,"invert");Call("PickAll",false);Check(picked.Count==43,"all");
    var extra=db.Create("新消息","",0,"","","");
    Call("RefreshFeed");Call("LoadPage",40,"",false);
    Check(list.Items.Count==5&&picked.Count==43&&!picked.Contains(extra.id),"paging");
    Run("trash");Check(db.Count(true)==43&&db.Count()==4,"soft delete");
    Call("Choose",3);Call("EnterBatch",db.Snapshot("","","","全部","",false,false,false,true,false),set[0],"回收站",true);
    Check(picked.Count==43,"restore selection");Run("restore");Check(db.Count(true)==0&&db.Count()==47,"restored");
    Call("Choose",0);Call("ClickBatch",3,Keys.Control);Check(picked.Count==2,"ctrl");
    Call("ClickBatch",10,Keys.Shift);Check(picked.Count>=8,"shift");
    Call("LoadPage",40,"",false);Call("ClickBatch",4,Keys.Shift);Check(picked.Count>=40,"cross page shift");
    Call("EndBatch",true);Check(picked.Count==0,"exit");
    Field<TextBox>("search").Text="IMG_";Call("Reset");
    var key=new KeyEventArgs(Keys.Control|Keys.A);
    typeof(Control).GetMethod("OnKeyDown",Flags).Invoke(list,new object[]{key});
    Check(picked.Count==44,"filtered ctrl+a");
    Field<TextBox>("search").Clear();Call("Reset");Check(picked.Count==0,"reset scope on search");
    var old=new List<Item>();for(int i=0;i<10;i++){
     old.Add(new Item{id=Guid.NewGuid().ToString("N"),kind="图片",origin="A",peer="phone",stamp=DateTime.Parse(t).AddMinutes(i*2).ToString("yyyy-MM-dd HH:mm:ss")});
    }
    var same=set[44];same.peer="phone";old.Add(same);old.Add(new Item{id=Guid.NewGuid().ToString("N"),kind="图片",origin="A",peer="other",stamp=t});
    old.Add(new Item{id=Guid.NewGuid().ToString("N"),kind="图片",origin="W",peer="phone",stamp=t});
    var near=BatchKey.Similar(old,old[1]);Check(near.Count==6,"ten minute cap");
    old.RemoveAt(2);Check(BatchKey.Similar(old,old[1]).Count==2,"gap");
    Check(BatchKey.Similar(old,old[0],DateTime.Parse(t),DateTime.Parse(t).AddMinutes(2)).Count==3,"range inclusive");
    var pair=set.Take(2).ToList();
    string folder=Path.Combine(db.Root,"Export");Directory.CreateDirectory(folder);
    foreach(var m in pair)Home.ExportOne(m,folder);
    Check(Directory.GetFiles(folder).Length==2,"no overwrite");
    var stale=db.Find(pair[1].id);stale.star=1;db.Edit(stale);
    bool rejected=false;try{db.ApplyBatch(pair,"trash");}catch(IOException){rejected=true;}
    Check(rejected&&db.Count(true)==0,"conflict rollback");
    var a=set.Skip(4).Take(2).ToList();
    db.ApplyBatch(a,"tags","照片 旅行 旅行");
    Check(db.Find(a[0].id).tags=="照片 旅行","tags");
    a=a.Select(m=>db.Find(m.id)).ToList();db.ApplyBatch(a,"star");
    Check(a.All(m=>db.Find(m.id).star==1),"star");
    var purge=set.Skip(2).Take(2).ToList();string error;
    using(var s=File.OpenRead(purge[1].path)){
     Check(db.PurgeBatch(purge,false,out error)==1&&error!="","locked file");
    }
    Check(db.InTrash(purge[1].id)&&!File.Exists(purge[0].path)&&File.Exists(purge[1].path),"recoverable");
    Check(db.PurgeBatch(purge.Skip(1).ToList(),true,out error)==1&&db.Count(true)==0,"retry");
    Console.WriteLine("PASS 45 exact, 43 checked, same-second isolation, protected, click, invert, paging, frozen selection, trash/restore, Ctrl/Shift, legacy, range, export, rollback, tags, favorite, locked purge");
   }
  }
 }
}

using System;using System.IO;using System.Net;using System.Linq;using System.Text;using System.Threading;using System.Reflection;using System.Windows.Forms;using System.Drawing;
class Trial{
 static void Must(bool v,string s){if(!v)throw new Exception(s);}
 static void Log(string s){Console.WriteLine(s);Console.Out.Flush();}
 [STAThread] public static void Main(){
  AppDomain.CurrentDomain.AssemblyResolve+=delegate(object sender,ResolveEventArgs a){if(new AssemblyName(a.Name).Name=="QRCoder")return Assembly.Load(Receiver.Resource("qr"));return null;};
  try{Run();}catch(Exception e){Log(e.ToString());Environment.ExitCode=1;}
 }
 static void Run(){
  try{
   var taskbar=(ITaskbar3)new TaskbarClass();taskbar.HrInit();System.Runtime.InteropServices.Marshal.ReleaseComObject(taskbar);
  }catch(Exception e){Console.Error.WriteLine("Taskbar initialization unavailable: "+e.Message);}
  string dir="run-"+Guid.NewGuid().ToString("N").Substring(0,8);
  string peer,pin,id;
  using(var db=new Library(dir))using(var host=new Receiver(dir,dir)){
   int arrived=0;
   host.Updated=(m,added)=>{if(added)arrived++;};
   host.Db=db;host.Approve=(ip,code)=>code=="234567";host.Notice=s=>{};
   host.Start(new Receiver.Net{Ip=IPAddress.Loopback,Mask=IPAddress.Parse("255.0.0.0")});
   pin=host.Pin;
   using(var duplicate=new Receiver(dir+"-collision",dir)){
    bool conflict=false;
    try{duplicate.Start(new Receiver.Net{Ip=IPAddress.Loopback,Mask=IPAddress.Parse("255.0.0.0")});}
    catch(System.Net.Sockets.SocketException ex){conflict=Home.ExplainNetwork(ex).Contains("43828");}
    Must(conflict,"port conflict should be diagnosed");
    host.Stop();
    duplicate.Start(new Receiver.Net{Ip=IPAddress.Loopback,Mask=IPAddress.Parse("255.0.0.0")});
    Must(duplicate.LocalIP=="127.0.0.1","port recovery");
   }
   host.Start(new Receiver.Net{Ip=IPAddress.Loopback,Mask=IPAddress.Parse("255.0.0.0")});
   Must(Home.ExplainNetwork(new System.Net.Sockets.SocketException(10049)).Contains("地址"),"stale address");
   Console.Error.WriteLine("PASS diagnoses port conflict, recovery and stale address");
   using(var q=Visual.Code(host.Url))q.Save("trial-code.png",System.Drawing.Imaging.ImageFormat.Png);
   File.WriteAllLines("active.txt",new[]{host.Url,pin,dir});Log("LISTEN");
   Must(Console.ReadLine()=="paired","not paired");peer=host.Peer;
   Must(peer!="","empty peer");
   db.Create("隐藏内容","",0,"","","");
   db.Create("https://github.com/ 🌱","",1,peer,"平台","测试","2026-10-01 18:00:00");
   db.Create("示例","../photo.jpg",1,peer,"","图");
   db.Create("大文件","r8.jar",2,peer,"","资料");
   id=db.Next(peer,0).id;
   host.Stop();Log("OFFLINE");
   Must(Console.ReadLine()=="retained","offline not checked");
   host.Start(new Receiver.Net{Ip=IPAddress.Parse("127.0.0.2"),Mask=IPAddress.Parse("255.0.0.0")});
   Must(host.Discoverable&&host.Peer==peer,"home network");
   Log("READY");
   Must(Console.ReadLine()=="received","not received");
   Must(db.Count()==6,"count");
   Must(arrived==2&&db.Unread().Count==2,"new messages only");
   var newRows=db.Search("","","","全部","",false,0,false,true);
   Must(newRows.Count==2&&newRows.All(m=>m.origin=="A"),"unread filter");
   var imgId=newRows.First(m=>m.kind=="图片").id;Must(BatchKey.Group(imgId).Length==28,"batch survived sync");db.Read(imgId);db.Read(imgId);
   Must(db.Unread().Count==1,"read idempotent");
   Must(db.Find(id).star==1&&db.Find(id).pin==1&&db.Find(id).tags=="图文","star");
   Must(db.Search("GitHub 图文","2026-10-01","2026-10-02","链接","W",true,0,false).Count==1,"search");
   var rows=db.Search("手机","","","图片","A",false,0,false);
   Must(rows.Count==1&&File.ReadAllBytes(rows[0].path).SequenceEqual(File.ReadAllBytes("../photo.jpg")),"upload");
   var edit=rows[0];edit.note="电脑新备注";db.Edit(edit);
   Must(db.Search("","","","图片","W",false,0,false)[0].ack==2,"ack");
   host.Start(new Receiver.Net{Ip=IPAddress.Loopback,Mask=IPAddress.Parse("255.0.0.0")});
   Must(host.Discoverable&&host.Peer==peer,"school network");
   Log("EDITED");
   Must(Console.ReadLine()=="purge","purge handshake");
   var target=db.Find(rows[0].id);
   db.Trash(target.id);
   Must(db.Search("手机","","","图片","A",false,0,false).Count==0&&db.Count(true)==1&&File.Exists(target.path),"trash visibility");
   db.Restore(target.id);Must(db.Count()==6&&File.Exists(target.path),"restore");
   db.Trash(target.id);db.Purge(target.id);
   Must(db.Count()==5&&!File.Exists(target.path)&&db.Discarded(target.id),"purge local image");
   Log("PURGED");
   Must(Console.ReadLine()=="start100","batch handshake");Log("BATCH");
   Must(Console.ReadLine()=="finish","not finished");
   var batch=db.Snapshot("成批图片","","","图片","A",false,false,false,false,false);
   Must(batch.Count==100&&BatchKey.Similar(batch,batch[0]).Count==100,"100 photos per share");
   string err;
   Must(db.PurgeBatch(batch,false,out err)==100&&err=="","purge 100");
   Console.Error.WriteLine("PASS transfer, group and purge 100 photos");
   Must(!File.Exists(target.path)&&db.Count()==5&&arrived==102,"deleted entry resurrected");
  }
  using(var db=new Library(dir))using(var r=new Receiver(dir,dir)){
   Must(r.Peer==peer&&r.Pin==pin&&db.Count()==5,"restart");
   Must(db.Unread().Count==1,"unread survives restart");
   db.ReadAll();Must(db.Unread().Count==0,"read all");
   Must(db.Next("different",0)==null,"isolation");
   Must(db.Search("隐藏内容","","","全部","",false,0,false).Count==1,"private saved");
   var pair=db.Create("重复样例","../photo.jpg",0,"","","");
   Must(db.Duplicate(pair),"duplicate file");
   bool denied=false;try{db.Purge(pair.id);}catch(IOException){denied=true;}
   Must(denied&&File.Exists(pair.path),"active item protected");
   string own=pair.path,sample=Path.Combine(dir,"unrelated.jpg");File.Copy("../photo.jpg",sample);pair.path=sample;db.Save(pair);db.Trash(pair.id);
   denied=false;try{db.Purge(pair.id);}catch(IOException){denied=true;}
   Must(denied&&db.InTrash(pair.id)&&File.Exists(sample),"outside path protected");
   pair.path=own;db.Save(pair);
   using(var blocked=new FileStream(own,FileMode.Open,FileAccess.Read,FileShare.None)){
    denied=false;try{db.Purge(pair.id);}catch(IOException){denied=true;}
    Must(denied&&db.InTrash(pair.id),"file in use rollback");
   }
   db.Purge(pair.id);Must(!File.Exists(own)&&File.Exists("../photo.jpg"),"private copy only");
   var note=db.Create("discard while queued","",1,peer,"","");
   var after=db.Find(note.id).seq-1;db.Trash(note.id);Must(db.Next(peer,after)==null,"queued note hidden");
   var last=db.Create("later","",1,peer,"","");
   db.Restore(note.id);
   Must(db.Next(peer,db.Find(last.id).seq).id==note.id,"restore requeues after cursor");
   db.Trash(note.id);db.Purge(note.id);Must(db.Find(note.id)==null,"purged note");
   Console.Error.WriteLine("PASS trash, restore, purge, replay, locked file rollback, original retained");
   for(int i=0;i<88;i++)db.Create("memo"+i,"",1,peer,"","测试分页","2026-10-02 10:00:00");
   var rows=db.Search("测试分页","2026-10-02","2026-10-03","文字","W",false,80,false);
   Must(rows.Count==8,"pages");
   Must(Receiver.Tail(IPAddress.Parse("100.71.60.1"))&&!Receiver.Tail(IPAddress.Parse("100.63.60.1")),"range");
   r.Forget();
  }
  Log("PASS db/QR/pairing/history/restart");
 }
}

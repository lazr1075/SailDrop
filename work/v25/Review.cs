using System;
using System.Drawing;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
class Review{
 const BindingFlags Flags=BindingFlags.NonPublic|BindingFlags.Instance;
 static Home h;
 static T Field<T>(string field){return (T)typeof(Home).GetField(field,Flags).GetValue(h);}
 static Item Selected(){return (Item)typeof(Home).GetProperty("Selected",Flags).GetValue(h,null);}
 static void Call(string method,params object[] args){typeof(Home).GetMethod(method,Flags).Invoke(h,args);}
 static void Expect(bool yes,string label){if(!yes)throw new Exception(label);}
 static void Pin(){typeof(CheckBox).GetMethod("OnClick",Flags).Invoke(Field<CheckBox>("pinned"),new object[]{EventArgs.Empty});}
 [STAThread]static void Main(){
  Application.EnableVisualStyles();
  using(h=new Home(true)){
   h.TopLevel=false;h.Visible=true;h.CreateControl();
   using(var db=Field<Library>("db")){
    var list=Field<ListBox>("list");var notes=Field<TextBox>("notes");
    var tags=Field<TextBox>("tags");
    for(int i=0;i<87;i++){
     var m=db.Create("课件 "+i,"",0,"","","物理","2026-12-24 11:00:00");
     if(i==85||i==84){m.pin=1;m.arrival="2025-01-01 11:00:00";db.Edit(m);}
    }
    Call("Choose",0);Expect(list.Items.Count==40&&Selected().pin==1,"pin first");
    Field<CheckBox>("fresh").Checked=true;Expect(Selected().pin==1&&list.SelectedIndex==0,"pin in arrival order");
    Field<CheckBox>("fresh").Checked=false;
    Call("LoadPage",80,"",false);Expect(list.Items.Count==7,"last page");
    list.SelectedIndex=6;var id=Selected().id;
    notes.Text="未保存的备注";tags.Text="课程安排";
    list.SelectedIndex=5;Expect(notes.Text=="","separate drafts");list.SelectedIndex=6;
    Expect(notes.Text=="未保存的备注","draft retained");
    Pin();
    Expect(Selected().id==id&&Field<int>("skip")==0&&db.Find(id).pin==1,"pin from last page");
    Expect(db.Find(id).note==""&&notes.Text=="未保存的备注","pin does not commit a draft");
    Call("Mark");Expect(db.Find(id).note=="未保存的备注"&&db.Find(id).tags=="课程安排","save edit");
    Call("Choose",4);
    Expect(list.Items.Count==3&&Field<Soft>("pinsTab").Count=="3","pinned view");
    Field<TextBox>("search").Text="安排";Call("Reset");
    Expect(list.Items.Count==1&&Selected().id==id&&Field<Label>("amount").Text=="共 1 条","pinned search and count");
    Pin();Expect(list.Items.Count==0&&Field<Soft>("pinsTab").Count=="2","remove last match");
    Call("Choose",0);Call("LoadPage",80,id,false);
    Expect(Selected().id==id,"current page");
    Pin();Pin();
    var actual=db.ReadPage("","","","全部","",false,0,false,false,false,false,id);
    Expect(Selected().id==id&&Field<int>("skip")==actual.Offset,"unpin retains selection");
    Call("LoadPage",0,"",false);list.SelectedIndex=39;var anchor=Selected().id;
    db.Create("手机新记录","",0,"","","","2026-12-25 14:59:11");Call("RefreshFeed");
    Expect(Selected().id==anchor&&Field<int>("skip")==40&&Field<TextBox>("details").Text==Selected().body,"refresh across pages");
    var saved=db.Create("新建笔记","",0,"","","","2026-12-26 11:00:00");
    Call("LoadPage",0,saved.id,false);
    Expect(Selected().id==saved.id&&list.SelectedIndex==2,"new note selected below pins");
    Expect(Home.FirstUrl("分享文字 https://example.org/test?a=1&b=2，其他链接 https://example.org/")=="https://example.org/test?a=1&b=2","URL extraction");
    Expect(Home.FirstUrl("没有网址")==""&&Home.FirstUrl("HTTPS://example.org/x。")=="HTTPS://example.org/x","nonlink");
    Console.WriteLine("PASS: 89 records, 3 pages, pin/unpin, sort, draft isolation, filtered count, cross-page refresh, new note, URLs");
   }
  }
 }
}
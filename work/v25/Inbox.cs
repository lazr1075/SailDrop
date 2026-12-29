using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading.Tasks;

sealed partial class Home{
 static readonly int created=Badges.RegisterWindowMessage("TaskbarButtonCreated");
 ITaskbar3 shell;
 Icon red;
 HashSet<string> unread=new HashSet<string>();
 bool onlyUnread,onlyPinned,adjusting,previewing,changingList;
 int arriving,viewVersion;
 Soft pinsTab,inbox,unseen,starTab,markAll;
 Label heading,empty;
 Panel inspector;
 readonly List<Soft> shortcuts=new List<Soft>();
 readonly Timer notify=new Timer{Interval=850},debounce=new Timer{Interval=170};
 string pref{get{return Path.Combine(BaseDir,"silent");}}
 protected override void WndProc(ref Message m){
  base.WndProc(ref m);
  if(m.Msg==created&&tray!=null)OverlayCount();
 }
 void OverlayCount(){
  if(tray==null||!Visible||!IsHandleCreated)return;
  try{
   if(shell==null){shell=(ITaskbar3)new TaskbarClass();shell.HrInit();}
   shell.SetOverlayIcon(Handle,red==null?IntPtr.Zero:red.Handle,unread.Count+" 条未读");
  }catch{shell=null;}
 }
 void Badging(){
  unread=db.Unread();int n=unread.Count;
  unseen.Count=n==0?"":n>99?"99+":n.ToString();unseen.Invalidate();
  markAll.Visible=n>0&&!inBin;
  Text=(n>0?"("+n+")  ":"")+"SailDrop  ·  随手记";
  if(tray==null)return;
  var old=red;red=n==0?null:Badges.Make(n);
  tray.Icon=red??Icon;tray.Text=n==0?"SailDrop  ·  随手记":"SailDrop  ·  "+n+" 条未读消息";
  OverlayCount();if(old!=null)old.Dispose();
 }
 void Arrived(){
  arriving++;Badging();notify.Stop();notify.Start();
 }
 void PrepareTray(){
  tray=new NotifyIcon{Text="SailDrop",Icon=Icon,Visible=true};
  var menu=new ContextMenuStrip();
  var alerts=menu.Items.Add("新消息弹出提醒") as ToolStripMenuItem;
  alerts.Checked=!File.Exists(pref);alerts.CheckOnClick=true;
  alerts.Click+=delegate{Guard(delegate{if(alerts.Checked){if(File.Exists(pref))File.Delete(pref);}else File.WriteAllText(pref,"1");});};
  menu.Items.Add("查看未读",null,delegate{ShowHome();Choose(1);});
  menu.Items.Add("显示窗口",null,delegate{ShowHome();});menu.Items.Add("退出",null,delegate{Close();});
  tray.ContextMenuStrip=menu;
  tray.MouseClick+=delegate(object sender,MouseEventArgs e){if(e.Button==MouseButtons.Left)ShowHome();};
  tray.BalloonTipClicked+=delegate{ShowHome();if(unread.Count>0)Choose(1);};
  VisibleChanged+=delegate{if(Visible&&tray!=null)OverlayCount();};
  notify.Tick+=delegate{
   notify.Stop();var n=Math.Min(arriving,unread.Count);arriving=0;
   if(n>0&&alerts.Checked)try{tray.ShowBalloonTip(4000,"SailDrop  ·  手机来信","收到 "+n+" 条新记录，点击查看未读。",ToolTipIcon.Info);}catch{}
  };
  Badging();
 }
 void EndTray(){
  notify.Dispose();debounce.Dispose();tray.Dispose();if(red!=null)red.Dispose();
  if(shell!=null)Marshal.ReleaseComObject(shell);
 }
 void ReadOne(){
  if(Multi||Selected==null||!unread.Contains(Selected.id))return;
  db.Read(Selected.id);Badging();list.Invalidate();
  if(onlyUnread)amount.Text="剩余 "+unread.Count+" 条未读";
  Say("已读   ·   "+(unread.Count==0?"全部看完了":"还有 "+unread.Count+" 条未读"));
 }
 void Choose(int view){
  adjusting=true;onlyPinned=view==4;inBin=view==3;onlyUnread=view==1;stars.Checked=view==2;
  day=end="";type.SelectedIndex=origin.SelectedIndex=0;search.Clear();fresh.Checked=view==1;
  adjusting=false;Reset();
 }
 void StyleNav(){
  binTab.Active=inBin;binTab.Invalidate();sortButton.Visible=!inBin;
  markAll.Visible=unread.Count>0&&!inBin;
  pinsTab.Active=onlyPinned;pinsTab.Invalidate();
  inbox.Active=!onlyPinned&&!inBin&&!onlyUnread&&!stars.Checked&&day=="";
  unseen.Active=onlyUnread;starTab.Active=stars.Checked;
  inbox.Invalidate();unseen.Invalidate();starTab.Invalidate();
  heading.Text=onlyPinned?"全部置顶":inBin?"回收站":onlyUnread?"未读消息":stars.Checked?"我的收藏":"收件箱";
  int idx=0;foreach(var s in shortcuts){
   int n=new[]{1,2,3,7,30}[idx++];
   s.Active=day==DateTime.Today.AddDays(1-n).ToString("yyyy-MM-dd")&&end==(n<=3?DateTime.Today.AddDays(2-n):DateTime.Today.AddDays(1)).ToString("yyyy-MM-dd");
   if(s.Active)heading.Text=s.Text;s.Invalidate();
  }
 }
 Soft Nav(Control panel,string name,string glyph,int y,Action click){
  var b=(Soft)B(panel,name,14,y,176,click);b.Height=36;b.LeftAlign=true;b.Glyph=glyph;b.Fill=Color.Transparent;b.ForeColor=Ink;b.Font=Face(14);return b;
 }
 static readonly Color Mist=Color.FromArgb(243,245,249);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern IntPtr SendMessage(IntPtr hwnd,int msg,IntPtr flag,string text);
 void Hint(TextBox box,string hint){SendMessage(box.Handle,0x1501,new IntPtr(1),hint);}
 TextBox Field(Control p,int x,int y,int w,int h,string hint,bool multi){
  var panel=Add(p,new Surface{Fill=Mist,Radius=10},x,y,w,h);
  var b=T(panel,12,10,w-24,multi?h-18:24);b.Multiline=multi;b.BorderStyle=BorderStyle.None;b.BackColor=Mist;b.ForeColor=Ink;
  if(!multi)Hint(b,hint);return b;
 }
 void Design(){
  var nav=Add(this,new Panel{BackColor=Cloud},0,0,204,706);
  Add(nav,new PictureBox{Image=Icon.ToBitmap(),SizeMode=PictureBoxSizeMode.Zoom},22,24,36,36);
  L(nav,"SailDrop",66,18,134,46,23,true);
  L(nav,"资料库",26,73,100,25,12);
  inbox=Nav(nav,"收件箱","\uE8B7",101,delegate{Choose(0);});
  unseen=Nav(nav,"未读消息","\uE715",140,delegate{Choose(1);});
  pinsTab=Nav(nav,"全部置顶","\uE718",179,delegate{Choose(4);});
  pinsTab.Warm=true;
  starTab=Nav(nav,"我的收藏","\uE734",218,delegate{Choose(2);});
  Nav(nav,"图片墙","\uEB9F",257,Gallery);
  L(nav,"按日期查看",26,299,145,24,12);
  int idx=0;foreach(string name in new[]{"今天","昨天","前天","近 7 天","近 30 天"}){
   int j=idx++;shortcuts.Add(Nav(nav,name,"\uE787",326+j*38,delegate{onlyUnread=stars.Checked=false;Range(new[]{1,2,3,7,30}[j]);}));
  }
  date=Add(nav,new DateTimePicker{Format=DateTimePickerFormat.Custom,CustomFormat="  yyyy  /  MM  /  dd",CalendarForeColor=Ink},26,540,150,30);
  date.Visible=false;
  Nav(nav,"选择日期…","\uE8D1",516,delegate{
   {var menu=new ToolStripDropDown();menu.Closed+=delegate{BeginInvoke(new Action(menu.Dispose));};
    var cal=new MonthCalendar{MaxSelectionCount=1,ShowTodayCircle=true};
    cal.SetDate(date.Value);
    menu.Items.Add(new ToolStripControlHost(cal));
    cal.DateSelected+=delegate(object o,DateRangeEventArgs e){date.Value=e.Start;menu.Close();onlyUnread=stars.Checked=false;Day(e.Start,e.Start);};
    menu.Show(nav,new Point(nav.Width-14,nav.Height/2),ToolStripDropDownDirection.AboveRight);

   }
  });
  binTab=Nav(nav,"回收站","\uE74D",555,delegate{Choose(3);});
  var tools=new ContextMenuStrip();
  tools.Items.Add("打开资料目录",null,delegate{Guard(delegate{OpenFolder(db.Root);});});
  tools.Items.Add("导入旧版文件",null,delegate{Guard(Import);});
  tools.Items.Add("切换资料库…",null,delegate{Guard(Switch);});
  tools.Items.Add("收起到托盘",null,delegate{Hide();});
  Nav(nav,"资料库选项","\uE713",602,delegate{tools.Show(Cursor.Position);});
  Nav(nav,"手机配对与网络","\uE8EA",647,Pair);
  stars=new CheckBox();fresh=new CheckBox();
  var feed=Add(this,new Panel{BackColor=Color.White},204,0,496,706);
  heading=L(feed,"收件箱",22,19,145,42,25,true);
  amount=L(feed,"",168,25,176,30,12);amount.TextAlign=ContentAlignment.MiddleRight;
  markAll=(Soft)B(feed,"全部已读",355,23,119,delegate{db.ReadAll();Badging();RefreshFeed();Say("全部标为已读");});
  markAll.Fill=Color.Transparent;markAll.Visible=false;
  search=Field(feed,22,76,250,41,"搜索文字、文件名或标签",false);
  type=Options(feed,new[]{"全部","文字","图片","视频","链接","文档","音频","压缩包","其他"},279,78,86);
  origin=Options(feed,new[]{"全部来源","手机","电脑"},371,78,103);
  dates=L(feed,"",23,127,241,26,12);
  var sort=sortButton=(Soft)B(feed,"按记录时间 ↓",331,122,145,delegate{fresh.Checked=!fresh.Checked;});
  sort.Fill=Color.Transparent;sort.ForeColor=Gray;sort.Font=Face(13);
  fresh.CheckedChanged+=delegate{sort.Text=fresh.Checked?"按接收时间 ↓":"按记录时间 ↓";};
  list=Add(feed,new InboxList{SelectionMode=SelectionMode.One,BorderStyle=BorderStyle.None,IntegralHeight=false,DrawMode=DrawMode.OwnerDrawFixed,ItemHeight=72},12,160,472,360);
  list.DrawItem+=DrawRow;list.SelectedIndexChanged+=delegate{
   if(changingList)return;
   list.Invalidate();
   Display();
  };
  list.MouseClick+=delegate(object o,MouseEventArgs e){if(!Multi&&e.Button==MouseButtons.Left&&list.IndexFromPoint(e.Location)>=0)ReadOne();};
  list.KeyUp+=delegate(object o,KeyEventArgs e){if(Multi)return;if(e.KeyCode==Keys.Up||e.KeyCode==Keys.Down||e.KeyCode==Keys.Enter)ReadOne();};
  InstallRecordMenu();
  list.DoubleClick+=delegate{if(!Multi&&Selected!=null)Guard(delegate{Say(Copy(Selected.Data(),false));});};
  empty=L(feed,"",30,237,436,145,16);empty.TextAlign=ContentAlignment.MiddleCenter;empty.BringToFront();
  prev=B(feed,"上一页",314,527,77,delegate{LoadPage(Math.Max(0,skip-40),"",false);});
  next=B(feed,"下一页",397,527,77,delegate{LoadPage(skip+40,"",false);});
  subtitle=L(feed,"粘贴文字、截图或拖入文件",22,528,283,30,13);
  body=Field(feed,22,566,452,61,"",true);body.MaxLength=60000;
  body.KeyDown+=delegate(object o,KeyEventArgs e){
   if(e.Control&&e.KeyCode==Keys.Enter){e.SuppressKeyPress=true;Guard(Submit);}
   if(e.Control&&e.KeyCode==Keys.V&&(Clipboard.ContainsFileDropList()||Clipboard.ContainsImage())){e.SuppressKeyPress=true;Guard(Paste);}
  };
  attachButton=B(feed,"附件",22,643,65,Pick);pasteButton=B(feed,"粘贴",94,643,65,Paste);
  mode=Options(feed,new[]{"保存并同步","仅存本机","发送原件"},166,645,137);
  send=B(feed,"保存   Ctrl+Enter",310,643,164,Submit,true);
  InstallBatch(feed);
  var side=Add(this,new Panel{BackColor=Color.White},701,0,375,706);
  L(side,"详情",24,22,91,34,19,true);
  network=L(side,"离线可用",114,25,238,29,12);network.ForeColor=Color.FromArgb(15,135,108);network.TextAlign=ContentAlignment.MiddleRight;
  inspector=Add(side,new Panel(),0,63,375,630);
  var blank=L(side,"选择一条记录查看详情",15,276,345,75,15);blank.TextAlign=ContentAlignment.MiddleCenter;
  inspector.VisibleChanged+=delegate{blank.Visible=!inspector.Visible;};
  inspector.BringToFront();
  summary=L(inspector,"",24,9,327,32,17,true);
  info=L(inspector,"",24,43,327,26,12);
  image=Add(inspector,new PictureBox{SizeMode=PictureBoxSizeMode.Zoom,BackColor=Mist,Cursor=Cursors.Hand},24,83,327,170);
  image.Click+=delegate{if(Selected!=null&&Selected.kind=="图片")Guard(delegate{Preview(Selected);});};
  details=T(inspector,24,266,327,47);details.ReadOnly=true;details.BorderStyle=BorderStyle.None;details.BackColor=Color.White;details.ForeColor=Ink;
  favorite=Check(inspector,"收藏",24,326,80);pinned=Check(inspector,"置顶",111,326,80);
  favorite.Click+=delegate{Guard(delegate{ChangeFlag(false);});};
  pinned.Click+=delegate{Guard(delegate{ChangeFlag(true);});};
  saveMarks=B(inspector,"保存修改",237,323,114,Mark);
  L(inspector,"备注",24,373,46,25);notes=Field(inspector,75,369,276,61,"",true);notes.MaxLength=4096;
  L(inspector,"标签",24,449,46,25);tags=Field(inspector,75,442,276,41,"用空格分隔",false);tags.MaxLength=1024;
  notes.TextChanged+=DraftChanged;tags.TextChanged+=DraftChanged;
  copyPrimary=B(inspector,"复制",24,518,95,delegate{if(Selected!=null)Say(Copy(Selected.Data(),false));},true);
  locate=B(inspector,"定位文件",127,518,108,delegate{
   var m=Selected;if(m==null)return;
   if(m.name!="")OpenFolder(Path.GetDirectoryName(m.path));else CopyUrl(m);
  });
  copyText=B(inspector,"复制文字",243,518,108,delegate{if(Selected!=null&&Selected.body!=""){Clipboard.SetText(Selected.body);Say("文字已复制");}});
  resendButton=B(inspector,"另发一份到手机（含原件）",24,578,327,delegate{if(inBin)ModifyRecord(false);else Resend();});
  foot=L(this,"",22,707,746,33,12);auto=Check(this,"收到新内容时自动复制到剪贴板",795,710,267);
  debounce.Tick+=delegate{debounce.Stop();Reset();};
  KeyPreview=true;KeyDown+=delegate(object o,KeyEventArgs e){
   if(Multi&&e.KeyCode==Keys.Escape){EndBatch(true);e.SuppressKeyPress=true;return;}
   if(Multi&&e.Control&&e.KeyCode==Keys.N)EndBatch(true);
   if(Multi&&e.Control&&e.KeyCode==Keys.S){e.SuppressKeyPress=true;return;}
   if(e.Control&&e.KeyCode==Keys.F){search.Focus();search.SelectAll();e.SuppressKeyPress=true;}
   if(e.Control&&e.KeyCode==Keys.S){Guard(Mark);e.SuppressKeyPress=true;}
   if(e.KeyCode==Keys.Escape&&search.Focused){search.Clear();e.SuppressKeyPress=true;}
   if(e.Control&&e.KeyCode==Keys.N){body.Focus();e.SuppressKeyPress=true;}
  };
 }
}

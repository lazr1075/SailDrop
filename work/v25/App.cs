using System;
using System.IO;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Drawing;
using System.Drawing.Imaging;
using System.Windows.Forms;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Collections.Specialized;

static class Program{
 [DllImport("user32.dll")] static extern bool SetProcessDPIAware();
 [STAThread] public static void Main(){
  AppDomain.CurrentDomain.AssemblyResolve+=delegate(object sender,ResolveEventArgs a){
   if(new AssemblyName(a.Name).Name=="QRCoder")return Assembly.Load(Receiver.Resource("qr"));return null;
  };
  try{
   SetProcessDPIAware();Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
   bool first;
   using(var wake=new System.Threading.EventWaitHandle(false,System.Threading.EventResetMode.AutoReset,@"Local\SailDrop2.MainWindow",out first)){
    if(!first){wake.Set();return;}
    using(var home=new Home()){
     home.Wake=wake;Application.Run(home);
    }
   }
  }catch(Exception e){MessageBox.Show(e.Message,"SailDrop");}
 }
}
static class Visual {
 public static Bitmap Code(string url){
  using(var g=new QRCoder.QRCodeGenerator())
  using(var data=g.CreateQrCode(url,QRCoder.QRCodeGenerator.ECCLevel.M))
  using(var qr=new QRCoder.QRCode(data))return qr.GetGraphic(8,Color.FromArgb(18,39,73),Color.White,true);
 }
}
sealed partial class Home:Form{
 static Color Blue=Color.FromArgb(22,103,235),Ink=Color.FromArgb(26,36,53),Gray=Color.FromArgb(95,111,134),Cloud=Color.FromArgb(238,243,250);
 static string BaseDir=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"SailDrop2");
 static string configFile=Path.Combine(BaseDir,"root.txt");
 static Font Face(int n,bool bold=false){return new Font("Microsoft YaHei UI",n,bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel);}
 Receiver host;Library db;NotifyIcon tray;
 TextBox search,body,details,notes,tags;
 ListBox list;List<Item> rows=new List<Item>();
 Label foot,subtitle,summary,dates,info,network,amount;
 CheckBox favorite,pinned,stars,auto,fresh;
 Pop type,origin,mode;
 DateTimePicker date;
 PictureBox image;
 Button prev,next,send;
 string day="",end="";
 int skip;
 string attachment="";
 string[] files=new string[0];
 bool busy,redraw;
 internal System.Threading.EventWaitHandle Wake;
 System.Windows.Forms.Timer timer;
 T Add<T>(Control p,T c,int x,int y,int w,int h)where T:Control{c.SetBounds(x,y,w,h);p.Controls.Add(c);return c;}
 Label L(Control p,string t,int x,int y,int w,int h,int n=14,bool bold=false){
  return Add(p,new Label{Text=t,Font=Face(n,bold),UseMnemonic=false,AutoEllipsis=true,TextAlign=ContentAlignment.MiddleLeft,ForeColor=bold?Ink:Gray},x,y,w,h);
 }
 Button B(Control p,string title,int x,int y,int w,Action click,bool primary=false){
  var b=Add(p,new Soft{Text=title,FlatStyle=FlatStyle.Flat,Fill=primary?Blue:Mist,ForeColor=primary?Color.White:Blue,Font=Face(14,true),Cursor=Cursors.Hand},x,y,w,36);
  b.FlatAppearance.BorderSize=0;b.Click+=delegate{Guard(click);};return b;
 }
 void Guard(Action a){try{a();}catch(Exception ex){MessageBox.Show(this,ex.Message,"SailDrop 2.5");}}
 TextBox T(Control p,int x,int y,int w,int h=27){
  return Add(p,new TextBox{BorderStyle=BorderStyle.FixedSingle,Multiline=h>30,ScrollBars=ScrollBars.None,Font=Face(15)},x,y,w,h);
 }
 CheckBox Check(Control p,string text,int x,int y,int w){
  return Add(p,new CheckBox{Text=text,ForeColor=Gray,Font=Face(14),AutoSize=false,TextAlign=ContentAlignment.MiddleLeft},x,y,w,28);
 }
 sealed class Pop:Soft{
  public string[] Values;
  public event EventHandler SelectedIndexChanged;
  int index;
  public string Value{get{return Values[index];}}
  public int SelectedIndex{get{return index;}set{index=value;Text=Value+"  ▾";if(SelectedIndexChanged!=null)SelectedIndexChanged(this,EventArgs.Empty);}}
 }
 Pop Options(Control p,string[] values,int x,int y,int w){
  var c=Add(p,new Pop{Values=values,FlatStyle=FlatStyle.Flat,Fill=Mist,ForeColor=Ink,Cursor=Cursors.Hand,Font=Face(13)},x,y-2,w,41);
  c.FlatAppearance.BorderSize=0;c.SelectedIndex=0;
  var menu=new ContextMenuStrip{Font=Face(15)};
  foreach(string label in values)menu.Items.Add(label,null,delegate{c.SelectedIndex=Array.IndexOf(values,label);});
  c.Click+=delegate{menu.Show(c,0,c.Height);};c.Disposed+=delegate{menu.Dispose();};return c;
 }
 Item Selected{get{return list.SelectedIndex<0||list.SelectedIndex>=rows.Count?null:rows[list.SelectedIndex];}}
 void Say(string text){foot.Text=text;}
 void UI(Action a){if(!IsDisposed&&IsHandleCreated)BeginInvoke(new Action(delegate{if(!IsDisposed)Guard(a);}));}
 void ShowHome(){Show();WindowState=FormWindowState.Normal;Activate();}
 public Home(){
  Initialize(false);
 }
 public Home(bool preview){Initialize(preview);}
 void Initialize(bool preview){
  previewing=preview;DoubleBuffered=true;SuspendLayout();AutoScaleMode=AutoScaleMode.None;BackColor=Cloud;Font=Face(14);ForeColor=Ink;
  ClientSize=new Size(1076,742);StartPosition=FormStartPosition.CenterScreen;FormBorderStyle=FormBorderStyle.FixedSingle;MaximizeBox=false;
  Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);Text="SailDrop 2.5   ·   随手记";
  string storage=preview?Path.GetFullPath("preview-"+Guid.NewGuid().ToString("N").Substring(0,6)):BaseDir;Directory.CreateDirectory(storage);
  string root=!preview&&File.Exists(configFile)?File.ReadAllText(configFile):Path.Combine(storage,"Library");
  if(!preview&&File.Exists(configFile)&&!Directory.Exists(root))throw new IOException("资料位置不可用，请接入存储设备并重试。");
  db=new Library(root);
  if(!preview){
   host=new Receiver(Path.Combine(storage,"State"),root);host.Db=db;
   host.Approve=(ip,code)=>(bool)Invoke(new Func<bool>(delegate{
    ShowHome();return MessageBox.Show(Form.ActiveForm,"手机地址   "+ip+"\n配对数字   "+code+"\n电脑指纹   "+host.Pin.Substring(0,16)+"\n\n确认数字和指纹与自己手机一致后，允许该手机同步新记录吗？","SailDrop 2.5 · 配对确认",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)==DialogResult.Yes;}));
   host.Notice=s=>UI(delegate{Say(s);mode.SelectedIndex=0;RefreshFeed();});
   host.Updated=(m,added)=>UI(delegate{
    if(added)Arrived();
    if(auto.Checked&&added)Say(Copy(m.Data(),false));else Say("手机记录已保存   ·   "+m.stamp);
    redraw=true;
   });
  }
  Design();
  foreach(var c in new[]{type,origin})c.SelectedIndexChanged+=delegate{Reset();};
  stars.CheckedChanged+=delegate{Reset();};fresh.CheckedChanged+=delegate{if(!adjusting)RefreshFeed();};
  search.TextChanged+=delegate{EndBatch(false);debounce.Stop();if(!adjusting)debounce.Start();};
  AllowDrop=true;DragEnter+=delegate(object o,DragEventArgs e){if(!Multi&&e.Data.GetDataPresent(DataFormats.FileDrop))e.Effect=DragDropEffects.Copy;};
  DragDrop+=delegate(object o,DragEventArgs e){if(!Multi)Attach((string[])e.Data.GetData(DataFormats.FileDrop));};
  if(preview){ResumeLayout();return;}
  PrepareTray();
  FormClosing+=delegate(object s,FormClosingEventArgs e){
   if(busy){e.Cancel=true;Say("文件正在保存，请稍候");return;}
   if(drafts.Count>0&&e.CloseReason==CloseReason.UserClosing)
    e.Cancel=MessageBox.Show(this,"还有 "+drafts.Count+" 条备注或标签未保存。退出将放弃这些修改，仍要退出吗？","未保存的修改",MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)!=DialogResult.Yes;
  };
  try{System.Net.NetworkInformation.NetworkChange.NetworkAddressChanged+=NetworkChanged;}catch{}
  FormClosed+=delegate{try{System.Net.NetworkInformation.NetworkChange.NetworkAddressChanged-=NetworkChanged;}catch{}timer.Stop();EndTray();host.Dispose();db.Dispose();DiscardClip();};
  timer=new System.Windows.Forms.Timer{Interval=2500};timer.Tick+=delegate{
   if(Wake!=null&&Wake.WaitOne(0)){ShowHome();if(OwnedForms.Length>0)OwnedForms[0].Activate();}
   FollowNetwork();
   network.Text=(host.Device==""?"待配对":host.Last==DateTime.MinValue?"已配对":host.Last.ToString("HH:mm:ss"))+"  ·  "+(host.TailIP!=""?"异地通道已启用":host.LocalIP==""?(networkError==""?"等待网络":"连接异常"):host.Discoverable?"局域网自动发现":"仅地址直连");
   if(redraw&&!Multi&&!notes.Focused&&!tags.Focused&&!recordMenu.Visible){redraw=false;RefreshFeed();}
  };
  Shown+=delegate{Guard(delegate{
   RefreshFeed();timer.Start();networkChanged=true;FollowNetwork();if(host.Device=="")Pair();
  });};
  float scale;using(var g=CreateGraphics())scale=Math.Min(g.DpiX/96f,Math.Min((Screen.PrimaryScreen.WorkingArea.Width-30)/1076f,(Screen.PrimaryScreen.WorkingArea.Height-53)/742f));
  if(Math.Abs(scale-1)>.02f){
   ApplyScale(scale);
  }
  ResumeLayout();
 }
 internal void ApplyScale(float scale){
  Scale(new SizeF(scale,scale));list.ItemHeight=(int)(72*scale);ScaleText(this,scale);
 }
 void ScaleText(Control root,float factor){
  // Descendants can inherit their parent font. Size them before changing the parent.
  foreach(Control c in root.Controls){
   ScaleText(c,factor);
   if(c.Font.Unit==GraphicsUnit.Pixel)c.Font=Face(Math.Max(10,(int)Math.Round(c.Font.Size*factor)),c.Font.Bold);
  }
 }
 void Gallery(){
  using(var win=new Form{Text="图片墙 · 沿用日期、搜索、来源和收藏筛选",StartPosition=FormStartPosition.CenterParent,BackColor=Cloud,ClientSize=new Size(830,600)}){
   int offset=0,version=0;
   var panel=Add(win,new Panel{BackColor=Cloud},12,55,806,535);
   var status=L(win,"",18,10,462,34,15,true);
   Action clear=delegate{
    version++;
    foreach(Control c in panel.Controls){var pb=c as PictureBox;if(pb!=null&&pb.Image!=null)pb.Image.Dispose();}
    while(panel.Controls.Count>0)panel.Controls[0].Dispose();
   };
   Button back=null,forward=null;
   Action fill=async delegate{
    clear();int turn=version;
    var found=db.Search(search.Text,day,end,"图片",origin.SelectedIndex==0?"":origin.SelectedIndex==1?"A":"W",stars.Checked,offset,fresh.Checked,onlyUnread,inBin,onlyPinned);
    back.Enabled=offset>0;forward.Enabled=found.Count>12;
    status.Text=found.Count==0?"当前条件下没有图片":"图片墙   /   第 "+(offset/12+1)+" 页   ·   点击看大图";
    int i=0;
    foreach(var item in found.Take(12)){
     if(turn!=version||win.IsDisposed)return;
     int x=i%4*201,y=i/4*177;i++;
     var pb=Add(panel,new PictureBox{SizeMode=PictureBoxSizeMode.Zoom,BackColor=Color.White,Cursor=Cursors.Hand},x,y,193,138);
     L(panel,item.name,x,y+138,193,32,13);
     pb.Click+=delegate{Guard(delegate{Preview(item);});};
     var data=await Task.Run(()=>Receiver.Thumb(item));
     if(turn!=version||win.IsDisposed)return;
     if(data.Length>0)using(var stream=new MemoryStream(data))using(var img=Image.FromStream(stream))pb.Image=new Bitmap(img);
    }
   };
   back=B(win,"上一页",563,10,112,delegate{offset-=12;fill();});
   forward=B(win,"下一页",692,10,120,delegate{offset+=12;fill();});
   win.Shown+=delegate{fill();};win.FormClosed+=delegate{clear();};win.ShowDialog(this);
  }
 }
 void Day(DateTime a,DateTime b){onlyPinned=inBin=false;day=a.ToString("yyyy-MM-dd");end=b.AddDays(1).ToString("yyyy-MM-dd");Reset();}
 void Range(int n){if(n==0){day=end="";Reset();}else Day(DateTime.Today.AddDays(1-n),n>3?DateTime.Today:DateTime.Today.AddDays(1-n));}
 void Reset(){if(!adjusting){EndBatch(false);LoadPage(0,"",false);}}
 string Peer{get{return host==null?"":host.Peer;}}
 int queryVersion;
 void RefreshFeed(){
  if(Multi){redraw=true;return;}
  LoadPage(skip,Selected==null?"":Selected.id,true);
 }
 async void LoadPage(int offset,string wanted,bool retain){
  if(Multi){BatchPage(offset,0);return;}
  debounce.Stop();StyleNav();int version=++queryVersion;
  string term=search.Text,from=day,to=end,kind=type.Value,source=origin.SelectedIndex==0?"":origin.SelectedIndex==1?"A":"W";
  bool star=stars.Checked,recent=fresh.Checked,only=onlyUnread,bin=inBin,pins=onlyPinned;
  Func<Library.Page> query=()=>db.ReadPage(term,from,to,kind,source,star,offset,recent,only,bin,pins,wanted);
  Library.Page page;
  try{page=previewing||term.Length==0?query():await Task.Run(query);}
  catch(Exception ex){if(!IsDisposed)Say("读取记录失败   "+ex.Message);return;}
  if(IsDisposed||version!=queryVersion||term!=search.Text)return;
  if(retain&&Selected!=null&&Selected.id!=wanted)wanted=Selected.id;
  int top=list.TopIndex,oldIndex=list.SelectedIndex;
  skip=page.Offset;
  dates.Text=inBin?"仅此电脑 · 按删除时间排列":day==""?"全部日期":end==DateTime.Parse(day).AddDays(1).ToString("yyyy-MM-dd")?day:day+" 至今";
  amount.Text="共 "+page.Total+" 条"+(page.Total>40?"   ·   "+(skip/40+1)+" / "+((page.Total+39)/40)+" 页":"");
  pinsTab.Count=page.Pins==0?"":page.Pins>99?"99+":page.Pins.ToString();pinsTab.Invalidate();
  prev.Enabled=skip>0;next.Enabled=skip+40<page.Total;
  prev.Visible=next.Visible=page.Total>40;
  changingList=true;
  list.BeginUpdate();
  try{
   list.Items.Clear();rows=page.Rows;
   foreach(Item m in rows)list.Items.Add(m.id);
   int selected=list.Items.IndexOf(wanted);
   if(selected<0&&rows.Count>0)selected=retain?Math.Max(0,Math.Min(oldIndex,rows.Count-1)):0;
   list.SelectedIndex=selected;
   if(selected>=0){
    int visible=Math.Max(1,list.ClientSize.Height/list.ItemHeight);
    if(!retain)top=0;
    list.TopIndex=Math.Max(0,Math.Min(selected,Math.Max(top,selected-visible+1)));
   }
  }finally{changingList=false;list.EndUpdate();}
  list.Visible=page.Total>0;empty.Visible=page.Total==0;
  if(page.Total==0)empty.Text=inBin&&db.Count(true)==0?"回收站是空的":onlyUnread&&unread.Count==0?"没有未读消息":pins&&page.Pins==0?"还没有置顶记录\n\n右键点击收件箱中的记录，选择「置顶」":db.Count()==0?"还没有记录\n\n在下方写点什么，或从手机分享过来":"没有匹配的记录\n\n点「收件箱」清除筛选";
  list.Invalidate();Display();
 }
 static void PinBadge(Graphics g,int x,int y,float z,TextFormatFlags fmt){
  var rect=new Rectangle(x,y,(int)(54*z),(int)(21*z));
  Surface.PaintBox(g,rect,Color.FromArgb(255,235,191),7*z);
  Color gold=Color.FromArgb(139,73,0);
  using(var icon=new Font("Segoe MDL2 Assets",11*z,GraphicsUnit.Pixel))
   TextRenderer.DrawText(g,"\uE718",icon,new Rectangle(x+(int)(5*z),y,(int)(14*z),rect.Height),gold,fmt|TextFormatFlags.HorizontalCenter);
  using(var ft=Face((int)(12*z),true))
   TextRenderer.DrawText(g,"置顶",ft,new Rectangle(x+(int)(20*z),y,(int)(30*z),rect.Height),gold,fmt);
 }
 void DrawRow(object sender,DrawItemEventArgs e){
  if(e.Index<0||e.Index>=rows.Count)return;
  var m=rows[e.Index];var r=e.Bounds;
  var g=e.Graphics;g.FillRectangle(Brushes.White,r);
  float z=r.Height/72f;
  // During WM_DRAWITEM Windows may still report the previous SelectedIndex.
  // Only the state of this draw request describes the row being painted.
  if((e.State&DrawItemState.Selected)!=0){
   Surface.PaintBox(g,new Rectangle(0,r.Top+2,r.Width-1,r.Height-5),Color.FromArgb(232,242,255),13*z);
   Surface.PaintBox(g,new Rectangle((int)(3*z),r.Top+(int)(18*z),Math.Max(3,(int)(4*z)),(int)(36*z)),Blue,2*z);
  }
  var color=m.kind=="图片"?Color.FromArgb(15,149,120):m.kind=="链接"?Color.FromArgb(117,84,206):m.kind=="文档"?Color.FromArgb(207,101,27):Blue;
  string glyph=m.kind=="图片"?"\uEB9F":m.kind=="链接"?"\uE71B":m.kind=="文字"?"\uE70B":m.kind=="视频"?"\uE714":"\uE8A5";
  var icon=new Rectangle((int)(16*z),r.Top+(int)(16*z),(int)(40*z),(int)(40*z));

  var fmt=TextFormatFlags.SingleLine|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix|TextFormatFlags.NoPadding;
  bool shown=m.kind=="图片"&&DrawTile(g,m,r,z);
  if(!shown){
   Surface.PaintBox(g,icon,Color.FromArgb(27,color),11*z);
   using(var f=new Font("Segoe MDL2 Assets",19*z,GraphicsUnit.Pixel))TextRenderer.DrawText(g,glyph,f,icon,color,fmt|TextFormatFlags.HorizontalCenter);
  }
  int x=(int)((shown?83:70)*z);
  int titleX=x;
  if(m.pin==1&&!inBin){PinBadge(g,titleX,r.Top+(int)(12*z),z,fmt);titleX+=(int)(61*z);}
  if(m.star==1){
   using(var f=new Font("Segoe UI Symbol",15*z,GraphicsUnit.Pixel))
    TextRenderer.DrawText(g,"★",f,new Rectangle(titleX,r.Top+(int)(11*z),(int)(18*z),r.Height/3),Color.FromArgb(218,128,0),fmt);
   titleX+=(int)(20*z);
  }
  using(var ft=Face((int)(15*z),true))TextRenderer.DrawText(g,m.Title,ft,new Rectangle(titleX,r.Top+(int)(11*z),r.Width-titleX-(int)(82*z),r.Height/3),Ink,fmt);
  string time=fresh.Checked&&!inBin?m.arrival:m.stamp;
  using(var ft=Face((int)(12*z))){
   TextRenderer.DrawText(g,(m.origin=="W"?"电脑":"手机")+"   ·   "+m.kind+"   ·   "+(inBin?"已删除":drafts.ContainsKey(m.id)?"未保存修改":m.State(Peer)),ft,new Rectangle(x,r.Top+r.Height/2,r.Width-x-42,r.Height/3),Gray,fmt);
   if(Multi)DrawCheck(g,r,z,picked.Contains(m.id));else TextRenderer.DrawText(g,time.StartsWith(DateTime.Today.ToString("yyyy-MM-dd"))?time.Substring(11,5):time.Substring(5,5),ft,new Rectangle(r.Width-(int)(92*z),r.Top+(int)(11*z),(int)(74*z),r.Height/3),Gray,fmt|TextFormatFlags.Right);
  }
  if(!Multi&&unread.Contains(m.id))using(var dot=new SolidBrush(Blue))g.FillEllipse(dot,r.Width-27*z,r.Top+43*z,9*z,9*z);
 }
 async void Display(){
  int version=++viewVersion;
  inspector.Visible=Selected!=null;
  RecordActions();
  var m=Selected;var old=image.Image;image.Image=null;if(old!=null)old.Dispose();
  summary.Text=m==null?"还没有符合条件的记录":m.name!=""?m.name:m.kind+"   ·   "+m.stamp.Substring(0,16);
  info.Text=m==null?"在下方保存第一条随手记":"本机保存 "+m.arrival+(m.name==""?"":"   "+(m.bytes/1024.0).ToString("0.#")+" KB");
  details.Text=m==null?"":m.body;ShowNotes(m);
  favorite.Checked=m!=null&&m.star==1;pinned.Checked=m!=null&&m.pin==1;
  bool photograph=m!=null&&m.kind=="图片";image.Visible=photograph;
  details.SetBounds(details.Left,photograph?image.Bottom+9:info.Bottom+5,details.Width,favorite.Top-14-(photograph?image.Bottom+9:info.Bottom+5));
  details.ScrollBars=TextRenderer.MeasureText(details.Text,details.Font,new Size(details.Width-6,100000),TextFormatFlags.WordBreak|TextFormatFlags.TextBoxControl).Height>details.Height?ScrollBars.Vertical:ScrollBars.None;
  if(photograph){
   byte[] buf=previewing?Receiver.Thumb(m):await Task.Run(()=>Receiver.Thumb(m));if(IsDisposed||version!=viewVersion)return;if(buf.Length>0)using(var mem=new MemoryStream(buf))using(var im=Image.FromStream(mem))image.Image=new Bitmap(im);
  }
 }
 void Preview(Item m){
  using(var img=LoadImage(m.path)){
   if(img==null){Say("请在文件夹中打开原图");return;}
   using(var win=new Form{Text=m.name,ClientSize=new Size(740,540),StartPosition=FormStartPosition.CenterParent}){
    win.Controls.Add(new PictureBox{Dock=DockStyle.Fill,SizeMode=PictureBoxSizeMode.Zoom,Image=img});win.ShowDialog(this);
   }
  }
 }
 readonly Dictionary<string,string[]> drafts=new Dictionary<string,string[]>();
 bool showingNotes;
 void ShowNotes(Item m){
  showingNotes=true;
  try{
   string[] d=null;
   if(m!=null&&!inBin)drafts.TryGetValue(m.id,out d);
   notes.Text=m==null?"":d!=null?d[0]:m.note;tags.Text=m==null?"":d!=null?d[1]:m.tags;
   notes.Modified=tags.Modified=d!=null;
   saveMarks.Text=d!=null?"保存修改 •":"保存修改";
   saveMarks.Enabled=d!=null;
  }finally{showingNotes=false;}
 }
 void DraftChanged(object sender,EventArgs args){
  if(showingNotes||inBin||Selected==null)return;
  var m=Selected;
  bool dirty=notes.Text!=m.note||tags.Text!=m.tags;
  if(dirty){
   string[] old;
   if(!drafts.TryGetValue(m.id,out old))old=new[]{notes.Text,tags.Text,m.note,m.tags};
   old[0]=notes.Text;old[1]=tags.Text;drafts[m.id]=old;
  }else drafts.Remove(m.id);
  saveMarks.Text=dirty?"保存修改 •":"保存修改";saveMarks.Enabled=dirty;
  list.Invalidate();
 }
 void ChangeFlag(bool pin){
  var m=Selected;if(m==null||inBin)return;
  var edit=db.Find(m.id);
  try{
   if(edit==null||db.InTrash(m.id))throw new IOException("记录已移动，请刷新后再试。");
   if(pin)edit.pin=pinned.Checked?1:0;else edit.star=favorite.Checked?1:0;
   db.Edit(edit);
   m.star=edit.star;m.pin=edit.pin;
   RefreshFeed();Say(pin?(edit.pin==1?"已置顶，可在「全部置顶」中查看":"已取消置顶"):(edit.star==1?"已收藏":"已取消收藏"));
  }catch{favorite.Checked=m.star==1;pinned.Checked=m.pin==1;throw;}
 }
 void Mark(){
  var m=Selected;string[] draft;
  if(m==null||inBin||!drafts.TryGetValue(m.id,out draft))return;
  var edit=db.Find(m.id);
  if(edit==null||db.InTrash(m.id))return;
  if((draft[2]!=edit.note||draft[3]!=edit.tags)&&MessageBox.Show(this,"其他设备更新了这条记录。用当前备注和标签覆盖新内容吗？","内容已更新",MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
  edit.note=draft[0];edit.tags=draft[1];db.Edit(edit);
  drafts.Remove(m.id);RefreshFeed();Say("备注和标签已保存");
 }
 void OpenFolder(string path){Process.Start(new ProcessStartInfo(path){UseShellExecute=true});}
 void Attach(string[] paths){
  if(busy||paths==null)return;
  if(paths.Any(p=>!File.Exists(p))||paths.Length>100){Say("请一次选择 1 至 100 个文件");return;}
  if(clipFile!=null&&!paths.Contains(clipFile))DiscardClip();
  files=paths;attachment=files.Length>0?files.Length+" 个附件 · 点击此处清空":"";
  subtitle.Text=files.Length>0?attachment:"粘贴文字、截图或拖入文件";subtitle.Click-=ClearFiles;subtitle.Click+=ClearFiles;
 }
 void ClearFiles(object sender,EventArgs e){Attach(new string[0]);}
 void Pick(){
  using(var dlg=new OpenFileDialog{Multiselect=true})if(dlg.ShowDialog()==DialogResult.OK)Attach(dlg.FileNames);
 }
 string clipFile;
 void DiscardClip(){if(clipFile!=null){try{File.Delete(clipFile);}catch{}clipFile=null;}}
 void Paste(){
  if(busy)return;
  if(Clipboard.ContainsFileDropList())Attach(Clipboard.GetFileDropList().Cast<string>().ToArray());
  else if(Clipboard.ContainsImage()){
   using(Image pic=Clipboard.GetImage()){
    string folder=Path.Combine(BaseDir,"Drafts");Directory.CreateDirectory(folder);
    DiscardClip();clipFile=Path.Combine(folder,Guid.NewGuid().ToString("N")+".png");pic.Save(clipFile,ImageFormat.Png);Attach(new[]{clipFile});
   }
  }else if(Clipboard.ContainsText())body.SelectedText=Clipboard.GetText();
 }
 void Resend(){
  var m=Selected;if(m==null||busy)return;
  if(Peer==""){Say("请先连接手机");return;}
  SaveBatch(m.body,m.name==""?new string[0]:new[]{m.path},2,m.note,m.tags,false,false);
 }
 void Submit(){
  if(busy)return;
  if(files.Length==0&&String.IsNullOrWhiteSpace(body.Text)){Say("请先输入文字或添加文件");return;}
  SaveBatch(body.Text,files,new[]{1,0,2}[mode.SelectedIndex],"","",false,true);
 }
 void Import(){
  if(busy)return;
  string old=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"SailDrop","Inbox");
  if(!Directory.Exists(old)){Say("未找到 V1 接收目录");return;}
  if(MessageBox.Show(this,"将旧版接收目录中的文件复制到当前资料库，仅保存在电脑。保留旧文件，请确保磁盘空间充足。","导入 V1 文件",MessageBoxButtons.OKCancel)!=DialogResult.OK)return;
  SaveBatch("",Directory.GetFiles(old,"*",SearchOption.AllDirectories),0,"V1 导入","旧版",true,false);
 }
 async void SaveBatch(string text,string[] paths,int action,string note,string labels,bool import,bool clear){
  if(busy)return;string peer=Peer;
  if(action!=0&&peer==""){Say("请先配对，或选择「仅存本机」");return;}
  if(import&&paths.Length==0){Say("旧目录为空");return;}
  busy=true;send.Enabled=body.Enabled=false;Say("正在保存…");
  int saved=0,failed=0,duplicates=0;string error="",lastSaved="";
  try{
   await Task.Run(delegate{
    string prefix=BatchKey.NewGroup();int ordinal=0;
    foreach(string p in paths.DefaultIfEmpty("")){
     try{
      if(import&&db.Imported(p))continue;
      var m=db.Create(text,p,action,peer,note,labels,import?File.GetCreationTime(p).ToString("yyyy-MM-dd HH:mm:ss"):null,import||p==""?null:BatchKey.At(prefix,ordinal++));
      if(import)db.Remember(p,m.id);lastSaved=m.id;saved++;if(db.Duplicate(m))duplicates++;
     }catch(Exception e){failed++;error=e.Message;}
    }
   });
   busy=false;
   if(clear&&failed==0){body.Clear();Attach(new string[0]);}
   if(saved>0){
    adjusting=true;inBin=onlyPinned=onlyUnread=false;day=end="";search.Clear();stars.Checked=false;type.SelectedIndex=origin.SelectedIndex=0;adjusting=false;
    EndBatch(false);LoadPage(0,lastSaved,false);
   }
   Say("保存 "+saved+" 条"+(action==0?" · 仅存本机":" · 手机打开应用即可同步")+(duplicates>0?" · 发现 "+duplicates+" 个相同文件，已保留":"")+(failed>0?" · "+failed+" 条失败 "+error:""));
  }finally{busy=false;send.Enabled=body.Enabled=true;}
 }
 void Switch(){
  if(busy)return;
  if(drafts.Count>0){Say("切换资料库前请先保存或撤销未保存的备注");return;}
  using(var dlg=new FolderBrowserDialog{Description="选择父文件夹，使用其中的 SailDropLibrary 子目录。原资料库保留，重启后生效。"}){
   if(dlg.ShowDialog()!=DialogResult.OK)return;
   string folder=Path.Combine(dlg.SelectedPath,"SailDropLibrary");
   if(MessageBox.Show(this,"切换资料库需要重新配对。旧库和旧记录保留在原目录，不自动搬迁。继续？","切换资料库",MessageBoxButtons.OKCancel)!=DialogResult.OK)return;
   Directory.CreateDirectory(folder);host.Forget();File.WriteAllText(configFile,folder);Close();
  }
 }
 Receiver.Net current;
 string chosenAdapter;
 int ticks,revision;
 volatile bool networkChanged;
 void NetworkChanged(object sender,EventArgs args){networkChanged=true;}
 string networkError="";
 int retryTicks=12;
 internal static string ExplainNetwork(Exception error){
  var sock=error as System.Net.Sockets.SocketException;
  if(sock!=null){
   switch(sock.SocketErrorCode){
    case System.Net.Sockets.SocketError.AddressAlreadyInUse:return "TCP 43828 被占用，请退出其他版本的 SailDrop 后刷新。";
    case System.Net.Sockets.SocketError.AccessDenied:return "TCP 43828 无法绑定，请检查旧版程序、端口占用或系统限制。";
    case System.Net.Sockets.SocketError.AddressNotAvailable:return "所选地址已失效，请重新选择当前 Wi-Fi 或网线。";
    default:return "网络连接失败（"+sock.ErrorCode+"），请刷新网络。";
   }
  }
  return "网络初始化失败（"+error.GetType().Name+"），请刷新网络。";
 }
 void FailedNetwork(Exception e){
  networkError=ExplainNetwork(e);Say(networkError);
  ticks=0;retryTicks=retryTicks==12?2:Math.Min(10,retryTicks*2);
 }
 void FollowNetwork(){
  if(!networkChanged&&++ticks<retryTicks)return;
  ticks=0;networkChanged=false;
  try{
   var nets=Receiver.Networks();
   var next=nets.FirstOrDefault(n=>n.Label==chosenAdapter)??nets.FirstOrDefault();
   if(next==null&&current==null&&host.LocalIP==""&&networkError==""&&revision>0)return;
   if(next!=null&&current!=null&&next.Ip.Equals(current.Ip)&&next.Mask.Equals(current.Mask)&&next.Label==current.Label&&host.LocalIP!=""&&networkError=="")return;
   Connect(next);
  }catch(Exception e){FailedNetwork(e);}
 }
 bool Overlay{get{return File.Exists(Path.Combine(BaseDir,"tail.enabled"));}}
 void Connect(Receiver.Net local){
  revision++;host.Last=DateTime.MinValue;current=null;
  try{host.Start(local);}
  catch(Exception e){FailedNetwork(e);return;}
  current=local;networkError="";retryTicks=12;
  if(host.Device!="")host.Until=DateTime.UtcNow;
  if(Overlay)try{host.EnableTail(Receiver.Overlay());}catch(Exception){Say("异地通道连接失败，请检查 Tailscale 设置。");return;}
  Say(local==null?"未找到可用的局域网 IPv4 地址，请确认 Wi-Fi 或网线连接。":!host.Discoverable?"UDP 43828 不可用，仍可用当前地址直连。":"Ctrl + N  新建随手记      Ctrl + F  搜索      双击复制      右键管理记录");
 }
 void Pair(){
  using(var w=new Form{Text="SailDrop 2.5   /   手机配对与网络",StartPosition=FormStartPosition.CenterParent,ClientSize=new Size(632,408),BackColor=Color.White,Font=Face(14),FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false,MinimizeBox=false}){
   L(w,"手机配对",20,12,260,38,20,true);
   var qr=Add(w,new PictureBox{SizeMode=PictureBoxSizeMode.Zoom},10,52,250,250);
   var qrHint=L(w,"",14,81,244,138,14,true);qrHint.TextAlign=ContentAlignment.MiddleCenter;
   var label=L(w,"",267,20,342,42,16,true);
   var adapters=Add(w,new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList},269,77,334,29);
   Action fill=delegate{adapters.Items.Clear();try{adapters.Items.AddRange(Receiver.Networks());}catch(Exception e){FailedNetwork(e);return;}if(adapters.Items.Count>0)adapters.SelectedIndex=Math.Max(0,Array.FindIndex(adapters.Items.Cast<Receiver.Net>().ToArray(),n=>n.Ip.ToString()==host.LocalIP));};
   fill();
   L(w,"指纹   "+host.Pin.Substring(0,16),270,108,330,28);
   L(w,"扫码安装安卓 V2.5，已配对可直接覆盖升级。\n请只在可信局域网操作，核对两端的数字。\n二维码有效期 10 分钟。",270,139,340,84,14);
   var overlay=Check(w,"启用 Tailscale 异地同步",270,224,321);overlay.Checked=Overlay;
   var tail=L(w,"",270,252,348,55,13);
   L(w,"局域网 TCP + UDP 43828",33,305,230,26,13,true);
   Action refresh=delegate{
    label.Text=host.LocalIP==""?"局域网未连接":host.Device==""?"等待手机配对":"已绑定手机 · 可以关闭此窗口";
    tail.Text=host.TailIP!=""?"电脑异地地址   "+host.TailIP:Overlay?"未发现 Tailscale，登录客户端后刷新网络":"可选。两端需安装并登录同一私有网络。";
    qrHint.Text=networkError!=""?networkError:host.LocalIP==""?"请连接 Wi-Fi 或网线后刷新网络":host.Device!=""?"已配对，无需重新扫码":"请刷新二维码";
    var old=qr.Image;qr.Image=host.Url!=""&&DateTime.UtcNow<host.Until?Visual.Code(host.Url):null;qrHint.Visible=qr.Image==null;qrHint.BringToFront();if(old!=null)old.Dispose();
   };
   Action connect=delegate{if(adapters.Items.Count==0&&networkError!=""){fill();if(adapters.Items.Count==0){refresh();return;}}var selected=adapters.SelectedItem as Receiver.Net;chosenAdapter=selected==null?null:selected.Label;Connect(selected);host.Refresh();refresh();};
   B(w,"刷新网络",15,352,115,delegate{fill();connect();});
   B(w,"应用并刷新二维码",142,352,165,delegate{
    string file=Path.Combine(BaseDir,"tail.enabled");
    if(overlay.Checked)File.WriteAllText(file,"yes");else if(File.Exists(file))File.Delete(file);connect();
   },true);
   B(w,"解除配对",320,352,114,delegate{
    if(MessageBox.Show(w,"保留两端历史，旧记录不会自动发给新设备。确认解除？","解除配对",MessageBoxButtons.YesNo)==DialogResult.Yes){host.Forget();refresh();RefreshFeed();}
   });
   B(w,"进入资料库",454,352,155,w.Close);
   if(host.Device=="")host.Refresh();refresh();
   int seen=revision;string lastError=networkError;
   using(var watch=new System.Windows.Forms.Timer{Interval=900}){
    watch.Tick+=delegate{if(seen!=revision||lastError!=networkError){seen=revision;lastError=networkError;fill();refresh();}if(qr.Image!=null&&DateTime.UtcNow>=host.Until){refresh();if(host.Device=="")label.Text="二维码已失效，请刷新";}};
    watch.Start();w.ShowDialog(this);if(qr.Image!=null)qr.Image.Dispose();
   }
  }
 }

 static Bitmap LoadImage(string path){
  var f=new FileInfo(path);
  if(f.Length>48*1024*1024||!new[]{".jpg",".jpeg",".png",".bmp",".gif"}.Contains(f.Extension.ToLowerInvariant()))return null;
  using(var im=Image.FromFile(path)){
   if((long)im.Width*im.Height>25000000)return null;
   if(im.PropertyIdList.Contains(0x112)){
    int o=im.GetPropertyItem(0x112).Value[0];int[] turns={0,0,4,2,6,5,1,7,3};
    if(o>0&&o<9)im.RotateFlip((RotateFlipType)turns[o]);
   }
   return new Bitmap(im);
  }
 }
 internal static DataObject Data(Parcel p,bool filesOnly,out Bitmap bmp,out MemoryStream png){
  bmp=null;png=null;var obj=new DataObject();
  if(p.Text!=null)obj.SetText(p.Text,TextDataFormat.UnicodeText);
  else{
   if(p.Files.Any(path=>!File.Exists(path)))throw new FileNotFoundException();
   var files=new StringCollection();files.AddRange(p.Files);obj.SetFileDropList(files);
   if(!filesOnly&&p.Files.Length==1)try{
    bmp=LoadImage(p.Files[0]);
    if(bmp!=null){
     obj.SetImage(bmp);png=new MemoryStream();bmp.Save(png,ImageFormat.Png);png.Position=0;
     obj.SetData("PNG",false,png);
    }
   }catch{}
  }
  return obj;
 }
 internal static string Copy(Parcel p,bool filesOnly){
  Bitmap bmp=null;MemoryStream png=null;
  try{
   var obj=Data(p,filesOnly,out bmp,out png);
   Clipboard.SetDataObject(obj,true,8,80);
   return (p.Text!=null?"文字":bmp!=null?"图片":p.Files.Length+" 个文件")+"已复制，电脑按 Ctrl+V 粘贴";
  }catch{return "已接收，复制失败，请在电脑点「重新复制」";}
  finally{if(bmp!=null)bmp.Dispose();if(png!=null)png.Dispose();}
 }
}

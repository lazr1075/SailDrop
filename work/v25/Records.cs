using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

sealed partial class Home{
 bool inBin;
 Soft binTab,sortButton;
 Button resendButton,saveMarks,locate,copyText,copyPrimary;
 internal static string FirstUrl(string body){
  foreach(System.Text.RegularExpressions.Match part in System.Text.RegularExpressions.Regex.Matches(body,@"https?://[^\s<>""“”「」【】，。；！？、（）]+",System.Text.RegularExpressions.RegexOptions.IgnoreCase)){
   string value=part.Value.TrimEnd('.',',',';',':','!','\'');
   Uri u;if(Uri.TryCreate(value,UriKind.Absolute,out u)&&!String.IsNullOrEmpty(u.Host))return value;
  }
  return "";
 }
 void CopyUrl(Item m){
  string link=FirstUrl(m.body);
  if(link!=""){Clipboard.SetText(link);Say("已复制第一条网址");}
 }

 void RecordActions(){
  if(resendButton==null)return;
  var m=Selected;
  bool file=m!=null&&m.name!="";
  copyPrimary.Text=file?"复制":"复制全文";
  locate.Text=file?"定位文件":"只复制网址";
  locate.Visible=file||(m!=null&&m.kind=="链接"&&FirstUrl(m.body)!="");
  copyText.Visible=file&&m.body!="";
  resendButton.Text=inBin?"恢复到收件箱":"另发一份到手机（含原件）";
  favorite.Enabled=pinned.Enabled=saveMarks.Enabled=!inBin;
  notes.ReadOnly=tags.ReadOnly=inBin;
 }
 ContextMenuStrip recordMenu;
 void FillRecordMenu(){
  while(recordMenu.Items.Count>0){var entry=recordMenu.Items[0];recordMenu.Items.RemoveAt(0);entry.Dispose();}
  var m=Selected;if(m==null)return;
  bool bin=inBin,file=m.name!="",pic=m.kind=="图片";
  Action<string,Action> add=(text,action)=>{
   var entry=new ToolStripMenuItem(text){Padding=new Padding(10,6,10,6),ForeColor=Ink};
   entry.Click+=delegate{Guard(delegate{
    if(Selected==null||m.id!=Selected.id||bin!=inBin||bin!=db.InTrash(m.id)){
     Say("列表已变化，请重新右键选择记录");return;
    }
    action();
   });};
   recordMenu.Items.Add(entry);
  };
  if(Multi){BatchMenu(m,add);return;}
  if(pic)add("查看大图",delegate{Preview(m);});
  if(file){
   if(pic)add("复制图片",delegate{Say(Copy(m.Data(),false));});
   add("复制文件",delegate{Say(Copy(m.Data(),true));});
   add("打开所在文件夹",delegate{OpenFolder(Path.GetDirectoryName(m.path));});
  }
  if(m.kind=="链接"&&FirstUrl(m.body)!="")add("只复制网址",delegate{CopyUrl(m);});
  if(m.body!="")add(file?"复制附带文字":m.kind=="链接"?"复制全文":"复制文字",delegate{Clipboard.SetText(m.body);Say("文字已复制");});
  recordMenu.Items.Add(new ToolStripSeparator());
  BatchMenu(m,add);
  if(bin){
   add("恢复到收件箱",delegate{ModifyRecord(false);});
  }else{
   if(unread.Contains(m.id))add("标为已读",ReadOne);
   add(favorite.Checked?"取消收藏":"收藏",delegate{favorite.Checked=!favorite.Checked;ChangeFlag(false);});
   add(pinned.Checked?"取消置顶":"置顶",delegate{pinned.Checked=!pinned.Checked;ChangeFlag(true);});
   if(drafts.ContainsKey(m.id))add("撤销未保存的修改",delegate{drafts.Remove(m.id);ShowNotes(Selected);list.Invalidate();});
   add("编辑备注",delegate{notes.Focus();notes.SelectAll();});
   add(file?"另发一份到手机（含原件）":"另发一份到手机",Resend);
  }
  recordMenu.Items.Add(new ToolStripSeparator());
  add(bin?"彻底删除…":"删除（移入回收站）…",delegate{ModifyRecord(true);});
  recordMenu.Items[recordMenu.Items.Count-1].ForeColor=Color.FromArgb(193,42,54);
 }
 void InstallRecordMenu(){
  recordMenu=new ContextMenuStrip{ShowImageMargin=false,ShowCheckMargin=false,BackColor=Color.White};
  list.ContextMenuStrip=recordMenu;
  bool blank=false;
  list.MouseDown+=delegate(object sender,MouseEventArgs e){
   blank=false;
   if(e.Button!=MouseButtons.Right)return;
   int i=list.IndexFromPoint(e.Location);blank=i<0;
   if(i>=0&&i!=list.SelectedIndex)list.SelectedIndex=i;
  };
  recordMenu.Opening+=delegate(object sender,System.ComponentModel.CancelEventArgs e){
   e.Cancel=blank||Selected==null||busy;blank=false;
   if(!e.Cancel){recordMenu.Font=list.Font;FillRecordMenu();}
  };
  list.KeyDown+=delegate(object sender,KeyEventArgs e){
   blank=false;
   if(e.Control&&e.KeyCode==Keys.A){
    e.SuppressKeyPress=true;Guard(delegate{
     if(!Multi&&Selected!=null)EnterBatch(CurrentScope(),Selected,"多选 · 当前筛选结果",true);
     if(Multi)PickAll(false);
    });return;
   }
   if(Multi){
    if(e.KeyCode==Keys.Delete){e.SuppressKeyPress=true;Guard(DeleteBatch);}
    if(e.KeyCode==Keys.Space){e.SuppressKeyPress=true;Guard(()=>ClickBatch(list.SelectedIndex,Keys.None));}
    if(e.Control&&e.KeyCode==Keys.C){e.SuppressKeyPress=true;Guard(CopyBatch);}
    return;
   }
   if(e.KeyCode==Keys.Delete&&!inBin&&!e.Alt&&!e.Control&&!e.Shift){
    e.SuppressKeyPress=true;Guard(delegate{ModifyRecord(true);});
   }
   if(e.KeyCode==Keys.C&&e.Control&&Selected!=null){
    e.SuppressKeyPress=true;Guard(delegate{Say(Copy(Selected.Data(),false));});
   }
  };
  list.Disposed+=delegate{recordMenu.Dispose();ClearTiles();};
 }
 void ModifyRecord(bool remove){
  var item=Selected;
  if(item==null||busy)return;
  bool fromBin=inBin;
  string name=item.Title;
  if(name.Length>50)name=name.Substring(0,50)+"…";
  if(remove){
   string prompt=inBin?"彻底删除这条记录"+(item.name==""?"":"和电脑资料库里的附件")+"？\n无法撤销。手机里已有的内容会保留。":
    "移到这台电脑的回收站？\n可以恢复，手机里已有的内容会保留。";
   if(item.peer!=""&&item.origin=="W"&&(item.ack==0||item.name!=""&&item.ack!=2))
    prompt+="\n手机可能还没收到完整内容，删除后将无法从电脑下载。";
   if(drafts.ContainsKey(item.id))prompt+="\n该记录还未保存的修改也会丢弃。";
   if(MessageBox.Show(this,prompt+"\n\n"+name,inBin?"彻底删除":"移入回收站",MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
  }
  if(fromBin==inBin)ChangeRecord(item.id,remove);
 }
 void ChangeRecord(string id,bool remove){
  bool purge=remove&&inBin;
  if(purge)db.Purge(id);else if(remove)db.Trash(id);else db.Restore(id);
  drafts.Remove(id);ForgetTile(id);
  Badging();RefreshFeed();
  Say(purge?"已从此电脑资料库彻底删除":remove?"已移入电脑回收站，可从左侧恢复":"已恢复到收件箱");
 }

 // Only decode visible rows. One worker limits concurrent full-size decodes.
 readonly Dictionary<string,Bitmap> tiles=new Dictionary<string,Bitmap>();
 readonly HashSet<string> loadingTiles=new HashSet<string>();
 readonly SemaphoreSlim decoder=new SemaphoreSlim(1,1);
 bool disposedTiles;
 void ForgetTile(string id){
  Bitmap bmp;
  if(tiles.TryGetValue(id,out bmp)){tiles.Remove(id);if(bmp!=null)bmp.Dispose();}
 }
 void ClearTiles(){
  disposedTiles=true;
  foreach(var bmp in tiles.Values)if(bmp!=null)bmp.Dispose();
  tiles.Clear();
 }
 static Bitmap MakeTile(Item m){
  try{
   var data=Receiver.Thumb(m);if(data.Length==0)return null;
   using(var stream=new MemoryStream(data))using(var im=Image.FromStream(stream)){
    int w=Math.Min(128,Math.Min(im.Width,im.Height)),h=w;
    var bmp=new Bitmap(w,h);
    using(var g=Graphics.FromImage(bmp)){
     g.InterpolationMode=InterpolationMode.HighQualityBicubic;
     int edge=Math.Min(im.Width,im.Height);
     g.DrawImage(im,new Rectangle(0,0,w,h),new Rectangle((im.Width-edge)/2,(im.Height-edge)/2,edge,edge),GraphicsUnit.Pixel);
    }
    return bmp;
   }
  }catch{return null;}
 }
 async void QueueTile(Item m){
  if(disposedTiles||!loadingTiles.Add(m.id))return;
  try{
   await decoder.WaitAsync();
   try{
    if(disposedTiles||!rows.Any(x=>x.id==m.id))return;
    var bmp=previewing?MakeTile(m):await Task.Run(()=>MakeTile(m));
    if(disposedTiles||IsDisposed||list.IsDisposed||!rows.Any(x=>x.id==m.id)){if(bmp!=null)bmp.Dispose();return;}
    if(tiles.Count>=64)ForgetTile(tiles.Keys.First());
    tiles[m.id]=bmp;
    if(!previewing){
     int index=list.Items.IndexOf(m.id);
     if(index>=0)list.Invalidate(list.GetItemRectangle(index));
    }
   }finally{decoder.Release();}
  }finally{loadingTiles.Remove(m.id);}
 }
 bool DrawTile(Graphics g,Item m,Rectangle bounds,float z){
  Bitmap bmp;
  if(!tiles.ContainsKey(m.id))QueueTile(m);
  if(!tiles.TryGetValue(m.id,out bmp)||bmp==null)return false;
  int side=(int)(56*z);
  var rect=new Rectangle(bounds.Left+(int)(13*z),bounds.Top+(bounds.Height-side)/2,side,side);
  var state=g.Save();
  try{
   using(var shape=Surface.Round(rect,10*z)){
    g.SetClip(shape,CombineMode.Intersect);
    g.InterpolationMode=InterpolationMode.HighQualityBicubic;
    g.DrawImage(bmp,rect);
   }
  }finally{g.Restore(state);}
  return true;
 }
}

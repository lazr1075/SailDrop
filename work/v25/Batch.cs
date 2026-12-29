using System;
using System.Windows.Forms;
using System.IO;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Collections.Generic;
using System.Threading.Tasks;

// Both platforms use UUIDv8 for new attachments. The shared prefix is persisted
// in the existing ID so retries and peers running an older release preserve it.
static class BatchKey {
 public static string NewGroup(){
  var s=Guid.NewGuid().ToString("N");
  return s.Substring(0,12)+"8"+s.Substring(13,12)+"b25";
 }
 public static string At(string prefix,int n){
  if(n<0||n>65535)throw new IOException("请分批发送");
  return prefix+n.ToString("x4");
 }
 public static string Group(string id){
  return id.Length==32&&id[12]=='8'&&id.Substring(25,3)=="b25"?id.Substring(0,28):"";
 }
 public static DateTime Time(Item m){
  return DateTime.ParseExact(m.stamp,"yyyy-MM-dd HH:mm:ss",CultureInfo.InvariantCulture);
 }
 public static List<Item> Similar(List<Item> scope,Item seed,DateTime? from=null,DateTime? to=null){
  var pics=scope.Where(m=>m.origin==seed.origin&&m.peer==seed.peer&&m.kind=="图片");
  if(from.HasValue)return pics.Where(m=>Time(m)>=from.Value&&Time(m)<=to.Value).ToList();
  string group=Group(seed.id);
  if(group!="")return pics.Where(m=>Group(m.id)==group).ToList();
  var t=Time(seed);
  var near=pics.Where(m=>Group(m.id)==""&&Math.Abs((Time(m)-t).TotalSeconds)<=600)
               .OrderBy(m=>m.stamp,StringComparer.Ordinal).ToList();
  int left=near.FindIndex(m=>m.id==seed.id),right=left;
  if(left<0)return new List<Item>();
  // Grow around the seed, nearest neighbor first. Cap the entire span.
  while(true){
   bool before=left>0&&(Time(near[left])-Time(near[left-1])).TotalSeconds<=120
       &&(Time(near[right])-Time(near[left-1])).TotalSeconds<=600;
   bool after=right+1<near.Count&&(Time(near[right+1])-Time(near[right])).TotalSeconds<=120
       &&(Time(near[right+1])-Time(near[left])).TotalSeconds<=600;
   if(!before&&!after)break;
   if(before&&(!after||t-Time(near[left-1])<=Time(near[right+1])-t))left--;else right++;
  }
  var ids=new HashSet<string>(near.GetRange(left,right-left+1).Select(m=>m.id));
  return pics.Where(m=>ids.Contains(m.id)).ToList();
 }
}
partial class Library {
 // Keep only small metadata for the selection, never attachment contents or note bodies.
 public List<Item> Snapshot(string term,string from,string to,string kind,string source,bool stars,bool recent,bool only,bool bin,bool pins,Item seed=null,bool byGroup=false){
  string q=Where(term,from,to,kind,source,stars,only,bin,pins);
  if(seed!=null){
   q+=" AND kind='图片' AND origin="+Q(seed.origin)+" AND peer="+Q(seed.peer);
   if(byGroup){
    string group=BatchKey.Group(seed.id);
    if(group!="")q+=" AND id GLOB "+Q(group+"*");
    else{
     var time=BatchKey.Time(seed);
     q+=" AND stamp BETWEEN "+Q(time.AddMinutes(-10).ToString("yyyy-MM-dd HH:mm:ss",CultureInfo.InvariantCulture))+" AND "+Q(time.AddMinutes(10).ToString("yyyy-MM-dd HH:mm:ss",CultureInfo.InvariantCulture));
    }
   }
  }
  return Sql("SELECT id,stamp,origin,peer,kind,bytes,star,pin,rev,ack,name FROM messages WHERE "+q+Order(recent,bin))
   .Select(f=>new Item{id=f[0],stamp=f[1],origin=f[2],peer=f[3],kind=f[4],bytes=long.Parse(f[5]),star=int.Parse(f[6]),pin=int.Parse(f[7]),rev=long.Parse(f[8]),ack=int.Parse(f[9]),name=f[10]}).ToList();
 }
 public List<Item> BatchPage(IEnumerable<Item> slice){
  var ids=slice.Select(m=>m.id).ToList();
  var found=Query("id IN ("+String.Join(",",ids.Select(Q))+")").ToDictionary(m=>m.id);
  if(found.Count!=ids.Count)throw new IOException("记录已变动，请退出多选后刷新。");
  return ids.Select(id=>found[id]).ToList();
 }
 Item CheckBatch(Item m,bool bin){
  Item now=Find(m.id);
  if(now==null||InTrash(m.id)!=bin||now.rev!=m.rev||now.star!=m.star||now.pin!=m.pin)
   throw new IOException("记录或标记已变动，请退出多选后重新选择。");
  return now;
 }
 public void ApplyBatch(List<Item> items,string action,string labels=""){
  Change(delegate{
   string removed=Now();
   foreach(var item in items){
    var now=CheckBatch(item,action=="restore");
    switch(action){
     case "trash":
      Sql("INSERT INTO trash VALUES("+Q(now.id)+","+Q(removed)+")");Read(now.id);break;
     case "restore":
      Sql("DELETE FROM trash WHERE id="+Q(now.id));Save(now);break;
     case "read":Read(now.id);break;
     case "star":
      if(now.star==0){now.star=1;Edit(now);}break;
     case "tags":
      var tags=String.Join(" ",(now.tags+" "+labels).Split(new[]{' '},StringSplitOptions.RemoveEmptyEntries).Distinct());
      if(tags.Length>1024)throw new IOException("合并后标签过长，请减少标签。");
      if(tags!=now.tags){now.tags=tags;Edit(now);}break;
     default:throw new ArgumentException();
    }
   }
  });
 }
 public int PurgeBatch(List<Item> items,bool bin,out string error){
  // Each permanent deletion is independent. A locked file stays recoverable.
  if(!bin)ApplyBatch(items,"trash");
  int done=0;error="";
  foreach(var m in items){
   try{lock(this){CheckBatch(m,true);Purge(m.id);done++;}}
   catch(Exception ex){if(error=="")error=ex.Message;}
  }
  return done;
 }
}

// Capture modifier clicks before the native single-select list moves its caret.
sealed class InboxList:ListBox {
 public Func<int,Keys,bool> PickRow;
 protected override void WndProc(ref Message m){
  if((m.Msg==0x201||m.Msg==0x203)&&PickRow!=null){
   int pt=unchecked((int)m.LParam.ToInt64()),i=IndexFromPoint((short)pt,(short)(pt>>16));
   if(i>=0&&PickRow(i,ModifierKeys))return;
  }
  base.WndProc(ref m);
 }
}
sealed partial class Home {
 List<Item> scope;
 readonly HashSet<string> picked=new HashSet<string>();
 int anchor;
 string batchTitle;
 Panel bulk;
 Control[] composer;
 Label bulkCount,bulkInfo;
 Button attachButton,pasteButton;
 Button bulkDelete,bulkMore,bulkStar;
 bool Multi{get{return scope!=null;}}
 static bool Protected(Item m){return m.pin==1||m.star==1;}
 static string Units(long n){
  if(n>=1073741824)return (n/1073741824d).ToString("0.##")+" GB";
  if(n>=1048576)return (n/1048576d).ToString("0.##")+" MB";
  if(n>=1024)return (n/1024d).ToString("0.#")+" KB";
  return n+" B";
 }
 List<Item> CurrentScope(Item seed=null,bool byGroup=false){
  return db.Snapshot(search.Text,day,end,type.Value,origin.SelectedIndex==0?"":origin.SelectedIndex==1?"A":"W",stars.Checked,fresh.Checked,onlyUnread,inBin,onlyPinned,seed,byGroup);
 }
 List<Item> CheckedRows(){return scope.Where(m=>picked.Contains(m.id)).ToList();}
 void InstallBatch(Panel feed){
  composer=new Control[]{body.Parent,mode,send,attachButton,pasteButton,subtitle};
  bulk=Add(feed,new Panel{BackColor=Color.White,Visible=false},12,563,472,138);
  bulk.BringToFront();
  bulkCount=L(bulk,"",10,1,332,31,17,true);
  bulkInfo=L(bulk,"",10,33,452,28,12);
  var cancel=(Soft)B(bulk,"退出多选",360,0,102,()=>EndBatch(true));cancel.Fill=Color.Transparent;
  B(bulk,"全选",10,80,68,()=>PickAll(false));
  B(bulk,"反选",84,80,68,()=>PickAll(true));
  bulkStar=B(bulk,"收藏",158,80,86,()=>RunBatch(inBin?"restore":"star"));
  bulkMore=B(bulk,"更多 ▾",250,80,91,MoreBatch);
  bulkDelete=B(bulk,"删除…",347,80,115,DeleteBatch);
  ((Soft)bulkDelete).Fill=Color.FromArgb(255,236,238);bulkDelete.ForeColor=Color.FromArgb(190,40,51);
  ((InboxList)list).PickRow=delegate(int index,Keys keys){
   if(!Multi&&(keys&(Keys.Control|Keys.Shift))==0)return false;
   Guard(()=>ClickBatch(index,keys));return true;
  };
 }
 void EnterBatch(List<Item> items,Item seed,string title,bool automatic){
  if(busy||items.Count==0){Say("当前筛选范围内没有匹配的记录");return;}
  int at=items.FindIndex(m=>m.id==seed.id);
  if(at<0&&!automatic){Say("列表已变化，请重新选择");return;}
  debounce.Stop();queryVersion++;batchTitle=title;scope=items;picked.Clear();
  anchor=Math.Max(0,at);
  if(automatic){
   foreach(var m in scope)if(!Protected(m))picked.Add(m.id);
  }else picked.Add(seed.id);
  foreach(var c in composer)c.Visible=false;
  bulk.Visible=true;bulk.BringToFront();inspector.Enabled=false;sortButton.Enabled=markAll.Enabled=false;
  BatchPage(anchor/40*40,anchor%40);
  list.Focus();
 }
 void EndBatch(bool refresh){
  if(!Multi)return;
  var m=Selected;
  scope=null;picked.Clear();bulk.Visible=false;foreach(var c in composer)c.Visible=true;inspector.Enabled=true;sortButton.Enabled=markAll.Enabled=true;
  if(refresh){redraw=false;LoadPage(skip,m==null?"":m.id,true);list.Focus();Say("已退出多选");}
 }
 void BatchPage(int offset,int index){
  var page=db.BatchPage(scope.Skip(offset).Take(40));skip=offset;
  changingList=true;list.BeginUpdate();
  try{
   rows=page;list.Items.Clear();foreach(Item m in rows)list.Items.Add(m.id);
   list.SelectedIndex=Math.Min(index,page.Count-1);
   list.TopIndex=Math.Max(0,list.SelectedIndex-2);
  }finally{changingList=false;list.EndUpdate();}
  prev.Visible=next.Visible=scope.Count>40;prev.Enabled=skip>0;next.Enabled=skip+40<scope.Count;
  amount.Text="共 "+scope.Count+" 条"+(scope.Count>40?"   ·   "+(skip/40+1)+" / "+((scope.Count+39)/40)+" 页":"");
  dates.Text=batchTitle;Display();UpdateBatch();
 }
 void UpdateBatch(){
  var items=CheckedRows();
  bool any=items.Count>0;int skipped=scope.Count(m=>Protected(m)&&!picked.Contains(m.id));
  bulkCount.Text="已选 "+items.Count+" / "+scope.Count+" 条   ·   "+Units(items.Sum(m=>m.bytes));
  bulkStar.Text=inBin?"恢复":"收藏";bulkDelete.Text=inBin?"彻底删除…":"删除…";
  bulkDelete.Enabled=bulkMore.Enabled=bulkStar.Enabled=any;
  var times=items.Select(m=>m.stamp).ToList();
  bulkInfo.Text=any?times.Min().Substring(5)+" 至 "+times.Max().Substring(5)+(skipped>0?"   ·   已跳过 "+skipped+" 条收藏或置顶":""):"点击列表勾选记录，或使用 Shift 连选";
  Say("多选   ·   点击勾选，Shift 连选，Esc 退出。全选和反选保留收藏、置顶的勾选状态。");
  list.Invalidate();
 }
 void PickAll(bool invert){
  foreach(var m in scope)if(!Protected(m)){
   if(!invert||!picked.Remove(m.id))picked.Add(m.id);
  }
  UpdateBatch();
 }
 void ClickBatch(int index,Keys keys){
  if(busy||index<0||index>=rows.Count)return;
  string id=rows[index].id;
  if(!Multi){
   var seed=Selected??rows[index];var all=CurrentScope();
   if(!all.Any(m=>m.id==id))return;
   EnterBatch(all,seed,"多选 · 当前筛选结果",false);
   if(!Multi)return;
   if(seed.id==id&&(keys&Keys.Shift)==0){UpdateBatch();return;}
  }
  int at=scope.FindIndex(m=>m.id==id);if(at<0)return;
  if((keys&Keys.Shift)!=0){
   for(int i=Math.Min(at,anchor);i<=Math.Max(at,anchor);i++)if(!Protected(scope[i]))picked.Add(scope[i].id);
  }else{anchor=at;if(!picked.Remove(id))picked.Add(id);}
  if(at/40!=skip/40)BatchPage(at/40*40,at%40);else list.SelectedIndex=at%40;
  list.Focus();UpdateBatch();
 }
 static void DrawCheck(Graphics g,Rectangle r,float z,bool on){
  int size=(int)(20*z);
  var rect=new Rectangle(r.Width-(int)(37*z),r.Top+(r.Height-size)/2,size,size);
  Surface.PaintBox(g,rect,on?Blue:Color.FromArgb(174,188,209),5*z);
  if(!on){rect.Inflate(-Math.Max(1,(int)(2*z)),-Math.Max(1,(int)(2*z)));Surface.PaintBox(g,rect,Color.White,4*z);}
  else using(var pen=new Pen(Color.White,2*z)){
   int x=rect.Left,y=rect.Top;
   g.DrawLines(pen,new[]{new PointF(x+4*z,y+10*z),new PointF(x+8*z,y+14*z),new PointF(x+16*z,y+6*z)});
  }
 }

 void BatchMenu(Item seed,Action<string,Action> add){
  if(Multi){
   add(picked.Contains(seed.id)?"取消勾选此项":"勾选此项",()=>ClickBatch(list.SelectedIndex,Keys.None));
   if(seed.kind=="图片")add("查看大图",()=>Preview(seed));
   add("全选当前范围",()=>PickAll(false));add("反选",()=>PickAll(true));
   if(picked.Count>0){
    if(inBin)add("批量恢复",()=>RunBatch("restore"));
    else add("批量收藏",()=>RunBatch("star"));
    add("更多批量操作…",MoreBatch);
    add((inBin?"彻底删除":"删除")+"选中的 "+picked.Count+" 条…",DeleteBatch);
   }
   add("退出多选",()=>EndBatch(true));return;
  }
  if(seed.kind=="图片"){
   var matches=BatchKey.Similar(CurrentScope(seed,true),seed);
   bool exact=BatchKey.Group(seed.id)!="";
   add("选择同批图片（"+matches.Count+" 张"+(exact?"":" · 估算")+"）",()=>
     EnterBatch(matches,seed,exact?"同批图片 · 按分享批次":"同批图片 · 按发送时间估算",true));
   var menu=new ToolStripMenuItem("按时间范围选择图片"){Padding=new Padding(10,6,10,6),ForeColor=Ink};
   Action<string,DateTime,DateTime> range=(name,a,b)=>menu.DropDownItems.Add(name,null,delegate{
    Guard(()=>EnterBatch(BatchKey.Similar(CurrentScope(seed),seed,a,b),seed,"同来源图片 · "+name,true));
   });
   var t=BatchKey.Time(seed);var d=t.Date;
   foreach(int mins in new[]{1,5,15,30})range("前后 "+mins+" 分钟",t.AddMinutes(-mins),t.AddMinutes(mins));
   menu.DropDownItems.Add(new ToolStripSeparator());
   range("当天上午",d,d.AddHours(12).AddSeconds(-1));range("当天下午",d.AddHours(12),d.AddDays(1).AddSeconds(-1));
   range("当天全天",d,d.AddDays(1).AddSeconds(-1));
   menu.DropDownItems.Add("自定义时间范围…",null,delegate{Guard(()=>CustomTime(CurrentScope(seed),seed,t));});
   recordMenu.Items.Add(menu);
  }
  add("进入多选模式",()=>EnterBatch(CurrentScope(),seed,"多选 · 当前筛选结果",false));
  recordMenu.Items.Add(new ToolStripSeparator());
 }
 Form Dialog(string title,int h){
  return new Form{Text=title,StartPosition=FormStartPosition.CenterParent,ClientSize=new Size(430,h),
   FormBorderStyle=FormBorderStyle.FixedDialog,BackColor=Color.White,Font=Face(14),MaximizeBox=false,MinimizeBox=false,ShowInTaskbar=false};
 }
 void DialogButtons(Form w,string yes){
  int y=w.ClientSize.Height-58;
  var cancel=B(w,"取消",185,y,94,()=>w.DialogResult=DialogResult.Cancel);
  w.CancelButton=cancel;B(w,yes,291,y,116,()=>w.DialogResult=DialogResult.OK,true);
 }
 void CustomTime(List<Item> all,Item seed,DateTime t){
  using(var w=Dialog("选择同一来源的图片",204)){
   Func<string,int,DateTime,DateTimePicker> field=(name,y,v)=>{
    L(w,name,22,y,72,30);
    return Add(w,new DateTimePicker{Value=v,Format=DateTimePickerFormat.Custom,CustomFormat="yyyy-MM-dd   HH:mm:ss"},98,y,306,30);
   };
   var from=field("开始",24,t.AddMinutes(-5));var to=field("结束",72,t.AddMinutes(5));
   L(w,"按记录时间，包含起止时刻，仅限当前筛选结果。",22,109,390,26,12);
   DialogButtons(w,"选择图片");
   if(w.ShowDialog(this)==DialogResult.OK){
    if(from.Value>to.Value)throw new IOException("开始时间不能晚于结束时间");
    EnterBatch(BatchKey.Similar(all,seed,from.Value,to.Value),seed,"同来源图片 · 自定义时间",true);
   }
  }
 }
 void MoreBatch(){
  var menu=new ContextMenuStrip{ShowImageMargin=false,Font=list.Font};
  menu.Closed+=delegate{BeginInvoke(new Action(menu.Dispose));};
  {
   Action<string,Action> add=(name,click)=>menu.Items.Add(name,null,delegate{Guard(click);});
   add("复制所选内容",CopyBatch);add("另存到文件夹…",ExportBatch);
   if(!inBin){add("标为已读",()=>RunBatch("read"));add("添加标签…",()=>RunBatch("tags"));}
   menu.Show(bulkMore,new Point(0,0),ToolStripDropDownDirection.AboveRight);

  }
 }
 void DeleteBatch(){
  if(!Multi||busy||picked.Count==0)return;
  var items=CheckedRows();
  int protect=items.Count(Protected),draft=items.Count(m=>drafts.ContainsKey(m.id));
  int pending=items.Count(m=>m.origin=="W"&&m.peer!=""&&(m.ack==0||m.name!=""&&m.ack!=2));
  string text="已选 "+items.Count+" 条   ·   附件 "+Units(items.Sum(m=>m.bytes))+
   "\n仅处理电脑资料库副本，手机已有内容保留。"+
   (protect>0?"\n包含 "+protect+" 条收藏或置顶记录。":"")+
   (pending>0?"\n其中 "+pending+" 条可能还没完整传到手机。":"")+
   (draft>0?"\n将丢弃 "+draft+" 条未保存的备注或标签。":"");
  bool permanent=inBin;
  if(!inBin){
   using(var w=Dialog("批量删除",322)){
    L(w,text,24,12,382,146,14,true);
    Add(w,new RadioButton{Text="移入回收站，可恢复，暂不释放空间",Checked=true},24,166,380,34);
    var purge=Add(w,new RadioButton{Text="彻底删除电脑副本，立即释放空间",ForeColor=Color.Firebrick},24,206,380,34);
    DialogButtons(w,"继续");
    if(w.ShowDialog(this)!=DialogResult.OK)return;
    permanent=purge.Checked;
   }
  }
  if(permanent&&MessageBox.Show(this,text+"\n\n彻底删除后无法恢复。确定继续？","确认彻底删除",MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
  RunBatch(permanent?"purge":"trash");
 }
 async void RunBatch(string action){
  if(!Multi||busy||picked.Count==0)return;
  var items=CheckedRows();bool bin=inBin;string label="";
  if(action=="tags"){
   if(items.Any(m=>drafts.ContainsKey(m.id))){Say("请先保存所选记录中的草稿，再批量添加标签");return;}
   using(var w=Dialog("批量添加标签",162)){
    L(w,"用空格分隔，保留每条记录原有的标签",22,10,390,30);
    var editor=Field(w,22,44,384,41,"输入标签",false);editor.MaxLength=1024;
    DialogButtons(w,"添加");
    if(w.ShowDialog(this)!=DialogResult.OK||(label=editor.Text.Trim())=="")return;
   }
  }
  string result=action=="trash"?"已移入回收站":action=="restore"?"已恢复":action=="star"?"已收藏":action=="tags"?"已添加标签":"已标为已读";
  busy=true;Enabled=false;Say("正在处理 "+items.Count+" 条记录…");
  try{
   await Task.Run(delegate{
    if(action=="purge"){
     string error;int done=db.PurgeBatch(items,bin,out error);
     result="已彻底删除 "+done+" 条"+(done==items.Count?"":"，另有 "+(items.Count-done)+" 条保留在回收站。"+error);
    }else{db.ApplyBatch(items,action,label);result+=" "+items.Count+" 条";}
   });
   if(action=="trash"||action=="purge")foreach(var m in items){drafts.Remove(m.id);ForgetTile(m.id);}
   Badging();EndBatch(true);Say(result);
  }catch(Exception ex){MessageBox.Show(this,ex.Message,"批量操作未完成");}
  finally{busy=false;Enabled=true;list.Focus();}
 }
 void CopyBatch(){
  if(!Multi||picked.Count==0)return;
  var items=CheckedRows();
  if(items.Any(m=>m.name=="")&&items.Any(m=>m.name!="")){Say("请分开复制文字和附件，或用「另存到文件夹」导出全部");return;}
  var data=items.Select(m=>db.Find(m.id)).ToArray();
  if(data[0].name=="")Clipboard.SetText(String.Join("\r\n\r\n",data.Select(m=>m.body)));
  else{
   var paths=new System.Collections.Specialized.StringCollection();
   foreach(var m in data){if(!File.Exists(m.path))throw new IOException("找不到附件 "+m.name);paths.Add(m.path);}
   Clipboard.SetFileDropList(paths);
  }
  Say("已复制 "+items.Count+" 条");
 }
 internal static void ExportOne(Item m,string folder){
  string name=m.name==""?"随手记-"+m.stamp.Replace(":","-")+".txt":Path.GetFileName(m.path);
  string dest=Path.Combine(folder,name);
  int n=1;
  while(File.Exists(dest)||Directory.Exists(dest))
   dest=Path.Combine(folder,Path.GetFileNameWithoutExtension(name)+" ("+(++n)+")"+Path.GetExtension(name));
  if(m.name!="")File.Copy(m.path,dest,false);
  else using(var stream=new FileStream(dest,FileMode.CreateNew,FileAccess.Write))using(var w=new StreamWriter(stream))w.Write(m.body);
 }
 async void ExportBatch(){
  if(!Multi||busy||picked.Count==0)return;
  using(var dlg=new FolderBrowserDialog{Description="选择导出位置。遇到同名文件将自动编号。"}){
   if(dlg.ShowDialog(this)!=DialogResult.OK)return;
   var items=CheckedRows();string folder=dlg.SelectedPath;int done=0;string error="";
   busy=true;Enabled=false;Say("正在导出…");
   try{
    await Task.Run(delegate{
     foreach(var m in items)try{ExportOne(db.Find(m.id),folder);done++;}catch(Exception ex){if(error=="")error=ex.Message;}
    });
    Say("已导出 "+done+" / "+items.Count+" 条   "+error);
   }finally{busy=false;Enabled=true;}
  }
 }
}

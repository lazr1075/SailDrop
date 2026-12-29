using System;
using System.IO;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;

class Item {
 public string id,stamp,origin,name="",body="",note="",tags="",peer="",path="",kind,arrival;
 public long bytes,seq,rev;
 public int mode,star,pin,ack;
 public string[] Fields(){return new[]{id,stamp,origin,name,body,bytes.ToString(),mode.ToString(),note,tags,star.ToString(),pin.ToString(),rev.ToString()};}
 public static Item Parse(string[] f){
  DateTime dt;
  if(!Regex.IsMatch(f[0],@"\A[a-f0-9]{32}\z")||!DateTime.TryParseExact(f[1],"yyyy-MM-dd HH:mm:ss",CultureInfo.InvariantCulture,DateTimeStyles.None,out dt)||
   !new[]{"A","W"}.Contains(f[2])||f[3].Length>240||f[4].Length>60000||f[7].Length>4096||f[8].Length>1024||f.Any(x=>x.Contains("\0")))throw new InvalidDataException();
  var a=new Item{id=f[0],stamp=f[1],origin=f[2],name=f[3],body=f[4],bytes=long.Parse(f[5]),mode=int.Parse(f[6]),note=f[7],tags=f[8],star=int.Parse(f[9]),pin=int.Parse(f[10]),rev=long.Parse(f[11])};
  if(a.bytes<0||a.bytes>Library.Limit||a.mode<0||a.mode>2||a.star<0||a.star>1||a.pin<0||a.pin>1||a.rev<0||a.rev>9999999999L||a.name==""&&(a.bytes!=0||String.IsNullOrWhiteSpace(a.body)))throw new InvalidDataException();
  return a;
 }
 public string Category(){
  if(name=="")return Regex.IsMatch(body,@"https?://",RegexOptions.IgnoreCase)?"链接":"文字";
  string e=Path.GetExtension(name).ToLowerInvariant();
  if(Regex.IsMatch(e,@"^\.(jpe?g|png|bmp|webp|gif|avif|heic|heif|tiff?)$"))return "图片";
  if(Regex.IsMatch(e,@"^\.(mp4|mov|webm|mkv|avi)$"))return "视频";
  if(Regex.IsMatch(e,@"^\.(mp3|wav|m4a|ogg|flac|aac|opus|amr)$"))return "音频";
  if(Regex.IsMatch(e,@"^\.(zip|7z|rar|gz)$"))return "压缩包";
  if(Regex.IsMatch(e,@"^\.(pdf|docx?|pptx?|xlsx?|md|csv|txt|epub|ofd|rtf)$"))return "文档";
  return "其他";
 }
 public string Title{get{return name!=""?name:body.Split('\n')[0].Trim();}}
 public string Summary{get{return Title;}}
 public string State(string link){return peer==""?"仅本机":peer!=link?"旧配对":ack==0?"待同步":name==""||ack==2?"已同步":"手机已收卡片";}
 public Parcel Data(){return name==""?new Parcel{Text=body}:new Parcel{Files=new[]{path},Folder=Path.GetDirectoryName(path)};}
}

partial class Library:IDisposable{
 const string dll="winsqlite3.dll";
 [DllImport(dll,CallingConvention=CallingConvention.Cdecl)] static extern int sqlite3_open16([MarshalAs(UnmanagedType.LPWStr)]string file,out IntPtr db);
 [DllImport(dll,CallingConvention=CallingConvention.Cdecl)] static extern int sqlite3_close(IntPtr db);
 [DllImport(dll,CallingConvention=CallingConvention.Cdecl)] static extern int sqlite3_prepare16_v2(IntPtr db,[MarshalAs(UnmanagedType.LPWStr)]string sql,int len,out IntPtr st,IntPtr tail);
 [DllImport(dll,CallingConvention=CallingConvention.Cdecl)] static extern int sqlite3_step(IntPtr st);
 [DllImport(dll,CallingConvention=CallingConvention.Cdecl)] static extern int sqlite3_finalize(IntPtr st);
 [DllImport(dll,CallingConvention=CallingConvention.Cdecl)] static extern IntPtr sqlite3_column_text16(IntPtr st,int i);
 [DllImport(dll,CallingConvention=CallingConvention.Cdecl)] static extern int sqlite3_column_count(IntPtr st);
 [DllImport(dll,CallingConvention=CallingConvention.Cdecl)] static extern IntPtr sqlite3_errmsg16(IntPtr db);
 IntPtr db;
 public const long Limit=268435456;
 public string Root;
 public static string Now(){return DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss",CultureInfo.InvariantCulture);}
 public static string Q(string s){if(s==null||s.Contains("\0"))throw new InvalidDataException();return "'"+s.Replace("'","''")+"'";}
 public Library(string root){
  Root=root;Directory.CreateDirectory(root);
  if(sqlite3_open16(Path.Combine(root,"library.db"),out db)!=0)throw new IOException("资料库无法打开");
  Sql("PRAGMA journal_mode=WAL");
  Sql("CREATE TABLE IF NOT EXISTS messages(seq INTEGER PRIMARY KEY AUTOINCREMENT,id TEXT UNIQUE,stamp TEXT,origin TEXT,name TEXT,body TEXT,bytes INTEGER,mode INTEGER,note TEXT,tags TEXT,star INTEGER,pin INTEGER,rev INTEGER,peer TEXT,path TEXT,kind TEXT,arrival TEXT,ack INTEGER)");
  Sql("CREATE INDEX IF NOT EXISTS feed ON messages(pin DESC,stamp DESC,seq DESC)");
  Sql("CREATE INDEX IF NOT EXISTS events ON messages(peer,seq)");
  Sql("CREATE TABLE IF NOT EXISTS unread(id TEXT PRIMARY KEY)");
  Sql("CREATE TABLE IF NOT EXISTS trash(id TEXT PRIMARY KEY,removed TEXT NOT NULL)");
  Sql("CREATE TABLE IF NOT EXISTS discarded(id TEXT PRIMARY KEY)");
  Sql("CREATE TABLE IF NOT EXISTS imports(path TEXT PRIMARY KEY,id TEXT)");
 }
 public HashSet<string> Unread(){return new HashSet<string>(Sql("SELECT id FROM unread").Select(x=>x[0]));}
 public void Read(string id){Sql("DELETE FROM unread WHERE id="+Q(id));}
 public void ReadAll(){Sql("DELETE FROM unread");}
 public void Incoming(Item m){
  lock(this){
   Sql("BEGIN IMMEDIATE");
   try{
    Save(m);
    Sql("INSERT OR IGNORE INTO unread VALUES("+Q(m.id)+")");
    Sql("COMMIT");
   }catch{Sql("ROLLBACK");throw;}
  }
 }
 public bool Imported(string path){return Sql("SELECT id FROM imports WHERE path="+Q(path)).Count>0;}
 public void Remember(string path,string id){Sql("INSERT OR REPLACE INTO imports VALUES("+Q(path)+","+Q(id)+")");}
 public void Dispose(){lock(this){sqlite3_close(db);db=IntPtr.Zero;}}
 List<string[]> Sql(string sql){
  lock(this){
   if(db==IntPtr.Zero)throw new ObjectDisposedException("资料库");
   IntPtr st;
   if(sqlite3_prepare16_v2(db,sql,-1,out st,IntPtr.Zero)!=0)throw new IOException(Marshal.PtrToStringUni(sqlite3_errmsg16(db)));
   try{
    var rows=new List<string[]>();int r;
    while((r=sqlite3_step(st))==100){
     string[] row=new string[sqlite3_column_count(st)];
     for(int i=0;i<row.Length;i++)row[i]=Marshal.PtrToStringUni(sqlite3_column_text16(st,i))??"";
     rows.Add(row);
    }
    if(r!=101)throw new IOException(Marshal.PtrToStringUni(sqlite3_errmsg16(db)));return rows;
   }finally{sqlite3_finalize(st);}
  }
 }
 List<Item> Query(string suffix){
  return Sql("SELECT * FROM messages WHERE "+suffix).Select(f=>{
   Item m=Item.Parse(f.Skip(1).Take(12).ToArray());m.seq=long.Parse(f[0]);m.peer=f[13];m.path=f[14];m.kind=f[15];m.arrival=f[16];m.ack=int.Parse(f[17]);return m;
  }).ToList();
 }
 public Item Find(string id){return Query("id="+Q(id)).FirstOrDefault();}
 const string Active="id NOT IN (SELECT id FROM trash)";
 public long Count(bool bin=false){return long.Parse(Sql("SELECT count(*) FROM messages WHERE "+(bin?"id IN (SELECT id FROM trash)":Active))[0][0]);}
 public bool InTrash(string id){return Sql("SELECT 1 FROM trash WHERE id="+Q(id)).Count>0;}
 public bool Discarded(string id){return Sql("SELECT 1 FROM discarded WHERE id="+Q(id)).Count>0;}
 void Change(Action update){
  lock(this){
   Sql("BEGIN IMMEDIATE");
   try{update();Sql("COMMIT");}catch{Sql("ROLLBACK");throw;}
  }
 }
 public void Trash(string id){
  Change(delegate{
   if(Find(id)==null||InTrash(id))throw new IOException("记录已变动，请刷新列表。");
   Sql("INSERT INTO trash VALUES("+Q(id)+","+Q(Now())+")");Read(id);
  });
 }
 public void Restore(string id){
  Change(delegate{
   var m=Find(id);
   if(m==null||!InTrash(id))throw new IOException("记录已不在回收站。");
   Sql("DELETE FROM trash WHERE id="+Q(id));
   // Requeue under a fresh sequence so the phone can pick up skipped records.
   Save(m);
  });
 }
 void RemoveOwnedFile(Item m){
  if(String.IsNullOrEmpty(m.path))return;
  string dir=Path.GetFullPath(Path.Combine(Root,"Files",m.stamp.Substring(0,10),m.Category(),m.id));
  string file=Path.GetFullPath(m.path);
  if(!String.Equals(Path.GetDirectoryName(file),dir,StringComparison.OrdinalIgnoreCase)
     ||Path.GetFileName(file).Contains(":"))throw new IOException("附件不在此记录的专属目录，已取消删除。");
  try{
   string walk=file;
   for(int i=0;i<6;i++){
    if((File.GetAttributes(walk)&FileAttributes.ReparsePoint)!=0)throw new IOException("不能通过链接删除附件。");
    walk=Path.GetDirectoryName(walk);
   }
   File.Delete(file);
  }catch(FileNotFoundException){}catch(DirectoryNotFoundException){}
 }
 public void Purge(string id){
  Change(delegate{
   var m=Find(id);
   if(m==null||!InTrash(id))throw new IOException("请先移入回收站。");
   if(m.peer!="")Sql("INSERT OR IGNORE INTO discarded VALUES("+Q(id)+")");
   Read(id);
   Sql("DELETE FROM messages WHERE id="+Q(id));
   Sql("DELETE FROM trash WHERE id="+Q(id));
   Sql("DELETE FROM imports WHERE id="+Q(id));
   RemoveOwnedFile(m);
  });
 }
 public bool Duplicate(Item m){
  if(m.path==""||m.bytes==0)return false;
  var candidates=Sql("SELECT path FROM messages WHERE bytes="+m.bytes+" AND id<>"+Q(m.id)+" LIMIT 64");
  if(candidates.Count==0)return false;
  try{
   using(var h=System.Security.Cryptography.SHA256.Create()){
    byte[] current;using(var s=File.OpenRead(m.path))current=h.ComputeHash(s);
    foreach(var row in candidates)if(File.Exists(row[0]))using(var s=File.OpenRead(row[0]))if(h.ComputeHash(s).SequenceEqual(current))return true;
   }
  }catch(IOException){}
  return false;
 }
 public Item Next(string peer,long after){return peer==""?null:Query(Active+" AND peer="+Q(peer)+" AND seq>"+after+" ORDER BY seq LIMIT 1").FirstOrDefault();}
 public void Ack(string peer,long until){Sql("UPDATE messages SET ack=CASE WHEN name='' OR origin='A' THEN 2 ELSE 1 END WHERE peer="+Q(peer)+" AND seq<="+until+" AND ack=0 AND "+Active);}
 public void Downloaded(string peer,string id){Sql("UPDATE messages SET ack=2 WHERE peer="+Q(peer)+" AND id="+Q(id));}
 static string Where(string term,string from,string to,string type,string source,bool star,bool unread,bool bin,bool onlyPin){
  string q=unread?"id IN (SELECT id FROM unread)":"1=1";
  q+=" AND "+(bin?"id IN (SELECT id FROM trash)":Active);
  if(onlyPin)q+=" AND pin=1";
  if(from!="")q+=" AND stamp>="+Q(from);
  if(to!="")q+=" AND stamp<"+Q(to);
  if(type!="全部")q+=" AND kind="+Q(type);
  if(source!="")q+=" AND origin="+Q(source);
  if(star)q+=" AND star=1";
  foreach(var t in term.Split(new[]{' '},StringSplitOptions.RemoveEmptyEntries).Take(12))q+=" AND instr(lower(body||' '||name||' '||tags||' '||note),lower("+Q(t)+"))>0";
  return q;
 }
 static string Order(bool fresh,bool bin){
  return " ORDER BY "+(bin?"(SELECT removed FROM trash WHERE trash.id=messages.id)":"pin DESC,"+(fresh?"arrival":"stamp"))+" DESC,seq DESC";
 }
 public List<Item> Search(string term,string from,string to,string type,string source,bool star,int skip,bool fresh,bool unread=false,bool bin=false,bool onlyPin=false){
  return Query(Where(term,from,to,type,source,star,unread,bin,onlyPin)+Order(fresh,bin)+" LIMIT 41 OFFSET "+skip);
 }
 public class Page{
  public int Total,Offset,Pins;
  public List<Item> Rows;
 }
 public Page ReadPage(string term,string from,string to,string type,string source,bool star,int offset,bool fresh,bool unread,bool bin,bool onlyPin,string target){
  string q=Where(term,from,to,type,source,star,unread,bin,onlyPin);
  lock(this){
   var p=new Page();
   p.Total=int.Parse(Sql("SELECT count(*) FROM messages WHERE "+q)[0][0]);
   p.Pins=int.Parse(Sql("SELECT count(*) FROM messages WHERE pin=1 AND "+Active)[0][0]);
   p.Offset=Math.Max(0,Math.Min(offset,((p.Total-1)/40)*40));
   // A pin change or incoming record can move the current item to another page.
   if(!bin&&!String.IsNullOrEmpty(target)&&p.Total>40){
    string time=fresh?"arrival":"stamp";
    var location=Sql("SELECT pin,"+time+",seq FROM messages WHERE id="+Q(target)+" AND "+q);
    if(location.Count>0){
     var t=location[0];
     string ahead="(pin>"+t[0]+" OR (pin="+t[0]+" AND ("+time+">"+Q(t[1])+" OR ("+time+"="+Q(t[1])+" AND seq>"+t[2]+"))))";
     int rank=int.Parse(Sql("SELECT count(*) FROM messages WHERE "+ahead+" AND "+q)[0][0]);
     p.Offset=rank/40*40;
    }
   }
   p.Rows=Query(q+Order(fresh,bin)+" LIMIT 40 OFFSET "+p.Offset);
   return p;
  }
 }
 public void Save(Item m){
  if(Discarded(m.id))throw new IOException("该记录已从电脑删除。");
  var f=m.Fields();Item.Parse(f);
  m.kind=m.Category();if(m.arrival==null)m.arrival=Now();
  Sql("INSERT OR REPLACE INTO messages VALUES(NULL,"+String.Join(",",f.Concat(new[]{m.peer,m.path,m.kind,m.arrival,m.ack.ToString()}).Select(Q))+")");
 }
 public Item Create(string body,string source,int mode,string peer,string note,string tags,string stamp=null,string recordId=null){
  string id=recordId??Guid.NewGuid().ToString("N");
  Item m=new Item{id=id,origin="W",body=body,mode=mode,peer=mode==0?"":peer,stamp=stamp??Now(),note=note,tags=tags};
  if(mode!=0&&peer=="")throw new IOException("请先配对，或选择仅存本机");
  if(source!=""){
   var f=new FileInfo(source);if(f.Length>Limit)throw new IOException("单个文件超过 256 MB");
   m.bytes=f.Length;m.name=Receiver.Safe(f.Name,0);m.path=Target(m);File.Copy(source,m.path,false);
  }
  Save(m);return m;
 }
 public string Target(Item m){
  string dir=Path.Combine(Root,"Files",m.stamp.Substring(0,10),m.Category(),m.id);
  Directory.CreateDirectory(dir);return Path.Combine(dir,Receiver.Safe(m.name,0));
 }
 public void Edit(Item m){
  lock(this){
   var old=Find(m.id);
   if(old==null||old.rev!=m.rev)throw new IOException("内容刚刚更新，请重新打开");
   m.rev++;m.ack=0;Save(m);
  }
 }
}

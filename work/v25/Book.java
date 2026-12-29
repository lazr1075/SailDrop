package local.saildrop.two;
import android.content.*;
import android.database.*;
import android.database.sqlite.*;
import java.util.*;
import java.text.*;
import java.io.*;
import java.security.*;
import java.util.concurrent.atomic.AtomicBoolean;

final class Book implements Wire.Store{
 static SQLiteDatabase db;
 static final AtomicBoolean running=new AtomicBoolean();
 final SharedPreferences prefs;
 final Context context;
 final File dir;final String peer,key,ip,pin;
 static String now(){return new SimpleDateFormat("yyyy-MM-dd HH:mm:ss",Locale.US).format(new Date());}
 Book(Context ctx){
  context=ctx; prefs=ctx.getSharedPreferences("pair",0);dir=ctx.getFilesDir();
  key=prefs.getString("key","");ip=prefs.getString("ip","");pin=prefs.getString("pin","");
  try{peer=key.isEmpty()?"":Wire.hex(MessageDigest.getInstance("SHA-256").digest(key.getBytes("UTF-8")));}catch(Exception e){throw new RuntimeException(e);}
  synchronized(Book.class){
   if(db==null){
    db=ctx.openOrCreateDatabase("SailDrop2.db",0,null);
    db.execSQL("CREATE TABLE IF NOT EXISTS msg(id TEXT PRIMARY KEY,stamp TEXT,origin TEXT,name TEXT,body TEXT,bytes INTEGER,mode INTEGER,note TEXT,tags TEXT,star INTEGER,pin INTEGER,rev INTEGER,peer TEXT,dirty INTEGER,kind TEXT,want INTEGER,got INTEGER,arrival TEXT,thumb INTEGER)");
    db.execSQL("CREATE INDEX IF NOT EXISTS feed ON msg(pin DESC,stamp DESC)");
    db.execSQL("CREATE INDEX IF NOT EXISTS outbox ON msg(peer,dirty)");
    db.execSQL("CREATE TABLE IF NOT EXISTS progress(peer TEXT PRIMARY KEY,pos TEXT)");
   }
  }
 }
 static String kind(String[] m){
  if(m[3].isEmpty())return m[4].toLowerCase(Locale.US).matches("(?s).*https?://.*")?"链接":"文字";
  String e=m[3].substring(m[3].lastIndexOf('.')+1).toLowerCase(Locale.US);
  if(e.matches("png|bmp|jpe?g|webp|avif|heic|heif|gif|tiff?"))return "图片";
  if(e.matches("mp4|mov|webm|mkv|avi"))return "视频";
  if(e.matches("mp3|wav|m4a|ogg|flac|aac|opus|amr"))return "音频";
  if(e.matches("zip|7z|rar|gz"))return "压缩包";
  if(e.matches("pdf|docx?|pptx?|xlsx?|md|csv|txt|epub|ofd|rtf"))return "文档";
  return "其他";
 }
 List<String[]> rows(String sql,String... args){
  List<String[]> list=new ArrayList<>();
  try(Cursor c=db.rawQuery(sql,args)){
   while(c.moveToNext()){
    String[] f=new String[c.getColumnCount()];for(int i=0;i<f.length;i++)f[i]=c.getString(i);
    list.add(f);
   }
  }return list;
 }
 String[] one(String id){List<String[]> r=rows("SELECT * FROM msg WHERE id=?",id);return r.isEmpty()?null:r.get(0);}
 public File file(String id,boolean thumb){if(!id.matches("[a-f0-9]{32}"))throw new IllegalArgumentException();return new File(dir,id+(thumb?".jpg":".data"));}
 void create(String text,String note,String tags,int mode,List<Wire.Source> files)throws Exception{
  if(mode!=0&&peer.isEmpty())throw new IOException("请先连接电脑");
  if(text.length()>60000||note.length()>4096||tags.length()>1024||text.contains("\0")||note.contains("\0")||tags.contains("\0"))throw new IOException("文字过长或有非法字符");
  ArrayList<File> created=new ArrayList<>();
  List<String[]> batch=new ArrayList<>();
  // UUIDv8 layout shared with Windows. One persisted group per share, even offline.
  if(files.size()>100)throw new IOException("每批最多 100 个文件");
  String seed=UUID.randomUUID().toString().replace("-","");
  String prefix=seed.substring(0,12)+"8"+seed.substring(13,25)+"b25";
  boolean ok=false;
  try{
   long total=0;
   for(int j=0;j<Math.max(1,files.size());j++){
    String id=files.isEmpty()?seed:prefix+String.format(Locale.US,"%04x",j),name="";long count=0;
    if(!files.isEmpty()){
     Wire.Source src=files.get(j);name=src.name();File f=file(id,false);created.add(f);
     try(InputStream in=src.open();FileOutputStream out=new FileOutputStream(f)){
      if(in==null)throw new IOException("无法读取文件");
      byte[] buf=new byte[65536];int n;while((n=in.read(buf))>=0){
       total+=n;count+=n;if(total>Wire.LIMIT)throw new IOException("每批最多 256 MB");
       out.write(buf,0,n);
      }
      out.getFD().sync();
     }
    }
    String[] m={id,now(),"A",name,text,""+count,""+mode,note,tags,"0","0","0",mode==0?"":peer,mode==0?"0":"1","","0","1",now(),"1"};
    m[14]=kind(m);batch.add(m);
   }
   db.beginTransaction();
   try{for(String[] m:batch)insert(m);db.setTransactionSuccessful();}finally{db.endTransaction();}
   ok=true;
  }finally{if(!ok)for(File f:created)f.delete();}
 }
 void insert(String[] m){db.execSQL("INSERT OR REPLACE INTO msg VALUES(?,?,?,?,?,?,?,?,?,?,?,?,?,?,?,?,?,?,?)",m);}
 void edit(String[] m,String note,String tags,boolean star,boolean pin){
  if(note.length()>4096||tags.length()>1024||note.contains("\0")||tags.contains("\0"))throw new IllegalArgumentException("备注或标签太长");
  db.execSQL("UPDATE msg SET note=?,tags=?,star=?,pin=?,rev=rev+1,dirty=CASE WHEN peer='' THEN 0 ELSE 1 END WHERE id=?",new Object[]{note,tags,star?1:0,pin?1:0,m[0]});
 }
 public void tail(String addr){if(Wire.valid(addr)&&addr.startsWith("100.")&&prefs.getBoolean("remote",true)&&key.equals(prefs.getString("key","")))prefs.edit().putString("tail",addr).apply();}
 boolean needsMore;
 public void more(boolean value){needsMore=value;}
 public List<String[]> pending(){return rows("SELECT * FROM msg WHERE peer=? AND dirty=1 ORDER BY rowid LIMIT 100",peer);}
 public void sent(String[] m){db.execSQL("UPDATE msg SET dirty=0 WHERE id=? AND rev=?",new Object[]{m[0],m[11]});}
 public String cursor(){List<String[]> v=rows("SELECT pos FROM progress WHERE peer=?",peer);return v.isEmpty()?"0":v.get(0)[0];}
 public void receive(String[] m,String pos){
  db.beginTransaction();
  try{
   String[] old=one(m[0]);
   if(old==null||old[12].equals(peer)&&old[13].equals("0")&&Long.parseLong(m[11])>=Long.parseLong(old[11])){
    String[] row=Arrays.copyOf(m,19);row[12]=peer;row[13]="0";row[14]=kind(m);
    row[15]=old==null?(m[6].equals("2")&&!m[3].isEmpty()?"1":"0"):old[15];
    row[16]=old==null?(m[3].isEmpty()?"1":"0"):old[16];row[17]=old==null?now():old[17];
    row[18]=old==null?"0":old[18];insert(row);
   }
   db.execSQL("INSERT OR REPLACE INTO progress VALUES(?,?)",new Object[]{peer,pos});db.setTransactionSuccessful();
  }finally{db.endTransaction();}
 }
 public List<String> wanted(boolean thumb){
  List<String> ids=new ArrayList<>();
  for(String[] row:rows("SELECT id FROM msg WHERE peer=? AND got=0 AND "+(thumb?"kind='图片' AND thumb=0":"want=1")+" ORDER BY stamp DESC LIMIT 32",peer))ids.add(row[0]);
  return ids;
 }
 public void saved(String id,boolean thumb){db.execSQL("UPDATE msg SET "+(thumb?"thumb=1":"got=1,want=0")+" WHERE id=?",new Object[]{id});}
 String transfer(String addr,Discovery.Route route)throws Exception{
  if(!key.equals(prefs.getString("key","")))throw new IOException("配对已变更");
  Wire wire=new Wire();
  if(route!=null)wire.wifi=route.binder;
  wire.request(addr,pin,key,"",this);
  boolean remote=addr.startsWith("100.");
  if(!remote&&key.equals(prefs.getString("key","")))prefs.edit().putString("ip",addr).apply();
  boolean more=needsMore||!pending().isEmpty()||!wanted(false).isEmpty()||!wanted(true).isEmpty();
  return (more?"仍有待传内容":"已同步")+" · "+(remote?"异地":"局域网")+" · "+now().substring(11);
 }
 String sync()throws Exception{
  if(key.isEmpty())return "未配对";
  if(!running.compareAndSet(false,true))return "正在同步，请稍后刷新";
  try{
   String last=prefs.getString("ip",ip);
   List<Discovery.Route> routes=Lan.routes(context);
   Exception error=null;
   Discovery.Route direct=null;
   for(Discovery.Route route:routes)if(route.contains(last)){direct=route;break;}
   if(!last.isEmpty()&&(direct!=null||routes.isEmpty())){
    try{return transfer(last,direct);}catch(Exception ex){error=ex;}
   }
   for(Discovery.Route route:routes){
    try{
     String addr=Discovery.find(route,key);
     if(!addr.isEmpty())return transfer(addr,route);
    }catch(Exception ex){if(error==null)error=ex;}
   }
   String tail=prefs.getBoolean("remote",true)?prefs.getString("tail",""):"";
   if(tail.startsWith("100."))return transfer(tail,null);
   if(error!=null)throw error;
   throw new IOException("暂未发现电脑");
  }finally{running.set(false);}
 }
}

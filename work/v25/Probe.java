package local.saildrop.two;
import java.util.*;
import java.nio.file.*;
import java.io.*;
import java.net.*;
import javax.imageio.ImageIO;
import java.awt.image.BufferedImage;
import com.google.zxing.*;
import com.google.zxing.common.*;
class Probe{
 static void check(boolean ok)throws Exception{if(!ok)throw new Exception("mismatch");}
 static BufferedReader input=new BufferedReader(new InputStreamReader(System.in));
 static void phase(String msg)throws Exception{System.out.println(msg);System.out.flush();if(!"go".equals(input.readLine()))throw new Exception("no go");}
 public static void main(String[] args)throws Exception{
  List<String> pair=Files.readAllLines(Paths.get("active.txt"));
  BufferedImage image=ImageIO.read(new File("trial-code.png"));int w=image.getWidth(),h=image.getHeight();
  BinaryBitmap qr=new BinaryBitmap(new HybridBinarizer(new RGBLuminanceSource(w,h,image.getRGB(0,0,w,h,null,0,w))));
  String url;
  try{url=new MultiFormatReader().decode(qr).getText();}
  catch(NotFoundException e){url=new MultiFormatReader().decode(qr,Collections.singletonMap(DecodeHintType.PURE_BARCODE,Boolean.TRUE)).getText();}
  check(url.equals(pair.get(0)));
  String pin=pair.get(1),ip="127.0.0.1";
  String page=new String(new URL(url).openStream().readAllBytes(),"UTF-8");
  check(page.contains(pin)&&page.contains("saildrop2://pair")&&page.contains("SailDrop-V2.5.apk"));
  check(Arrays.equals(new URL(url+"/SailDrop-V2.5.apk").openStream().readAllBytes(),Files.readAllBytes(Paths.get("../../outputs/SailDrop-V2.5/SailDrop-V2.5.apk"))));
  check(Wire.valid("100.64.0.2")&&Wire.valid("100.127.255.254")&&!Wire.valid("100.128.0.8")&&!Wire.valid("8.8.8.8"));
  try{new Wire().request(ip,"0123456789abcdef","PAIR","234567",null);throw new Exception("pin accepted");}catch(javax.net.ssl.SSLException ok){}
  String key=new Wire().request(ip,pin,"PAIR","234567",null).substring(4);
  try{new Wire().request(ip,pin,"wrong","",null);throw new Exception("key accepted");}catch(IOException good){}
  Context ctx=new Context();ctx.dir=new File(pair.get(2));ctx.p.putString("ip",ip).putString("pin",pin).putString("key",key);
  Book b=new Book(ctx);
  b.create("本地","","",0,Collections.emptyList());
  b.create("手机灵感 📷","笔记","标签",1,Collections.emptyList());
  b.create("手机图片","","",1,Arrays.asList(new Wire.Source(){public InputStream open()throws Exception{return new FileInputStream("../photo.jpg");}public String name(){return "📷图片.jpg";}public void progress(long n){}}));
  check(b.pending().size()==2);Book.db.c.close();Book.db=null;b=new Book(ctx);check(b.pending().size()==2);
  Discovery.Route route=Lan.routes(ctx).get(0);
  check(Discovery.find(route,"another-device").isEmpty());
  String nonce="1234567890abcdef1234567890abcdef",head="SD21!"+nonce;
  String sample=head+Discovery.tag(key,head+"@"+ip);
  check(Discovery.matches(key,nonce,ip,sample));
  check(!Discovery.matches(key,nonce,"127.0.0.2",sample));
  check(!Discovery.matches(key,nonce.replace('a','f'),ip,sample));
  check(!Discovery.matches("another-device",nonce,ip,sample));
  Discovery.Route school=new Discovery.Route(InetAddress.getByName("10.13.15.100"),22,new Lan.Binder());
  check(school.broadcast.getHostAddress().equals("10.13.15.255")&&school.contains("10.13.12.1")&&!school.contains("10.13.16.1"));
  phase("paired");
  try{b.sync();throw new AssertionError("offline transfer");}catch(IOException expected){}
  check(b.pending().size()==2&&ip.equals(ctx.p.get("ip"))&&key.equals(ctx.p.get("key")));
  phase("retained");
  b.sync();
  check(b.rows("SELECT * FROM msg").size()==6&&b.pending().isEmpty());
  check(ctx.p.get("ip").equals("127.0.0.2")&&ctx.p.get("key").equals(key));
  b=new Book(ctx);
  String[] note=b.rows("SELECT * FROM msg WHERE origin='W' AND kind='链接'").get(0);
  b.edit(note,"来自安卓","图文",true,true);
  String[] pic=b.rows("SELECT * FROM msg WHERE origin='W' AND kind='图片'").get(0);
  check(b.file(pic[0],true).length()>100&&pic[16].equals("0"));
  String[] auto=b.rows("SELECT * FROM msg WHERE origin='W' AND mode=2").get(0);
  check(Files.mismatch(b.file(auto[0],false).toPath(),Paths.get("r8.jar"))==-1);
  Book.db.execSQL("UPDATE msg SET want=1 WHERE id=?",new Object[]{pic[0]});
  Book.db.execSQL("UPDATE msg SET dirty=1 WHERE origin='A' AND peer<>''");
  b.sync();
  check(Files.mismatch(b.file(pic[0],false).toPath(),Paths.get("../photo.jpg"))==-1);
  phase("received");
  b.sync();b.sync();check(b.rows("SELECT * FROM msg").size()==6);
  check(b.rows("SELECT * FROM msg WHERE note='电脑新备注'").size()==1);
  check(ctx.p.get("ip").equals("127.0.0.1")&&ctx.p.get("key").equals(key));
  phase("purge");
  String[] androidPic=b.rows("SELECT * FROM msg WHERE origin='A' AND kind='图片'").get(0);
  Book.db.execSQL("UPDATE msg SET dirty=1 WHERE id=?",new Object[]{androidPic[0]});
  b.sync();b.sync();
  check(b.pending().isEmpty()&&b.rows("SELECT * FROM msg").size()==6);
  check(Files.mismatch(b.file(androidPic[0],false).toPath(),Paths.get("../photo.jpg"))==-1);
  phase("start100");
  Wire.Source photo=new Wire.Source(){
   public InputStream open()throws Exception{return new FileInputStream("../photo.jpg");}
   public String name(){return "sample.jpg";}public void progress(long n){}
  };
  b.create("成批图片","","",1,Collections.nCopies(100,photo));
  check(b.pending().size()==100);b.sync();check(b.pending().isEmpty());
  System.out.println("finish");
 }
}

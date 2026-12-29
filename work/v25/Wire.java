package local.saildrop.two;
import java.io.*;
import java.net.*;
import javax.net.ssl.*;
import java.security.*;
import java.security.cert.*;
import java.util.*;
import java.util.concurrent.*;

final class Wire {
 static final int PORT=43828;
 static final long LIMIT=256L*1024*1024;
 static String hex(byte[] b){
  StringBuilder s=new StringBuilder();
  for(byte x:b)s.append(String.format(Locale.US,"%02x",x&255));
  return s.toString();
 }
 static boolean valid(String ip){
  if(!ip.matches("[0-9]{1,3}(\\.[0-9]{1,3}){3}"))return false;
  String[] a=ip.split("\\.");
  for(String x:a)if(Integer.parseInt(x)>255||!String.valueOf(Integer.parseInt(x)).equals(x))return false;
  return (a[0].equals("100")&&Integer.parseInt(a[1])>=64&&Integer.parseInt(a[1])<=127)||a[0].equals("10")||ip.startsWith("192.168.")||(a[0].equals("172")&&Integer.parseInt(a[1])>=16&&Integer.parseInt(a[1])<=31);
 }
 static void put(DataOutputStream out,String s)throws IOException{
  byte[] b=s.getBytes("UTF-8");out.writeInt(b.length);out.write(b);
 }
 static String get(DataInputStream in)throws IOException{
  int n=in.readInt();if(n<0||n>240000)throw new IOException("电脑返回的消息无法识别");
  byte[] b=new byte[n];in.readFully(b);return new String(b,"UTF-8");
 }
 interface Source{InputStream open()throws Exception;String name();void progress(long n);}
 String verified;
 Lan.Binder wifi;
 String request(String ip,final String fingerprint,String key,String text,Store book)throws Exception{
  if(!valid(ip)||!fingerprint.matches("[0-9a-f]{16}|[0-9a-f]{64}"))throw new IOException("请检查电脑地址和配对指纹");
  SSLContext ctx=SSLContext.getInstance("TLS");
  ctx.init(null,new TrustManager[]{new X509TrustManager(){
   public X509Certificate[] getAcceptedIssuers(){return new X509Certificate[0];}
   public void checkClientTrusted(X509Certificate[] chain,String a)throws CertificateException{throw new CertificateException();}
   public void checkServerTrusted(X509Certificate[] chain,String a)throws CertificateException{
    try{
     chain[0].checkValidity();
     String actual=hex(MessageDigest.getInstance("SHA-256").digest(chain[0].getEncoded()));
     if(!actual.startsWith(fingerprint))throw new CertificateException("电脑指纹不符");
     verified=actual;
    }catch(Exception e){throw new CertificateException(e);}
   }
  }},new SecureRandom());
  try(final Socket raw=new Socket(Proxy.NO_PROXY)){
   if(wifi!=null)wifi.bind(raw);
   raw.connect(new InetSocketAddress(ip,PORT),3000);
   raw.setSoTimeout(6000);
   final ScheduledExecutorService watch=Executors.newSingleThreadScheduledExecutor();
   watch.schedule(()->{try{raw.close();}catch(Exception ignored){}},300,TimeUnit.SECONDS);
   try(SSLSocket sock=(SSLSocket)ctx.getSocketFactory().createSocket(raw,ip,PORT,true)){
    sock.setEnabledProtocols(new String[]{"TLSv1.2"});sock.startHandshake();sock.setSoTimeout(65000);
    if(verified==null)throw new SSLHandshakeException("请重新配对");
    DataInputStream in=new DataInputStream(new BufferedInputStream(sock.getInputStream()));
    DataOutputStream out=new DataOutputStream(new BufferedOutputStream(sock.getOutputStream(),65536));
    put(out,"SailDrop/2");put(out,key);
    if(key.equals("PAIR")){
     put(out,text);out.flush();return get(in);
    }
    out.flush();String accepted=get(in);
    if(key.startsWith("TEST:"))return accepted;
    if(!accepted.equals("GO"))throw new IOException(accepted);
    book.tail(get(in));
    for(String[] m:book.pending()){
     put(out,"PUSH");
     for(int i=0;i<12;i++)put(out,m[i]);
     out.flush();
     String r=get(in);
     if(r.equals("FILE")){
      try(InputStream src=new FileInputStream(book.file(m[0],false))){
       copy(src,out,Long.parseLong(m[5]));out.flush();
      }
      r=get(in);
     }
     if(!r.equals("SAVED"))throw new IOException("电脑尚未保存，请重试");
     book.sent(m);
    }
    for(int i=0;i<=100;i++){
     put(out,"NEXT");put(out,book.cursor());out.flush();
     String pos=get(in);if(pos.equals("0")){book.more(false);break;}
     book.more(true);
     String[] m=new String[12];for(int j=0;j<12;j++)m[j]=get(in);
     if(!m[0].matches("[0-9a-f]{32}")||!m[1].matches("[0-9 :-]{19}")||Long.parseLong(m[5])>LIMIT)throw new IOException("无效的记录");
     book.receive(m,pos);
    }
    for(boolean thumb:new boolean[]{true,false})for(String id:book.wanted(thumb)){
     put(out,thumb?"THUMB":"FETCH");put(out,id);out.flush();
     long n=Long.parseLong(get(in));if(n<0)continue;
     if(n>(thumb?1000000:LIMIT))throw new IOException("附件太大");
     File dest=book.file(id,thumb);File tmp=new File(dest+".tmp");
     try{
      try(FileOutputStream f=new FileOutputStream(tmp)){copy(in,f,n);f.getFD().sync();}
      if(!tmp.renameTo(dest))throw new IOException("无法保存附件");
     }finally{tmp.delete();}
     if(!thumb){
      put(out,"GOT");put(out,id);out.flush();
      if(!"OK".equals(get(in)))throw new IOException("回执失败");
     }
     book.saved(id,thumb);
    }
    put(out,"END");out.flush();return "OK";
   }finally{watch.shutdownNow();}
  }
 }
 static void copy(InputStream src,OutputStream dest,long n)throws IOException{
  byte[] b=new byte[65536];
  while(n>0){int len=src.read(b,0,(int)Math.min(n,b.length));if(len<0)throw new EOFException();dest.write(b,0,len);n-=len;}
 }
 interface Store{
  void more(boolean value);
  void tail(String ip);List<String[]> pending();void sent(String[] m);
  String cursor();void receive(String[] m,String pos);List<String> wanted(boolean thumb);
  File file(String id,boolean thumb);void saved(String id,boolean thumb);
 }
}

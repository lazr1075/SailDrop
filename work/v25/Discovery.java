package local.saildrop.two;
import java.net.*;
import java.io.*;
import java.nio.charset.StandardCharsets;
import java.security.*;
import java.util.*;
import javax.crypto.Mac;
import javax.crypto.spec.SecretKeySpec;

// The phone sends two short UDP probes only when a saved address is unusable.
final class Discovery {
 static final class Route{
  final InetAddress local,broadcast;
  final int prefix;
  final Lan.Binder binder;
  Route(InetAddress ip,int bits,Lan.Binder binder)throws IOException{
   this.local=ip;this.prefix=bits;this.binder=binder;
   byte[] b=ip.getAddress();
   for(int i=bits;i<32;i++)b[i/8]|=(byte)(128>>(i%8));
   broadcast=InetAddress.getByAddress(b);
  }
  boolean contains(String ip){
   try{
    if(!Wire.valid(ip)||ip.startsWith("100."))return false;
    byte[] a=local.getAddress(),b=InetAddress.getByName(ip).getAddress();
    for(int i=0;i<prefix;i++)if(((a[i/8]^b[i/8])&(128>>(i%8)))!=0)return false;
    return true;
   }catch(Exception ex){return false;}
  }
 }
 static String tag(String key,String text)throws GeneralSecurityException{
  Mac h=Mac.getInstance("HmacSHA256");
  h.init(new SecretKeySpec(key.getBytes(StandardCharsets.US_ASCII),"HmacSHA256"));
  return Wire.hex(h.doFinal(text.getBytes(StandardCharsets.US_ASCII)));
 }
 static boolean matches(String key,String nonce,String ip,String value)throws GeneralSecurityException{
  String head="SD21!"+nonce;
  if(value.length()!=101||!value.startsWith(head))return false;
  return MessageDigest.isEqual(value.substring(37).getBytes(StandardCharsets.US_ASCII),
    tag(key,head+"@"+ip).getBytes(StandardCharsets.US_ASCII));
 }
 static String find(Route route,String key)throws Exception{
  byte[] random=new byte[16];new SecureRandom().nextBytes(random);
  String nonce=Wire.hex(random),head="SD21?"+nonce;
  byte[] packet=(head+tag(key,head)).getBytes(StandardCharsets.US_ASCII);
  try(DatagramSocket socket=new DatagramSocket(null)){
   route.binder.bind(socket);
   socket.setBroadcast(true);
   socket.bind(new InetSocketAddress(route.local,0));
   byte[] buf=new byte[102];
   for(int attempt=0;attempt<2;attempt++){
    for(InetAddress target:route.binder.targets(route.broadcast)){
     try{socket.send(new DatagramPacket(packet,packet.length,target,Wire.PORT));}catch(IOException ignored){}
    }
    long end=System.nanoTime()+650000000L;
    while(System.nanoTime()<end){
     socket.setSoTimeout((int)Math.max(1,(end-System.nanoTime())/1000000L));
     DatagramPacket response=new DatagramPacket(buf,buf.length);
     try{socket.receive(response);}catch(SocketTimeoutException done){break;}
     if(response.getLength()!=101||response.getPort()!=Wire.PORT)continue;
     String ip=response.getAddress().getHostAddress();
     if(route.contains(ip)&&matches(key,nonce,ip,new String(buf,0,101,StandardCharsets.US_ASCII)))return ip;
    }
   }
  }
  return "";
 }
}

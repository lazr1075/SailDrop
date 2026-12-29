package local.saildrop.two;
import android.content.Context;
import android.net.*;
import java.io.IOException;
import java.net.*;
import java.util.*;

final class Lan {
 static final class Binder{
  final Network network;
  Binder(Network network){this.network=network;}
  void bind(DatagramSocket s)throws IOException{network.bindSocket(s);}
  void bind(Socket s)throws IOException{network.bindSocket(s);}
  InetAddress[] targets(InetAddress broadcast)throws IOException{
   return new InetAddress[]{broadcast,InetAddress.getByName("255.255.255.255")};
  }
 }
 static List<Discovery.Route> routes(Context ctx){
  List<Discovery.Route> result=new ArrayList<>();
  try{
   ConnectivityManager cm=(ConnectivityManager)ctx.getSystemService(Context.CONNECTIVITY_SERVICE);
   for(Network n:cm.getAllNetworks()){
    NetworkCapabilities c=cm.getNetworkCapabilities(n);
    if(c==null||!c.hasTransport(NetworkCapabilities.TRANSPORT_WIFI)||!c.hasCapability(NetworkCapabilities.NET_CAPABILITY_NOT_VPN))continue;
    LinkProperties props=cm.getLinkProperties(n);
    if(props==null)continue;
    for(LinkAddress link:props.getLinkAddresses()){
     InetAddress a=link.getAddress();int bits=link.getPrefixLength();
     if(a instanceof Inet4Address&&a.isSiteLocalAddress()&&bits>=8&&bits<=30){
      result.add(new Discovery.Route(a,bits,new Binder(n)));break;
     }
    }
   }
  }catch(Exception ignored){}
  return result;
 }
}

package local.saildrop.two;
import java.net.*;
import java.io.*;
import java.util.*;

// Loopback only. Both addresses are local to this computer.
final class Lan{
 static final class Binder{
  void bind(DatagramSocket s){}
  void bind(Socket s){}
  InetAddress[] targets(InetAddress ignored)throws IOException{
   return new InetAddress[]{InetAddress.getByName("127.0.0.1"),InetAddress.getByName("127.0.0.2")};
  }
 }
 static List<Discovery.Route> routes(Context ctx){
  try{return Collections.singletonList(new Discovery.Route(InetAddress.getByName("127.0.0.1"),8,new Binder()));}
  catch(Exception ex){throw new AssertionError(ex);}
 }
}

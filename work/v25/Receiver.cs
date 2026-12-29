using System;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Net.Security;
using System.Net.NetworkInformation;
using System.Text;
using System.Linq;
using System.Collections.Generic;
using System.Threading;
using System.Security.Authentication;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Reflection;
using System.Text.RegularExpressions;

sealed class Parcel{
 public string Text;
 public string[] Files;
 public string Folder;
}
sealed class Receiver:IDisposable{
 public const int Port=43828;
 public static byte[] Resource(string name){
  using(Stream s=Assembly.GetExecutingAssembly().GetManifestResourceStream(name)){
   using(var m=new MemoryStream()){s.CopyTo(m);return m.ToArray();}
  }
 }
 public static string Hex(byte[] b){return BitConverter.ToString(b).Replace("-","").ToLowerInvariant();}
 static string RandomKey(){byte[] bytes=new byte[32];using(var rng=RandomNumberGenerator.Create())rng.GetBytes(bytes);return Hex(bytes);}
 static byte[] Protect(byte[] b){return ProtectedData.Protect(b,null,DataProtectionScope.CurrentUser);}
 static byte[] Unprotect(string path){return ProtectedData.Unprotect(File.ReadAllBytes(path),null,DataProtectionScope.CurrentUser);}
 static readonly UTF8Encoding Utf8=new UTF8Encoding(false,true);
 readonly X509Certificate2 cert;
 readonly string devicePath;
 public readonly string Root,Pin;
 public string Device {get{return auth==null?"":auth.Label;}}
 sealed class Identity{public string Token,Label;}
 volatile Identity auth;
 public Func<string,string,bool> Approve;
 public Library Db;
 public Action<Item,bool> Updated;
 public string TailIP="";
 public string Peer{get{var a=auth;if(a==null)return "";using(var sha=SHA256.Create())return Hex(sha.ComputeHash(Utf8.GetBytes(a.Token)));}}
 public static bool Tail(IPAddress ip){var b=ip.GetAddressBytes();return b.Length==4&&b[0]==100&&b[1]>=64&&b[1]<=127;}
 public static Net Overlay(){
  foreach(var n in NetworkInterface.GetAllNetworkInterfaces()){
   if(n.OperationalStatus!=OperationalStatus.Up||!(n.Name+" "+n.Description).ToLowerInvariant().Contains("tailscale"))continue;
   foreach(var a in n.GetIPProperties().UnicastAddresses)if(Tail(a.Address))
    return new Net{Ip=a.Address,Mask=a.IPv4Mask,Label=n.Name};
  }
  return null;
 }
 public Action<string> Notice;
 public Receiver(string storage,string root){
  Root=root;Directory.CreateDirectory(storage);
  devicePath=Path.Combine(storage,"device.dat");
  string p=Path.Combine(storage,"local.dat");
  if(!File.Exists(p)){
   using(var rsa=RSA.Create(2048)){
    var req=new CertificateRequest("CN=SailDrop",rsa,HashAlgorithmName.SHA256,RSASignaturePadding.Pkcs1);
    using(var x=req.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-2),DateTimeOffset.UtcNow.AddYears(10))){
     File.WriteAllBytes(p,Protect(x.Export(X509ContentType.Pfx,"")));
    }
   }
  }
  cert=new X509Certificate2(Unprotect(p),"",X509KeyStorageFlags.UserKeySet);
  using(var sha=SHA256.Create())Pin=Hex(sha.ComputeHash(cert.RawData));
  if(File.Exists(devicePath)){
   string[] a=Utf8.GetString(Unprotect(devicePath)).Split('\n');
   if(a.Length==2&&a[0].Length==64)auth=new Identity{Token=a[0],Label=a[1]};
  }
 }
 public void Forget(){if(File.Exists(devicePath))File.Delete(devicePath);auth=null;Refresh();}
 public static bool Private(IPAddress ip){
  byte[] b=ip.GetAddressBytes();return b.Length==4&&(b[0]==10||b[0]==192&&b[1]==168||b[0]==172&&b[1]>=16&&b[1]<32);
 }
 public class Net{
  public IPAddress Ip,Mask;public string Label;public int Rank;
  public override string ToString(){return Label+"   ·   "+Ip;}
  public bool Same(IPAddress addr){
   byte[] m=Mask.GetAddressBytes(),a=Ip.GetAddressBytes(),b=addr.GetAddressBytes();
   if(b.Length!=4)return false;
   for(int i=0;i<4;i++)if((a[i]&m[i])!=(b[i]&m[i]))return false;
   return Private(addr)||IPAddress.IsLoopback(addr)&&IPAddress.IsLoopback(Ip);
  }
 }
 public static Net[] Networks(){
  var nets=new List<Net>();
  NetworkInformationException problem=null;
  foreach(var n in NetworkInterface.GetAllNetworkInterfaces())try{
   if(n.OperationalStatus!=OperationalStatus.Up)continue;
   var p=n.GetIPProperties();
   foreach(var a in p.UnicastAddresses)if(Private(a.Address)&&a.IPv4Mask!=null)
    nets.Add(new Net{Label=n.Name,Ip=a.Address,Mask=a.IPv4Mask,Rank=(n.NetworkInterfaceType==NetworkInterfaceType.Wireless80211?2:0)+(p.GatewayAddresses.Count>0?5:0)});
  }catch(NetworkInformationException e){problem=e;}
  if(nets.Count==0&&problem!=null)throw problem;
  return nets.OrderByDescending(n=>n.Rank).ToArray();
 }
 volatile TcpListener listener,remote;
 readonly List<TcpClient> clients=new List<TcpClient>();
 int pairing,transmitting;
 volatile string ticket;
 public DateTime Until;
 public string Url{get{return listener==null?"":"http://"+listener.LocalEndpoint+"/"+ticket;}}
 public void Refresh(){Until=DateTime.UtcNow.AddMinutes(10);ticket=RandomKey().Substring(0,32);}
 public void Start(Net net){
  Stop();Refresh();if(net!=null)Bind(net,false);
 }
 public void EnableTail(Net net){if(net!=null)Bind(net,true);}
 void Bind(Net net,bool overlay){
  var l=new TcpListener(net.Ip,Port);
  try{l.ExclusiveAddressUse=true;l.Start(8);}catch{l.Stop();throw;}
  if(overlay){remote=l;TailIP=net.Ip.ToString();}else {listener=l;StartDiscovery(net,l);}
  ThreadPool.QueueUserWorkItem(delegate{
   while(l==listener||l==remote)try{
    var c=l.AcceptTcpClient();var ip=((IPEndPoint)c.Client.RemoteEndPoint).Address;
    lock(clients){
     if((overlay?l!=remote||!Tail(ip):l!=listener||!net.Same(ip))||clients.Count>=6){c.Close();continue;}
     clients.Add(c);
    }
    ThreadPool.QueueUserWorkItem(delegate{
     try{Handle(c,ip,l);}catch(Exception){}finally{lock(clients)clients.Remove(c);c.Close();}
    });
   }catch{break;}
  });
 }
 volatile UdpClient discovery;
 public bool Discoverable{get{return discovery!=null;}}
 public string LocalIP{get{return listener==null?"":((IPEndPoint)listener.LocalEndpoint).Address.ToString();}}
 static string Tag(string key,string message){
  using(var h=new HMACSHA256(Encoding.ASCII.GetBytes(key)))
   return Hex(h.ComputeHash(Encoding.ASCII.GetBytes(message)));
 }
 // Only signed, fixed-size invitations from the selected subnet receive a reply.
 void StartDiscovery(Net net,TcpListener owner){
  var udp=new UdpClient(AddressFamily.InterNetwork);
  try{
   udp.ExclusiveAddressUse=true;
   udp.Client.Bind(new IPEndPoint(IPAddress.IsLoopback(net.Ip)?net.Ip:IPAddress.Any,Port));
  }catch(SocketException){udp.Close();return;}
  discovery=udp;var socket=udp.Client;
  ThreadPool.QueueUserWorkItem(delegate{
   var remoteIp=new IPEndPoint(IPAddress.Any,0);
   var packet=new byte[102];
   try{
    while(discovery==udp&&owner==listener){
     EndPoint source=remoteIp;
     int size;
     try{size=socket.ReceiveFrom(packet,ref source);}
     catch(SocketException ex){
      if(ex.SocketErrorCode==SocketError.MessageSize||ex.SocketErrorCode==SocketError.ConnectionReset)continue;
      break;
     }
     var id=auth;var from=(IPEndPoint)source;
     if(size!=101||id==null||!net.Same(from.Address))continue;
     string msg=Encoding.ASCII.GetString(packet,0,size);
     if(!msg.StartsWith("SD21?",StringComparison.Ordinal))continue;
     string check=Tag(id.Token,msg.Substring(0,37));
     int diff=0;for(int j=0;j<64;j++)diff|=check[j]^msg[j+37];
     if(diff!=0||id!=auth||discovery!=udp)continue;
     string head="SD21!"+msg.Substring(5,32);
     byte[] reply=Encoding.ASCII.GetBytes(head+Tag(id.Token,head+"@"+net.Ip));
     try{udp.Send(reply,reply.Length,from);}catch(SocketException){}
    }
   }catch(ObjectDisposedException){}catch(SocketException){}
   finally{if(discovery==udp)discovery=null;udp.Close();}
  });
 }
 public void Stop(){
  var udp=discovery;discovery=null;if(udp!=null)udp.Close();
  TcpListener r=remote;remote=null;TailIP="";if(r!=null)r.Stop();TcpListener l=listener;listener=null;if(l!=null)l.Stop();
  lock(clients){foreach(var c in clients)c.Close();}
 }
 public void Dispose(){Stop();cert.Dispose();}
 void Web(Stream s){
  var b=new List<byte>();int n;
  while(b.Count<8192&&(n=s.ReadByte())>=0){
   b.Add((byte)n);int i=b.Count;
   if(i>=4&&b[i-4]==13&&b[i-3]==10&&b[i-2]==13&&n==10)break;
  }
  string[] r=Encoding.ASCII.GetString(b.ToArray()).Split('\r')[0].Split(' ');
  if(r.Length!=3||r[0]!="GET"||DateTime.UtcNow>Until)return;
  string t=ticket;
  if(r[1]=="/"+t+"/SailDrop-V2.5.apk"){
   Respond(s,"application/vnd.android.package-archive",Resource("phone.apk"),"Content-Disposition: attachment; filename=\"SailDrop-V2.5.apk\"\r\n");return;
  }
  if(r[1]!="/"+t)return;
  string ip=((IPEndPoint)listener.LocalEndpoint).Address.ToString();
  string page=Utf8.GetString(Resource("guide")).Replace("{IP}",ip).Replace("{PIN}",Pin).Replace("{ID}",t).Replace("{SHORT}",Pin.Substring(0,16));
  Respond(s,"text/html; charset=utf-8",Utf8.GetBytes(page),"");
 }
 static void Respond(Stream s,string type,byte[] b,string extra){
  byte[] head=Encoding.ASCII.GetBytes("HTTP/1.1 200 OK\r\nCache-Control: no-store\r\nReferrer-Policy: no-referrer\r\nX-Content-Type-Options: nosniff\r\nContent-Security-Policy: default-src 'none'; style-src 'unsafe-inline'; frame-ancestors 'none'\r\nContent-Type: "+type+"\r\n"+extra+"Content-Length: "+b.Length+"\r\nConnection: close\r\n\r\n");
  s.Write(head,0,head.Length);s.Write(b,0,b.Length);
 }
 static int Int(Stream s,int max){
  byte[] b=new byte[4];Exact(s,b,4);int v=(b[0]<<24)|(b[1]<<16)|(b[2]<<8)|b[3];
  if(v<0||v>max)throw new InvalidDataException();return v;
 }
 static void Exact(Stream s,byte[] b,int n){
  for(int i=0;i<n;){int got=s.Read(b,i,n-i);if(got==0)throw new EndOfStreamException();i+=got;}
 }
 static string Get(Stream s,int max){int n=Int(s,max);var b=new byte[n];Exact(s,b,n);return Utf8.GetString(b);}
 static void Put(Stream s,string str){var b=Utf8.GetBytes(str);s.Write(BitConverter.GetBytes(IPAddress.HostToNetworkOrder(b.Length)),0,4);s.Write(b,0,b.Length);s.Flush();}
 void Handle(TcpClient c,IPAddress addr,TcpListener active){
  c.ReceiveTimeout=9000;c.SendTimeout=9000;
  byte[] peek=new byte[1];if(c.Client.Receive(peek,SocketFlags.Peek)!=1)return;
  var raw=c.GetStream();
  if(peek[0]==71){if(active==listener)Web(raw);return;}
  if(peek[0]!=22)return;
  using(var ssl=new SslStream(raw,false)){
   ssl.AuthenticateAsServer(cert,false,SslProtocols.Tls12,false);
   c.ReceiveTimeout=30000;
   using(var s=new BufferedStream(ssl,65536)){
    if(Get(s,32)!="SailDrop/2")return;
    string k=Get(s,100);
    if(k=="PAIR"){
     if(active!=listener)return;
     string code=Get(s,6);
     if(!Regex.IsMatch(code,@"^\d{6}$")||auth!=null||DateTime.UtcNow>Until||Interlocked.CompareExchange(ref pairing,1,0)!=0){Put(s,"请在电脑端解除旧配对或刷新二维码");return;}
     try{
      string window=ticket;
      if(!Approve(addr.ToString(),code)||window!=ticket||active!=listener||DateTime.UtcNow>Until){Put(s,"请求未通过，请刷新二维码后重试");return;}
      string key=RandomKey();
      File.WriteAllBytes(devicePath,Protect(Utf8.GetBytes(key+"\n"+addr)));
      auth=new Identity{Token=key,Label=addr.ToString()};Until=DateTime.UtcNow;
      Put(s,"KEY:"+key);Notice("手机已配对，可以从安卓分享菜单发送");
     }finally{Interlocked.Exchange(ref pairing,0);}
     return;
    }
    var id=auth;bool test=k.StartsWith("TEST:",StringComparison.Ordinal);
    if(id==null||(test?k.Substring(5):k)!=id.Token){Put(s,"配对已失效，请在手机和电脑上解除旧配对后重连");return;}
    if(test){Put(s,"OK");return;}
    if(Interlocked.CompareExchange(ref transmitting,1,0)!=0){Put(s,"电脑正在接收另一批文件，请稍后重试");return;}
    try{
     Put(s,"GO");Session(s,id);
    }finally{Interlocked.Exchange(ref transmitting,0);}
   }
  }
 }
 public static string Safe(string raw,int i){
  string plain=Regex.Replace(raw,@"[^\p{L}\p{N}\p{M}\.\-_ ()]","_").Trim(' ','.');
  string ext=Path.GetExtension(plain).ToLowerInvariant();
  string stem=Path.GetFileNameWithoutExtension(plain).Trim(' ','.');
  if(stem.Length==0)stem="file";
  if(stem.Length>75)stem=stem.Substring(0,75);
  if(!Regex.IsMatch(ext,@"^\.(jpg|jpeg|png|gif|webp|bmp|heic|heif|avif|tiff?|pdf|txt|md|json|csv|docx?|xlsx?|pptx?|zip|rar|7z|mp4|mov|mkv|webm|m4a|mp3|wav|aac|flac|ogg|opus|amr|epub|ofd|xml|rtf)$")){
   if(ext.Length<=12)stem+=ext;
   ext=".bin";
  }
  if(Regex.IsMatch(stem,@"^(con|prn|aux|nul|com[0-9]|lpt[0-9])(\.|$)",RegexOptions.IgnoreCase))stem="_"+stem;
  return stem+ext;
 }
 public DateTime Last;
 void Session(Stream s,Identity identity){
  string peer=Peer;
  if(identity!=auth||peer=="")return;
  Put(s,TailIP);Last=DateTime.Now;
  while(identity==auth){
   string cmd=Get(s,16);
   if(cmd=="END")return;
   if(cmd=="NEXT"){
    long pos=long.Parse(Get(s,22));if(pos<0)return;
    Db.Ack(peer,pos);
    var m=Db.Next(peer,pos);
    if(m==null){Put(s,"0");continue;}
    Put(s,m.seq.ToString());foreach(string part in m.Fields())Put(s,part);
   }else if(cmd=="PUSH"){
    string[] f=new string[12];for(int j=0;j<12;j++)f[j]=Get(s,240000);
    var m=Item.Parse(f);if(m.mode==0)return;
    Item before;
    lock(Db){
     if(Db.Discarded(m.id)){Put(s,"SAVED");continue;}
     before=Db.Find(m.id);
    }
    if(before!=null&&before.peer!=peer||before==null&&m.origin!="A")return;
    if(before==null&&m.name!=""){
     m.name=Safe(m.name,0);m.path=Db.Target(m);
     string part=m.path+".part";
     Put(s,"FILE");
     try{
      using(var fs=new FileStream(part,FileMode.Create,FileAccess.Write,FileShare.None)){
       byte[] buffer=new byte[65536];
       for(long left=m.bytes;left>0;){
        if(identity!=auth)return;
        int n=(int)Math.Min(left,buffer.Length);Exact(s,buffer,n);fs.Write(buffer,0,n);left-=n;
       }
      }
      if(File.Exists(m.path))m.path=Path.Combine(Path.GetDirectoryName(m.path),"again-"+m.name);
      File.Move(part,m.path);
     }finally{if(File.Exists(part))File.Delete(part);}
    }
    if(identity!=auth)return;
    bool changed=false,added=false;
    lock(Db){
     if(Db.Discarded(m.id)){Put(s,"SAVED");continue;}
     var old=Db.Find(m.id);
     if(old==null){
      m.peer=peer;m.ack=2;Db.Incoming(m);changed=added=true;
     }else if(old.peer==peer&&old.origin==m.origin){
      if(old.rev<m.rev){
       old.note=m.note;old.tags=m.tags;old.star=m.star;old.pin=m.pin;old.rev=m.rev;Db.Save(old);changed=true;
      }else if(old.rev==m.rev&&(m.note!=old.note||m.tags!=old.tags||m.pin!=old.pin||m.star!=old.star)){
       old.note=(old.note==m.note?m.note:old.note+"\n[手机备注] "+m.note);
       if(old.note.Length>4096){Db.Create(m.note,"",0,"","冲突备注 · "+m.id,m.tags);old.note=old.note.Substring(0,4096);}
       old.tags=String.Join(" ",(old.tags+" "+m.tags).Split(' ').Distinct());if(old.tags.Length>1024)old.tags=old.tags.Substring(0,1024);
       old.pin|=m.pin;old.star|=m.star;old.rev++;Db.Save(old);changed=true;
      }
      m=old;
     }else return;
    }
    if(changed&&Updated!=null)Updated(m,added);Put(s,"SAVED");
   }else if(cmd=="FETCH"||cmd=="THUMB"||cmd=="GOT"){
    string id=Get(s,32);Item m=Db.Find(id);
    if(m==null||m.peer!=peer||m.name==""||Db.InTrash(id)){Put(s,"-1");continue;}
    if(cmd=="GOT"){Db.Downloaded(peer,id);Put(s,"OK");continue;}
    if(!File.Exists(m.path)||new FileInfo(m.path).Length!=m.bytes){Put(s,"-1");continue;}
    if(cmd=="THUMB"){
     byte[] thumb=Thumb(m);Put(s,thumb.Length.ToString());s.Write(thumb,0,thumb.Length);s.Flush();
    }else{
     using(var fs=File.OpenRead(m.path)){
      Put(s,fs.Length.ToString());fs.CopyTo(s);s.Flush();
     }
    }
   }else return;
  }
 }
 public static byte[] Thumb(Item m){
  if(m.kind!="图片"||m.bytes>32000000)return new byte[0];
  try{
   using(var im=System.Drawing.Image.FromFile(m.path)){
    if((long)im.Width*im.Height>25000000)return new byte[0];
    if(im.PropertyIdList.Contains(274)){int k=im.GetPropertyItem(274).Value[0];int[] a={0,0,4,2,6,5,1,7,3};if(k>0&&k<9)im.RotateFlip((System.Drawing.RotateFlipType)a[k]);}
    double scale=Math.Min(1,400.0/Math.Max(im.Width,im.Height));
    using(var small=new System.Drawing.Bitmap(Math.Max(1,(int)(im.Width*scale)),Math.Max(1,(int)(im.Height*scale))))
    using(var g=System.Drawing.Graphics.FromImage(small))
    using(var stream=new MemoryStream()){
     g.Clear(System.Drawing.Color.White);g.DrawImage(im,0,0,small.Width,small.Height);small.Save(stream,System.Drawing.Imaging.ImageFormat.Jpeg);
     return stream.ToArray();
    }
   }
  }catch{return new byte[0];}
 }
}

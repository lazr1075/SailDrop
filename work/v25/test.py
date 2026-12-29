import subprocess as sp,os,pathlib,re,sys
P=pathlib.Path
os.chdir(P(__file__).parent)
def run(*args):sp.run(args,check=True,timeout=50)
P('probe').mkdir(exist_ok=True)
# Keep the loopback test independent of any installed SailDrop listener.
test_port = '43829'
P('probe/LoopbackReceiver.cs').write_text(P('Receiver.cs').read_text(encoding='utf8').replace('Port=43828;', 'Port='+test_port+';'),encoding='utf8')
P('probe/Wire.java').write_text(P("Wire.java").read_text(encoding="utf8").replace('PORT=43828;', 'PORT='+test_port+';').replace('if(!ip.matches(', 'if(ip.equals("127.0.0.1")||ip.equals("127.0.0.2"))return true; if(!ip.matches('),encoding="utf8")
P('probe/Book.java').write_text(re.sub(r'import android\..*?;', '', P("Book.java").read_text(encoding="utf8")),encoding='utf8')
run("javac","-encoding","UTF-8","-cp","zxing.jar;sqlite.jar","-d","probe","probe/Wire.java","probe/Book.java","TestLan.java","Feed.java","Discovery.java","Adapter.java","Probe.java","FeedCheck.java")
run("java","-cp","probe;sqlite.jar","local.saildrop.two.FeedCheck")
run(r"C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe","/nologo","/codepage:65001","/main:Trial","/out:trial25.exe","/r:System.Security.dll","/r:qrlib/lib/net40/QRCoder.dll","/resource:qrlib/lib/net40/QRCoder.dll,qr","/resource:guide.html,guide","/resource:../../outputs/SailDrop-V2.5/SailDrop-V2.5.apk,phone.apk",str(P("probe/LoopbackReceiver.cs").resolve()),"Library.cs","App.cs","Shell.cs","Records.cs","Batch.cs","Inbox.cs","Trial.cs")
def read(p):
 v=p.stdout.readline()
 print(v.decode('utf8','replace').strip(),flush=True)
 return v.strip()
def send(p,v):
 p.stdin.write(v+b'\n');p.stdin.flush()
a=sp.Popen([str(P('trial25.exe').resolve())],stdin=sp.PIPE,stdout=sp.PIPE)
try:
 assert read(a)==b'LISTEN'
 b=sp.Popen(['java','-cp','probe;zxing.jar;sqlite.jar','local.saildrop.two.Probe'],stdin=sp.PIPE,stdout=sp.PIPE)
 try:
  for ph,ret in [(b'paired',b'OFFLINE'),(b'retained',b'READY'),(b'received',b'EDITED'),(b'purge',b'PURGED'),(b'start100',b'BATCH'),(b'finish',b'PASS db/QR/pairing/history/restart')]:
   assert read(b)==ph
   send(a,ph)
   assert read(a)==ret
   if ph!=b'finish':send(b,b'go')
  assert a.wait(5)==0 and b.wait(5)==0
 finally:
  if b.poll() is None:b.kill()
finally:
 if a.poll() is None:a.kill()
 print(a.stdout.read().decode("utf8","replace")[:1400])

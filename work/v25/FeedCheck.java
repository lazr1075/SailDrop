package local.saildrop.two;
import java.io.*;
import java.nio.file.*;
import java.util.*;
class FeedCheck{
 static void check(boolean yes){if(!yes)throw new AssertionError();}
 public static void main(String[] a)throws Exception{
  Context c=new Context();c.dir=Files.createTempDirectory(Paths.get("."),"feed-test-").toFile();
  c.p.putString("key","a".repeat(64));
  Book b=new Book(c);
  for(int i=0;i<48;i++)b.create(i==7?"旅行教案 https://example.org":"本地笔记 "+i,"","",i==7?1:0,Collections.emptyList());
  Feed p=new Feed(b,"","",false,"","全部",false,0);
  check(p.rows.size()==21&&"1".equals(p.count));
  check(new Feed(b,"","",false,"","全部",false,0).same(p));
  check(new Feed(b,"","",false,"","全部",false,2).rows.size()==8);
  check(new Feed(b,"","",false,"","待同步",true,0).rows.size()==1);
  check(new Feed(b,"","",false,"W","全部",false,0).rows.size()==0);
  String[] note=b.pending().get(0);
  b.edit(note,"教学","周五",true,true);
  check(!new Feed(b,"","",false,"","全部",false,0).same(p));
  check(new Feed(b,"教案 周五",note[1].substring(0,10),true,"A","链接",false,0).rows.size()==1);
  check(new Feed(b,"","2020-01-02",false,"","全部",false,0).rows.isEmpty());
  check(Feed.sample(4032,3024,640)==8&&Feed.sample(256,512,640)==1);
  b.sent(b.pending().get(0));check(new Feed(b,"","",false,"","待同步",true,0).count.equals("0"));
  Wire.Source file=new Wire.Source(){
   public java.io.InputStream open(){return new ByteArrayInputStream(new byte[]{1,2});}
   public String name(){return "sample.jpg";}public void progress(long n){}
  };
  b.create("","","",1,Arrays.asList(file,file,file));b.create("","","",1,Arrays.asList(file));
  Set<String> ids=new HashSet<>(), groups=new HashSet<>();
  for(String[] m:b.pending()){
   check(m[0].matches("[0-9a-f]{12}8[0-9a-f]{12}b25[0-9a-f]{4}"));
   ids.add(m[0]);groups.add(m[0].substring(0,28));
  }
  check(ids.size()==4&&groups.size()==2);
  System.out.println("PASS Android batch IDs: 4 files in 2 shares");
  Book.db.c.close();
  System.out.println("PASS Android feed: 48 rows, search, filters, queue, diff, thumbnail sampling");
 }
}

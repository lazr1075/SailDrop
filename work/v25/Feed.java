package local.saildrop.two;
import java.util.*;

final class Feed {
 final String count;
 final List<String[]> rows;
 Feed(Book library,String query,String day,boolean starred,String source,String category,boolean recent,int current){
  String sql="SELECT * FROM msg WHERE 1=1";
  ArrayList<String> args=new ArrayList<>();
  if(!day.isEmpty()){sql+=" AND stamp>=? AND stamp<?";args.add(day);args.add(day+"Z");}
  if(starred)sql+=" AND star=1";
  if(!source.isEmpty()){sql+=" AND origin=?";args.add(source);}
  if(category.equals("待同步")){sql+=" AND peer=? AND peer<>'' AND (dirty=1 OR (want=1 AND got=0))";args.add(library.peer);}
  else if(!category.equals("全部")){sql+=" AND kind=?";args.add(category);}
  for(String t:query.trim().split("\\s+"))if(!t.isEmpty()&&args.size()<15){sql+=" AND instr(lower(body||' '||name||' '||tags||' '||note),lower(?))>0";args.add(t);}
  String statement=sql+" ORDER BY "+(recent?"arrival":"pin DESC,stamp")+" DESC,rowid DESC LIMIT 21 OFFSET "+(20*current);
  count=library.key.isEmpty()?"0":library.rows("SELECT count(*) FROM msg WHERE peer=? AND (dirty=1 OR (want=1 AND got=0))",library.peer).get(0)[0];
  rows=library.rows(statement,args.toArray(new String[0]));
 }
 boolean same(Feed old){
  return old!=null&&count.equals(old.count)&&Arrays.deepEquals(rows.toArray(),old.rows.toArray());
 }
 static int sample(int width,int height,int limit){
  int sample=1;
  while(Math.max(width,height)/sample>limit)sample*=2;
  return sample;
 }
}

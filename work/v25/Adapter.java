package local.saildrop.two;
import java.io.*;import java.sql.*;import java.util.*;
class SharedPreferences extends HashMap<String,String>{
 String getString(String k,String d){return getOrDefault(k,d);}
 boolean getBoolean(String k,boolean d){return Boolean.parseBoolean(getOrDefault(k,""+d));}
 SharedPreferences edit(){return this;}void apply(){}
 SharedPreferences putString(String k,String v){put(k,v);return this;}
 SharedPreferences putBoolean(String k,boolean v){put(k,""+v);return this;}
}
class Context{
 File dir;SharedPreferences p=new SharedPreferences();
 SharedPreferences getSharedPreferences(String k,int i){return p;}
 File getFilesDir(){return dir;}
 SQLiteDatabase openOrCreateDatabase(String path,int flags,Object factory){return new SQLiteDatabase(new File(dir,path));}
}
class Cursor implements AutoCloseable{
 ResultSet set;PreparedStatement st;
 Cursor(PreparedStatement s)throws Exception{st=s;set=st.executeQuery();}
 public boolean moveToNext(){try{return set.next();}catch(Exception e){throw new RuntimeException(e);}}
 public String getString(int i){try{return set.getString(i+1);}catch(Exception e){throw new RuntimeException(e);}}
 public int getColumnCount(){try{return set.getMetaData().getColumnCount();}catch(Exception e){throw new RuntimeException(e);}}
 public void close(){try{set.close();st.close();}catch(Exception e){throw new RuntimeException(e);}}
}
class SQLiteDatabase{
 Connection c;
 SQLiteDatabase(File f){try{c=DriverManager.getConnection("jdbc:sqlite:"+f);}catch(Exception e){throw new RuntimeException(e);}}
 void execSQL(String sql){execSQL(sql,new Object[0]);}
 void execSQL(String sql,Object[] args){try(PreparedStatement s=c.prepareStatement(sql)){int i=0;for(Object o:args)s.setObject(++i,o);s.execute();}catch(Exception ex){throw new RuntimeException(ex);}}
 Cursor rawQuery(String sql,String[] args){try{PreparedStatement s=c.prepareStatement(sql);int i=0;for(String o:args)s.setString(++i,o);return new Cursor(s);}catch(Exception ex){throw new RuntimeException(ex);}}
 void beginTransaction(){execSQL("BEGIN");}void setTransactionSuccessful(){}void endTransaction(){execSQL("COMMIT");}
}

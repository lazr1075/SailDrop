package local.saildrop.two;
import android.app.*;
import android.os.*;
import android.content.*;
import android.graphics.*;
import android.graphics.drawable.*;
import android.net.Uri;
import android.net.ConnectivityManager;
import android.net.Network;
import android.net.NetworkCapabilities;
import android.net.NetworkRequest;
import android.net.LinkProperties;
import android.widget.*;
import android.view.*;
import android.text.*;
import android.database.Cursor;
import android.webkit.MimeTypeMap;
import java.io.*;
import java.util.*;
import java.security.*;
import javax.net.ssl.*;
import java.net.*;

public class Send extends Activity {
 final int blue=0xff126bea,ink=0xff172335,sub=0xff617086,paper=0xfff3f5fa;
 final android.util.LruCache<String,Bitmap> cache=new android.util.LruCache<String,Bitmap>(5*1024*1024){
  protected int sizeOf(String key,Bitmap b){return b.getByteCount();}
 };
 static final java.util.concurrent.ExecutorService images=java.util.concurrent.Executors.newSingleThreadExecutor();
 static final java.util.concurrent.ExecutorService searches=java.util.concurrent.Executors.newSingleThreadExecutor();
 volatile int generation,screen;
 Feed shown;
 String syncLabel="";
 ScrollView scroll;
 Runnable saveDraft;
 final Runnable filter=()->list();
 GradientDrawable shape(int color,int radius){
  GradientDrawable g=new GradientDrawable();g.setColor(color);g.setCornerRadius(dp(radius));return g;
 }
 void tap(View v,int color,int radius,Runnable action){
  v.setBackground(new RippleDrawable(android.content.res.ColorStateList.valueOf(color==blue?0x36ffffff:0x21126bea),shape(color,radius),shape(Color.WHITE,radius)));
  v.setOnClickListener(t->{if(!busy)action.run();});v.setFocusable(true);
 }
 void appear(View v,int distance){
  if(!android.animation.ValueAnimator.areAnimatorsEnabled())return;
  v.setAlpha(.35f);v.setTranslationY(dp(distance));
  v.animate().alpha(1).translationY(0).setDuration(185).setInterpolator(new android.view.animation.DecelerateInterpolator()).start();
 }
 TextView text(String title,int size,int color,boolean bold){
  TextView t=new TextView(this);t.setText(title);t.setTextSize(size);t.setTextColor(color);t.setGravity(Gravity.CENTER_VERTICAL);
  if(bold)t.setTypeface(Typeface.create("sans-serif-medium",Typeface.NORMAL));
  return t;
 }
 void chip(LinearLayout parent,String name,boolean chosen,Runnable action){
  TextView t=text(name,14,chosen?Color.WHITE:ink,true);t.setGravity(Gravity.CENTER);
  tap(t,chosen?blue:Color.WHITE,22,action);t.setPadding(dp(15),0,dp(15),0);
  LinearLayout.LayoutParams p=new LinearLayout.LayoutParams(-2,dp(42));p.rightMargin=dp(8);parent.addView(t,p);
 }
 String offset(int n){
  Calendar c=Calendar.getInstance();c.add(Calendar.DATE,n);return new java.text.SimpleDateFormat("yyyy-MM-dd",Locale.US).format(c.getTime());
 }
 void clearFilters(){category="全部";source=query=day="";starred=recent=false;resetPage();}
 void toolbar(FrameLayout root){
  header("收件箱","我的设备",()->{host=store.getString("ip","");finger=store.getString("pin","");setup=true;render();});
  LinearLayout row=new LinearLayout(this);row.setGravity(Gravity.CENTER_VERTICAL);place(row,0);
  syncState=text(book.key.isEmpty()?"仅存本机 · 还未配对":syncLabel.isEmpty()?"已配对 · 等待同步":syncLabel,13,sub,false);
  row.addView(syncState,new LinearLayout.LayoutParams(0,-2,1));
  TextView sync=text("立即同步",14,blue,true);tap(sync,Color.TRANSPARENT,18,()->sync(true));sync.setGravity(Gravity.CENTER);
  row.addView(sync,new LinearLayout.LayoutParams(dp(80),dp(44)));
  EditText search=edit(query,"搜索文字、文件名、备注或标签",false);
  search.setImeOptions(3);search.setTextSize(16);search.setPadding(dp(16),dp(11),dp(12),dp(11));search.setMinHeight(dp(48));
  ((LinearLayout.LayoutParams)search.getLayoutParams()).topMargin=dp(3);
  search.addTextChangedListener(new TextWatcher(){
   public void beforeTextChanged(CharSequence s,int a,int b,int c){}
   public void onTextChanged(CharSequence s,int a,int b,int c){
    query=s.toString();page=0;generation++;handler.removeCallbacks(filter);handler.postDelayed(filter,170);
   }
   public void afterTextChanged(Editable s){}
  });
  search.setOnEditorActionListener((v,action,e)->{if(action!=3)return false;hideKeyboard();list();return true;});
  HorizontalScrollView chips=new HorizontalScrollView(this);chips.setHorizontalScrollBarEnabled(false);place(chips,13);
  LinearLayout line=new LinearLayout(this);chips.addView(line);
  String today=offset(0),yesterday=offset(-1);
  chip(line,"全部",day.isEmpty()&&!starred&&category.equals("全部")&&source.isEmpty(),this::clearFilters);
  chip(line,"今天",day.equals(today),()->{day=today;resetPage();});
  chip(line,"昨天",day.equals(yesterday),()->{day=yesterday;resetPage();});
  chip(line,"收藏",starred,()->{starred=!starred;resetPage();});
  boolean other=!day.isEmpty()&&!day.equals(today)&&!day.equals(yesterday);
  chip(line,other?day.substring(5):"日期",other,this::dates);
  LinearLayout options=new LinearLayout(this);options.setGravity(Gravity.CENTER_VERTICAL);place(options,7);
  String label=category.equals("全部")?"全部类型":category;
  TextView kinds=text(label+"  ▾",14,ink,true);
  tap(kinds,Color.TRANSPARENT,10,()->choose("类型",new String[]{"全部","文字","链接","图片","视频","音频","文档","压缩包","其他","待同步"},i->{category=i;resetPage();}));
  options.addView(kinds,new LinearLayout.LayoutParams(0,dp(44),1));
  TextView src=text((source.isEmpty()?"全部来源":source.equals("A")?"手机":"电脑")+"  ▾",13,sub,false);
  tap(src,Color.TRANSPARENT,10,()->choose("来源",new String[]{"全部","手机","电脑"},i->{source=i.equals("全部")?"":i.equals("手机")?"A":"W";resetPage();}));
  options.addView(src,new LinearLayout.LayoutParams(0,dp(44),1));
  TextView order=text(recent?"接收时间 ↓":"记录时间 ↓",13,sub,false);order.setGravity(Gravity.RIGHT|Gravity.CENTER_VERTICAL);
  tap(order,Color.TRANSPARENT,10,()->{recent=!recent;resetPage();});options.addView(order,new LinearLayout.LayoutParams(0,dp(44),1));
  TextView add=text("＋  随手记",16,Color.WHITE,true);add.setGravity(Gravity.CENTER);tap(add,blue,27,()->{writing=true;render();});
  add.setElevation(dp(5));FrameLayout.LayoutParams fp=new FrameLayout.LayoutParams(dp(132),dp(53),Gravity.BOTTOM|Gravity.END);
  fp.setMargins(0,0,dp(20),dp(20));root.addView(add,fp);
  listing=new LinearLayout(this);listing.setOrientation(LinearLayout.VERTICAL);place(listing,0);list();
 }
 void hideKeyboard(){
  View v=getCurrentFocus();
  if(v!=null)((android.view.inputmethod.InputMethodManager)getSystemService(INPUT_METHOD_SERVICE)).hideSoftInputFromWindow(v.getWindowToken(),0);
 }
 @Override protected void onDestroy(){generation++;screen++;handler.removeCallbacks(filter);cache.evictAll();super.onDestroy();}

 SharedPreferences store;
 LinearLayout col;
 TextView status;
 EditText msg,ip,pin;
 String host="",finger="",draft="";
 boolean fromShare,busy,setup;
 ArrayList<Uri> data=new ArrayList<>();
 List<Button> buttons=new ArrayList<>();
 int dp(int x){return Math.round(getResources().getDisplayMetrics().density*x);}
 void place(View v,int m){
  LinearLayout.LayoutParams p=new LinearLayout.LayoutParams(-1,-2);p.topMargin=dp(m);col.addView(v,p);
 }
 void rounded(View v,int color){GradientDrawable g=new GradientDrawable();g.setColor(color);g.setCornerRadius(dp(15));v.setBackground(g);v.setPadding(dp(16),dp(14),dp(16),dp(14));}
 TextView label(String s,int size,int color,int space){
  TextView v=new TextView(this);v.setText(s);v.setTextColor(color);v.setTextSize(size);v.setLineSpacing(dp(3),1);place(v,space);return v;
 }
 EditText edit(String s,String hint,boolean multi){
  EditText e=new EditText(this);e.setTextSize(17);e.setTextColor(ink);e.setHintTextColor(0xff748197);
  e.setSingleLine(!multi);if(multi){e.setMinLines(4);e.setMaxLines(9);e.setGravity(Gravity.TOP);}
  e.setHint(hint);e.setText(s);rounded(e,Color.WHITE);place(e,12);return e;
 }
 Button button(String s,boolean primary,Runnable r){
  Button b=new Button(this);b.setText(s);b.setTextSize(16);b.setAllCaps(false);b.setTextColor(primary?Color.WHITE:blue);b.setTypeface(Typeface.DEFAULT_BOLD);
  b.setStateListAnimator(null);tap(b,primary?blue:Color.WHITE,16,r);b.setMinHeight(dp(52));b.setPadding(dp(14),dp(12),dp(14),dp(12));place(b,12);return b;
 }
 @Override public void onCreate(Bundle saved){
  setTheme(android.R.style.Theme_Material_Light_NoActionBar);
  super.onCreate(saved);
  getWindow().setStatusBarColor(paper);getWindow().setNavigationBarColor(paper);
  getWindow().getDecorView().setSystemUiVisibility(View.SYSTEM_UI_FLAG_LIGHT_STATUS_BAR|View.SYSTEM_UI_FLAG_LIGHT_NAVIGATION_BAR);
  store=getSharedPreferences("pair",MODE_PRIVATE);host=store.getString("ip","");finger=store.getString("pin","");
  Intent i=getIntent();String a=i.getAction();setup=store.getString("key","").length()==0;
  fromShare=Intent.ACTION_SEND.equals(a)||Intent.ACTION_SEND_MULTIPLE.equals(a);
  try{
   if(Intent.ACTION_VIEW.equals(a)&&i.getData()!=null){
    String addr=i.getData().getQueryParameter("ip"),f=i.getData().getQueryParameter("pin");
    if(addr!=null&&Wire.valid(addr)&&f!=null&&f.matches("[a-f0-9]{64}")){host=addr;finger=f;setup=true;}
   }else if(fromShare)read(i);
  }catch(Exception e){toast("请从相册或文件管理器重新选择");}
  render();
 }
 void add(Object o){if(o instanceof Uri&&"content".equals(((Uri)o).getScheme())&&!data.contains(o))data.add((Uri)o);}
 void read(Intent i){
  data.clear();ClipData clip=i.getClipData();
  if(clip!=null)for(int j=0;j<clip.getItemCount()&&data.size()<101;j++)add(clip.getItemAt(j).getUri());
  if(i.getData()!=null)add(i.getData());
  if(Intent.ACTION_SEND_MULTIPLE.equals(i.getAction())){
   ArrayList<Uri> list=i.getParcelableArrayListExtra(Intent.EXTRA_STREAM);if(list!=null)for(Object o:list){add(o);if(data.size()>100)break;}
  }else add(i.getParcelableExtra(Intent.EXTRA_STREAM));
  if(fromShare&&i.getCharSequenceExtra(Intent.EXTRA_TEXT)!=null)draft=i.getCharSequenceExtra(Intent.EXTRA_TEXT).toString();
 }
 String name(Uri u){
  String name="";
  try(Cursor c=getContentResolver().query(u,new String[]{"_display_name"},null,null,null)){
   if(c!=null&&c.moveToFirst())name=c.getString(0);
  }catch(Exception ignored){}
  if(name==null||name.trim().isEmpty()||name.length()>200)name="文件";
  if(name.indexOf('.')<0)try{String ext=MimeTypeMap.getSingleton().getExtensionFromMimeType(getContentResolver().getType(u));if(ext!=null)name+="."+ext;}catch(Exception ignored){}
  return name;
 }
 Book book;
 boolean writing=false,foreground=false,loading=false;
 String query="",day="",category="全部",source="",exportId="";
 int page=0;
 boolean starred=false,recent=false;
 Handler handler=new Handler();
 LinearLayout listing;
 TextView syncState;
 Runnable poll=new Runnable(){public void run(){if(foreground){if(!setup&&!writing)sync(false);handler.postDelayed(this,18000);}}};
 ConnectivityManager cm;
 final Runnable reconnect=()->{if(foreground&&!setup&&!writing)sync(false);};
 final ConnectivityManager.NetworkCallback changes=new ConnectivityManager.NetworkCallback(){
  @Override public void onLinkPropertiesChanged(Network net,LinkProperties props){
   handler.removeCallbacks(reconnect);handler.postDelayed(reconnect,2500);
  }
 };
 @Override protected void onResume(){
  super.onResume();foreground=true;handler.postDelayed(poll,800);
  try{
   cm=(ConnectivityManager)getSystemService(CONNECTIVITY_SERVICE);
   cm.registerNetworkCallback(new NetworkRequest.Builder().addTransportType(NetworkCapabilities.TRANSPORT_WIFI).build(),changes);
  }catch(RuntimeException ignored){cm=null;}
 }
 @Override protected void onPause(){
  foreground=false;
  if(cm!=null)try{cm.unregisterNetworkCallback(changes);}catch(RuntimeException ignored){}
  cm=null;handler.removeCallbacks(reconnect);handler.removeCallbacks(poll);super.onPause();
 }
 void toast(String s){Toast.makeText(this,s,Toast.LENGTH_LONG).show();}
 void sync(boolean explicit){
  if(loading||book.key.isEmpty()){if(explicit)toast(loading?"同步中":"请先连接电脑");return;}
  loading=true;
  if(syncState!=null&&explicit)syncState.setText("正在查找已配对的电脑…");
  final Book b=book;
  Job.pool.execute(()->{
   String result;
   try{result=b.sync();}
   catch(Exception e){result=e.getMessage()!=null&&e.getMessage().contains("配对")?e.getMessage():"暂未发现电脑 · 已保留记录，将自动重试";Job.plan(this,false);}
   final String info=result;
   if(result.startsWith("仍有"))Job.plan(this,false);
   runOnUiThread(()->{loading=false;syncLabel=info;if(isDestroyed()||isFinishing())return;if(!writing&&!setup&&syncState!=null){syncState.setText(info);list();}if(explicit)toast(info);});
  });
 }
 void render(){
  book=new Book(this);if(!book.key.isEmpty())Job.plan(this,true);
  if(fromShare)writing=true;
  buttons.clear();msg=null;syncState=null;
  screen++;generation++;handler.removeCallbacks(filter);shown=null;listing=null;saveDraft=null;
  hideKeyboard();
  FrameLayout root=new FrameLayout(this);root.setBackgroundColor(paper);
  scroll=new ScrollView(this);scroll.setVerticalScrollBarEnabled(false);scroll.setFillViewport(true);
  root.addView(scroll,new FrameLayout.LayoutParams(-1,-1));
  col=new LinearLayout(this);col.setFocusableInTouchMode(true);col.setOrientation(LinearLayout.VERTICAL);
  int gutter=getResources().getConfiguration().screenWidthDp>640?(getResources().getConfiguration().screenWidthDp-590)/2:18;
  col.setPadding(dp(gutter),dp(18),dp(gutter),dp(setup||writing?36:98));scroll.addView(col);setContentView(root);
  if(setup)pair();else if(writing)compose();else toolbar(root);
  if(writing||setup)appear(col,10);
 }
 interface Pick{void got(String choice);}
 void choose(String title,String[] options,Pick p){new AlertDialog.Builder(this).setTitle(title).setItems(options,(d,i)->p.got(options[i])).show();}
 void resetPage(){page=0;render();}
 void dates(){
  choose("按记录日期查看",new String[]{"不限","今天","昨天","前天","选择日期"},v->{
   Calendar c=Calendar.getInstance();
   if(v.equals("选择日期")){
    new DatePickerDialog(this,(picker,y,m,d)->{day=String.format(Locale.US,"%04d-%02d-%02d",y,m+1,d);resetPage();},c.get(1),c.get(2),c.get(5)).show();return;
   }
   c.add(5,v.equals("昨天")?-1:v.equals("前天")?-2:0);
   day=v.equals("不限")?"":new java.text.SimpleDateFormat("yyyy-MM-dd",Locale.US).format(c.getTime());resetPage();
  });
 }
 void header(String name,String action,Runnable run){
  LinearLayout r=new LinearLayout(this);r.setGravity(Gravity.CENTER_VERTICAL);place(r,0);
  TextView t=new TextView(this);t.setText(name);t.setTextColor(ink);t.setTextSize(29);t.setTypeface(Typeface.DEFAULT_BOLD);r.addView(t,new LinearLayout.LayoutParams(0,-2,1));
  TextView a=new TextView(this);a.setText(action);a.setTextColor(blue);a.setTextSize(16);a.setPadding(dp(8),dp(10),dp(8),dp(10));tap(a,Color.TRANSPARENT,18,run);a.setMinHeight(dp(48));r.addView(a);
 }
 void bar(String[] names,Runnable[] actions){
  LinearLayout row=new LinearLayout(this);place(row,10);
  for(int i=0;i<names.length;i++){
   final Runnable r=actions[i];TextView v=new TextView(this);v.setText(names[i]);v.setTextSize(14);v.setGravity(Gravity.CENTER);
   boolean lead=names[i].contains("随手记")||names[i].startsWith("★");v.setTextColor(lead?Color.WHITE:blue);
   rounded(v,lead?blue:Color.WHITE);v.setPadding(0,dp(10),0,dp(10));tap(v,lead?blue:Color.WHITE,14,r);
   LinearLayout.LayoutParams p=new LinearLayout.LayoutParams(0,-2,1);if(i>0)p.leftMargin=dp(6);row.addView(v,p);
  }
 }
 String state(String[] m){
  if(m[12].isEmpty())return "仅本机";
  if(!m[12].equals(book.peer))return "旧配对";
  return m[13].equals("1")?"待同步":m[16].equals("1")?"已保存":m[15].equals("1")?"待下载":"未下载";
 }
 void list(){
  if(setup||writing||listing==null||isDestroyed())return;
  int request=++generation;Book library=book;int current=page;
  String term=query,date=day,from=source,kind=category;boolean favorites=starred,newest=recent;
  searches.execute(()->{
   if(request!=generation)return;
   try{
    Feed next=new Feed(library,term,date,favorites,from,kind,newest,current);
    runOnUiThread(()->{
     if(isDestroyed()||request!=generation||listing==null||next.same(shown))return;
     Feed prior=shown;shown=next;
     showRows(next.rows,next.count,prior);if(prior==null)appear(listing,5);
    });
   }catch(Exception ex){runOnUiThread(()->{if(!isDestroyed()&&request==generation)toast("无法读取资料库，请重试");});}
  });
 }
 void showRows(List<String[]> rows,String count,Feed prior){
  Map<String,View> existing=new HashMap<>();
  if(prior!=null)for(int n=0;n<listing.getChildCount();n++){
   View v=listing.getChildAt(n);if(v.getTag() instanceof String[])existing.put(((String[])v.getTag())[0],v);
  }
  String today=offset(0),yesterday=offset(-1);
  listing.removeAllViews();LinearLayout base=col;col=listing;
  if(!"0".equals(count)){
   TextView pending=label(count+" 条待同步    ›",14,blue,0);
   tap(pending,0xffe1edff,15,()->{query=day=source="";starred=false;category="待同步";resetPage();});pending.setPadding(dp(16),dp(12),dp(12),dp(12));
  }
  if(rows.isEmpty()){
   boolean filtered=!day.isEmpty()||starred||!category.equals("全部")||!source.isEmpty()||!query.isEmpty();
   TextView hint=label(filtered?"没有匹配的记录":"还没有记录",19,ink,46);hint.setGravity(Gravity.CENTER);
   TextView help=label(filtered?"轻点这里清除筛选":"点右下角的「随手记」保存灵感",14,filtered?blue:sub,8);help.setGravity(Gravity.CENTER);help.setMinHeight(dp(48));
   if(filtered)tap(help,Color.TRANSPARENT,14,this::clearFilters);
  }
  int i=0;for(String[] m:rows){
   if(i++==20)break;
   View reuse=existing.get(m[0]);
   if(reuse!=null&&Arrays.equals((String[])reuse.getTag(),m)){place(reuse,10);continue;}
   LinearLayout card=new LinearLayout(this);card.setTag(m);card.setOrientation(LinearLayout.VERTICAL);tap(card,Color.WHITE,19,()->detail(m[0]));
   card.setPadding(dp(16),dp(15),dp(16),dp(14));place(card,10);col=card;
   LinearLayout line=new LinearLayout(this);line.setGravity(Gravity.CENTER_VERTICAL);place(line,0);
   int accent=m[14].equals("图片")?0xff078365:m[14].equals("链接")?0xff7448ba:blue;
   TextView kind=text(m[14],12,accent,true);kind.setBackground(shape((accent&0xffffff)|0x18000000,8));kind.setPadding(dp(9),dp(4),dp(9),dp(4));line.addView(kind);
   String stamp=recent?m[17]:m[1];
   String time=stamp.startsWith(today)?"今天":stamp.startsWith(yesterday)?"昨天":stamp.substring(5,10);
   TextView t=text("   "+(m[2].equals("A")?"手机":"电脑")+(m[10].equals("1")?" · 置顶":"")+(m[9].equals("1")?"  ★":""),12,sub,false);
   line.addView(t,new LinearLayout.LayoutParams(0,-2,1));line.addView(text(time+"  "+stamp.substring(11,16),12,sub,false));
   TextView summary=label(m[3].isEmpty()?m[4]:m[3],17,ink,10);summary.setMaxLines(3);summary.setEllipsize(TextUtils.TruncateAt.END);
   if(m[14].equals("图片")&&(m[16].equals("1")||m[18].equals("1")))picture(m,152);
   TextView meta=label(state(m)+(m[8].isEmpty()?"":"   ·   "+m[8])+(m[7].isEmpty()?"":"   ·   "+m[7]),12,m[13].equals("1")?0xffac5a09:sub,8);
   meta.setMaxLines(1);meta.setEllipsize(TextUtils.TruncateAt.END);
   if(!m[4].isEmpty())card.setOnLongClickListener(v->{((android.content.ClipboardManager)getSystemService(CLIPBOARD_SERVICE)).setPrimaryClip(ClipData.newPlainText("SailDrop",m[4]));toast("文字已复制");return true;});
   col=listing;
  }
  if(page>0||rows.size()>20)bar(new String[]{"上一页","第 "+(page+1)+" 页","下一页"},new Runnable[]{()->{if(page>0){page--;render();}},()->{},()->{if(rows.size()>20){page++;render();}}});
  col=base;
 }
 void picture(String[] m,int h){
  ImageView image=new ImageView(this);image.setScaleType(h==240?ImageView.ScaleType.FIT_CENTER:ImageView.ScaleType.CENTER_CROP);image.setBackground(shape(paper,13));image.setClipToOutline(true);
  LinearLayout.LayoutParams p=new LinearLayout.LayoutParams(-1,dp(h));p.topMargin=dp(8);col.addView(image,p);
  File file=book.file(m[0],m[16].equals("0"));
  int version=screen;String key=file.getName()+":"+h;
  Bitmap cached=cache.get(key);if(cached!=null){image.setImageBitmap(cached);return;}
  images.execute(()->{
   if(isDestroyed()||version!=screen)return;
   BitmapFactory.Options o=new BitmapFactory.Options();o.inJustDecodeBounds=true;BitmapFactory.decodeFile(file.toString(),o);o.inJustDecodeBounds=false;
   o.inSampleSize=Feed.sample(o.outWidth,o.outHeight,Math.min(h==240?1280:640,dp(h)*2));
   Bitmap bmp=BitmapFactory.decodeFile(file.toString(),o);runOnUiThread(()->{if(isDestroyed()||version!=screen)return;if(bmp==null)image.setVisibility(View.GONE);else{cache.put(key,bmp);image.setImageBitmap(bmp);appear(image,0);}});
  });
 }
 void detail(String id){
  String[] m=book.one(id);if(m==null)return;
  LinearLayout old=col;ScrollView sv=new ScrollView(this);
  col=new LinearLayout(this);col.setPadding(dp(18),0,dp(18),dp(12));col.setOrientation(LinearLayout.VERTICAL);sv.addView(col);
  AlertDialog dialog=new AlertDialog.Builder(this).setTitle(m[14]+" · "+state(m)).setView(sv).setNegativeButton("关闭",null).create();
  label("记录  "+m[1]+"\n本机保存  "+m[17],13,sub,12);
  if(!m[3].isEmpty())label(m[3]+"   "+m[5]+" B",15,ink,10);
  if(m[14].equals("图片"))picture(m,240);
  if(!m[4].isEmpty()){
   TextView body=label(m[4],17,ink,10);body.setTextIsSelectable(true);body.setAutoLinkMask(1);body.setText(m[4]);
   button("复制文字",false,()->{((android.content.ClipboardManager)getSystemService(CLIPBOARD_SERVICE)).setPrimaryClip(ClipData.newPlainText("SailDrop",m[4]));toast("已复制");});
  }
  if(!m[3].isEmpty()){
   if(m[16].equals("1"))button("另存到手机…",true,()->{exportId=id;try{startActivityForResult(new Intent(Intent.ACTION_CREATE_DOCUMENT).addCategory(Intent.CATEGORY_OPENABLE).setType("application/octet-stream").putExtra(Intent.EXTRA_TITLE,m[3]),8);}catch(Exception e){toast("没有可用的保存位置");}});
   else if(m[12].equals(book.peer))button("下载原件到资料库",true,()->{Book.db.execSQL("UPDATE msg SET want=1 WHERE id=?",new Object[]{id});dialog.dismiss();Job.plan(this,false);sync(true);});
  }
  EditText note=edit(m[7],"备注",true),tags=edit(m[8],"标签，空格分隔",false);
  CheckBox star=new CheckBox(this),pinBox=new CheckBox(this);star.setText("收藏");pinBox.setText("置顶");star.setChecked(m[9].equals("1"));pinBox.setChecked(m[10].equals("1"));place(star,5);place(pinBox,0);
  button("保存修改",true,()->{try{book.edit(m,note.getText().toString(),tags.getText().toString(),star.isChecked(),pinBox.isChecked());dialog.dismiss();list();if(!m[12].isEmpty()){Job.plan(this,false);sync(false);}}catch(Exception e){toast(e.getMessage());}});
  col=old;dialog.show();
 }
 @Override protected void onActivityResult(int code,int result,Intent i){
  super.onActivityResult(code,result,i);if(result!=RESULT_OK||i==null)return;
  if(code==7){read(i);render();}
  if(code==8&&i.getData()!=null&&!exportId.isEmpty()){
   final File f=book.file(exportId,false);
   new Thread(()->{try(InputStream in=new FileInputStream(f);OutputStream out=getContentResolver().openOutputStream(i.getData())){
    Wire.copy(in,out,f.length());out.flush();runOnUiThread(()->toast("文件已保存"));
   }catch(Exception e){runOnUiThread(()->toast("保存失败，请重试"));}}).start();
  }
 }
 String draftNote="",draftTags="";int chosen=0;
 void compose(){
  header("随手记","返回",()->{if(saveDraft!=null)saveDraft.run();if(fromShare)finish();else{writing=false;render();}});
  msg=edit(draft,"输入文字、网址或附件说明",true);
  EditText note=edit(draftNote,"添加备注（可选）",false),tags=edit(draftTags,"标签，空格分隔",false);
  StringBuilder names=new StringBuilder();for(int i=0;i<Math.min(4,data.size());i++)names.append(name(data.get(i))).append("\n");
  if(!data.isEmpty())label(names+"共 "+data.size()+" 个文件",15,ink,12);
  Runnable remember=()->{draft=msg.getText().toString();draftNote=note.getText().toString();draftTags=tags.getText().toString();};
  saveDraft=remember;msg.setMinLines(6);msg.setLineSpacing(dp(4),1);
  button(data.isEmpty()?"添加图片或文件":"清空所选附件",false,()->{
   saveDraft.run();if(!data.isEmpty()){data.clear();render();return;}
   try{startActivityForResult(new Intent(Intent.ACTION_OPEN_DOCUMENT).addCategory(Intent.CATEGORY_OPENABLE).setType("*/*").putExtra(Intent.EXTRA_ALLOW_MULTIPLE,true),7);}catch(Exception ex){toast("请使用系统分享");}
  });
  Spinner mode=new Spinner(this);
  mode.setAdapter(new ArrayAdapter<String>(this,android.R.layout.simple_spinner_dropdown_item,new String[]{"保存并同步到电脑","仅存本机"}));mode.setSelection(book.key.isEmpty()?1:chosen);mode.setMinimumHeight(dp(48));place(mode,14);saveDraft=()->{remember.run();chosen=mode.getSelectedItemPosition();};
  button("保存",true,()->{
   remember.run();chosen=mode.getSelectedItemPosition();
   if(draft.trim().isEmpty()&&data.isEmpty()){toast("请添加内容");return;}
   if(data.size()>100){toast("每批最多 100 个文件");return;}
   int what=chosen==1?0:1;busy=true;status.setText("保存中…");
   ArrayList<Wire.Source> files=new ArrayList<>();
   for(Uri u:data)files.add(new Wire.Source(){public String name(){return Send.this.name(u);}public InputStream open()throws Exception{return getContentResolver().openInputStream(u);}public void progress(long n){}});
   Book b=book;
   new Thread(()->{try{
    b.create(draft,draftNote,draftTags,what,files);
    if(what==1){
     Job.plan(this,false);Job.pool.execute(()->{
      String result;try{result=b.sync();}catch(Exception ignored){result="已保存到手机 · 等待连接电脑";}
      final String notice=result;
      runOnUiThread(()->{if(!isDestroyed()&&!isFinishing()&&!writing&&!setup){syncLabel=notice;if(syncState!=null)syncState.setText(notice);list();}});
     });
    }
    runOnUiThread(()->{busy=false;toast(what==0?"仅存本机":"手机已保存，等待同步");if(fromShare){finish();return;}draft=draftNote=draftTags="";data.clear();chosen=0;writing=false;source=query=day="";category="全部";starred=false;resetPage();});
   }catch(Exception e){runOnUiThread(()->{busy=false;status.setText("未保存 · "+e.getMessage());});}}).start();
  });status=label("",15,blue,10);
 }
 @Override public void onBackPressed(){
  if(busy)return;
  if(saveDraft!=null)saveDraft.run();
  if(!fromShare&&(writing||setup)){writing=false;setup=false;render();}else super.onBackPressed();
 }
 void pair(){
  header("连接电脑","资料库",()->{setup=false;render();});
  label(book.key.isEmpty()?"首次配对请用可信 Wi-Fi，核对电脑显示的地址及指纹。":"已配对 · 换 Wi-Fi 后自动查找电脑。若网络阻止发现，可手动更新下方地址，无需解除配对。",14,sub,12);
  label("电脑地址与配对指纹",13,sub,20);
  ip=edit(host,"电脑局域网地址",false);pin=edit(finger.length()>16?finger.substring(0,16):finger,"前 16 位电脑指纹",false);
  button(book.key.isEmpty()?"请求配对":"验证并更新地址",true,this::connect);
  status=label("",16,blue,12);
  if(!book.key.isEmpty()){
   LinearLayout advanced=new LinearLayout(this);advanced.setOrientation(LinearLayout.VERTICAL);
   button("异地同步设置  ·  Tailscale",false,()->advanced.setVisibility(advanced.getVisibility()==View.VISIBLE?View.GONE:View.VISIBLE));
   LinearLayout original=col;place(advanced,0);advanced.setVisibility(View.GONE);col=advanced;
   label("两端登录同一个私有网络，打开电脑的异地通道。留空时将尝试在局域网同步中获取电脑的 Tailscale 地址。",14,sub,8);
   EditText tail=edit(store.getString("tail",""),"电脑的 100.x 地址",false);
   CheckBox allow=new CheckBox(this);allow.setText("允许异地连接（可能使用流量）");allow.setChecked(store.getBoolean("remote",true));place(allow,8);
   button("保存连接设置",false,()->{String t=tail.getText().toString().trim();if(!t.isEmpty()&&(!Wire.valid(t)||!t.startsWith("100."))){toast("请核对 Tailscale 地址");return;}store.edit().putString("tail",t).putBoolean("remote",allow.isChecked()).apply();host=book.ip;finger=book.pin;setup=false;render();sync(true);});
   col=original;
   button("解除此手机配对",false,()->new AlertDialog.Builder(this).setTitle("保留本机历史并断开？").setMessage("旧消息不会自动发送给新配对设备。电脑端也需解除原配对。").setPositiveButton("断开",(d,w)->{store.edit().clear().commit();host=finger="";render();}).setNegativeButton("取消",null).show());
  }
 }
 void connect(){
  String addr=ip.getText().toString().trim(),prefix=pin.getText().toString().trim().toLowerCase(Locale.US);
  if(!Wire.valid(addr)||addr.startsWith("100.")||!prefix.matches("[a-f0-9]{16}")){toast("检查局域网地址和16位指纹");return;}
  String fp=finger.startsWith(prefix)?finger:prefix;
  if(!book.key.isEmpty()&&!book.pin.equals(fp)){toast("请先解除旧配对");return;}
  busy=true;String code=String.format(Locale.US,"%06d",new SecureRandom().nextInt(1000000));
  if(getCurrentFocus()!=null)((android.view.inputmethod.InputMethodManager)getSystemService(INPUT_METHOD_SERVICE)).hideSoftInputFromWindow(getCurrentFocus().getWindowToken(),0);
  status.setText(book.key.isEmpty()?"请在电脑核对  "+code+"  并允许配对":"正在验证…");
  new Thread(()->{try{
   Wire w=new Wire();String result=w.request(addr,fp,book.key.isEmpty()?"PAIR":"TEST:"+book.key,code,null);
   if(result.equals("OK"))result="KEY:"+book.key;
   if(!result.matches("KEY:[a-f0-9]{64}"))throw new IOException(result);
   if(!store.edit().putString("ip",addr).putString("pin",w.verified).putString("key",result.substring(4)).commit())throw new IOException("无法保存配对");
   runOnUiThread(()->{busy=false;host=addr;finger=w.verified;setup=false;render();sync(true);});
  }catch(Exception e){runOnUiThread(()->{busy=false;status.setText("连接失败，请核对地址、指纹与配对状态。"+e.getMessage());});}}).start();
 }
}

package local.saildrop.two;
import android.app.job.*;
import android.content.*;
import java.util.concurrent.*;
public final class Job extends JobService{
 static final ExecutorService pool=Executors.newSingleThreadExecutor();
 public static void plan(Context c,boolean periodic){
  try{
   JobScheduler s=(JobScheduler)c.getSystemService(Context.JOB_SCHEDULER_SERVICE);
   int id=periodic?122:123;
   JobInfo.Builder b=new JobInfo.Builder(id,new ComponentName(c,Job.class)).setRequiredNetworkType(JobInfo.NETWORK_TYPE_ANY).setPersisted(true);
   if(periodic){if(s.getPendingJob(id)!=null)return;b.setPeriodic(20*60*1000L);}
   else b.setMinimumLatency(15000).setBackoffCriteria(30000,JobInfo.BACKOFF_POLICY_EXPONENTIAL);
   s.schedule(b.build());
  }catch(RuntimeException ignored){}
 }
 @Override public boolean onStartJob(JobParameters p){
  pool.execute(()->{boolean retry=false;try{String result=new Book(this).sync();retry=result.startsWith("正在")||result.startsWith("仍有");}catch(Exception ex){retry=true;}jobFinished(p,retry&&p.getJobId()==123);});return true;
 }
 @Override public boolean onStopJob(JobParameters p){return p.getJobId()==123;}
}

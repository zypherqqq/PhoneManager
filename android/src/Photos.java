package local.phonemanager.companion;
import android.app.job.*;
import android.content.*;
import android.database.Cursor;
import android.net.*;
import android.os.*;
import android.provider.MediaStore;
import java.io.*;
public class Photos extends JobService {
 static final Uri ROOT=MediaStore.Images.Media.EXTERNAL_CONTENT_URI;
 static JobInfo.Builder job(Context c,int id){return new JobInfo.Builder(id,new ComponentName(c,Photos.class)).setRequiredNetworkType(JobInfo.NETWORK_TYPE_ANY);}
 static void watch(Context c){
  c.getSystemService(JobScheduler.class).schedule(job(c,31).addTriggerContentUri(new JobInfo.TriggerContentUri(ROOT,1)).setTriggerContentUpdateDelay(1500).setTriggerContentMaxDelay(6000).build());
 }
 static void enable(Context c,boolean on){
  SharedPreferences p=Link.prefs(c);JobScheduler j=c.getSystemService(JobScheduler.class);
  if(!on){p.edit().putBoolean("auto",false).apply();j.cancelAll();return;}
  p.edit().putLong("since",System.currentTimeMillis()/1000).putLong("last",0).putBoolean("auto",true).apply();
  j.schedule(job(c,32).setPeriodic(900000).setPersisted(true).build());watch(c);
 }
 static boolean send(Context c,Uri uri,String key)throws IOException{
  try(InputStream in=c.getContentResolver().openInputStream(uri)){return in!=null&&Link.send(c,2,in,key);}
 }
 static synchronized void sync(Context c){
  SharedPreferences p=Link.prefs(c);String key=p.getString("key","");
  if(!p.getBoolean("auto",false)||key.isEmpty())return;
  long t=p.getLong("since",0),id=p.getLong("last",0);
  try(Cursor rows=c.getContentResolver().query(ROOT,new String[]{"_id","date_added","_size","mime_type"},
   "(date_added > ? OR (date_added = ? AND _id > ?))"+(Build.VERSION.SDK_INT>=29?" AND is_pending=0":""),
   new String[]{""+t,""+t,""+id},"date_added ASC, _id ASC")){
   int count=0;
   while(rows!=null&&rows.moveToNext()&&count++<40&&p.getBoolean("auto",false)&&key.equals(p.getString("key",""))){
    long next=rows.getLong(0);
    if(rows.getLong(2)<=0)return;
    String mime=rows.getString(3);
    if(rows.getLong(2)<=64L*1024*1024&&mime!=null&&mime.matches("image/(jpeg|png|webp|gif|heic|heif|avif|tiff)")){
     if(!send(c,ContentUris.withAppendedId(ROOT,next),key))return;
    }
    if(!key.equals(p.getString("key",""))||!p.getBoolean("auto",false))return;
    p.edit().putLong("since",rows.getLong(1)).putLong("last",next).apply();
   }
  }catch(Exception ignored){}
 }
 public boolean onStartJob(JobParameters args){
  new Thread(()->{sync(this);new Handler(Looper.getMainLooper()).post(()->{
   jobFinished(args,false);
   if(Link.prefs(this).getBoolean("auto",false))watch(this);
  });}).start();return true;
 }
 public boolean onStopJob(JobParameters args){return Link.prefs(this).getBoolean("auto",false);}
}

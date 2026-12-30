package local.phonemanager.companion;
import android.service.notification.*;
import android.app.Notification;
import android.content.*;
import java.io.*;
import java.util.concurrent.*;
import org.json.JSONObject;
public class Relay extends NotificationListenerService {
 final ExecutorService queue=new ThreadPoolExecutor(1,1,20,TimeUnit.SECONDS,new ArrayBlockingQueue<Runnable>(24),new ThreadPoolExecutor.DiscardOldestPolicy());
 public void onNotificationPosted(StatusBarNotification s){
  SharedPreferences p=Link.prefs(this);
  if(!p.getBoolean("relay",false)||s.isOngoing()||s.getPackageName().equals(getPackageName()))return;
  Notification n=s.getNotification();
  if((n.flags&Notification.FLAG_GROUP_SUMMARY)!=0||n.visibility==Notification.VISIBILITY_SECRET)return;
  String pkg=s.getPackageName(),app=pkg;
  try{app=getPackageManager().getApplicationLabel(getPackageManager().getApplicationInfo(pkg,0)).toString();}catch(Exception ignored){}
  try{
   final String key=p.getString("key","");
   boolean detail=p.getBoolean("detail",false);
   final byte[] msg=new JSONObject().put("app",app).put("pkg",pkg).put("id",s.getKey().hashCode())
    .put("title",detail?n.extras.getCharSequence(Notification.EXTRA_TITLE,"").toString():"")
    .put("body",detail?n.extras.getCharSequence(Notification.EXTRA_TEXT,"").toString():"").toString().getBytes("UTF-8");
   queue.execute(()->{if(p.getBoolean("relay",false)&&(!detail||p.getBoolean("detail",false)))Link.send(this,1,new ByteArrayInputStream(msg),key);});
  }catch(Exception ignored){}
 }
 public void onDestroy(){queue.shutdownNow();super.onDestroy();}
}

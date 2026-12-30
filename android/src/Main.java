package local.phonemanager.companion;
import android.app.*;
import android.os.*;
import android.content.*;
import android.net.*;
import android.view.*;
import android.widget.*;
import android.graphics.drawable.*;
import android.provider.Settings;
import java.io.*;
import java.util.*;
public class Main extends Activity {
 LinearLayout root,box;SharedPreferences p;EditText ip,key;TextView state;Switch auto,relay,detail;Button pair;boolean updating;
 int dp(int n){return Math.round(n*getResources().getDisplayMetrics().density);}
 void surface(View v,int color,int r){GradientDrawable d=new GradientDrawable();d.setColor(color);d.setCornerRadius(dp(r));v.setBackground(d);}
 TextView label(String s,int size){TextView v=new TextView(this);v.setText(s);v.setTextSize(size);v.setTextColor(size>=18?0xfff3f6ff:0xffb7c6de);v.setPadding(0,dp(5),0,dp(8));box.addView(v);return v;}
 void card(String name){box=new LinearLayout(this);box.setOrientation(1);surface(box,0xff1a1d25,18);box.setPadding(dp(18),dp(12),dp(18),dp(15));LinearLayout.LayoutParams l=new LinearLayout.LayoutParams(-1,-2);l.topMargin=dp(15);root.addView(box,l);label(name,20);}
 Button button(String name,View.OnClickListener fn){Button b=new Button(this);b.setText(name);b.setAllCaps(false);b.setTextColor(-1);surface(b,0xff345fce,12);b.setOnClickListener(fn);LinearLayout.LayoutParams l=new LinearLayout.LayoutParams(-1,dp(48));l.topMargin=dp(9);box.addView(b,l);return b;}
 EditText input(String hint){EditText e=new EditText(this);e.setHint(hint);e.setSingleLine();e.setInputType(0x80001);box.addView(e);return e;}
 Switch toggle(String s){Switch v=new Switch(this);v.setText(s);v.setMinHeight(dp(50));v.setTextSize(16);box.addView(v);return v;}
 boolean access(){return getSystemService(NotificationManager.class).isNotificationListenerAccessGranted(new ComponentName(this,Relay.class));}
 boolean images(){return checkSelfPermission(Build.VERSION.SDK_INT>=33?"android.permission.READ_MEDIA_IMAGES":"android.permission.READ_EXTERNAL_STORAGE")==0;}
 void update(){
  updating=true;boolean ok=p.contains("key");relay.setEnabled(ok);auto.setEnabled(ok);
  relay.setChecked(ok&&access()&&p.getBoolean("relay",false));detail.setEnabled(relay.isChecked());detail.setChecked(p.getBoolean("detail",false));
  auto.setChecked(ok&&images()&&p.getBoolean("auto",false));updating=false;
 }
 protected void onResume(){super.onResume();if(!access())p.edit().remove("relay").apply();if(!images()&&p.getBoolean("auto",false))Photos.enable(this,false);update();}
 protected void onCreate(Bundle saved){
  super.onCreate(saved);p=Link.prefs(this);
  ScrollView scroll=new ScrollView(this);scroll.setBackgroundColor(0xff101217);
  root=box=new LinearLayout(this);root.setOrientation(1);root.setPadding(dp(16),dp(24),dp(16),dp(32));scroll.addView(root);setContentView(scroll);
  if(Build.VERSION.SDK_INT>=35)scroll.setOnApplyWindowInsetsListener((v,i)->{v.setPadding(0,i.getSystemWindowInsetTop(),0,i.getSystemWindowInsetBottom());return i;});
  label("PhoneManager",29);label("Android   /   Подключение по Wi-Fi",15);
  card("Компьютер");label("На ПК открой «Настройки → Android». Введи IP и код только своего ПК. Передача шифруется.",15);
  ip=input("IP компьютера");ip.setText(p.getString("ip",""));key=input("Код подключения");key.setInputType(129);
  state=label(p.contains("key")?"Сохранён ПК • "+p.getString("ip",""):"Нет подключения",15);
  pair=button("Проверить и подключить",v->{
   String host=ip.getText().toString().trim(),k=key.getText().toString().replaceAll("[ -]","").toLowerCase(Locale.ROOT);
   final String secret=k.isEmpty()?p.getString("key",""):k;
   if(!Link.valid(host,secret)){state.setText("Проверь IP и код из 32 символов");return;}
   state.setText("Проверка…");pair.setEnabled(false);
   new Thread(()->{boolean ok=Link.post(this,host,secret,0,new ByteArrayInputStream(new byte[0]));
    runOnUiThread(()->{pair.setEnabled(true);if(ok){
     if(!secret.equals(p.getString("key",""))){Photos.enable(this,false);p.edit().clear().apply();}
     p.edit().putString("ip",host).putString("key",secret).apply();key.setText("");update();}
     state.setText(ok?"ПК ответил • "+host:"Нет ответа. Проверь Wi-Fi, код и приём на ПК.");});}).start();
  });
  Button forget=button("Отключить и забыть ПК",v->{if(!pair.isEnabled())return;Photos.enable(this,false);p.edit().clear().apply();key.setText("");ip.setText("");state.setText("ПК отключён");update();});surface(forget,0xff283248,12);
  card("Уведомления");label("Системный доступ позволяет читать уведомления. После выдачи доступа включи пересылку ниже. Текст может содержать личные сообщения и коды.",14);
  button("Доступ к уведомлениям",v->startActivity(new Intent(Settings.ACTION_NOTIFICATION_LISTENER_SETTINGS)));
  relay=toggle("Пересылать уведомления");detail=toggle("Включать заголовок и текст");
  relay.setOnCheckedChangeListener((v,on)->{if(updating)return;if(on&&!access())toast("Сначала разреши доступ к уведомлениям");p.edit().putBoolean("relay",on&&access()).apply();update();});
  detail.setOnCheckedChangeListener((v,on)->{if(!updating)p.edit().putBoolean("detail",on).apply();});
  card("Фотографии");auto=toggle("Новые фото и скриншоты");
  label("Автоматически копировать все новые изображения из галереи на этот ПК по Wi-Fi. Android может задерживать отправку. Для отдельных фото используй кнопку ниже.",14);
  auto.setOnCheckedChangeListener((v,on)->{if(updating)return;if(on&&!images()){requestPermissions(new String[]{Build.VERSION.SDK_INT>=33?"android.permission.READ_MEDIA_IMAGES":"android.permission.READ_EXTERNAL_STORAGE"},4);return;}Photos.enable(this,on);update();});
  button("Выбрать фото для отправки",v->{if(!p.contains("key")){toast("Подключи ПК");return;}startActivityForResult(new Intent(Intent.ACTION_OPEN_DOCUMENT).setType("image/*").addCategory(Intent.CATEGORY_OPENABLE).putExtra(Intent.EXTRA_ALLOW_MULTIPLE,true),9);});
 }
 void toast(String text){Toast.makeText(this,text,Toast.LENGTH_LONG).show();}
 public void onRequestPermissionsResult(int request,String[] perms,int[] results){super.onRequestPermissionsResult(request,perms,results);if(request==4&&images()&&p.contains("key"))Photos.enable(this,true);else toast("Для автозагрузки нужен полный доступ к фото");update();}
 protected void onActivityResult(int req,int code,Intent data){super.onActivityResult(req,code,data);if(req!=9||code!=RESULT_OK||data==null)return;
  ArrayList<Uri> list=new ArrayList<>();ClipData clip=data.getClipData();if(clip!=null){for(int i=0;i<clip.getItemCount();i++)list.add(clip.getItemAt(i).getUri());}else list.add(data.getData());
  String k=p.getString("key","");new Thread(()->{int sent=0;for(Uri uri:list)try{if("content".equals(uri.getScheme())&&Photos.send(this,uri,k))sent++;}catch(Exception ignored){}
  String result="Получено на ПК: "+sent+" из "+list.size();runOnUiThread(()->toast(result));}).start();
 }
}

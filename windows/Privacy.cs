using System;
using System.IO;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;
using System.Windows.Controls;
using System.Windows.Media;
using System.Collections.Generic;
using System.Linq;
using System.Diagnostics;
using System.Text;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using Forms=System.Windows.Forms;
partial class PhoneManager {
 [DllImport("user32.dll",SetLastError=true)]static extern bool SetWindowDisplayAffinity(IntPtr window,uint affinity);
 [DllImport("user32.dll",SetLastError=true)]static extern bool GetWindowDisplayAffinity(IntPtr window,out uint affinity);
 [DllImport("user32.dll")]static extern int GetWindowLong(IntPtr hwnd,int index);
 [DllImport("user32.dll")]static extern int SetWindowLong(IntPtr hwnd,int index,int style);
 [DllImport("user32.dll")]static extern bool RegisterHotKey(IntPtr hwnd,int id,uint modifiers,uint key);
 [DllImport("user32.dll")]static extern bool UnregisterHotKey(IntPtr hwnd,int id);
 const int shortcut=7781;
 bool hotkey,manualPause,hidden,shieldOK,checking,activeStream,discordOpen,obsOpen;
 bool protect=true,autoObs,autoDiscord,autoOther,allowNew=true;
 string otherName="";
 Window banner;
 DispatcherTimer dismiss=new DispatcherTimer(),watch=new DispatcherTimer();
 Forms.MenuItem pauseMenu;
 Dictionary<string,bool> rules=new Dictionary<string,bool>(StringComparer.OrdinalIgnoreCase);
 HashSet<string> seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
 static string[] common={"com.apple.MobileSMS","com.apple.mobilemail","com.apple.mobilephone","com.apple.reminders","com.apple.mobilecal","ph.telegra.Telegraph","net.whatsapp.WhatsApp","ru.mail.mailapp","com.microsoft.Office.Outlook","com.vk.vkclient","com.hammerandchisel.Discord","com.google.Gmail","com.burbn.instagram",""};
 string RuleFile(){return Path.Combine(Path.GetDirectoryName(config),"privacy-v2.ini");}
 void SaveRules(){
  try{
   Directory.CreateDirectory(Path.GetDirectoryName(config));
   var l=new List<string>{String.Concat(new[]{protect,autoObs,autoDiscord,autoOther,allowNew,manualPause}.Select(b=>b?"1":"0"))};
   foreach(var kv in rules)l.Add((kv.Value?"1":"0")+(seen.Contains(kv.Key)?"1":"0")+Convert.ToBase64String(Encoding.UTF8.GetBytes(kv.Key)));
   File.WriteAllLines(RuleFile(),l);
   Text("RuleStatus","Сохранено на этом ПК");
  }catch{Text("RuleStatus","Не удалось записать настройки. Изменения действуют до выхода.");}
 }
 void ReadRules(){
  try{
   if(File.Exists(RuleFile())){
    var l=File.ReadAllLines(RuleFile());var bits=l[0];
    if(bits.Length!=6)throw new FormatException();
    protect=bits[0]=='1';autoObs=bits[1]=='1';autoDiscord=bits[2]=='1';autoOther=bits[3]=='1';allowNew=bits[4]=='1';manualPause=bits[5]=='1';
    foreach(var row in l.Skip(1)){
     if(row.Length<2)continue;
     string key=Encoding.UTF8.GetString(Convert.FromBase64String(row.Substring(2)));
     rules[key]=row[0]=='1';if(row[1]=='1')seen.Add(key);
    }
   }
  }catch{protect=true;manualPause=true;allowNew=false;}
  foreach(string id in common)if(!rules.ContainsKey(id))rules[id]=id!=""&&allowNew;
 }
 string Friendly(string id){return id.StartsWith("android.")?"Android • "+id.Substring(8):id==""?"Без идентификатора приложения":AppName(id);}
 bool Accept(string id){
  bool updated=seen.Add(id);
  if(!rules.ContainsKey(id)){rules[id]=allowNew;updated=true;}
  if(updated){SaveRules();RefreshApps();}
  return rules[id];
 }
 void RefreshApps(){
  var root=Get<StackPanel>("Apps");root.Children.Clear();
  string q=Get<TextBox>("Search").Text.Trim();
  int n=0;
  foreach(string key in rules.Keys.OrderByDescending(k=>seen.Contains(k)).ThenBy(k=>Friendly(k))){
   if((Friendly(key)+" "+key).IndexOf(q,StringComparison.OrdinalIgnoreCase)<0)continue;
   string id=key;
   var checkbox=new CheckBox{Content=Friendly(key),IsChecked=rules[key],VerticalContentAlignment=VerticalAlignment.Center,Margin=new Thickness(0,8,0,8)};
   var row=new DockPanel();
   var hint=new TextBlock{Text=seen.Contains(key)?"Получено с телефона":"В списке по умолчанию",Foreground=(Brush)w.Resources["Muted"],FontSize=12,VerticalAlignment=VerticalAlignment.Center};
   DockPanel.SetDock(hint,Dock.Right);row.Children.Add(hint);AttachIcon(row,id);row.Children.Add(checkbox);
   checkbox.Click+=(s,e)=>{rules[id]=checkbox.IsChecked==true;ApplyRules();};
   root.Children.Add(row);n++;
  }
  if(n==0)root.Children.Add(new TextBlock{Text="Ничего не найдено",Margin=new Thickness(0,12,0,12)});
  CountRules();
 }
 void CountRules(){Text("AppCount","Разрешено "+rules.Values.Count(x=>x)+" из "+rules.Count);}
 void ApplyRules(){
  CloseBanner();history.RemoveAll(x=>!rules.ContainsKey(x.key)||!rules[x.key]);Render();CountRules();SaveRules();
 }
 void All(bool on){
  foreach(var id in rules.Keys.ToArray())rules[id]=on;
  allowNew=on;Get<CheckBox>("AllowNew").IsChecked=on;ApplyRules();RefreshApps();
 }
 static bool Affinity(Window window,bool enabled){
  try{
   var hwnd=new WindowInteropHelper(window).EnsureHandle();
   uint flags;
   return SetWindowDisplayAffinity(hwnd,enabled?17u:0u)&&GetWindowDisplayAffinity(hwnd,out flags)&&flags==(enabled?17u:0u);
  }catch{return false;}
 }
 void CloseBanner(){
  dismiss.Stop();var b=banner;banner=null;if(b!=null)b.Close();
 }
 static Brush ColorOf(string hex){return (Brush)new BrushConverter().ConvertFromString("#"+hex);}
 void SetPause(){
  manualPause=!manualPause;UpdateGuard();SaveRules();
 }
 void UpdateGuard(){
  string reason=manualPause?"Ручная пауза":protect&&!shieldOK?"Windows не подтвердила защиту":autoObs&&activeStream?"OBS":autoDiscord&&discordOpen?"Discord":autoOther&&otherName!=""?otherName:"";
  hidden=reason!="";
  if(hidden)CloseBanner();
  Get<ScrollViewer>("Scroller").Visibility=hidden?Visibility.Collapsed:Visibility.Visible;
  Get<TextBlock>("Empty").Visibility=!hidden&&history.Count==0?Visibility.Visible:Visibility.Collapsed;
  Get<TextBlock>("Paused").Visibility=hidden?Visibility.Visible:Visibility.Collapsed;
  Text("Paused","Лента и баннеры скрыты\n"+reason);
  Get<Button>("Pause").Content=manualPause?"Снять паузу":"Пауза";
  pauseMenu.Checked=manualPause;
  string state=hidden?"Пауза • "+reason:protect?"Исключение из захвата включено":"Исключение из захвата выключено";
  if(!hidden&&mode!=2)state=(protect?"Лента защищена":"Лента без защиты")+(mode==0?" • Windows без личных данных":" • Баннер Windows может попасть в запись");
  Text("ShieldStatus",state);Text("Guard",state);
  Text("AutoState",autoObs?(obsOpen?(activeStream?"OBS • идёт запись, трансляция или включён буфер":"OBS • запись не обнаружена"):"OBS не запущен"):"");
  Get<TextBlock>("Info").Visibility=hidden?Visibility.Collapsed:Visibility.Visible;
  Get<Button>("Test").IsEnabled=!hidden&&Get<CheckBox>("Pop").IsChecked==true;
 }
 static bool ObsState(string text){
  var active=new HashSet<string>();
  foreach(string line in text.Split('\n')){
   foreach(string type in new[]{"Recording","Streaming","Replay Buffer","Virtual Camera"}){
    if(line.Contains("==== "+type+" Start"))active.Add(type);
    if(line.Contains("==== "+type+" Stop"))active.Remove(type);
   }
  }return active.Count>0;
 }
 string logPath="";long logBytes=-1;bool lastObs;
 bool Recording(DateTime start){
  try{
   string dir=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),"obs-studio","logs");
   var file=new DirectoryInfo(dir).GetFiles("*.txt").OrderByDescending(x=>x.LastWriteTime).FirstOrDefault();
   if(file==null||file.LastWriteTime<start.AddSeconds(-5))return true;
   if(logPath!=file.FullName||logBytes!=file.Length){
    using(var stream=new FileStream(file.FullName,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete))
    using(var reader=new StreamReader(stream)){
     long size=stream.Length;
     lastObs=ObsState(reader.ReadToEnd());logPath=file.FullName;logBytes=size;
    }
   }return lastObs;
  }catch{return true;}
 }
 async void MonitorApps(){
  if(checking||closed||(!autoObs&&!autoDiscord&&!autoOther))return;
  checking=true;
  try{
   bool discord=false,obs=false,live=false;string other="";
   bool readObs=autoObs;
   await Task.Run(()=>{
    foreach(var p in Process.GetProcesses())using(p){
     try{
      var n=p.ProcessName.ToLowerInvariant();
      if(n=="discord"||n=="discordcanary"||n=="discordptb"||n=="vesktop")discord=true;
      if(n=="obs64"||n=="obs32"){obs=true;if(readObs)live=live||Recording(p.StartTime);}
      if(n=="streamlabs obs"||n=="streamlabs desktop"||n=="bdcam"||n=="xsplit.core"||n=="sharex"||n=="action"||n=="medal"||n=="screenrec")other=p.ProcessName;
     }catch{if(obs&&readObs)live=true;}
    }
   });
   if(!closed){activeStream=live;obsOpen=obs;discordOpen=discord;otherName=other;UpdateGuard();}
  }catch{if(!closed){activeStream=true;discordOpen=true;otherName="Статус неизвестен";UpdateGuard();}}
  finally{checking=false;}
 }
 IntPtr Messages(IntPtr hwnd,int msg,IntPtr a,IntPtr b,ref bool handled){
  if(msg==0x312&&a.ToInt32()==shortcut){SetPause();handled=true;}return IntPtr.Zero;
 }
 void SetupPrivacy(){
  ReadRules();RefreshApps();
  Get<TextBox>("Search").TextChanged+=(s,e)=>RefreshApps();
  Click("AllOn",()=>All(true));Click("AllOff",()=>All(false));
  var unknown=Get<CheckBox>("AllowNew");unknown.IsChecked=allowNew;unknown.Click+=(s,e)=>{allowNew=unknown.IsChecked==true;SaveRules();};
  var shield=Get<CheckBox>("Protect");var obs=Get<CheckBox>("Obs");var discord=Get<CheckBox>("Discord");var other=Get<CheckBox>("Other");
  shield.IsChecked=protect;obs.IsChecked=autoObs;discord.IsChecked=autoDiscord;other.IsChecked=autoOther;
  shield.Click+=(s,e)=>{CloseBanner();protect=shield.IsChecked==true;shieldOK=Affinity(w,protect);UpdateGuard();SaveRules();};
  foreach(var cb in new[]{obs,discord,other})cb.Click+=(s,e)=>{
   autoObs=obs.IsChecked==true;autoDiscord=discord.IsChecked==true;autoOther=other.IsChecked==true;
   if(autoObs)activeStream=true;if(autoDiscord)discordOpen=true;if(autoOther)otherName="Проверка захвата";MonitorApps();UpdateGuard();SaveRules();
  };
  pauseMenu=new Forms.MenuItem("Пауза уведомлений",(s,e)=>SetPause());tray.ContextMenu.MenuItems.Add(1,pauseMenu);
  Click("Pause",SetPause);
  dismiss.Interval=TimeSpan.FromSeconds(7);dismiss.Tick+=(s,e)=>ExitPill();
  watch.Interval=TimeSpan.FromMilliseconds(1000);watch.Tick+=(s,e)=>MonitorApps();
  w.SourceInitialized+=(s,e)=>{
   var hwnd=new WindowInteropHelper(w).Handle;HwndSource.FromHwnd(hwnd).AddHook(Messages);
   hotkey=RegisterHotKey(hwnd,shortcut,0x4003,0x48);
   Text("Key",hotkey?"Ctrl + Alt + H — скрыть или вернуть ленту и баннеры":"Сочетание занято. Используй кнопку «Пауза» или меню в трее.");
   if(autoObs)activeStream=true;if(autoDiscord)discordOpen=true;if(autoOther)otherName="Проверка захвата";shieldOK=Affinity(w,protect);UpdateGuard();MonitorApps();watch.Start();
  };
  w.Closed+=(s,e)=>{watch.Stop();CloseBanner();if(hotkey)UnregisterHotKey(new WindowInteropHelper(w).Handle,shortcut);};
 }
}










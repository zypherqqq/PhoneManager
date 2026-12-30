using System.Linq;
using System.Text;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Media;
using Forms=System.Windows.Forms;

[assembly: AssemblyTitle("PhoneManager")]
[assembly: AssemblyProduct("PhoneManager")]
[assembly: AssemblyVersion("2.5.0.0")]
partial class PhoneManager{
 [System.Runtime.InteropServices.DllImport("dwmapi.dll")]
 static extern int DwmSetWindowAttribute(IntPtr h,int attr,ref int val,int bytes);
 bool night=true;
 void Chrome(){
  try{int val=night?1:0;DwmSetWindowAttribute(new System.Windows.Interop.WindowInteropHelper(w).Handle,20,ref val,4);}catch{}
 }
 void Palette(){
  var names="Canvas Panel Field Soft Line Ink Muted Link Accent Success Warning".Split(' ');
  var colors=(night?"101217 1A1D25 13161D 283248 32394A F1F4FC A8B4CB 98BCFF 396BEC 71DFC2 F9BB7A":"F2F5FB FFFFFF F7F9FD E6EEFF D9E1EF 192639 50617A 2455BC 285BE0 107360 965214").Split(' ');
  for(int i=0;i<names.Length;i++){
   var color=(Color)ColorConverter.ConvertFromString("#"+colors[i]);
   var brush=w.Resources[names[i]] as SolidColorBrush;
   if(brush==null||brush.IsFrozen)w.Resources[names[i]]=new SolidColorBrush(color);else brush.Color=color;
  }
  var b=Get<Button>("Theme");b.Content=night?"\uE706":"\uE708";b.ToolTip=night?"Светлая тема":"Тёмная тема";
 }
 void InitTheme(){
  var path=System.IO.Path.Combine(System.IO.Path.GetDirectoryName(config),"theme.txt");
  try{night=!System.IO.File.Exists(path)||System.IO.File.ReadAllText(path)!="light";}catch{}
  Palette();w.SourceInitialized+=(s,e)=>Chrome();
  Click("Theme",()=>{night=!night;Palette();Chrome();Render();UpdatePreview();if(gallery!=null)gallery.Repaint();
   try{System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path));System.IO.File.WriteAllText(path,night?"dark":"light");}catch{MessageBox.Show(w,"Не удалось сохранить тему.");}
  });
 }
 Window w;
 Forms.NotifyIcon tray;
 CancellationTokenSource current;
 bool closed;int events,scan;

 List<string> ids=new List<string>();
 T Get<T>(string name){return (T)w.FindName(name);}
 void Click(string name,Action a){Get<Button>(name).Click+=(s,e)=>a();}
 void Text(string id,string s){Get<TextBlock>(id).Text=s;}
 void State(string s){Text("State",s);w.Title="PhoneManager • Bluetooth  |  "+s;}
 void Post(CancellationToken token,Action a){if(!closed&&!token.IsCancellationRequested)w.Dispatcher.BeginInvoke(new Action(()=>{if(!closed&&!token.IsCancellationRequested)a();}));}
 void Restore(){w.Show();w.WindowState=WindowState.Normal;w.Activate();}

 static string AppName(string app){
  switch(app.ToLowerInvariant()){
   case "com.apple.mobilemail":return "Почта";
   case "com.apple.mobilesms":return "Сообщения";
   case "com.apple.mobilephone":return "Телефон";
   case "com.apple.reminders":return "Напоминания";
   case "com.apple.mobilecal":return "Календарь";
   case "ph.telegra.telegraph":return "Telegram";
   case "net.whatsapp.whatsapp":return "WhatsApp";
   case "ru.mail.mailapp":return "Почта Mail";
   case "com.microsoft.office.outlook":return "Outlook";
   case "com.vk.vkclient":return "ВКонтакте";
   case "com.hammerandchisel.discord":return "Discord";
   case "com.google.gmail":return "Gmail";
   case "com.burbn.instagram":return "Instagram";
   case "ru.yandex.mail":return "Яндекс Почта";
   case "com.google.ios.youtube":return "YouTube";
   case "com.spotify.client":return "Spotify";
   case "com.openai.chat":return "ChatGPT";
   case "com.apple.mobileslideshow":return "Фото";
   case "com.apple.facetime":return "FaceTime";
   case "com.apple.weather":return "Погода";
   case "com.apple.mobiletimer":return "Часы";
   case "org.whispersystems.signal":return "Signal";
   case "com.zhiliaoapp.musically":return "TikTok";
   case "":return "iPhone";
   default:return app;
  }
 }
 class Item {
  public uint id;public string key,app,title,subtitle,body,time;
 }
 List<Item> history=new List<Item>();
 string[] fields={"Приложение","Заголовок или отправитель","Подзаголовок или тема","Текст уведомления","Время получения"};
 CheckBox[,] options=new CheckBox[2,5];
 bool initialized;
 string config=System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"PhoneManager","display.ini");
 bool On(int col,int row){return options[col,row].IsChecked==true;}
 int mode=2;
 string ModePath(){return System.IO.Path.Combine(System.IO.Path.GetDirectoryName(config),"banner-v22.ini");}
 void ModeInit(){
  try{var v=System.IO.File.ReadAllText(ModePath()).Trim();mode=v=="1"?1:v=="2"?2:0;}catch{}
  var box=Get<ComboBox>("Mode");box.SelectedIndex=mode;
  box.SelectionChanged+=(s,e)=>{
   if(box.SelectedIndex<0||box.SelectedIndex==mode)return;
   CloseBanner();mode=box.SelectedIndex;
   try{System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(config));System.IO.File.WriteAllText(ModePath(),mode.ToString());Text("Saved","Режим сохранён");}
   catch{Text("Saved","Не удалось сохранить режим после выхода.");}
   UpdatePreview();UpdateGuard();
  };
 }
 string[] BannerText(Item item){
  if(mode==0)return new[]{"PhoneManager","Новое уведомление на телефоне. Нажми, чтобы открыть ленту."};
  return Format(item,1);
 }
 Gallery gallery;
 bool exiting;
 void SelectPage(string name){
  foreach(var id in new[]{"FeedTab","Gallery","Prefs"}){
   var b=Get<Button>(id);
   b.SetResourceReference(Control.BackgroundProperty,id==name?"Accent":"Panel");
   if(id==name)b.Foreground=Brushes.White;
   else b.SetResourceReference(Control.ForegroundProperty,"Muted");
  }
 }
 void SetupLogin(){
  const string key=@"Software\Microsoft\Windows\CurrentVersion\Run";
  const string name="PhoneManager";
  var box=Get<CheckBox>("LoginStart");
  var command="\""+Assembly.GetExecutingAssembly().Location+"\" --tray";
  try{
   using(var run=Microsoft.Win32.Registry.CurrentUser.OpenSubKey(key))
    box.IsChecked=run!=null&&string.Equals(run.GetValue(name) as string,command,StringComparison.OrdinalIgnoreCase);
  }catch{box.IsEnabled=false;box.ToolTip="Нет доступа к настройкам запуска Windows.";}
  box.Click+=(s,e)=>{
   try{
    using(var run=Microsoft.Win32.Registry.CurrentUser.CreateSubKey(key)){
     if(box.IsChecked==true)run.SetValue(name,command);
     else if(string.Equals(run.GetValue(name) as string,command,StringComparison.OrdinalIgnoreCase))run.DeleteValue(name,false);
    }
   }catch(Exception err){box.IsChecked=box.IsChecked!=true;MessageBox.Show(w,err.Message,"Автозапуск");}
  };
 }
 void LeavePhotos(){
  if(gallery!=null)gallery.HidePage();Get<ContentControl>("Album").Visibility=Visibility.Collapsed;
 }
 void OpenPhotos(){
  CloseBanner();
  try{
   if(gallery==null)gallery=new Gallery(w,Get<ContentControl>("Album"),OpenFeed){Incoming=ReceiveAndroid};
   Get<Grid>("Options").Visibility=Visibility.Collapsed;Get<Grid>("Home").Visibility=Visibility.Collapsed;
   Get<ContentControl>("Album").Visibility=Visibility.Visible;gallery.ShowPage();SelectPage("Gallery");
  }catch(Exception e){MessageBox.Show(w,e.Message,"PhoneManager");}
 }
 void OpenFeed(){
  LeavePhotos();
  CloseBanner();Get<Grid>("Options").Visibility=Visibility.Collapsed;Get<Grid>("Home").Visibility=Visibility.Visible;
  SelectPage("FeedTab");Restore();Get<ScrollViewer>("Scroller").ScrollToTop();
 }
 void SetupOptions(){
  InitCompact();ModeInit();
  string bits="11111111111";
  try{var saved=System.IO.File.ReadAllText(config);if(saved.Length==11&&saved.All(x=>x=='0'||x=='1'))bits=saved;}catch{}
  var grid=Get<Grid>("Choices");
  for(int r=0;r<fields.Length;r++){
   grid.RowDefinitions.Add(new RowDefinition{Height=new GridLength(34)});
   var name=new TextBlock{Text=fields[r],VerticalAlignment=VerticalAlignment.Center};Grid.SetRow(name,r);grid.Children.Add(name);
   for(int col=0;col<2;col++){
    var cb=options[col,r]=new CheckBox{IsChecked=bits[1+col*5+r]=='1',HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center,ToolTip=fields[r]+(col==0?" в ленте":" в баннере")};
    System.Windows.Automation.AutomationProperties.SetName(cb,(string)cb.ToolTip);
    Grid.SetRow(cb,r);Grid.SetColumn(cb,1+col);grid.Children.Add(cb);
    cb.Click+=(s,e)=>Changed();
   }
  }
  var master=Get<CheckBox>("Pop");master.IsChecked=bits[0]=='1';master.Click+=(s,e)=>Changed();
  Click("Gallery",OpenPhotos);Click("Prefs",()=>{SelectPage("Prefs");LeavePhotos();CloseBanner();Get<Grid>("Options").Visibility=Visibility.Visible;Get<Grid>("Home").Visibility=Visibility.Collapsed;});
  Click("AndroidLink",AndroidTab);Click("FeedTab",OpenFeed);SelectPage("FeedTab");SetupLogin();
  Click("Test",()=>Popup(Sample()));
  initialized=true;UpdatePreview();
 }
 Item Sample(){return new Item{key="com.apple.mobilemail",app="Почта",title="Анна",subtitle="Планы на выходные",body="Встретимся в субботу в 12:00?",time=DateTime.Now.ToString("HH:mm")};}
 void Changed(){
  if(!initialized)return;CloseBanner();
  var b=new StringBuilder(Get<CheckBox>("Pop").IsChecked==true?"1":"0");
  for(int i=0;i<2;i++)for(int j=0;j<5;j++)b.Append(On(i,j)?"1":"0");
  try{System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(config));System.IO.File.WriteAllText(config,b.ToString());Text("Saved","Изменения сохранены");}catch{Text("Saved","Настройки действуют до выхода. Не удалось записать файл.");}
  UpdatePreview();Render();
 }
 void UpdatePreview(){
  bool enabled=Get<CheckBox>("Pop").IsChecked==true;
  for(int i=0;i<5;i++)options[1,i].IsEnabled=enabled&&mode!=0;
  Get<Button>("Test").IsEnabled=enabled&&!hidden;
    string[] example=BannerText(Sample());
  var preview=Get<ContentControl>("PillPreview");
  preview.Visibility=mode==2&&enabled?Visibility.Visible:Visibility.Collapsed;
  Get<WrapPanel>("CompactPrefs").Visibility=mode==2?Visibility.Visible:Visibility.Collapsed;
  preview.HorizontalAlignment=placement==0?HorizontalAlignment.Left:placement==2?HorizontalAlignment.Right:HorizontalAlignment.Center;
  preview.Content=mode==2&&enabled?Pill(Sample(),false):null;
  Get<Border>("OldPreview").Visibility=mode==2&&enabled?Visibility.Collapsed:Visibility.Visible;
  Text("ModeHint",mode==0?"Windows покажет только факт уведомления. Нажми на баннер, чтобы открыть ленту. Для показа полей выбери другой режим.":mode==1?"Внимание! Выбранные поля могут попасть на запись, в демонстрацию экрана и в Центр уведомлений Windows.":"Баннер появляется внизу экрана. При наведении таймер приостанавливается.");
  Get<TextBlock>("ModeHint").Foreground=(Brush)w.Resources[mode==1?"Warning":"Muted"];
  Text("Example",enabled?example[0]:"Баннеры отключены");Text("ExampleBody",enabled?example[1]:"");
 }
 static string Limit(string text,int length){
  if(text.Length<=length)return text;
  int n=length-1;if(n>0&&Char.IsHighSurrogate(text[n-1]))n--;
  return text.Substring(0,n)+"…";
 }
 string[] Format(Item item,int col){
  var top=new List<string>();var lines=new List<string>();
  if(On(col,0)&&!String.IsNullOrWhiteSpace(item.app))top.Add(item.app);
  if(On(col,4))top.Add(item.time);
  if(On(col,1)&&!String.IsNullOrWhiteSpace(item.title))lines.Add(item.title);
  if(On(col,2)&&!String.IsNullOrWhiteSpace(item.subtitle))lines.Add(item.subtitle);
  if(On(col,3)&&!String.IsNullOrWhiteSpace(item.body))lines.Add(item.body);
  if(lines.Count==0)lines.Add(On(col,3)?"Текст не передан":"Новое уведомление");
  return new[]{top.Count>0?String.Join("   •   ",top):"PhoneManager",String.Join("\n",lines)};
 }
 void Popup(Item item){
  if(hidden||Get<CheckBox>("Pop").IsChecked!=true)return;
  try{
   if(mode==2){ShowBanner(item);return;}
   var a=BannerText(item);
   tray.ShowBalloonTip(6000,Limit(a[0],62),Limit(a[1],250),Forms.ToolTipIcon.None);
  }catch{CloseBanner();Text("Info","Не удалось отобразить баннер. Проверь настройки защиты.");}}
 Border Card(Item item){
  var panel=new StackPanel();
  var a=Format(item,0);
  panel.Children.Add(new TextBlock{Text=a[0],FontSize=13,Foreground=(Brush)w.Resources["Link"]});
  bool bold=On(0,1)&&!String.IsNullOrWhiteSpace(item.title);
  foreach(var line in a[1].Split('\n')){
   panel.Children.Add(new TextBlock{Text=line,FontSize=bold?17:15,FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal,Margin=new Thickness(0,4,0,0),TextWrapping=TextWrapping.Wrap});bold=false;
  }
  return new Border{Child=panel,CornerRadius=new CornerRadius(13),Background=(Brush)w.Resources["Panel"],Margin=new Thickness(0,0,4,9),Padding=new Thickness(17,13,17,13)};
 }
 void Render(){
  var list=Get<StackPanel>("Feed");list.Children.Clear();
  foreach(var item in history)list.Children.Add(Card(item));
  Get<TextBlock>("Empty").Visibility=!hidden&&history.Count==0?Visibility.Visible:Visibility.Collapsed;
 }
 void Add(uint id,string app,string title,string subtitle,string body,bool silent,string label=null){
  if(!Accept(app))return;events++;
  int index=history.FindIndex(h=>h.id==id&&h.key.StartsWith("android.")==(label!=null));
  var list=Get<StackPanel>("Feed");
  if(index>=0){
   var old=history[index];
   if(String.IsNullOrWhiteSpace(body)&&!String.IsNullOrWhiteSpace(old.body)&&String.IsNullOrWhiteSpace(app))return;
   
   list.Children.RemoveAt(index);history.RemoveAt(index);silent=true;
  }
  var item=new Item{id=id,key=app,app=label??AppName(app),title=title,subtitle=subtitle,body=body,time=DateTime.Now.ToString("HH:mm")};
  history.Insert(0,item);list.Children.Insert(0,Card(item));Get<TextBlock>("Empty").Visibility=Visibility.Collapsed;
  if(history.Count>200){history.RemoveAt(200);list.Children.RemoveAt(200);}
  if(!silent)Popup(item);
  Text("Info","Событий: "+events+"   •   "+item.time+"   •   "+(String.IsNullOrWhiteSpace(body)?"Текст не получен":"Текст получен"));
 }

 void Stop(){
  if(current!=null)current.Cancel();current=null;scan++;State("Отключено");
 }
 async void Find(bool automatic){
  Stop();int version=scan;State("Поиск сопряжённых устройств Bluetooth LE…");
  var box=Get<ComboBox>("Phones");box.Items.Clear();ids.Clear();
  try{
   var devices=await Task.Run(()=>Receiver.Phones());if(version!=scan||closed)return;
   int count=0;
   foreach(var d in devices){ids.Add(d.Key);box.Items.Add(d.Value);if(d.Value.ToLowerInvariant().Contains("iphone"))count++;}
   if(ids.Count==0){State("Windows не видит iPhone по Bluetooth LE. Проверь сопряжение.");return;}
   box.SelectedIndex=0;State("Выбери iPhone и нажми «Подключить».");
   if(automatic&&count==1)Connect();
  }catch(Exception e){if(version==scan)State(e.Message);}
 }
 async void Connect(){
  int index=Get<ComboBox>("Phones").SelectedIndex;
  if(index<0||index>=ids.Count){Find(true);return;}
  Stop();string id=ids[index];current=new CancellationTokenSource();var ct=current.Token;
  while(!ct.IsCancellationRequested){
   var link=new Receiver{token=ct,status=s=>Post(ct,()=>State(s)),signal=()=>{},show=(uid,app,t,sub,b,quiet)=>Post(ct,()=>Add(uid,app,t,sub,b,quiet))};
   string problem="Соединение прервано.";
   try{await Task.Run(()=>link.Listen(id),ct);}catch(Exception ex){problem=ex.Message;}
   if(ct.IsCancellationRequested||closed)return;
   State(problem+" Повтор через 10 с.");
   try{await Task.Delay(10000,ct);}catch{return;}
  }
 }
 void Init(){
  using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("Main.xaml"))w=(Window)XamlReader.Load(stream);
  tray=new Forms.NotifyIcon{Icon=System.Drawing.Icon.ExtractAssociatedIcon(Assembly.GetExecutingAssembly().Location),Text="PhoneManager • Bluetooth",Visible=true};
  using(var icon=Assembly.GetExecutingAssembly().GetManifestResourceStream("logo.ico")){
   var frames=new System.Windows.Media.Imaging.IconBitmapDecoder(icon,System.Windows.Media.Imaging.BitmapCreateOptions.PreservePixelFormat,System.Windows.Media.Imaging.BitmapCacheOption.OnLoad).Frames;
   w.Icon=frames.Last();Get<Image>("Logo").Source=frames.Last();
  }
  InitTheme();SetupOptions();
  tray.DoubleClick+=(s,e)=>Restore();tray.BalloonTipClicked+=(s,e)=>OpenFeed();
  tray.ContextMenu=new Forms.ContextMenu();
  tray.ContextMenu.MenuItems.Add("Показать",(s,e)=>Restore());tray.ContextMenu.MenuItems.Add("Выход",(s,e)=>{exiting=true;w.Close();});
  w.Closing+=(s,e)=>{if(!exiting){e.Cancel=true;w.Hide();}};
  Application.Current.SessionEnding+=(s,e)=>exiting=true;
  if(Environment.GetCommandLineArgs().Contains("--tray")){
   w.ShowActivated=false;w.Opacity=0;w.ShowInTaskbar=false;
   w.Loaded+=(s,e)=>{w.Hide();w.Opacity=1;w.ShowInTaskbar=true;w.ShowActivated=true;};
  }
  SetupPrivacy();Click("Tray",()=>w.Hide());Click("Connect",Connect);Click("Scan",()=>Find(false));Click("Stop",Stop);
  Click("Settings",()=>Process.Start("ms-settings:bluetooth"));
  Click("Clear",()=>{history.Clear();CloseBanner();Render();});
  w.Closed+=(s,e)=>{closed=true;if(current!=null)current.Cancel();tray.Dispose();};
  w.Loaded+=(s,e)=>Find(true);
  w.Loaded+=(s,e)=>{try{if(gallery==null)gallery=new Gallery(w,Get<ContentControl>("Album"),OpenFeed){Incoming=ReceiveAndroid};}catch(Exception ex){MessageBox.Show(w,ex.Message,"PhoneManager");}};
  if(Environment.GetCommandLineArgs().Contains("--photos"))w.Loaded+=(s,e)=>{OpenPhotos();if(gallery!=null)gallery.SetupPage();};
  if(Environment.GetCommandLineArgs().Contains("--test-banner"))w.ContentRendered+=TestBanner;
 }
 async void TestBanner(object sender,EventArgs args){
  w.ContentRendered-=TestBanner;await Task.Delay(1800);
  if(closed||hidden||Get<CheckBox>("Pop").IsChecked!=true)return;
  if(mode==0)tray.ShowBalloonTip(6000,"PhoneManager","Проверка системного баннера. Содержимое сообщений скрыто.",Forms.ToolTipIcon.None);
  else Popup(Sample());
 }
 [STAThread]static void Main(){
  bool first;
  using(var single=new Mutex(true,"Local\\PhoneManagerBridge02",out first)){
   if(!first){MessageBox.Show("PhoneManager уже запущен. Дважды нажми значок в трее.");return;}
   var app=new Application();var m=new PhoneManager();m.Init();
#if TEST
   m.Test();
#else
   app.Run(m.w);
#endif

  }
 }
}


using System.Security.Cryptography;
using System.Net.NetworkInformation;
using Forms=System.Windows.Forms;
using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Interop;
using System.Windows.Threading;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Diagnostics;
using System.Windows.Markup;
using System.Reflection;

partial class Gallery {
 [ComImport,Guid("bcc18b79-ba16-442f-80c4-8a59c30c463b"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface Factory{[PreserveSig]int GetImage(SizeI size,uint flags,out IntPtr bmp);}
 [StructLayout(LayoutKind.Sequential)]struct SizeI{public int x,y;}
 [DllImport("shell32.dll",CharSet=CharSet.Unicode,PreserveSig=false)]
 static extern void SHCreateItemFromParsingName(string path,IntPtr ctx,ref Guid id,[MarshalAs(UnmanagedType.Interface)]out Factory result);
 [DllImport("gdi32.dll")]static extern bool DeleteObject(IntPtr h);
 static BitmapSource Thumb(string path){
  Guid id=typeof(Factory).GUID;Factory f=null;IntPtr h=IntPtr.Zero;
  try{
   SHCreateItemFromParsingName(path,IntPtr.Zero,ref id,out f);
   if(f.GetImage(new SizeI{x=360,y=360},9,out h)!=0||h==IntPtr.Zero)return null;
   var b=Imaging.CreateBitmapSourceFromHBitmap(h,IntPtr.Zero,Int32Rect.Empty,BitmapSizeOptions.FromEmptyOptions());b.Freeze();return b;
  }catch{return null;}finally{if(h!=IntPtr.Zero)DeleteObject(h);if(f!=null)Marshal.ReleaseComObject(f);}
 }
 class Media{public string path,name;public DateTime date;public bool movie;public long size;}
 Window w;FrameworkElement rootPanel;
 string filter="All";bool scanning,closed; List<Media> files=new List<Media>(),matches=new List<Media>();
 int page,epoch;const int per=36;
 SemaphoreSlim workers=new SemaphoreSlim(4);


 DispatcherTimer timer=new DispatcherTimer();
 T Get<T>(string id){return (T)(rootPanel.FindName(id)??w.FindName(id));}
 void Text(string id,string val){Get<TextBlock>(id).Text=val;}
 void Click(string id,Action fn){Get<Button>(id).Click+=(s,e)=>fn();}
 void Show(string id,bool visible){Get<UIElement>(id).Visibility=visible?Visibility.Visible:Visibility.Collapsed;}
 Brush Blue(string code){return (Brush)new BrushConverter().ConvertFromString("#"+code);}
 void Open(string uri){try{Process.Start(new ProcessStartInfo(uri){UseShellExecute=true});}catch(Exception e){MessageBox.Show(w,e.Message,"PhoneManager");}}
 static string[] pics=".jpg .jpeg .jpe .png .gif .bmp .heic .heif .avif .webp .dng .tiff .tif .arw .cr2 .nef .jxl .raf .cr3 .raw .heics".Split(' ');
 static string[] movies=".mov .mp4 .m4v .avi .mts .3gp .webm .mkv .mpg .mpeg".Split(' ');
 static void Read(DirectoryInfo dir,List<Media> list,ref int errors){
  try{
   foreach(var f in dir.EnumerateFiles()){
    string ext=f.Extension.ToLowerInvariant();bool video=movies.Contains(ext);
    if((f.Attributes&FileAttributes.ReparsePoint)!=0||!video&&!pics.Contains(ext))continue;
    list.Add(new Media{path=f.FullName,name=f.Name,date=f.LastWriteTime,movie=video,size=f.Length});
   }
   foreach(var sub in dir.EnumerateDirectories()){
    if((sub.Attributes&FileAttributes.ReparsePoint)!=0)continue;
    Read(sub,list,ref errors);
   }
  }catch{errors++;}
 }
 bool pending;
 async void Scan(bool force){
  if(scanning){pending|=force;return;}scanning=true;
  try{
   string root=library;bool found=Directory.Exists(root);
   if(force)Text("Count","Обновляем медиатеку…");
   int err=0;
   var data=await Task.Run(()=>{var l=new List<Media>();if(found)Read(new DirectoryInfo(root),l,ref err);return l.OrderByDescending(m=>m.date).ThenBy(m=>m.path).ToList();});
   if(closed||root!=library)return;
   Storage();string label="Сохранено на ПК";
   string last=label+"   /   Файлов: "+data.Count+"   /   Проверено в "+DateTime.Now.ToString("HH:mm")+(err>0?"   •   Часть папок недоступна":"");
   Text("Count",last);
   if(force||data.Count!=files.Count||data.Where((m,i)=>m.path!=files[i].path||m.date!=files[i].date||m.size!=files[i].size).Any()){
    files=data;Apply(false);
   }
  }catch(Exception e){Text("Count",e.Message);}finally{scanning=false;if(pending){pending=false;Scan(true);}}
 }
 void Apply(bool reset){
  var q=Get<TextBox>("Search").Text.Trim();
  matches=files.Where(m=>(filter=="All"||m.movie==(filter=="Videos"))&&(m.name.IndexOf(q,StringComparison.OrdinalIgnoreCase)>=0||m.date.ToString("dd.MM.yyyy").Contains(q))).ToList();
  if(reset)page=0;Render();
 }
 async void Load(Media m,Image image,TextBlock placeholder,int batch){
  await workers.WaitAsync();
  try{
   if(batch!=epoch||closed)return;
   BitmapSource thumb;var key=m.path+"|"+m.date.Ticks+"|"+m.size;
   if(!cache.TryGetValue(key,out thumb)){
    thumb=await Task.Run(()=>Thumb(m.path));
    if(thumb!=null){if(cache.Count>=140)cache.Clear();cache[key]=thumb;}
   }
   if(batch!=epoch||closed)return;
   if(thumb!=null){image.Source=thumb;placeholder.Visibility=Visibility.Collapsed;}
   else placeholder.Text=Path.GetExtension(m.name).TrimStart('.').ToUpperInvariant()+"\nОткрыть";
  }finally{workers.Release();}
 }
 public void Repaint(){Render();} void Render(){
  epoch++;var tiles=Get<WrapPanel>("Tiles");tiles.Children.Clear();Get<ScrollViewer>("Scroll").ScrollToTop();
  foreach(string id in new[]{"All","Photos","Videos"}){
   var b=Get<Button>(id);b.Background=(Brush)w.Resources[id==filter?"Accent":"Soft"];b.Foreground=id==filter?Brushes.White:(Brush)w.Resources["Link"];
  }
  int pages=(matches.Count+per-1)/per;page=Math.Max(0,Math.Min(page,pages-1));
  Show("Empty",pages==0);Show("Pager",pages>0);
  Text("EmptyTitle",files.Count>0?"Совпадений нет":"Фотографии с телефона");
  Text("Hint",files.Count>0?"Измените поиск или фильтр.":"Для Android открой «Настройки → Android». Для iPhone включи приём по Wi-Fi и отсканируй QR-код.");  Text("Page",(page+1)+" из "+pages+"   •   "+matches.Count+" файлов");
  Get<Button>("Prev").IsEnabled=page>0;Get<Button>("Next").IsEnabled=page+1<pages;
  foreach(var m in matches.Skip(page*per).Take(per)){
   var box=new StackPanel{Width=144,Margin=new Thickness(0,2,10,14),Cursor=System.Windows.Input.Cursors.Hand,};
   var grid=new Grid{Height=139,Background=(Brush)w.Resources["Soft"],ClipToBounds=true};
   var wait=new TextBlock{Text="…",VerticalAlignment=VerticalAlignment.Center,TextAlignment=TextAlignment.Center};
   var img=new Image{Stretch=Stretch.UniformToFill};grid.Children.Add(wait);grid.Children.Add(img);
   if(m.movie)grid.Children.Add(new TextBlock{Text="  ▶  Видео  ",Foreground=Brushes.White,Background=Blue("162847"),VerticalAlignment=VerticalAlignment.Bottom,HorizontalAlignment=HorizontalAlignment.Left});
   grid.Clip=new RectangleGeometry(new Rect(0,0,144,139),12,12);box.Children.Add(grid);box.Children.Add(new TextBlock{Text=m.date.ToString("dd.MM.yyyy  HH:mm")+"  "+Path.GetExtension(m.name).TrimStart('.').ToUpperInvariant(),Margin=new Thickness(0,5,0,0),FontSize=12,TextWrapping=TextWrapping.NoWrap,TextTrimming=TextTrimming.CharacterEllipsis});
   box.MouseLeftButtonUp+=(s,e)=>View(m);tiles.Children.Add(box);Load(m,img,wait,epoch);
  }
 }


 string cfg=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"PhoneManager");
 string library=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),"Pictures","Most-iPhone");
 string password;Process backup;string url;Media selected;int received;
 Dictionary<string,BitmapSource> cache=new Dictionary<string,BitmapSource>();
 string Addr(){return Get<ComboBox>("Networks").SelectedItem as string;}
 void Password(bool reset){
  string file=Path.Combine(cfg,"photo-key.bin");
  if(!reset&&File.Exists(file)){
   password=Encoding.ASCII.GetString(ProtectedData.Unprotect(File.ReadAllBytes(file),null,DataProtectionScope.CurrentUser));
  }else{
   byte[] b=new byte[16];using(var rng=RandomNumberGenerator.Create())rng.GetBytes(b);
   password=BitConverter.ToString(b).Replace("-","").ToLowerInvariant();
   File.WriteAllBytes(file,ProtectedData.Protect(Encoding.ASCII.GetBytes(password),null,DataProtectionScope.CurrentUser));
  }

 }
 void Networks(){
  var box=Get<ComboBox>("Networks");
  string previous=Addr();box.Items.Clear();
#if GALLERYTEST
  box.Items.Add("127.0.0.1");
#else
  foreach(var net in NetworkInterface.GetAllNetworkInterfaces().Where(n=>n.OperationalStatus==OperationalStatus.Up))
   foreach(var u in net.GetIPProperties().UnicastAddresses){
    var b=u.Address.GetAddressBytes();
    if(b.Length==4&&(b[0]==192&&b[1]==168||b[0]==10||b[0]==172&&b[1]>=16&&b[1]<=31))box.Items.Add(u.Address.ToString());
   }
#endif
  if(previous!=null&&box.Items.Contains(previous))box.SelectedItem=previous;
  else if(box.Items.Count>0)box.SelectedIndex=0;
  if(box.Items.Count==0)Text("Status","Подключите ПК к домашней сети.");
 }
 void Storage(){
  string space="";
  try{space="   •   Свободно "+(new DriveInfo(Path.GetPathRoot(library)).AvailableFreeSpace/1073741824.0).ToString("0.0")+" ГБ";}catch{}
  Text("Location",library+space);
 }
 void Choose(){
  using(var d=new Forms.FolderBrowserDialog{Description="Здесь будет создана отдельная папка Most-iPhone. Не выбирайте облачный диск."}){
   if(d.ShowDialog()!=Forms.DialogResult.OK)return;
   string target=Path.Combine(d.SelectedPath,"Most-iPhone");
   try{
    if(Directory.Exists(target)&&target!=library&&Directory.EnumerateFileSystemEntries(target).Any()&&MessageBox.Show("Папка уже существует. Её фото и видео появятся в медиатеке. Продолжить?","PhoneManager",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
    Directory.CreateDirectory(target);File.WriteAllText(Path.Combine(cfg,"photos.txt"),target);
    library=target;page=0;Storage();Scan(true);
   }catch(Exception e){MessageBox.Show(e.Message);}
  }
 }

 void StopBackup(){
  var p=backup;backup=null;
  if(p!=null)try{p.StandardInput.Close();if(!p.WaitForExit(1000))p.Kill();}catch{}
  State(false,"Приём выключен. Сохранённые файлы доступны.");
 }
 void StartBackup(){
  string ip=Addr();if(ip==null){Text("Status","Нет адреса домашней сети. Обновите список.");return;}
  if(backup!=null)return;
  var path=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"app");
  Process p=new Process{StartInfo=new ProcessStartInfo(Path.Combine(path,"node.exe"),"photos.js"){WorkingDirectory=path,UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardInput=true,RedirectStandardError=true,StandardOutputEncoding=Encoding.UTF8}};
  backup=p;State(true,"Запускаем приёмник…");
  try{
   Directory.CreateDirectory(library);
   if((File.GetAttributes(library)&FileAttributes.ReparsePoint)!=0)throw new Exception("Выберите локальную папку без перенаправления.");
   Password(false);
   if(closed||backup!=p)return;
   p.OutputDataReceived+=(sender,e)=>{
    if(closed)return;
    w.Dispatcher.BeginInvoke(new Action(()=>{
     if(backup!=p||closed)return;
     var line=e.Data;if(line!=null&&line.StartsWith("android"))DroidLine(line);
     if(line!=null&&line.StartsWith("ready ")){
      try{
       var bmp=new BitmapImage();bmp.BeginInit();bmp.CacheOption=BitmapCacheOption.OnLoad;bmp.StreamSource=new MemoryStream(Convert.FromBase64String(line.Substring(6)));bmp.EndInit();
       Get<Image>("Qr").Source=bmp;Show("Qr",true);if(droid!="")Text("AndroidState","Приём включён   •   IP компьютера: "+ip);url="http://"+ip+":47835/"+password;State(true,"Приёмник готов. Ожидаю подключения телефона.");
      }catch{StopBackup();}
     }
     if(line=="saved"){received++;State(true,"Файл сохранён в "+DateTime.Now.ToString("HH:mm:ss"));refresh.Start();}
     if(line=="duplicate")State(true,"Этот файл уже есть на ПК. Вторую копию не создаю.");
     if(line=="connected")State(true,"Страница открыта на телефоне. Отправь пробный снимок.");
     if(line!=null&&line.StartsWith("receiving "))State(true,"Получаю файл…");
     if(line=="full")State(true,"Не хватает места. Нужен резерв 2 ГБ.");
     if(line=="invalid")State(true,"Неизвестный формат. В «Командах» выбери тело запроса «Файл».");
     if(line=="error")State(true,"Загрузка прервалась. Проверь связь и место на диске.");     if(e.Data==null){backup=null;State(false,"Приёмник остановлен. Проверьте адрес и порт 47835.");}
    }));
   };
   p.Start();p.BeginOutputReadLine();p.BeginErrorReadLine();
   p.StandardInput.WriteLine(ip+"|"+Convert.ToBase64String(Encoding.UTF8.GetBytes(library))+"|"+password+"|"+droid);p.StandardInput.Flush();
  }catch(Exception e){if(backup==p){StopBackup();Text("SyncState",e.Message);}}
 }

 void State(bool on,string msg){
  Text("Summary",on?"Приём включён   •   Получено за сеанс: "+received:"Приём фото выключен");
  Text("Status",msg);Get<Button>("Run").Content=on?"Остановить приём":"Включить приём";
  foreach(var id in new[]{"Pick","Networks","Rescan","Rotate"})Get<Control>(id).IsEnabled=!on;
  Get<Button>("Copy").IsEnabled=on&&url!=null;
  if(!on){if(droid!=""){HideCode();Text("AndroidState","Приём выключен. Нажми «Показать код» для запуска.");}Show("Qr",false);Get<Image>("Qr").Source=null;url=null;Text("HintUrl","");}
 }
 void Page(bool setup){
  Show("Library",!setup);Show("SetupPanel",setup);CloseView();if(!setup)Scan(true);
 }
 void CloseView(){selected=null;Get<Image>("Picture").Source=null;Show("Viewer",false);}
 async void View(Media m){
  selected=m;Show("Viewer",true);Show("Missing",m.movie);Text("Caption",m.date.ToString("dd.MM.yyyy HH:mm"));Get<Image>("Picture").Source=null;
  if(m.movie)return;
  try{
   var image=await Task.Run(()=>{
    var img=new BitmapImage();using(var input=File.OpenRead(m.path)){
     img.BeginInit();img.CacheOption=BitmapCacheOption.OnLoad;img.DecodePixelWidth=1800;img.StreamSource=input;img.EndInit();img.Freeze();
    }return img;
   });
   if(selected==m)Get<Image>("Picture").Source=image;
  }catch{if(selected==m)Show("Missing",true);}
 }
 public void ShowPage(){rootPanel.Visibility=Visibility.Visible;Scan(true);timer.Start();}
 public void SetupPage(){Page(true);}
 public void HidePage(){CloseView();rootPanel.Visibility=Visibility.Collapsed;timer.Stop();}
 public Gallery(Window parent,ContentControl container,Action back){
  w=parent;
  using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("Gallery.xaml"))rootPanel=(FrameworkElement)XamlReader.Load(stream);
  container.Content=rootPanel;
#if GALLERYTEST
  cfg=Path.Combine(Environment.CurrentDirectory,"testphoto-config");library=Path.Combine(Environment.CurrentDirectory,"testphoto-library");
#else
  var folder=Path.Combine(cfg,"photos.txt");
  if(!File.Exists(folder))folder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"MostSync","folder.txt");
  if(File.Exists(folder))library=File.ReadAllText(folder).Trim();
#endif
  Directory.CreateDirectory(cfg);State(false,"Включи приём, чтобы получить QR-код.");Storage();Networks();
  foreach(var id in new[]{"All","Photos","Videos"})Click(id,()=>{filter=id;Apply(true);});
  Click("Prev",()=>{page--;Render();});Click("Next",()=>{page++;Render();});Click("Refresh",()=>Scan(true));
  Get<TextBox>("Search").TextChanged+=(s,e)=>Apply(true);
  Click("Setup",()=>Page(true));Click("Store",()=>Page(true));Click("ToLibrary",()=>Page(false));
  Click("Heif",()=>Open("ms-windows-store://pdp/?ProductId=9PMMSR1CGPWG"));
  Click("Folder",()=>{try{Directory.CreateDirectory(library);Open(library);}catch(Exception e){MessageBox.Show(w,e.Message);}});
  Click("Pick",Choose);Click("Rescan",Networks);Click("Run",()=>{if(backup==null){received=0;StartBackup();}else {StopBackup();autoIP="";Get<CheckBox>("Resume").IsChecked=false;SaveAuto();}});
  Click("Rotate",()=>{try{Password(true);Text("Status","Ссылка изменена. Обнови адрес в «Командах».");}catch(Exception e){Text("Status",e.Message);}});
  Click("Copy",()=>{try{Clipboard.SetText(url);Text("HintUrl","Адрес скопирован. Не передавай его посторонним.");}catch{Text("HintUrl","Не удалось скопировать адрес.");}});
  Click("ClosePhoto",CloseView);Click("DefaultOpen",()=>{if(selected!=null)Open(selected.path);});
  AndroidSetup();SetupAuto();timer.Interval=TimeSpan.FromSeconds(6);timer.Tick+=(s,e)=>Scan(false);
  w.Closed+=(s,e)=>{closed=true;timer.Stop();StopBackup();};
  Render();
 }
}







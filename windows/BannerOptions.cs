using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Web.Script.Serialization;
partial class PhoneManager {
 int placement=1,seconds=6;
 bool onlineIcons;
 Dictionary<string,ImageSource> art=new Dictionary<string,ImageSource>(StringComparer.OrdinalIgnoreCase);
 HashSet<string> requests=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
 string SettingsDir(){return Path.GetDirectoryName(config);}
 string CompactPath(){return Path.Combine(SettingsDir(),"compact.ini");}
 static string FileKey(string id){
  return Convert.ToBase64String(Encoding.UTF8.GetBytes(id.ToLowerInvariant())).Replace('/','_').Replace('+','-').TrimEnd('=');
 }
 string IconPath(string id,bool custom){
  return Path.Combine(SettingsDir(),custom?"CustomIcons":"StoreIcons","app-"+FileKey(id)+".png");
 }
 void LoadCompact(){
  try{
   var p=File.ReadAllText(CompactPath()).Split(',');
   int x,t;if(p.Length!=3)return;
   if(int.TryParse(p[0],out x)&&x>=0&&x<=2)placement=x;
   if(int.TryParse(p[1],out t)&&t>0&&t<=60)seconds=t;
   onlineIcons=p[2]=="1";
  }catch{}
 }
 void SaveCompact(){
  try{
   Directory.CreateDirectory(SettingsDir());File.WriteAllText(CompactPath(),placement+","+seconds+","+(onlineIcons?1:0));
   Text("Saved","Изменения сохранены");
  }catch{Text("Saved","Не удалось сохранить настройки.");}
 }
 void InitCompact(){
  LoadCompact();
  var pos=Get<ComboBox>("Placement");pos.SelectedIndex=placement;
  var duration=Get<Slider>("Duration");duration.Value=seconds;Text("Seconds",seconds+" с");
  var online=Get<CheckBox>("OnlineIcons");online.IsChecked=onlineIcons;
  pos.SelectionChanged+=(s,e)=>{if(pos.SelectedIndex<0)return;placement=pos.SelectedIndex;SaveCompact();UpdatePreview();};
  duration.ValueChanged+=(s,e)=>{seconds=(int)Math.Round(duration.Value);Text("Seconds",seconds+" с");SaveCompact();};
  online.Click+=(s,e)=>{onlineIcons=online.IsChecked==true;requests.Clear();SaveCompact();};
 }
 static BitmapSource DecodeArt(Stream stream){
  var bmp=new BitmapImage();bmp.BeginInit();bmp.CacheOption=BitmapCacheOption.OnLoad;bmp.DecodePixelWidth=100;
  bmp.StreamSource=stream;bmp.EndInit();bmp.Freeze();return bmp;
 }
 static BitmapSource ReadImage(string path){
  using(var f=File.OpenRead(path))return DecodeArt(f);
 }
 ImageSource Art(string id){
  if(String.IsNullOrEmpty(id))return null;
  ImageSource result;
  if(art.TryGetValue(id,out result))return result;
  try{
   var path=IconPath(id,true);
   if(File.Exists(path))result=ReadImage(path);
   else{
    using(var z=new ZipArchive(Assembly.GetExecutingAssembly().GetManifestResourceStream("Icons.zip"),ZipArchiveMode.Read)){
     var key=id.ToLowerInvariant();var entry=z.GetEntry(key+".jpg")??z.GetEntry(key+".png");
     if(entry!=null)using(var f=entry.Open())using(var buffer=new MemoryStream()){
       f.CopyTo(buffer);buffer.Position=0;result=DecodeArt(buffer);
     }
    }
    string cached=IconPath(id,false);if(result==null&&File.Exists(cached))result=ReadImage(cached);
   }
  }catch{}
  art[id]=result;return result;
 }
 static byte[] Download(Uri uri){
  if(uri.Scheme!="https"||!(uri.Host=="itunes.apple.com"||uri.Host.EndsWith(".mzstatic.com",StringComparison.OrdinalIgnoreCase)))throw new InvalidDataException();
  ServicePointManager.SecurityProtocol=(SecurityProtocolType)3072;
  var req=(HttpWebRequest)WebRequest.Create(uri);
  req.AllowAutoRedirect=false;req.Timeout=5500;req.ReadWriteTimeout=5500;
  using(var response=req.GetResponse())using(var src=response.GetResponseStream())using(var dst=new MemoryStream()){
   var block=new byte[8192];int n;while((n=src.Read(block,0,block.Length))>0){
    if(dst.Length+n>1048576)throw new InvalidDataException();dst.Write(block,0,n);
   }return dst.ToArray();
  }
 }
 class StoreResult {public StoreApp[] results{get;set;}}
 class StoreApp {public string bundleId{get;set;}public string artworkUrl100{get;set;}}
 static BitmapSource FetchIcon(string id){
  foreach(var region in new[]{"us","ru"}){
   var result=new JavaScriptSerializer().Deserialize<StoreResult>(Encoding.UTF8.GetString(Download(new Uri("https://itunes.apple.com/lookup?bundleId="+Uri.EscapeDataString(id)+"&country="+region))));
   var app=result.results.FirstOrDefault(a=>String.Equals(a.bundleId,id,StringComparison.OrdinalIgnoreCase));
   if(app==null||String.IsNullOrEmpty(app.artworkUrl100))continue;
   using(var data=new MemoryStream(Download(new Uri(app.artworkUrl100))))return DecodeArt(data);
  }
  return null;
 }
 void WriteIcon(string path,BitmapSource icon){
  Directory.CreateDirectory(Path.GetDirectoryName(path));var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(icon));
  using(var output=File.Create(path))encoder.Save(output);
 }
 async void OnlineArt(string id,Border holder){
  if(id.StartsWith("android.")||!onlineIcons||!Regex.IsMatch(id,@"^[A-Za-z0-9._-]{2,150}$")||!requests.Add(id))return;
  try{
   var image=await Task.Run(()=>FetchIcon(id));
   if(image==null||closed||!onlineIcons||File.Exists(IconPath(id,true)))return;
   art[id]=image;
   if(holder.IsLoaded&&On(1,0))holder.Child=Picture(image);
   WriteIcon(IconPath(id,false),image);RefreshApps();
  }catch{requests.Remove(id);}
 }
 static Image Picture(ImageSource src){
  var image=new Image{Source=src,Stretch=Stretch.UniformToFill};RenderOptions.SetBitmapScalingMode(image,BitmapScalingMode.HighQuality);return image;
 }
 Border Badge(string id,double size,bool lookup){
  var holder=new Border{Width=size,Height=size,CornerRadius=new CornerRadius(size*.224),Clip=new RectangleGeometry(new Rect(0,0,size,size),size*.224,size*.224)};
  var src=Art(id);
  if(src!=null)holder.Child=Picture(src);
  else if(String.IsNullOrEmpty(id))holder.Child=Picture(w.Icon);
  else{
   string label=Friendly(id).Split('.').LastOrDefault();
   string letter=String.IsNullOrWhiteSpace(label)?"?":System.Globalization.StringInfo.GetNextTextElement(label).ToUpperInvariant();
   holder.Background=new LinearGradientBrush(Tint("5798F6"),Tint("4F45AB"),50);
   holder.Child=new TextBlock{Text=letter,FontWeight=FontWeights.Bold,FontSize=size*.56,Foreground=Brushes.White,VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Center};
   if(lookup)OnlineArt(id,holder);
  }
  return holder;
 }
 void ReplaceIcon(string id,bool reset){
  try{
   string path=IconPath(id,true);
   if(reset){if(File.Exists(path))File.Delete(path);}
   else{
    var pick=new Microsoft.Win32.OpenFileDialog{Title="Выбери значок для "+Friendly(id),Filter="Изображения|*.png;*.jpg;*.jpeg;*.ico;*.bmp"};
    if(pick.ShowDialog(w)!=true)return;
    var image=ReadImage(pick.FileName);WriteIcon(path,image);
   }
   art.Remove(id);requests.Remove(id);RefreshApps();UpdatePreview();
  }catch{MessageBox.Show(w,"Не удалось применить значок. Попробуй квадратную картинку PNG или JPG.","PhoneManager");}
 }
 void AttachIcon(DockPanel row,string id){
  var badge=Badge(id,27,false);badge.Margin=new Thickness(0,3,10,3);
  if(id!=""){
   badge.Cursor=System.Windows.Input.Cursors.Hand;badge.ToolTip="Выбрать значок. Правая кнопка — меню.";
   badge.MouseLeftButtonUp+=(s,e)=>ReplaceIcon(id,false);
   var menu=new ContextMenu();
   var choose=new MenuItem{Header="Выбрать значок…"};choose.Click+=(s,e)=>ReplaceIcon(id,false);
   var reset=new MenuItem{Header="Вернуть стандартный значок"};reset.Click+=(s,e)=>ReplaceIcon(id,true);
   menu.Items.Add(choose);menu.Items.Add(reset);badge.ContextMenu=menu;
  }
  DockPanel.SetDock(badge,Dock.Left);row.Children.Add(badge);
 }
 double BannerLeft(Rect area,double width){
  double gap=Math.Max(0,(width-PillWidth)/2-28);
  if(placement==0)return Math.Round(area.Left-gap);
  if(placement==2)return Math.Round(area.Right-width+gap);
  return Math.Round(area.Left+(area.Width-width)/2);
 }
}




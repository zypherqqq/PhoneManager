using System;
using System.IO;
using System.Linq;
using System.Windows.Controls;
using System.Windows.Threading;
using System.Threading.Tasks;
using System.Security.Cryptography;
using Microsoft.VisualBasic.FileIO;

partial class Gallery {
 int days=7,revision;
 bool cleaning=true,sweeping;
 string autoIP="";
 string configFile {get{return Path.Combine(cfg,"automation.ini");}}
 DispatcherTimer sweep=new DispatcherTimer{Interval=TimeSpan.FromHours(1)};
 DispatcherTimer refresh=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(450)};
 void SaveAuto(){
  Text("AutoIPLabel",autoIP!=""?"IP при запуске: "+autoIP+"   ·   Изменить в «Фото → Приём по Wi-Fi»":"Выбери адрес в разделе «Фото → Приём по Wi-Fi».");
  try{File.WriteAllLines(configFile,new[]{days.ToString(),cleaning?"1":"0",autoIP});
   Text("CleanupState",cleaning?"Срок хранения копий в днях: "+days:"Автоочистка выключена");}
  catch{Text("CleanupState","Не удалось сохранить настройки на диск.");}
 }
 void SetupAuto(){
  var box=Get<ComboBox>("Networks");var run=Get<CheckBox>("Resume");var clean=Get<CheckBox>("Clean");var field=Get<TextBox>("Days");
  try{
   if(File.Exists(configFile)){
    var a=File.ReadAllLines(configFile);int n;
    if(a.Length<3||!int.TryParse(a[0],out n)||n<1||n>36500)throw new Exception();
    days=n;cleaning=a[1]=="1";autoIP=a[2];
   }
  }catch{cleaning=false;}
  field.Text=days.ToString();clean.IsChecked=cleaning;run.IsChecked=autoIP!="";
  clean.Click+=(s,e)=>{cleaning=clean.IsChecked==true;revision++;SaveAuto();Sweep();};
  Click("ApplyDays",()=>{
   int n;if(!int.TryParse(field.Text,out n)||n<1||n>36500){Text("CleanupState","Укажи от 1 до 36500 дней.");return;}
   days=n;revision++;SaveAuto();Sweep();
  });
  run.Click+=(s,e)=>{
   autoIP=run.IsChecked==true?Addr()??"":"";
   run.IsChecked=autoIP!="";SaveAuto();
   if(autoIP!=""&&backup==null)StartBackup();
  };
  refresh.Tick+=(s,e)=>{refresh.Stop();if(rootPanel.IsVisible)Scan(true);};
  sweep.Tick+=(s,e)=>Sweep();sweep.Start();
  w.Closed+=(s,e)=>{sweep.Stop();refresh.Stop();};
  SaveAuto();
  if(autoIP!=""){
   if(box.Items.Contains(autoIP)){box.SelectedItem=autoIP;StartBackup();}
   else {
    Text("Status","Жду подключения к домашней сети…");
    var retry=new DispatcherTimer{Interval=TimeSpan.FromSeconds(10)};
    int attempts=0;
    retry.Tick+=(s,e)=>{
     if(closed||backup!=null||autoIP==""){retry.Stop();return;}
     Networks();
     if(box.Items.Contains(autoIP)){retry.Stop();box.SelectedItem=autoIP;StartBackup();}
     else if(++attempts>=18){retry.Stop();Text("Status","Сохранённый IP недоступен. Проверь адрес и настройки автоматизации.");}
    };
    retry.Start();
   }
  }
  Sweep();
 }
 static bool Expired(FileInfo f,DateTime cutoff){
  if(!pics.Contains(f.Extension.ToLowerInvariant())||f.CreationTimeUtc>=cutoff||f.LastWriteTimeUtc>=cutoff||
     (f.Attributes&(FileAttributes.ReparsePoint|FileAttributes.ReadOnly))!=0||
     !System.Text.RegularExpressions.Regex.IsMatch(f.Name,@"^IMG_[0-9a-f]{32}\.[a-zA-Z0-9]+$"))return false;
  using(var sha=SHA256.Create())using(var stream=f.OpenRead())
   return BitConverter.ToString(sha.ComputeHash(stream),0,16).Replace("-","").ToLowerInvariant()==f.Name.Substring(4,32);
 }
 async void Sweep(){
  if(!cleaning||sweeping||closed||!Directory.Exists(library))return;
  sweeping=true;int version=revision,count=0;string dir=library;var cutoff=DateTime.UtcNow.AddDays(-days);
  try{
   if(new DriveInfo(Path.GetPathRoot(dir)).DriveType!=DriveType.Fixed||(File.GetAttributes(dir)&FileAttributes.ReparsePoint)!=0)return;
   foreach(var f in new DirectoryInfo(dir).GetFiles("IMG_*")){
    if(closed||version!=revision||dir!=library)break;
    if(f.CreationTimeUtc>=cutoff||f.LastWriteTimeUtc>=cutoff)continue;
    var stamp=f.LastWriteTimeUtc;
    if(!await Task.Run(()=>Expired(f,cutoff)))continue;
    f.Refresh();
    if(closed||version!=revision||dir!=library)break;
    if(!f.Exists||f.LastWriteTimeUtc!=stamp||f.CreationTimeUtc>=cutoff||(f.Attributes&FileAttributes.ReparsePoint)!=0)continue;
    FileSystem.DeleteFile(f.FullName,UIOption.OnlyErrorDialogs,RecycleOption.SendToRecycleBin,UICancelOption.ThrowException);count++;
   }
   if(count>0&&!closed){Text("CleanupState","Отправлено в корзину: "+count);Scan(true);}
  }catch{if(!closed)Text("CleanupState","Очистка прервана. Проверь доступ к папке.");}
  finally{sweeping=false;}
 }
}


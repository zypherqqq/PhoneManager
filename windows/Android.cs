using System;
using System.Linq;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Security.Cryptography;

partial class Gallery {
 string droid="";
 public Action<uint,string,string,string,string> Incoming;
 string DroidPath{get{return Path.Combine(cfg,"android.bin");}}
 void AndroidSetup(){
  try{if(File.Exists(DroidPath))droid=Encoding.ASCII.GetString(ProtectedData.Unprotect(File.ReadAllBytes(DroidPath),null,DataProtectionScope.CurrentUser));}
  catch{Text("AndroidState","Код недоступен. Создай новый.");}
  Click("AndroidPair",()=>{
   try{
    if(backup==null){Networks();if(Addr()==null){Text("AndroidState","Подключи ПК к домашней сети.");return;}}
    if(droid==""){
     var bytes=new byte[16];using(var random=RandomNumberGenerator.Create())random.GetBytes(bytes);
     string value=BitConverter.ToString(bytes).Replace("-","").ToLowerInvariant();
     File.WriteAllBytes(DroidPath,ProtectedData.Protect(Encoding.ASCII.GetBytes(value),null,DataProtectionScope.CurrentUser));
     droid=value;
    }
    if(backup==null)StartBackup();
    else {backup.StandardInput.WriteLine(droid);backup.StandardInput.Flush();}
    if(backup!=null){
     Get<TextBox>("AndroidCode").Text=String.Join(" ",Enumerable.Range(0,8).Select(i=>droid.Substring(4*i,4)));
     Show("AndroidCode",true);
     Text("AndroidState","IP компьютера: "+Addr()+"   •   Введи код в приложении Android.");
    }
   }catch(Exception ex){Text("AndroidState",ex.Message);}
  });
  Click("AndroidForget",()=>{
   try{
    File.Delete(DroidPath);droid="";HideCode();
    if(backup!=null){backup.StandardInput.WriteLine("");backup.StandardInput.Flush();}
    Text("AndroidState","Доступ Android отключён. Старый код больше не действует.");
   }catch{Text("AndroidState","Не удалось отключить Android. Перезапусти программу.");}
  });
  Get<TabItem>("AndroidTab").IsVisibleChanged+=(s,e)=>{if(!(bool)e.NewValue)HideCode();};
 }
 void HideCode(){Get<TextBox>("AndroidCode").Clear();Show("AndroidCode",false);}
 void DroidLine(string line){
  if(droid=="")return;
  if(line=="android-ready"){HideCode();Text("AndroidState","Android подключён   •   "+Addr());return;}
  try{
   var a=line.Substring(8).Split('|');
   var x=a.Skip(1).Select(t=>Encoding.UTF8.GetString(Convert.FromBase64String(t))).ToArray();
   if(Incoming!=null)Incoming(uint.Parse(a[0]),x[0],x[1],x[2],x[3]);
   Text("AndroidState","Уведомление принято в "+DateTime.Now.ToString("HH:mm:ss"));
  }catch{}
 }
}
partial class PhoneManager{
 void ReceiveAndroid(uint id,string pkg,string label,string title,string body){
  Add(id,"android."+pkg,title,"",body,false,label);
 }
 void AndroidTab(){
  Get<Button>("Prefs").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  Get<TabItem>("AndroidTab").IsSelected=true;
 }
}

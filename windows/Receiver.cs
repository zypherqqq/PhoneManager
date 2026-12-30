using System;
using System.Text;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Collections.Concurrent;
using System.Collections.Generic;
using Windows.Devices.Bluetooth;
using Windows.Devices.Bluetooth.GenericAttributeProfile;
using Windows.Devices.Enumeration;
using Windows.Storage.Streams;

class Receiver {
 public Action<string> status;
 public Action<uint,string,string,string,string,bool> show;
 public Action signal;
 public CancellationToken token;
 public bool online;
 static Guid serviceId=new Guid("7905F431-B5CE-4E99-A40F-4B1E122D00D0");
 static Guid sourceId=new Guid("9FBF120D-6301-42D9-8C58-25E699A21DBD");
 static Guid dataId=new Guid("22EAC6E9-24D6-4BB5-BE44-B36ACE7C7BFB");
 static Guid controlId=new Guid("69D1D8F3-45E1-49A8-9821-9BBDFDAAD9D9");
 public static async Task<Dictionary<string,string>> Phones(){
  var devices=await DeviceInformation.FindAllAsync(BluetoothLEDevice.GetDeviceSelectorFromPairingState(true));
  return devices.OrderByDescending(x=>x.Name.ToLowerInvariant().Contains("iphone")).ToDictionary(x=>x.Id,x=>x.Name);
 }
 class Notice {public uint id;public byte category;public bool silent;}
 ConcurrentQueue<Notice> queue=new ConcurrentQueue<Notice>();
 List<byte> buffer=new List<byte>();object gate=new object();
 TaskCompletionSource<string[]> response;uint expected;
 static byte[] Read(GattValueChangedEventArgs e){
  using(var r=DataReader.FromBuffer(e.CharacteristicValue)){byte[] b=new byte[r.UnconsumedBufferLength];r.ReadBytes(b);return b;}
 }
 void Source(GattCharacteristic c,GattValueChangedEventArgs e){
  if(token.IsCancellationRequested)return;
  var b=Read(e);if(b.Length<8||b[0]>1)return;
  signal();
  queue.Enqueue(new Notice{id=BitConverter.ToUInt32(b,4),category=b[2],silent=(b[1]&5)!=0||b[0]==1});
 }
 public static string[] Parse(List<byte> b,uint id){
  if(b.Count<5||b[0]!=0||BitConverter.ToUInt32(b.ToArray(),1)!=id)return null;
  var a=new string[4];int p=5;
  for(int i=0;i<4;i++){
   if(p+3>b.Count||b[p]!=i)return null;
   int n=b[p+1]+256*b[p+2];p+=3;if(p+n>b.Count)return null;
   a[i]=Encoding.UTF8.GetString(b.GetRange(p,n).ToArray()).TrimEnd('\0');p+=n;
  }return a;
 }
 void Data(GattCharacteristic c,GattValueChangedEventArgs e){
  if(token.IsCancellationRequested)return;
  lock(gate){
   if(response==null||response.Task.IsCompleted)return;
   var bytes=Read(e);
   if(bytes.Length>=8&&bytes[0]==0&&BitConverter.ToUInt32(bytes,1)==expected&&bytes[5]==0)buffer.Clear();
   if(buffer.Count==0&&bytes.Length>=5&&(bytes[0]!=0||BitConverter.ToUInt32(bytes,1)!=expected))return;
   if(buffer.Count>8192)buffer.Clear();
   buffer.AddRange(bytes);var a=Parse(buffer,expected);
   if(a!=null)response.TrySetResult(a);
  }
 }
 async Task Fetch(GattCharacteristic cp,Notice n){
  string[] a=null;
  for(int attempt=0;cp!=null&&a==null&&attempt<2&&!token.IsCancellationRequested;attempt++){
   if(attempt>0)await Task.Delay(240,token);
   var t=new TaskCompletionSource<string[]>(TaskCreationOptions.RunContinuationsAsynchronously);
   lock(gate){response=t;expected=n.id;buffer.Clear();}
   try{
    using(var writer=new DataWriter()){
     writer.ByteOrder=ByteOrder.LittleEndian;writer.WriteByte(0);writer.WriteUInt32(n.id);
     writer.WriteBytes(new byte[]{0,1,220,0,2,160,0,3,0,4});
     var r=await cp.WriteValueAsync(writer.DetachBuffer(),GattWriteOption.WriteWithResponse);
     if(r==GattCommunicationStatus.Success&&await Task.WhenAny(t.Task,Task.Delay(2100,token))==t.Task)a=t.Task.Result;
    }
   }catch{}finally{lock(gate){response=null;buffer.Clear();}}
  }
  if(token.IsCancellationRequested)return;
  string[] labels={"Уведомление","Входящий звонок","Пропущенный звонок","Голосовая почта","Сообщение","Расписание","Почта","Новости","Здоровье","Работа","Местоположение","Развлечения"};
  string label=n.category<labels.Length?labels[n.category]:labels[0];
  if(a==null)a=new[]{"",label,"",""};
  if(String.IsNullOrWhiteSpace(a[1]))a[1]=label;
  show(n.id,a[0],a[1],a[2],a[3],n.silent);
 }
 public async Task Listen(string id){
  status("Подключение по Bluetooth LE…");
  using(var dev=await BluetoothLEDevice.FromIdAsync(id)){
   if(dev==null)throw new Exception("iPhone недоступен. Проверьте Bluetooth.");
   token.ThrowIfCancellationRequested();
   var result=await dev.GetGattServicesForUuidAsync(serviceId,BluetoothCacheMode.Uncached);
   if(result.Status!=GattCommunicationStatus.Success||result.Services.Count==0)throw new Exception("Не найдена служба ANCS. Проверьте разрешение на iPhone. "+result.Status);
   using(var service=result.Services[0]){
    status("Проверяем разрешение на уведомления…");
    var access=await service.RequestAccessAsync();
    if(access!=DeviceAccessStatus.Allowed)throw new Exception("Windows не разрешила доступ к ANCS. "+access);
    var opened=await service.OpenAsync(GattSharingMode.SharedReadAndWrite);
    if(opened!=GattOpenStatus.Success&&opened!=GattOpenStatus.AlreadyOpened)throw new Exception("Служба ANCS не открылась. "+opened);
    var chars=await service.GetCharacteristicsAsync(BluetoothCacheMode.Uncached);
    if(chars.Status!=GattCommunicationStatus.Success)throw new Exception("Ошибка доступа к каналам ANCS. "+chars.Status);
    var src=chars.Characteristics.FirstOrDefault(x=>x.Uuid==sourceId);
    var data=chars.Characteristics.FirstOrDefault(x=>x.Uuid==dataId);
    var cp=chars.Characteristics.FirstOrDefault(x=>x.Uuid==controlId);
    if(src==null)throw new Exception("iPhone не предоставил канал уведомлений.");
    token.ThrowIfCancellationRequested();
    try{
     if(data!=null&&cp!=null){
      data.ValueChanged+=Data;
      if(await data.WriteClientCharacteristicConfigurationDescriptorAsync(GattClientCharacteristicConfigurationDescriptorValue.Notify)!=GattCommunicationStatus.Success)cp=null;
     }else cp=null;
     src.ValueChanged+=Source;
     var ready=await src.WriteClientCharacteristicConfigurationDescriptorAsync(GattClientCharacteristicConfigurationDescriptorValue.Notify);
     if(ready!=GattCommunicationStatus.Success)throw new Exception("Проверьте показ системных уведомлений на iPhone. "+ready);
     online=true;status(cp==null?"Подключено • только события":"Подключено • ждём уведомления");
     int absent=0;
     while(!token.IsCancellationRequested){
      if(dev.ConnectionStatus!=BluetoothConnectionStatus.Connected){if(++absent>=10)break;}else absent=0;
      Notice n;if(queue.TryDequeue(out n))await Fetch(cp,n);else await Task.Delay(150,token);
     }
    }finally{online=false;src.ValueChanged-=Source;if(data!=null)data.ValueChanged-=Data;}
   }
  }
 }
}


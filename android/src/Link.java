package local.phonemanager.companion;
import android.content.*;
import android.net.*;
import java.io.*;
import java.net.*;
import java.util.*;
import javax.crypto.*;
import javax.crypto.spec.*;
class Link {
 static SharedPreferences prefs(Context c){return c.getSharedPreferences("phone",0);}
 static boolean valid(String ip,String k){
  if(!ip.matches("(192\\.168|10\\.\\d{1,3}|172\\.(1[6-9]|2\\d|3[01]))\\.\\d{1,3}\\.\\d{1,3}")||!k.matches("[a-f0-9]{32}"))return false;
  for(String s:ip.split("\\."))if(Integer.parseInt(s)>255)return false;return true;
 }
 static boolean send(Context c,int type,InputStream data,String session){
  SharedPreferences p=prefs(c);
  if(!session.equals(p.getString("key",""))||session.isEmpty())return false;
  return post(c,p.getString("ip",""),session,type,data);
 }
 static boolean post(Context c,String ip,String k,int type,InputStream data){
  HttpURLConnection h=null;
  try{
   if(!valid(ip,k))return false;
   ConnectivityManager cm=c.getSystemService(ConnectivityManager.class);
   Network net=cm.getActiveNetwork();NetworkCapabilities caps=cm.getNetworkCapabilities(net);
   if(caps==null||!caps.hasTransport(NetworkCapabilities.TRANSPORT_WIFI))return false;
   byte[] raw=new byte[16];for(int i=0;i<16;i++)raw[i]=(byte)Integer.parseInt(k.substring(2*i,2*i+2),16);
   SecretKeySpec key=new SecretKeySpec(raw,"AES");
   Cipher cipher=Cipher.getInstance("AES/GCM/NoPadding");cipher.init(Cipher.ENCRYPT_MODE,key);
   byte[] iv=cipher.getIV();
   h=(HttpURLConnection)net.openConnection(new URL("http://"+ip+":47835/android"),java.net.Proxy.NO_PROXY);
   h.setInstanceFollowRedirects(false);h.setConnectTimeout(3500);h.setReadTimeout(15000);h.setDoOutput(true);
   h.setRequestProperty("Content-Type","application/octet-stream");h.setChunkedStreamingMode(65536);
   try(OutputStream out=h.getOutputStream()){
    out.write(iv);
    try(DataOutputStream d=new DataOutputStream(new CipherOutputStream(out,cipher))){
     d.writeByte(type);d.writeLong(System.currentTimeMillis());
     byte[] buf=new byte[65536];int n;while((n=data.read(buf))!=-1)d.write(buf,0,n);
    }
   }
   if(h.getResponseCode()!=200)return false;
   byte[] ack=new byte[41];try(DataInputStream in=new DataInputStream(h.getInputStream())){in.readFully(ack);}
   cipher.init(Cipher.DECRYPT_MODE,key,new GCMParameterSpec(128,ack,0,12));
   byte[] reply=cipher.doFinal(ack,12,29);
   return reply[0]==99&&Arrays.equals(iv,Arrays.copyOfRange(reply,1,13));
  }catch(Exception e){return false;}finally{if(h!=null)h.disconnect();}
 }
}


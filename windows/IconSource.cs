using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Collections.Generic;
using System.IO;
class IconSource {
 static Color Col(string s){return (Color)ColorConverter.ConvertFromString("#"+s);}
 static Brush Solid(string s){return new SolidColorBrush(Col(s));}
 static Brush Gradient(string a,string b){return new LinearGradientBrush(Col(a),Col(b),55);}
 [STAThread]static void Main(){
  var sizes=new[]{16,20,24,32,40,48,64,96,128,256};
  var data=new List<byte[]>();
  foreach(var n in sizes){
   var v=new DrawingVisual();
   using(var d=v.RenderOpen()){
    d.PushTransform(new ScaleTransform(n/256.0,n/256.0));
    d.DrawRoundedRectangle(Gradient("4586FF","2636C6"),null,new Rect(4,4,248,248),58,58);
    d.DrawRoundedRectangle(Solid("FAFDFF"),null,new Rect(54,34,121,188),26,26);
    d.DrawRoundedRectangle(Gradient("2356CA","15224E"),null,new Rect(67,47,95,162),15,15);
    d.DrawRoundedRectangle(Solid("FAFDFF"),null,new Rect(94,189,41,6),3,3);
    d.DrawRoundedRectangle(Solid("FAFDFF"),null,new Rect(97,43,35,11),6,6);
    d.DrawGeometry(Solid("173598"),null,Geometry.Parse("M103,98 Q103,75 128,75 L202,75 Q228,75 228,101 L228,137 Q228,162 202,162 L156,162 L121,185 L121,161 Q103,158 103,138 Z"));
    d.DrawGeometry(Gradient("92FFF0","28E1CA"),null,Geometry.Parse("M110,100 Q110,80 131,80 L202,80 Q222,80 222,100 L222,134 Q222,153 202,153 L153,153 L128,170 L128,153 Q110,152 110,134 Z"));
    foreach(int x in new[]{140,166,192})d.DrawEllipse(Solid("17376F"),null,new Point(x,117),7,7);
    d.Pop();
   }
   var bitmap=new RenderTargetBitmap(n,n,96,96,PixelFormats.Pbgra32);bitmap.Render(v);
   var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bitmap));
   using(var stream=new MemoryStream()){png.Save(stream);data.Add(stream.ToArray());}
  }
  using(var bw=new BinaryWriter(File.Create("PhoneManager.ico"))){
   bw.Write((short)0);bw.Write((short)1);bw.Write((short)sizes.Length);
   int offset=6+16*sizes.Length;
   for(int i=0;i<sizes.Length;i++){
    bw.Write((byte)sizes[i]);bw.Write((byte)sizes[i]);bw.Write((short)0);bw.Write((short)1);bw.Write((short)32);
    bw.Write(data[i].Length);bw.Write(offset);offset+=data[i].Length;
   }
   foreach(var bytes in data)bw.Write(bytes);
  }
 }
}

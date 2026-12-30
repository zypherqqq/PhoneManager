using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Interop;
using System.Windows.Shapes;
using System.Text.RegularExpressions;

partial class PhoneManager {
 const double PillWidth=488,PillHeight=68;
 static Color Tint(string hex){return (Color)ColorConverter.ConvertFromString("#"+hex);}
 static string Flatten(string s){return Regex.Replace(s.Replace("\n"," · " ),@"\s+"," ").Trim();}
 Border Pill(Item item,bool live){
  var values=Format(item,1);
  var fill=new LinearGradientBrush(Tint("FC221F22"),Tint("FF171415"),90);
  var hover=new LinearGradientBrush(Tint("FF302D30"),Tint("FF252223"),90);
  var rim=new LinearGradientBrush(Tint("FF413B3E"),Tint("FF282325"),90);
  var card=new Border{Width=PillWidth,Height=PillHeight,CornerRadius=new CornerRadius(26),BorderThickness=new Thickness(1),BorderBrush=rim,Background=fill,SnapsToDevicePixels=true,RenderTransformOrigin=new Point(.5,.5)};
  var inside=new Grid();
  inside.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(65)});
  inside.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});
  inside.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(59)});
  var logo=Badge(On(1,0)?item.key:null,38,live);
  logo.HorizontalAlignment=HorizontalAlignment.Left;logo.Margin=new Thickness(16,0,0,0);logo.VerticalAlignment=VerticalAlignment.Center;
  inside.Children.Add(logo);
  var detail=new Grid{Height=44,VerticalAlignment=VerticalAlignment.Center};
  Grid.SetColumn(detail,1);
  TextOptions.SetTextFormattingMode(detail,TextFormattingMode.Display);
  TextOptions.SetTextRenderingMode(detail,TextRenderingMode.Grayscale);
  var head=new TextBlock{Text=Flatten(values[0]).Replace(" • ","   •   "),FontFamily=new FontFamily("Segoe UI"),FontWeight=FontWeights.SemiBold,Foreground=ColorOf("FAF8FA"),FontSize=15,TextTrimming=TextTrimming.CharacterEllipsis,TextWrapping=TextWrapping.NoWrap,VerticalAlignment=VerticalAlignment.Top};
  var line=new TextBlock{Text=Flatten(values[1]),FontFamily=new FontFamily("Segoe UI"),FontSize=13.5,Foreground=ColorOf("D2CDCF"),TextTrimming=TextTrimming.CharacterEllipsis,TextWrapping=TextWrapping.NoWrap,VerticalAlignment=VerticalAlignment.Top,Margin=new Thickness(0,22,0,0)};
  detail.Children.Add(head);detail.Children.Add(line);inside.Children.Add(detail);
  var close=new Border{Background=Brushes.Transparent,Width=40,Height=40,HorizontalAlignment=HorizontalAlignment.Center,CornerRadius=new CornerRadius(20),Margin=new Thickness(0,0,1,0)};
  Grid.SetColumn(close,2);
  var cross=new Path{Data=Geometry.Parse("M 1,1 L 12,12 M 1,12 L 12,1"),Width=14,Height=14,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center,StrokeThickness=1.35,Stroke=ColorOf("BDB8BB"),StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round};
  close.Child=cross;inside.Children.Add(close);card.Child=inside;
  if(live){
   card.Cursor=Cursors.Hand;
   card.MouseEnter+=(s,e)=>{card.Background=hover;PauseCountdown();};
   card.MouseLeave+=(s,e)=>{card.Background=fill;if(banner!=null&&card.IsHitTestVisible)ResumeCountdown();};
   close.MouseEnter+=(s,e)=>{cross.Stroke=Brushes.White;close.Background=ColorOf("19FFFFFF");};
   close.MouseLeave+=(s,e)=>{cross.Stroke=ColorOf("BDB8BB");close.Background=Brushes.Transparent;};
   close.MouseLeftButtonUp+=(s,e)=>{e.Handled=true;ExitPill();};
   card.MouseLeftButtonUp+=(s,e)=>OpenFeed();
  }
  return card;
 }
 static DoubleAnimationUsingKeyFrames Motion(params double[] points){
  var track=new DoubleAnimationUsingKeyFrames();
  for(int i=0;i<points.Length;i+=2)track.KeyFrames.Add(new LinearDoubleKeyFrame(points[i+1],KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(points[i]))));
  return track;
 }
 TimeSpan remaining;
 readonly System.Diagnostics.Stopwatch elapsed=new System.Diagnostics.Stopwatch();
 void PauseCountdown(){if(!dismiss.IsEnabled)return;dismiss.Stop();elapsed.Stop();remaining-=elapsed.Elapsed;}
 void ResumeCountdown(){if(dismiss.IsEnabled||banner==null)return;dismiss.Interval=remaining.TotalMilliseconds<16?TimeSpan.FromMilliseconds(16):remaining;elapsed.Restart();dismiss.Start();}
 void ExitPill(){
  dismiss.Stop();var b=banner;if(b==null)return;
  var canvas=b.Content as Grid;
  if(canvas==null){CloseBanner();return;}
  canvas.IsHitTestVisible=false;
  var scale=(ScaleTransform)((TransformGroup)canvas.RenderTransform).Children[0];
  var move=(TranslateTransform)((TransformGroup)canvas.RenderTransform).Children[1];
  var fade=Motion(0,1,75,.86,165,0);
  fade.Completed+=(s,e)=>{if(banner==b)CloseBanner();};
  scale.BeginAnimation(ScaleTransform.ScaleXProperty,Motion(0,1,40,.98,105,.80,165,.54));
  scale.BeginAnimation(ScaleTransform.ScaleYProperty,Motion(0,1,80,.94,165,.69));
  move.BeginAnimation(TranslateTransform.YProperty,Motion(0,0,60,1,120,14,165,46));
  canvas.BeginAnimation(UIElement.OpacityProperty,fade);
 }
 void ShowBanner(Item item){
  if(hidden||Get<CheckBox>("Pop").IsChecked!=true)return;
  CloseBanner();
  var area=SystemParameters.WorkArea;
  double width=Math.Min(area.Width,PillWidth+106);
  var b=new Window{Title="PhoneManager",Width=width,Height=112,WindowStyle=WindowStyle.None,ResizeMode=ResizeMode.NoResize,Topmost=true,ShowActivated=false,ShowInTaskbar=false,WindowStartupLocation=WindowStartupLocation.Manual,AllowsTransparency=true,Background=Brushes.Transparent,Icon=w.Icon,FontFamily=w.FontFamily};
  b.Left=BannerLeft(area,width);b.Top=area.Bottom-b.Height;
  var hwnd=new WindowInteropHelper(b).EnsureHandle();
  SetWindowLong(hwnd,-20,GetWindowLong(hwnd,-20)|0x08000080);
  if(protect&&!Affinity(b,true)){
   b.Close();Text("Info","Баннер скрыт. Windows не подтвердила защиту от захвата.");return;
  }
  var canvas=new Grid{Width=PillWidth,Height=PillHeight,VerticalAlignment=VerticalAlignment.Bottom,HorizontalAlignment=HorizontalAlignment.Center,Margin=new Thickness(0,0,0,7),RenderTransformOrigin=new Point(.5,.5)};
  var shadow=new Border{CornerRadius=new CornerRadius(26),Background=Brushes.Black,Effect=new DropShadowEffect{Color=Colors.Black,BlurRadius=22,ShadowDepth=8,Direction=270,Opacity=.96},IsHitTestVisible=false};
  canvas.Children.Add(shadow);canvas.Children.Add(Pill(item,true));
  var group=new TransformGroup();var scale=new ScaleTransform();var move=new TranslateTransform();
  group.Children.Add(scale);group.Children.Add(move);canvas.RenderTransform=group;
  b.Content=canvas;banner=b;
  scale.BeginAnimation(ScaleTransform.ScaleXProperty,Motion(0,.52,18,.77,42,1.045,64,1.09,87,1.081,110,1.041,142,1,178,.991,245,1));
  scale.BeginAnimation(ScaleTransform.ScaleYProperty,Motion(0,.58,18,.79,42,1.035,64,1.085,103,1.043,155,.994,235,1));
  move.BeginAnimation(TranslateTransform.YProperty,Motion(0,71,18,40,42,-6,64,-12,87,-9,110,-4,142,-1,167,1,235,0));
  canvas.BeginAnimation(UIElement.OpacityProperty,Motion(0,0,20,.91,42,1));
  remaining=TimeSpan.FromMilliseconds(seconds*1000-165);b.Show();if(!canvas.IsMouseOver)ResumeCountdown();
 }
}


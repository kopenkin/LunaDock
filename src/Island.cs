using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using System.Runtime.InteropServices;

// A capsule that grows out above the dock for a moment: a new song, the volume, another audio device.
partial class Luna{
 Island island;
 static TextBlock Symbol(string glyph,double size,string color){
  var t=Label(glyph,size,color);t.FontFamily=new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets");t.HorizontalAlignment=HorizontalAlignment.Center;return t;}
 // The dock on the screen with the pointer. None while a game or a video covers it.
 static Luna Here(){
  var at=System.Windows.Forms.Cursor.Position;var b=bars.FirstOrDefault(x=>x.screen.Bounds.Contains(at));return b!=null&&b.IsVisible&&!b.parked&&!b.full?b:null;}
 // Middle is the place of the capsule along the edge, in the units of the window. Level from 0 to 1, or less than 0 for none.
 void Say(string key,FrameworkElement face,string text,string detail,double level,double middle=-1,Action click=null){
  if(!opt.Island||parked||full||peek!=null||folder!=null)return;
  if(island!=null&&island.Colors!=Accent+Back("#F4F6FD","#302653","#272834")){island.Close();island=null;}
  if(island==null)island=new Island(this);island.Tell(key,face,text,detail,level,middle<0?mid:middle,click);}

 sealed class Island:Window{
  const double Wide=520,High=78;
  readonly Luna owner;readonly Border pill,face;readonly TextBlock text,detail,number;readonly Border rail,fill;readonly ScaleTransform scale=new ScaleTransform(.4,.4);
  readonly DispatcherTimer timer=new DispatcherTimer();string shown="";Action click;double last=-1;
  public readonly string Colors=Accent+Back("#F4F6FD","#302653","#272834");
  public string Text{get{return text.Text;}}public string Number{get{return number.Text;}}public bool Shown{get{return shown!="";}}public string Key{get{return shown;}}
  public Island(Luna host){
   owner=host;Title="Luna Dock · Капсула";WindowStyle=WindowStyle.None;ResizeMode=ResizeMode.NoResize;AllowsTransparency=true;Background=Brushes.Transparent;ShowInTaskbar=false;ShowActivated=false;Topmost=true;WindowStartupLocation=WindowStartupLocation.Manual;
   Width=Wide;Height=High;if(testing)Opacity=0;
   string ink=opt.Theme==1?"#20263B":"#FFFFFF";
   pill=Status.Sheet(23);pill.Height=46;pill.HorizontalAlignment=HorizontalAlignment.Center;pill.VerticalAlignment=VerticalAlignment.Center;pill.Padding=new Thickness(9,0,18,0);pill.Effect=Shadow(12,3,.35);pill.RenderTransform=scale;pill.RenderTransformOrigin=new Point(.5,1);
   var row=new StackPanel{Orientation=Orientation.Horizontal};pill.Child=row;
   face=new Border{Width=30,Height=30,Margin=new Thickness(0,0,10,0),VerticalAlignment=VerticalAlignment.Center};row.Children.Add(face);
   var words=new StackPanel{VerticalAlignment=VerticalAlignment.Center};row.Children.Add(words);
   text=Label("",13.5,ink,true);text.MaxWidth=300;text.TextTrimming=TextTrimming.CharacterEllipsis;words.Children.Add(text);
   detail=Label("",11.5,opt.Theme==1?"#475170":"#C9CCDF");detail.MaxWidth=300;detail.TextTrimming=TextTrimming.CharacterEllipsis;words.Children.Add(detail);
   rail=Box(3,Paint(opt.Theme==1?"#C9CFDF":"#4A4C5C"));rail.Width=130;rail.Height=6;rail.Margin=new Thickness(14,0,0,0);rail.VerticalAlignment=VerticalAlignment.Center;
   fill=Box(3,Paint(Accent));fill.HorizontalAlignment=HorizontalAlignment.Left;fill.Width=0;rail.Child=fill;row.Children.Add(rail);
   number=Label("",13,ink,true);number.Width=42;number.TextAlignment=TextAlignment.Right;row.Children.Add(number);
   Content=new Grid{Children={pill}};
   SourceInitialized+=delegate{((HwndSource)PresentationSource.FromVisual(this)).AddHook(host.NoFocus);};
   pill.MouseLeftButtonUp+=delegate{var c=click;Leave();if(c!=null)c();};
   timer.Tick+=delegate{if(pill.IsMouseOver)return;Leave();};
  }
  public void Tell(string key,FrameworkElement picture,string title,string more,double level,double middle,Action onClick){
   click=onClick;face.Child=picture;text.Text=title;detail.Text=more??"";detail.Visibility=String.IsNullOrEmpty(more)?Visibility.Collapsed:Visibility.Visible;
   bool bar=level>=0;rail.Visibility=number.Visibility=bar?Visibility.Visible:Visibility.Collapsed;
   if(bar){
    double to=130*Math.Max(0,Math.Min(1,level));number.Text=Math.Round(level*100)+" %";
    // The bar runs on from where it is, so a turn of the wheel looks like one movement.
    if(shown==key&&last>=0)fill.BeginAnimation(WidthProperty,new DoubleAnimation(to,TimeSpan.FromMilliseconds(130)));else{fill.BeginAnimation(WidthProperty,null);fill.Width=to;}
   }
   last=level;Put(middle);
   bool fresh=shown=="";shown=key;if(!IsVisible)Show();
   if(fresh)Grow(1,1,true);
   timer.Stop();timer.Interval=TimeSpan.FromMilliseconds(bar?1300:2800);timer.Start();
  }
  void Put(double middle){
   double x,y;
   if(owner.vertical){var w=owner.screen.WorkingArea;x=w.Left/owner.scale+(w.Width/owner.scale-Wide)/2;y=w.Bottom/owner.scale-High-12;}
   else{x=owner.Left+middle-Wide/2;y=owner.reverse?owner.Top+owner.edge+owner.ph-4:owner.Top+owner.edge-High+6;}
   var b=owner.screen.Bounds;x=Math.Max(b.Left/owner.scale,Math.Min(b.Right/owner.scale-Wide,x));
   // Near the corner the window stops at the edge of the screen and the capsule moves inside it.
   double want=owner.vertical?Wide/2:owner.Left+middle-x;pill.Margin=new Thickness(Math.Max(0,want*2-Wide),0,Math.Max(0,Wide-want*2),0);
   if(Left!=x)Left=x;if(Top!=y)Top=y;
  }
  void Grow(double size,double opacity,bool open){
   bool move=SystemParameters.ClientAreaAnimation;var time=Time(!move?1:open?330:170);
   var ease=open?(IEasingFunction)new BackEase{Amplitude=.45,EasingMode=EasingMode.EaseOut}:new QuadraticEase{EasingMode=EasingMode.EaseIn};
   var a=new DoubleAnimation(size,time){EasingFunction=ease};
   scale.BeginAnimation(ScaleTransform.ScaleXProperty,a);scale.BeginAnimation(ScaleTransform.ScaleYProperty,a);
   if(move)Keep(380);var fade=new DoubleAnimation(opacity,TimeSpan.FromMilliseconds(!move?1:open?140:170));
   if(!open)fade.Completed+=delegate{if(shown=="")Hide();};
   if(open)pill.BeginAnimation(OpacityProperty,new DoubleAnimation(pill.Opacity<1&&IsVisible?pill.Opacity:0,1,TimeSpan.FromMilliseconds(140)));else pill.BeginAnimation(OpacityProperty,fade);
  }
  public void Leave(){if(shown=="")return;timer.Stop();shown="";click=null;last=-1;Grow(.4,0,false);}
 }

 // ---- what is worth telling
 static string lastTrack;static string lastDevice;
 static void TellTrack(){
  var s=Media.Now;if(!s.Active){return;}
  string track=s.Title+"\n"+s.Artist;if(track==lastTrack)return;
  bool first=lastTrack==null;if(!s.Playing)return;lastTrack=track;if(first)return;
  var b=Here();if(b==null||b.status!=null&&b.status.PlayerOpen)return;
  var art=Box(8,null);art.Width=art.Height=30;Status.Paste(art,14);
  b.Say("track",art,s.Title,s.Artist,-1,-1,()=>{if(b.status!=null&&opt.Media)b.status.PlayerView();});
 }
 static void TellDevice(){
  var d=Sound.Now.Devices.FirstOrDefault(x=>x.Current);if(d==null||d.Id==lastDevice)return;
  bool first=lastDevice==null;lastDevice=d.Id;if(first)return;
  var b=Here();if(b!=null&&!(b.status!=null&&b.status.PanelOpen))b.Say("device",Symbol("\uE7F6",18,opt.Theme==1?"#20263B":"#FFFFFF"),d.Name,"Звук теперь здесь",-1);
 }
 void TileWheel(string[] p,FrameworkElement tile,int steps){
  if(p==StartTile||IsGroup(p)||IsBin(p))return;
  string name=NameFor(p);double middle=Canvas.GetLeft(tile)+tile.Width/2;
  Sound.NudgeApp(name,steps,(found,level)=>{
   if(found)Say("app:"+name,Tile(p,28),p[0],null,level,middle);else Say("app:"+name,Tile(p,28),p[0],"Сейчас без звука",-1,middle);});
 }
}

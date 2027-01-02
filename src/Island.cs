using System;
using System.Linq;
using System.Collections.Generic;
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
 void Say(string key,FrameworkElement face,string text,string detail,double level,double middle=-1,Action click=null,List<string> files=null){
  if(!opt.Island||parked||full||peek!=null||folder!=null)return;
  if(island!=null&&island.Colors!=Accent+Back("#F4F6FD","#302653","#272834")){island.Close();island=null;}
  if(island==null)island=new Island(this);island.Tell(key,face,text,detail,level,middle<0?mid:middle,click,files);}

 sealed class Island:Window{
  sealed class Act{public string Key,Text,Detail;public FrameworkElement Face;public double Level;public Action Click;public List<string> Files;public DateTime Until;}
  const double Wide=560,High=262;
  readonly Luna owner;readonly Border pill,face,ring,ringFace,rail,fill;readonly Grid inside=new Grid();readonly StackPanel row,stage;readonly TextBlock text,detail,number;readonly ScaleTransform scale=new ScaleTransform(.4,.4);
  readonly DispatcherTimer timer=new DispatcherTimer(),care=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(120)};
  Act now,before;double last=-1;Border big;Action sync;DateTime near;int turns;
  public readonly string Colors=Accent+Back("#F4F6FD","#302653","#272834");
  public string Text{get{return text.Text;}}public string Number{get{return number.Text;}}public bool Shown{get{return now!=null;}}public string Key{get{return now==null?"":now.Key;}}
  public string Beside{get{return before==null?"":before.Key;}}public bool Expanded{get{return big!=null;}}public Size Room{get{return new Size(pill.ActualWidth,pill.ActualHeight);}}
  public Island(Luna host){
   owner=host;Title="Luna Dock · Капсула";WindowStyle=WindowStyle.None;ResizeMode=ResizeMode.NoResize;AllowsTransparency=true;Background=Brushes.Transparent;ShowInTaskbar=false;ShowActivated=false;Topmost=true;WindowStartupLocation=WindowStartupLocation.Manual;
   Width=Wide;Height=High;if(testing)Opacity=0;string ink=opt.Theme==1?"#20263B":"#FFFFFF";
   pill=Status.Sheet(23);pill.Height=46;pill.Effect=Shadow(12,3,.35);pill.Child=inside;pill.Cursor=System.Windows.Input.Cursors.Hand;
   row=new StackPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(9,0,18,0),HorizontalAlignment=HorizontalAlignment.Center};inside.Children.Add(row);
   face=new Border{Width=30,Height=30,Margin=new Thickness(0,0,10,0),VerticalAlignment=VerticalAlignment.Center};row.Children.Add(face);
   var words=new StackPanel{VerticalAlignment=VerticalAlignment.Center};row.Children.Add(words);
   text=Label("",13.5,ink,true);text.MaxWidth=300;text.TextTrimming=TextTrimming.CharacterEllipsis;words.Children.Add(text);
   detail=Label("",11.5,opt.Theme==1?"#475170":"#C9CCDF");detail.MaxWidth=300;detail.TextTrimming=TextTrimming.CharacterEllipsis;words.Children.Add(detail);
   rail=Box(3,Paint(opt.Theme==1?"#C9CFDF":"#4A4C5C"));rail.Width=130;rail.Height=6;rail.Margin=new Thickness(14,0,0,0);rail.VerticalAlignment=VerticalAlignment.Center;
   fill=Box(3,Paint(Accent));fill.HorizontalAlignment=HorizontalAlignment.Left;fill.Width=0;rail.Child=fill;row.Children.Add(rail);
   number=Label("",13,ink,true);number.Width=42;number.TextAlignment=TextAlignment.Right;row.Children.Add(number);
   // The event before this one waits beside it in a small circle.
   ring=Status.Sheet(23);ring.Width=0;ring.Height=46;ring.Effect=Shadow(12,3,.35);ring.Opacity=0;ring.Cursor=System.Windows.Input.Cursors.Hand;ringFace=new Border{Width=30,Height=30};ring.Child=ringFace;
   bool top=host.reverse&&!host.vertical;var edge=top?VerticalAlignment.Top:VerticalAlignment.Bottom;pill.VerticalAlignment=ring.VerticalAlignment=edge;
   stage=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=edge,RenderTransform=scale,RenderTransformOrigin=new Point(.5,top?0:1)};stage.Children.Add(pill);stage.Children.Add(ring);Content=new Grid{Children={stage}};
   SourceInitialized+=delegate{((HwndSource)PresentationSource.FromVisual(this)).AddHook(host.NoFocus);};
   pill.MouseLeftButtonUp+=(o,e)=>{if(big!=null)return;if(Key=="track"&&Expand())return;var c=now==null?null:now.Click;Leave();if(c!=null)c();};
   // A file that has just arrived can be pulled right out of the capsule.
   Point from=new Point();bool held=false;pill.MouseLeftButtonDown+=(o,e)=>{held=now!=null&&now.Files!=null;from=e.GetPosition(pill);};
   pill.MouseMove+=(o,e)=>{if(!held)return;if(e.LeftButton!=System.Windows.Input.MouseButtonState.Pressed){held=false;return;}if((e.GetPosition(pill)-from).Length<6||now==null||now.Files==null)return;held=false;var files=now.Files;Leave();owner.Carry(files,false);};
   ring.MouseLeftButtonUp+=delegate{Swap();};
   timer.Tick+=delegate{if(big!=null||pill.IsMouseOver||ring.IsMouseOver)return;if(before!=null&&before.Until>DateTime.UtcNow){var b=before;Beside1(null);Apply(b);Wait(Math.Max(900,(b.Until-DateTime.UtcNow).TotalMilliseconds));}else Leave();};
   care.Tick+=delegate{if(big==null){care.Stop();return;}if(sync!=null)sync();if(pill.IsMouseOver){near=DateTime.UtcNow;Pressed();return;}if(Pressed()||(DateTime.UtcNow-near).TotalSeconds>2.5)Collapse();};
   Closed+=delegate{timer.Stop();care.Stop();if(big!=null)Media.Follow(false);};
  }
  void Wait(double ms){timer.Stop();timer.Interval=TimeSpan.FromMilliseconds(ms);timer.Start();}
  public void Tell(string key,FrameworkElement picture,string title,string more,double level,double middle,Action onClick,List<string> files=null){
   var act=new Act{Key=key,Face=picture,Text=title,Detail=more,Level=level,Click=onClick,Files=files};double stay=level>=0?1300:key.StartsWith("agent")||key=="aim"||files!=null?6000:2800;act.Until=DateTime.UtcNow.AddMilliseconds(stay);
   if(big!=null){if(key!=Key){act.Until=DateTime.UtcNow.AddSeconds(4);Beside1(act);}return;}
   if(before!=null&&before.Key==key)Beside1(null);
   else if(now!=null&&now.Key!=key&&now.Until>DateTime.UtcNow.AddMilliseconds(300)){var old=now;old.Until=DateTime.UtcNow.AddMilliseconds(stay+1700);face.Child=null;Beside1(old);}
   bool fresh=now==null;Apply(act);Put(middle);if(!IsVisible)Show();if(fresh)Grow(1,1,true);Wait(stay);
  }
  void Apply(Act a){
   bool same=now!=null&&now.Key==a.Key;now=a;face.Child=a.Face;text.Text=a.Text;detail.Text=a.Detail??"";detail.Visibility=String.IsNullOrEmpty(a.Detail)?Visibility.Collapsed:Visibility.Visible;
   bool bar=a.Level>=0;rail.Visibility=number.Visibility=bar?Visibility.Visible:Visibility.Collapsed;
   if(bar){
    double to=130*Math.Max(0,Math.Min(1,a.Level)),from=fill.Width;number.Text=Math.Round(a.Level*100)+" %";fill.Width=to;
    // The bar runs on from where it is, so a turn of the wheel looks like one movement.
    if(same&&last>=0&&Moves)fill.BeginAnimation(WidthProperty,To(from,to,140));
   }
   last=a.Level;}
  void Beside1(Act a){
   before=a;ringFace.Child=a==null?null:a.Face;double from=ring.Width,to=a==null?0:46;if(from==to)return;int turn=++turns;if(a!=null)ring.BorderThickness=new Thickness(1);
   Run(220,p=>{if(turn!=turns)return;double w=from+(to-from)*Soft(p);ring.Width=w;ring.Margin=new Thickness(w/46*8,0,0,0);ring.Opacity=w/46;},()=>{if(turn==turns&&to==0)ring.BorderThickness=new Thickness(0);});}
  public void Swap(){if(before==null||now==null||big!=null)return;var a=before;var b=now;b.Until=a.Until=DateTime.UtcNow.AddSeconds(5);ringFace.Child=null;face.Child=null;before=b;ringFace.Child=b.Face;Apply(a);Wait(2800);}
  // The song opens into a player in the same place.
  public bool Expand(){
   if(big!=null||owner.status==null||!Media.Now.Active)return false;
   big=owner.status.PlayerSheet(out sync,326);big.Background=null;big.BorderThickness=new Thickness(0);big.Opacity=0;big.VerticalAlignment=VerticalAlignment.Top;big.HorizontalAlignment=HorizontalAlignment.Center;big.Measure(new Size(326,500));double w=pill.ActualWidth,h=big.DesiredSize.Height;
   timer.Stop();inside.Children.Add(big);inside.ClipToBounds=true;pill.Cursor=null;near=DateTime.UtcNow;Pressed();care.Start();Media.Follow(true);var mine=big;
   Run(330,p=>{if(big!=mine)return;double q=Soft(p);pill.Width=w+(326-w)*q;pill.Height=46+(h-46)*q;pill.CornerRadius=new CornerRadius(23-4*q);row.Opacity=Math.Max(0,1-p*3);mine.Opacity=Math.Max(0,(p-.3)/.7);});
   row.IsHitTestVisible=false;return true;}
  public void Collapse(){
   if(big==null)return;var old=big;big=null;sync=null;care.Stop();Media.Follow(false);old.IsHitTestVisible=false;double h=pill.Height,w=pill.Width;row.Measure(new Size(600,46));double to=Math.Min(480,row.DesiredSize.Width+2);
   Run(260,p=>{double q=Soft(p);pill.Width=w+(to-w)*q;pill.Height=h+(46-h)*q;pill.CornerRadius=new CornerRadius(19+4*q);old.Opacity=Math.Max(0,1-p*2.5);row.Opacity=Math.Max(0,(p-.4)/.6);},()=>{inside.Children.Remove(old);inside.ClipToBounds=false;if(big!=null)return;pill.Width=Double.NaN;pill.Height=46;row.IsHitTestVisible=true;pill.Cursor=System.Windows.Input.Cursors.Hand;});
   Wait(1100);}
  void Put(double middle){
   double x,y;
   if(owner.vertical){var w=owner.screen.WorkingArea;x=w.Left/owner.scale+(w.Width/owner.scale-Wide)/2;y=w.Bottom/owner.scale-High-12;}
   else{x=owner.Left+middle-Wide/2;y=owner.reverse?owner.Top+owner.edge+owner.ph-4:owner.Top+owner.edge-High+6;}
   var b=owner.screen.Bounds;x=Math.Max(b.Left/owner.scale,Math.Min(b.Right/owner.scale-Wide,x));
   // Near the corner the window stops at the edge of the screen and the capsule moves inside it.
   double want=owner.vertical?Wide/2:owner.Left+middle-x;stage.Margin=new Thickness(Math.Max(0,want*2-Wide),16,Math.Max(0,Wide-want*2),16);
   if(Left!=x)Left=x;if(Top!=y)Top=y;
  }
  void Grow(double size,double opacity,bool open){
   bool move=Moves;var time=Time(!move?1:open?330:170);if(move)Keep(380);
   var ease=open?(IEasingFunction)new BackEase{Amplitude=.45,EasingMode=EasingMode.EaseOut}:new QuadraticEase{EasingMode=EasingMode.EaseIn};
   var a=new DoubleAnimation(size,time){EasingFunction=ease};
   scale.BeginAnimation(ScaleTransform.ScaleXProperty,a);scale.BeginAnimation(ScaleTransform.ScaleYProperty,a);
   if(open){stage.BeginAnimation(OpacityProperty,new DoubleAnimation(stage.Opacity<1&&IsVisible?stage.Opacity:0,1,TimeSpan.FromMilliseconds(140)));return;}
   var fade=new DoubleAnimation(opacity,TimeSpan.FromMilliseconds(!move?1:170));fade.Completed+=delegate{if(now==null){Hide();face.Child=null;Beside1(null);}};stage.BeginAnimation(OpacityProperty,fade);
  }
  public void Leave(){if(now==null)return;if(big!=null)Collapse();timer.Stop();now=null;last=-1;Grow(.4,0,false);}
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
  if(p==StartTile||IsGroup(p)||IsBin(p)||IsApps(p)||IsShelf(p)||IsGap(p))return;
  string name=NameFor(p);double middle=Canvas.GetLeft(tile)+tile.Width/2;
  Sound.NudgeApp(name,steps,(found,level)=>{
   if(found)Say("app:"+name,Tile(p,28),p[0],null,level,middle);else Say("app:"+name,Tile(p,28),p[0],"Сейчас без звука",-1,middle);});
 }
}

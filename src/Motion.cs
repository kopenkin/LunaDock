using System;
using System.Linq;
using System.Diagnostics;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Runtime.InteropServices;

// One place for every movement. Each one ends by itself, follows the speed chosen in the settings
// and is skipped when animations are switched off in Windows.
partial class Luna{
 // Pictures for checks and previews are taken without movement.
 static bool still;static bool Moves{get{return !still&&SystemParameters.ClientAreaAnimation&&opt.Speed<3;}}
 // Left alone, WPF draws by the coarse system timer: about 60 uneven frames a second. While something
 // moves, a clock of the monitor under the pointer asks for every frame. It stops with the movement.
 static DisplayClock metronome;static long beatUntil;static int beats;
 static void Keep(double ms){
  if(still||!Moves&&metronome==null)return;long now=Stopwatch.GetTimestamp();beatUntil=Math.Max(beatUntil,now+(long)((ms+40)*Stopwatch.Frequency/1000));
  if(metronome!=null)return;var host=bars.FirstOrDefault(b=>b.IsLoaded);if(host==null)return;
  var at=System.Windows.Forms.Cursor.Position;var under=System.Windows.Forms.Screen.AllScreens.FirstOrDefault(s=>s.Bounds.Contains(at))??host.screen;
  metronome=new DisplayClock(under.DeviceName,()=>{
   if(metronome==null)return;if(Stopwatch.GetTimestamp()>beatUntil||host.retired){metronome.Dispose();metronome=null;return;}
   // The clock of a moving row already asks for the same frames.
   if(bars.Any(b=>b.frames!=null))return;
   // An empty layer moves by nothing at all. That is enough to have the next frame drawn.
   host.veil.RenderTransform=new TranslateTransform((++beats&1)*.001,0);});
 }
 static double Soft(double p){return 1-Math.Pow(1-p,3);}
 static int moving;
 // Calls the step with 0..1 before every frame.
 static void Run(double ms,Action<double> step,Action done=null){
  if(!Moves){step(1);if(done!=null)done();return;}
  var clock=Stopwatch.StartNew();double length=ms/Pace;EventHandler tick=null;moving++;Keep(length);step(0);
  tick=(o,e)=>{double p=Math.Min(1,clock.Elapsed.TotalMilliseconds/length);if(p>=1){CompositionTarget.Rendering-=tick;moving--;}step(p);if(p>=1&&done!=null)done();};
  CompositionTarget.Rendering+=tick;
 }
 static DoubleAnimation To(double from,double to,double ms,bool spring=false){
  return new DoubleAnimation(from,to,Time(ms)){FillBehavior=FillBehavior.Stop,EasingFunction=spring?(IEasingFunction)new BackEase{Amplitude=.55,EasingMode=EasingMode.EaseOut}:new CubicEase{EasingMode=EasingMode.EaseOut}};}
 static ScaleTransform ScaleOf(UIElement e,Point origin){
  var s=e.RenderTransform as ScaleTransform;if(s==null||s.IsFrozen){s=new ScaleTransform(1,1);e.RenderTransform=s;e.RenderTransformOrigin=origin;}return s;}
 static void Scale(ScaleTransform s,double to,double ms,bool spring=false,double from=-1){
  double x=from<0?s.ScaleX:from;s.ScaleX=s.ScaleY=to;if(!Moves)return;var a=To(x,to,ms,spring);s.BeginAnimation(ScaleTransform.ScaleXProperty,a);s.BeginAnimation(ScaleTransform.ScaleYProperty,a);}

 // ---- panels above the dock
 static readonly HashSet<Popup> leaving=new HashSet<Popup>();
 static Point Foot(Popup p){return p.Placement==PlacementMode.Bottom?new Point(.5,0):p.Placement==PlacementMode.Left?new Point(1,.5):p.Placement==PlacementMode.Right?new Point(0,.5):new Point(.5,1);}
 // The panel moves inside a still frame. Windows places the frame, so the movement never shifts the panel.
 static FrameworkElement Inner(Popup p){var g=p.Child as Grid;return g!=null&&g.Children.Count==1?(FrameworkElement)g.Children[0]:(FrameworkElement)p.Child;}
 static void Reveal(Popup p){
  if(!(p.Child is Grid)){var sheet=p.Child;p.Child=null;var frame=new Grid();frame.Children.Add(sheet);p.Child=frame;}
  if(!Moves){p.IsOpen=true;return;}var e=Inner(p);double full=e.Opacity;
  // The first picture of a panel takes longer than a frame. The movement starts after it.
  e.Opacity=.01;var s=ScaleOf(e,Foot(p));s.ScaleX=s.ScaleY=.9;p.IsOpen=true;
  e.Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Loaded,new Action(delegate{if(leaving.Contains(p))return;e.Opacity=full;Scale(s,1,230,false,.9);e.BeginAnimation(OpacityProperty,To(0,full,150));}));}
 static void Conceal(Popup p){
  if(p==null||!p.IsOpen||leaving.Contains(p))return;if(!Moves){p.IsOpen=false;return;}
  leaving.Add(p);var e=Inner(p);e.IsHitTestVisible=false;Scale(ScaleOf(e,Foot(p)),.94,130);
  var a=To(e.Opacity,0,130);a.Completed+=delegate{e.Opacity=0;leaving.Remove(p);p.IsOpen=false;};e.BeginAnimation(OpacityProperty,a);}
 // A press of the mouse anywhere since the last look, even a very short one.
 static bool Pressed(){return (GetAsyncKeyState(1)&0x8001)!=0|(GetAsyncKeyState(2)&0x8001)!=0;}

 // ---- icons
 static void Lift(FrameworkElement tile,double to,double ms,bool spring=false,double from=-1){var s=tile.Tag as ScaleTransform;if(s!=null)Scale(s,to,ms,spring,from);}
 // An icon that is gone fades where it stood while the others close the gap.
 void Depart(FrameworkElement tile){
  if(!placed||!Moves){canvas.Children.Remove(tile);return;}
  tile.IsHitTestVisible=false;Panel.SetZIndex(tile,-1);Lift(tile,.5,170);var a=To(tile.Opacity,0,170);a.Completed+=delegate{canvas.Children.Remove(tile);};tile.BeginAnimation(OpacityProperty,a);tile.Opacity=0;}

 // ---- moving an icon by hand: the others make room at once
 double[] room=new double[0];int dropAt=-1;Vector pull;
 int Along(int k){double x=Pulled(k);return Enumerable.Range(PinOffset,pins.Count).OrderBy(n=>Math.Abs(x-Landing(k,n))).First();}
 double Pulled(int k){return Base(k)+(vertical?pull.Y:pull.X);}
 bool OverFolder(int k,int to){return to!=k&&to-PinOffset<pins.Count&&IsGroup(pins[to-PinOffset])&&!IsGroup(items[k])&&!IsApps(items[k])&&!IsGap(items[k])&&Math.Abs(Pulled(k)-Base(to))<icon*.3;}
 void Pull(string[] item,Vector by){
  pull=by;int k=items.IndexOf(item);if(k<0||pins.Count==0)return;int to=Along(k);
  bool into=OverFolder(k,to);for(int i=PinOffset;i<PinOffset+pins.Count;i++)if(IsGroup(items[i])&&i!=k){double want=into&&i==to?1.16:1;var s=buttons[i].Tag as ScaleTransform;if(s!=null&&s.ScaleX!=want&&(double)s.GetAnimationBaseValue(ScaleTransform.ScaleXProperty)!=want)Scale(s,want,150);}
  dropAt=into?k:to;Wake();}
 double RoomFor(int i,int k){return dropAt<0||k<0||i==k?0:k<dropAt&&i>k&&i<=dropAt?-step*Wide(k):k>dropAt&&i>=dropAt&&i<k?step*Wide(k):0;}
 // Returns true while the icons are still moving apart.
 bool Spread(double dt){
  if(room.Length!=items.Count)room=new double[items.Count];int k=dragging&&grab!=null?items.IndexOf(grab):-1;bool on=false;
  for(int i=0;i<room.Length;i++){double goal=RoomFor(i,k),d=goal-room[i];if(d==0)continue;if(Math.Abs(d)<.25||!Moves)room[i]=goal;else{room[i]+=d*(1-Math.Exp(-dt*20*Pace));on=true;}}
  return on;}
 // Everything continues from the place where the hand let go.
 void Release(string[] item,FrameworkElement tile){
  int k=items.IndexOf(item);bool was=dragging;dropAt=-1;
  tile.RenderTransform=Transform.Identity;tile.Opacity=1;Panel.SetZIndex(tile,0);if(!was||k<0||!placed)return;
  if(room.Length==items.Count&&tileShift.Length==items.Count){for(int i=0;i<items.Count;i++){tileShift[i]=tileShift[i]*glide.x+room[i];room[i]=0;}tileShift[k]=vertical?pull.Y:pull.X;glide=new Spring{x=Moves?1:0};}
  double side=vertical?pull.X:pull.Y;if(Moves&&side!=0){var t=new TranslateTransform();tile.RenderTransform=t;t.BeginAnimation(vertical?TranslateTransform.XProperty:TranslateTransform.YProperty,To(side,0,230));}
  Draw();}

 // ---- change of style: the old picture fades out over the new one
 readonly Canvas veil=new Canvas{IsHitTestVisible=false};
 static Image Photo(FrameworkElement e,double scale){
  if(e.ActualWidth<1||e.ActualHeight<1)return null;
  var b=new RenderTargetBitmap((int)Math.Ceiling(e.ActualWidth*scale),(int)Math.Ceiling(e.ActualHeight*scale),96*scale,96*scale,PixelFormats.Pbgra32);b.Render(e);b.Freeze();
  return new Image{Source=b,Width=e.ActualWidth,Height=e.ActualHeight,IsHitTestVisible=false};}
 Image Before(){try{return Moves&&IsVisible&&!parked&&slide.x==0&&canvas.Children.Count>0?Photo(canvas,scale):null;}catch{return null;}}
 void After(Image old){
  if(old==null)return;veil.Children.Clear();veil.Children.Add(old);canvas.BeginAnimation(OpacityProperty,To(0,1,280));
  var a=To(1,0,280);a.Completed+=delegate{veil.Children.Remove(old);};old.Opacity=0;old.BeginAnimation(OpacityProperty,a);}
 static void Enter(FrameworkElement e,double from,double ms){
  if(!Moves||from==0)return;var t=new TranslateTransform();e.RenderTransform=t;t.BeginAnimation(TranslateTransform.XProperty,To(from,0,ms));e.BeginAnimation(OpacityProperty,To(0,1,ms));}
 // A card closes up before it is taken away.
 static void Fold(FrameworkElement card,Action done){
  if(!Moves||card.ActualHeight<1){done();return;}
  card.IsHitTestVisible=false;double h=card.ActualHeight;var m=card.Margin;Run(170,p=>{double q=1-Soft(p);card.Opacity=q*q;card.Height=Math.Max(0,h*q);card.Margin=new Thickness(m.Left,m.Top*q,m.Right,m.Bottom*q);},done);}
 static void Tone(Action<Brush> set,Brush was,string color,double ms){
  var to=Parse(color,"#000000");var b=new SolidColorBrush(to);var old=was as SolidColorBrush;set(b);if(Moves&&old!=null)b.BeginAnimation(SolidColorBrush.ColorProperty,new ColorAnimation(old.Color,to,Time(ms)){FillBehavior=FillBehavior.Stop});}
 [DllImport("user32.dll")]static extern bool SetLayeredWindowAttributes(IntPtr h,uint key,byte alpha,uint flags);
}

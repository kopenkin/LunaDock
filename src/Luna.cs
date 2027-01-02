using System;
using System.IO;
using System.Diagnostics;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Interop;
using System.Windows.Input;
using System.Windows.Threading;
using System.Threading;
using System.Runtime.InteropServices;
using Screen=System.Windows.Forms.Screen;
using CursorPos=System.Windows.Forms.Cursor;

partial class Luna:Window{
 static string root=Paths.Root;
 static List<string[]> pins=new List<string[]>();
 static List<Luna> bars=new List<Luna>();
 static Options opt;static Studio studio;static string layout="";
 static string Layout(){return String.Join("|",Displays().Select(s=>s.DeviceName+s.Bounds+s.WorkingArea));}
#if TEST
 static Func<Screen[]> pretend;
#endif
 static Screen[] Displays(){
#if TEST
  if(pretend!=null)return pretend();
#endif
  return Screen.AllScreens;}

 // Existing windows are kept. Only a change of monitors creates or closes one.
 static void Refresh(bool restyle=false){
  ConfigureMotion();dirty=true;Sample();layout=Layout();
  var old=bars.ToList();var next=new List<Luna>();var list=AllItems();var photos=new Dictionary<Luna,Image>();
  foreach(var s in Displays()){
   if(opt.Primary&&!s.Primary)continue;
   var b=old.FirstOrDefault(o=>o.screen.DeviceName==s.DeviceName);
   if(b==null){b=new Luna(s);b.Show();}
   else{old.Remove(b);b.screen=s;if(restyle){photos[b]=b.Before();b.ClearTiles();}b.SetItems(list);}
   next.Add(b);
  }
  bars=next;
  foreach(var b in old){b.retired=true;b.Close();}
  foreach(var b in bars){if(!b.IsVisible&&!b.parked)b.Show();b.Place();Image photo;if(photos.TryGetValue(b,out photo))b.After(photo);}
  Desk.Place();
 }
 static void Save(){
  try{Profile.SavePins(pins);}catch(Exception ex){Log.Write("pins not saved: "+ex.Message);MessageBox.Show("Не удалось сохранить список приложений.\n"+ex.Message,"Luna Dock");}
  Application.Current.Dispatcher.BeginInvoke(new Action(delegate{Refresh();if(studio!=null)studio.Rebuild();}));
 }
 static void Keep(){
  try{opt.Store(Paths.Data);}catch(Exception ex){Log.Write("settings not saved: "+ex.Message);}
  Signal("Reload");ApplyKeys();
 }
 static void Settings(){
  if(studio==null){studio=new Studio();studio.Closed+=delegate{studio=null;foreach(var b in bars)b.Wake();};studio.Show();}
  studio.WindowState=WindowState.Normal;studio.Activate();
 }

 [STAThread]static void Main(string[] args){
  // Recovery comes first and does not need pins, settings or a free interface thread.
  if(args.Contains("--restore")){Recover();return;}
  bool proof=args.Contains("--proof"),first;
  string suffix=Paths.Tag+(proof?"_proof":"");
  using(var single=new Mutex(true,@"Local\LunaDock"+suffix,out first))
  using(var request=new EventWaitHandle(false,EventResetMode.AutoReset,@"Local\LunaDock_Options"+suffix)){
   if(!first){request.Set();return;}
   var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};Endure(app);
   try{
    testing=proof;
    opt=Profile.LoadOptions();FollowTheme();pins=Profile.LoadPins();
    if(proof){Proof();return;}
    Log.Write("start "+typeof(Luna).Assembly.GetName().Version+", pins="+pins.Count);
    pulse=new Pulse(own,true);
    Guard();Listen();Sound.Changed+=delegate{foreach(var b in bars)if(b.status!=null)b.status.SoundChanged();TellDevice();};Sound.MicChanged+=delegate{foreach(var b in bars)if(b.status!=null){b.Place();b.status.MicLook();}};Sound.Start();Agents.Heard+=TellAgent;FollowAgents();Arrivals.Came+=TellArrived;FollowArrivals();
    Media.Changed+=delegate{foreach(var b in bars)if(b.status!=null&&b.status.MediaChanged())b.Place();TellTrack();if(opt.Accent==2){lookChecked=default(DateTime);WatchLook();}};Media.Start();
    Notices.Changed+=delegate{foreach(var b in bars)if(b.status!=null)b.status.NoticesChanged();};if(opt.Bell)Notices.Start();
    Weather.Changed+=delegate{foreach(var b in bars)if(b.status!=null)b.status.WeatherChanged();};WatchBin();
    Update.Changed+=delegate{foreach(var b in bars)if(b.status!=null)b.status.UpdateMark();if(studio!=null&&studio.page==3)studio.Rebuild();};Update.Start();OfferApps();Refresh();
    if(args.Contains("--settings"))Settings();
    // The list is ready before the folder is opened for the first time.
    if(pins.Any(IsApps)){var early=new DispatcherTimer(DispatcherPriority.Background){Interval=TimeSpan.FromSeconds(12)};early.Tick+=delegate{early.Stop();Apps.Ask();};early.Start();}
    var slow=new DispatcherTimer(DispatcherPriority.Normal){Interval=TimeSpan.FromMilliseconds(500)};
    slow.Tick+=delegate{Slow(request);};slow.Start();
    // The guard may hide the Windows taskbar only after both docks are on screen.
    app.Dispatcher.BeginInvoke(DispatcherPriority.ContextIdle,new Action(delegate{
     pulse.Ready=true;FollowDesk();
     foreach(var b in bars)Log.Write(b.screen.DeviceName+" tiles="+b.items.Count+" glass="+(b.glass.Count(g=>g.enabled)+(b.statusGlass!=null&&b.statusGlass.enabled?1:0))+" clock="+(b.status!=null&&b.status.IsVisible));
    }));
    app.Run();
   }catch(Exception ex){Log.Write("stopped by an error: "+ex);Environment.ExitCode=Fallen;}
   finally{Aim.Off();Desk.Stop();Unlisten();StopMotion();Release();if(pulse!=null)pulse.Dispose();}
  }
 }
 static int beat;
 // One failed step of a timer or a click is written down and forgotten. Many in a row mean that the
 // dock is broken: it ends, the taskbar returns and the guard starts it again.
 public const int Fallen=3;static readonly Queue<DateTime> slips=new Queue<DateTime>();
 static bool Slip(Exception ex){
  var now=DateTime.UtcNow;
  while(slips.Count>0&&(now-slips.Peek()).TotalSeconds>60)slips.Dequeue();slips.Enqueue(now);
  if(slips.Count<=5)Log.Write("continued after an error: "+ex);return slips.Count<20&&!(ex is OutOfMemoryException);}
 static void Endure(Application app){
  app.DispatcherUnhandledException+=(o,e)=>{if(app.Dispatcher.HasShutdownStarted||Slip(e.Exception))e.Handled=true;};
  AppDomain.CurrentDomain.UnhandledException+=(o,e)=>Log.Write("fatal error: "+e.ExceptionObject);}
 static void Slow(EventWaitHandle request){
  pulse.Beat=++beat;
  if(Apps.Ready&&Apps.Dark!=Faces.Dark)Apps.Ask();
  CheckGuard();Desk.Check();WatchLanguage();WatchCaps();WatchLook();
  if(request.WaitOne(0))Settings();
  foreach(var b in bars)if(b.status!=null){b.status.Tick();if(b.status.MediaStale&&b.status.MediaChanged())b.Place();}
  // A drag whose end was never reported (the screen was locked, say) must not hold the dock forever.
  foreach(var b in bars)if(b.grab==null||(GetAsyncKeyState(1)&0x8000)!=0)b.orphan=0;else if(++b.orphan>2){b.orphan=0;var held=b.items.IndexOf(b.grab);if(held>=0)b.Release(b.grab,b.buttons[held]);b.grab=null;b.dragging=false;}
  if(bars.Any(b=>b.Busy))return;
  if(layout!=Layout()){Refresh();return;}
  Steady();
  if(dirty||(DateTime.UtcNow-sampled).TotalSeconds>10)Pump();
  else foreach(var b in bars)b.Check();
 }

 [DllImport("user32.dll")]static extern IntPtr GetForegroundWindow();
 [DllImport("user32.dll")]static extern bool GetWindowRect(IntPtr h,out RectI r);
 [DllImport("user32.dll")]static extern bool SetForegroundWindow(IntPtr h);
 [DllImport("user32.dll")]static extern bool IsIconic(IntPtr h);
 [DllImport("user32.dll")]static extern bool ShowWindowAsync(IntPtr h,int n);
 [DllImport("user32.dll")]static extern bool DestroyIcon(IntPtr h);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern int GetClassName(IntPtr w,System.Text.StringBuilder name,int max);
 struct RectI{public int x,y,r,b;}

 // Critically damped spring. Keeps its speed when the target changes and gives
 // the same motion at any refresh rate.
 struct Spring{
  public double x,v;
  public void Step(double target,double omega,double dt,double rest){
   double d=x-target,t=(v+omega*d)*dt,e=Math.Exp(-omega*dt);
   x=target+(d+t)*e;v=(v-omega*t)*e;
   if(Math.Abs(x-target)<rest&&Math.Abs(v)<rest*omega){x=target;v=0;}
  }
 }

 Screen screen;Canvas canvas=new Canvas();
 List<string[]> items=new List<string[]>();
 List<FrameworkElement> buttons=new List<FrameworkElement>();
 List<Border> dots=new List<Border>(),panels=new List<Border>();List<int> groups=new List<int>();
 double scale=1,step,start,center,span,icon,edge,ph,mid,length,depth;
 bool covered,menu,full,retired,parked,vertical,reverse,placed,seen;
 Spring slide,zoom,glide;double offset{get{return slide.x;}}
 // Distance of every tile and panel edge from its new place while the row rearranges.
 double[] tileShift=new double[0],leftShift=new double[0],rightShift=new double[0];
 string plateKey="";ContextMenu popup;
 DispatcherTimer idle=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(70)};
 DisplayClock frames;long lastFrame;System.Drawing.Point lastCursor;
#if TEST
 List<long> drawTimes=new List<long>();
#endif
 int orphan;bool Busy{get{return grab!=null||menu;}}

 Luna(Screen s){
  screen=s;WindowStyle=WindowStyle.None;ResizeMode=ResizeMode.NoResize;AllowsTransparency=true;Background=Brushes.Transparent;
  ShowInTaskbar=false;ShowActivated=false;Topmost=true;Title="Luna Dock";WindowStartupLocation=WindowStartupLocation.Manual;
  Left=s.WorkingArea.Left+20;Top=s.WorkingArea.Top+20;Height=116;Width=600;var layers=new Grid();layers.Children.Add(canvas);layers.Children.Add(veil);Content=layers;
  SetItems(AllItems());
  SourceInitialized+=delegate{((HwndSource)PresentationSource.FromVisual(this)).AddHook(NoFocus);((HwndSource)PresentationSource.FromVisual(this)).AddHook(Steadied);};
  hoverTimer.Tick+=delegate{HoverTick();};
  MouseRightButtonUp+=delegate{CloseFolder();Menu(null);};
  MouseMove+=delegate{if(opt.Magnify)Wake();};MouseEnter+=delegate{Flakes();};
  AllowDrop=true;BindShelf();
  idle.Tick+=delegate{Draw();};
  Closed+=delegate{
   Rest(false);ClosePeek();CloseFolder();if(island!=null)island.Close();ClearGlass();if(status!=null)status.Close();
   if(!testing&&!retired&&bars.Contains(this)&&!Dispatcher.HasShutdownStarted)Application.Current.Shutdown();};
 }
 IntPtr NoFocus(IntPtr h,int msg,IntPtr wp,IntPtr lp,ref bool handled){
  if(msg==0x21){handled=true;return new IntPtr(3);}return IntPtr.Zero;}
 IntPtr Steadied(IntPtr h,int msg,IntPtr wp,IntPtr lp,ref bool handled){return retired?IntPtr.Zero:Follow(spot,h,msg,lp);}

 // The plain line is thin and half transparent, so that it does not compete with the icons.
 static string DotColor{get{return (opt.Mark==0?"#80":"#")+(opt.Theme==1?"30394E":"EDF4FF");}}
 static double DotThick{get{return opt.Mark==1?5:opt.Mark==2?3.5:2;}}
 void ClearTiles(){
  if(island!=null){island.Close();island=null;}
  foreach(var c in captions.Values)canvas.Children.Remove(c);captions.Clear();if(divider!=null){canvas.Children.Remove(divider);divider=null;}
  foreach(var b in buttons)canvas.Children.Remove(b);foreach(var d in dots)canvas.Children.Remove(d);
  buttons.Clear();dots.Clear();marked.Clear();items=new List<string[]>();plateKey="";placed=false;
 }
 // Keeps the tiles of unchanged applications and touches only the difference.
 void SetItems(List<string[]> next){
  if(items.SequenceEqual(next))return;
  if(hover!=null&&!next.Contains(hover)){ClosePeek();hover=null;}
  if(folderItem!=null&&!next.Contains(folderItem))CloseFolder();
  var was=new Dictionary<string[],double>();
  if(placed)for(int i=0;i<items.Count;i++)was[items[i]]=Base(i)+tileShift[i]*glide.x;
  var leftWas=new double[panels.Count];var rightWas=new double[panels.Count];
  if(placed)for(int g=0;g<panels.Count;g++){leftWas[g]=PanelLeft(g)+leftShift[g]*glide.x;rightWas[g]=PanelRight(g)+rightShift[g]*glide.x;}
  var newButtons=new List<FrameworkElement>();var newDots=new List<Border>();
  foreach(var p in next){
   int i=items.IndexOf(p);
   if(i>=0){newButtons.Add(buttons[i]);newDots.Add(dots[i]);continue;}
   var tile=Tile(p,50,true);tile.Cursor=Cursors.Hand;if(opt.Tips&&!IsGap(p))tile.ToolTip=p[0];
   ToolTipService.SetInitialShowDelay(tile,300);ToolTipService.SetPlacement(tile,System.Windows.Controls.Primitives.PlacementMode.Mouse);
   Bind(tile,p);canvas.Children.Add(tile);newButtons.Add(tile);
   var dot=Box(3,null);Shape(dot,DotColor);dot.Width=dot.Height=4;dot.IsHitTestVisible=false;dot.Opacity=0;canvas.Children.Add(dot);newDots.Add(dot);
   if(placed&&Moves){tile.BeginAnimation(OpacityProperty,To(0,1,170));Lift(tile,1,300,true,.4);}
  }
  for(int i=0;i<items.Count;i++)if(!next.Contains(items[i])){marked.Remove(items[i]);Depart(buttons[i]);canvas.Children.Remove(dots[i]);TextBlock c;if(captions.TryGetValue(items[i],out c)){canvas.Children.Remove(c);captions.Remove(items[i]);}}
  items=next;buttons=newButtons;dots=newDots;
  bool animate=placed&&Moves;placed=false;glide=new Spring();tileShift=new double[items.Count];
  if(!IsLoaded||PresentationSource.FromVisual(this)==null)return;
  leftShift=rightShift=new double[0];Measure();
  if(!animate)return;
  for(int i=0;i<items.Count;i++){double x;if(was.TryGetValue(items[i],out x))tileShift[i]=x-Base(i);}
  if(leftWas.Length==panels.Count)for(int g=0;g<panels.Count;g++){leftShift[g]=leftWas[g]-PanelLeft(g);rightShift[g]=rightWas[g]-PanelRight(g);}
  glide=new Spring{x=1};Draw();
 }
 static void Pin(string[] paths){
  bool changed=false;
  foreach(string f in paths){
   if(PinnedIcons>=Profile.Limit||Profile.Contains(pins,f))continue;
   bool folder=Directory.Exists(f);
   if(!folder&&!new[]{".lnk",".exe",".url"}.Contains(Path.GetExtension(f).ToLowerInvariant()))continue;
   string name="-";
   try{int idx;string exe;Resolve(f,out idx,out exe);if(exe.EndsWith(".exe",StringComparison.OrdinalIgnoreCase))name=Path.GetFileNameWithoutExtension(exe);}catch{}
   var pin=new[]{folder?Path.GetFileName(f):Path.GetFileNameWithoutExtension(f),f,f,name};
   try{pin=Profile.Adopt(pin);}catch(Exception ex){Log.Write("shortcut not copied: "+ex.GetType().Name);}
   pins.Add(pin);changed=true;
  }
  if(changed)Save();
 }

 readonly Dictionary<string[],TextBlock> captions=new Dictionary<string[],TextBlock>();readonly List<FrameworkElement> caps=new List<FrameworkElement>();
 Border divider;double below;
 // The dock on the other monitors may have a size of its own.
 double MySize{get{return opt.Size*(screen.Primary?1:Math.Max(50,Math.Min(150,opt.OtherSize))/100.0);}}
 void Captions(){
  foreach(var p in items){
   TextBlock t;bool have=captions.TryGetValue(p,out t);if(below==0){if(have){canvas.Children.Remove(t);captions.Remove(p);}continue;}
   if(have)continue;t=Label(IsGap(p)?"":p[0],10.5,opt.Theme==1?"#30394E":"#EDF4FF");t.TextAlignment=TextAlignment.Center;t.TextTrimming=TextTrimming.CharacterEllipsis;t.IsHitTestVisible=false;captions[p]=t;canvas.Children.Add(t);}
 }
 // Between the pinned programs and those that are only open. -1 when there is nothing to divide.
 int Border1(){int k=PinOffset+pins.Count,n=items.Count(p=>!IsBin(p)&&!IsShelf(p));return (opt.Divider||opt.Recent)&&k>0&&k<n&&!groups.Contains(k)?k:-1;}
 int Group(int i){int g=0;while(g<groups.Count-2&&i>=groups[g+1])g++;return g;}
 double Base(int i){return start+step*(places[i]+places[i+1])/2+24*Group(i);}
 double PanelLeft(int g){return start+places[groups[g]]*step+24*g;}
 double PanelRight(int g){return buttons.Count==0?PanelLeft(g)+span:start+places[groups[g+1]]*step+24*g;}

 // The window always covers the whole screen edge. Its empty part lets clicks through,
 // so adding an application never moves or resizes a window.
 void Measure(){
  scale=PresentationSource.FromVisual(this).CompositionTarget.TransformToDevice.M11;
  var w=DockArea(screen);vertical=opt.Edge>=2;reverse=opt.Edge==1||opt.Edge==2;
  length=(vertical?w.Height:w.Width)/scale;
  double reserve=opt.Clock?(opt.Edge==0?Status.Reserve:opt.Edge==3?MySize+65:0):0;
  int count=buttons.Count;places=PlacesOf(items);double whole=places[count];
  groups.Clear();groups.Add(0);
  if(opt.Split&&count>2){
   if(IsFolder(items[0]))groups.Add(1);else if(items[0]==StartTile&&count>3&&IsFolder(items[1]))groups.Add(2);
   if(IsFolder(items[count-1])||IsBin(items[count-1]))groups.Add(count-1);
   if(groups.Count==1)groups.Add(count/2);}
  groups.Add(count);
  step=Math.Min(MySize+opt.Gap,(length-reserve-125-24*(groups.Count-2))/Math.Max(1,whole));icon=Math.Max(10,Math.Min(MySize,step-4));
  span=Math.Max(44,step*whole+24*(groups.Count-2));
  below=opt.Labels&&!vertical?14:0;ph=icon+24+below;Captions();depth=ph+opt.Inset+opt.Zoom+15;edge=reverse?opt.Inset:depth-opt.Inset-ph;
  double free=Math.Max(0,(length-span-120)/2);
  mid=length/2+Math.Min((opt.Align-1)*Math.Max(0,free-6),free-reserve);start=mid-span/2;
  double wide=vertical?depth:length,high=vertical?length:depth;
  double left=vertical&&!reverse?w.Right/scale-wide:w.Left/scale,top=!vertical&&!reverse?w.Bottom/scale-high:w.Top/scale;
  placing=true;if(Width!=wide)Width=wide;if(Height!=high)Height=high;if(Left!=left)Left=left;if(Top!=top)Top=top;placing=false;spot.Keep(this,scale);
  string key=ph+"|"+opt.Theme+"|"+opt.Auto+opt.Tint+"|"+Snowing+vertical+"|"+opt.Opacity+"|"+opt.Round+"|"+opt.Shade+"|"+(groups.Count-1);
  if(key!=plateKey){
   foreach(var b in panels)canvas.Children.Remove(b);panels.Clear();foreach(var c in caps)canvas.Children.Remove(c);caps.Clear();
   for(int g=0;g<groups.Count-1;g++){var b=Plate(ph);panels.Add(b);Panel.SetZIndex(b,-2);canvas.Children.Add(b);
    if(Snowing&&!vertical){var c=SnowCap(11+g,PanelRight(g)-PanelLeft(g));caps.Add(c);Panel.SetZIndex(c,-1);canvas.Children.Add(c);}}
   plateKey=key;
  }
  if(tileShift.Length!=count)tileShift=new double[count];
  if(leftShift.Length!=panels.Count){leftShift=new double[panels.Count];rightShift=new double[panels.Count];}
  placed=true;
 }
 void Place(){
  Measure();
  if(!opt.Acrylic)ClearGlass();
  if(opt.Clock){if(status==null){status=new Status();status.Opacity=Opacity;}status.Place(this);}
  else if(status!=null){status.Close();status=null;if(statusGlass!=null){statusGlass.Dispose();statusGlass=null;}}
  Check();Draw();
 }
 void Check(){
  bool before=full,cover=covered,first=!seen;seen=true;
  var top=TopWindow(screen.Bounds);RectI r;full=covered=false;
  if(top!=IntPtr.Zero&&GetWindowRect(top,out r)){
   var w=screen.WorkingArea;
   covered=r.x<=w.Left+8&&r.r>=w.Right-8&&r.y<=w.Top+8&&r.b>=w.Bottom-4;
   full=CoversScreen(top,r,screen);
  }
  // Started during a game or a video: stay away from the first frame on.
  if(full&&first){slide=new Spring{x=depth+5};parked=true;Hide();}
  // At the start the dock rises from the edge.
  else if(first&&!testing&&Moves)slide=new Spring{x=depth+5};
  if(!full&&parked){parked=false;Show();}
  var front=GetForegroundWindow();string active=opt.ActiveAccent?windows.FirstOrDefault(w=>w.Value.Contains(front)).Key:null;
  for(int i=0;i<dots.Count;i++){
   var names=NamesOf(items[i]);double o=opt.Dots&&names.Any(n=>running.ContainsKey(n)&&(!opt.DotsHere||HasWindowHere(n)))?1:0;bool calling=opt.Dots&&names.Any(Calling);if(calling)o=1;
   double was=(double)dots[i].GetAnimationBaseValue(OpacityProperty);if(was!=o){dots[i].Opacity=o;if(Moves)dots[i].BeginAnimation(OpacityProperty,To(was,o,220));}
   MarkDot(dots[i],items[i],calling,active!=null&&names.Any(n=>String.Equals(n,active,StringComparison.OrdinalIgnoreCase)));
  }
  if(full!=before||cover!=covered)Wake();
  UpdateStatus();UpdateGlass();
 }
 void UpdateStatus(){
  if(status==null)return;
  var pos=CursorPos.Position;status.UpdateVisibility(this,pos.X/scale,pos.Y/scale);
 }

 // Frames follow the refresh of the dock's own monitor and stop as soon as nothing moves.
 void Wake(){
  if(retired||parked||frames!=null)return;
  idle.Stop();lastFrame=0;frames=new DisplayClock(screen.DeviceName,Draw);
 }
 void Rest(bool watch){
  if(frames!=null){frames.Dispose();frames=null;}
  if(watch&&!idle.IsEnabled)idle.Start();else if(!watch)idle.Stop();
 }
 void SetPos(FrameworkElement e,double x,double y,double w,double h){
  e.Width=vertical?h:w;e.Height=vertical?w:h;Canvas.SetLeft(e,vertical?y:x);Canvas.SetTop(e,vertical?x:y);}
 void Draw(){
  if(!placed||parked)return;
  long now=Stopwatch.GetTimestamp();
  double dt=lastFrame==0||frames==null?.006:Math.Min(.05,(now-lastFrame)/(double)Stopwatch.Frequency);lastFrame=now;
  var pos=CursorPos.Position;double xx=pos.X/scale-Left,yy=pos.Y/scale-Top,x=vertical?yy:xx,y=vertical?xx:yy;
  bool still=pos==lastCursor;lastCursor=pos;
  double distance=reverse?y:depth-y;
  bool near=Math.Abs(x-mid)<span/2+23&&distance>=0&&distance<=(slide.x>ph*.6?14:depth-4);
  double target=full||(opt.Hide==2||opt.Hide==1&&covered)&&!near&&!menu&&peek==null&&folder==null&&hostFlight!=this&&grab==null&&studio==null?depth+5:0;
  slide.Step(target,37*Pace,dt,.3);
  double z=!dragging&&opt.Magnify&&opt.Zoom>0&&near&&slide.x<20&&!menu?1:0;
  zoom.Step(z,32*Pace,dt,.006);glide.Step(0,24*Pace,dt,.002);bool apart=Spread(dt);
  if(near)center=x;
  double delta=reverse?-slide.x:slide.x;canvas.RenderTransform=new TranslateTransform(vertical?delta:0,vertical?0:delta);
  double ext=zoom.x*opt.Zoom*.69;
  for(int g=0;g<panels.Count;g++){
   double left=PanelLeft(g)+leftShift[g]*glide.x,right=PanelRight(g)+rightShift[g]*glide.x;
   double l=left+ext*Math.Tanh((left-center)/step*2),r=right+ext*Math.Tanh((right-center)/step*2);
   SetPos(panels[g],l-6,edge,r-l+12,ph);
   if(g<caps.Count){double round=ph*opt.Round/200.0*.6;SetPos(caps[g],l-6+round,edge-6,Math.Max(10,r-l+12-2*round),17);}
  }
  double line=opt.Mark==1?5:Math.Round(Math.Min(icon*.48,28)),thick=DotThick;
  int cut=Border1();if(cut>=0&&divider==null){divider=Box(1,Paint(opt.Theme==1?"#40000000":"#50FFFFFF"));divider.IsHitTestVisible=false;canvas.Children.Add(divider);}
  if(divider!=null){divider.Visibility=cut>=0?Visibility.Visible:Visibility.Hidden;if(cut>=0){double at=start+step*places[cut]+24*Group(cut);SetPos(divider,at+ext*Math.Tanh((at-center)/step*1.5)-.75,edge+ph*.24,1.5,ph*.52);}}
  for(int i=0;i<buttons.Count;i++){
   double baseX=Base(i)+tileShift[i]*glide.x+room[i],d=(baseX-center)/step;
   double size=icon+zoom.x*opt.Zoom*Math.Exp(-d*d*1.6),cx=baseX+ext*Math.Tanh(d*1.5);
   double wide=IsGap(items[i])?step*GapWide*size/icon:size;SetPos(buttons[i],cx-wide/2,edge+(reverse?14:ph-14-below-size),wide,size);
   SetPos(dots[i],cx-line/2,edge+Math.Round((reverse?5:ph-9)-(thick-3.5)/2),line,thick);
   if(below>0){var t=captions[items[i]];t.Width=step-2;Canvas.SetLeft(t,cx-step/2+1);Canvas.SetTop(t,edge+(reverse?14+icon:ph-13-below));double o=1-Math.Min(1,zoom.x*2);if(t.Opacity!=o)t.Opacity=o;}
  }
  UpdateGlass();if(opt.Hide!=0)UpdateStatus();
#if TEST
  if(frames!=null)drawTimes.Add(now);
#endif
  bool moving=slide.x!=target||zoom.x!=z||glide.x!=0||apart||zoom.x>0&&!still;
  if(moving){Wake();return;}
  if(full){
   // A transparent topmost window over a game would keep it from using the screen directly.
   Rest(false);parked=true;Hide();UpdateGlass();return;}
  Rest(opt.Hide!=0||zoom.x>0);
 }

 void Launch(string[] p){
  try{
   Expect(p,screen);Bounce(p);
   // Packages have an exclamation mark in the name. Other names may contain spaces and commas.
   if(p[1].StartsWith(@"shell:AppsFolder\",StringComparison.OrdinalIgnoreCase)&&p[1].IndexOf('!')<0){Execute(p[1],null,screen);return;}
   if(p[1].StartsWith("shell:")){Process.Start("explorer.exe",p[1]);return;}
   Execute(p[1],p[1].EndsWith(".exe",StringComparison.OrdinalIgnoreCase)?Path.GetDirectoryName(p[1]):null,screen);
  }catch(Exception ex){MessageBox.Show(ex.Message,"Luna Dock");}
 }
 static void Move(string[] p,int by){
  int k=pins.IndexOf(p),to=k+by;if(k<0||to<0||to>=pins.Count)return;
  pins.RemoveAt(k);pins.Insert(to,p);Save();}
 void NewMenu(){
  menu=true;popup=new ContextMenu{Resources=MenuLook(),PlacementTarget=this,Placement=System.Windows.Controls.Primitives.PlacementMode.MousePoint};popup.Closed+=delegate{menu=false;Wake();};}
 void Menu(string[] p,string[] group=null){
  int k=p==null?-1:pins.IndexOf(p);NewMenu();
  if(p==null){Add("Все окна",()=>AllWindows(false),"\uE7C4");Add("Снимок экрана",()=>Snip.Start(Snip.Area),"\uE8C6");Add("Пипетка",()=>Snip.Start(Snip.Colour),"\uEF3C");Add("Показать рабочий стол",ToggleDesktop,"\uE7F4");Add(opt.Stacks?"Вернуть значки рабочего стола":"Собрать рабочий стол в стопки",()=>SwitchDesk(!opt.Stacks),"\uE8F1");AddGapItems(placed?PlaceAt(vertical?CursorPos.Position.Y/scale-Top:CursorPos.Position.X/scale-Left):pins.Count," здесь");Add("Диспетчер задач",()=>Run("taskmgr.exe"),"\uE9D9");popup.Items.Add(new Separator());}
  else if(p==StartTile){SystemMenu();AddIconItems(p);popup.Items.Add(new Separator());}
  else if(IsBin(p)){BinMenu();AddIconItems(p);popup.Items.Add(new Separator());}
  else if(IsShelf(p)){AddHeading(p[0]);if(Shelf.Now.Count>0)Add("Очистить полку",()=>Shelf.Remove(Shelf.Now.ToList()),"\uE894");popup.Items.Add(new Separator());}
  else if(IsGap(p))GapMenu(p,k);
  else if(IsApps(p)){
   AddHeading(p[0]);if(k>0)Add("Сдвинуть влево",()=>Move(p,-1),"\uE76B");if(k<pins.Count-1)Add("Сдвинуть вправо",()=>Move(p,1),"\uE76C");
   AddGapItems(k+1," справа");AddIconItems(p);Add("Убрать из дока",DropApps,"\uE77A");popup.Items.Add(new Separator());
  }else if(IsGroup(p)){
   AddHeading(p[0]);Add("Распустить папку",()=>Dissolve(p),"\uE8B7");
   if(k>0)Add("Сдвинуть влево",()=>Move(p,-1),"\uE76B");if(k<pins.Count-1)Add("Сдвинуть вправо",()=>Move(p,1),"\uE76C");AddGapItems(k+1," справа");
   popup.Items.Add(new Separator());
  }else{
   AddHeading(p[0]);AddJumpItems(p);
   bool known=k>=0||group!=null||Recents.Has(p)&&!windows.ContainsKey(NameFor(p));
   if(known)Add(windows.ContainsKey(NameFor(p))?"Открыть новое окно":"Открыть",()=>Launch(p),"\uE8A7");
   if(CanElevate(p))Add("Запуск от администратора",()=>{try{Expect(p,screen);Execute(p[1],null,screen,null,"runas");}catch(Exception ex){MessageBox.Show(ex.Message,"Luna Dock");}},"\uE7EF");
   if(k<0&&group==null&&PinnedIcons<Profile.Limit&&File.Exists(p[1]))Add("Закрепить",()=>{pins.Add(p);Save();},"\uE718");
   if(Recents.Has(p)&&!windows.ContainsKey(NameFor(p)))Add("Убрать из недавних",()=>{Recents.Drop(p);Refresh();},"\uE77A");
   AddMoveItems(p);AddCloseItem(p,Add);
   if(known)popup.Items.Add(new Separator());
   if(group!=null){Add("Вернуть из папки в док",()=>OutOfGroup(p,group),"\uE8B7");}
   else if(k>=0){
    if(k>0)Add("Сдвинуть влево",()=>Move(p,-1),"\uE76B");
    if(k<pins.Count-1)Add("Сдвинуть вправо",()=>Move(p,1),"\uE76C");
    foreach(var g in pins.Where(IsGroup)){var to=g;Add("В папку «"+to[0]+"»",()=>IntoGroup(p,to),"\uE8B7");}
    Add("Создать папку",()=>NewGroup(p),"\uE8F4");AddGapItems(k+1," справа");
    AddIconItems(p);Add("Убрать из дока",()=>{pins.Remove(p);Save();},"\uE77A");}
   popup.Items.Add(new Separator());
  }
  Add("Настройки Luna Dock…",Settings,"\uE713");
  if(Replacing||Reserving)Add("Вернуть панель Windows",RestoreNormal,"\uE7C4");
  Add("Закрыть Luna Dock",()=>{foreach(var b in bars)b.retired=true;Application.Current.Shutdown();},"\uE7E8");popup.IsOpen=true;
 }
}

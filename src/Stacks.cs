using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using System.Runtime.InteropServices;
using Screen=System.Windows.Forms.Screen;

// Stacks on the desktop, as in macOS: one pile for every kind of file instead of scattered icons.
// The files are only shown in another way. None of them is moved, renamed or copied.
partial class Luna{
 static class Desk{
  public sealed class Thing{public string Path,Name,Kind;public bool Folder;public DateTime Time;public string Key{get{return Path+"|"+Time.Ticks;}}}
  public sealed class Pile{public string Kind;public List<Thing> Things;}
  const string Folders="Папки",Rest="Остальное",Pictures0="Картинки",Films="Видео";
  static readonly string[][] kinds={
   new[]{"Программы",".lnk",".url",".exe",".msi",".rdp",".appref-ms",".bat",".cmd",".msix"},
   new[]{"Документы",".pdf",".doc",".docx",".odt",".rtf",".txt",".md",".epub",".fb2",".djvu",".xls",".xlsx",".ods",".csv",".ppt",".pptx",".odp",".pages",".numbers",".key",".one"},
   new[]{Pictures0,".png",".jpg",".jpeg",".gif",".webp",".bmp",".tif",".tiff",".heic",".heif",".avif",".svg",".psd",".ico",".raw",".dng",".cr2",".nef",".arw"},
   new[]{Films,".mp4",".mkv",".mov",".avi",".webm",".wmv",".m4v",".mpg",".mpeg",".ts"},
   new[]{"Музыка",".mp3",".flac",".wav",".m4a",".aac",".ogg",".opus",".wma",".aiff",".mid"},
   new[]{"Архивы",".zip",".rar",".7z",".tar",".gz",".bz2",".xz",".iso",".cab"}};
  public static string KindOf(string name,bool folder){
   if(folder)return Folders;string e=System.IO.Path.GetExtension(name).ToLowerInvariant();var k=e.Length==0?null:kinds.FirstOrDefault(x=>x.Skip(1).Contains(e));return k==null?Rest:k[0];}
  public static bool Framed(string kind){return kind==Pictures0||kind==Films;}
  public static List<Pile> Sort(IEnumerable<Thing> all){
   var order=new[]{Folders}.Concat(kinds.Select(k=>k[0])).Concat(new[]{Rest}).ToList();
   return all.GroupBy(t=>t.Kind).OrderBy(g=>order.IndexOf(g.Key)).Select(g=>new Pile{Kind=g.Key,Things=(g.Key==Folders||g.Key=="Программы"?g.OrderBy(t=>t.Name,StringComparer.CurrentCultureIgnoreCase):g.OrderByDescending(t=>t.Time).ThenBy(t=>t.Name)).ToList()}).ToList();}
#if TEST
  public static string[] Home;public static DeskWindow Seen{get{return window;}}
#endif
  static string[] Roots(){
#if TEST
   if(Home!=null)return Home;
#endif
   return new[]{Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory)}.Where(d=>d.Length>0&&Directory.Exists(d)).ToArray();}
  public static string Own{get{return Roots().FirstOrDefault()??"";}}
  static List<Thing> Read(){
   var l=new List<Thing>();
   foreach(string root in Roots())try{foreach(var f in new DirectoryInfo(root).EnumerateFileSystemInfos()){
    if((f.Attributes&(FileAttributes.Hidden|FileAttributes.System))!=0)continue;bool folder=(f.Attributes&FileAttributes.Directory)!=0;string e=f.Extension.ToLowerInvariant();
    l.Add(new Thing{Path=f.FullName,Name=!folder&&(e==".lnk"||e==".url"||e==".appref-ms")?System.IO.Path.GetFileNameWithoutExtension(f.Name):f.Name,Folder=folder,Kind=KindOf(f.Name,folder),Time=f.LastWriteTimeUtc});}
   }catch(Exception ex){Log.Write("desktop not read: "+ex.GetType().Name);}
   return l;}

  public static volatile List<Pile> Now=new List<Pile>();static DeskWindow window;static List<FileSystemWatcher> ears;static Dispatcher ui;static int asked,turn;static IntPtr home;static bool hide;
  public static bool On{get{return ears!=null;}}
  public static void Start(){
   if(ears!=null)return;ui=Dispatcher.CurrentDispatcher;ears=new List<FileSystemWatcher>();turn++;hide=true;
   foreach(string root in Roots())try{
    var w=new FileSystemWatcher(root){NotifyFilter=NotifyFilters.FileName|NotifyFilters.DirectoryName|NotifyFilters.LastWrite};FileSystemEventHandler on=delegate{Ask(350);};w.Created+=on;w.Deleted+=on;w.Changed+=on;w.Renamed+=delegate{Ask(350);};w.EnableRaisingEvents=true;ears.Add(w);
   }catch(Exception ex){Log.Write("desktop is not followed: "+ex.GetType().Name);}
   Ask(0);}
  public static void Stop(){
   if(ears==null)return;turn++;foreach(var e in ears)e.Dispose();ears=null;if(window!=null){window.Over=true;window.Close();window=null;}DeskIcons.GiveBack();pictures.Clear();wanted.Clear();misses.Clear();}
  public static void Ask(int wait){
   if(Interlocked.Exchange(ref asked,1)==1)return;int mine=turn;
   ThreadPool.QueueUserWorkItem(delegate{
    Thread.Sleep(wait);Interlocked.Exchange(ref asked,0);var next=Sort(Read());
    ui.BeginInvoke(new Action(delegate{if(mine!=turn||ears==null)return;Now=next;Show();}));});}
  static void Show(){
   var desk=DeskIcons.Desktop;if(desk==IntPtr.Zero)return;
   if(window==null||window.Gone||home!=desk){if(window!=null&&!window.Gone){window.Over=true;window.Close();}home=desk;window=new DeskWindow(desk);window.Show();}
   window.Draw();
   // The icons go only after the piles are there.
   if(hide){hide=false;ui.BeginInvoke(DispatcherPriority.ContextIdle,new Action(delegate{if(On)DeskIcons.Hide();}));}}
  public static bool Back(){return window!=null&&!window.Gone&&window.Spot.Back(window);}
  public static void Place(){if(window!=null&&!window.Gone)window.Draw();}
  // A new Explorer brings a new desktop, and the piles move to it.
  public static void Check(){if(ears==null||window==null)return;var desk=DeskIcons.Desktop;if(desk!=IntPtr.Zero&&(window.Gone||desk!=home))Show();}

  static readonly Dictionary<string,BitmapSource> pictures=new Dictionary<string,BitmapSource>();static readonly HashSet<string> wanted=new HashSet<string>();static readonly Dictionary<string,int> misses=new Dictionary<string,int>();
  public static BitmapSource Picture(Thing t){BitmapSource b;return pictures.TryGetValue(t.Key,out b)?b:null;}
  public static void Load(IEnumerable<Thing> things,Action done){
   var want=things.Where(t=>!pictures.ContainsKey(t.Key)&&wanted.Add(t.Key)).ToList();if(want.Count==0)return;
   if(pictures.Count>400){var keep=new HashSet<string>(Now.SelectMany(p=>p.Things).Select(t=>t.Key));foreach(string k in pictures.Keys.Where(k=>!keep.Contains(k)).ToList())pictures.Remove(k);}
   var w=new Thread(delegate(){foreach(var thing in want){var t=thing;BitmapSource b=null;try{b=Apps.Thumb(t.Path,96);}catch{}ui.BeginInvoke(new Action(()=>{
     // A file that is still being written has no picture yet.
     int failed;misses.TryGetValue(t.Key,out failed);if(b==null&&failed<3){misses[t.Key]=failed+1;var again=new DispatcherTimer{Interval=TimeSpan.FromSeconds(1)};again.Tick+=delegate{again.Stop();wanted.Remove(t.Key);if(On)Load(new[]{t},done);};again.Start();return;}
     misses.Remove(t.Key);wanted.Remove(t.Key);pictures[t.Key]=b;done();}));}Dispatcher.CurrentDispatcher.InvokeShutdown();}){IsBackground=true,Name="Luna stacks",Priority=ThreadPriority.BelowNormal};
   w.SetApartmentState(ApartmentState.STA);w.Start();}
 }

 // Lies on the wallpaper under every other window. Its empty parts let the mouse through to the desktop.
 sealed class DeskWindow:Window{
  // The corner above is left to the numbers that graphics drivers and games like to show there.
  const double CellW=112,CellH=124,Edge=10,Above=46;
  [StructLayout(LayoutKind.Sequential)]struct Position{public IntPtr h,after;public int x,y,w,l,flags;}
  readonly Canvas canvas=new Canvas();public bool Over,Gone;public readonly Spot Spot=new Spot();
  Popup open;string openKind;DispatcherTimer care;Action redraw;FrameworkElement openCell;DateTime clicked,drawn;readonly HashSet<string> leaving=new HashSet<string>();
  readonly List<KeyValuePair<Image,Desk.Thing>> shown=new List<KeyValuePair<Image,Desk.Thing>>();
#if TEST
  public List<Border> Cells=new List<Border>();public Popup Opened{get{return open;}}public int Files;public DateTime Drawn{set{drawn=value;}}
#endif
  public DeskWindow(IntPtr desk){
   Title="Luna Dock · Рабочий стол";WindowStyle=WindowStyle.None;ResizeMode=ResizeMode.NoResize;AllowsTransparency=true;Background=Brushes.Transparent;ShowInTaskbar=false;ShowActivated=false;WindowStartupLocation=WindowStartupLocation.Manual;Focusable=false;
   // Belonging to the desktop, it stays when all windows are put aside by "Show desktop".
   if(!testing)new WindowInteropHelper(this).Owner=desk;else Opacity=0;Content=canvas;Width=CellW;Height=CellH;Left=-5000;Top=0;
   SourceInitialized+=delegate{var s=(HwndSource)PresentationSource.FromVisual(this);SetLong(s.Handle,-20,GetLong(s.Handle,-20)|0x8000080);s.AddHook(Hook);};
   Closed+=delegate{Gone=true;ClosePile();if(care!=null)care.Stop();};}
  IntPtr Hook(IntPtr h,int msg,IntPtr wp,IntPtr lp,ref bool handled){
   if(msg==0x21){handled=true;return new IntPtr(3);}
   if(msg==0x46){var p=(Position)Marshal.PtrToStructure(lp,typeof(Position));if((p.flags&4)==0){p.after=new IntPtr(1);Marshal.StructureToPtr(p,lp,false);}}
   return IntPtr.Zero;}
  public void Draw(){
   if(Gone)return;var screen=Screen.PrimaryScreen;double scale=PresentationSource.FromVisual(this).CompositionTarget.TransformToDevice.M11;var area=DockArea(screen);
   double high=area.Height/scale-Above-Edge;int rows=Math.Max(1,(int)(high/CellH)),n=Desk.Now.Count,columns=Math.Max(1,(n+rows-1)/rows);bool left=opt.StackSide==1;
   double w=columns*CellW,h=Math.Min(n,rows)*CellH;if(h<=0)h=1;
   Width=w;Height=h;Top=area.Top/scale+Above;Left=left?area.Left/scale+Edge:area.Right/scale-Edge-w;Spot.Keep(this,scale);
   canvas.Children.Clear();shown.Clear();
#if TEST
   Cells.Clear();Files=Desk.Now.Sum(p=>p.Things.Count);
#endif
   for(int i=0;i<n;i++){
    var c=PileCell(Desk.Now[i]);int column=i/rows;At(canvas,c,left?column*CellW:w-(column+1)*CellW,i%rows*CellH);
#if TEST
    Cells.Add(c);
#endif
   }
   Fill();Desk.Load(Desk.Now.SelectMany(p=>p.Things.Take(3)),Fill);
   if(open!=null){if(Desk.Now.Any(p=>p.Kind==openKind&&p.Things.Count>1)){openCell=null;if(redraw!=null)redraw();}else ClosePile();}}
  // A picture that has come goes to the piles and to the one laid out.
  Action paintOpen;void Fill(){foreach(var s in shown){var b=Desk.Picture(s.Value);if(b!=null&&s.Key.Source!=b)s.Key.Source=b;}if(paintOpen!=null)paintOpen();}
  static void Outlined(TextBlock t){t.Effect=new System.Windows.Media.Effects.DropShadowEffect{BlurRadius=5,ShadowDepth=1,Opacity=.9,Direction=270,Color=Colors.Black};}
  FrameworkElement Sheet1(Desk.Thing t,double angle,out RotateTransform turn){
   var i=new Image{Stretch=Stretch.Uniform,MaxWidth=62,MaxHeight=52,StretchDirection=StretchDirection.DownOnly};RenderOptions.SetBitmapScalingMode(i,BitmapScalingMode.HighQuality);shown.Add(new KeyValuePair<Image,Desk.Thing>(i,t));
   FrameworkElement e=i;if(Desk.Framed(t.Kind)){var f=Box(4,Brushes.White);f.Padding=new Thickness(2.5);f.Child=i;e=f;}
   e.HorizontalAlignment=HorizontalAlignment.Center;e.VerticalAlignment=VerticalAlignment.Center;e.Effect=Shadow(7,2,.45);turn=new RotateTransform(angle);e.RenderTransform=turn;e.RenderTransformOrigin=new Point(.5,.7);return e;}
  Border PileCell(Desk.Pile pile){
   var p=pile;bool single=p.Things.Count==1;string name=single?p.Things[0].Name:p.Kind;
   // Almost clear, not quite: a fully clear place would not feel the mouse.
   var rest=Paint("#01000000");var cell=Box(13,rest);cell.Width=CellW-6;cell.Height=CellH-6;cell.Cursor=Cursors.Hand;AutomationProperties.SetName(cell,single?name:name+", "+p.Things.Count);if(single)cell.ToolTip=name;
   var stack=new StackPanel{Margin=new Thickness(4,7,4,0)};cell.Child=stack;var art=new Grid{Height=62,Width=84};stack.Children.Add(art);
   var angles=new[]{0.0,7,-7};var turns=new List<RotateTransform>();
   for(int i=Math.Min(3,p.Things.Count)-1;i>=0;i--){RotateTransform t;art.Children.Add(Sheet1(p.Things[i],single?0:angles[i],out t));turns.Insert(0,t);}
   var text=Label(name,12.5,"#FFFFFF",true);text.TextAlignment=TextAlignment.Center;text.TextTrimming=TextTrimming.CharacterEllipsis;text.Margin=new Thickness(0,5,0,0);if(single){text.TextWrapping=TextWrapping.Wrap;text.MaxHeight=35;text.FontWeight=FontWeights.Normal;}Outlined(text);stack.Children.Add(text);
   if(!single){var count=Label(p.Things.Count.ToString(),11.5,"#E4E8F4");count.TextAlignment=TextAlignment.Center;Outlined(count);stack.Children.Add(count);}
   Action<bool> spread=on=>{cell.Background=on?Paint("#2EFFFFFF"):rest;if(single)return;for(int i=0;i<turns.Count;i++){double to=angles[i]*(on?2.1:1);var t=turns[i];double from=t.Angle;t.Angle=to;if(Moves)t.BeginAnimation(RotateTransform.AngleProperty,To(from,to,190));}};
   cell.MouseEnter+=delegate{spread(true);};cell.MouseLeave+=delegate{spread(false);};
   var host=bars.FirstOrDefault();
   // The habit of a double click must not close again what the first one has opened.
   Action click=()=>{var now=DateTime.UtcNow;if((now-clicked).TotalMilliseconds<450)return;clicked=now;if(single){ClosePile();Luna.Run(p.Things[0].Path);}else Toggle(p.Kind,cell);};
   if(single&&host!=null)host.Pullable(cell,()=>new List<string>{p.Things[0].Path},click,false);
   else{cell.MouseLeftButtonDown+=(o,e)=>{e.Handled=true;};cell.MouseLeftButtonUp+=(o,e)=>{e.Handled=true;click();};}
   cell.MouseRightButtonUp+=(o,e)=>{e.Handled=true;if(host==null)return;if(single){ClosePile();host.FileMenu(p.Things[0].Path,p.Things[0].Name);}else host.PileMenu(p.Kind);};
   return cell;}

  public void ClosePile(){if(open==null)return;var p=open;open=null;redraw=null;paintOpen=null;openKind=null;openCell=null;if(care!=null)care.Stop();Conceal(p);}
  // The cross of a file. Another file may have just come under the pointer, so a click right after that is not for it.
  void Discard(string path){
   if((DateTime.UtcNow-drawn).TotalMilliseconds<400||!leaving.Add(path))return;if(redraw!=null)redraw();
   // Kept by the user or held by a program, the file is shown as before.
   ToBin(new[]{path},()=>{leaving.Remove(path);Desk.Ask(0);});}
  static string Farewell(string path){string e=System.IO.Path.GetExtension(path).ToLowerInvariant();return e==".lnk"||e==".url"||e==".appref-ms"?"Удалить ярлык в корзину. Сама программа останется":"Удалить в корзину";}
  // One pile laid out: everything in it with names, newest first.
  public void Toggle(string kind,FrameworkElement cell){
   bool same=openKind==kind;ClosePile();if(same)return;var host=bars.FirstOrDefault();if(host==null)return;
   string ink=opt.Theme==1?"#20263B":"#FFFFFF",secondary=opt.Theme==1?"#5A6480":"#B9BED2",soft=opt.Theme==1?"#14000000":"#22FFFFFF";const double wide=94;
   var at=cell.PointToScreen(new Point(0,0));double scale=PresentationSource.FromVisual(this).CompositionTarget.TransformToDevice.M11,x0=at.X/scale,y0=at.Y/scale,cellWide=cell.ActualWidth;var area=DockArea(Screen.PrimaryScreen);bool left=opt.StackSide==1;
   var box=Status.Sheet(19);box.Padding=new Thickness(14,10,14,14);box.Resources.Add(typeof(ScrollBar),ThinBar(opt.Theme==1?"#80475170":"#70FFFFFF"));var stack=new DockPanel();box.Child=stack;
   var head=new DockPanel{Height=32,Margin=new Thickness(4,0,0,4)};DockPanel.SetDock(head,Dock.Top);stack.Children.Add(head);head.Children.Add(Label(kind,16,ink,true));var count=Label("",13,secondary);count.Margin=new Thickness(9,2,0,0);head.Children.Add(count);
   var grid=new WrapPanel();stack.Children.Add(new ScrollViewer{Content=grid,Focusable=false,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,MaxHeight=Math.Max(200,Math.Min(520,area.Height/scale-120))});
   var popup=new Popup{AllowsTransparency=true,StaysOpen=true,Child=box,Placement=PlacementMode.AbsolutePoint};open=popup;openKind=kind;openCell=cell;
   var pictures=new List<KeyValuePair<Image,Desk.Thing>>();Action paint=()=>{foreach(var s in pictures){var b=Desk.Picture(s.Value);if(b!=null&&s.Key.Source!=b)s.Key.Source=b;}};paintOpen=paint;
   redraw=()=>{
    var pile=Desk.Now.FirstOrDefault(p=>p.Kind==kind);if(pile==null)return;grid.Children.Clear();pictures.Clear();drawn=DateTime.UtcNow;int n=pile.Things.Count,columns=Math.Max(3,Math.Min(6,(int)Math.Ceiling(Math.Sqrt(n*1.4))));grid.Width=columns*wide+12;count.Text=n.ToString();
    foreach(var thing in pile.Things){var t=thing;Image i;var c=host.FileCell(t.Path,t.Name,wide,ink,soft,out i,()=>Discard(t.Path),()=>{ClosePile();Luna.Run(t.Path);},()=>{host.FileMenu(t.Path,t.Name);},false,t.Folder?"Удалить папку в корзину":Farewell(t.Path));if(leaving.Contains(t.Path)){c.Opacity=.3;c.IsHitTestVisible=false;}grid.Children.Add(c);pictures.Add(new KeyValuePair<Image,Desk.Thing>(i,t));}
    paint();Desk.Load(pile.Things,Fill);
    box.Measure(new Size(1200,1200));double w=box.DesiredSize.Width,h=box.DesiredSize.Height;
    popup.HorizontalOffset=left?x0+cellWide+8:x0-w-8;popup.VerticalOffset=Math.Max(area.Top/scale+8,Math.Min(y0,area.Bottom/scale-h-8));};
   redraw();
   if(care==null){care=new DispatcherTimer(DispatcherPriority.Normal){Interval=TimeSpan.FromMilliseconds(30)};care.Tick+=delegate{
    bool press=Pressed();if(open==null||!press||bars.Any(b=>b.menu))return;var p=System.Windows.Forms.Cursor.Position;
    if(!Status.Inside((FrameworkElement)open.Child,p)&&!Status.Inside(canvas,p))ClosePile();};}
   if(testing)box.Opacity=0;Reveal(popup);Pressed();care.Start();}
 }

 // After the options were replaced as a whole.
 static void Follow(){FollowAgents();FollowArrivals();FollowDesk();Aim.Restyle();}
 static void FollowDesk(){if(opt.Stacks)Desk.Start();else Desk.Stop();}
 static void SwitchDesk(bool on){opt.Stacks=on;Keep();FollowDesk();if(studio!=null)studio.Rebuild();}
 void PileMenu(string kind){
  NewMenu();AddHeading(kind);Add("Открыть папку рабочего стола",()=>Run("explorer.exe","\""+Desk.Own+"\""),"\uE838");
  Add(opt.StackSide==1?"Стопки справа":"Стопки слева",()=>{opt.StackSide=1-opt.StackSide;Keep();Desk.Place();},"\uE8AB");
  popup.Items.Add(new Separator());Add("Вернуть обычные значки",()=>SwitchDesk(false),"\uE7A7");popup.IsOpen=true;}
 // The same few commands for a file wherever the dock shows one.
 void FileMenu(string file,string name){
  NewMenu();AddHeading(name);Add("Открыть",()=>Run(file),"\uE8A7");Add("Показать в папке",()=>Run("explorer.exe","/select,\""+file+"\""),"\uE838");
  if(opt.Shelf&&!Shelf.Now.Contains(file,StringComparer.OrdinalIgnoreCase))Add("Положить на полку",()=>Shelf.Add(new[]{file}),"\uE8F1");
  popup.Items.Add(new Separator());Add("Удалить в корзину",()=>ToBin(new[]{file}),"\uE74D");popup.IsOpen=true;}
}

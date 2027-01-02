using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Automation;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using System.Runtime.InteropServices;

// The folder with all applications. Names and pictures come from Windows, from the same list the Start menu uses.
partial class Luna{
 static bool IsApps(string[] p){return p[3]=="-apps";}
 static string[] AppsTile(){return new[]{"Приложения","shell:AppsFolder","","-apps"};}

 static class Apps{
  public sealed class App{
   // Id is the name of the application in the Start menu, File its program (empty for Store applications).
   public string Name,Id,File,Home,Process="-";public bool Tool,Dark;public volatile BitmapSource Image,Face;public volatile bool Asked;
   public string Path{get{return @"shell:AppsFolder\"+Id;}}
   public bool Store{get{return Home!=null;}}}
  [ComImport,Guid("7E9FB0D3-919F-4307-AB2E-9B1860310C93"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
  interface IItem2{
   IntPtr BindToHandler(IntPtr context,ref Guid handler,ref Guid iid);IShellItem GetParent();[PreserveSig]int GetDisplayName(uint kind,out IntPtr name);uint GetAttributes(uint mask);int Compare(IShellItem other,uint hint);
   IntPtr GetPropertyStore(int flags,ref Guid iid);IntPtr GetPropertyStoreWithCreateObject(int flags,IntPtr create,ref Guid iid);IntPtr GetPropertyStoreForKeys(IntPtr keys,uint count,int flags,ref Guid iid);
   IntPtr GetPropertyDescriptionList(ref PropertyKey key,ref Guid iid);void Update(IntPtr context);void GetProperty(ref PropertyKey key,IntPtr value);Guid GetCLSID(ref PropertyKey key);long GetFileTime(ref PropertyKey key);int GetInt32(ref PropertyKey key);
   [PreserveSig]int GetString(ref PropertyKey key,out IntPtr text);}
  [ComImport,Guid("70629033-E363-4A28-A567-0DB78006E6D7"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
  interface IItems{[PreserveSig]int Next(uint count,out IShellItem item,out uint got);}
  [ComImport,Guid("BCC18B79-BA16-442F-80C4-8A59C30C463B"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
  interface IPictures{[PreserveSig]int GetImage(SizeI size,int flags,out IntPtr bitmap);}
  [StructLayout(LayoutKind.Sequential)]struct Header{public int size,width,height;public short planes,bits;public int compression,bytes,x,y,used,important;}
  [StructLayout(LayoutKind.Sequential)]struct Bitmap{public int type,width,height,stride;public short planes,bits;public IntPtr data;}
  [DllImport("gdi32.dll")]static extern int GetDIBits(IntPtr dc,IntPtr bitmap,uint first,uint lines,byte[] data,ref Header info,uint usage);
  [DllImport("gdi32.dll",EntryPoint="GetObjectW")]static extern int GetObject(IntPtr h,int size,out Bitmap info);
  [DllImport("gdi32.dll")]static extern bool DeleteObject(IntPtr h);
  [DllImport("gdi32.dll")]static extern IntPtr CreateCompatibleDC(IntPtr dc);
  [DllImport("gdi32.dll")]static extern bool DeleteDC(IntPtr dc);

  // Replaced as a whole and never changed afterwards, so the interface reads it without waiting.
  public static volatile List<App> Now=new List<App>();public static volatile bool Ready,Dark;public static event Action Changed;
  static int busy;static Dispatcher ui;
  static void Tell(){ui.BeginInvoke(new Action(delegate{var c=Changed;if(c!=null)c();}));}
  // Reads the list again and then the pictures that are still missing. Takes no time of the interface.
  public static void Ask(){
   if(ui==null)ui=Dispatcher.CurrentDispatcher;if(Interlocked.Exchange(ref busy,1)==1)return;
   var t=new Thread(delegate(){
    try{
     var next=Read();var old=Now.ToDictionary(a=>a.Id,StringComparer.OrdinalIgnoreCase);
     bool same=next.Count==old.Count;
     for(int i=0;i<next.Count;i++){App was;if(old.TryGetValue(next[i].Id,out was)&&was.Name==next[i].Name&&was.File==next[i].File)next[i]=was;else same=false;}
     if(!same||!Ready){Now=next;Ready=true;Tell();}
     int fresh=0;bool dark=Dark=Faces.Dark;
     foreach(var a in next){
      if(!a.Asked)Fill(a);else if(a.Dark==dark||a.Image==null)continue;
      a.Dark=dark;if(a.Image!=null)a.Face=Faces.Draw(a.Image,112,dark);if(++fresh%16==0)Tell();}
     if(fresh%16!=0)Tell();
    }catch(Exception ex){Log.Write("applications not read: "+ex.GetType().Name);}
    finally{Interlocked.Exchange(ref busy,0);Dispatcher.CurrentDispatcher.InvokeShutdown();}
   }){IsBackground=true,Name="Luna applications",Priority=ThreadPriority.BelowNormal};
   t.SetApartmentState(ApartmentState.STA);t.Start();}

  static string Text(IItem2 item,string set,int id){
   var key=new PropertyKey{set=new Guid(set),id=id};IntPtr p;if(item.GetString(ref key,out p)!=0||p==IntPtr.Zero)return null;
   try{return Marshal.PtrToStringUni(p);}finally{Marshal.FreeCoTaskMem(p);}}
  static List<App> Read(){
   var iid=typeof(IShellItem).GUID;IShellItem folder;Marshal.ThrowExceptionForHR(SHCreateItemFromParsingName("shell:AppsFolder",IntPtr.Zero,ref iid,out folder));
   var handler=new Guid("94F60519-2850-4924-AA5A-D15E84868039");var want=typeof(IItems).GUID;var p=folder.BindToHandler(IntPtr.Zero,ref handler,ref want);
   var list=new List<App>();IItems all;try{all=(IItems)Marshal.GetObjectForIUnknown(p);}finally{Marshal.Release(p);}
   IShellItem item;uint got;
   while(all.Next(1,out item,out got)==0&&got==1){
    try{var more=(IItem2)item;
     list.Add(new App{Name=ItemName(item,0),Id=ItemName(item,0x80018001),File=Text(more,"B9B4B3FC-2B51-4A42-B5D8-324146AFCF25",2)??"",Home=Text(more,"9F4C2855-9F79-4B39-A8D0-E1D42DE1D5F3",15)});
    }catch(Exception ex){Log.Write("application skipped: "+ex.GetType().Name);}
    finally{Marshal.ReleaseComObject(item);}}
   Marshal.ReleaseComObject(all);Marshal.ReleaseComObject(folder);
   list=Choose(list);var moved=Moved();foreach(var a in list){bool to;if(moved.TryGetValue(a.Id,out to))a.Tool=to;}return Sort(list);}

  // What the user has put into the inner folder or taken out of it: one name in a line, + in, - out.
  static string MovedFile{get{return Paths.Data+"apps-moved.txt";}}
  static Dictionary<string,bool> Moved(){
   var d=new Dictionary<string,bool>(StringComparer.OrdinalIgnoreCase);
   try{if(System.IO.File.Exists(MovedFile))foreach(string l in System.IO.File.ReadAllLines(MovedFile))if(l.Length>1)d[l.Substring(1)]=l[0]=='+';}catch(Exception ex){Log.Write("moved applications not read: "+ex.GetType().Name);}return d;}
  public static void Move(App a,bool inside){
   var d=Moved();d[a.Id]=inside;try{System.IO.File.WriteAllLines(MovedFile,d.Select(p=>(p.Value?"+":"-")+p.Key));}catch(Exception ex){Log.Write("moved applications not saved: "+ex.GetType().Name);}
   a.Tool=inside;Now=Sort(Now);var c=Changed;if(c!=null)c();}
  static List<App> Sort(IEnumerable<App> list){return list.OrderBy(a=>a.Tool).ThenBy(a=>a.Name,StringComparer.CurrentCultureIgnoreCase).ToList();}

  // Comes with Windows and is hardly ever opened from a list. Calculator, Notepad, Paint, Terminal, Store and Settings stay outside.
  static readonly string[] Extra={"DevHome","MicrosoftSolitaire","GetHelp","Getstarted","WindowsHDRCalibration","XboxGamingOverlay","XboxIdentityProvider","XboxSpeechToText","SoundRecorder","SecHealthUI","WindowsAlarms","YourPhone","Bing","MicrosoftOfficeHub","Copilot","PowerShell","StickyNotes","FeedbackHub","WindowsMaps",
   "Microsoft.People","MixedReality","549981C3F5F10","3DViewer","Zune","windowscommunicationsapps","PowerAutomate","QuickAssist","MicrosoftFamily","Clipchamp","CrossDevice","WindowsBackup","MicrosoftWindows.","Microsoft.Windows.","ParentalControls","Wallet","Print3D","OneConnect"};
  static bool FromWindows(App a){
   if(a.Store){int at=a.Id.IndexOf('_');string name=at<0?a.Id:a.Id.Substring(0,at);
    return (a.Id.IndexOf("_8wekyb3d8bbwe",StringComparison.OrdinalIgnoreCase)>0||a.Id.IndexOf("_cw5n1h2txyewy",StringComparison.OrdinalIgnoreCase)>0||Starts(name,"Clipchamp","MicrosoftCorporationII"))&&Extra.Any(e=>name.IndexOf(e,StringComparison.OrdinalIgnoreCase)>=0)&&!Starts(name,"Microsoft.Windows.Photos","windows.immersive");}
   return new[]{@"\Windows Media Player\",@"\Windows NT\",@"\WSL\",@"\Internet Explorer\",@"\Windows Defender\",@"\Microsoft Visual Studio\Installer\"}.Any(p=>a.File.IndexOf(p,StringComparison.OrdinalIgnoreCase)>=0);}

  static bool Starts(string text,params string[] with){return with.Any(w=>text.StartsWith(w,StringComparison.OrdinalIgnoreCase));}
  // Leaves the applications: no manuals, sites and uninstallers. What came with Windows and additional shortcuts belong to the inner folder.
  public static List<App> Choose(IEnumerable<App> found){
   string windows=Environment.GetFolderPath(Environment.SpecialFolder.Windows)+"\\";
   var list=new List<App>();
   foreach(var a in found){
    if(String.IsNullOrWhiteSpace(a.Name)||String.IsNullOrEmpty(a.Id))continue;a.File=a.File??"";
    if(!a.Store){
     if(a.File.Contains("://")||a.Id.Contains("://")||a.Id.StartsWith("::{645FF040",StringComparison.OrdinalIgnoreCase))continue;
     string kind="",file="";if(!a.File.StartsWith("::"))try{kind=Path.GetExtension(a.File).ToLowerInvariant();file=Path.GetFileNameWithoutExtension(a.File);}catch{}
     if(kind!=".exe"&&kind!=".msc"&&kind!=".bat"&&kind!=".cmd"&&!a.File.StartsWith("::"))continue;
     if(Starts(file,"unins","msiexec")||Starts(a.Name,"Uninstall","Удалить","Удаление","Деинстал")||a.Name.EndsWith(" Uninstall",StringComparison.OrdinalIgnoreCase))continue;
     // The dock does not start itself.
     if(file.Equals("LunaDock",StringComparison.OrdinalIgnoreCase))continue;
     if(kind==".exe")a.Process=file;
     a.Tool=a.File.StartsWith("::")?!a.Id.Equals("Microsoft.Windows.Explorer",StringComparison.OrdinalIgnoreCase):a.File.StartsWith(windows,StringComparison.OrdinalIgnoreCase);
    }
    a.Tool|=FromWindows(a);
    if(!list.Any(b=>b.Name==a.Name&&b.File.Equals(a.File,StringComparison.OrdinalIgnoreCase)&&(a.File.Length>0||b.Id==a.Id)))list.Add(a);
   }
   // "Program (reset settings)" next to "Program" is not one more application.
   foreach(var a in list)if(!a.Tool&&a.Id.StartsWith("Microsoft.AutoGenerated.",StringComparison.OrdinalIgnoreCase)&&
    (Starts(a.Name,"Setup -")||list.Any(b=>b!=a&&b.File.Equals(a.File,StringComparison.OrdinalIgnoreCase)&&a.Name.Length>b.Name.Length&&a.Name.StartsWith(b.Name,StringComparison.OrdinalIgnoreCase))))a.Tool=true;
   return Sort(list);}

  static void Fill(App a){
   a.Asked=true;
   try{var image=Picture(a.Path,96);a.Image=image;}catch(Exception ex){Log.Write("picture not read: "+ex.GetType().Name);}
   if(a.Store)try{
    // The process name from the description of the package: the dock recognises windows by it.
    var x=System.Xml.Linq.XDocument.Load(a.Home+@"\AppxManifest.xml");string id=a.Id.Substring(a.Id.IndexOf('!')+1);
    var e=x.Descendants().FirstOrDefault(n=>n.Name.LocalName=="Application"&&(string)n.Attribute("Id")==id);var exe=e==null?null:(string)e.Attribute("Executable");
    if(!String.IsNullOrEmpty(exe))a.Process=Path.GetFileNameWithoutExtension(exe);
   }catch{}}
  // Windows puts a small icon into a thin frame when a large one is wanted. Then the small one is taken as it is.
  public static BitmapSource Picture(string path,int size){
   bool framed=false;BitmapSource first=null;
   foreach(int n in new[]{size,48,32}){var got=Picture(path,n,out framed);if(!framed)return got??first;first=first??got;}return first;}
  static bool Framed(byte[] data,int w,int h){
   if(w<33||h<33)return false;Func<int,int,int> alpha=(x,y)=>data[(y*w+x)*4+3];
   for(int k=0;k<w;k++)if(alpha(k,0)==0||alpha(k,h-1)==0)return false;for(int k=0;k<h;k++)if(alpha(0,k)==0||alpha(w-1,k)==0)return false;
   for(int k=3;k<w-3;k++)if(alpha(k,3)!=0||alpha(k,h-4)!=0)return false;for(int k=3;k<h-3;k++)if(alpha(3,k)!=0||alpha(w-4,k)!=0)return false;return true;}
  // The picture of a file: what is in it, or the icon of its kind.
  // A file that is only in the cloud shows its icon: a look inside would fetch all of it.
  public static BitmapSource Thumb(string path,int size){bool framed,away=false;try{away=((int)System.IO.File.GetAttributes(path)&0x441000)!=0;}catch{}return Picture(path,size,out framed,away?4:0);}
  static BitmapSource Picture(string path,int size,out bool framed,int kind=5){
   framed=false;
   var iid=typeof(IShellItem).GUID;IShellItem item;if(SHCreateItemFromParsingName(path,IntPtr.Zero,ref iid,out item)!=0)return null;
   IntPtr h=IntPtr.Zero,dc=IntPtr.Zero;
   try{
    // Only the icon, larger or smaller as it is.
    if(((IPictures)item).GetImage(new SizeI{w=size,h=size},kind,out h)!=0||h==IntPtr.Zero)return null;
    Bitmap b;if(GetObject(h,Marshal.SizeOf(typeof(Bitmap)),out b)==0||b.width<1||b.height==0)return null;
    int w=b.width,l=Math.Abs(b.height);var data=new byte[w*l*4];var info=new Header{size=40,width=w,height=-l,planes=1,bits=32};
    dc=CreateCompatibleDC(IntPtr.Zero);if(GetDIBits(dc,h,0,(uint)l,data,ref info,0)==0)return null;
    bool clear=true;for(int i=3;i<data.Length&&clear;i+=4)clear=data[i]==0;if(clear)for(int i=3;i<data.Length;i+=4)data[i]=255;
    framed=Framed(data,w,l);
    return Trim(BitmapSource.Create(w,l,96,96,PixelFormats.Pbgra32,null,data,w*4),data);
   }finally{if(dc!=IntPtr.Zero)DeleteDC(dc);if(h!=IntPtr.Zero)DeleteObject(h);Marshal.ReleaseComObject(item);}}
  // Icons have margins of all sizes. Without them they look equally large.
  static BitmapSource Trim(BitmapSource src,byte[] data){
   int w=src.PixelWidth,h=src.PixelHeight,l=w,t=h,r=-1,b=-1;
   for(int y=0;y<h;y++)for(int x=0;x<w;x++)if(data[(y*w+x)*4+3]>=24){l=Math.Min(l,x);r=Math.Max(r,x);t=Math.Min(t,y);b=Math.Max(b,y);}
   if(r<=l||b<=t)return null;
   // A copy, so that the full picture does not stay in memory.
   var cut=new CachedBitmap(new CroppedBitmap(src,new Int32Rect(l,t,r-l+1,b-t+1)),BitmapCreateOptions.None,BitmapCacheOption.OnLoad);cut.Freeze();return cut;}

  // The same application as an icon of the dock. A shortcut with arguments of its own is kept as Windows knows it.
  public static string[] Pin(App a){
   if(a.File.EndsWith(".exe",StringComparison.OrdinalIgnoreCase)&&Plain(a)&&System.IO.File.Exists(a.File))return new[]{a.Name,a.File,a.File,a.Process};
   string key="apps:"+a.Id;if(a.Image!=null)Profile.KeepIcon(key,a.Image);return new[]{a.Name,a.Path,key,a.Process};}
  static bool Plain(App a){return a.Id.StartsWith("{")||a.Id.Equals(a.File,StringComparison.OrdinalIgnoreCase);}
  public static bool Pinned(App a){
   return pins.Concat(Profile.Groups.Values.SelectMany(g=>g)).Any(p=>p[1].Equals(a.Path,StringComparison.OrdinalIgnoreCase)||a.File.Length>0&&p[1].Equals(a.File,StringComparison.OrdinalIgnoreCase))||Plain(a)&&a.Process!="-"&&Luna.Pinned(a.Process)||a.Store&&a.Process!="-"&&Luna.Pinned(a.Process);}
 }

 // Before the folder at the end, as in macOS: applications, downloads, bin.
 static void AddApps(){
  if(pins.Any(IsApps)||PinnedIcons>=Profile.Limit)return;
  int at=pins.Count;if(at>1&&IsFolder(pins[at-1]))at--;pins.Insert(at,AppsTile());}
 // Offered once. Whoever removes the folder does not get it again.
 static void OfferApps(){
  string mark=Paths.Data+"apps-offered";if(File.Exists(mark))return;
  try{AddApps();Profile.SavePins(pins);File.WriteAllText(mark,"");}catch(Exception ex){Log.Write("applications not added: "+ex.GetType().Name);}}
 static void DropApps(){pins.RemoveAll(IsApps);Save();}

 static void DrawApps(Canvas art){
  bool light=opt.Theme==1||opt.Tiles==2,lilac=opt.Theme==2;var ink=Paint(light?"#FFFFFF":lilac?"#6945AC":"#1785E9");
  for(int i=0;i<4;i++){var dot=Box(3,ink);dot.Width=dot.Height=11;At(art,dot,37.5+i%2*14,46+i/2*14);}}

 // ---- the panel
 ScrollViewer appView;Action appsWatch;double appGoal;int appScroll;
#if TEST
 public List<Border> appCells=new List<Border>();public Action<bool> appGo;
#endif
 Border AppsSheet(){
  string ink=opt.Theme==1?"#20263B":"#FFFFFF",secondary=opt.Theme==1?"#5A6480":"#B9BED2";
  var box=Status.Sheet(19);box.Padding=new Thickness(14,12,8,12);box.Resources.Add(typeof(ScrollBar),ThinBar(opt.Theme==1?"#80475170":"#70FFFFFF"));
  const double cell=94;int columns=Math.Max(3,Math.Min(6,(int)((screen.WorkingArea.Width/scale-80)/cell)));
  var stack=new DockPanel{Width=columns*cell+12};box.Child=stack;
  bool inside=false;double left=0;Action draw=null;
  var head=new DockPanel{Height=30,Margin=new Thickness(0,0,0,6),HorizontalAlignment=HorizontalAlignment.Left,Background=Brushes.Transparent};DockPanel.SetDock(head,Dock.Top);stack.Children.Add(head);
  var arrow=Symbol("\uE76B",13,ink);arrow.Margin=new Thickness(6,1,4,0);head.Children.Add(arrow);var title=Label("",16,ink,true);title.Margin=new Thickness(6,0,10,0);head.Children.Add(title);
  var rows=new StackPanel();var view=appView=new ScrollViewer{Content=rows,Focusable=false,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,MaxHeight=Math.Max(200,Math.Min(500,screen.WorkingArea.Height/scale-170))};stack.Children.Add(view);
  appGoal=0;view.PreviewMouseWheel+=(o,e)=>{e.Handled=true;Glide(view,e.Delta);};
  // The inner folder takes the place of the list and gives it back at the same line.
  Action<bool> go=to=>{if(to==inside)return;appScroll++;if(to)left=view.VerticalOffset;inside=to;draw();view.UpdateLayout();view.ScrollToVerticalOffset(to?0:left);Enter(rows,to?46:-46,210);};
  head.MouseLeftButtonUp+=(o,e)=>{e.Handled=true;go(false);};
#if TEST
  appGo=go;
#endif
  var pictures=new Dictionary<Image,Apps.App>();List<Apps.App> shown=null;bool drawn=false;
  Action<IEnumerable<Apps.App>> grid=list=>{
   var g=new WrapPanel{Width=columns*cell,HorizontalAlignment=HorizontalAlignment.Left};rows.Children.Add(g);
   foreach(var a in list){Image i;var c=AppCell(a,cell,ink,out i);pictures[i]=a;g.Children.Add(c);}
   var tools=Apps.Now.Where(a=>a.Tool).ToList();if(!inside&&tools.Count>0)g.Children.Add(ToolsCell(tools,cell,ink,pictures,()=>go(true)));};
  draw=delegate{
   var now=Apps.Now;
   if(shown!=now||drawn!=inside||rows.Children.Count==0){
    if(inside&&!now.Any(a=>a.Tool))inside=false;shown=now;drawn=inside;title.Text=inside?ToolsName:"Приложения";arrow.Visibility=inside?Visibility.Visible:Visibility.Collapsed;head.Cursor=inside?Cursors.Hand:null;rows.Children.Clear();pictures.Clear();
#if TEST
    appCells.Clear();
#endif
    if(now.Count==0){var wait=Label(Apps.Ready?"Приложений не нашлось":"Собираю список…",13,secondary);wait.HorizontalAlignment=HorizontalAlignment.Center;wait.Margin=new Thickness(0,40,0,50);rows.Children.Add(wait);return;}
    grid(now.Where(a=>a.Tool==inside));
   }
   foreach(var pair in pictures)if(pair.Key.Source!=pair.Value.Face)pair.Key.Source=pair.Value.Face;};
  draw();appsWatch=draw;Apps.Changed+=draw;Apps.Ask();return box;}
 const string ToolsName="Windows и прочее";
 // A folder with small pictures of what is inside.
 Border ToolsCell(List<Apps.App> tools,double width,string ink,Dictionary<Image,Apps.App> pictures,Action open){
  bool day=opt.Theme==1;var cell=Box(13,Brushes.Transparent);cell.Width=width;cell.Height=100;cell.Cursor=Cursors.Hand;AutomationProperties.SetName(cell,ToolsName);
  var stack=new StackPanel{Margin=new Thickness(5,8,5,0)};cell.Child=stack;
  var plate=Box(12,Paint(day?"#1C24304E":"#2EFFFFFF"));plate.Width=plate.Height=52;plate.Padding=new Thickness(5.5);var small=new UniformGrid{Columns=3,Rows=3};plate.Child=small;stack.Children.Add(plate);
  foreach(var a in tools.Take(9)){var i=new Image{Width=11.5,Height=11.5,Source=a.Face};RenderOptions.SetBitmapScalingMode(i,BitmapScalingMode.HighQuality);small.Children.Add(i);pictures[i]=a;}
  var text=Label(ToolsName,11.5,ink);text.TextAlignment=TextAlignment.Center;text.TextWrapping=TextWrapping.Wrap;text.MaxHeight=31;text.Margin=new Thickness(0,5,0,0);stack.Children.Add(text);
  var glow=Paint(day?"#14000000":"#22FFFFFF");cell.MouseEnter+=delegate{cell.Background=glow;};cell.MouseLeave+=delegate{cell.Background=Brushes.Transparent;};
  cell.MouseLeftButtonUp+=(o,e)=>{e.Handled=true;open();};return cell;}
 void LeaveApps(){if(appsWatch==null)return;Apps.Changed-=appsWatch;appsWatch=null;appView=null;
#if TEST
  appCells.Clear();
#endif
 }
 // One notch of the wheel is more than a row, and the list glides instead of jumping.
 void Glide(ScrollViewer view,int delta){
  double from=view.VerticalOffset;appGoal=Math.Max(0,Math.Min(view.ScrollableHeight,(moving>0&&appScroll>0?appGoal:from)-delta*1.15));double goal=appGoal;int mine=++appScroll;
  Run(190,p=>{if(mine==appScroll)view.ScrollToVerticalOffset(from+(goal-from)*Soft(p));});}
 Border AppCell(Apps.App app,double width,string ink,out Image picture){
  var a=app;var cell=Box(13,Brushes.Transparent);cell.Width=width;cell.Height=100;cell.Cursor=Cursors.Hand;AutomationProperties.SetName(cell,a.Name);
  var stack=new StackPanel{Margin=new Thickness(5,8,5,0)};cell.Child=stack;
  picture=new Image{Width=52,Height=52,Source=a.Face};RenderOptions.SetBitmapScalingMode(picture,BitmapScalingMode.HighQuality);stack.Children.Add(picture);
  var text=Label(a.Name,11.5,ink);text.TextAlignment=TextAlignment.Center;text.TextWrapping=TextWrapping.Wrap;text.TextTrimming=TextTrimming.CharacterEllipsis;text.MaxHeight=31;text.Margin=new Thickness(0,5,0,0);stack.Children.Add(text);
  if(a.Name.Length>24)cell.ToolTip=a.Name;
  var glow=Paint(opt.Theme==1?"#14000000":"#22FFFFFF");
  cell.MouseEnter+=delegate{cell.Background=glow;};cell.MouseLeave+=delegate{cell.Background=Brushes.Transparent;stack.Opacity=1;};
  cell.MouseLeftButtonDown+=delegate{stack.Opacity=.6;};
  cell.MouseLeftButtonUp+=(o,e)=>{e.Handled=true;stack.Opacity=1;OpenApp(a);};
  cell.MouseRightButtonUp+=(o,e)=>{e.Handled=true;AppMenu(a);};
#if TEST
  appCells.Add(cell);
#endif
  return cell;}
 void OpenApp(Apps.App a,string verb=null){
  var host=folderItem;CloseFolder();var p=new[]{a.Name,a.Path,"",a.Process};
  try{Expect(p,screen);if(verb==null&&host!=null&&a.Process!="-")Bounce(p,host);Execute(verb==null?a.Path:a.File,null,screen,null,verb);}
  catch(Exception ex){MessageBox.Show(ex.Message,"Luna Dock");}}
 void AppMenu(Apps.App a){
  NewMenu();AddHeading(a.Name);Add("Открыть",()=>OpenApp(a),"\uE8A7");
  bool file=a.File.EndsWith(".exe",StringComparison.OrdinalIgnoreCase)&&File.Exists(a.File);
  if(file)Add("Запуск от администратора",()=>OpenApp(a,"runas"),"\uE7EF");
  if(!Apps.Pinned(a)&&PinnedIcons<Profile.Limit)Add("Закрепить в доке",()=>{CloseFolder();PinApp(a);},"\uE718");
  // The panel stays open: there may be more to put in order.
  if(a.Tool)Add("Вернуть к приложениям",()=>Apps.Move(a,false),"\uE8B7");else Add("Убрать в «"+ToolsName+"»",()=>Apps.Move(a,true),"\uE8DE");
  if(file)Add("Показать файл",()=>{CloseFolder();Run("explorer.exe","/select,\""+a.File+"\"");},"\uE838");
  popup.IsOpen=true;}
 // Next to the folder it came from.
 static void PinApp(Apps.App a){
  int at=pins.FindIndex(IsApps);pins.Insert(at<0?pins.Count:at,Apps.Pin(a));Save();}
}

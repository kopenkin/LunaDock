using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using System.Runtime.InteropServices;

// A shelf for files on their way: put here from several folders, taken away together.
// It holds only the paths. The files stay where they are until they are dropped somewhere.
partial class Luna{
 static readonly string[] ShelfTile={"Полка","shelf:","","-shelf"};
 static bool IsShelf(string[] p){return p[3]=="-shelf";}
 static class Shelf{
  public const int Limit=200;static List<string> list;static string Store{get{return Paths.Data+"shelf.txt";}}
  public static List<string> Now{get{if(list==null){list=new List<string>();try{if(File.Exists(Store))list=File.ReadAllLines(Store).Where(l=>l.Length>0).Take(Limit).ToList();}catch{}}return list;}}
  // Files are held over the dock right now; files of the shelf itself are on their way.
  public static bool Near,Leaving;static DateTime seen;static DispatcherTimer watch;
  public static bool Shown{get{return opt.Shelf&&(Near||Now.Count>0);}}
  public static event Action Changed;
  public static readonly Dictionary<string,BitmapSource> Pictures=new Dictionary<string,BitmapSource>(StringComparer.OrdinalIgnoreCase);
  static readonly List<WeakReference> faces=new List<WeakReference>();
  public static bool There(string f){return File.Exists(f)||Directory.Exists(f);}
  public static void Add(IEnumerable<string> files){
   int before=Now.Count;foreach(string f in files)if(Now.Count<Limit&&There(f)&&!Now.Contains(f,StringComparer.OrdinalIgnoreCase))Now.Add(f);if(Now.Count!=before)Tell();else Arrange();}
  public static void Remove(IEnumerable<string> files){var gone=new HashSet<string>(files,StringComparer.OrdinalIgnoreCase);if(Now.RemoveAll(gone.Contains)>0)Tell();}
  static void Tell(){
   try{if(Now.Count==0)File.Delete(Store);else File.WriteAllLines(Store,Now,new UTF8Encoding(false));}catch(Exception ex){Log.Write("shelf not saved: "+ex.GetType().Name);}
   foreach(string old in Pictures.Keys.Where(k=>!Now.Contains(k,StringComparer.OrdinalIgnoreCase)).ToList())Pictures.Remove(old);
   Arrange();foreach(var w in faces.ToList()){var c=w.Target as Canvas;if(c==null)faces.Remove(w);else Fill(c);}var e=Changed;if(e!=null)e();}
  public static void Arrange(){if(bars.Any(b=>b.Busy)){dirty=true;return;}foreach(var b in bars)b.SetItems(AllItems());}
  // The icon comes while files are held over the dock and leaves a moment after them if nothing was put on it.
  public static void Hover(){
   seen=DateTime.UtcNow;if(!opt.Shelf||Leaving||Near)return;Near=true;if(Now.Count==0)Arrange();
   if(watch==null){watch=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(200)};watch.Tick+=delegate{if((DateTime.UtcNow-seen).TotalMilliseconds<800)return;watch.Stop();Near=false;if(Now.Count==0)Arrange();};}watch.Start();}
  // Files that were moved on or deleted leave the shelf. Files of an unplugged disk stay.
  public static void Clean(){
   var all=Now.ToList();if(all.Count==0)return;var ui=Dispatcher.CurrentDispatcher;
   ThreadPool.QueueUserWorkItem(delegate{var gone=all.Where(f=>{try{return !There(f)&&Directory.Exists(Path.GetPathRoot(f));}catch{return false;}}).ToList();if(gone.Count>0)ui.BeginInvoke(new Action(()=>Remove(gone)));});}
  public static void AskPictures(Action done){
   var want=Now.Where(f=>!Pictures.ContainsKey(f)).ToList();if(want.Count==0)return;var ui=Dispatcher.CurrentDispatcher;
   var t=new Thread(delegate(){foreach(string file in want){string f=file;BitmapSource b=null;try{b=Apps.Thumb(f,96);}catch{}ui.BeginInvoke(new Action(()=>{Pictures[f]=b;done();}));}Dispatcher.CurrentDispatcher.InvokeShutdown();}){IsBackground=true,Name="Luna shelf"};
   t.SetApartmentState(ApartmentState.STA);t.Start();}
  public static void Draw(Canvas art){var c=new Canvas{Width=100,Height=100};At(art,c,0,0);Fill(c);faces.Add(new WeakReference(c));}
  static void Fill(Canvas c){
   c.Children.Clear();int n=Now.Count;bool light=opt.Theme==1||opt.Tiles==2&&!Faces.Dark;
   if(n>1)At(c,Shape("M33,18 H63 Q67,18 67,22 V60 H29 V22 Q29,18 33,18 Z",Paint(light?"#A9B7D1":"#9FB0CC")),0,0);
   if(n>0)At(c,Shape("M39,25 H69 Q73,25 73,29 V66 H35 V29 Q35,25 39,25 Z",light?Fade("#E7EDF8","#C9D5EA"):Fade("#FFFFFF","#DCE6F6")),0,0);
   At(c,Shape("M17,52 H35 Q38,52 39,55 L41,59 Q42,61 45,61 H55 Q58,61 59,59 L61,55 Q62,52 65,52 H83 V74 Q83,82 75,82 H25 Q17,82 17,74 Z",Fade("#FFC857","#FF9A2E")),0,0);
   if(n==0){At(c,Shape("M46,18 H54 V34 H63 L50,48 L37,34 H46 Z",Paint(light?"#5A6C92":"#E6ECFA")),0,0);return;}
   var text=Label(n>99?"99+":n.ToString(),17,"#4A2600",true);text.Width=100;text.TextAlignment=TextAlignment.Center;At(c,text,0,60);}
 }
 static string[] Files(DragEventArgs e){try{return e.Data.GetDataPresent(DataFormats.FileDrop)?(string[])e.Data.GetData(DataFormats.FileDrop):null;}catch{return null;}}
 // On the free part of the dock programs are pinned as before, all other files go to the shelf.
 // Always a copy: told of a move, the program the files come from might delete them.
 void BindShelf(){
  DragEventHandler over=(o,e)=>{if(e.Data.GetDataPresent(DataFormats.FileDrop))Shelf.Hover();};PreviewDragEnter+=over;PreviewDragOver+=over;
  DragEventHandler free=(o,e)=>{var files=Files(e);e.Effects=files!=null&&!Shelf.Leaving&&(opt.Shelf||files.Any(CanPin))?DragDropEffects.Copy&e.AllowedEffects:DragDropEffects.None;e.Handled=true;};DragEnter+=free;DragOver+=free;
  Drop+=(o,e)=>{
   var files=Files(e);e.Handled=true;e.Effects=DragDropEffects.None;if(files==null||Shelf.Leaving)return;e.Effects=DragDropEffects.Copy&e.AllowedEffects;
   Dispatcher.BeginInvoke(new Action(delegate{Pin(files.Where(CanPin).ToArray());if(opt.Shelf)Shelf.Add(files.Where(f=>!CanPin(f)));}));};}

 // ---- taking files away
 [DllImport("shell32.dll",CharSet=CharSet.Unicode)]static extern IntPtr ILCreateFromPath(string path);
 [DllImport("shell32.dll")]static extern void ILFree(IntPtr list);
 [DllImport("shell32.dll")]static extern int SHCreateShellItemArrayFromIDLists(uint count,IntPtr[] lists,out IFileArray array);
 [DllImport("shell32.dll")]static extern int SHDoDragDrop(IntPtr window,[MarshalAs(UnmanagedType.Interface)]System.Runtime.InteropServices.ComTypes.IDataObject data,IntPtr source,int allowed,out int result);
 [ComImport,Guid("B63EA76D-1F85-456F-A19C-48159EFA858B"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface IFileArray{[return:MarshalAs(UnmanagedType.Interface)]object BindToHandler(IntPtr context,ref Guid handler,ref Guid iid);}
 // The same parcel Explorer makes, with its own picture under the pointer.
 static System.Runtime.InteropServices.ComTypes.IDataObject Parcel(List<string> files){
  var lists=files.Select(ILCreateFromPath).Where(p=>p!=IntPtr.Zero).ToArray();
  try{
   if(lists.Length==0)return null;IFileArray array;Marshal.ThrowExceptionForHR(SHCreateShellItemArrayFromIDLists((uint)lists.Length,lists,out array));
   var handler=new Guid("B8C0BD9F-ED24-455C-83E6-D5390C4FE8C4");var iid=typeof(System.Runtime.InteropServices.ComTypes.IDataObject).GUID;return (System.Runtime.InteropServices.ComTypes.IDataObject)array.BindToHandler(IntPtr.Zero,ref handler,ref iid);
  }finally{foreach(var p in lists)ILFree(p);}}
 static bool carrying;
 void Carry(List<string> wanted,bool shelf=true){
  if(Shelf.Leaving||carrying)return;var files=wanted.Where(Shelf.There).ToList();if(files.Count==0){Shelf.Clean();return;}
  int result=0;Shelf.Leaving=shelf;carrying=true;
  try{var parcel=Parcel(files);if(parcel==null)return;CloseFolder();ClosePeek();SHDoDragDrop(new System.Windows.Interop.WindowInteropHelper(this).Handle,parcel,IntPtr.Zero,7,out result);}
  catch(Exception ex){Log.Write("files not taken from the shelf: "+ex.GetType().Name);}finally{Shelf.Leaving=false;carrying=false;}
  if(!shelf)return;
  if(result!=0){Shelf.Remove(files);return;}
  // Explorer moves files by itself and reports nothing. What is no longer in its place has arrived.
  int looks=0;var later=new DispatcherTimer{Interval=TimeSpan.FromSeconds(1.5)};later.Tick+=delegate{Shelf.Clean();if(++looks>=4)later.Stop();else later.Interval=TimeSpan.FromSeconds(looks*4);};later.Start();}
 // A pull by more than a few points begins the journey, anything less is a click.
 void Pullable(FrameworkElement e,Func<List<string>> files,Action click,bool shelf=true){
  Point from=new Point();bool held=false;
  e.MouseLeftButtonDown+=(o,a)=>{held=true;from=a.GetPosition(e);a.Handled=true;};
  e.MouseMove+=(o,a)=>{if(!held)return;if(a.LeftButton!=MouseButtonState.Pressed){held=false;return;}if((a.GetPosition(e)-from).Length<6)return;held=false;Carry(files(),shelf);};
  e.MouseLeave+=(o,a)=>{if(held&&a.LeftButton==MouseButtonState.Pressed){held=false;Carry(files(),shelf);}};
  e.MouseLeftButtonUp+=(o,a)=>{a.Handled=true;if(held&&click!=null)click();held=false;};}

 // ---- the panel
 Action shelfWatch;
 void LeaveShelf(){if(shelfWatch!=null){Shelf.Changed-=shelfWatch;shelfWatch=null;}}
 Border ShelfSheet(){
  LeaveShelf();Shelf.Clean();string ink=opt.Theme==1?"#20263B":"#FFFFFF",secondary=opt.Theme==1?"#5A6480":"#B9BED2",soft=opt.Theme==1?"#14000000":"#22FFFFFF";const double cell=94;
  var box=Status.Sheet(19);box.Padding=new Thickness(14,10,14,14);box.Resources.Add(typeof(ScrollBar),ThinBar(opt.Theme==1?"#80475170":"#70FFFFFF"));var stack=new DockPanel();box.Child=stack;
  var head=new DockPanel{Height=32,Margin=new Thickness(4,0,0,4)};DockPanel.SetDock(head,Dock.Top);stack.Children.Add(head);
  var clear=Box(9,Brushes.Transparent);clear.Padding=new Thickness(9,4,9,5);clear.Cursor=Cursors.Hand;clear.Child=Label("Очистить",12.5,secondary);clear.ToolTip="Убрать всё с полки. Сами файлы останутся на месте";AutomationProperties.SetName(clear,"Очистить полку");DockPanel.SetDock(clear,Dock.Right);head.Children.Add(clear);
  clear.MouseEnter+=delegate{clear.Background=Paint(soft);};clear.MouseLeave+=delegate{clear.Background=Brushes.Transparent;};clear.MouseLeftButtonUp+=(o,e)=>{e.Handled=true;Shelf.Remove(Shelf.Now.ToList());};
  head.Children.Add(Label("Полка",16,ink,true));
  var all=Box(12,Paint(soft));all.Height=38;all.Margin=new Thickness(2,10,2,0);all.Cursor=Cursors.Hand;AutomationProperties.SetName(all,"Забрать всё");var words=Label("",13,ink,true);words.HorizontalAlignment=HorizontalAlignment.Center;all.Child=words;DockPanel.SetDock(all,Dock.Bottom);stack.Children.Add(all);
  Pullable(all,()=>Shelf.Now.ToList(),null);
  var grid=new WrapPanel();stack.Children.Add(new ScrollViewer{Content=grid,Focusable=false,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,MaxHeight=312});
  var pictures=new Dictionary<string,Image>(StringComparer.OrdinalIgnoreCase);Action paint=delegate{foreach(var p in pictures){BitmapSource b;if(Shelf.Pictures.TryGetValue(p.Key,out b)&&p.Value.Source!=b)p.Value.Source=b;}};
  Action draw=delegate{
   if(Shelf.Now.Count==0){if(folder!=null&&folderItem==ShelfTile)CloseFolder();return;}
   grid.Children.Clear();pictures.Clear();int n=Shelf.Now.Count;grid.Width=cell*Math.Max(3,Math.Min(5,n))+(n>15?12:0);words.Text=n==1?"Потяните, чтобы забрать файл":"Потяните, чтобы забрать всё: "+n;
   foreach(string file in Shelf.Now){Image i;grid.Children.Add(ShelfCell(file,cell,ink,soft,out i));pictures[file]=i;}
   paint();Shelf.AskPictures(paint);};
  draw();shelfWatch=draw;Shelf.Changed+=draw;return box;}
 Border ShelfCell(string path,double width,string ink,string soft,out Image picture){
  string file=path,name=Path.GetFileName(path.TrimEnd('\\'));if(name.Length==0)name=path;
  return FileCell(file,name,width,ink,soft,out picture,()=>Shelf.Remove(new[]{file}),()=>{CloseFolder();Run(file);},()=>{
   NewMenu();AddHeading(name);Add("Открыть",()=>{CloseFolder();Run(file);},"\uE8A7");Add("Показать в папке",()=>{CloseFolder();Run("explorer.exe","/select,\""+file+"\"");},"\uE838");Add("Убрать с полки",()=>Shelf.Remove(new[]{file}),"\uE77A");popup.IsOpen=true;},true);}
 // A file with its picture and name. It can be clicked, pulled out and, where it makes sense, taken off.
 Border FileCell(string path,string title,double width,string ink,string soft,out Image picture,Action remove,Action click,Action menuFor,bool shelf,string takes="Убрать с полки"){
  string file=path,name=title;
  var cell=Box(13,Brushes.Transparent);cell.Width=width;cell.Height=100;cell.Cursor=Cursors.Hand;cell.ToolTip=file;AutomationProperties.SetName(cell,name);
  var layers=new Grid();cell.Child=layers;var stack=new StackPanel{Margin=new Thickness(5,8,5,0)};layers.Children.Add(stack);
  picture=new Image{Width=50,Height=50,Stretch=Stretch.Uniform,StretchDirection=StretchDirection.DownOnly};RenderOptions.SetBitmapScalingMode(picture,BitmapScalingMode.HighQuality);stack.Children.Add(picture);
  var text=Label(name,11.5,ink);text.TextAlignment=TextAlignment.Center;text.TextWrapping=TextWrapping.Wrap;text.TextTrimming=TextTrimming.CharacterEllipsis;text.MaxHeight=31;text.Margin=new Thickness(0,6,0,0);stack.Children.Add(text);
  Border cross=null;if(remove!=null){
   cross=Box(10,Paint(opt.Theme==1?"#E3E8F3":"#4A4C5C"));cross.Width=cross.Height=20;cross.HorizontalAlignment=HorizontalAlignment.Right;cross.VerticalAlignment=VerticalAlignment.Top;cross.Margin=new Thickness(0,4,6,0);cross.Opacity=0;cross.ToolTip=takes;AutomationProperties.SetName(cross,takes);var x=Symbol("\uE711",9,ink);x.VerticalAlignment=VerticalAlignment.Center;cross.Child=x;layers.Children.Add(cross);
   // Only a press that also began on the cross counts. Where the file itself goes, the cross turns red.
   bool held=false;cross.MouseLeftButtonDown+=(o,e)=>{e.Handled=true;held=true;};cross.MouseLeftButtonUp+=(o,e)=>{e.Handled=true;if(held)remove();held=false;};
   var calm=cross.Background;cross.MouseEnter+=delegate{if(shelf)return;cross.Background=Paint("#E5484D");x.Foreground=Brushes.White;};cross.MouseLeave+=delegate{held=false;cross.Background=calm;x.Foreground=Paint(ink);};}
  cell.MouseEnter+=delegate{cell.Background=Paint(soft);if(cross!=null)cross.Opacity=1;};cell.MouseLeave+=delegate{cell.Background=Brushes.Transparent;if(cross!=null)cross.Opacity=0;};
  Pullable(cell,()=>new List<string>{file},click,shelf);
  cell.MouseRightButtonUp+=(o,e)=>{e.Handled=true;menuFor();};
  return cell;}
}

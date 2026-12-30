using System;
using System.Linq;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows.Threading;
using Screen=System.Windows.Forms.Screen;

// A program opens on the screen whose dock was clicked. Windows that are already open stay where they are.
partial class Luna{
 [DllImport("user32.dll")]static extern bool SetWindowPlacement(IntPtr h,ref Placement data);
 [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]struct ExecuteInfo{
  public int size;public uint mask;public IntPtr hwnd;public string verb,file,parameters,directory;public int show;public IntPtr app,idList;
  public string cls;public IntPtr key;public uint hotkey;public IntPtr monitor,process;}
 [DllImport("shell32.dll",CharSet=CharSet.Unicode,SetLastError=true)]static extern bool ShellExecuteEx(ref ExecuteInfo info);
 [DllImport("user32.dll")]static extern IntPtr MonitorFromPoint(System.Drawing.Point p,uint flags);

 sealed class Opening{public string name,screen;public DateTime until;public HashSet<IntPtr> known;}
 static readonly List<Opening> openings=new List<Opening>();
 static DispatcherTimer recheck;static readonly List<KeyValuePair<IntPtr,string>> placedWindows=new List<KeyValuePair<IntPtr,string>>();

 static void Expect(string[] p,Screen s){
  if(!opt.OpenHere||Screen.AllScreens.Length<2)return;
  string name=IsFolder(p)||IsBin(p)?"-explorer":NameFor(p);if(name=="-"||name=="")return;
  dirty=true;Sample();openings.RemoveAll(o=>String.Equals(o.name,name,StringComparison.OrdinalIgnoreCase));
  // Large programs show a splash window first, so later windows are followed for a while too.
  openings.Add(new Opening{name=name,screen=s.DeviceName,until=DateTime.UtcNow.AddSeconds(25),known=new HashSet<IntPtr>(tracked)});
 }
 // Passes the screen to Windows as well: many programs then open there right away.
 static void Execute(string file,string folder,Screen s,string arguments=null,string verb=null){
  var b=s.Bounds;
  var info=new ExecuteInfo{size=Marshal.SizeOf(typeof(ExecuteInfo)),mask=0x200400,verb=verb,file=file,parameters=arguments,directory=folder,show=1,
   monitor=MonitorFromPoint(new System.Drawing.Point(b.X+b.Width/2,b.Y+b.Height/2),2)};
  if(!ShellExecuteEx(ref info)){int code=Marshal.GetLastWin32Error();if(code!=1223)throw new System.ComponentModel.Win32Exception(code);}
 }
 // Runs right after every pass over the open windows.
 static void PlaceNew(){
  if(openings.Count==0)return;
  openings.RemoveAll(o=>o.until<DateTime.UtcNow);
  foreach(var o in openings){
   List<IntPtr> list;var to=Screen.AllScreens.FirstOrDefault(s=>s.DeviceName==o.screen);
   if(to==null||!windows.TryGetValue(o.name,out list))continue;
   foreach(var h in list)if(o.known.Add(h)){Arrange(h,to);placedWindows.Add(new KeyValuePair<IntPtr,string>(h,o.screen));}
  }
  if(placedWindows.Count==0)return;
  // Some programs restore their old position a moment after they appear.
  if(recheck==null){recheck=new DispatcherTimer(DispatcherPriority.Normal){Interval=TimeSpan.FromMilliseconds(450)};recheck.Tick+=delegate{
   recheck.Stop();foreach(var pair in placedWindows){var to=Screen.AllScreens.FirstOrDefault(s=>s.DeviceName==pair.Value);if(to!=null&&(GetAsyncKeyState(1)&0x8000)==0)Arrange(pair.Key,to);}placedWindows.Clear();};}
  recheck.Stop();recheck.Start();
 }
 static void Arrange(IntPtr h,Screen to){
  RectI r;if(!IsWindow(h)||!GetWindowRect(h,out r))return;
  var from=Screen.FromHandle(h);
  // Games choose their screen themselves. Moving a full screen window could change its video mode.
  if(from.DeviceName!=to.DeviceName&&!(!IsIconic(h)&&CoversScreen(h,r,from)))MoveTo(h,from,to);
 }
 static RectI Fit(RectI r,System.Drawing.Rectangle from,System.Drawing.Rectangle to){
  int w=Math.Min(r.r-r.x,to.Width),h=Math.Min(r.b-r.y,to.Height);
  int x=Math.Max(to.Left,Math.Min(to.Right-w,to.Left+r.x-from.Left)),y=Math.Max(to.Top,Math.Min(to.Bottom-h,to.Top+r.y-from.Top));
  return new RectI{x=x,y=y,r=x+w,b=y+h};
 }
 // Every call is asynchronous: a program that does not respond cannot stop the dock.
 static void MoveTo(IntPtr h,Screen from,Screen to){
  RectI r;if(!GetWindowRect(h,out r))return;
  bool small=IsIconic(h),large=(GetLong(h,-16)&0x1000000)!=0;
  if(!small&&CoversScreen(h,r,from)){var b=to.Bounds;SetWindowPos(h,IntPtr.Zero,b.X,b.Y,b.Width,b.Height,0x4014);return;}
  if(!small&&!large){r=Fit(r,from.WorkingArea,to.WorkingArea);SetWindowPos(h,IntPtr.Zero,r.x,r.y,r.r-r.x,r.b-r.y,0x4014);return;}
  var data=new Placement{length=Marshal.SizeOf(typeof(Placement))};if(!GetWindowPlacement(h,ref data))return;
  // The saved position does not count space reserved at the top or on the left.
  int fx=from.WorkingArea.Left-from.Bounds.Left,fy=from.WorkingArea.Top-from.Bounds.Top,tx=to.WorkingArea.Left-to.Bounds.Left,ty=to.WorkingArea.Top-to.Bounds.Top;
  var n=data.normal;n=Fit(new RectI{x=n.x+fx,y=n.y+fy,r=n.r+fx,b=n.b+fy},from.WorkingArea,to.WorkingArea);
  data.normal=new RectI{x=n.x-tx,y=n.y-ty,r=n.r-tx,b=n.b-ty};
  data.flags=(small?data.flags&2:0)|4;data.cmd=small?7:4;SetWindowPlacement(h,ref data);
  if(large&&!small)ShowWindowAsync(h,3);
 }
 bool HasWindowHere(string name){
  List<IntPtr> list;return windows.TryGetValue(name,out list)&&list.Any(h=>Screen.FromHandle(h).DeviceName==screen.DeviceName);}
 void AddMoveItems(string[] p){
  List<IntPtr> list;var screens=Screen.AllScreens;
  if(screens.Length<2||!windows.TryGetValue(NameFor(p),out list)||list.Count==0)return;
  var h=list[0];var from=Screen.FromHandle(h);
  foreach(var s in screens.Where(x=>x.DeviceName!=from.DeviceName)){
   var to=s;Add(screens.Length==2?"Перенести на другой монитор":"Перенести на монитор "+(Array.IndexOf(screens,s)+1),()=>{
    if(!IsWindow(h))return;MoveTo(h,Screen.FromHandle(h),to);FocusTask(h,false);},"\uE8A7");}
 }
}

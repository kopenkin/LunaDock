using System;
using System.Linq;
using System.Text;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows.Threading;
using Screen=System.Windows.Forms.Screen;

// One list of open windows for every dock, driven by Windows notifications.
partial class Luna{
 [DllImport("user32.dll")]static extern uint GetWindowThreadProcessId(IntPtr h,out uint pid);
 [DllImport("user32.dll")]static extern bool IsWindowVisible(IntPtr h);
 [DllImport("user32.dll")]static extern IntPtr GetAncestor(IntPtr h,uint kind);
 delegate bool EachWindow(IntPtr h,IntPtr unused);
 [DllImport("user32.dll")]static extern bool EnumWindows(EachWindow f,IntPtr unused);
 [DllImport("kernel32.dll")]static extern IntPtr OpenProcess(uint access,bool inherit,uint pid);
 [DllImport("kernel32.dll")]static extern bool CloseHandle(IntPtr h);
 [DllImport("kernel32.dll",CharSet=CharSet.Unicode)]static extern bool QueryFullProcessImageName(IntPtr process,int flags,StringBuilder name,ref int size);

 static Dictionary<string,IntPtr> running=new Dictionary<string,IntPtr>(StringComparer.OrdinalIgnoreCase);
 static HashSet<IntPtr> tracked=new HashSet<IntPtr>();
 // Front to back. Zero stands for the desktop: nothing below it is on screen.
 static List<IntPtr> order=new List<IntPtr>();
 static Dictionary<uint,string> images=new Dictionary<uint,string>();
 static DateTime sampled;static bool dirty=true;static int samples;
 static readonly List<IntPtr> hooks=new List<IntPtr>();
 static readonly MinNotice changed=WindowChanged;
 static DispatcherTimer settle;static IntPtr inFront;

 static void Listen(){
  settle=new DispatcherTimer(DispatcherPriority.Normal);settle.Tick+=delegate{settle.Stop();if(!bars.Any(b=>b.Busy))Pump();};
  foreach(var range in new[]{new uint[]{3,3},new uint[]{0x16,0x17},new uint[]{0x8001,0x8003},new uint[]{0x800C,0x800C},new uint[]{0x8017,0x8018}})
   hooks.Add(SetWinEventHook(range[0],range[1],IntPtr.Zero,changed,0,0,2));
  inFront=GetForegroundWindow();WatchNetwork();shellEars=new ShellEars();ApplyKeys();Usb.Look();
  if(hooks.Contains(IntPtr.Zero))Log.Write("some window notifications are not available");
 }
 static void Unlisten(){foreach(var h in hooks)if(h!=IntPtr.Zero)UnhookWinEvent(h);hooks.Clear();if(shellEars!=null){shellEars.Stop();shellEars=null;}}
 static void WindowChanged(IntPtr hook,uint code,IntPtr h,int id,int child,uint tid,uint time){
  if(h==IntPtr.Zero||id!=0||child!=0)return;
  bool known=tracked.Contains(h);
  if((code==0x8002||code==0x8018)&&!known)ToastShown(h);
  // A click on the dock takes the focus from the window in front for a moment. Its return is not a change of window.
  if(code==3){Aim.Look(false);Answered(h);if(h!=IntPtr.Zero&&h!=inFront){inFront=h;foreach(var b in bars){if(b.status!=null)b.status.Dismiss();if(!b.menu)b.CloseFolder();}}}
  switch(code){
   case 3:case 0x16:case 0x17:break;
   case 0x8001:case 0x8003:case 0x8017:if(!known)return;break;
   default:if(known||GetAncestor(h,2)!=h||!IsWindowVisible(h)||!Ordinary(h))return;break;
  }
  // A burst of notifications ends in a single pass over the windows.
  dirty=true;if(settle.IsEnabled)return;
  settle.Interval=TimeSpan.FromMilliseconds((DateTime.UtcNow-sampled).TotalMilliseconds<500&&openings.Count==0?220:openings.Count>0?15:40);settle.Start();
 }
 static void Pump(){
  dirty=true;Sample();PlaceNew();LandOpened();
  var list=AllItems();
  foreach(var b in bars){
   b.SetItems(list);b.Check();
   if(b.peek==null)continue;
   List<IntPtr> open;if(windows.TryGetValue(b.peek.AppName,out open)&&open.Count>0)b.peek.Sync(open);else b.ClosePeek();
  }
 }
 static string ImageOf(uint pid){
  var h=OpenProcess(0x1000,false,pid);if(h==IntPtr.Zero)return null;
  try{var sb=new StringBuilder(1024);int n=sb.Capacity;return QueryFullProcessImageName(h,0,sb,ref n)?sb.ToString():null;}finally{CloseHandle(h);}
 }
 // Steam draws its windows in a helper process. They belong to the Steam icon.
 static string MainProgram(string image){
  if(!image.EndsWith(@"\steamwebhelper.exe",StringComparison.OrdinalIgnoreCase))return image;
  int bin=image.IndexOf(@"\bin\",StringComparison.OrdinalIgnoreCase);
  return bin<0?image:image.Substring(0,bin)+@"\steam.exe";
 }
 static void Sample(){
  if(!dirty&&(DateTime.UtcNow-sampled).TotalSeconds<10)return;
  dirty=false;sampled=DateTime.UtcNow;samples++;
  running.Clear();windows.Clear();tracked.Clear();order.Clear();
  foreach(var id in bounds.Keys.Where(k=>!IsWindow(k)).ToList())bounds.Remove(id);
  attention.RemoveWhere(h=>!IsWindow(h));
  var alive=new Dictionary<uint,string>();var cls=new StringBuilder(180);
  EnumWindows(delegate(IntPtr h,IntPtr unused){
   if(!IsWindowVisible(h))return true;
   uint pid;GetWindowThreadProcessId(h,out pid);
   string image;
   if(!alive.TryGetValue(pid,out image)){
    if(!images.TryGetValue(pid,out image))image=ImageOf(pid);
    alive[pid]=image;
   }
   if(image==null)return true;
   cls.Length=0;GetClassName(h,cls,180);
   image=MainProgram(image);Track(h,System.IO.Path.GetFileNameWithoutExtension(image),image,cls.ToString(),pid);return true;},IntPtr.Zero);
  // Names are kept only while a process still has windows, so a reused number is never mistaken.
  images=alive;Recents.Note(extras.Values.Where(x=>running.ContainsKey(x[3])&&!Pinned(x[3])));
 }

 static readonly HashSet<string> shellParts=new HashSet<string>{"Progman","WorkerW","Shell_TrayWnd","Shell_SecondaryTrayWnd","Windows.UI.Core.CoreWindow","XamlExplorerHostIslandWindow","MultitaskingViewFrame","ForegroundStaging","TopLevelWindowForOverflowXamlIsland","NotifyIconOverflowWindow"};
 static bool On(System.Drawing.Rectangle area,RectI r){return area.Contains(r.x+(r.r-r.x)/2,r.y+(r.b-r.y)/2);}
 // The window the user sees in front on this screen, even while another screen has the focus.
 static IntPtr standIn;
 static IntPtr TopWindow(System.Drawing.Rectangle area){
  RectI r;
  // Checks must not depend on what happens to be open right now.
  if(testing)return standIn!=IntPtr.Zero&&GetWindowRect(standIn,out r)&&On(area,r)?standIn:IntPtr.Zero;
  var front=GetForegroundWindow();
  if(front!=IntPtr.Zero&&!tracked.Contains(front)&&GetWindowRect(front,out r)&&On(area,r)&&(GetLong(front,-20)&0x80)==0){
   // Some games have no title and are not in the common list.
   uint pid;GetWindowThreadProcessId(front,out pid);var cls=new StringBuilder(180);GetClassName(front,cls,180);
   if(pid!=own&&!shellParts.Contains(cls.ToString()))return front;
  }
  foreach(var h in order){
   if(h==IntPtr.Zero)break;
   if(!IsIconic(h)&&GetWindowRect(h,out r)&&On(area,r))return h;
  }
  return IntPtr.Zero;
 }
 static bool CoversScreen(IntPtr h,RectI r,Screen s){
  var b=s.Bounds;
  if(r.x>b.Left||r.y>b.Top||r.r<b.Right||r.b<b.Bottom)return false;
  // Without reserved space an ordinary maximized window covers the screen too.
  int style=GetLong(h,-16);bool maximized=(style&0x1000000)!=0&&(style&0xC00000)==0xC00000;
  return s.WorkingArea!=b||!maximized;
 }
}

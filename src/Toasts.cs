using System;
using System.Linq;
using System.Text;
using System.Collections.Generic;
using System.Windows.Interop;
using System.Windows.Threading;

// Keeps Steam and Windows notifications clear of the block with the clock.
partial class Luna{
 sealed class Toast{public RectI rect;public int calm,moves,age;}
 static readonly Dictionary<IntPtr,Toast> toasts=new Dictionary<IntPtr,Toast>();
 static DispatcherTimer toastTimer;
 const int ToastGap=8;

 static bool IsToast(IntPtr h){
  var sb=new StringBuilder(80);GetClassName(h,sb,80);string cls=sb.ToString();
  if(testing)return cls=="LunaTestToast";
  if(cls!="SDL_app"&&cls!="Windows.UI.Core.CoreWindow")return false;
  // Steam notifications and menus are tool windows (style 96CA0000, extended 00000188), its main window is not.
  if(cls=="SDL_app"&&(GetLong(h,-20)&0x80)==0)return false;
  uint pid;GetWindowThreadProcessId(h,out pid);
  string image=ImageOf(pid);if(image==null)return false;
  string name=System.IO.Path.GetFileNameWithoutExtension(image);
  return cls=="SDL_app"?name.Equals("steamwebhelper",StringComparison.OrdinalIgnoreCase):name.Equals("ShellExperienceHost",StringComparison.OrdinalIgnoreCase);
 }
 static void ToastShown(IntPtr h){
  if(toasts.ContainsKey(h)||!IsToast(h))return;
  toasts[h]=new Toast();
  // The clock goes in front, so the notification slides out from behind it.
  foreach(var b in bars)if(b.status!=null&&b.status.IsVisible){
   SetWindowPos(new WindowInteropHelper(b.status).Handle,new IntPtr(-1),0,0,0,0,0x13);
   if(b.statusGlass!=null)b.statusGlass.Raise();
  }
  if(toastTimer==null){toastTimer=new DispatcherTimer(DispatcherPriority.Normal){Interval=TimeSpan.FromMilliseconds(30)};toastTimer.Tick+=delegate{WatchToasts();};}
  toastTimer.Start();
 }
 static void WatchToasts(){
  foreach(var pair in toasts.ToList()){
   var h=pair.Key;var t=pair.Value;RectI r;int cloaked;
   if(!IsWindowVisible(h)||!GetWindowRect(h,out r)||DwmGetWindowAttribute(h,14,out cloaked,4)==0&&cloaked!=0){
    // The notice about a new window can arrive slightly before the window itself.
    if(++t.age>6)toasts.Remove(h);continue;}
   t.age=6;
   bool still=r.x==t.rect.x&&r.y==t.rect.y&&r.r==t.rect.r&&r.b==t.rect.b;t.rect=r;
   // Never interfere with its own movement, only with the place where it stops.
   t.calm=still?t.calm+1:0;if(t.calm<3||t.moves>=6)continue;
   foreach(var b in bars){
    if(b.status==null||!b.status.IsVisible)continue;
    int left=(int)(b.status.PlateLeft*b.scale),top=(int)((b.status.Top+8)*b.scale),right=left+(int)(b.status.Used*b.scale),bottom=top+(int)((b.status.Height-16)*b.scale);
    // Notifications touch the right side of the screen. Menus opened at the pointer are left alone.
    if(r.r<b.screen.Bounds.Right-24||r.x>=right||r.r<=left||r.y>=bottom||r.b<=top)continue;
    int y=Math.Max(b.screen.WorkingArea.Top,top-ToastGap-(r.b-r.y));
    if(y==r.y)continue;
    if(t.moves==0&&!testing)Log.Write("notification lifted by "+(r.y-y)+" px");
    t.moves++;t.calm=0;SetWindowPos(h,IntPtr.Zero,r.x,y,0,0,0x4015);break;
   }
  }
  if(toasts.Count==0)toastTimer.Stop();
 }
}

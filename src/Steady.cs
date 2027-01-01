using System;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;

// When a game ends, Windows pushes the windows of others into the work area, which ends above the dock.
// The monitors look the same as before, so nothing would bring the dock down again. Every window
// remembers where it belongs, refuses such a step and is put back if it was moved all the same.
partial class Luna{
 [StructLayout(LayoutKind.Sequential)]struct Step{public IntPtr h,after;public int x,y,w,l,flags;}
 sealed class Spot{
  int x,y,w,h;bool known;
  public void Keep(Window v,double scale){x=(int)Math.Round(v.Left*scale);y=(int)Math.Round(v.Top*scale);w=(int)Math.Round(v.Width*scale);h=(int)Math.Round(v.Height*scale);known=true;}
  public bool Away(IntPtr window){
   RectI r;if(!known||window==IntPtr.Zero||!GetWindowRect(window,out r))return false;
   return Math.Abs(r.x-x)>2||Math.Abs(r.y-y)>2||Math.Abs(r.r-r.x-w)>2||Math.Abs(r.b-r.y-h)>2;}
  // Minimized windows are kept far outside, that is no step to refuse.
  public void Hold(IntPtr about){
   if(!known)return;var s=(Step)Marshal.PtrToStructure(about,typeof(Step));if((s.flags&3)==3||s.x<-30000)return;
   if((s.flags&2)==0){s.x=x;s.y=y;}if((s.flags&1)==0){s.w=w;s.l=h;}Marshal.StructureToPtr(s,about,false);}
  public bool Back(Window v){
   var window=new WindowInteropHelper(v).Handle;if(!Away(window))return false;
   SetWindowPos(window,IntPtr.Zero,x,y,w,h,0x14);return true;}
 }
 readonly Spot spot=new Spot();
 static bool placing;static DateTime steadied,steadyTold;static DispatcherTimer steadySoon;
 static void Steady(){
  int moved=0;
  foreach(var b in bars){
   bool here=b.spot.Back(b);if(here)moved++;
   if(b.status!=null&&b.status.Spot.Back(b.status)){moved++;here=true;}
   if(here)b.UpdateGlass();
   foreach(var g in b.glass)g.Back();if(b.statusGlass!=null)b.statusGlass.Back();
  }
  if(Desk.Back())moved++;
  if(moved==0)return;
  steadied=DateTime.UtcNow;
  if((steadied-steadyTold).TotalSeconds>30){steadyTold=steadied;Log.Write("windows of the dock were moved by the system, put back: "+moved);}
 }
 // At once rather than with the next beat of the slow timer. Never in a circle, should Windows insist.
 static IntPtr Follow(Spot spot,IntPtr h,int msg,IntPtr about){
  // The dock's own steps do not count, nor does anything before it has found its first place.
  if(placing||layout=="")return IntPtr.Zero;
  if(msg==0x46){spot.Hold(about);return IntPtr.Zero;}
  if(msg==0x7E||msg==0x47&&(DateTime.UtcNow-steadied).TotalSeconds>1&&spot.Away(h)){
   if(steadySoon==null){steadySoon=new DispatcherTimer(DispatcherPriority.Normal){Interval=TimeSpan.FromMilliseconds(120)};
    steadySoon.Tick+=delegate{steadySoon.Stop();if(bars.Any(b=>b.Busy))return;if(layout!=Layout())Refresh();else Steady();};}
   if(!steadySoon.IsEnabled)steadySoon.Start();}
  return IntPtr.Zero;}
}

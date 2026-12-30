using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Threading;
using System.Windows.Controls;
using Screen=System.Windows.Forms.Screen;
partial class Luna{
 // Listen only for the Windows minimize-start notification. No input is intercepted.
 delegate void MinNotice(IntPtr hook,uint code,IntPtr h,int id,int child,uint tid,uint time);
 [DllImport("user32.dll")]static extern IntPtr SetWinEventHook(uint lo,uint hi,IntPtr module,MinNotice callback,uint pid,uint tid,uint flags);
 [DllImport("user32.dll")]static extern bool UnhookWinEvent(IntPtr hook);
 [StructLayout(LayoutKind.Sequential)]struct Placement{public int length,flags,cmd,minX,minY,maxX,maxY;public RectI normal;}
 [DllImport("user32.dll")]static extern bool GetWindowPlacement(IntPtr h,ref Placement data);
 static MinNotice notice=WindowMinimizing;
 static IntPtr listener;
 static Dictionary<IntPtr,RectI> bounds=new Dictionary<IntPtr,RectI>();
 static bool MotionOn{get{return opt.GenieEffect&&SystemParameters.ClientAreaAnimation&&SystemParameters.MinimizeAnimation;}}
 static void ConfigureMotion(){
 if(testing)return;
 if(opt.GenieEffect&&listener==IntPtr.Zero)listener=SetWinEventHook(0x16,0x16,IntPtr.Zero,notice,0,0,2);
 if(!opt.GenieEffect&&listener!=IntPtr.Zero)StopMotion();
 }
 static void StopMotion(){
 if(listener!=IntPtr.Zero)UnhookWinEvent(listener);
 listener=IntPtr.Zero;FinishFlight();bounds.Clear();
 }
 static bool Valid(RectI r){return r.r-r.x>=90&&r.b-r.y>=54&&r.x>-25000&&r.y>-25000;}
 static void Remember(IntPtr h){
 RectI r;if(IsIconic(h)||!GetWindowRect(h,out r)||!Valid(r))return;
 RectI visible;if(GetExtendedFrame(h,9,out visible,16)==0&&Valid(visible))r=visible;
 bounds[h]=r;
 }
 static bool Locate(IntPtr h,out RectI r){
 Remember(h);
 if(bounds.TryGetValue(h,out r))return true;
 var data=new Placement{length=Marshal.SizeOf(typeof(Placement))};
 if(!GetWindowPlacement(h,ref data)||!Valid(data.normal))return false;
 r=data.normal;var mon=Screen.FromHandle(h);var area=mon.WorkingArea;
 if((data.flags&2)!=0){r.x=area.Left;r.r=area.Right;r.y=area.Top;r.b=area.Bottom;}
 else{int dx=area.Left-mon.Bounds.Left,dy=area.Top-mon.Bounds.Top;r.x+=dx;r.r+=dx;r.y+=dy;r.b+=dy;}
 return true;
 }
 static IntPtr suppressed;
 static DateTime suppressUntil;
 static void WindowMinimizing(IntPtr hook,uint code,IntPtr h,int id,int child,uint tid,uint time){
 try{
 if(h==IntPtr.Zero||id!=0||child!=0||!MotionOn||activeFlight!=null||(h==suppressed&&DateTime.UtcNow<suppressUntil))return;
 if(!windows.Values.Any(list=>list.Contains(h)))return;
 Remember(h);
 var dispatcher=Application.Current.Dispatcher;
 dispatcher.BeginInvoke(DispatcherPriority.Normal,new Action(delegate{
 if(activeFlight!=null||!MotionOn||!IsWindow(h)||!IsWindowVisible(h)||(h==suppressed&&DateTime.UtcNow<suppressUntil))return;
 var entry=windows.FirstOrDefault(pair=>pair.Value.Contains(h));if(entry.Key==null)return;
 var mon=Screen.FromHandle(h);
 var bar=bars.FirstOrDefault(b=>b.screen.DeviceName==mon.DeviceName)??bars.FirstOrDefault();
 if(bar==null||!bar.IsVisible)return;
 var index=bar.items.FindIndex(p=>NamesOf(p).Any(n=>String.Equals(n,entry.Key,StringComparison.OrdinalIgnoreCase)));
 if(index>=0)bar.BeginFlight(h,bar.buttons[index],false);
 }));
 }catch{}
 }
 static Genie activeFlight;
 static Luna hostFlight;
 static IntPtr flightWindow;
 static bool growing,restored;
 static double visibleSince;
 static bool landed;
 [DllImport("dwmapi.dll")]static extern int DwmFlush();
 [DllImport("dwmapi.dll",EntryPoint="DwmGetWindowAttribute")]
 static extern int GetExtendedFrame(IntPtr hwnd,int attr,out RectI rect,int size);
 static Stopwatch flightTime=new Stopwatch();
 static DisplayClock flightTimer;
 static void FinishFlight(){
 if(flightTimer!=null){flightTimer.Dispose();flightTimer=null;}
 var old=activeFlight;var pending=growing&&!restored?flightWindow:IntPtr.Zero;activeFlight=null;hostFlight=null;flightWindow=IntPtr.Zero;
 if(old!=null)old.Dispose();
 // An interrupted opening effect still has to open its window.
 if(old!=null&&pending!=IntPtr.Zero&&IsWindow(pending)&&IsIconic(pending))FocusTask(pending,false);
 }
 bool BeginFlight(IntPtr h,FrameworkElement tile,bool reverseMotion){
 if(!MotionOn||tile==null||!tile.IsLoaded||!IsWindow(h))return false;
 RectI rect;
 if(!Locate(h,out rect))return false;
 try{
 FinishFlight();
 var pt=tile.PointToScreen(new Point(tile.ActualWidth/2,tile.ActualHeight/2));
 // The reveal animation may have translated a hidden panel beyond the screen.
 if(offset>0){if(vertical)pt.X+=(reverse?offset:-offset)*scale;else pt.Y+=(reverse?offset:-offset)*scale;}
 int hidden; if(DwmGetWindowAttribute(h,14,out hidden,4)==0&&hidden!=0)return false;
 activeFlight=new Genie(h,rect,pt.X,pt.Y,Math.Max(9,tile.ActualWidth*.46*scale),opt.Edge);
 if(!activeFlight.ready){FinishFlight();return false;}
 hostFlight=this;flightWindow=h;growing=reverseMotion;restored=false;landed=false;visibleSince=-1;
 activeFlight.Show(growing?1:0);
 flightTime.Restart();flightTimer=new DisplayClock(screen.DeviceName,FlightFrame);return true;
 }catch{FinishFlight();return false;}
 }
 static void FlightFrame(){
 try{
 var h=flightWindow;
 if(activeFlight==null||!IsWindow(h)||!IsWindowVisible(h)||!MotionOn){FinishFlight();return;}
 var ms=flightTime.Elapsed.TotalMilliseconds;
 if(!growing&&!IsIconic(h)&&ms>180){FinishFlight();return;}
 if(growing&&!restored&&!IsIconic(h)){FinishFlight();return;}
 double p=Math.Min(1,ms/(activeFlight.soft?(growing?215.0:235.0):(growing?350.0:420.0)));
 if(growing&&p>=(activeFlight.soft?.99:.76)&&!restored){
 restored=true;FocusTask(h,false);}
 if(!growing){
 if(p>=1)FinishFlight();else activeFlight.Draw(p);
 return;
 }
 // Hold the complete image while the shell finishes its independent restore transition.
 if(restored&&visibleSince<0&&!IsIconic(h)){
 RectI actual;
 if(GetWindowRect(h,out actual)&&Valid(actual))visibleSince=ms;
 }
 if(!landed){activeFlight.Draw(1-p);landed=p>=1;}
 if(ms>1000||(visibleSince>=0&&IsIconic(h))){FinishFlight();return;}
 if(!landed||visibleSince<0)return;
 var elapsed=ms-visibleSince;
 if(elapsed<270)return;
 double fade=Math.Min(1,(elapsed-270)/90);
 activeFlight.FadeOut(fade);
 if(fade>=1)FinishFlight();
 }catch{FinishFlight();}
 }
 void AnimateTask(IntPtr h,FrameworkElement tile,bool toggle){
 if(!IsWindow(h))return;
 if(activeFlight!=null&&flightWindow==h&&growing&&!restored)return;
 bool minimize=toggle&&!IsIconic(h);
 if(minimize){
 suppressed=h;suppressUntil=DateTime.UtcNow.AddMilliseconds(650);
 BeginFlight(h,tile,false);FocusTask(h,true);return;}
 if(IsIconic(h)&&BeginFlight(h,tile,true))return;
 FinishFlight();FocusTask(h,false);
 }
}

using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Input;
using System.Runtime.InteropServices;
using System.Threading;

using Screen=System.Windows.Forms.Screen;
partial class Luna{
 static Process watcher;
 static int own=Process.GetCurrentProcess().Id;
 static bool testing;
 static void Guard(){
 if(testing||watcher!=null)return;
 try{string arguments=own+" watch"+Paths.ProfileArgument;watcher=Detach.Start(root+"LunaShell.exe",arguments)??Process.Start(new ProcessStartInfo(root+"LunaShell.exe",arguments){UseShellExecute=false,CreateNoWindow=true});}
 catch(Exception ex){Log.Write("guard did not start: "+ex.Message);}
 }
 static Pulse pulse;static int shellMode,guardFailures;
 static bool Guarded{get{return !testing&&watcher!=null&&!watcher.HasExited&&shellMode!=Pulse.Safe&&shellMode!=Pulse.Suspended;}}
 static bool Replacing{get{return opt.Replace&&Guarded;}}
 static bool Reserving{get{return opt.Reserve&&Guarded;}}
 static bool SafeMode{get{return File.Exists(Paths.SafeMarker);}}
 static void LeaveSafeMode(){try{File.Delete(Paths.SafeMarker);}catch{}guardFailures=0;if(watcher==null)Guard();}
 static void CheckGuard(){
 if(watcher!=null&&watcher.HasExited){
 Log.Write("guard exited");watcher.Dispose();watcher=null;
 // One accident is repaired silently. A guard that keeps failing leaves the taskbar to Windows.
 if(++guardFailures<=3)Guard();
 if(watcher==null){Recover();Refresh();}
 }
 int mode=pulse.Mode;
 if(mode!=shellMode){bool was=Guarded;shellMode=mode;if(was!=Guarded){Refresh();if(studio!=null)studio.Rebuild();}}
 }
 static void Signal(string prefix){try{using(var evt=EventWaitHandle.OpenExisting("Local\\Luna"+prefix+own))evt.Set();}catch{}}
 static void Release(){
 if(watcher==null)return;
 Signal("Stop");
 if(!watcher.WaitForExit(4000))Recover();
 }
 static void Recover(){try{Process.Start(new ProcessStartInfo(root+"LunaShell.exe","--restore"+Paths.ProfileArgument){UseShellExecute=false,CreateNoWindow=true});}catch(Exception ex){Log.Write("recovery did not start: "+ex.Message);}}
 static void RestoreNormal(){
 opt.Replace=false;opt.Reserve=false;Keep();if(watcher==null)Recover();Refresh();if(studio!=null)studio.Rebuild();
 }
 static System.Drawing.Rectangle DockArea(Screen s){
 var w=s.Bounds;
 if(Replacing)return w;
 if(!Reserving)return s.WorkingArea;
 string cls=s.Primary?"Shell_TrayWnd":"Shell_SecondaryTrayWnd";IntPtr h=IntPtr.Zero;
 while((h=FindWindowEx(IntPtr.Zero,h,cls,null))!=IntPtr.Zero){
 RectI r;if(IsWindowVisible(h)&&GetWindowRect(h,out r)&&On(w,r)&&r.b==w.Bottom&&r.y>w.Top){w.Height=r.y-w.Top;return w;}
 }
 return w;
 }
 [DllImport("user32.dll")]static extern IntPtr FindWindow(string cls,string title);
 [DllImport("user32.dll")]static extern void keybd_event(byte key,byte scan,uint flags,UIntPtr extra);
 static void Combo(byte mod,byte code){
 keybd_event(mod,0,0,UIntPtr.Zero);keybd_event(code,0,0,UIntPtr.Zero);
 keybd_event(code,0,2,UIntPtr.Zero);keybd_event(mod,0,2,UIntPtr.Zero);
 }
 [DllImport("user32.dll")]static extern bool SetWindowPos(IntPtr w,IntPtr after,int x,int y,int width,int height,int flags);
 class Glass: System.Windows.Forms.NativeWindow,IDisposable{
 int lastX,lastY,lastW,lastH;bool ready;IntPtr lastAbove;int lastRound;
 public bool enabled;
 Backdrop backdrop;
 public Glass(){
 try{
 CreateHandle(new System.Windows.Forms.CreateParams{Style=unchecked((int)0x80000000),ExStyle=0x82000A8,Width=1,Height=1});
 backdrop=new Backdrop(Handle);enabled=true;
 }catch{enabled=false;if(Handle!=IntPtr.Zero)DestroyHandle();}
 }
  public void Place(IntPtr above,int x,int y,int w,int h){
 if(!enabled||w<2||h<2)return;
 if(ready&&lastRound==opt.Round&&above==lastAbove&&x==lastX&&y==lastY&&w==lastW&&h==lastH)return;
 if(!ready||w!=lastW||h!=lastH||lastRound!=opt.Round){lastRound=opt.Round;
 try{backdrop.Size(w,h,Math.Min(w,h)*opt.Round/200f);}catch{enabled=false;HideGlass();return;}}
  SetWindowPos(Handle,above,x,y,w,h,0x50);
 ready=true;lastAbove=above;lastX=x;lastY=y;lastW=w;lastH=h;
 }
 // Back under its window after that window came to the front.
 public void Raise(){if(ready)SetWindowPos(Handle,lastAbove,0,0,0,0,0x13);}
 // Windows may have moved it as well.
 public void Back(){RectI r;if(ready&&GetWindowRect(Handle,out r)&&(r.x!=lastX||r.y!=lastY))SetWindowPos(Handle,lastAbove,lastX,lastY,lastW,lastH,0x10);}
 public void HideGlass(){if(ready){SetWindowPos(Handle,IntPtr.Zero,0,0,0,0,0x97);ready=false;}}
 public void Dispose(){try{if(backdrop!=null)backdrop.Dispose();}catch{}if(Handle!=IntPtr.Zero)DestroyHandle();}
 protected override void WndProc(ref System.Windows.Forms.Message m){
 if(m.Msg==0x84){m.Result=new IntPtr(-1);return;}base.WndProc(ref m);}
 }
 List<Glass> glass=new List<Glass>();Glass statusGlass;
 void ClearGlass(){foreach(var layer in glass)layer.Dispose();glass.Clear();if(statusGlass!=null){statusGlass.Dispose();statusGlass=null;}}
 void UpdateGlass(){
 if(testing||!opt.Acrylic)return;
 while(glass.Count<panels.Count)glass.Add(new Glass());
 for(int i=panels.Count;i<glass.Count;i++)glass[i].HideGlass();
 Action<Glass,Window,double,double,double,double,bool> paint=(layer,window,x,y,w,h,show)=>{
 if(!show||h<4||!window.IsVisible){layer.HideGlass();return;}
 layer.Place(new WindowInteropHelper(window).Handle,(int)Math.Round((window.Left+x)*scale),(int)Math.Round((window.Top+y)*scale),(int)Math.Round(w*scale),(int)Math.Round(h*scale));};
 // The glass goes down with the dock and is cut at the edge, so it never shows on a screen below.
 double drop=!vertical&&!reverse?offset:0;
 for(int i=0;i<panels.Count;i++){var p=panels[i];paint(glass[i],this,Canvas.GetLeft(p),Canvas.GetTop(p)+drop,p.Width,Math.Min(p.Height,Height-Canvas.GetTop(p)-drop),(offset<1||drop>0)&&zoom.x<.04);}
 if(status==null)return;
 if(statusGlass==null)statusGlass=new Glass();
 paint(statusGlass,status,status.Width-8-status.PlateWidth,8+status.Shift,status.PlateWidth,Math.Min(status.Height-16,status.Height-8-status.Shift),true);
 }
}


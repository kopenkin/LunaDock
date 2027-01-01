using System;
using System.IO;
using System.Diagnostics;
using System.Threading;
using System.Runtime.InteropServices;

// Shared by LunaDock.exe and LunaShell.exe. Hides the icons of the desktop by the command behind
// "Show desktop icons" in its own menu, so the user can always undo it there as well.
static class DeskIcons{
 [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern IntPtr FindWindowEx(IntPtr parent,IntPtr after,string name,string title);
 [DllImport("user32.dll")]static extern bool IsWindowVisible(IntPtr h);
 [DllImport("user32.dll")]static extern IntPtr SendMessageTimeout(IntPtr h,uint m,IntPtr w,IntPtr l,uint flags,uint ms,out IntPtr result);
 // Written only when the dock itself has hidden the icons. Icons hidden by the user stay hidden.
 public static string Marker{get{return Paths.Data+"icons-hidden";}}
 public static IntPtr Desktop{get{return FindWindowEx(IntPtr.Zero,IntPtr.Zero,"Progman",null);}}
#if TEST
 // Checks never touch the real desktop.
 static string State{get{return Paths.Data+"icons-state";}}
 public static bool? Visible{get{return !File.Exists(State)||File.ReadAllText(State)=="on";}}
 static bool Show(bool on){File.WriteAllText(State,on?"on":"off");return true;}
#else
 static IntPtr View(){
  var top=Desktop;if(top==IntPtr.Zero)return top;var v=FindWindowEx(top,IntPtr.Zero,"SHELLDLL_DefView",null);if(v!=IntPtr.Zero)return v;
  // A moving wallpaper puts the icons into a window of their own.
  foreach(var parent in new[]{top,IntPtr.Zero}){var w=IntPtr.Zero;while((w=FindWindowEx(parent,w,"WorkerW",null))!=IntPtr.Zero)if((v=FindWindowEx(w,IntPtr.Zero,"SHELLDLL_DefView",null))!=IntPtr.Zero)return v;}
  return IntPtr.Zero;}
 // Nothing while there is no desktop, for example when Explorer starts again.
 public static bool? Visible{get{var v=View();if(v==IntPtr.Zero)return null;var l=FindWindowEx(v,IntPtr.Zero,"SysListView32",null);if(l==IntPtr.Zero)return null;return IsWindowVisible(l);}}
 static bool Show(bool on){
  var v=View();if(v==IntPtr.Zero||Visible==null)return false;if(Visible==on)return true;
  IntPtr r;SendMessageTimeout(v,0x111,new IntPtr(0x7402),IntPtr.Zero,2,1500,out r);
  var t=Stopwatch.StartNew();while(Visible!=on){if(t.ElapsedMilliseconds>900)return false;Thread.Sleep(10);}return true;}
#endif
 public static bool Hide(){
  if(Visible!=true)return Visible==false;
  File.WriteAllText(Marker,"");if(Show(false))return true;Log.Write("icons of the desktop were not hidden");return false;}
 public static void GiveBack(){
  if(!File.Exists(Marker))return;if(Show(true)){try{File.Delete(Marker);}catch{}Log.Write("icons of the desktop are back");}else Log.Write("icons of the desktop did not come back yet");}
}

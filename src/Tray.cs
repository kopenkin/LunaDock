using System;
using System.Windows;
using System.Windows.Automation;
using System.Runtime.InteropServices;
using System.Threading;
using System.IO;
using System.Windows.Interop;
using System.Windows.Threading;
using System.Diagnostics;
using System.Text;
using System.Linq;
using Screen=System.Windows.Forms.Screen;
partial class Luna {
 static IntPtr Overflow(){
 foreach(string name in new[]{"TopLevelWindowForOverflowXamlIsland","NotifyIconOverflowWindow"}){
 IntPtr h=FindWindow(name,null);
 if(h==IntPtr.Zero)continue;
 uint pid,task;GetWindowThreadProcessId(h,out pid);GetWindowThreadProcessId(FindWindow("Shell_TrayWnd",null),out task);
 if(pid==task&&pid!=0)return h;
 }
 return IntPtr.Zero;
 }
 [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern IntPtr FindWindowEx(IntPtr parent,IntPtr after,string cls,string title);
 static bool Chevron(){
 var shell=FindWindow("Shell_TrayWnd",null);
 if(shell==IntPtr.Zero)return false;
 var hwnd=FindWindowEx(shell,IntPtr.Zero,"Windows.UI.Composition.DesktopWindowContentBridge",null);
 var tray=AutomationElement.FromHandle(hwnd==IntPtr.Zero?shell:hwnd);
 var list=tray.FindAll(TreeScope.Descendants,new PropertyCondition(AutomationElement.ClassNameProperty,"SystemTray.NormalButton"));
 foreach(AutomationElement button in list){
 string name=(button.Current.Name??"").ToLowerInvariant();
 if(!name.Contains("hidden icons")&&!name.Contains("скрыты")&&!name.Contains("переполнен")&&!name.Contains("overflow")&&!name.Contains("скрыть значки"))continue;
 object pat;
 if(button.TryGetCurrentPattern(InvokePattern.Pattern,out pat)){((InvokePattern)pat).Invoke();return true;}
 }
 return false;}
 static int trayBusy;
 static void Tray(System.Drawing.Rectangle area,int center,int bottom,bool hadTray){
 if(Interlocked.Exchange(ref trayBusy,1)!=0)return;
 ThreadPool.QueueUserWorkItem(delegate{
 try{ToggleTray(area,center,bottom,hadTray);}
 catch(Exception ex){Debug.WriteLine(ex.Message);}
 finally{Interlocked.Exchange(ref trayBusy,0);}
 });
 }
 static void ToggleTray(System.Drawing.Rectangle area,int center,int bottom,bool hadTray){
 IntPtr h=Overflow();
 if(hadTray){
  Thread.Sleep(240);
  if(IsWindowVisible(h)&&h==Overflow())Chevron();
  return;
 }
 if(IsWindowVisible(h)){Chevron();return;}
 if(!Chevron())return;
 for(int i=0;i<32;i++){h=Overflow();if(IsWindowVisible(h))break;Thread.Sleep(20);}
 if(!IsWindowVisible(h))return;
 for(int i=0;i<2;i++){
 if(i==1)Thread.Sleep(200);
 RectI rect;
 if(h!=Overflow()||!IsWindowVisible(h)||!GetWindowRect(h,out rect))return;
 int w=rect.r-rect.x,ht=rect.b-rect.y;
 if(w<5||ht<5)continue;
 int x=Math.Max(area.Left+8,Math.Min(area.Right-8-w,center-w/2));
 int y=Math.Max(area.Top+8,bottom-ht);
 if(rect.x!=x||rect.y!=y)SetWindowPos(h,IntPtr.Zero,x,y,0,0,0x4015);
 }
 SetForegroundWindow(h);
 }
}

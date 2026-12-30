using System;
using System.Linq;
using System.Threading;
using System.Collections.Generic;
using System.Collections.Concurrent;
using System.Runtime.InteropServices;
using System.Windows.Threading;
using Screen=System.Windows.Forms.Screen;

// Brightness of external monitors over DDC/CI. The bus is slow, so everything runs on its own thread.
partial class Luna{
 static class Brightness{
  [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]struct Physical{public IntPtr handle;[MarshalAs(UnmanagedType.ByValTStr,SizeConst=128)]public string name;}
  [DllImport("dxva2.dll")]static extern bool GetPhysicalMonitorsFromHMONITOR(IntPtr monitor,uint count,[Out]Physical[] list);
  [DllImport("dxva2.dll")]static extern bool GetNumberOfPhysicalMonitorsFromHMONITOR(IntPtr monitor,out uint count);
  [DllImport("dxva2.dll")]static extern bool DestroyPhysicalMonitor(IntPtr h);
  [DllImport("dxva2.dll")]static extern bool GetVCPFeatureAndVCPFeatureReply(IntPtr h,byte code,IntPtr type,out uint now,out uint max);
  [DllImport("dxva2.dll")]static extern bool SetVCPFeature(IntPtr h,byte code,uint value);
  public sealed class Display{public string Device,Name;public uint Max;public volatile int Percent;public int Wanted=-1;}
  public static volatile List<Display> Now=new List<Display>();public static event Action Changed;
  static readonly BlockingCollection<Action> work=new BlockingCollection<Action>();static Dispatcher ui;static int asked;
  static void Start(){
   if(ui!=null)return;ui=Dispatcher.CurrentDispatcher;
   new Thread(delegate(){foreach(var a in work.GetConsumingEnumerable())try{a();}catch(Exception ex){Log.Write("brightness: "+ex.GetType().Name);}}){IsBackground=true,Name="Luna brightness"}.Start();}
  static bool With(string device,Func<IntPtr,bool> use){
   var s=Screen.AllScreens.FirstOrDefault(x=>x.DeviceName==device);if(s==null)return false;var b=s.Bounds;
   var m=MonitorFromPoint(new System.Drawing.Point(b.X+b.Width/2,b.Y+b.Height/2),2);uint n;
   if(!GetNumberOfPhysicalMonitorsFromHMONITOR(m,out n)||n==0)return false;var list=new Physical[n];if(!GetPhysicalMonitorsFromHMONITOR(m,n,list))return false;
   try{return use(list[0].handle);}finally{foreach(var p in list)DestroyPhysicalMonitor(p.handle);}}
  public static void Refresh(){
   Start();if(Interlocked.Exchange(ref asked,1)==1)return;
   work.Add(delegate{
    Interlocked.Exchange(ref asked,0);var next=new List<Display>();int i=0;
    foreach(var s in Screen.AllScreens){
     i++;uint now=0,max=0;string device=s.DeviceName;
     // A monitor that is busy often answers the second time.
     bool ok=With(device,h=>{for(int k=0;k<3;k++){if(GetVCPFeatureAndVCPFeatureReply(h,0x10,IntPtr.Zero,out now,out max)&&max>0)return true;Thread.Sleep(50);}return false;});
     if(!ok)continue;var old=Now.FirstOrDefault(d=>d.Device==device);bool moving=old!=null&&old.Wanted>=0;
     next.Add(new Display{Device=device,Name="Монитор "+i,Max=max,Percent=moving?old.Percent:(int)Math.Round(now*100.0/max)});
    }
    Now=next;Tell();});
  }
  static void Tell(){ui.BeginInvoke(new Action(delegate{var c=Changed;if(c!=null)c();}));}
  // The slider may move faster than the monitor. Only the last value is sent.
  public static void Set(Display d,int percent){
   percent=Math.Max(0,Math.Min(100,percent));d.Percent=percent;
   if(Interlocked.Exchange(ref d.Wanted,percent)>=0)return;
   work.Add(delegate{
    int value;while((value=Interlocked.Exchange(ref d.Wanted,-1))>=0){int v=value;With(d.Device,h=>SetVCPFeature(h,0x10,(uint)Math.Round(v*d.Max/100.0)));Thread.Sleep(40);}});
  }
#if TEST
  public static void Drain(){using(var done=new ManualResetEventSlim()){work.Add(done.Set);done.Wait(8000);}}
#endif
 }
}

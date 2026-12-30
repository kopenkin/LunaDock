using System;
using System.Runtime.InteropServices;
using System.Threading;
using System.Diagnostics;
using System.Windows.Threading;
partial class Luna{
 // The display wait runs outside the WPF dispatcher, for the duration of one transition only.
 sealed class DisplayClock:IDisposable{
  [StructLayout(LayoutKind.Sequential)]struct OpenAdapter{public IntPtr dc;public uint handle,low,high,output;}
  [StructLayout(LayoutKind.Sequential)]struct Blank{public uint handle,device,output;}
  [DllImport("gdi32.dll",CharSet=CharSet.Unicode)]static extern IntPtr CreateDC(string driver,string name,string port,IntPtr mode);
  [DllImport("gdi32.dll")]static extern bool DeleteDC(IntPtr dc);
  [DllImport("gdi32.dll")]static extern int D3DKMTOpenAdapterFromHdc(ref OpenAdapter p);
  [DllImport("gdi32.dll")]static extern int D3DKMTWaitForVerticalBlankEvent(ref Blank p);
  [DllImport("gdi32.dll")]static extern int D3DKMTCloseAdapter(ref uint h);
  readonly Dispatcher dispatcher;
  readonly string monitor;
  readonly Action render;
  readonly DispatcherTimer safety;
  volatile bool stopped;
  int pending;
  long lastTick;
  public DisplayClock(string monitor,Action render){
   this.monitor=monitor;this.render=render;dispatcher=Dispatcher.CurrentDispatcher;
   lastTick=Stopwatch.GetTimestamp();
   safety=new DispatcherTimer(DispatcherPriority.Normal){Interval=TimeSpan.FromMilliseconds(70)};
   safety.Tick+=delegate{if(!stopped&&Stopwatch.GetTimestamp()-lastTick>Stopwatch.Frequency/18)render();};
   safety.Start();
   new Thread(Loop){IsBackground=true,Name="Luna frame pacing"}.Start();
  }
  void Pulse(){
   Interlocked.Exchange(ref pending,0);if(stopped)return;
   lastTick=Stopwatch.GetTimestamp();render();
  }
  void Loop(){
   var adapter=new OpenAdapter();bool available=false;
   try{
    try{
     adapter.dc=CreateDC("DISPLAY",monitor,null,IntPtr.Zero);
     if(adapter.dc!=IntPtr.Zero)available=D3DKMTOpenAdapterFromHdc(ref adapter)==0;
    }catch{}
    var wait=new Blank{handle=adapter.handle,output=adapter.output};
    while(!stopped&&!dispatcher.HasShutdownStarted){
     long start=Stopwatch.GetTimestamp();
     if(available){
      try{if(D3DKMTWaitForVerticalBlankEvent(ref wait)!=0)available=false;}catch{available=false;}
     }
     if(!available)DwmFlush();
     if(Stopwatch.GetTimestamp()-start<Stopwatch.Frequency/1500)Thread.Sleep(2);
     if(stopped)break;
     if(Interlocked.CompareExchange(ref pending,1,0)==0)
      dispatcher.BeginInvoke(DispatcherPriority.Render,new Action(Pulse));
    }
   }catch{}finally{
    if(adapter.handle!=0)try{D3DKMTCloseAdapter(ref adapter.handle);}catch{}
    if(adapter.dc!=IntPtr.Zero)DeleteDC(adapter.dc);
   }
  }
  public void Dispose(){stopped=true;safety.Stop();}
 }
}

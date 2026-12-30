using System;
using System.Linq;
using System.Diagnostics;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows.Forms;

// Reserves space along the screen edge and checks that Windows really applied it.
sealed class WorkAreas{
 [StructLayout(LayoutKind.Sequential)]struct Data{public int size;public IntPtr hwnd;public uint msg,edge;public Shell.R rect;public IntPtr param;}
 [StructLayout(LayoutKind.Sequential)]struct Info{public int size;public Shell.R bounds,work;public uint flags;}
 delegate bool EachMonitor(IntPtr monitor,IntPtr dc,IntPtr rect,IntPtr data);
 [DllImport("shell32.dll")]static extern UIntPtr SHAppBarMessage(uint message,ref Data data);
 [DllImport("user32.dll")]static extern bool EnumDisplayMonitors(IntPtr dc,IntPtr clip,EachMonitor callback,IntPtr data);
 [DllImport("user32.dll")]static extern bool GetMonitorInfo(IntPtr monitor,ref Info info);
 [DllImport("user32.dll")]static extern IntPtr MonitorFromRect(ref Shell.R r,uint flags);
 [DllImport("shcore.dll")]static extern int GetDpiForMonitor(IntPtr monitor,int type,out uint x,out uint y);

 sealed class Bar:NativeWindow{
  Data data;readonly IntPtr monitor;readonly int limit;readonly WorkAreas owner;public bool Registered;
  public Bar(WorkAreas owner,IntPtr monitor,Shell.R screen,int pixels,int edge){
   this.owner=owner;this.monitor=monitor;
   CreateHandle(new CreateParams{Caption="Luna workspace",Style=unchecked((int)0x80000000),ExStyle=0x8000080,X=screen.l+30,Y=screen.t+30,Width=1,Height=1});
   data=new Data{size=Marshal.SizeOf(typeof(Data)),hwnd=Handle,msg=0x8050,edge=(uint)edge,rect=screen};
   Registered=SHAppBarMessage(0,ref data)!=UIntPtr.Zero;
   if(!Registered)return;
   SHAppBarMessage(2,ref data);
   if(edge==3)data.rect.t=Math.Min(data.rect.b,limit=screen.b-pixels);
   if(edge==1)data.rect.b=Math.Max(data.rect.t,limit=screen.t+pixels);
   if(edge==0)data.rect.r=Math.Max(data.rect.l,limit=screen.l+pixels);
   if(edge==2)data.rect.l=Math.Min(data.rect.r,limit=screen.r-pixels);
   SHAppBarMessage(3,ref data);
  }
  public bool Applied(){
   if(!Registered)return false;
   var info=new Info{size=Marshal.SizeOf(typeof(Info))};if(!GetMonitorInfo(monitor,ref info))return false;
   switch(data.edge){
    case 3:return info.work.b<=limit+1;
    case 1:return info.work.t>=limit-1;
    case 0:return info.work.l>=limit-1;
    default:return info.work.r<=limit+1;
   }
  }
  protected override void WndProc(ref Message m){
   if(m.Msg==0x8050&&m.WParam.ToInt64()==1)owner.Verify();
   base.WndProc(ref m);
  }
  public void Remove(){if(Registered)SHAppBarMessage(1,ref data);DestroyHandle();}
 }

 readonly List<Bar> bars=new List<Bar>();readonly Stopwatch time=Stopwatch.StartNew();
 string applied="";int attempts;long checkAt=-1,retryAt;
 public long NextCheck{get{
  long now=time.ElapsedMilliseconds,next=1000;
  if(checkAt>=0)next=Math.Min(next,checkAt-now);
  if(retryAt>now)next=Math.Min(next,retryAt-now);
  return Math.Max(15,next);
 }}
 public void Verify(){if(bars.Count>0&&checkAt<0)checkAt=time.ElapsedMilliseconds+500;}
 public void Invalidate(string reason){Log.Write("work area will be rebuilt: "+reason);applied="";attempts=0;retryAt=time.ElapsedMilliseconds+300;}
 public void Clear(){foreach(var b in bars)b.Remove();bars.Clear();applied="";checkAt=-1;}

 static List<KeyValuePair<IntPtr,Info>> Monitors(){
  var list=new List<KeyValuePair<IntPtr,Info>>();
  EachMonitor add=delegate(IntPtr m,IntPtr dc,IntPtr rect,IntPtr data){
   var info=new Info{size=Marshal.SizeOf(typeof(Info))};
   if(GetMonitorInfo(m,ref info))list.Add(new KeyValuePair<IntPtr,Info>(m,info));return true;};
  EnumDisplayMonitors(IntPtr.Zero,IntPtr.Zero,add,IntPtr.Zero);GC.KeepAlive(add);
  return list;
 }
 public static bool OnPrimary(Shell.R r){
  var info=new Info{size=Marshal.SizeOf(typeof(Info))};
  return GetMonitorInfo(MonitorFromRect(ref r,2),ref info)&&(info.flags&1)!=0;
 }
 // Height of a visible taskbar on this screen. Zero when it hides itself.
 static int Taskbar(Shell.R screen){
  var state=new Data{size=Marshal.SizeOf(typeof(Data))};
  if((SHAppBarMessage(4,ref state).ToUInt64()&1)!=0)return 0;
  foreach(var h in Shell.Trays()){
   Shell.R r;if(!Shell.IsWindowVisible(h)||!Shell.GetWindowRect(h,out r))continue;
   if(r.l>=screen.l&&r.r<=screen.r&&r.b==screen.b&&r.t>screen.t+(screen.b-screen.t)/2)return screen.b-r.t;
  }
  return 0;
 }

 public void Update(bool enabled,bool replace,bool primary,bool clock,int edge,int height,int elsewhere=0){
  long now=time.ElapsedMilliseconds;
  if(!enabled){if(bars.Count>0)Clear();applied="";attempts=0;return;}
  if(checkAt>=0&&now>=checkAt){
   checkAt=-1;
   if(bars.Any(b=>!b.Applied())){
    attempts++;applied="";
    // Explorer may need a while after a restart. Slow down, then wait for the next system event.
    retryAt=attempts<=7?now+Math.Min(15000,300L<<attempts):long.MaxValue;
    Log.Write("reserved space is missing, attempt "+attempts);
   }else attempts=0;
  }
  if(now<retryAt&&applied=="")return;
  var monitors=Monitors().Where(m=>!primary||(m.Value.flags&1)!=0).ToList();
  string key=replace+"|"+clock+"|"+edge+"|"+height+"|"+elsewhere+"|"+String.Join(";",monitors.Select(m=>{
   var b=m.Value.bounds;return b.l+","+b.t+","+b.r+","+b.b+"@"+Dpi(m.Key)+"+"+(replace?0:Taskbar(b));}));
  if(key==applied)return;
  Clear();
  foreach(var m in monitors){
   var b=m.Value.bounds;int pixels=(int)Math.Round((height+((m.Value.flags&1)!=0?0:elsewhere))*Dpi(m.Key)/96.0),tray=replace?0:Taskbar(b);
   bars.Add(new Bar(this,m.Key,b,pixels+(edge==3?tray:0),edge));
   if(edge!=3&&clock)bars.Add(new Bar(this,m.Key,b,pixels+tray,3));
  }
  applied=key;checkAt=now+700;
 }
 static uint Dpi(IntPtr monitor){uint x,y;try{if(GetDpiForMonitor(monitor,0,out x,out y)==0&&x>0)return x;}catch{}return 96;}
}

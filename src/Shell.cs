using System;
using System.IO;
using System.Xml;
using System.Linq;
using System.Text;
using System.Threading;
using System.Diagnostics;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows.Forms;

// LunaShell: hides the Windows taskbar, reserves space for the dock and gives both back
// whenever the dock exits, stops responding or the user asks for it.
static class Shell{
 [StructLayout(LayoutKind.Sequential)]public struct R{public int l,t,r,b;}
 [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern IntPtr FindWindowEx(IntPtr parent,IntPtr after,string name,string title);
 [DllImport("user32.dll")]public static extern bool IsWindowVisible(IntPtr h);
 [DllImport("user32.dll")]static extern bool ShowWindowAsync(IntPtr h,int mode);
 [DllImport("user32.dll")]public static extern bool GetWindowRect(IntPtr h,out R r);
 [DllImport("user32.dll")]static extern uint GetWindowThreadProcessId(IntPtr h,out int pid);
 [DllImport("user32.dll")]static extern bool SetProcessDpiAwarenessContext(IntPtr context);

#if TEST
 // The test build works on stand-in windows and never touches the real taskbar.
 static readonly string[] Classes={"LunaTestTray"+Paths.Tag};
 static bool Owner(int pid){return true;}
#else
 static readonly string[] Classes={"Shell_TrayWnd","Shell_SecondaryTrayWnd"};
 static readonly Dictionary<int,bool> owners=new Dictionary<int,bool>();
 static bool Owner(int pid){
  bool known;if(owners.TryGetValue(pid,out known))return known;
  try{using(var p=Process.GetProcessById(pid))known=p.ProcessName.Equals("explorer",StringComparison.OrdinalIgnoreCase);}catch{return false;}
  owners[pid]=known;return known;
 }
#endif
 public static void Forget(){
#if !TEST
  owners.Clear();
#endif
 }
 public static List<IntPtr> Trays(){
  var list=new List<IntPtr>();
  foreach(var cls in Classes){
   IntPtr h=IntPtr.Zero;
   while((h=FindWindowEx(IntPtr.Zero,h,cls,null))!=IntPtr.Zero){
    int pid;GetWindowThreadProcessId(h,out pid);
    if(Owner(pid))list.Add(h);
   }
  }
  return list;
 }
 public static int ProcessOf(IntPtr h){int pid;GetWindowThreadProcessId(h,out pid);return pid;}
 public static void Hide(IntPtr h){ShowWindowAsync(h,0);}
 public static void Reveal(IntPtr h){ShowWindowAsync(h,4);}

 // Shows every taskbar and waits for confirmation from Windows.
 public static bool Restore(int patience){
  var time=Stopwatch.StartNew();
  while(true){
   var hidden=Trays().Where(h=>!IsWindowVisible(h)).ToList();
   if(hidden.Count==0)return true;
   if(time.ElapsedMilliseconds>patience)return false;
   foreach(var h in hidden)Reveal(h);
   Thread.Sleep(60);
  }
 }

 static bool DockRuns(){
  foreach(var p in Process.GetProcessesByName("LunaDock"))using(p)try{if(String.Equals(p.MainModule.FileName,Paths.Root+"LunaDock.exe",StringComparison.OrdinalIgnoreCase)&&Paths.Tag=="")return true;}catch{}
  return false;}
 // Works without the dock and without a responding guard.
 static int RestoreCommand(){
  File.WriteAllText(Paths.SafeMarker,DateTime.Now.ToString("s"));
  Log.Write("restore command");
  EventWaitHandle safe;
  if(EventWaitHandle.TryOpenExisting(Paths.Kernel("LunaSafe"),out safe))using(safe){
   safe.Set();
   var time=Stopwatch.StartNew();
   while(time.ElapsedMilliseconds<2500){
    if(Trays().All(IsWindowVisible)){
     Thread.Sleep(400);
     if(Trays().All(IsWindowVisible))return 0;
    }
    Thread.Sleep(80);
   }
   // The guard did not react, so it can no longer be trusted with the taskbar.
   Log.Write("guard did not answer, stopping it");
   using(var self=Process.GetCurrentProcess()){
    foreach(var p in Process.GetProcessesByName(self.ProcessName))using(p){
     try{if(p.Id!=self.Id&&String.Equals(p.MainModule.FileName,self.MainModule.FileName,StringComparison.OrdinalIgnoreCase)){p.Kill();p.WaitForExit(1000);}}catch{}
    }
   }
  }
  bool done=Restore(3000);
  if(done)try{File.Delete(Guard.StateFile);}catch{}
  // The icons belong to a running dock as long as it shows its stacks.
  if(!DockRuns())DeskIcons.GiveBack();
  Log.Write(done?"taskbar restored":"taskbar is still hidden");
  return done?0:1;
 }

 [STAThread]static int Main(string[] args){
  Log.Name="shell";
  try{SetProcessDpiAwarenessContext(new IntPtr(-4));}catch{}
  if(args.Contains("--restore"))return RestoreCommand();
  int pid;if(args.Length<2||args[1]!="watch"||!int.TryParse(args[0],out pid))return 2;
  try{
   using(var parent=Process.GetProcessById(pid)){
#if !TEST
    if(!String.Equals(parent.MainModule.FileName,Paths.Root+"LunaDock.exe",StringComparison.OrdinalIgnoreCase))return 2;
#endif
    using(var guard=new Guard(parent))guard.Run();
   }
   return 0;
  }catch(Exception ex){Log.Write("guard failed: "+ex);Restore(3000);return 1;}
 }
}

sealed class Guard:IDisposable{
 public static readonly string StateFile=Paths.Data+"taskbar-hidden";
#if TEST
 const int HangLimit=2000,HealthyAgain=1000,Grace=1500,StartLimit=4000;
#else
 const int HangLimit=8000,HealthyAgain=3000,Grace=10000,StartLimit=25000;
#endif
 const int HangsBeforeSafe=3;
 [StructLayout(LayoutKind.Sequential)]struct Msg{public IntPtr h;public uint m;public IntPtr w,l;public uint t;public int x,y;}
 [DllImport("user32.dll")]static extern uint MsgWaitForMultipleObjectsEx(uint n,IntPtr[] handles,uint ms,uint mask,uint flags);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern uint RegisterWindowMessage(string name);
 [DllImport("user32.dll")]static extern bool RegisterHotKey(IntPtr h,int id,uint mods,uint key);
 [DllImport("user32.dll")]static extern bool UnregisterHotKey(IntPtr h,int id);
 delegate void WinEvent(IntPtr hook,uint code,IntPtr h,int id,int child,uint tid,uint time);
 [DllImport("user32.dll")]static extern IntPtr SetWinEventHook(uint lo,uint hi,IntPtr module,WinEvent callback,uint pid,uint tid,uint flags);
 [DllImport("user32.dll")]static extern bool UnhookWinEvent(IntPtr hook);

 // Receives broadcasts from Explorer, display changes and the recovery hotkey.
 sealed class Ears:NativeWindow{
  readonly Guard guard;readonly uint created=RegisterWindowMessage("TaskbarCreated");
  public Ears(Guard g){guard=g;CreateHandle(new CreateParams{Caption="Luna guard",Style=unchecked((int)0x80000000),ExStyle=0x8000080,X=-32000,Y=-32000,Width=1,Height=1});}
  protected override void WndProc(ref Message m){
   if(m.Msg==created&&created!=0)guard.ExplorerStarted();
   else if(m.Msg==0x7E||m.Msg==0x2E0)guard.areas.Invalidate("display change");
   else if(m.Msg==0x1A&&m.WParam.ToInt64()==0x2F)guard.areas.Verify();
   else if(m.Msg==0x312)guard.Toggle();
   base.WndProc(ref m);
  }
 }

 readonly Process parent;readonly Pulse pulse;readonly Ears ears;readonly WorkAreas areas;
 readonly EventWaitHandle stop,reload,safeRequest;readonly Mutex single;bool owns;
 readonly WinEvent shown;IntPtr hook;int hooked;
 bool replace,reserve=true,primary,clock=true,labels,safe,hung,hiding;int size=52,inset=10,edge=3,other=100;
 int lastBeat;long stale,healthy,lastTime;readonly List<long> hangs=new List<long>();
 readonly Stopwatch time=Stopwatch.StartNew();

 public Guard(Process dock){
  parent=dock;
  single=new Mutex(false,Paths.Kernel("LunaGuard"));
  // A previous guard may still be giving the taskbar back.
  try{owns=single.WaitOne(5000);}catch(AbandonedMutexException){owns=true;}
  if(!owns)throw new InvalidOperationException("another guard is still running");
  pulse=new Pulse(parent.Id,true);
  stop=new EventWaitHandle(false,EventResetMode.ManualReset,@"Local\LunaStop"+parent.Id);
  reload=new EventWaitHandle(false,EventResetMode.AutoReset,@"Local\LunaReload"+parent.Id);
  safeRequest=new EventWaitHandle(false,EventResetMode.AutoReset,Paths.Kernel("LunaSafe"));
  hiding=File.Exists(StateFile);
  if(hiding)Log.Write("previous session left the taskbar hidden");
  areas=new WorkAreas();shown=TrayShown;ears=new Ears(this);
#if !TEST
  if(!RegisterHotKey(ears.Handle,1,0x4007,(uint)Keys.L))Log.Write("recovery hotkey is taken by another program");
#endif
 }

 public void Run(){
  Load();lastBeat=pulse.Beat;lastTime=time.ElapsedMilliseconds;
  Log.Write("guard started, replace="+replace+" reserve="+reserve+" safe="+safe);
  var handles=new[]{parent.Handle,stop.SafeWaitHandle.DangerousGetHandle(),reload.SafeWaitHandle.DangerousGetHandle(),safeRequest.SafeWaitHandle.DangerousGetHandle()};
  try{
   while(true){
    Watch();Apply();
    uint wait=(uint)Math.Min(1000,areas.NextCheck);
    uint hit=MsgWaitForMultipleObjectsEx((uint)handles.Length,handles,wait,0x4FF,4);
    if(hit==0){Log.Write("dock exited, code "+ExitCode());fallen=Fell();break;}
    if(hit==1){Log.Write("dock asked to stop");break;}
    if(hit==2)Load();
    if(hit==3)EnterSafe("restore command");
    if(hit==0xFFFFFFFF)throw new System.ComponentModel.Win32Exception();
    Application.DoEvents();
   }
  }finally{
   areas.Clear();
   if(hiding)GiveBack();
   DeskIcons.GiveBack();
   if(fallen)Again();
  }
 }
 bool fallen;
 // Only a fall counts: 3 is an error the dock reported itself, large numbers are crashes of Windows' kind.
 // A dock that the user closed or ended (0, 1, -1) stays closed, and so does one that is being updated.
 bool Fell(){try{int code=parent.ExitCode;return code==3||code<-1000;}catch{return false;}}
 // At most two starts in ten minutes, so a dock that cannot run does not come back endlessly.
 void Again(){
  try{
   string file=Paths.Data+"restarts";var now=DateTime.UtcNow;var recent=File.Exists(file)?File.ReadAllLines(file).Select(l=>{DateTime t;return DateTime.TryParse(l,null,System.Globalization.DateTimeStyles.RoundtripKind,out t)?t:DateTime.MinValue;}).Where(t=>(now-t).TotalMinutes<10).ToList():new List<DateTime>();
   if(recent.Count>=2){Log.Write("the dock keeps falling, it is not started again");return;}
   recent.Add(now);File.WriteAllLines(file,recent.Select(t=>t.ToString("o")));Log.Write("starting the dock again");
#if TEST
   File.WriteAllText(Paths.Data+"again",recent.Count.ToString());
#else
   Process.Start(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"explorer.exe"),"\""+Paths.Root+"LunaDock.exe\"");
#endif
  }catch(Exception ex){Log.Write("the dock was not started again: "+ex.GetType().Name);}}
 string ExitCode(){try{return parent.ExitCode.ToString();}catch{return "unknown";}}

 // Counts only time in which this process was running, so sleep never looks like a hang.
 void Watch(){
  long now=time.ElapsedMilliseconds,step=now-lastTime;lastTime=now;
  if(!pulse.Ready){
   // A dock that never finishes starting must not keep the taskbar hidden either.
   stale+=Math.Min(step,1500);
   if(!hung&&stale>=StartLimit){hung=true;healthy=0;Log.Write("dock did not finish starting");}
   lastBeat=pulse.Beat;return;
  }
  if(step>3000){stale=-Grace;lastBeat=pulse.Beat;return;}
  int beat=pulse.Beat;
  if(beat!=lastBeat){lastBeat=beat;stale=0;healthy+=step;}
  else{stale+=step;if(stale>1500)healthy=0;}
  if(!hung&&stale>=HangLimit){
   hung=true;healthy=0;hangs.RemoveAll(t=>now-t>600000);hangs.Add(now);
   Log.Write("dock is not responding ("+hangs.Count+")");
   if(hangs.Count>=HangsBeforeSafe)EnterSafe("repeated hangs");
  }else if(hung&&healthy>=HealthyAgain){hung=false;Log.Write("dock responds again");}
 }

 void Apply(){
  bool active=pulse.Ready&&!safe&&!hung;
  if(active&&replace){
   foreach(var h in Shell.Trays()){
    Shell.R r;if(!Shell.GetWindowRect(h,out r))continue;
    bool hide=!primary||WorkAreas.OnPrimary(r);
    if(Shell.IsWindowVisible(h)!=hide)continue;
    if(!hide){Shell.Reveal(h);continue;}
    if(!hiding||!File.Exists(StateFile)){File.WriteAllText(StateFile,parent.Id.ToString());hiding=true;}
    Shell.Hide(h);
   }
   hiding=true;Listen();
  }else if(hiding&&(pulse.Ready||safe||hung||!replace)){
   areas.Clear();GiveBack();
  }
  pulse.Mode=safe?Pulse.Safe:hung?Pulse.Suspended:active&&replace?Pulse.Replacing:Pulse.Normal;
  areas.Update(active&&reserve,replace,primary,clock,edge,size+inset+32+(labels&&(edge==1||edge==3)?14:0),(int)Math.Round(size*(Math.Max(50,Math.Min(150,other))/100.0-1)));
 }
 void GiveBack(){
  bool done=Shell.Restore(2500);
  hiding=!done;
  if(done)try{File.Delete(StateFile);}catch{}
  Log.Write(done?"taskbar restored":"taskbar did not come back yet");
 }

 // Explorer sometimes shows the taskbar by itself. Hide it at once instead of polling for it.
 void Listen(){
  var trays=Shell.Trays();if(trays.Count==0)return;
  int pid=Shell.ProcessOf(trays[0]);if(pid==hooked)return;
  if(hook!=IntPtr.Zero)UnhookWinEvent(hook);
  hook=SetWinEventHook(0x8002,0x8002,IntPtr.Zero,shown,(uint)pid,0,0);hooked=pid;
 }
 void TrayShown(IntPtr hk,uint code,IntPtr h,int id,int child,uint tid,uint t){
  if(id==0&&h!=IntPtr.Zero&&Shell.Trays().Contains(h))Apply();
 }
 void ExplorerStarted(){
  Log.Write("Explorer restarted");Shell.Forget();hooked=0;areas.Invalidate("Explorer restart");
 }
 void EnterSafe(string reason){
  if(safe)return;
  safe=true;Log.Write("safe mode: "+reason);
  try{File.WriteAllText(Paths.SafeMarker,DateTime.Now.ToString("s"));}catch{}
 }
 public void Toggle(){
  if(!safe){EnterSafe("hotkey");return;}
  safe=false;hangs.Clear();try{File.Delete(Paths.SafeMarker);}catch{}
  Log.Write("safe mode left by hotkey");
 }

 void Load(){
  safe=File.Exists(Paths.SafeMarker);
  var x=new XmlDocument{XmlResolver=null};
  try{
   using(var input=File.Open(Paths.Data+"style.xml",FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete))x.Load(input);
  }catch(Exception ex){Log.Write("settings not read, keeping the current ones: "+ex.GetType().Name);return;}
  replace=Flag(x,"Replace",false);reserve=Flag(x,"Reserve",true);primary=Flag(x,"Primary",false);clock=Flag(x,"Clock",true);
  size=Number(x,"Size",52);inset=Number(x,"Inset",10);labels=Flag(x,"Labels",false);other=Number(x,"OtherSize",100);
  edge=new[]{3,1,0,2}[Math.Max(0,Math.Min(3,Number(x,"Edge",0)))];
 }
 static int Number(XmlDocument x,string key,int def){int n;var v=x.SelectSingleNode("/Options/"+key);return v!=null&&int.TryParse(v.InnerText,out n)?n:def;}
 static bool Flag(XmlDocument x,string key,bool def){var v=x.SelectSingleNode("/Options/"+key);return v==null?def:v.InnerText=="true";}

 public void Dispose(){
  if(hook!=IntPtr.Zero)UnhookWinEvent(hook);
  UnregisterHotKey(ears.Handle,1);ears.DestroyHandle();
  pulse.Dispose();stop.Dispose();reload.Dispose();safeRequest.Dispose();
  if(owns)single.ReleaseMutex();single.Dispose();
 }
}

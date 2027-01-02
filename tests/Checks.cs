using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Diagnostics;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows;
using Key=System.Windows.Input.Key;
using Keyboard=System.Windows.Input.Keyboard;
using KeyEventArgs=System.Windows.Input.KeyEventArgs;
using System.Windows.Interop;
using System.Windows.Threading;
using System.Windows.Media.Imaging;
using Forms=System.Windows.Forms;

// Checks.exe guard1|guard2|guard3|guard4|profile|toasts|sound|monitors|windows|media|extras|apps|agents|shelf|stacks|update|fresh|looks|keys|aim|gaps|motion|more|endure|dock --profile <empty folder>
// Everything runs in a separate profile. The guard works on stand-in windows, not on the real taskbar.
class Checks{
 static int failed;
 public static void Is(bool ok,string what){Console.WriteLine((ok?"ok    ":"FAIL  ")+what);if(!ok)failed++;}
 [STAThread]static int Main(string[] args){
  Log.Name="checks";Console.OutputEncoding=System.Text.Encoding.UTF8;
  try{
   if(args[0]=="fakedock")return FakeDock(args);
   if(args[0].StartsWith("guard"))GuardChecks(args[0]);
   if(args[0]=="profile")ProfileChecks();
   if(args[0]=="window")return FakeWindow(args);
   if(args[0]=="sound")Luna.SoundChecks();
   if(args[0]=="monitors")Luna.MonitorChecks();
   if(args[0]=="windows")Luna.WindowChecks();
   if(args[0]=="media")Luna.MediaChecks();
   if(args[0]=="agents")Luna.AgentChecks();
   if(args[0]=="stacks")Luna.StackChecks();
   if(args[0]=="shelf")Luna.ShelfChecks();
   if(args[0]=="extras")Luna.ExtraChecks();
   if(args[0]=="apps")Luna.AppChecks();
   if(args[0]=="update")Luna.UpdateChecks(args.Contains("--online"));
   if(args[0]=="fresh")Luna.FreshChecks();
   if(args[0]=="looks")Luna.LookChecks();
   if(args[0]=="motion")Luna.MotionChecks();
   if(args[0]=="more")Luna.MoreChecks();
   if(args[0]=="keys")Luna.KeyChecks();
   if(args[0]=="aim")Luna.AimChecks();
   if(args[0]=="gaps")Luna.GapChecks();
   if(args[0]=="endure")Luna.EndureChecks();
   if(args[0]=="toasts")Luna.ToastChecks();
   if(args[0]=="dock")Luna.DockChecks();
  }catch(Exception ex){Console.WriteLine("FAIL  "+ex);failed++;}
  Console.WriteLine(failed==0?"PASSED":"FAILED "+failed);return failed;
 }
 // ---------------------------------------------------------------- guard
 public static IntPtr Toast(int x,int y,int w,int h){return Tray.Window("LunaTestToast",x,y,w,h);}
 sealed class Tray:Forms.NativeWindow{
  delegate IntPtr Proc(IntPtr h,uint m,IntPtr w,IntPtr l);
  [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]struct Class{public uint style;public Proc proc;public int a,b;public IntPtr module,icon,cursor,brush;public string menu,name;}
  [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern ushort RegisterClass(ref Class c);
  [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern IntPtr CreateWindowEx(int ex,string cls,string title,int style,int x,int y,int w,int h,IntPtr parent,IntPtr menu,IntPtr module,IntPtr param);
  [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern IntPtr DefWindowProc(IntPtr h,uint m,IntPtr w,IntPtr l);
  static readonly Proc proc=DefWindowProc;static bool registered;
  [DllImport("user32.dll")]static extern bool SetLayeredWindowAttributes(IntPtr h,uint key,byte alpha,uint flags);
  public static IntPtr Window(string cls,int x,int y,int w,int h){
   var c=new Class{proc=proc,name=cls};RegisterClass(ref c);
   var made=CreateWindowEx(0x80800A8,cls,"",unchecked((int)0x80000000),x,y,w,h,IntPtr.Zero,IntPtr.Zero,IntPtr.Zero,IntPtr.Zero);SetLayeredWindowAttributes(made,0,0,2);return made;}
  public static IntPtr Create(int x){
   if(!registered){var c=new Class{proc=proc,name="LunaTestTray"+Paths.Tag};RegisterClass(ref c);registered=true;}
   return CreateWindowEx(0x8000080,"LunaTestTray"+Paths.Tag,"",unchecked((int)0x90000000),x,-3000,300,40,IntPtr.Zero,IntPtr.Zero,IntPtr.Zero,IntPtr.Zero);}
 }
 [DllImport("user32.dll")]static extern bool IsWindowVisible(IntPtr h);
 [DllImport("user32.dll")]static extern bool ShowWindowAsync(IntPtr h,int n);
 [DllImport("ntdll.dll")]static extern int NtSuspendProcess(IntPtr p);
 [DllImport("ntdll.dll")]static extern int NtResumeProcess(IntPtr p);
 static readonly List<IntPtr> trays=new List<IntPtr>();
 static bool Shown{get{return trays.All(IsWindowVisible);}}
 static bool Hidden{get{return trays.All(h=>!IsWindowVisible(h));}}
 static long Until(Func<bool> test,int ms){
  var t=Stopwatch.StartNew();while(t.ElapsedMilliseconds<ms){Forms.Application.DoEvents();if(test())return t.ElapsedMilliseconds;Thread.Sleep(2);}return -1;}
 static bool Stays(Func<bool> test,int ms){return Until(()=>!test(),ms)<0;}
 static Process Run(string file,string arguments){
  return Process.Start(new ProcessStartInfo(Paths.Root+file,arguments+Paths.ProfileArgument){UseShellExecute=false,CreateNoWindow=true});}
 // An invisible ordinary window of another program.
 sealed class Ghost:Forms.Form{protected override bool ShowWithoutActivation{get{return true;}}
  public bool Calm;protected override Forms.CreateParams CreateParams{get{var p=base.CreateParams;if(Calm)p.ExStyle|=0x8040000;return p;}}}
 [StructLayout(LayoutKind.Sequential)]struct FlashInfo{public int size;public IntPtr h;public uint flags,count,timeout;}
 [DllImport("user32.dll")]static extern bool FlashWindowEx(ref FlashInfo i);
 static int FakeWindow(string[] a){
  int left=int.Parse(a[1]),top=int.Parse(a[2]);bool plain=a[3]=="full";
  if(a[3]=="args"){File.WriteAllLines(AppDomain.CurrentDomain.BaseDirectory+"args.txt",a.Skip(4));return 0;}
  var f=new Ghost{Calm=a[3]=="off"||a[3]=="ask"||a[3]=="flash",Text="Luna test window",Opacity=0,StartPosition=Forms.FormStartPosition.Manual,Bounds=new System.Drawing.Rectangle(left,top,900,600)};
  if(plain){f.FormBorderStyle=Forms.FormBorderStyle.None;f.Bounds=Forms.Screen.FromPoint(new System.Drawing.Point(left+5,top+5)).Bounds;}
  if(a[3]=="max")f.WindowState=Forms.FormWindowState.Maximized;
  if(a[3]=="min")f.WindowState=Forms.FormWindowState.Minimized;
  if(a[3]=="off"){f.Opacity=1;f.Text="Документ "+a[4]+" · Luna";f.BackColor=System.Drawing.Color.FromArgb(70+40*int.Parse(a[4]),110,200-30*int.Parse(a[4]));}
  // Asks a question before closing, like an editor with unsaved work.
  if(a[3]=="ask")f.FormClosing+=(o,e)=>{e.Cancel=true;var q=new Ghost{Calm=true,Opacity=0,Text="Save?"};var t=new Forms.Timer{Interval=1300};t.Tick+=delegate{t.Stop();q.Close();};t.Start();q.ShowDialog(f);};
  if(a[3]=="flash"){var t=new Forms.Timer{Interval=1200};t.Tick+=delegate{t.Stop();var i=new FlashInfo{size=Marshal.SizeOf(typeof(FlashInfo)),h=f.Handle,flags=2,count=3};FlashWindowEx(ref i);};t.Start();}
  // Restores its own position after it appears, as some programs do.
  if(a[3]=="stubborn")f.Shown+=delegate{var t=new Forms.Timer{Interval=200};t.Tick+=delegate{t.Stop();f.Location=new System.Drawing.Point(left,top);};t.Start();};
  var end=new Forms.Timer{Interval=9000};end.Tick+=delegate{f.Close();};end.Start();Forms.Application.Run(f);return 0;
 }
 // A dock without windows: only the heartbeat that the guard listens to.
 static int FakeDock(string[] a){
  // Starts its guard in the same way as the real dock.
  if(a.Contains("guarded"))Detach.Start(Paths.Root+"LunaShell.exe",Process.GetCurrentProcess().Id+" watch"+Paths.ProfileArgument);
  int fall=Array.IndexOf(a,"fall");
  using(var pulse=new Pulse(Process.GetCurrentProcess().Id,true)){
   Thread.Sleep(700);pulse.Ready=true;
   for(int i=1;i<1200;i++){pulse.Beat=i;Thread.Sleep(100);if(fall>0&&i==8)return int.Parse(a[fall+1]);}
  }
  return 0;
 }
 static void Options(bool replace){new Options{Replace=replace,Reserve=false}.Store(Paths.Data);}
 static Process dock,guard;
 static void Start(){dock=Run("Checks.exe","fakedock");guard=Run("LunaShell.exe",dock.Id+" watch");}
 static void End(){try{dock.Kill();}catch{}guard.WaitForExit(6000);}
 static void GuardChecks(string part){
  trays.Add(Tray.Create(0));trays.Add(Tray.Create(400));
  string marker=Paths.SafeMarker,state=Paths.Data+"taskbar-hidden";
  Options(true);File.Delete(marker);File.Delete(state);long ms;
  if(part=="guard1"){
  Start();
  Is(Stays(()=>Shown,450),"taskbar stays until the dock is ready");
  Is(Until(()=>Hidden,3000)>=0,"taskbar is hidden once the dock is ready");
  Is(File.Exists(state),"hidden state is recorded on disk");
  long worst=0;for(int i=0;i<5;i++){ShowWindowAsync(trays[0],4);Until(()=>IsWindowVisible(trays[0]),500);worst=Math.Max(worst,Until(()=>Hidden,3000));Thread.Sleep(60);}
  Is(worst<200,"taskbar shown by Windows is hidden again, worst "+worst+" ms");
  NtSuspendProcess(dock.Handle);
  ms=Until(()=>Shown,8000);Is(ms>=0,"dock hangs: taskbar is back after "+ms+" ms (limit 2000 in tests, 8000 in the product)");
  Is(Stays(()=>Shown,1500),"taskbar stays while the dock hangs");
  NtResumeProcess(dock.Handle);
  Is(Until(()=>Hidden,6000)>=0,"dock responds again: replacement continues");
  File.WriteAllText(Paths.Data+"icons-state","off");File.WriteAllText(DeskIcons.Marker,"");
  dock.Kill();ms=Until(()=>Shown,4000);Is(ms>=0,"dock is killed: taskbar is back after "+ms+" ms");
  guard.WaitForExit(4000);Is(File.ReadAllText(Paths.Data+"icons-state")=="on"&&!File.Exists(DeskIcons.Marker),"and so are the icons of the desktop");Is(guard.HasExited&&!File.Exists(state),"guard ends and clears the record");
  }
  if(part=="guard4"){
  string again=Paths.Data+"again",notes=Paths.Data+"restarts";File.Delete(again);File.Delete(notes);
  // Sleep: both processes stand still for longer than a hang may last, the dock wakes up last.
  Start();Until(()=>Hidden,5000);string log=Paths.Data+"shell.log";int known=File.ReadAllLines(log).Count(l=>l.Contains("not responding"));
  NtSuspendProcess(dock.Handle);NtSuspendProcess(guard.Handle);Thread.Sleep(5000);NtResumeProcess(guard.Handle);Thread.Sleep(600);NtResumeProcess(dock.Handle);
  Is(Stays(()=>Hidden,2500)&&File.ReadAllLines(log).Count(l=>l.Contains("not responding"))==known,"five seconds of sleep are not taken for a hang");End();
  // The whole family of processes is ended at once, as Task Manager does it
  dock=Run("Checks.exe","fakedock guarded");Is(Until(()=>Hidden,6000)>=0,"a guard started by the dock works");var kin=Process.GetProcessesByName("LunaShell").Where(p=>{try{return p.MainModule.FileName.Equals(Paths.Root+"LunaShell.exe",StringComparison.OrdinalIgnoreCase);}catch{return false;}}).ToList();
  using(var k=Process.Start(new ProcessStartInfo("taskkill.exe","/T /F /PID "+dock.Id){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true}))k.WaitForExit(5000);
  ms=Until(()=>Shown,4000);Is(kin.Count==1&&ms>=0,"the dock is ended with all its children: the guard lives and the taskbar is back after "+ms+" ms");foreach(var p in kin)p.WaitForExit(4000);Is(!File.Exists(again),"a dock ended by the user is not started again");
  // Falls
  foreach(int code in new[]{0,1,-1}){dock=Run("Checks.exe","fakedock fall "+code);guard=Run("LunaShell.exe",dock.Id+" watch");guard.WaitForExit(9000);}Is(Shown&&!File.Exists(again),"nor one that was closed");
  for(int i=1;i<=3;i++){dock=Run("Checks.exe","fakedock fall "+(i==2?"-1073741819":"3"));guard=Run("LunaShell.exe",dock.Id+" watch");guard.WaitForExit(9000);string got=File.Exists(again)?File.ReadAllText(again):"";File.Delete(again);Is(Shown&&got==(i<3?i.ToString():""),i<3?"fall "+i+": the taskbar is back and the dock is started again":"after the third fall in ten minutes it stays down");}
  File.Delete(notes);
  }
  if(part=="guard2"){

  Start();Until(()=>Hidden,5000);guard.Kill();guard.WaitForExit(2000);
  Is(Hidden&&File.Exists(state),"guard is killed: taskbar left hidden, record kept");
  Options(false);guard=Run("LunaShell.exe",dock.Id+" watch");
  Is(Until(()=>Shown,5000)>=0&&Stays(()=>Shown,500),"next guard repairs the leftover state");
  End();

  Options(true);Start();Until(()=>Hidden,5000);
  using(var r=Run("LunaShell.exe","--restore")){ms=Until(()=>Shown,4000);r.WaitForExit(6000);Is(ms>=0&&r.ExitCode==0,"restore command works in "+ms+" ms");}
  Is(Stays(()=>Shown,2000),"guard does not hide the taskbar again");
  Is(File.Exists(marker)&&!guard.HasExited,"safe mode is remembered, guard is alive");
  End();
  Start();Is(Stays(()=>Shown,3000),"safe mode survives a restart");
  File.Delete(marker);using(var e=EventWaitHandle.OpenExisting(@"Local\LunaReload"+dock.Id))e.Set();
  Is(Until(()=>Hidden,3000)>=0,"replacement starts again after an explicit request");

  End();}
  if(part=="guard3"){
  Start();Until(()=>Hidden,5000);NtSuspendProcess(guard.Handle);NtSuspendProcess(dock.Handle);
  using(var r=Run("LunaShell.exe","--restore")){ms=Until(()=>Shown,9000);r.WaitForExit(9000);Is(ms>=0&&r.ExitCode==0,"both processes hang: restore command works in "+ms+" ms");}
  Is(Stays(()=>Shown,700),"taskbar stays");End();

  File.Delete(marker);Start();
  for(int i=0;i<3;i++){Until(()=>Hidden,8000);NtSuspendProcess(dock.Handle);Until(()=>Shown,8000);NtResumeProcess(dock.Handle);}
  Is(Until(()=>File.Exists(marker),3000)>=0&&Stays(()=>Shown,2500),"three hangs in a row lead to safe mode");
  End();File.Delete(marker);
  }
 }
 // ---------------------------------------------------------------- profile
 static string Link(string file){dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));dynamic l=shell.CreateShortcut(file);return l.TargetPath+"|"+l.Arguments+"|"+l.WorkingDirectory+"|"+l.IconLocation;}
 static void ProfileChecks(){
  // The folder of the test build holds a copy of the 1.x list whose shortcuts point to a temporary folder.
  string temp=Paths.Data+@"source\";Directory.CreateDirectory(temp);
  var source=File.ReadAllLines(Paths.Root+"pins-installed.tsv").Where(l=>l.Length>0).Select(l=>l.Split('\t')).ToList();
  var links=new Dictionary<string,string>();
  foreach(var p in source)if(p[1].EndsWith(".lnk")){string to=temp+Path.GetFileName(p[1]);File.Copy(p[1],to,true);links[p[0]]=Link(to);p[1]=p[2]=to;}
  File.WriteAllLines(Paths.Root+"pins.tsv",source.Select(p=>String.Join("\t",p)));
  File.WriteAllText(Paths.Root+"style.xml",File.ReadAllText(Paths.Root+"style-installed.xml"));
  var opt=Profile.LoadOptions();var pins=Profile.LoadPins();
  Is(opt.Size==47&&opt.Replace&&!opt.GenieEffect&&opt.Opacity==20,"look and behaviour of 1.x imported");
  Is(pins.Count==source.Count&&pins.Select(p=>p[0]).SequenceEqual(source.Select(p=>p[0])),pins.Count+" pins imported in the same order");
  Is(pins.Select(p=>p[3]).SequenceEqual(source.Select(p=>p[3])),"process names kept");
  Is(links.All(l=>{var p=pins.First(x=>x[0]==l.Key);return p[1].StartsWith(Paths.Data+"Shortcuts")&&Link(p[1])==l.Value;}),links.Count+" own shortcuts have the same target, arguments, folder and icon");
  Is(!File.ReadAllText(Paths.Data+"pins.tsv").Contains(Paths.Data+"Shortcuts"),"stored paths do not depend on the profile location");
  Directory.Delete(temp,true);
  var again=Profile.LoadPins();
  Is(again.Where(p=>p[1].EndsWith(".lnk")).All(p=>File.Exists(p[1])),"originals deleted: every shortcut still works");

  string file=Paths.Data+"pins.tsv";var full=File.ReadAllBytes(file);
  Profile.SavePins(again);
  File.WriteAllBytes(file,full.Take(full.Length/2).ToArray());
  Is(Profile.LoadPins().Count==source.Count,"half written list: last good copy is used");
  Is(Profile.LoadPins().Count==source.Count&&File.ReadAllBytes(file).Length==full.Length,"and the main list is repaired");
  File.WriteAllText(file,"");Is(Profile.LoadPins().Count==source.Count,"empty file is recognised as damage");
  File.WriteAllText(Paths.Data+"pins.tmp","rubbish");Is(Profile.LoadPins().Count==source.Count,"interrupted save is ignored");
  Profile.SavePins(new List<string[]>());Is(Profile.LoadPins().Count==0,"a list emptied by the user stays empty");
  Profile.SavePins(again);

  opt.Size=61;opt.Store(Paths.Data);opt.Size=62;opt.Store(Paths.Data);
  File.WriteAllText(Paths.Data+"style.xml","<Options><Size>6");
  Is(global::Options.Load(Paths.Data).Size==61,"damaged settings: last good copy is used");
  opt.Size=47;opt.Store(Paths.Data);
  Is(global::Options.Load(Paths.Data).Size==47,"damaged file never replaces the good copy");File.WriteAllText(Paths.Data+"style.xml","x");
  Is(global::Options.Load(Paths.Data).Size==61,"good copy survived the damaged one");opt.Store(Paths.Data);

  var chat=source.First(p=>p[3]=="ChatGPT")[2];string stale=System.Text.RegularExpressions.Regex.Replace(chat,@"_\d+\.\d+\.\d+\.\d+_","_1.0.0.0_");
  Is(stale!=chat&&!File.Exists(stale)&&Profile.CurrentPackagePath(stale).Equals(chat,StringComparison.OrdinalIgnoreCase)&&File.Exists(chat),"icon of a Store app is found after its version changes");
 }
}
partial class Luna{
 static void Save(FrameworkElement e,string name){
  e.Measure(new Size(760,900));e.Arrange(new Rect(e.DesiredSize));e.UpdateLayout();
  var image=new System.Windows.Media.Imaging.RenderTargetBitmap((int)e.ActualWidth,(int)e.ActualHeight,96,96,System.Windows.Media.PixelFormats.Pbgra32);image.Render(e);
  var png=new System.Windows.Media.Imaging.PngBitmapEncoder();png.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(image));using(var f=File.Create(Paths.Data+name))png.Save(f);}
 public static void SoundChecks(){
  new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};testing=true;opt=Profile.LoadOptions();pins=Profile.LoadPins();opt.Hide=0;
  int raised=0;Sound.Changed+=delegate{raised++;foreach(var b in bars)b.status.SoundChanged();};
  Sound.Start();Sound.Update(true);Sound.Drain();Wait(150);var s=Sound.Now;
  Checks.Is(s.Available,"output device answers, volume "+s.Percent+" %, muted: "+s.Mute);
  Checks.Is(s.Devices.Count>0&&s.Devices.Count(d=>d.Current)==1,s.Devices.Count+" devices, one is current: "+String.Join(" / ",s.Devices.Select(d=>(d.Current?"* ":"")+d.Name)));
  Checks.Is(s.Apps.All(a=>a.Name.Length>0&&a.Volume>=0&&a.Volume<=1),s.Apps.Count+" applications in the mixer: "+String.Join(" / ",s.Apps.Select(a=>a.Name+" "+Math.Round(a.Volume*100))));
  if(!s.Available)return;
  float start=s.Volume;bool mute=s.Mute;
  try{
   if(!mute){
    // Two percent there and back, then a fast spin of the wheel that ends where it began.
    int step=start>.5?-1:1;raised=0;var t=Stopwatch.StartNew();Sound.Nudge(step);long instant=t.ElapsedMilliseconds;int shown=Sound.Now.Percent;Sound.Drain();Wait(200);
    Checks.Is(instant<30&&shown==Sound.Now.Percent&&Math.Abs(Sound.Now.Percent-(int)Math.Round(start*100)-2*step)<=1,"wheel changes the volume by 2 %, number reacts in "+instant+" ms");
    Checks.Is(raised>=2,"Windows confirms the change by an event ("+raised+")");
    int before=Sound.Now.Percent;for(int i=0;i<10;i++){Sound.Nudge(i<5?step:-step);Wait(8);}Sound.Drain();Wait(200);
    Checks.Is(Math.Abs(Sound.Now.Percent-before)<=1,"fast wheel movement loses no steps");
   }else Checks.Is(true,"sound is muted by the user, volume is left alone");
  }finally{if(!mute){Sound.SetVolume(start);Sound.Drain();}Wait(150);}
  Checks.Is(Math.Abs(Sound.Now.Volume-start)<.011&&Sound.Now.Mute==mute,"original volume is back: "+Sound.Now.Percent+" %");
  string current=s.Devices.First(d=>d.Current).Id;Sound.Use(current);Sound.Drain();Wait(300);Sound.Drain();
  Checks.Is(Sound.Now.Devices.First(d=>d.Current).Id==current&&!File.ReadAllText(Paths.Data+"checks.log").Contains("not changed"),"Windows accepts the choice of a device (the current one was chosen again)");
  var bar=new Luna(Forms.Screen.PrimaryScreen);bar.Opacity=0;bars.Add(bar);bar.Show();bar.Place();Wait(200);
  MicChecks(bar);
  for(int theme=0;theme<3;theme++){opt.Theme=theme;bar.ClearTiles();bar.SetItems(AllItems());bar.Place();Save(bar.status.SoundSheet(),"sound"+theme+".png");}
  Checks.Is(true,"panel drawn in three themes");
  bar.status.Click();var panel=bar.status.Panel;var body=(FrameworkElement)panel.Child;body.Opacity=0;Wait(350);
  var tl=body.PointToScreen(new Point(0,0));double foot=tl.Y+body.ActualHeight*bar.scale,plate=(bar.status.Top+8)*bar.scale;var area=bar.screen.Bounds;
  Checks.Is(panel.IsOpen&&foot<=plate+1&&foot>plate-40&&tl.X>=area.Left&&tl.X+body.ActualWidth*bar.scale<=area.Right&&tl.Y>=area.Top,"panel opens above the clock, gap "+(plate-foot).ToString("0")+" px, right margin "+(area.Right-tl.X-body.ActualWidth*bar.scale).ToString("0")+" px");
  bar.status.Click();bar.status.Click();Wait(260);Checks.Is(!bar.status.Panel.IsOpen,"a double click on an open panel closes it once");
  bar.status.Click();Checks.Is(bar.status.Panel.IsOpen,"the next click opens it");bar.status.Click();Wait(260);Checks.Is(!bar.status.Panel.IsOpen,"and one more closes it");Wait(200);
  raised=0;Sound.Update(false);Wait(1500);
  Checks.Is(raised<=3,"nothing polls the sound while the panel is closed ("+raised+" events in 1.5 s)");
  bar.retired=true;bar.Close();
 }
 [DllImport("shell32.dll",CharSet=CharSet.Unicode)]static extern int SetCurrentProcessExplicitAppUserModelID(string id);
 static bool Soon(Func<bool> test,int ms=4000){for(int i=0;i<ms/40;i++){if(test())return true;Wait(40);}return test();}
 // A silent player of our own. The music of the user is neither read nor touched.
 public static void MediaChecks(){
  new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};testing=true;opt=Profile.LoadOptions();opt.Hide=0;opt.Media=true;pins=Profile.LoadPins();
  SetCurrentProcessExplicitAppUserModelID("Luna.Test");Media.Only="Luna.Test";
  string wav=Paths.Data+"silence.wav";int rate=8000,seconds=90;
  using(var w=new BinaryWriter(File.Create(wav))){int n=rate*seconds;w.Write("RIFF".ToCharArray());w.Write(36+n);w.Write("WAVEfmt ".ToCharArray());w.Write(16);w.Write((short)1);w.Write((short)1);w.Write(rate);w.Write(rate);w.Write((short)1);w.Write((short)8);w.Write("data".ToCharArray());w.Write(n);w.Write(Enumerable.Repeat((byte)128,n).ToArray());}
  int changes=0;Media.Changed+=delegate{changes++;foreach(var b in bars)if(b.status.MediaChanged())b.Place();};
  Media.Start();Media.Drain();
  var bar=new Luna(Forms.Screen.PrimaryScreen);bar.Opacity=0;bars.Add(bar);bar.Show();bar.Place();Wait(200);
  double narrow=bar.status.Used,left=bar.status.Left;Checks.Is(!Media.Now.Active&&narrow==(opt.Bell?424:384),"nothing plays: the block has its usual width");
  var player=new Windows.Media.Playback.MediaPlayer{Volume=0};
  var item=new Windows.Media.Playback.MediaPlaybackItem(Windows.Media.Core.MediaSource.CreateFromUri(new Uri(wav)));
  var show=item.GetDisplayProperties();show.Type=Windows.Media.MediaPlaybackType.Music;show.MusicProperties.Title="Тихая песня";show.MusicProperties.Artist="Luna";item.ApplyDisplayProperties(show);
  player.CommandManager.NextBehavior.EnablingRule=Windows.Media.Playback.MediaCommandEnablingRule.Always;int next=0;
  player.CommandManager.NextReceived+=(o,e)=>{Interlocked.Increment(ref next);e.Handled=true;};
  player.Source=item;player.Play();
  try{
   Checks.Is(Soon(()=>Media.Now.Playing&&Media.Now.Title=="Тихая песня"&&Media.Now.Artist=="Luna"),"title and artist appear by themselves");
   Checks.Is(bar.status.Used==narrow+95&&bar.status.Left==left,"the block grows to the left, its window does not move");
   Checks.Is(Soon(()=>Math.Abs(Media.Now.Length-seconds)<2),"length is known: "+Media.Now.Length.ToString("0")+" s");
   Media.Toggle();Checks.Is(Soon(()=>Media.Now.Active&&!Media.Now.Playing),"pause works");
   Media.Toggle();Checks.Is(Soon(()=>Media.Now.Playing),"play works");
   Checks.Is(Media.Now.CanNext&&!Media.Now.CanPrevious,"only possible buttons are enabled");
   Media.Next();Checks.Is(Soon(()=>next==1),"next track reaches the program");
   if(Media.Now.CanSeek){Media.Follow(true);Media.Seek(40);Checks.Is(Soon(()=>Math.Abs(Media.Now.Second-40)<4),"seeking works: "+Media.Now.Second.ToString("0")+" s");Console.WriteLine("info  player itself is at "+player.PlaybackSession.Position.TotalSeconds.ToString("0")+" s");Media.Follow(false);}
   else Console.WriteLine("info  this player does not allow seeking");
   {var sheet=bar.status.PlayerSheet();Checks.Is(sheet.Width==bar.status.Used,"the player is as wide as the block: "+sheet.Width+" px");Save(sheet,"player.png");
    Func<FrameworkElement,List<FrameworkElement>> all=null;all=e=>{var l=new List<FrameworkElement>{e};int n=System.Windows.Media.VisualTreeHelper.GetChildrenCount(e);for(int i=0;i<n;i++){var c=System.Windows.Media.VisualTreeHelper.GetChild(e,i) as FrameworkElement;if(c!=null)l.AddRange(all(c));}return l;};
    var line=all(sheet).OfType<System.Windows.Controls.Slider>().Single();Checks.Is(line.IsHitTestVisible&&Math.Abs(line.Maximum-90)<2&&line.ActualWidth>380,"the line shows the whole length: "+line.Maximum.ToString("0")+" s on "+line.ActualWidth.ToString("0")+" px");
    var live=Media.Now;Media.Now=new Media.State{Active=true,Playing=true,Title="Эфир",Artist="Канал",App="Браузер",CanSeek=true};var quiet=bar.status.PlayerSheet();Save(quiet,"live.png");var still2=all(quiet).OfType<System.Windows.Controls.Slider>().Single();Checks.Is(still2.IsVisible||still2.Visibility==Visibility.Visible,"without a length the line stays");Checks.Is(!still2.IsHitTestVisible&&still2.Value==0,"but cannot be dragged");Media.Now=live;
    Media.Seek(40);Media.Drain();Checks.Is(Soon(()=>Math.Abs(player.PlaybackSession.Position.TotalSeconds-40)<3),"the player follows the line");}
   var face=(FrameworkElement)bar.status.Content;var image=new System.Windows.Media.Imaging.RenderTargetBitmap((int)face.ActualWidth,(int)face.ActualHeight,96,96,System.Windows.Media.PixelFormats.Pbgra32);image.Render(face);
   var png=new System.Windows.Media.Imaging.PngBitmapEncoder();png.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(image));using(var f=File.Create(Paths.Data+"block.png"))png.Save(f);
   Wait(300);changes=0;Wait(1500);Checks.Is(changes<=2,"nothing is redrawn while the panel is closed ("+changes+" events in 1.5 s)");
  }finally{player.Dispose();}
  Checks.Is(Soon(()=>!Media.Now.Active&&bar.status.Used==narrow),"the player closed: the block is narrow again");
  Checks.Is(!File.Exists(Paths.Data+"checks.log")||!File.ReadAllText(Paths.Data+"checks.log").Contains("песня"),"titles are not written to the log");
  bar.retired=true;bar.Close();
 }
 public static void AppChecks(){
  new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};testing=true;opt=Profile.LoadOptions();opt.Hide=0;opt.Edge=0;pins=Profile.LoadPins();
  // What belongs to the list, on invented entries.
  string win=Environment.GetFolderPath(Environment.SpecialFolder.Windows);Func<string,string,string,string,Apps.App> app=(n,id,f,h)=>new Apps.App{Name=n,Id=id,File=f,Home=h};
  var chosen=Apps.Choose(new[]{app("Player",@"{A}\player.exe",@"C:\P\player.exe",null),app("Player - reset","Microsoft.AutoGenerated.{1}",@"C:\P\player.exe",null),app("Manual",@"{A}\m.chm",@"C:\P\m.chm",null),app("Site","https://example.com","https://example.com",null),app("Readme",@"{A}\r.txt",@"C:\P\r.txt",null),
   app("Uninstall Player",@"{A}\u.exe",@"C:\P\u.exe",null),app("Удалить игру",@"{B}\unins000.exe",@"C:\G\unins000.exe",null),app("Game","Microsoft.AutoGenerated.{2}",@"C:\P\player.exe",null),app("Bin","::{645FF040-5081-101B-9F08-00AA002F954E}","::{645FF040-5081-101B-9F08-00AA002F954E}",null),
   app("Calc","Calc_x!App","",@"C:\none"),app("Get Help","Microsoft.GetHelp_8wekyb3d8bbwe!App","",@"C:\none"),app("Notepad","Microsoft.WindowsNotepad_8wekyb3d8bbwe!App","",@"C:\none"),app("Photos","Microsoft.Windows.Photos_8wekyb3d8bbwe!App","",@"C:\none"),app("Settings","windows.immersivecontrolpanel_cw5n1h2txyewy!x","",@"C:\none"),app("Copilot fan","Someone.Copilot_abc!App","",@"C:\none"),app("Registry",@"{F}\regedit.exe",win+@"\regedit.exe",null),app("Files","Microsoft.Windows.Explorer","::{52205FD8-5DFB-447D-801A-D0B52F2E83E1}",null),app("Player","player.id",@"C:\P\player.exe",null),app("Luna Dock",@"C:\L\LunaDock.exe",@"C:\L\LunaDock.exe",null),app("",@"{A}\x.exe",@"C:\P\x.exe",null)});
  Checks.Is(String.Join(",",chosen.Where(a=>!a.Tool).Select(a=>a.Name))=="Calc,Copilot fan,Files,Game,Notepad,Photos,Player,Settings","only applications are listed, each one once");
  Checks.Is(String.Join(",",chosen.Where(a=>a.Tool).Select(a=>a.Name))=="Get Help,Player - reset,Registry","what came with Windows and additional shortcuts go to the inner folder");

  int before=pins.Count;var last=pins.Last();OfferApps();int at=pins.FindIndex(IsApps);Checks.Is(pins.Count==before+1&&at==(IsFolder(last)?before-1:before),"the folder is added before the last folder");
  Checks.Is(IsApps(Profile.LoadPins()[at]),"it is there after a restart");pins.RemoveAll(IsApps);Profile.SavePins(pins);OfferApps();Checks.Is(!pins.Any(IsApps),"a removed folder does not come back");AddApps();AddApps();Checks.Is(pins.Count(IsApps)==1,"the settings bring back one");
  var tile=pins[at];var bar=new Luna(Forms.Screen.PrimaryScreen);bar.Opacity=0;bars.Add(bar);bar.Show();bar.Place();Wait(200);
  Checks.Is(!Accepts(tile,new[]{@"C:\a.txt"})&&!CanElevate(tile),"it takes no files and has no window of its own");

  var button=bar.buttons[bar.items.IndexOf(tile)];var clock=Stopwatch.StartNew();bar.SelectTask(tile,button);long open=clock.ElapsedMilliseconds;var body=(FrameworkElement)bar.folder.Child;body.Opacity=0;
  Checks.Is(open<250,"the panel opens at once, before the list is ready: "+open+" ms");
  Checks.Is(Soon(()=>Apps.Ready,8000)&&Apps.Now.Count>3,"Windows gives the list: "+Apps.Now.Count(a=>!a.Tool)+" applications and "+Apps.Now.Count(a=>a.Tool)+" tools after "+clock.ElapsedMilliseconds+" ms");
  Checks.Is(Soon(()=>Apps.Now.All(a=>a.Asked),25000),"pictures are read after "+clock.ElapsedMilliseconds+" ms");Wait(300);int none=Apps.Now.Count(a=>a.Image==null);Checks.Is(none*20<=Apps.Now.Count,"almost every application has one, without: "+none);
  int main=Apps.Now.Count(a=>!a.Tool),tools=Apps.Now.Count-main;Checks.Is(bar.appCells.Count==main&&Apps.Now.All(a=>a.Image==null||a.Face!=null),"every application has its place in the panel");
  var c=body.PointToScreen(new Point(body.ActualWidth/2,body.ActualHeight));var m=button.PointToScreen(new Point(button.ActualWidth/2,0));var corner=body.PointToScreen(new Point(0,0));var area=Forms.Screen.PrimaryScreen.Bounds;
  Checks.Is(c.Y<m.Y&&m.Y-c.Y<60&&corner.X>=area.Left&&corner.X+body.ActualWidth<=area.Right+1&&corner.Y>=area.Top,"it stands above its icon inside the screen, gap "+(m.Y-c.Y).ToString("0")+" px");
  double end=bar.appView.ScrollableHeight;for(int i=0;i<60;i++)bar.Glide(bar.appView,-120);Wait(500);Checks.Is(end==0||bar.appView.VerticalOffset==end,"the wheel reaches the end");for(int i=0;i<60;i++)bar.Glide(bar.appView,120);Wait(500);Checks.Is(bar.appView.VerticalOffset==0,"and the beginning");
  bar.appView.ScrollToVerticalOffset(300);Wait(60);double line=bar.appView.VerticalOffset;bar.appGo(true);Wait(320);Checks.Is(bar.appCells.Count==tools&&bar.appView.VerticalOffset==0,"the inner folder shows its own "+tools);
  var some=Apps.Now.First(a=>a.Tool);Apps.Move(some,false);Wait(60);Checks.Is(!some.Tool&&bar.appCells.Count==tools-1,"an application can be taken out");Apps.Move(some,true);Apps.Ask();Wait(700);Checks.Is(some.Tool&&bar.appCells.Count==tools&&File.ReadAllText(Paths.Data+"apps-moved.txt").Trim()=="+"+some.Id,"and put back, the choice is remembered");
  bar.appGo(false);Wait(320);Checks.Is(bar.appCells.Count==main&&bar.appView.VerticalOffset==line,"the way back leads to the same line");
  clock.Restart();bar.CloseFolder();Checks.Is(Soon(()=>bar.folder==null,600)&&bar.appsWatch==null&&bar.appView==null,"it closes and leaves nothing behind");
  clock.Restart();bar.SelectTask(tile,button);open=clock.ElapsedMilliseconds;((FrameworkElement)bar.folder.Child).Opacity=0;Wait(250);Checks.Is(open<250&&bar.appCells.Count==main,"the second time it opens full: "+open+" ms");bar.SelectTask(tile,button);Checks.Is(Soon(()=>bar.folder==null,600),"a second click closes it");
  for(int theme=0;theme<2;theme++){opt.Theme=theme;Apps.Ask();Checks.Is(Soon(()=>Apps.Now.All(a=>a.Image==null||a.Dark==(theme==0)),6000),"icons turn "+(theme==0?"dark":"light")+" with the theme");Wait(100);var sheet=bar.AppsSheet();Save(sheet,"apps"+theme+".png");bar.appGo(true);Wait(300);Save(sheet,"apps-inner"+theme+".png");bar.LeaveApps();}
  // Icons as on a phone.
  Func<Func<int,int,uint>,BitmapSource> paint=f=>{var d=new int[64*64];for(int i=0;i<d.Length;i++)d[i]=unchecked((int)f(i%64,i/64));var made=BitmapSource.Create(64,64,96,96,System.Windows.Media.PixelFormats.Bgra32,null,d,256);made.Freeze();return made;};
  Func<BitmapSource,int,int,uint> dot=(image,x,y)=>{var one=new int[1];image.CopyPixels(new Int32Rect(x,y,1,1),one,4,0);return unchecked((uint)one[0]);};
  Func<int,int,double> far=(x,y)=>Math.Sqrt((x-31.5)*(x-31.5)+(y-31.5)*(y-31.5));
  var night=Faces.Draw(paint((x,y)=>far(x,y)<10?0xFFFFFFFF:far(x,y)<32?0xFF5865F2:0u),100,true);var ink=Faces.Draw(paint((x,y)=>Math.Abs(x-32)<6||Math.Abs(y-32)<6?0xFF000000:0u),100,true);
  Checks.Is((dot(night,50,20)&0xFF)<90&&(dot(night,50,50)&0xFF)>220&&(dot(night,50,50)>>16&0xFF)<120,"dark: white on blue becomes blue on black");Checks.Is((dot(ink,50,50)&0xFF)>230&&(dot(ink,20,20)&0xFF)<90,"dark: a black sign turns white");
  var blue=Faces.Draw(paint((x,y)=>far(x,y)<32?0xFF5865F2:0u),100,false);var logo=Faces.Draw(paint((x,y)=>Math.Abs(x-32)<6||Math.Abs(y-32)<6?0xFFD02020:0u),100,false);var pale=Faces.Draw(paint((x,y)=>Math.Abs(x-32)<6||Math.Abs(y-32)<6?0xFFFFFFFF:0u),100,false);
  Checks.Is(dot(blue,9,9)==0xFF5865F2&&dot(blue,50,50)==0xFF5865F2,"a round icon becomes a square of its own colour");Checks.Is((dot(logo,20,20)&0xFF)>230&&(dot(pale,20,20)&0xFF)>230&&(dot(pale,50,50)&0xFF)<30,"light: a free shape stands on white, a white one turns black");
  Func<int,int,uint> wide=(x,y)=>x<1||y<1||x>62||y>62?0xFF606060:x>=3&&x<61&&Math.Abs(y-32)<12?0xFFE0E0E0:0xFF000000;var coal=Faces.Draw(paint(wide),100,true);var coalDay=Faces.Draw(paint(wide),100,false);var bare=Faces.Draw(paint((x,y)=>Math.Abs(x-32)<6?0xFF101010:0u),100,true);
  Checks.Is(Math.Abs((int)(dot(coal,20,20)&0xFF)-(int)(dot(bare,20,20)&0xFF))<4,"dark: a black square of its own gives way to the common one");
  Checks.Is((dot(coal,50,50)&0xFF)>200&&(dot(coal,10,50)&0xFF)<90&&(dot(coal,22,50)&0xFF)>180&&(dot(coalDay,10,50)&0xFF)<20&&(dot(coalDay,50,50)&0xFF)>200,"its sign is as large as the others, black stays black among light icons");
  Checks.Is(new[]{blue,logo,pale}.All(f=>dot(f,1,1)==0&&dot(f,98,98)==0&&dot(f,50,2)>>24>250),"corners are round, sides are full");
  for(int theme=0;theme<2;theme++){opt.Theme=theme;opt.Tiles=2;var row=new System.Windows.Controls.WrapPanel{Width=690,Background=Paint(theme==1?"#E6EAF4":"#2A2C38")};foreach(var p in new[]{StartTile}.Concat(pins).Concat(new[]{BinTile})){var one=Tile(p,56);one.Margin=new Thickness(6);row.Children.Add(one);}Save(row,"phone"+theme+".png");}
  Apps.Now=Apps.Now.Skip(49).ToList();Save(bar.AppsSheet(),"apps-more.png");bar.LeaveApps();Apps.Ask();Soon(()=>Apps.Now.Count(a=>a.Asked)>100,9000);opt.Theme=0;opt.Tiles=0;

  // Windows must find every application by the name under which it will be started.
  int lost=0;foreach(var a in Apps.Now){var iid=typeof(IShellItem).GUID;IShellItem item;if(SHCreateItemFromParsingName(a.Path,IntPtr.Zero,ref iid,out item)!=0)lost++;}Checks.Is(lost==0,"every application can be started by its name, lost: "+lost);
  var store=Apps.Now.FirstOrDefault(a=>a.Store&&a.Process!="-"&&a.Image!=null&&!Apps.Pinned(a));var plain=Apps.Now.FirstOrDefault(a=>a.File.EndsWith(".exe")&&a.Id.StartsWith("{")&&!Apps.Pinned(a));
  foreach(var a in new[]{store,plain}){if(a==null)continue;int n=pins.Count,k=pins.FindIndex(IsApps);PinApp(a);var pin=pins[k];bool art=Art(pin)!=null;cache.Clear();
   Checks.Is(pins.Count==n+1&&Apps.Pinned(a)&&art&&Art(Profile.LoadPins()[k])!=null&&pin[3]==a.Process,(a.Store?"a Store application":"a program")+" is pinned with its picture and process");pins.Remove(pin);}
  Wait(150);var g=pins[2];NewGroup(g);g=pins[2];int inside=Inside(g).Count;IntoGroup(pins.First(IsApps),g);Checks.Is(Inside(g).Count==inside&&pins.Any(IsApps),"it does not go into another folder");Dissolve(g);Wait(150);
  int objects=GetGuiResources(Process.GetCurrentProcess().Handle,0);for(int i=0;i<40;i++)Apps.Picture(Apps.Now[i%Apps.Now.Count].Path,96);int later=GetGuiResources(Process.GetCurrentProcess().Handle,0);Checks.Is(later-objects<8,"pictures leave nothing in Windows: "+objects+" -> "+later);
  bar.retired=true;bar.Close();
 }
 static bool MicBusy(){
  foreach(string tail in new[]{"",@"\NonPackaged"})using(var k=Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore\microphone"+tail)){
   if(k==null)continue;foreach(string n in k.GetSubKeyNames())using(var a=k.OpenSubKey(n)){object v=a.GetValue("LastUsedTimeStop");if(v is long&&(long)v==0&&a.GetValue("LastUsedTimeStart")!=null)return true;}}
  return false;}
 static void MicChecks(Luna bar){
  Checks.Is(Sound.RealMic(4,"USB")&&Sound.RealMic(5,"BTHHFENUM")&&!Sound.RealMic(4,"ROOT")&&!Sound.RealMic(2,"USB"),"real microphones are told from virtual channels and line inputs");
  var wav=Notes(new[]{660,440});Checks.Is(wav.Length==44+2*4009*2&&BitConverter.ToInt32(wav,4)==wav.Length-8,"the answer during a game is a proper sound");
  Sound.Drain();Wait(200);if(!Sound.MicHere){Checks.Is(!Status.Visible("mic"),"no microphone, no button");return;}
  bar.Place();Checks.Is(Status.Visible("mic")&&bar.status.MicSign.StartsWith("\uE720")==!Sound.MicOff,"the button shows the microphone, silent now: "+Sound.MicOff);
  if(Sound.MicOff||MicBusy()){Checks.Is(true,"the microphone is in use or silent already and is left alone");return;}
  Action<bool> none=x=>{};bool told=false,back=true;
  try{Sound.ToggleMic(x=>told=x);Sound.Drain();Wait(150);bool off=Sound.MicOff;bar.status.MicLook();string sign=bar.status.MicSign;Save((FrameworkElement)bar.status.Content,"mic-off.png");bool held=File.Exists(Paths.Data+"mic-muted.txt");
   Sound.ToggleMic(x=>back=x);Sound.Drain();Wait(150);
   Checks.Is(off&&told&&sign.StartsWith("\uEC54")&&held,"one press silences every microphone, the sign turns red");
   Checks.Is(!Sound.MicOff&&!back&&!File.Exists(Paths.Data+"mic-muted.txt"),"the next one brings them back");
  }finally{if(Sound.MicOff){Sound.ToggleMic(none);Sound.Drain();}}
 }
 public static void AgentChecks(){
  new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};testing=true;opt=Profile.LoadOptions();opt.Hide=0;pins=Profile.LoadPins();
  string home=Paths.Data+"agents",projects=home+@"\.claude\projects\p",states=home+@"\.claude\sessions",codex=home+@"\.codex\sessions\2027\01\01";if(Directory.Exists(home))Directory.Delete(home,true);foreach(string d in new[]{projects,states,codex,projects+@"\s\subagents"})Directory.CreateDirectory(d);
  Func<DateTime,string> stamp=d=>d.ToString("yyyy-MM-ddTHH:mm:ss.fffZ");Func<string> now=()=>stamp(DateTime.UtcNow);
  Func<string,string,string,string,string> claude=(type,inner,host,when)=>"{\"parentUuid\":null,\"isSidechain\":false,\"message\":{"+inner+"},\"type\":\""+type+"\",\"timestamp\":\""+(when??now())+"\",\"entrypoint\":\""+host+"\"}\n";
  Func<string,string> ask=host=>claude("user","\"role\":\"user\",\"content\":\"text\"",host,null),end=host=>claude("assistant","\"role\":\"assistant\",\"content\":[{\"type\":\"text\",\"text\":\"ok\"}],\"stop_reason\":\"end_turn\"",host,null),
   step=host=>claude("assistant","\"content\":[{\"type\":\"tool_use\",\"name\":\"Bash\"}],\"stop_reason\":\"tool_use\"",host,null),result=host=>claude("user","\"content\":[{\"type\":\"tool_result\",\"content\":\"{\\\"stop_reason\\\":\\\"end_turn\\\"}\"}]",host,null),
   question=host=>claude("assistant","\"content\":[{\"type\":\"tool_use\",\"name\":\"AskUserQuestion\"}],\"stop_reason\":\"tool_use\"",host,null);
  Action<string,string> add=(f,t)=>File.AppendAllText(f,t,new System.Text.UTF8Encoding(false));
  string old=stamp(DateTime.UtcNow.AddHours(-1)),a1=projects+@"\a1.jsonl",a2=projects+@"\a2.jsonl";
  add(a2,claude("assistant","\"stop_reason\":\"end_turn\"","t3-code",old));
  var heard=new List<Agents.News>();Action<Agents.News> ear=n=>heard.Add(n);Agents.Heard+=ear;Agents.Home=home;Agents.Start();Wait(200);
  add(a1,"{\"type\":\"custom-title\",\"customTitle\":\"Док для Windows\",\"sessionId\":\"a1\"}\n"+ask("t3-code")+step("t3-code"));Wait(500);add(a1,result("t3-code"));Wait(2600);
  Checks.Is(heard.Count==0,"nothing is said while Claude works");
  var t0=Stopwatch.StartNew();add(a1,end("t3-code"));Checks.Is(Soon(()=>heard.Count>0,6000)&&heard[0].Done&&heard[0].Agent=="Claude"&&heard[0].Title=="Док для Windows"&&heard[0].Host=="t3-code"&&heard[0].Took.TotalSeconds>2&&heard[0].Took.TotalSeconds<9,"Claude has finished: heard after "+t0.ElapsedMilliseconds+" ms, with the name of the talk and the time");
  heard.Clear();add(a1,ask("t3-code")+end("t3-code"));Wait(400);add(a1,ask("t3-code")+step("t3-code"));Wait(3200);Checks.Is(heard.Count==0,"an answer followed by the next message of the queue is not the end");
  string half=end("t3-code");add(a1,half.Substring(0,60));Wait(600);add(a1,half.Substring(60));Checks.Is(Soon(()=>heard.Count==1,5000),"a line that comes in two pieces is understood");
  heard.Clear();
  // Things that are not news, all at once.
  add(a2,claude("assistant","\"stop_reason\":\"end_turn\"","t3-code",old));add(projects+@"\b1.jsonl",ask("sdk-cli")+end("sdk-cli"));add(projects+@"\s\subagents\c1.jsonl",ask("t3-code")+end("t3-code"));add(projects+@"\b2.jsonl",ask("t3-code")+end("t3-code").Replace("\"isSidechain\":false","\"isSidechain\":true"));add(projects+@"\b3.jsonl",ask("t3-code")+result("t3-code"));
  Func<string,string,string> codexLine=(type,rest)=>"{\"timestamp\":\""+now()+"\",\"type\":\"event_msg\",\"payload\":{\"type\":\""+type+"\""+rest+"}}\n";Func<string,string,string> meta=(id,source)=>"{\"timestamp\":\""+now()+"\",\"type\":\"session_meta\",\"payload\":{\"id\":\""+id+"\",\"originator\":\"T3 Code\",\"source\":"+source+"}}\n";
  add(codex+@"\rollout-g.jsonl",meta("g","{\"subagent\":{\"other\":\"guardian\"}}")+codexLine("task_started","")+codexLine("task_complete",""));add(codex+@"\rollout-x.jsonl",meta("x","\"vscode\"")+codexLine("task_started","")+codexLine("turn_aborted",""));
  Wait(3600);Checks.Is(heard.Count==0,"old answers, helpers, scripts, quotes and stopped work are not news: "+heard.Count);
  File.WriteAllText(home+@"\.codex\session_index.jsonl","{\"id\":\"k\",\"thread_name\":\"Сайт\"}\n");
  using(var open=new FileStream(codex+@"\rollout-k.jsonl",FileMode.Create,FileAccess.Write,FileShare.ReadWrite)){
   // Codex never closes its journal.
   Action<string> put=s=>{var b=System.Text.Encoding.UTF8.GetBytes(s);open.Write(b,0,b.Length);open.Flush();};
   put(meta("k","\"vscode\"")+codexLine("task_started",""));Wait(1500);put(codexLine("token_count",""));Wait(1200);bool quiet=heard.Count==0;t0.Restart();put(codexLine("task_complete",",\"last_agent_message\":\"x\""));
   Checks.Is(quiet&&Soon(()=>heard.Count==1,7000)&&heard[0].Agent=="Codex"&&heard[0].Done&&heard[0].Title=="Сайт","Codex has finished, its journal stays open: heard after "+t0.ElapsedMilliseconds+" ms");}
  heard.Clear();add(a1,ask("t3-code")+question("t3-code"));Checks.Is(Soon(()=>heard.Count==1,4000)&&!heard[0].Done,"a question to the user is heard");
  string state=states+@"\77.json";Func<string,string> word=s=>"{\"pid\":77,\"sessionId\":\"a1\",\"entrypoint\":\"t3-code\",\"status\":\""+s+"\"}";File.WriteAllText(state,word("waiting"));Wait(1800);Checks.Is(heard.Count==1,"and only once");
  add(a1,result("t3-code"));Wait(400);File.WriteAllText(state,word("busy"));Wait(400);heard.Clear();File.WriteAllText(state,word("waiting"));Checks.Is(Soon(()=>heard.Count==1,4000)&&!heard[0].Done,"so is a wait for a permission");
  add(a1,result("t3-code"));Wait(300);File.WriteAllText(state,word("busy"));Wait(300);heard.Clear();File.WriteAllText(state,word("waiting"));Wait(450);File.WriteAllText(state,word("busy"));Wait(1900);Checks.Is(heard.Count==0,"a permission given at once is not worth a word");
  // A very long journal is not read from its beginning.
  string big=projects+@"\big.jsonl";using(var w=new StreamWriter(big,false,new System.Text.UTF8Encoding(false)))for(int i=0;i<3000;i++)w.Write(claude("user","\"content\":\""+new string('x',20000)+"\"","t3-code",old));Wait(900);
  heard.Clear();var me=Process.GetCurrentProcess();me.Refresh();var cpu=me.TotalProcessorTime;add(big,ask("t3-code")+end("t3-code"));bool found=Soon(()=>heard.Count==1,6000);me.Refresh();Checks.Is(found&&(me.TotalProcessorTime-cpu).TotalMilliseconds<900,"a journal of "+new FileInfo(big).Length/1048576+" MB is no work: "+(me.TotalProcessorTime-cpu).TotalMilliseconds.ToString("0")+" ms");

  // What the dock says.
  Agents.Heard-=ear;opt.Agents=true;opt.Island=true;var bar=new Luna(Forms.Screen.FromPoint(Forms.Cursor.Position));bar.Opacity=0;bars.Add(bar);bar.Show();bar.Place();Wait(300);
  Checks.Is(Hosts("t3-code","T3 Code (Beta)")&&Hosts("T3 Code","T3 Code")&&Hosts("claude-desktop","Claude")&&Hosts("codex_work_desktop","ChatGPT")&&Hosts("Codex Desktop","Codex")&&Hosts("cli","WindowsTerminal")&&Hosts("claude-vscode","Code")&&!Hosts("t3-code","Claude"),"the window of each program is known");
  var w1=new Window{Width=200,Height=100,Left=-5000,Top=-5000,ShowActivated=false,ShowInTaskbar=false,WindowStartupLocation=WindowStartupLocation.Manual,Title="x"};w1.Show();var h=new WindowInteropHelper(w1).Handle;windows["T3 Code (Beta)"]=new List<IntPtr>{h};tracked.Add(h);
  TellAgent(new Agents.News{Id="a1",Agent="Claude",Host="t3-code",Title="Док для Windows",Done=true,Took=TimeSpan.FromMinutes(4.2)});Wait(500);
  Checks.Is(bar.island!=null&&bar.island.Shown&&bar.island.Text=="Claude закончил"&&attention.Contains(h),"the capsule says who has finished and the icon is marked");
  Save((FrameworkElement)bar.island.Content,"agent.png");Checks.Is(Span(TimeSpan.FromSeconds(20))=="меньше минуты"&&Span(TimeSpan.FromMinutes(4.2))=="4 мин"&&Span(TimeSpan.FromMinutes(75))=="1 ч 15 мин","the time is told in words");
  Wait(3600);Checks.Is(bar.island.Shown,"it stays longer than a turn of the volume");Checks.Is(Soon(()=>!bar.island.Shown,4500),"and leaves by itself");Answered(h);w1.Close();windows.Remove("T3 Code (Beta)");
  me.Refresh();cpu=me.TotalProcessorTime;Agents.Heard+=ear;Agents.Stop();heard.Clear();add(a1,ask("t3-code")+end("t3-code"));Wait(3000);Checks.Is(heard.Count==0&&!Agents.Running,"switched off, it reads nothing");
  bar.retired=true;bar.Close();Directory.Delete(home,true);
 }
 public static void StackChecks(){
  new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};testing=true;opt=Profile.LoadOptions();opt.Hide=0;pins=Profile.LoadPins();
  string home=Paths.Data+"desk",own=home+@"\own",common=home+@"\common",state=Paths.Data+"icons-state";if(Directory.Exists(home))Directory.Delete(home,true);Directory.CreateDirectory(own+@"\Проект");Directory.CreateDirectory(own+@"\Архив 2025");Directory.CreateDirectory(common);File.Delete(state);File.Delete(DeskIcons.Marker);
  Action<string,string,string> picture=(file,a,c)=>{var d=new System.Windows.Media.DrawingVisual();using(var x=d.RenderOpen())x.DrawRectangle(Fade(a,c),null,new Rect(0,0,320,200));var r=new RenderTargetBitmap(320,200,96,96,System.Windows.Media.PixelFormats.Pbgra32);r.Render(d);var e=new PngBitmapEncoder();e.Frames.Add(BitmapFrame.Create(r));using(var s=File.Create(file))e.Save(s);};
  picture(own+@"\закат.png","#FF8A4C","#5B3FA8");picture(own+@"\море.png","#4CC3FF","#0B3C78");picture(own+@"\лес.png","#8BE07A","#1D5A2B");foreach(string n in new[]{"Отчёт.pdf","Смета.xlsx","заметки.md"})File.WriteAllText(own+"\\"+n,n);File.WriteAllText(common+@"\Игра.lnk","");File.WriteAllText(own+@"\desktop.ini","");File.SetAttributes(own+@"\desktop.ini",FileAttributes.Hidden|FileAttributes.System);
  Checks.Is(Desk.KindOf("a.JPG",false)=="Картинки"&&Desk.KindOf("a.docx",false)=="Документы"&&Desk.KindOf("a.zip",false)=="Архивы"&&Desk.KindOf("a.png",true)=="Папки"&&Desk.KindOf("a.qqq",false)=="Остальное"&&Desk.KindOf("без точки",false)=="Остальное","files are told apart by kind");
  Func<string> list=()=>String.Join("|",Directory.GetFileSystemEntries(home,"*",SearchOption.AllDirectories).Select(f=>f+File.GetLastWriteTimeUtc(f).Ticks));string before=list();
  var bar=new Luna(Forms.Screen.PrimaryScreen);bar.Opacity=0;bars.Add(bar);bar.Show();bar.Place();Wait(200);
  Desk.Home=new[]{own,common};Desk.Start();Checks.Is(Soon(()=>Desk.Seen!=null&&Desk.Seen.Cells.Count==4,3000)&&Desk.Seen.Files==9,"nine things make four piles, hidden files are not among them: "+(Desk.Seen==null?0:Desk.Seen.Files));
  var names=Desk.Seen.Cells.Select(System.Windows.Automation.AutomationProperties.GetName).ToList();Checks.Is(names.SequenceEqual(new[]{"Папки, 2","Игра","Документы, 3","Картинки, 3"}),"a pile has a name and a number, a single file its own name: "+String.Join(" / ",names));
  Checks.Is(Soon(()=>File.Exists(state)&&File.ReadAllText(state)=="off",2000)&&File.Exists(DeskIcons.Marker),"the icons of Windows step aside, and this is written down");
  var h=new WindowInteropHelper(Desk.Seen).Handle;var above=new Window{Width=50,Height=50,Left=-4000,Top=-4000,ShowActivated=false,ShowInTaskbar=false,WindowStartupLocation=WindowStartupLocation.Manual};above.Show();SetWindowPos(h,IntPtr.Zero,0,0,0,0,0x13);bool under=false;for(var w=GetWindow(h,3);w!=IntPtr.Zero;w=GetWindow(w,3))under|=w==new WindowInteropHelper(above).Handle;above.Close();Checks.Is(under,"the piles stay under every other window");
  var area=DockArea(Forms.Screen.PrimaryScreen);double right=(Desk.Seen.Left+Desk.Seen.Width)*bar.scale;Checks.Is(Math.Abs(right-(area.Right-10*bar.scale))<2&&Desk.Seen.Top*bar.scale>=area.Top,"they stand at the right edge");opt.StackSide=1;Desk.Place();Checks.Is(Math.Abs(Desk.Seen.Left*bar.scale-(area.Left+10*bar.scale))<2,"or at the left one");opt.StackSide=0;Desk.Place();
  Checks.Is(Soon(()=>Desk.Now.SelectMany(p=>p.Things).All(t=>Desk.Picture(t)!=null||t.Name=="Игра"),8000),"their pictures are read");
  var back=new System.Windows.Controls.Border{Background=Fade("#6B5BB8","#E79AA0"),Padding=new Thickness(20)};Desk.Seen.Draw();{var c=(FrameworkElement)Desk.Seen.Content;var v=new System.Windows.Shapes.Rectangle{Width=Desk.Seen.Width,Height=Desk.Seen.Height,Fill=new System.Windows.Media.VisualBrush(c)};back.Child=v;Save(back,"stacks.png");}
  Desk.Seen.Toggle("Картинки",Desk.Seen.Cells[3]);Wait(300);var open=Desk.Seen.Opened;Checks.Is(open!=null&&open.IsOpen,"a click lays a pile out");var body=(FrameworkElement)open.Child;var corner=body.PointToScreen(new Point(0,0));Checks.Is(corner.X>=area.Left&&corner.X+body.ActualWidth*bar.scale<=Desk.Seen.Left*bar.scale+1&&corner.Y>=area.Top&&corner.Y+body.ActualHeight*bar.scale<=area.Bottom+1,"beside the pile, inside the screen");
  picture(own+@"\новая.png","#FFFFFF","#888888");Checks.Is(Soon(()=>Desk.Seen.Files==10,3000)&&Desk.Seen.Opened!=null&&Desk.Now[3].Things[0].Name=="новая.png","a new file joins its pile, the newest first, the panel stays");
  Func<DependencyObject,IEnumerable<System.Windows.Controls.Image>> images=null;images=e=>Enumerable.Range(0,System.Windows.Media.VisualTreeHelper.GetChildrenCount(e)).Select(i=>System.Windows.Media.VisualTreeHelper.GetChild(e,i)).SelectMany(c=>c is System.Windows.Controls.Image?new[]{(System.Windows.Controls.Image)c}:images(c));
  Checks.Is(Soon(()=>{var l=images(Inner(open)).ToList();return l.Count==4&&l.All(i=>i.Source!=null);},5000),"every file in it has a picture, the new one too");
  {var sheet=(FrameworkElement)Inner(open);sheet.Opacity=1;Wait(700);var v=new System.Windows.Shapes.Rectangle{Width=sheet.ActualWidth,Height=sheet.ActualHeight,Fill=new System.Windows.Media.VisualBrush(sheet)};Save(v,"stack-open.png");sheet.Opacity=0;}
  // The cross of a file: a file of ours goes to the bin and is removed from there again.
  {string tag="Luna check "+Guid.NewGuid().ToString("N"),doomed=own+"\\"+tag+".png";picture(doomed,"#FFFFFF","#000000");Checks.Is(Soon(()=>Desk.Seen.Files==11,3000),"one more picture");
   Func<DependencyObject,IEnumerable<System.Windows.Controls.Border>> boxes=null;boxes=e=>Enumerable.Range(0,System.Windows.Media.VisualTreeHelper.GetChildrenCount(e)).Select(i=>System.Windows.Media.VisualTreeHelper.GetChild(e,i)).SelectMany(c=>(c is System.Windows.Controls.Border?new[]{(System.Windows.Controls.Border)c}:new System.Windows.Controls.Border[0]).Concat(boxes(c)));
   Func<string,System.Windows.Controls.Border> cellOf=n=>boxes(Inner(open)).First(b=>System.Windows.Automation.AutomationProperties.GetName(b)==n);Func<string,System.Windows.Controls.Border> crossOf=n=>boxes(cellOf(n)).FirstOrDefault(b=>System.Windows.Automation.AutomationProperties.GetName(b)=="Удалить в корзину");
   Action<UIElement,RoutedEvent> mouse=(e,what)=>e.RaiseEvent(new System.Windows.Input.MouseButtonEventArgs(System.Windows.Input.Mouse.PrimaryDevice,0,System.Windows.Input.MouseButton.Left){RoutedEvent=what});Action<UIElement,RoutedEvent> hover=(e,what)=>e.RaiseEvent(new System.Windows.Input.MouseEventArgs(System.Windows.Input.Mouse.PrimaryDevice,0){RoutedEvent=what});
   Wait(150);var cross=crossOf(tag+".png");Checks.Is(cross!=null&&cross.Opacity==0&&boxes(Inner(open)).Count(b=>System.Windows.Automation.AutomationProperties.GetName(b)=="Удалить в корзину")==5,"every file laid out has a cross, unseen at first");
   hover(cellOf(tag+".png"),UIElement.MouseEnterEvent);Checks.Is(cross.Opacity==1,"it is seen under the pointer");{hover(cross,UIElement.MouseEnterEvent);var sheet=(FrameworkElement)Inner(open);sheet.Opacity=1;Wait(700);Save(new System.Windows.Shapes.Rectangle{Width=sheet.ActualWidth,Height=sheet.ActualHeight,Fill=new System.Windows.Media.VisualBrush(sheet)},"stack-cross.png");sheet.Opacity=0;}
   hover(cellOf(tag+".png"),UIElement.MouseLeaveEvent);Checks.Is(cross.Opacity==0,"and goes with it");
   Wait(450);mouse(cross,UIElement.MouseLeftButtonUpEvent);Wait(500);Checks.Is(File.Exists(doomed),"a press that began elsewhere does not delete");
   Desk.Seen.Draw();cross=crossOf(tag+".png");Desk.Seen.Drawn=DateTime.UtcNow.AddMilliseconds(-100);mouse(cross,UIElement.MouseLeftButtonDownEvent);mouse(cross,UIElement.MouseLeftButtonUpEvent);Wait(500);Checks.Is(File.Exists(doomed),"nor does a click on a file that has just come under the pointer");cross=crossOf(tag+".png");Desk.Seen.Drawn=DateTime.UtcNow.AddSeconds(-1);
   mouse(cross,UIElement.MouseLeftButtonDownEvent);mouse(cross,UIElement.MouseLeftButtonUpEvent);Checks.Is(cellOf(tag+".png").Opacity<.5&&!cellOf(tag+".png").IsHitTestVisible,"the file fades at once and takes no second click");
   Checks.Is(Soon(()=>!File.Exists(doomed)&&Desk.Seen.Files==10,5000)&&Desk.Seen.Opened!=null&&Desk.Now[3].Things.Count==4,"it is gone, the others and the panel stay");
   string inside=null;dynamic explorer=Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application"));foreach(dynamic i in explorer.NameSpace(10).Items())if(((string)i.Name).StartsWith(tag))inside=i.Path;Checks.Is(inside!=null&&File.Exists(inside),"and waits in the bin");
   if(inside!=null&&Path.GetFileName(inside).StartsWith("$R")){File.Delete(inside);File.Delete(Path.Combine(Path.GetDirectoryName(inside),"$I"+Path.GetFileName(inside).Substring(2)));}
  }
  foreach(string f in new[]{"новая","море","лес"})File.Delete(own+"\\"+f+".png");Checks.Is(Soon(()=>Desk.Seen.Files==7&&Desk.Seen.Opened==null,3000)&&System.Windows.Automation.AutomationProperties.GetName(Desk.Seen.Cells[3])=="закат.png","what is left of a pile of one is the file itself");
  Desk.Seen.Toggle("Документы",Desk.Seen.Cells[2]);Wait(250);Desk.Seen.Toggle("Документы",Desk.Seen.Cells[2]);Wait(300);Checks.Is(Desk.Seen.Opened==null,"a second click closes the pile");
  Directory.CreateDirectory(common+@"\x");for(int i=0;i<60;i++)File.WriteAllText(common+@"\f"+i+".k"+i,"");Checks.Is(Soon(()=>Desk.Seen.Files==68,4000)&&Desk.Seen.Cells.Count==5,"sixty files of unknown kinds are one pile");
  Desk.Stop();Checks.Is(Desk.Seen==null&&File.ReadAllText(state)=="on"&&!File.Exists(DeskIcons.Marker),"switched off, the icons are back");
  File.WriteAllText(state,"off");Desk.Start();Soon(()=>Desk.Seen!=null,2000);Wait(300);Desk.Stop();Checks.Is(File.ReadAllText(state)=="off","icons the user has hidden himself stay hidden");
  var after=list().Split('|');Checks.Is(before.Split('|').Where(x=>!x.Contains("море")&&!x.Contains("лес")&&!Directory.Exists(x.Substring(0,x.Length-18))).All(after.Contains),"no file was moved or changed");

  // ---- downloads
  string load=home+@"\load";Directory.CreateDirectory(load);var came=new List<List<string>>();Action<List<string>> ear=l=>came.Add(l);Arrivals.Came+=ear;Arrivals.Home=load;Arrivals.Start();
  File.WriteAllText(load+@"\b1.tmp","");File.Move(load+@"\b1.tmp",load+@"\Unconfirmed 1.crdownload");File.WriteAllText(load+@"\копия.txt","");File.Move(load+@"\копия.txt",load+@"\копия 2.txt");Wait(1100);Checks.Is(came.Count==0,"an unfinished download and ordinary copies are not news");
  File.Move(load+@"\Unconfirmed 1.crdownload",load+@"\Отчёт за год.pdf");Checks.Is(Soon(()=>came.Count==1,2500)&&came[0].Single().EndsWith("Отчёт за год.pdf"),"a finished one is");
  came.Clear();foreach(string n in new[]{"a.zip","b.zip"}){File.WriteAllText(load+"\\"+n+".part","");File.Move(load+"\\"+n+".part",load+"\\"+n);}Checks.Is(Soon(()=>came.Count==1,2500)&&came[0].Count==2,"two that end together are one piece of news");
  Checks.Is(Arrivals.Risky("a.EXE")&&Arrivals.Risky("a.js")&&Arrivals.Risky("a.iso")&&!Arrivals.Risky("a.pdf")&&!Arrivals.Risky("a.zip"),"a downloaded program is never started by the click");
  Arrivals.Came-=ear;opt.Island=opt.Arrivals=true;bar.retired=true;bar.Close();bars.Clear();bar=new Luna(Forms.Screen.FromPoint(Forms.Cursor.Position));bar.Opacity=0;bars.Add(bar);bar.Show();bar.Place();Wait(250);
  TellArrived(new List<string>{load+@"\Отчёт за год.pdf"});Checks.Is(Soon(()=>bar.island!=null&&bar.island.Shown,4000)&&bar.island.Text=="Файл скачан"&&bar.island.Key=="arrived","the capsule says so");Wait(400);Save((FrameworkElement)bar.island.Content,"arrived.png");Wait(3300);Checks.Is(bar.island.Shown,"long enough to take the file");
  came.Clear();Arrivals.Came+=ear;Arrivals.Stop();File.WriteAllText(load+@"\c.part","");File.Move(load+@"\c.part",load+@"\c.txt");Wait(1100);Checks.Is(came.Count==0,"switched off, it is silent");
  bar.retired=true;bar.Close();Directory.Delete(home,true);
 }
 static DragEventArgs Dragged(RoutedEvent what,UIElement over,params string[] files){
  var data=new DataObject();var list=new System.Collections.Specialized.StringCollection();list.AddRange(files);data.SetFileDropList(list);
  var e=(DragEventArgs)typeof(DragEventArgs).GetConstructors(System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance)[0].Invoke(new object[]{data,DragDropKeyStates.None,DragDropEffects.Copy|DragDropEffects.Move|DragDropEffects.Link,over,new Point(5,5)});
  e.RoutedEvent=what==DragDrop.DropEvent?DragDrop.PreviewDropEvent:DragDrop.PreviewDragOverEvent;over.RaiseEvent(e);e.RoutedEvent=what;over.RaiseEvent(e);return e;}
 public static void ShelfChecks(){
  new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};testing=true;binInTests=true;opt=Profile.LoadOptions();opt.Hide=0;opt.Bin=true;pins=Profile.LoadPins();
  string home=Paths.Data+"files";if(Directory.Exists(home))Directory.Delete(home,true);Directory.CreateDirectory(home+@"\one");Directory.CreateDirectory(home+@"\two\папка");
  var made=new List<string>();foreach(string n in new[]{@"one\Отчёт за декабрь.txt",@"two\данные.csv",@"two\заметка.md"}){File.WriteAllText(home+"\\"+n,n);made.Add(home+"\\"+n);}
  string picture=home+@"\one\закат.png";{var d=new System.Windows.Media.DrawingVisual();using(var c=d.RenderOpen())c.DrawRectangle(Fade("#FF8A4C","#5B3FA8"),null,new Rect(0,0,300,200));var r=new RenderTargetBitmap(300,200,96,96,System.Windows.Media.PixelFormats.Pbgra32);r.Render(d);var e=new PngBitmapEncoder();e.Frames.Add(BitmapFrame.Create(r));using(var s=File.Create(picture))e.Save(s);}made.Add(picture);made.Add(home+@"\two\папка");
  var bar=new Luna(Forms.Screen.PrimaryScreen);bar.Opacity=0;bars.Add(bar);bar.Show();bar.Place();Wait(200);int count=bar.items.Count;Checks.Is(!bar.items.Contains(ShelfTile),"an empty shelf is not seen");
  var over=Dragged(DragDrop.DragOverEvent,bar,made[0]);Wait(300);int at=bar.items.IndexOf(ShelfTile);Checks.Is(at==bar.items.Count-2&&IsBin(bar.items.Last())&&over.Effects==DragDropEffects.Copy,"it comes while a file is held over the dock, before the bin");
  Checks.Is(Soon(()=>!bar.items.Contains(ShelfTile),2500),"and goes when the file is taken elsewhere");
  Dragged(DragDrop.DragOverEvent,bar,made[0]);Wait(200);var tile=bar.buttons[bar.items.IndexOf(ShelfTile)];var drop=Dragged(DragDrop.DropEvent,tile,made[0],made[1]);Wait(200);
  Checks.Is(Shelf.Now.SequenceEqual(made.Take(2))&&drop.Effects==DragDropEffects.Copy,"two files are put on it, their program hears of a copy and deletes nothing");
  drop=Dragged(DragDrop.DropEvent,bar,made[2],made[3],made[0],home+@"\нет.txt");Wait(200);Checks.Is(Shelf.Now.SequenceEqual(made.Take(4))&&drop.Effects==DragDropEffects.Copy,"files dropped beside the icons come here too, none twice, none that is not there");
  Shelf.Add(new[]{made[4]});Wait(1300);Checks.Is(bar.items.Contains(ShelfTile)&&bar.items.Count==count+1&&File.ReadAllLines(Paths.Data+"shelf.txt").SequenceEqual(made)&&made.All(Shelf.There),"it stays while something is on it, the files are where they were");
  int pinned=pins.Count;string app=home+@"\one\app.exe";File.Copy(Environment.GetFolderPath(Environment.SpecialFolder.System)+@"\where.exe",app);Dragged(DragDrop.DropEvent,bar,app);Wait(200);Checks.Is(pins.Count==pinned+1&&Shelf.Now.Count==5,"a program is pinned as before");pins.RemoveAt(pins.Count-1);Save();Wait(100);
  tile=bar.buttons[bar.items.IndexOf(ShelfTile)];

  var parcel=Parcel(made);var read=new DataObject(parcel);var got=(string[])read.GetData(DataFormats.FileDrop);Checks.Is(got!=null&&got.OrderBy(x=>x).SequenceEqual(made.OrderBy(x=>x))&&read.GetDataPresent("Shell IDList Array"),"everything travels as one parcel, as from Explorer, from different folders: "+(got==null?0:got.Length));
  bar.SelectTask(ShelfTile,tile);var body=(FrameworkElement)bar.folder.Child;body.Opacity=0;Wait(300);Checks.Is(bar.folder!=null&&bar.folder.IsOpen&&bar.shelfWatch!=null,"a click opens the panel");
  Checks.Is(Soon(()=>made.All(f=>Shelf.Pictures.ContainsKey(f)&&Shelf.Pictures[f]!=null),8000)&&Shelf.Pictures[picture].PixelWidth>Shelf.Pictures[picture].PixelHeight*1.3,"every file has a picture, a photo shows itself");
  Shelf.Remove(new[]{made[1]});Wait(100);Checks.Is(bar.folder!=null&&Shelf.Now.Count==4,"one can be taken off, the panel stays open");bar.SelectTask(ShelfTile,tile);Wait(400);Checks.Is(bar.folder==null&&bar.shelfWatch==null,"a second click closes it");
  var front=new WindowInteropHelper(bar).Handle;if(settle==null)settle=new DispatcherTimer();WindowChanged(IntPtr.Zero,3,front,0,0,0,0);bar.SelectTask(ShelfTile,tile);((FrameworkElement)bar.folder.Child).Opacity=0;Wait(150);WindowChanged(IntPtr.Zero,3,front,0,0,0,0);Wait(300);bool kept1=bar.folder!=null&&bar.folder.IsOpen;WindowChanged(IntPtr.Zero,3,new IntPtr(0x7FFF0001),0,0,0,0);Checks.Is(kept1&&Soon(()=>bar.folder==null,800),"the same window coming back to the front leaves the panel open, another one closes it");
  for(int theme=0;theme<2;theme++){opt.Theme=theme;Save(bar.ShelfSheet(),"shelf"+theme+".png");bar.LeaveShelf();}
  foreach(int look in new[]{0,1,2})for(int theme=0;theme<2;theme++){opt.Theme=theme;opt.Tiles=look;var row=new System.Windows.Controls.StackPanel{Orientation=System.Windows.Controls.Orientation.Horizontal,Background=Paint(theme==1?"#E6EAF4":"#2A2C38")};foreach(var p in new[]{pins[0],ShelfTile,BinTile}){var one=Tile(p,64);one.Margin=new Thickness(8);row.Children.Add(one);}var kept=Shelf.Now.ToList();Save(row,"shelf-tile"+look+theme+".png");if(look==2){Shelf.Now.Clear();var empty=Tile(ShelfTile,64);Shelf.Now.AddRange(kept);Save(empty,"shelf-empty"+theme+".png");}}opt.Theme=0;opt.Tiles=0;
  File.Delete(made[0]);Shelf.Clean();Checks.Is(Soon(()=>Shelf.Now.Count==3,2000),"a file that has gone leaves the shelf");Shelf.Now.Add(@"Q:\на флешке.txt");Shelf.Clean();Wait(500);Checks.Is(Shelf.Now.Count==4,"a file of an unplugged disk waits");
  Shelf.Leaving=true;Checks.Is(!Accepts(ShelfTile,new[]{made[2]})&&Dragged(DragDrop.DropEvent,bar,made[2]).Effects==DragDropEffects.None,"what leaves the shelf does not fall back on it");Shelf.Leaving=false;
  Shelf.Remove(Shelf.Now.ToList());Wait(400);Checks.Is(!bar.items.Contains(ShelfTile)&&!File.Exists(Paths.Data+"shelf.txt")&&made.Skip(1).All(Shelf.There),"cleared, it goes away and the files stay");
  opt.Shelf=false;over=Dragged(DragDrop.DragOverEvent,bar,made[2]);Wait(200);Dragged(DragDrop.DropEvent,bar,made[2]);Wait(200);Checks.Is(!bar.items.Contains(ShelfTile)&&Shelf.Now.Count==0,"switched off, it never comes");
  bar.retired=true;bar.Close();Directory.Delete(home,true);
 }
 public static void ExtraChecks(){
  new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};testing=true;opt=Profile.LoadOptions();opt.Hide=0;pins=Profile.LoadPins();
  // Commands of real applications: counted, not printed.
  int with=0,commands=0;bool files=true,quiet=true;long worst=0;
  foreach(var p in pins.Where(x=>!IsGroup(x))){var t=Stopwatch.StartNew();var l=Jump.Ask(p,IntPtr.Zero);worst=Math.Max(worst,t.ElapsedMilliseconds);if(l.Tasks.Count>0)with++;commands+=l.Tasks.Count;files&=l.Tasks.All(e=>File.Exists(e.Target)&&e.Title.Length>0);quiet&=Jump.RecentAllowed||l.Recent.Count==0;}
  Checks.Is(with>0&&files,commands+" commands of "+with+" applications, slowest menu "+worst+" ms");
  Checks.Is(quiet,"recent files follow the Windows switch (now "+(Jump.RecentAllowed?"on":"off")+")");

  var bar=new Luna(Forms.Screen.PrimaryScreen);bar.Opacity=0;bars.Add(bar);bar.Show();bar.Place();Wait(200);
  int count=pins.Count;var names=pins.Select(p=>p[0]).ToList();var one=pins[4];var two=pins[5];var three=pins[6];
  NewGroup(one);Wait(150);var g=pins[4];Checks.Is(IsGroup(g)&&pins.Count==count&&bar.items.Contains(g),"a folder takes the place of the icon");
  IntoGroup(two,g);Wait(100);g=pins[4];IntoGroup(three,g);Wait(400);g=pins[4];
  Checks.Is(pins.Count==count-2&&Inside(g).SequenceEqual(new[]{one,two,three})&&bar.buttons.Count==pins.Count+PinOffset,"two more icons move inside");
  Checks.Is(Pinned(NameFor(two)),"an application in a folder gets no second icon");
  running[NameFor(two)]=new IntPtr(1);opt.Dots=true;bar.Check();Wait(260);Checks.Is(bar.dots[bar.items.IndexOf(g)].Opacity==1,"the strip of the folder shows a running application inside");running.Clear();
  var again=Profile.LoadPins();var saved=again[4];
  Checks.Is(again.Count==count-2&&IsGroup(saved)&&Inside(saved).Select(p=>p[0]).SequenceEqual(new[]{one[0],two[0],three[0]}),"the folder is there after a restart");
  Save(bar.FolderSheet(saved),"folder.png");pins=again;Refresh();Wait(100);
  var tile=bar.buttons[bar.items.IndexOf(saved)];bar.OpenFolder(saved,tile);var body=(FrameworkElement)bar.folder.Child;body.Opacity=0;Wait(300);
  var c=body.PointToScreen(new Point(body.ActualWidth/2,body.ActualHeight));var m=tile.PointToScreen(new Point(tile.ActualWidth/2,0));
  Checks.Is(Math.Abs(c.X-m.X)<3&&c.Y<m.Y&&m.Y-c.Y<60,"it opens centred above its icon, gap "+(m.Y-c.Y).ToString("0")+" px");bar.CloseFolder();Wait(260);Checks.Is(bar.folder==null,"and closes");
  bar.Menu(pins[2]);bar.popup.Opacity=0;Wait(250);
  {var look=(FrameworkElement)System.Windows.Media.VisualTreeHelper.GetChild(bar.popup,0);bar.popup.Opacity=1;var image=new System.Windows.Media.Imaging.RenderTargetBitmap((int)bar.popup.ActualWidth,(int)bar.popup.ActualHeight,96,96,System.Windows.Media.PixelFormats.Pbgra32);image.Render(look);
   var png=new System.Windows.Media.Imaging.PngBitmapEncoder();png.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(image));using(var f=File.Create(Paths.Data+"menu.png"))png.Save(f);}
  bar.popup.IsOpen=false;Wait(100);

  Profiles.Save(Profiles.FileOf("Проба"));int size=opt.Size;
  Dissolve(saved);Wait(150);Checks.Is(pins.Select(p=>p[0]).SequenceEqual(names),"a dissolved folder returns the icons in the old order");
  opt.Size=70;opt.Theme=2;opt.Store(Paths.Data);Profile.SavePins(pins);
  Profiles.Load(Profiles.FileOf("Проба"));opt=Profile.LoadOptions();pins=Profile.LoadPins();
  Checks.Is(opt.Size==size&&pins.Count==count-2&&IsGroup(pins[4])&&Inside(pins[4]).Count==3,"a loaded profile brings back settings, icons and the folder");
  Profiles.Load(Profiles.FileOf(Profiles.Previous));opt=Profile.LoadOptions();pins=Profile.LoadPins();
  Checks.Is(opt.Size==70&&pins.Count==count,"the state before loading can be returned");
  string evil=Paths.Data+"evil.luna";File.Delete(evil);using(var z=System.IO.Compression.ZipFile.Open(evil,System.IO.Compression.ZipArchiveMode.Create)){using(var w=new StreamWriter(z.CreateEntry("../../outside.txt").Open()))w.Write("x");using(var w=new StreamWriter(z.CreateEntry("style.xml").Open()))w.Write("<broken");using(var w=new StreamWriter(z.CreateEntry("pins.tsv").Open()))w.Write("bad");}
  bool refused=false;try{Profiles.Load(evil);}catch{refused=true;}
  Checks.Is(refused&&Profile.LoadOptions().Size==70&&Profile.LoadPins().Count==count&&!File.Exists(Path.GetFullPath(Paths.Data+"../../outside.txt")),"a damaged or hostile profile changes nothing");
  Checks.Is(Directory.GetDirectories(Paths.Data,"import-*").Length==0,"no temporary files are left");

  string helper=Paths.Root+"LunaArgs.exe",result=Paths.Root+"args.txt",link=Paths.Data+"open with.lnk",doc=Paths.Data+"Мой файл 1.txt";File.Copy(Paths.Root+"Checks.exe",helper,true);File.Delete(result);File.WriteAllText(doc,"x");
  dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));dynamic s=shell.CreateShortcut(link);s.TargetPath=helper;s.Arguments="window 0 0 args own";s.WindowStyle=7;s.Save();
  var pin=new[]{"Args",link,link,"LunaArgs"};Checks.Is(Accepts(pin,new[]{doc})&&!Accepts(pin,new[]{helper})&&!Accepts(StartTile,new[]{doc}),"documents go to the program, programs are pinned as before");
  bar.OpenFiles(pin,new[]{doc});Checks.Is(Soon(()=>File.Exists(result))&&Soon(()=>{try{return File.ReadAllLines(result).SequenceEqual(new[]{"own",doc});}catch{return false;}}),"a dropped file opens through a shortcut, its own arguments are kept");
  string inbox=Paths.Data+@"inbox\";Directory.CreateDirectory(inbox);File.Delete(inbox+Path.GetFileName(doc));bar.OpenFiles(new[]{"Inbox",inbox.TrimEnd('\\'),"","-"},new[]{doc});
  Checks.Is(Soon(()=>File.Exists(inbox+Path.GetFileName(doc)))&&File.Exists(doc),"a file dropped on a folder is copied, the original stays");

  opt.Bounce=true;var target=bar.items[3];var jumper=bar.buttons[3];bar.Bounce(target);double top=0;for(int i=0;i<30;i++){Wait(15);top=Math.Min(top,jumper.RenderTransform.Value.OffsetY);}
  Checks.Is(top<-8&&jumping.Count==1,"the icon jumps while the program starts ("+top.ToString("0")+" px)");
  windows[NameFor(target)]=new List<IntPtr>{new IntPtr(77)};LandOpened();Wait(250);Checks.Is(jumping.Count==0&&jumper.RenderTransform.Value.OffsetY==0,"and lands when its window appears");windows.Clear();
  opt.Round=0;opt.Shade=0;bar.Place();Checks.Is(bar.panels[0].CornerRadius.TopLeft==0&&bar.panels[0].Effect==null,"corners and shadow follow the settings");
  opt.Round=65;opt.Shade=29;bar.Place();Checks.Is(Math.Abs(bar.panels[0].CornerRadius.TopLeft-bar.ph*.325)<.01,"default corners are the same as before");
  bar.retired=true;bar.Close();
 }
 public static void UpdateChecks(bool online){
  opt=Profile.LoadOptions();string setup=Paths.Root+"LunaSetup.exe",place=Paths.Data+"program";Directory.CreateDirectory(place);File.WriteAllText(place+@"\LunaDock.exe","old");File.WriteAllText(place+@"\LunaShell.exe","old");Update.Target=place;
  Action done=()=>{for(int i=0;i<1000&&Update.Busy;i++)Thread.Sleep(40);};
  if(!online){
   var bytes=File.ReadAllBytes(setup);string hash;using(var sha=System.Security.Cryptography.SHA256.Create())hash=BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-","");
   string version=FileVersionInfo.GetVersionInfo(setup).FileVersion;version=version.Substring(0,version.LastIndexOf('.'));
   string link="https://github.com/"+Update.Source+"/releases/download/v1/LunaSetup.exe";
   Func<string,string,string,string,string> answer=(tag,url,sum,more)=>"{\"tag_name\":\""+tag+"\","+more+"\"assets\":[{\"name\":\"LunaSetup.exe\",\"browser_download_url\":\""+url+"\",\"digest\":"+(sum==null?"null":"\"sha256:"+sum+"\"")+"}]}";
   Checks.Is(Update.Parse(answer("v"+version,link,hash,""))!=null,"a proper release is understood");
   Checks.Is(Update.Parse(answer("v9.0.0","https://example.com/LunaSetup.exe",hash,""))==null,"a file from another address is refused");
   Checks.Is(Update.Parse(answer("v9.0.0",link,null,""))==null,"a file without a checksum is refused");
   Checks.Is(Update.Parse(answer("v9.0.0",link,hash,"\"prerelease\":true,"))==null&&Update.Parse(answer("next",link,hash,""))==null,"drafts and unclear versions are ignored");
   string json=null;byte[] file=bytes;Update.Get=u=>u.StartsWith("https://api.")?System.Text.Encoding.UTF8.GetBytes(json):file;
   json=answer("v3.0.0",link,hash,"");Update.Check();done();Checks.Is(Update.Found==null,"the same version is not offered");
   json=answer("v2.9.9",link,hash,"");Update.Check();done();Checks.Is(Update.Found==null,"an older version is not offered");
   json=answer("v"+version,link,hash,"");Update.Check();done();Checks.Is(Update.Found!=null,"a newer version is offered: "+Update.Message);
   file=bytes.Take(bytes.Length-1).ToArray();Update.Install();done();Checks.Is(File.ReadAllText(place+@"\LunaDock.exe")=="old","a damaged download changes nothing: "+Update.Message);
   file=bytes;json=answer("v9.0.0",link,hash,"");Update.Check();done();Update.Install();done();Checks.Is(File.ReadAllText(place+@"\LunaDock.exe")=="old","a file of another version changes nothing: "+Update.Message);
   json=answer("v"+version,link,hash,"");Update.Get=u=>{if(u.StartsWith("https://api."))throw new System.Net.WebException("",System.Net.WebExceptionStatus.NameResolutionFailure);return file;};Update.Check();done();Checks.Is(Update.Message=="Нет связи с GitHub","without a network: "+Update.Message);
   Update.Get=u=>u.StartsWith("https://api.")?System.Text.Encoding.UTF8.GetBytes(json):file;
  }
  Update.Check();done();var offered=Update.Found;Checks.Is(offered!=null,(online?"GitHub answers: ":"")+Update.Message);if(offered==null)return;
  Update.Install();done();
  var now=FileVersionInfo.GetVersionInfo(place+@"\LunaDock.exe");Checks.Is(now.FileMajorPart==offered.Number.Major&&now.FileMinorPart==offered.Number.Minor&&now.FileBuildPart==offered.Number.Build,"downloaded, verified and installed: "+now.FileVersion);
  string copy=File.ReadAllText(place+@"\last-backup.txt");Checks.Is(File.ReadAllText(copy+@"\LunaDock.exe")=="old","the previous version is kept for return");
 }
 static void Shot(FrameworkElement e,string name){
  var image=new System.Windows.Media.Imaging.RenderTargetBitmap((int)Math.Ceiling(e.ActualWidth),(int)Math.Ceiling(e.ActualHeight),96,96,System.Windows.Media.PixelFormats.Pbgra32);image.Render(e);
  var png=new System.Windows.Media.Imaging.PngBitmapEncoder();png.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(image));using(var f=File.Create(Paths.Data+name))png.Save(f);}
 static void Dress(Luna bar){FollowTheme();bar.ClearTiles();bar.SetItems(AllItems());bar.Place();Wait(60);}
 public static void LookChecks(){
  still=true;
  new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};testing=true;binInTests=true;opt=Profile.LoadOptions();opt.Hide=0;opt.Dots=true;opt.DotsHere=false;opt.Media=false;opt.Bell=true;OwnIcons.Forget();pins=Profile.LoadPins();
  // Nothing changes by itself: the look of 3.2 stays.
  var plain=new Options();Checks.Is(plain.Auto==0&&plain.Accent==0&&plain.Tiles==0&&plain.Mark==0&&plain.Snow==0&&plain.Speed==1&&!plain.ActiveAccent&&!plain.Labels,"every new setting is off until chosen");
  opt.Theme=0;Checks.Is(Accent=="#AC98FF"&&Back("a","b","c")=="c","usual colours are the same as before");
  var bar=new Luna(Forms.Screen.PrimaryScreen);bar.Opacity=0;bars.Add(bar);bar.Show();bar.Place();Wait(200);double height=bar.ph,used=bar.status.Used;
  running["msedge"]=running["Discord"]=running["Telegram"]=new IntPtr(1);windows["Discord"]=new List<IntPtr>{GetForegroundWindow()};
  Action<string> photo=name=>{bar.Check();bar.Draw();Wait(40);var c=new System.Windows.Controls.Canvas{Width=1180,Height=112,Background=Fade("#6B5BB8","#E79AA0")};
   var a=new System.Windows.Media.Imaging.RenderTargetBitmap((int)bar.Width,(int)bar.Height,96,96,System.Windows.Media.PixelFormats.Pbgra32);a.Render(bar.canvas);
   var f=(FrameworkElement)bar.status.Content;var b=new System.Windows.Media.Imaging.RenderTargetBitmap((int)f.ActualWidth,(int)f.ActualHeight,96,96,System.Windows.Media.PixelFormats.Pbgra32);b.Render(f);
   double from=bar.start-14;At(c,new System.Windows.Controls.Image{Source=a},-from,112-bar.Height+2);
   var side=Box(0,null);side.Width=f.ActualWidth;side.Height=f.ActualHeight;side.Background=new System.Windows.Media.ImageBrush(b);At(c,side,1180-f.ActualWidth,112-bar.Height+2+bar.edge+bar.ph-f.ActualHeight+8);Save(c,name);};

  var mine=new Options();CopyLook(opt,mine);opt.Gap=13;opt.Round=33;var hand=new Options();CopyLook(opt,hand);
  int k=0;foreach(var s in Styles){Wear(s);Dress(bar);photo("style"+k+++".png");Checks.Is(SameLook(Styled(s),opt)&&bar.panels.Count>0&&bar.buttons.Count==bar.items.Count,"style "+s.Name);}
  Checks.Is(HasMine,"the look made by hand is put aside");WearMine();Checks.Is(SameLook(opt,hand),"and comes back unchanged");
  int size=opt.Size;Wear(Styles[4]);Checks.Is(opt.Size==size&&opt.Edge==0,"a style does not touch size and place");CopyLook(mine,opt);Dress(bar);

  opt.Accent=3;opt.AccentColor="#101010";opt.Theme=0;Checks.Is(Light(Parse(Accent,"#000000"))>=.4,"an accent too dark for the panel is made visible: "+Accent);
  opt.Theme=1;opt.AccentColor="#FFFFCC";Checks.Is(Light(Parse(Accent,"#FFFFFF"))<=.57,"and one too light as well: "+Accent);opt.Theme=0;
  opt.Accent=1;Checks.Is(WindowsAccent()!=null,"accent of Windows is read: "+Accent);opt.Accent=0;
  var red=new System.Windows.Media.Imaging.WriteableBitmap(40,40,96,96,System.Windows.Media.PixelFormats.Bgra32,null);var px=new byte[6400];for(int i=0;i<px.Length;i+=4){bool hot=i%16==0;px[i]=(byte)(hot?30:128);px[i+1]=(byte)(hot?40:128);px[i+2]=(byte)(hot?230:128);px[i+3]=255;}red.WritePixels(new Int32Rect(0,0,40,40),px,160,0);
  var tone=ToneOf(red);Checks.Is(tone!=null&&tone.Value.R>tone.Value.G*2,"the lively colour of a cover is found: "+(tone==null?"-":Hex(tone.Value)));for(int i=0;i<px.Length;i++)px[i]=(byte)(i%4==3?255:128);red.WritePixels(new Int32Rect(0,0,40,40),px,160,0);Checks.Is(ToneOf(red)==null,"a grey cover keeps the usual accent");
  opt.Auto=2;opt.Tint="#F2E9D8";FollowTheme();bool day=opt.Theme==1;opt.Tint="#14302A";FollowTheme();Checks.Is(day&&opt.Theme==0,"text turns dark on a light colour and light on a dark one");Dress(bar);photo("tint.png");opt.Tint="broken";Dress(bar);Checks.Is(true,"a damaged colour does no harm");opt.Auto=1;FollowTheme();Checks.Is(opt.Theme==(WindowsLight()?1:0),"the theme follows Windows");opt.Auto=0;opt.Theme=0;

  opt.ActiveAccent=true;opt.Accent=3;opt.AccentColor="#FF4FD8";Dress(bar);bar.Check();var front=bar.dots[bar.items.FindIndex(p=>NameFor(p)=="Discord")];var other=bar.dots[bar.items.FindIndex(p=>NameFor(p)=="msedge")];
  Checks.Is(front.Background.ToString()==Paint(Accent).ToString()&&other.Background.ToString()==Paint(DotColor).ToString(),"only the program in front has the accent");
  Checks.Is(other.Height==2&&Parse(other.Background.ToString(),"#FFFFFF").A==128&&Parse(AttentionColor,"#00FFFFFF").A==255,"the line is thin and pale, a request for attention stays bright");opt.Accent=3;opt.AccentColor="#7A7877";bar.Check();Checks.Is(front.Background.ToString()==Paint("#AC98FF").ToString(),"a grey accent does not dim it");opt.ActiveAccent=false;opt.Accent=0;

  opt.Labels=true;opt.Divider=true;var extra=new[]{"Блокнот",@"C:\Windows\notepad.exe",@"C:\Windows\notepad.exe","notepad"};bar.ClearTiles();var more=AllItems();more.Insert(more.Count-1,extra);bar.SetItems(more);bar.Place();Wait(80);
  Checks.Is(bar.captions.Count==bar.items.Count&&bar.ph==height+14,"names under the icons need 14 px");Checks.Is(bar.divider!=null&&bar.divider.IsVisible,"a line stands before the program that is only open");photo("labels.png");
  double at=System.Windows.Controls.Canvas.GetLeft(bar.divider);int cut=PinOffset+pins.Count;Checks.Is(at>System.Windows.Controls.Canvas.GetLeft(bar.buttons[cut-1])+bar.icon&&at<System.Windows.Controls.Canvas.GetLeft(bar.buttons[cut]),"between the two icons");
  opt.Labels=false;opt.Divider=false;Dress(bar);Checks.Is(bar.captions.Count==0&&bar.ph==height,"and everything goes back");

  opt.Snow=2;Dress(bar);Checks.Is(bar.caps.Count==bar.panels.Count,"snow lies on the dock");photo("snow.png");opt.Theme=1;opt.Split=true;Dress(bar);photo("snow-light.png");Checks.Is(bar.caps.Count==bar.panels.Count&&bar.panels.Count>1,"on every island");opt.Split=false;opt.Theme=0;
  int kids=bar.canvas.Children.Count;bar.snowed=default(DateTime);bar.Flakes();Checks.Is(bar.canvas.Children.Count==kids+26,"flakes fall when the pointer comes");Checks.Is(Soon(()=>bar.canvas.Children.Count==kids,6000),"and are gone afterwards");
  Checks.Is(Holidays(new DateTime(2026,12,31))&&Holidays(new DateTime(2027,1,7))&&!Holidays(new DateTime(2027,3,1)),"holidays end by themselves");opt.Snow=0;Dress(bar);Checks.Is(bar.caps.Count==0,"no snow when switched off");

  opt.Bell=false;opt.BlockHidden="snip,desk";Checks.Is(new Status().Used==326,"without the new symbols the block is exactly as wide as in 3.2");opt.Bell=true;opt.BlockHidden="";
  opt.Block="gear,clock,sound,net";opt.BlockHidden="lang,tray";Dress(bar);Checks.Is(bar.status.Used==used-80&&Status.Order()[0]=="gear","hidden symbols free their place, order is kept");opt.ClockSeconds=true;Dress(bar);bar.status.SetClock(new DateTime(2026,12,30,22,22,22));photo("block.png");
  opt.HideDate=true;opt.BlockHidden="tray,lang,net,snip,sound,bell,clock,gear,desk";Dress(bar);bar.status.Tick();Checks.Is(bar.status.Used==44,"even an empty block works");opt.Block="rubbish,,";opt.BlockHidden="";opt.HideDate=opt.ClockSeconds=false;Dress(bar);Checks.Is(bar.status.Used==used,"a damaged order is repaired");

  opt.OtherSize=80;var second=Forms.Screen.AllScreens.FirstOrDefault(x=>!x.Primary);if(second!=null){var two=new Luna(second);two.Opacity=0;two.Show();two.Place();Wait(80);Checks.Is(Math.Abs(two.icon-bar.icon*.8)<.01,"the other monitor has its own size");two.retired=true;two.Close();}opt.OtherSize=100;

  // Icons of one's own
  string picture=Paths.Data+"own.png";using(var b=new System.Drawing.Bitmap(600,300)){using(var g=System.Drawing.Graphics.FromImage(b))g.Clear(System.Drawing.Color.OrangeRed);b.Save(picture);}
  var pin=pins[3];OwnIcons.Set(pin,picture);OwnIcons.Set(StartTile,picture);var set=OwnIcons.Of(pin);Checks.Is(set!=null&&set.PixelWidth==256&&set.PixelHeight==128,"a picture is taken and made smaller");
  OwnIcons.Forget();Checks.Is(OwnIcons.Has(pin)&&OwnIcons.Of(StartTile)!=null,"it is there after a restart");File.Delete(picture);
  Profiles.Save(Profiles.FileOf("Значки"));OwnIcons.Remove(pin);Checks.Is(!OwnIcons.Has(pin)&&OwnIcons.Has(StartTile),"the usual icon returns");opt.Store(Paths.Data);Profiles.Load(Profiles.FileOf("Значки"));OwnIcons.Forget();Checks.Is(OwnIcons.Of(pin)!=null,"a profile carries the pictures");
  OwnIcons.Set(pin,@"C:\Windows\notepad.exe");Checks.Is(OwnIcons.Of(pin)!=null,"the icon of a program can be taken");bool refused=false;File.WriteAllText(picture,"no picture");try{OwnIcons.Set(pin,picture);}catch{refused=true;}Checks.Is(refused&&OwnIcons.Of(pin)!=null,"a wrong file changes nothing");OwnIcons.Remove(pin);OwnIcons.Remove(StartTile);

  opt.Speed=3;var q=new Spring{x=100};q.Step(0,37*Pace,.006,.3);Checks.Is(q.x==0&&Time(300).TotalMilliseconds<6,"without animation everything is in place at once");opt.Speed=0;Checks.Is(Time(300).TotalMilliseconds==500,"calm speed is slower");opt.Speed=1;Checks.Is(Time(300).TotalMilliseconds==300,"usual speed is unchanged");
  bar.retired=true;bar.Close();
 }
 static System.Windows.Media.Imaging.BitmapSource Written(string text,float size,bool dark,string font="Segoe UI"){
  using(var f=new System.Drawing.Font(font,size))using(var probe=new System.Drawing.Bitmap(4,4)){System.Drawing.SizeF m;using(var g=System.Drawing.Graphics.FromImage(probe))m=g.MeasureString(text,f);
   using(var b=new System.Drawing.Bitmap((int)m.Width+24,(int)m.Height+20)){using(var g=System.Drawing.Graphics.FromImage(b)){g.Clear(dark?System.Drawing.Color.FromArgb(30,31,40):System.Drawing.Color.White);g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;g.DrawString(text,f,dark?System.Drawing.Brushes.WhiteSmoke:System.Drawing.Brushes.Black,10,8);}
    var h=b.GetHbitmap();try{var o=Imaging.CreateBitmapSourceFromHBitmap(h,IntPtr.Zero,Int32Rect.Empty,System.Windows.Media.Imaging.BitmapSizeOptions.FromEmptyOptions());o.Freeze();return o;}finally{DeleteObject(h);}}}}
 [DllImport("gdi32.dll")]static extern bool DeleteObject(IntPtr h);
 static double Right(string want,string got){var a=want.Split(new[]{' ','\n'},StringSplitOptions.RemoveEmptyEntries);var b=(got??"").Split(new[]{' ','\r','\n'},StringSplitOptions.RemoveEmptyEntries).ToList();int hit=0;foreach(var w in a)if(b.Remove(w))hit++;return hit*100.0/a.Length;}
 struct LastInput{public int size;public uint time;}[DllImport("user32.dll")]static extern bool GetLastInputInfo(ref LastInput i);
 public static void MoreChecks(){
  new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};testing=true;opt=Profile.LoadOptions();opt.Hide=0;opt.Speed=1;opt.Media=true;opt.Block=new Options().Block;opt.BlockHidden="";opt.Recent=false;opt.Dots=true;pins=Profile.LoadPins();
  // Reading, on a worker thread as in the program
  Func<System.Windows.Media.Imaging.BitmapSource,string> read=b=>{string t=null;var th=new Thread(delegate(){t=Reader.Text(b);});th.Start();th.Join();return t;};
  Checks.Is(Reader.Ready,"Windows can read text here");
  string both="Привет, это Luna Dock версии 3.5\nHello world, the answer is 42\nСкачайте LunaSetup.exe и откройте Settings";double worst=100;
  foreach(float size in new[]{9f,11f,14f,22f})foreach(bool dark in new[]{false,true}){double ok=Right(both,read(Written(both,size,dark)));worst=Math.Min(worst,ok);Console.WriteLine("info  "+size+" pt"+(dark?", dark":"")+": "+ok.ToString("0")+" % of words");}
  Checks.Is(worst>=80,"Russian and English in one picture, at least "+worst.ToString("0")+" % of words");
  string rus="Съешь ещё этих мягких французских булок да выпей чаю";Checks.Is(Right(rus,read(Written(rus,11,false)))>=88,"Russian: "+read(Written(rus,11,false)));string eng="The quick brown fox jumps over the lazy dog";Checks.Is(Right(eng,read(Written(eng,11,false)))>=88,"English: "+read(Written(eng,11,false)));
  Checks.Is(read(Written(" ",20,false)).Trim()=="","an empty picture gives no text");Checks.Is(Reader.Sense("Привет,")>Reader.Sense("IIPVIBeT,")&&Reader.Sense("Luna")>Reader.Sense("[ипа"),"nonsense is told from words");
  Checks.Is(read(Written("первая строка\nвторая строка",14,false)).Contains("\r\n"),"lines stay lines");

  var bar=new Luna(Forms.Screen.PrimaryScreen);bar.Opacity=0;bars.Add(bar);bar.Show();bar.Place();Wait(420);
  // Picture of the screen
  var area=Forms.Screen.PrimaryScreen.Bounds;var shot=Snip.Grab(new System.Drawing.Rectangle(area.X,area.Y,64,48));Checks.Is(shot.PixelWidth==64&&shot.PixelHeight==48,"the screen can be taken");
  var page=Written(both,22,false);var place=new System.Drawing.Rectangle(area.X,area.Y,page.PixelWidth,page.PixelHeight);
  // What the user sees, on an invented screen
  {var wall=new System.Drawing.Bitmap(1000,520);using(var g=System.Drawing.Graphics.FromImage(wall)){g.Clear(System.Drawing.Color.FromArgb(58,96,140));using(var f=new System.Drawing.Font("Segoe UI",20)){g.FillRectangle(System.Drawing.Brushes.White,120,110,520,300);g.DrawString(both,f,System.Drawing.Brushes.Black,140,130);g.FillRectangle(System.Drawing.Brushes.OrangeRed,700,200,200,160);}}
   var hb=wall.GetHbitmap();var src=Imaging.CreateBitmapSourceFromHBitmap(hb,IntPtr.Zero,Int32Rect.Empty,System.Windows.Media.Imaging.BitmapSizeOptions.FromEmptyOptions());src.Freeze();DeleteObject(hb);var spot=new System.Drawing.Rectangle(area.X,area.Y,1000,520);
   Snip.Frames=new List<RectI>{new RectI{x=area.X+120,y=area.Y+110,r=area.X+640,b=area.Y+410}};var kinds=new[]{Snip.Area,Snip.OneWindow,Snip.Colour};
   for(int i=0;i<3;i++){Snip.Mode=kinds[i];var v=new Overlay(spot,src);Snip.Open=new List<Overlay>{v};v.Show();v.IsHitTestVisible=false;Wait(80);if(i==0){v.Begin(new Point(130,120));v.Look(new Point(600,240));}else v.Look(i==1?new Point(300,300):new Point(702,300));Dispatcher.CurrentDispatcher.Invoke(DispatcherPriority.Render,new Action(delegate{}));
    var root=(FrameworkElement)v.Content;Shot(root,"view"+i+".png");if(i==0){var tag=(System.Windows.Controls.Canvas)root;Checks.Is(tag.Children.OfType<System.Windows.Controls.Border>().Any(b=>b.IsVisible&&b.ActualWidth>50),"the size of the part is shown");}
    if(i==2)Checks.Is(((System.Windows.Controls.Canvas)root).Children.OfType<System.Windows.Controls.Border>().Count(b=>b.IsVisible&&b.ActualHeight>30)==2,"the magnifier and the tools are shown");Snip.Cancel();Wait(40);}}
  Snip.Mode=Snip.Area;var o=new Overlay(place,page);Snip.Open=new List<Overlay>{o};o.Show();Wait(60);o.Begin(new Point(10,8));o.Look(new Point(210,88));Checks.Is(o.Chosen==new Rect(10,8,200,80)&&o.Pixels(o.Chosen).Width==(int)(200*bar.scale),"dragging chooses a part");Save((FrameworkElement)o.Content,"snip.png");
  o.Look(new Point(-50,9999));Checks.Is(o.Chosen.Right<=o.Width&&o.Chosen.Bottom<=o.Height&&o.Chosen.X>=0,"it cannot leave the screen");
  Snip.Frames=new List<RectI>{new RectI{x=area.X+20,y=area.Y+20,r=area.X+120,b=area.Y+90},new RectI{x=area.X,y=area.Y,r=area.X+400,b=area.Y+300}};Checks.Is(o.FrameAt(new Point(30,30)).Width==100/bar.scale&&o.FrameAt(new Point(200,60)).Width>150,"the window under the pointer is found, the front one first");
  Snip.SetMode(Snip.Colour);o.Look(new Point(3,3));Save((FrameworkElement)o.Content,"eye.png");Snip.Cancel();Checks.Is(Snip.Open==null,"it can be called off");Wait(60);
  Checks.Is(Snip.At(page,2,2)==System.Windows.Media.Colors.White&&Snip.At(page,99999,-5)==System.Windows.Media.Colors.White,"the colour of a point is read");var cut=Snip.Limit(new Int32Rect(-20,-20,50,50),page);Checks.Is(cut.X==0&&cut.Width==30,"a part beyond the edge is cut");
  var pack=Snip.Package(shot);Checks.Is(pack.GetDataPresent(DataFormats.Bitmap)&&pack.GetDataPresent("PNG"),"the clipboard gets a picture that every program understands");
  string held=null;bool only=false;try{only=System.Windows.Clipboard.ContainsText()&&!System.Windows.Clipboard.ContainsImage()&&!System.Windows.Clipboard.ContainsFileDropList();if(only)held=System.Windows.Clipboard.GetText();}catch{}
  // The clipboard of the user is used only when its text can be put back, and stays out of the history.
  if(only){Action<DataObject> quiet=d=>d.SetData("ExcludeClipboardContentFromMonitorProcessing",new MemoryStream(new byte[4]));quiet(pack);bool set=Snip.ToClipboard(pack);var back=System.Windows.Clipboard.GetImage();var old=new DataObject(DataFormats.UnicodeText,held);quiet(old);Snip.ToClipboard(old);Checks.Is(set&&back!=null&&back.PixelWidth==64&&System.Windows.Clipboard.GetText()==held,"a picture goes through the real clipboard, the text of the user is back");}else Console.WriteLine("info  the clipboard holds more than text, it is left alone");
  string home=Paths.Data+"pictures",one=Snip.SaveTo(shot,home),two=Snip.SaveTo(shot,home);Checks.Is(one!=two&&File.Exists(one)&&File.Exists(two),"a saved picture never replaces another");
  var card=new SnipCard(bar,page,true);card.Show();card.Appear();Wait(320);Save((FrameworkElement)card.Content,"card.png");Checks.Is(card.Left+card.ActualWidth<=area.Right/bar.scale&&card.Top+card.ActualHeight<=bar.status.Top+1,"the card stands above the clock");card.Got("два слова");Checks.Is(card.State.EndsWith("слов: 2"),card.State);card.Got("");Checks.Is(card.State=="Текста не видно",card.State);card.Leave();Wait(260);Checks.Is(!card.IsVisible,"and leaves");

  // Memory: pictures of whole screens again and again
  {Func<long> mb=()=>{var me=Process.GetCurrentProcess();me.Refresh();return me.PrivateMemorySize64/1048576;};Action round=()=>{var r2=Forms.Screen.PrimaryScreen.Bounds;var v=new Overlay(r2,Snip.Grab(r2));Snip.Open=new List<Overlay>{v};v.Show();Wait(60);Snip.Cancel();Wait(40);};
   for(int i=0;i<3;i++)round();Wait(700);long first=mb();for(int i=0;i<12;i++)round();Wait(700);long last2=mb();Checks.Is(last2-first<40,"twelve more pictures of a screen leave "+(last2-first)+" MB behind ("+first+" to "+last2+")");}

  // Language: asked from a window of another program, as the dock does it
  {var known=Layouts();Checks.Is(known.Length>0&&After(known.Last(),known)==known[0]&&After(new IntPtr(-7),known)==known[0],known.Length+" layouts: "+String.Join(", ",known.Select(LanguageName))+", the choice goes round");
   string helper=Paths.Root+"LunaType.exe";File.Copy(Paths.Root+"Checks.exe",helper,true);var typist=Process.Start(new ProcessStartInfo(helper,"window -6000 -3000 off 1"){UseShellExecute=false,CreateNoWindow=true});IntPtr win=IntPtr.Zero;Soon(()=>{dirty=true;Sample();List<IntPtr> l;if(windows.TryGetValue("LunaType",out l))win=l[0];return win!=IntPtr.Zero;});
   var mine=GetForegroundWindow();var user=LayoutOf(mine);if(known.Length>1&&win!=IntPtr.Zero){var before=LayoutOf(win);var want=After(before,known);SetLanguage(win,want,true);bool changed=Soon(()=>LayoutOf(win)==want,1500);SetLanguage(win,before,true);bool again=Soon(()=>LayoutOf(win)==before,1500);Checks.Is(changed&&again,"a click changes the language of that window, the next one brings it back");
    if(GetForegroundWindow()==mine&&LayoutOf(mine)!=user)SetLanguage(mine,user,true);Wait(250);Checks.Is(GetForegroundWindow()!=mine||LayoutOf(mine)==user,"the language of the user is as before");}
   try{typist.Kill();}catch{}}
  // Notifications are as wide as the block
  {var kept=Notices.Now;string pinned=pins.First(p=>p[1].StartsWith("shell:AppsFolder")&&p[3]=="ChatGPT")[1].Substring(17);Notices.Now=new List<Notices.Item>{new Notices.Item{Id=1,App="ChatGPT",AppId=pinned,Title="Готово",Body="Длинный текст уведомления, который теперь занимает всю ширину правого блока дока.",Time=DateTime.UtcNow}};
   bar.Place();Wait(350);Checks.Is(bar.status.NoticeSheet().Width==bar.status.Used,"notifications are as wide as the block: "+bar.status.Used+" px");Save(bar.status.NoticeSheet(),"wide.png");
   bar.status.Bell();Wait(330);var sheet=bar.status.NoticeBody;double left0=sheet.PointToScreen(new Point(0,0)).X/bar.scale;Checks.Is(Math.Abs(left0-bar.status.PlateLeft)<1&&Math.Abs(sheet.ActualWidth-bar.status.PlateWidth)<1,"and stand exactly above it");
   Media.Now=new Media.State{Active=true,Playing=true,Title="x",Artist="",App=""};bar.status.MediaChanged();Wait(450);left0=sheet.PointToScreen(new Point(0,0)).X/bar.scale;Checks.Is(Math.Abs(left0-bar.status.PlateLeft)<1&&Math.Abs(sheet.ActualWidth-bar.status.PlateWidth)<1,"also when the block opens for the player");bar.status.Bell();Wait(260);bar.status.Click();Wait(330);var loud=Inner(bar.status.Panel);Checks.Is(Math.Abs(loud.PointToScreen(new Point(0,0)).X/bar.scale-bar.status.PlateLeft)<1&&Math.Abs(loud.ActualWidth-bar.status.PlateWidth)<1,"the sound stands exactly above the block too");bar.status.Click();Wait(260);
   opt.Weeks=true;bar.status.Days();Wait(330);var days=bar.status.CalendarBody;Checks.Is(Math.Abs(days.PointToScreen(new Point(0,0)).X/bar.scale-bar.status.PlateLeft)<1&&Math.Abs(days.ActualWidth-bar.status.PlateWidth)<1,"and the calendar, "+days.ActualWidth.ToString("0")+" px");Shot(days,"days-weeks.png");bar.status.Days();Wait(260);opt.Weeks=false;bar.status.Days();Wait(330);Shot(bar.status.CalendarBody,"days.png");bar.status.Days();Wait(260);Media.Now=new Media.State();bar.status.MediaChanged();Notices.Now=kept;Wait(350);}

  // All windows
  int cols;double w1=Switcher.Fit(1,2200,1100,out cols);Checks.Is(cols==1&&w1==330,"one window, one card");double w9=Switcher.Fit(9,2200,1100,out cols);Checks.Is(cols*w9<=2200&&((9+cols-1)/cols)*(w9/1.6+34)<=1101,"nine cards fit: "+cols+" in a row, "+w9.ToString("0")+" px");Switcher.Fit(40,2200,1100,out cols);Checks.Is(cols>=6,"forty as well");
  AllWindows(false);if(switcher==null)Console.WriteLine("info  no open windows");else{var sw=switcher;Wait(260);int n=sw.Count;Checks.Is(n>0&&sw.Pictures>0,n+" windows, "+sw.Pictures+" live pictures");Shot((FrameworkElement)sw.Content,"all.png");int from=sw.Selected;sw.Step(-1);Checks.Is(sw.Selected==(from-1+n)%n,"the choice goes round");Wait(220);
   var b=sw.Left+sw.Width;Checks.Is(sw.Left>=area.X/bar.scale-area.Width*4&&sw.ActualWidth>0&&sw.ActualHeight<=Forms.Screen.PrimaryScreen.WorkingArea.Height,"it fits on the screen");sw.Leave();Wait(260);Checks.Is(switcher==null,"and closes");}

  // Living capsule
  Media.Now=new Media.State{Active=true,Playing=true,Title="Песня",Artist="Группа",App="Плеер",Length=200,Position=50,Stamp=Stopwatch.GetTimestamp(),CanNext=true,CanSeek=true};bar.status.MediaChanged();
  bar.Say("track",Symbol("\uE8D6",15,"#FFFFFF"),"Песня","Группа",-1);Wait(380);var isle=bar.island;double narrow=isle.Room.Width;
  bar.Say("volume",Symbol("\uE994",18,"#FFFFFF"),"Громкость",null,.4);Wait(300);Checks.Is(isle.Key=="volume"&&isle.Beside=="track","the song waits in a circle beside the volume");Shot((FrameworkElement)isle.Content,"pair.png");
  isle.Swap();Checks.Is(isle.Key=="track"&&isle.Beside=="volume","a click changes their places");Wait(250);
  Checks.Is(isle.Expand(),"the song opens");Wait(70);double half=isle.Room.Height;Wait(400);var room=isle.Room;Checks.Is(half>46&&half<room.Height&&Math.Abs(room.Width-326)<1&&room.Height>150,"and grows into a player: "+half.ToString("0")+" of "+room.Height.ToString("0")+" px");Shot((FrameworkElement)isle.Content,"open.png");Checks.Is(room.Height+32<=isle.Height,"it fits its window");
  isle.Collapse();Wait(420);Checks.Is(!isle.Expanded&&Math.Abs(isle.Room.Height-46)<.5,"and closes again");Checks.Is(Soon(()=>!isle.IsVisible,8000),"and leaves by itself");
  bar.Say("a",new System.Windows.Controls.Border(),"a",null,-1);Wait(100);bar.Say("b",new System.Windows.Controls.Border(),"b",null,.5);Wait(1700);Checks.Is(isle.Key=="a"&&isle.Beside=="","when the newer one ends, the older one returns");isle.Leave();Wait(260);Media.Now=new Media.State();bar.status.MediaChanged();

  // Right block: new symbols find their places in an old order
  opt.Block="tray,lang,net,sound,bell,clock,gear";Checks.Is(String.Join(",",Status.Order())=="tray,usb,lang,net,snip,mic,sound,bell,clock,gear,desk","new symbols take their places in the order of 3.4");opt.Block="gear,clock,sound";Checks.Is(Status.Order().Count==11&&Status.Order().IndexOf("gear")<Status.Order().IndexOf("clock"),"an order made by hand is kept");opt.Block=new Options().Block;
  bar.Place();Wait(350);double used=bar.status.Used;Usb.Set(new List<Usb.Drive>());Usb.Set(new List<Usb.Drive>{new Usb.Drive{Letter="X:",Label="Работа"}});Wait(120);Checks.Is(bar.status.Used==used+40&&Usb.Name(Usb.Now[0])=="Работа (X:)","a drive brings its symbol");Usb.Set(new List<Usb.Drive>());Wait(120);Checks.Is(bar.status.Used==used,"and takes it away");

  // Recent programs
  running.Clear();extras.Clear();var note=new[]{"Блокнот",@"C:\Windows\notepad.exe",@"C:\Windows\notepad.exe","notepad"};var shop=new[]{"Shop",@"C:\Program Files\WindowsApps\x\y.exe","","shop"};
  Recents.Clear();Recents.Note(new[]{note});Checks.Is(!Recents.Closed().Any()&&!File.Exists(Paths.Data+"recent.tsv"),"nothing is noted while it is off");opt.Recent=true;Recents.Clear();Recents.Note(new[]{note,shop});Checks.Is(Recents.Closed().Single()==note,"a closed program stays, one from the Store cannot be started by path");
  running["notepad"]=new IntPtr(1);Checks.Is(!Recents.Closed().Any(),"not while it runs");running.Clear();Checks.Is(Recents.Of("NOTEPAD")==note,"its icon is the same when it opens again");Recents.Drop(note);Checks.Is(!Recents.Closed().Any(),"it can be taken away");opt.Recent=false;Recents.Clear();

  Checks.Is(Status.Week(new DateTime(2026,12,30))==53&&Status.Week(new DateTime(2027,1,4))==1&&Status.Week(new DateTime(2024,12,30))==1,"numbers of weeks follow ISO 8601");
  Media.Now=new Media.State{Active=true,Playing=true,Title="x",Artist="",App="",AppId="Brave"};Checks.Is(Plays(IntPtr.Zero,"brave")&&!Plays(IntPtr.Zero,"Discord"),"the pause on a thumbnail belongs to the program that plays");Media.Now=new Media.State();
  var tile=bar.buttons[3];bar.Hop(tile);Wait(110);double up=tile.RenderTransform.Value.OffsetY;Wait(1100);Checks.Is(up<-3&&tile.RenderTransform.Value.OffsetY==0,"an icon that calls hops twice ("+up.ToString("0")+" px)");
  // Caps Lock is pressed only when nobody is at the keyboard
  var idle=new LastInput{size=8};GetLastInputInfo(ref idle);if((uint)Environment.TickCount-idle.time>8000){WatchCaps();int was=capsWas;keybd_event(0x14,0,0,UIntPtr.Zero);keybd_event(0x14,0,2,UIntPtr.Zero);Wait(120);WatchCaps();int now=capsWas;keybd_event(0x14,0,0,UIntPtr.Zero);keybd_event(0x14,0,2,UIntPtr.Zero);Wait(120);WatchCaps();Checks.Is(now!=was&&capsWas==was,"Caps Lock is noticed and put back");}else Console.WriteLine("info  somebody is typing, Caps Lock is not touched");
  Wait(300);Checks.Is(moving==0&&metronome==null,"nothing is left running");bar.retired=true;bar.Close();
 }
 [DllImport("user32.dll")]static extern int GetGuiResources(IntPtr p,int kind);
 static IEnumerable<T> Parts<T>(DependencyObject o)where T:DependencyObject{for(int i=0;i<System.Windows.Media.VisualTreeHelper.GetChildrenCount(o);i++){var c=System.Windows.Media.VisualTreeHelper.GetChild(o,i);if(c is T)yield return (T)c;foreach(var x in Parts<T>(c))yield return x;}}
 public static void KeyChecks(){
  new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};testing=true;opt=Profile.LoadOptions();opt.Hide=0;opt.Clock=true;pins=Profile.LoadPins();
  Checks.Is(ComboName(0x353)=="Ctrl + Alt + S"&&ComboName(0x1C0)=="Alt + Ё"&&ComboName(0x778)=="Ctrl + Alt + Shift + F9"&&ComboName(0x325)=="Ctrl + Alt + ←"&&ComboName(0x362)=="Ctrl + Alt + Num 2","combinations have readable names");
  Checks.Is(KeyUses.All(u=>u.Combo==u.Usual&&u.On()),"without a choice the keys are the ones of 3.8");
  var good=new[]{0x353,0x1C0,0x358,0x78,0x478,0x278,0x658,0x12C,0x13,0x320,0x325};Checks.Is(good.All(c=>Forbidden(c)==null),"useful combinations are allowed: "+String.Join(", ",good.Where(c=>Forbidden(c)!=null).Select(ComboName)));
  var bad=new[]{0x43,0x243,0x256,0x441,0x20,0x420,0x173,0x109,0x509,0x120,KeyRescue,0x31B,0x314,0x300,0x953,-5,0};Checks.Is(bad.All(c=>Forbidden(c)!=null),"harmful ones are not: "+String.Join(", ",bad.Where(c=>Forbidden(c)==null).Select(ComboName)));
  Checks.Is(HoldOf(0x1C0)==1&&HoldOf(0x353)==3&&HoldOf(0x658)==2&&HoldOf(0x478)==4&&HoldOf(0x78)==0,"the cards wait for the keys that were really chosen");

  // Kept in the settings; old settings know nothing about them
  opt.SnipCombo=0x652;opt.Store(Paths.Data);Checks.Is(Options.Load(Paths.Data).SnipCombo==0x652,"a choice is stored");
  string file=Paths.Data+"style.xml",text=File.ReadAllText(file);File.WriteAllText(file,System.Text.RegularExpressions.Regex.Replace(text,"\\s*<\\w+Combo>\\d+</\\w+Combo>",""));Checks.Is(!File.ReadAllText(file).Contains("Combo")&&Options.Load(Paths.Data).SnipCombo==0x353,"settings of an older version get the usual keys");
  opt.SnipCombo=0x243;Checks.Is(UseOf(KeySnip).Combo==0x353,"Ctrl + C from a foreign profile is not taken over");opt.SnipCombo=0x353;

  // Real registration, with keys nobody has on the keyboard
  opt.SnipCombo=0x780;opt.SwitchCombo=0x381;opt.MicCombo=0x782;opt.AimCombo=0x787;shellEars=new ShellEars();ApplyKeys();
  var stranger=new Forms.NativeWindow();stranger.CreateHandle(new Forms.CreateParams());Func<int,bool> free=c=>{bool ok=RegisterHotKey(stranger.Handle,1,(uint)(c>>8),(uint)(c&255));if(ok)UnregisterHotKey(stranger.Handle,1);return ok;};
  Checks.Is(taken.Count==0&&!free(0x780)&&!free(0x381)&&!free(0x782)&&!free(0x781),"all of them work, and with Shift the windows go back");
  Checks.Is(KeyHint(KeySnip)==" (Ctrl + Alt + Shift + F17)","hints name the chosen keys");

  var bar=new Luna(Forms.Screen.PrimaryScreen);bar.Opacity=0;bars.Add(bar);bar.Show();bar.Place();Wait(150);layout=Layout();
  var st=studio=new Studio{ShowActivated=false,ShowInTaskbar=false,Left=-6000,Top=-6000,WindowStartupLocation=WindowStartupLocation.Manual};st.Closed+=delegate{studio=null;};st.page=5;st.Rebuild();st.Show();Wait(150);
  Func<string,System.Windows.Controls.Button> button=n=>Parts<System.Windows.Controls.Button>(st).FirstOrDefault(b=>System.Windows.Automation.AutomationProperties.GetName(b)==n||b.Content as string==n);Action<string> click=n=>{button(n).RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));Wait(60);};
  string mic="Микрофон для всех программ",snip="Снимок и текст с экрана";Func<string> shown=()=>button(mic+": сочетание").Content as string;
  Checks.Is(shown()=="Ctrl + Alt + Shift + F19"&&st.listening==0,"the settings show them");Shot((FrameworkElement)st.Content,"keys.png");
  click(mic+": сочетание");Checks.Is(st.listening==KeyMic&&shown()=="Нажмите клавиши…"&&free(0x780)&&free(0x782),"a click waits for a new one, meanwhile the old keys do nothing");
  Action<Key> press=k=>{bool done=false;foreach(var ev in new[]{Keyboard.PreviewKeyDownEvent,Keyboard.KeyDownEvent}){if(done)break;var e=new KeyEventArgs(Keyboard.PrimaryDevice,PresentationSource.FromVisual(st),0,k){RoutedEvent=ev};st.RaiseEvent(e);done=e.Handled;}Wait(40);};
  st.Heard(false,3,Key.LeftAlt);Checks.Is(shown()=="Ctrl + Alt + …","the held keys are seen at once");Wait(80);Shot((FrameworkElement)st.Content,"keys-wait.png");
  st.Heard(false,2,Key.C);Checks.Is(st.listening==KeyMic&&st.keyWord.Text.Contains("Ctrl + C")&&opt.MicCombo==0x782,"Ctrl + C is refused with a reason, and one can try again");
  st.Heard(false,7,Key.F17);Checks.Is(st.listening==KeyMic&&st.keyWord.Text.Contains(snip),"so is a combination of another action: "+st.keyWord.Text);
  st.Heard(true,3,Key.F20);Checks.Is(st.listening==KeyMic&&opt.MicCombo==0x782,"and one with the Windows key");
  RegisterHotKey(stranger.Handle,2,7,0x84);st.Heard(false,7,Key.F21);Checks.Is(st.listening==KeyMic&&st.keyWord.Text.Contains("занято")&&opt.MicCombo==0x782,"and one that another program holds: "+st.keyWord.Text);Wait(80);Shot((FrameworkElement)st.Content,"keys-busy.png");UnregisterHotKey(stranger.Handle,2);
  press(Key.Escape);Checks.Is(st.IsVisible&&studio==st&&st.listening==0&&shown()=="Ctrl + Alt + Shift + F19"&&!free(0x782),"Esc leaves the old one, the window stays and the keys work again");
  click(mic+": сочетание");st.Heard(false,3,Key.F22);Checks.Is(opt.MicCombo==0x385&&st.listening==0&&shown()=="Ctrl + Alt + F22"&&!free(0x385)&&free(0x782)&&Options.Load(Paths.Data).MicCombo==0x385,"a free one is taken at once and stored, the old one is free");
  click(mic+": сочетание");press(Key.F23);Checks.Is(opt.MicCombo==0x86&&shown()=="F23","a single F key is enough, pressed for real");
  click(mic);Checks.Is(!opt.MicKey&&free(0x86),"a key can be switched off");click(mic+": сочетание");st.Heard(false,3,Key.F22);Checks.Is(opt.MicKey&&!free(0x385),"a new one switches it on again");
  click(mic+": сочетание");click(mic+": сочетание");Checks.Is(st.listening==0&&!free(0x385),"a second click ends the waiting");click(mic+": сочетание");click(snip+": сочетание");Checks.Is(st.listening==KeySnip,"a click on another one moves it there");click("Ярлыки");Checks.Is(st.listening==0&&!free(0x385)&&!free(0x780),"another page ends it too");click("Фишки");
  click(mic+": вернуть обычное сочетание");Checks.Is(opt.MicCombo==0x358||st.keyWord.Text.Contains("занято"),"the usual one comes back with one click: "+(opt.MicCombo==0x358?shown():st.keyWord.Text));
  opt.MicCombo=0x385;st.Applied();click("Сбросить вид");Checks.Is(opt.MicCombo==0x385&&opt.SnipCombo==0x780&&opt.Size==new Options().Size,"resetting the look leaves the keys alone");opt.Hide=0;
  var look=Options.Load(Paths.Data);look.MicCombo=0x383;look.Store(Paths.Data);Studio.Reload();Wait(80);Checks.Is(!free(0x383)&&free(0x385),"a loaded profile brings its keys at once");
  click(mic+": сочетание");st.Close();Checks.Is(Soon(()=>studio==null&&!keysAside&&!free(0x383)),"closing the window while it waits leaves the keys working");

  DropKeys();shellEars.Stop();shellEars=null;stranger.DestroyHandle();foreach(var b in bars){b.retired=true;b.Close();}
 }
 public static void AimChecks(){
  new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};testing=true;opt=Profile.LoadOptions();opt.Hide=0;pins=Profile.LoadPins();
  Checks.Is(opt.AimKey&&UseOf(KeyAim).Combo==0x350&&ComboName(0x350)=="Ctrl + Alt + P","the usual key is Ctrl + Alt + P");
  // ---- pictures
  var red=System.Drawing.Color.FromArgb(255,69,58);bool even=true,same=true,framed=true;var middles=new List<bool>();
  var all=new System.Drawing.Bitmap(4*80,3*80);using(var g=System.Drawing.Graphics.FromImage(all)){g.Clear(System.Drawing.Color.FromArgb(120,140,110));
   for(int shape=0;shape<4;shape++)for(int size=0;size<3;size++)foreach(double k in new[]{1,4/3.0,2}){
    using(var b=Aim.Draw(shape,red,size,k)){int w=b.Width;even&=w%2==0&&b.Height==w;for(int y=0;y<w;y++)for(int x=0;x<w;x++){int a=b.GetPixel(x,y).ToArgb();same&=b.GetPixel(w-1-x,y).ToArgb()==a&&b.GetPixel(x,w-1-y).ToArgb()==a&&b.GetPixel(y,x).ToArgb()==a;if(x==0||y==0)framed&=b.GetPixel(x,y).A==0;}
     if(size==1&&k==1)middles.Add(new[]{w/2-1,w/2}.All(x=>new[]{w/2-1,w/2}.All(y=>b.GetPixel(x,y).ToArgb()==red.ToArgb())));if(k>1.3&&k<1.4)g.DrawImageUnscaled(b,shape*80+40-w/2,size*80+40-w/2);}}}
  all.Save(Paths.Data+"aims.png");all.Dispose();Checks.Is(even&&same&&framed,"every aim has an exact middle and the same sides, nothing is cut off");Checks.Is(middles.SequenceEqual(new[]{false,true,true,true}),"the cross leaves the target free, the others mark it");
  using(var b=Aim.Draw(99,red,-7,1))Checks.Is(b.Width>4,"damaged settings still give an aim");
  // ---- over a window
  Func<int,int,int,int,Forms.Form> make=(x,y,w,h)=>{var f=new Quiet{FormBorderStyle=Forms.FormBorderStyle.None,StartPosition=Forms.FormStartPosition.Manual,ShowInTaskbar=false,Bounds=new System.Drawing.Rectangle(x,y,w,h),BackColor=System.Drawing.Color.FromArgb(40,60,50)};f.Show();return f;};
  var area=Forms.Screen.PrimaryScreen.Bounds;var gameWin=make(area.Left+40,area.Top+60,300,200);var front=gameWin.Handle;var before=GetForegroundWindow();Aim.Pretend=()=>front;
  Func<System.Drawing.Point> middle=()=>{RectI r;GetWindowRect(Aim.Handle,out r);return new System.Drawing.Point((r.x+r.r)/2,(r.y+r.b)/2);};
  Hot(KeyAim);Checks.Is(Aim.On&&Aim.Seen&&IsWindowVisible(Aim.Handle)&&middle()==new System.Drawing.Point(area.Left+190,area.Top+160),"the key shows it in the middle of the window");
  int ex=GetLong(Aim.Handle,-20);Checks.Is((ex&0x80800A8)==0x80800A8&&(ex&0x80000)!=0&&GetForegroundWindow()==before,"it lies above, lets the mouse through and takes no focus");
  opt.AimShape=2;Aim.Restyle();Wait(150);try{var m=middle();using(var s=new System.Drawing.Bitmap(2,2))using(var g=System.Drawing.Graphics.FromImage(s)){g.CopyFromScreen(m.X-1,m.Y-1,0,0,s.Size);var c=s.GetPixel(0,0);Checks.Is(Math.Abs(c.R-255)<12&&Math.Abs(c.G-69)<12&&Math.Abs(c.B-58)<12,"it is really seen on the screen: "+c.R+","+c.G+","+c.B);}}catch(System.ComponentModel.Win32Exception){Console.WriteLine("skip  a hidden desktop has no picture to look at");}opt.AimShape=0;Aim.Restyle();
  gameWin.Bounds=new System.Drawing.Rectangle(area.Left+100,area.Top+100,400,300);Checks.Is(Soon(()=>middle()==new System.Drawing.Point(area.Left+300,area.Top+250),1500),"it follows the window");
  front=FindWindow("Progman",null);if(front==IntPtr.Zero)front=IntPtr.Zero;Aim.Look(false);Checks.Is(Aim.On&&!Aim.Seen,"on the desktop it steps aside");front=gameWin.Handle;Checks.Is(Soon(()=>Aim.Seen,1000),"and returns together with the game");
  front=IntPtr.Zero;Aim.Look(false);Hot(KeyAim);var mon=Forms.Screen.FromPoint(Forms.Cursor.Position).Bounds;Checks.Is(Aim.Seen&&Math.Abs(middle().X-mon.Left-mon.Width/2)<2&&Math.Abs(middle().Y-mon.Top-mon.Height/2)<2,"called on the desktop it comes there, to be looked at");
  front=gameWin.Handle;Aim.Look(false);Checks.Is(!Aim.Seen,"and does not wander into a window by itself");Hot(KeyAim);Checks.Is(Aim.Seen&&middle()==new System.Drawing.Point(area.Left+300,area.Top+250),"one press brings it into the game");
  Hot(KeyAim);Checks.Is(!Aim.On&&Aim.Handle==IntPtr.Zero,"the next one puts it away");
  Hot(KeyAim);gameWin.Close();front=IntPtr.Zero;Wait(1200);bool waits=Aim.On&&!Aim.Seen;Checks.Is(waits&&Soon(()=>!Aim.On,5000),"when the game is closed the aim ends, after a short wait");
  front=IntPtr.Zero;Hot(KeyAim);opt.AimKey=false;ApplyKeys();Checks.Is(!Aim.On,"without its key it does not stay on the screen");opt.AimKey=true;
  // ---- a game that has the screen to itself
  var bar=new Luna(Forms.Screen.PrimaryScreen);bar.Opacity=0;bars.Add(bar);bar.Show();bar.Place();Wait(200);opt.Island=true;gameWin=make(area.Left+40,area.Top+60,300,200);front=gameWin.Handle;
  Hot(KeyAim);Wait(100);Checks.Is(Aim.Seen&&(bar.island==null||bar.island.Key!="aim"),"over an ordinary game nothing is said");Hot(KeyAim);
  Aim.Alone=true;Hot(KeyAim);Checks.Is(Soon(()=>bar.island!=null&&bar.island.Shown&&bar.island.Key=="aim"&&bar.island.Text=="Игра закрывает прицел",2000),"a game that covers it is named as the reason");Wait(500);Save((FrameworkElement)bar.island.Content,"aim-shut.png");Hot(KeyAim);Aim.Alone=false;gameWin.Close();Checks.Is(!Aim.On,"the next press still puts it away");
  // ---- settings
  var st=studio=new Studio{ShowActivated=false,ShowInTaskbar=false,Left=-6000,Top=-6000,WindowStartupLocation=WindowStartupLocation.Manual};st.Closed+=delegate{studio=null;};st.page=5;st.Rebuild();st.Show();Wait(150);
  Func<string,System.Windows.Controls.Button> button=n=>Parts<System.Windows.Controls.Button>(st).First(b=>b.Content as string==n);button("Круг").RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));Wait(60);button("Крупный").RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));Wait(80);
  var kept=Options.Load(Paths.Data);Checks.Is(kept.AimShape==3&&kept.AimSize==2,"shape and size are chosen in the settings");Shot((FrameworkElement)st.Content,"aim-settings.png");st.Close();Wait(60);
  foreach(var b in bars){b.retired=true;b.Close();}Aim.Pretend=null;
 }
 public static void GapChecks(){
  still=true;new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};testing=true;binInTests=true;opt=Profile.LoadOptions();opt.Hide=0;opt.Clock=true;opt.Split=false;OwnIcons.Forget();pins=Profile.LoadPins();int icons=pins.Count;
  var bar=new Luna(Forms.Screen.PrimaryScreen);bar.Opacity=0;bars.Add(bar);bar.Show();bar.Place();Wait(200);layout=Layout();
  Func<int,double> middle=i=>{var e=bar.buttons[i];return System.Windows.Controls.Canvas.GetLeft(e)+e.Width/2;};Func<bool> even=()=>Enumerable.Range(0,bar.items.Count-1).All(i=>Math.Abs(middle(i+1)-middle(i)-bar.step)<.01);
  Checks.Is(even(),"without gaps all places are the same");double width=bar.panels[0].Width,step=bar.step;
  Action<string> photo=name=>{Wait(60);bar.Draw();var a=new System.Windows.Media.Imaging.RenderTargetBitmap((int)bar.Width,(int)bar.Height,96,96,System.Windows.Media.PixelFormats.Pbgra32);a.Render(bar.canvas);double from=Math.Max(0,bar.start-14);var c=new System.Windows.Controls.Canvas{Width=Math.Min(bar.Width,bar.span+28),Height=bar.ph+24,Background=Fade("#6B5BB8","#E79AA0"),ClipToBounds=true};At(c,new System.Windows.Controls.Image{Source=a},-from,-bar.edge+12);Save(c,name);};
  AddGap(false,2);AddGap(true,5);Soon(()=>bar.items.Count==icons+PinOffset+3,2000);Wait(100);int gap=PinOffset+2,line=PinOffset+5;
  Checks.Is(IsGap(bar.items[gap])&&!IsLine(bar.items[gap])&&IsLine(bar.items[line])&&pins.Count==icons+2&&PinnedIcons==icons,"an empty place and a line stand among the icons and are not counted as icons");
  Checks.Is(Math.Abs(middle(gap+1)-middle(gap-1)-bar.step*1.5)<.01&&Math.Abs(middle(line+1)-middle(line-1)-bar.step*1.5)<.01,"each takes half the room of an icon: "+((middle(gap+1)-middle(gap-1))/bar.step).ToString("0.00"));
  Checks.Is(Math.Abs(bar.step-step)>.01||Math.Abs(bar.panels[0].Width-width-step)<.01,"the panel grows by both");
  Checks.Is(bar.buttons[gap].Width<bar.icon*.75&&Math.Abs(bar.buttons[gap].Height-bar.icon)<.01,"they can be taken by the hand over the full height of an icon");photo("gaps.png");
  var stored=Profile.LoadPins();Checks.Is(stored.Count==pins.Count&&IsGap(stored[2])&&IsLine(stored[5])&&stored[5][0]=="Разделитель","they are stored");pins=stored;dirty=true;Refresh();Wait(100);
  // ---- clicks and menus
  int opened=Forms.Application.OpenForms.Count;bar.SelectTask(pins[2],bar.buttons[gap]);Checks.Is(bar.folder==null&&!Accepts(pins[2],new[]{"C:\\a.txt"})&&bar.buttons[gap].ToolTip==null,"a click and a file do nothing there");
  Func<string[],List<string>> menu=p=>{bar.Menu(p);var l=bar.popup.Items.OfType<System.Windows.Controls.MenuItem>().Select(i=>i.Header as string).ToList();Wait(60);return l;};Action<string> press=n=>{bar.popup.Items.OfType<System.Windows.Controls.MenuItem>().First(i=>(i.Header as string)==n).RaiseEvent(new RoutedEventArgs(System.Windows.Controls.MenuItem.ClickEvent));bar.popup.IsOpen=false;Wait(150);};
  var own1=menu(pins[2]);Checks.Is(own1.Contains("Сделать разделителем")&&own1.Contains("Убрать")&&!own1.Contains("Открыть"),"the menu of an empty place: "+String.Join(", ",own1));press("Сделать разделителем");Checks.Is(IsLine(pins[2])&&IsLine(bar.items[gap]),"it turns into a line");menu(pins[2]);press("Убрать");Checks.Is(pins.Count==icons+1&&!IsGap(pins[2]),"and goes");
  var app=pins[0];Checks.Is(menu(app).Contains("Разделитель справа"),"an icon offers both");press("Пропуск справа");Checks.Is(IsGap(pins[1])&&pins[0]==app,"an empty place comes to the right of the icon");
  Checks.Is(bar.PlaceAt(-100)==0&&bar.PlaceAt(99999)==pins.Count&&bar.PlaceAt(bar.Base(PinOffset+2)+1)==3&&menu(null).Any(x=>x=="Пропуск здесь"),"and the free part of the dock puts it where the pointer is");bar.popup.IsOpen=false;Wait(60);
  // ---- carrying
  int k=PinOffset+1;var held=bar.items[k];bar.grab=held;bar.dragging=true;double was=middle(k+1);bar.Pull(held,new Vector(bar.step*1.1,0));Wait(500);Checks.Is(bar.Along(k)==k+1&&Math.Abs(was-middle(k+1)-bar.step/2)<.5,"an icon makes room for half a place: "+((was-middle(k+1))/bar.step).ToString("0.00"));
  double lands=bar.Landing(k,k+1);bar.Release(held,bar.buttons[k]);bar.grab=null;bar.dragging=false;pins.RemoveAt(1);pins.Insert(2,held);dirty=true;Refresh();Wait(600);Checks.Is(bar.items[k+1]==held&&Math.Abs(bar.Base(k+1)-lands)<.01,"it lands exactly where the place was shown");
  int big=PinOffset+1;held=bar.items[big];bar.grab=held;bar.dragging=true;was=middle(big+1);bar.Pull(held,new Vector(bar.step*.6,0));Wait(500);Checks.Is(bar.Along(big)==big+1&&Math.Abs(was-middle(big+1)-bar.step)<.5,"an empty place makes room for a whole icon");bar.Release(held,bar.buttons[big]);bar.grab=null;bar.dragging=false;Wait(600);
  // ---- limits, other looks
  while(GapsLeft)pins.Add(NewGap(true));int most=pins.Count;AddGap(true,0);Checks.Is(pins.Count==most&&pins.Count(IsGap)==GapLimit&&!menu(pins[0]).Any(x=>x!=null&&x.StartsWith("Разделитель")),"not more than "+GapLimit);bar.popup.IsOpen=false;pins.RemoveRange(icons+2,most-icons-2);
  foreach(int side in new[]{1,2,3,0}){opt.Edge=side;Refresh(true);Wait(120);}Checks.Is(bar.items.Count==bar.buttons.Count&&bar.places.Last()==icons+PinOffset+1+.5*pins.Count(IsGap),"every edge of the screen takes them");
  opt.Edge=2;Refresh(true);Wait(80);{var c=new System.Windows.Controls.Canvas{Width=150,Height=420,Background=Fade("#6B5BB8","#E79AA0"),ClipToBounds=true};var a=new System.Windows.Media.Imaging.RenderTargetBitmap((int)bar.Width,(int)bar.Height,96,96,System.Windows.Media.PixelFormats.Pbgra32);a.Render(bar.canvas);At(c,new System.Windows.Controls.Image{Source=a},0,20-bar.start);Save(c,"gaps-left.png");}opt.Edge=0;
  opt.Split=true;opt.Labels=true;opt.Magnify=true;Refresh(true);Wait(80);bar.Draw();photo("gaps-split.png");Checks.Is(bar.panels.Count>1&&bar.captions.Count==bar.items.Count,"islands, names and magnifying work with them");opt.Split=opt.Labels=opt.Magnify=false;
  // ---- settings
  var st=studio=new Studio{ShowActivated=false,ShowInTaskbar=false,Left=-6000,Top=-6000,WindowStartupLocation=WindowStartupLocation.Manual};st.Closed+=delegate{studio=null;};st.page=2;st.Rebuild();st.Show();Wait(150);int had=pins.Count;
  Func<string,System.Windows.Controls.Button> button=n=>Parts<System.Windows.Controls.Button>(st).First(b=>b.Content as string==n);button("+ Разделитель").RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));Wait(250);Checks.Is(pins.Count==had+1&&IsLine(pins.Last()),"the settings add one as well");Shot((FrameworkElement)st.Content,"gaps-settings.png");

  // ---- icon packs
  string home=Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);Func<string,string[]> dir=f=>new[]{"x",f,f,"-"};
  Checks.Is(Packs.KindOf(dir(home+@"\Downloads"))=="downloads"&&Packs.KindOf(dir(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures)))=="pictures"&&Packs.KindOf(dir(Environment.SystemDirectory))=="folder"&&Packs.KindOf(StartTile)==null&&Packs.KindOf(dir(Environment.SystemDirectory+@"\notepad.exe"))==null,"folders are told apart, programs keep their own icons");
  var look=new System.Windows.Controls.StackPanel{Background=Paint("#3A3C4C")};var all=new[]{dir(Environment.GetFolderPath(Environment.SpecialFolder.Windows)+@"\explorer.exe"),dir(home+@"\Downloads"),dir(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments)),dir(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures)),dir(Environment.GetFolderPath(Environment.SpecialFolder.MyVideos)),dir(Environment.GetFolderPath(Environment.SpecialFolder.MyMusic)),dir(Environment.SystemDirectory),AppsTile()};
  bool found=true,apart=true;foreach(int tiles in new[]{2,0,1})foreach(int theme in new[]{0,1})for(int pack=0;pack<3;pack++){opt.Tiles=tiles;opt.Theme=theme;opt.IconPack=pack;var row=new System.Windows.Controls.StackPanel{Orientation=System.Windows.Controls.Orientation.Horizontal,Background=Paint(theme==1?"#DDE3F0":"#3A3C4C")};
   binFull=false;var empty=Packs.Of(BinTile);row.Children.Add(Tile(BinTile,64));binFull=true;var full=Packs.Of(BinTile);row.Children.Add(Tile(BinTile,64));binFull=false;if(pack==0)found&=empty==null;else{found&=empty!=null&&full!=null&&all.All(p=>Packs.Of(p)!=null);apart&=empty!=full;}foreach(var p in all)row.Children.Add(Tile(p,64));foreach(FrameworkElement e in row.Children)e.Margin=new Thickness(5);look.Children.Add(row);}
  Save(look,"packs.png");Checks.Is(found&&apart,"both official sets have every picture, a full bin differs from an empty one");
  opt.IconPack=7;Checks.Is(Packs.Of(BinTile)==null,"an unknown set means the drawn one");opt.Tiles=0;opt.Theme=0;opt.IconPack=0;st.page=0;st.Rebuild();Wait(60);Func<string,System.Windows.Controls.Border> card=n=>Parts<System.Windows.Controls.Border>(st).First(b=>System.Windows.Automation.AutomationProperties.GetName(b)=="Пак "+n);Action<string> choose=n=>{card(n).RaiseEvent(new System.Windows.Input.MouseButtonEventArgs(System.Windows.Input.Mouse.PrimaryDevice,0,System.Windows.Input.MouseButton.Left){RoutedEvent=UIElement.MouseLeftButtonUpEvent});Wait(200);};
  choose("3D");Checks.Is(opt.IconPack==2&&Options.Load(Paths.Data).IconPack==2,"the set is chosen in the settings");
  string mine=Paths.Data+"mine.png";{var v=new System.Windows.Media.DrawingVisual();using(var d=v.RenderOpen())d.DrawEllipse(Paint("#FF2D55"),null,new Point(64,64),60,60);var r=new RenderTargetBitmap(128,128,96,96,System.Windows.Media.PixelFormats.Pbgra32);r.Render(v);var e=new PngBitmapEncoder();e.Frames.Add(BitmapFrame.Create(r));using(var s=File.Create(mine))e.Save(s);}
  choose("Мой");OwnIcons.Set(BinTile,mine);var hand=OwnIcons.Of(BinTile);choose("Windows");Checks.Is(opt.IconPack==1&&Packs.Of(BinTile)!=null&&OwnIcons.Of(BinTile)==hand,"another set covers a picture chosen by hand and does not touch it");
  opt.Tiles=2;st.Rebuild();Wait(60);((System.Windows.Controls.ScrollViewer)Parts<System.Windows.Controls.ScrollViewer>(st).First()).ScrollToVerticalOffset(430);Wait(80);Shot((FrameworkElement)st.Content,"packs-settings.png");opt.Tiles=0;
  choose("Мой");Checks.Is(Packs.Of(BinTile)==null&&OwnIcons.Of(BinTile)==hand,"and it is back with the set of the user");
  {opt.Tiles=2;Func<FrameworkElement,int[]> pixels=e=>{e.Measure(new Size(64,64));e.Arrange(new Rect(0,0,64,64));e.UpdateLayout();var r=new RenderTargetBitmap(64,64,96,96,System.Windows.Media.PixelFormats.Pbgra32);r.Render(e);var px=new int[4096];r.CopyPixels(px,256,0);return px;};
   // How much of the middle differs from a tile with nothing on it.
   Func<string[],int> drawn=p=>{var blank=Box(14.7,Faces.Dark?Faces.Night:Faces.Day);blank.Width=blank.Height=64;var x=pixels(blank);var y=pixels(Tile(p,64));return Enumerable.Range(0,4096).Count(i=>i%64>9&&i%64<54&&i/64>9&&i/64<54&&Enumerable.Range(0,3).Sum(c=>Math.Abs((x[i]>>c*8&255)-(y[i]>>c*8&255)))>24);};
   opt.Icons=2;int one=drawn(BinTile);Checks.Is(one>900,"a picture of one colour does not vanish on a dark phone tile: "+one);int least=4096;foreach(int pack in new[]{1,2})foreach(int icons1 in new[]{1,2}){opt.IconPack=pack;opt.Icons=icons1;foreach(var p in all.Concat(new[]{BinTile}))least=Math.Min(least,drawn(p));}Checks.Is(least>350,"nor does any picture of the sets: "+least);opt.Tiles=opt.Icons=opt.IconPack=0;}
  OwnIcons.Remove(BinTile);st.Close();Wait(60);
  foreach(var b in bars){b.retired=true;b.Close();}
 }
 sealed class Quiet:Forms.Form{protected override bool ShowWithoutActivation{get{return true;}}}
 public static void EndureChecks(){
  var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};Endure(app);testing=true;opt=Profile.LoadOptions();opt.Hide=0;opt.Speed=1;opt.Media=true;opt.Clock=true;opt.Primary=false;pins=Profile.LoadPins();
  // Small errors
  var d=Dispatcher.CurrentDispatcher;int after=0;d.BeginInvoke(new Action(delegate{throw new InvalidOperationException("check");}));d.BeginInvoke(new Action(delegate{after++;}));Wait(80);Checks.Is(after==1&&slips.Count==1,"an error in one step does not end the dock");
  slips.Clear();int let=0;for(int i=0;i<30;i++)if(Slip(new Exception("check")))let++;Checks.Is(let==19,"but a dock that fails again and again does end");slips.Clear();

  // Monitors come and go
  var all=Forms.Screen.AllScreens;Refresh();Wait(500);Checks.Is(bars.Count==all.Length,"a dock on every monitor");
  if(all.Length>1){var main=bars.First(b=>b.screen.Primary);var lost=bars.First(b=>!b.screen.Primary);lost.status.Click();Wait(200);lost.Say("x",new System.Windows.Controls.Border(),"x",null,.5);Wait(60);
   pretend=()=>all.Where(s=>s.Primary).ToArray();Refresh();Wait(60);lost.status.UpdateVisibility(lost,0,0);lost.Check();Wait(500);Checks.Is(bars.Count==1&&bars[0]==main&&main.IsVisible&&!lost.IsLoaded,"a monitor is unplugged while its panel is open: its dock goes, the other stays");
   Checks.Is(slips.Count==0,"without a single error");pretend=null;Refresh();Wait(500);Checks.Is(bars.Count==all.Length&&bars.All(b=>b.IsVisible&&b.status.IsVisible)&&bars.Contains(main),"it is plugged in again: its dock is back");
   for(int i=0;i<6;i++){pretend=()=>all.Take(1).ToArray();Refresh();Wait(40);pretend=null;Refresh();Wait(40);}Wait(500);Checks.Is(bars.Count==all.Length&&slips.Count==0,"six quick changes in a row");
   pretend=()=>new Forms.Screen[0];Refresh();Wait(200);Checks.Is(bars.Count==0&&Here()==null,"no monitor at all, as in a remote session: nothing breaks");TellCaps(true);pretend=null;Refresh();Wait(500);Checks.Is(bars.Count==all.Length&&slips.Count==0,"and everything returns");}
  Forms.Screen other=all.Last();string where=Layout();Checks.Is(where.Contains(other.DeviceName),"a change of the layout is noticed");

  // A game changes the mode of the screen and Windows moves the windows, the monitors are the same afterwards
  Refresh();Wait(500);var moved1=bars[0];IntPtr hb=new WindowInteropHelper(moved1).Handle,hs=new WindowInteropHelper(moved1.status).Handle;RectI home1,home2,now1;GetWindowRect(hb,out home1);GetWindowRect(hs,out home2);
  Action shove=()=>{SetWindowPos(hb,IntPtr.Zero,home1.x,home1.y-360,0,0,0x415);SetWindowPos(hs,IntPtr.Zero,home2.x-640,home2.y-360,0,0,0x415);};Func<bool> atHome=()=>{RectI ra,rb;GetWindowRect(hb,out ra);GetWindowRect(hs,out rb);return ra.Equals(home1)&&rb.Equals(home2);};
  SetWindowPos(hb,IntPtr.Zero,home1.x,home1.y-84,0,0,0x15);SetWindowPos(hs,IntPtr.Zero,home2.x,home2.y-84,0,0,0x15);Checks.Is(atHome(),"pushed up after a game, the dock does not move at all");SetWindowPos(hb,IntPtr.Zero,0,0,700,50,0x16);Checks.Is(atHome(),"nor does it change its size");
  shove();Checks.Is(!atHome(),"the dock is moved up by somebody else");Checks.Is(Soon(atHome,1000),"and is back in its place within a second");Checks.Is(Math.Abs(moved1.Top*moved1.scale-home1.y)<1&&Math.Abs(moved1.status.Left*moved1.scale-home2.x)<1,"it knows its place again, so the glass and the mouse agree with it");
  shove();Steady();Checks.Is(atHome(),"the slow timer puts it back as well");moved1.Hide();SetWindowPos(hb,IntPtr.Zero,home1.x,home1.y-360,0,0,0x415);Steady();moved1.Show();GetWindowRect(hb,out now1);Checks.Is(now1.Equals(home1),"moved while it was hidden for a game: it appears in its place");
  SetWindowPos(hb,IntPtr.Zero,home1.x,home1.y,800,60,0x414);Steady();GetWindowRect(hb,out now1);Checks.Is(now1.Equals(home1),"its size comes back too");
  var pane=new Glass();if(pane.enabled){pane.Place(IntPtr.Zero,-3000,500,200,60);SetWindowPos(pane.Handle,IntPtr.Zero,-3000,140,0,0,0x15);pane.Back();GetWindowRect(pane.Handle,out now1);Checks.Is(now1.x==-3000&&now1.y==500,"and so does the glass");}pane.Dispose();
  Wait(1200);int calmFixes=0;for(int i=0;i<5;i++){var was=steadied;Steady();if(steadied!=was)calmFixes++;}Checks.Is(calmFixes==0,"a dock that stands right is left alone");

  // A drag that was never finished
  var bar=bars[0];bar.grab=bar.items[2];bar.dragging=true;pulse=new Pulse(own,true);using(var none=new EventWaitHandle(false,EventResetMode.AutoReset))for(int i=0;i<4;i++){Slow(none);Wait(20);}Checks.Is(bar.grab==null&&!bar.Busy,"a drag without an end does not hold the dock");

  // Long life in short: everything is opened, changed and closed again and again
  var me=Process.GetCurrentProcess();var extra=new[]{"Test",@"C:\Windows\notepad.exe",@"C:\Windows\notepad.exe","notepad"};
  Action round=()=>{bar=bars[0];bar.status.Click();Wait(35);bar.status.Click();bar.status.Bell();Wait(35);bar.status.Bell();bar.status.Days();Wait(35);bar.status.Days();
   var more=AllItems();more.Add(extra);foreach(var b in bars)b.SetItems(more);Wait(25);foreach(var b in bars)b.SetItems(AllItems());bar.Say("volume",Symbol("\uE994",18,"#FFFFFF"),"x",null,.5);Wait(20);
   opt.Theme=1-Math.Min(1,opt.Theme);Refresh(true);Wait(30);var p=new Peek(bar,bar.buttons[3],"x",order.Where(h=>h!=IntPtr.Zero).Take(3).ToList());p.Show();p.DrawThumbs();p.Appear();Wait(25);p.Leave();Wait(20);};
  Func<int[]> weigh=()=>{Wait(900);for(int i=0;i<3;i++){GC.Collect();GC.WaitForPendingFinalizers();Wait(60);}me.Refresh();return new[]{GetGuiResources(me.Handle,0),GetGuiResources(me.Handle,1),me.HandleCount,(int)(me.PrivateMemorySize64/1048576),me.Threads.Count};};
  dirty=true;Sample();for(int i=0;i<8;i++)round();var a=weigh();for(int i=0;i<50;i++)round();var z=weigh();
  Console.WriteLine("info  after 8 rounds: gdi "+a[0]+", user "+a[1]+", handles "+a[2]+", memory "+a[3]+" MB, threads "+a[4]);Console.WriteLine("info  after 58 rounds: gdi "+z[0]+", user "+z[1]+", handles "+z[2]+", memory "+z[3]+" MB, threads "+z[4]);
  Checks.Is(z[0]-a[0]<25&&z[1]-a[1]<15,"fifty more rounds leave no windows and pictures behind");Checks.Is(z[2]-a[2]<120&&z[4]-a[4]<8,"nor handles and threads");Checks.Is(z[3]-a[3]<30,"nor memory: "+(z[3]-a[3])+" MB");
  Checks.Is(slips.Count==0&&moving==0&&leaving.Count==0,"and not one error");foreach(var b in bars.ToList()){b.retired=true;b.Close();}pulse.Dispose();
 }
 public static void MotionChecks(){
  new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};testing=true;opt=Profile.LoadOptions();opt.Hide=0;opt.Dots=true;opt.Speed=1;opt.Magnify=false;opt.Media=true;opt.Split=false;pins=Profile.LoadPins();
  Checks.Is(Moves,"animations are on in Windows");
  // Frames come with the refresh of the screen, the movement ends exactly at its goal.
  var ticks=new List<long>();double last=-1,least=0;bool ended=false;Run(400,p=>{ticks.Add(Stopwatch.GetTimestamp());least=Math.Min(least,p-last);last=p;},()=>ended=true);Wait(650);Checks.Is(ended&&last==1&&least>=0&&moving==0,"it only goes forward, ends at the goal and stops");
  var bar=new Luna(Forms.Screen.PrimaryScreen);bar.Opacity=0;bars.Add(bar);bar.Show();bar.Place();Wait(60);
  Checks.Is(bar.status.IsVisible&&bar.status.Shift>0,"the right block slides in");Wait(450);Checks.Is(bar.status.Shift==0&&moving==0,"and comes to rest");
  // Real cadence, with the windows of the dock on screen. Printed for each kind of movement.
  Action<string,Action> cadence=(name,act)=>{var at=new List<long>();EventHandler eye=(o,e)=>{if(metronome!=null||bars.Any(b=>b.frames!=null))at.Add(Stopwatch.GetTimestamp());};act();long began=Stopwatch.GetTimestamp();System.Windows.Media.CompositionTarget.Rendering+=eye;Wait(360);System.Windows.Media.CompositionTarget.Rendering-=eye;
   if(at.Count<3){Checks.Is(false,name+": no frames");return;}var g=at.Zip(at.Skip(1),(x,y)=>(y-x)*1000.0/Stopwatch.Frequency).ToList();int slow=g.IndexOf(g.Max());var o2=g.OrderBy(x=>x).ToList();
   Checks.Is(o2[o2.Count/2]<8&&o2[(int)(o2.Count*.9)]<13,name+": "+at.Count+" frames, median "+o2[o2.Count/2].ToString("0.0")+" ms, 90% "+o2[(int)(o2.Count*.9)].ToString("0.0")+" ms, longest "+g.Max().ToString("0.0")+" ms at "+((at[slow]-began)*1000/Stopwatch.Frequency)+" ms");};
  cadence("sound panel opens",()=>bar.status.Click());cadence("sound panel closes",()=>bar.status.Click());
  cadence("opens again",()=>bar.status.Click());bar.status.Click();Wait(300);
  cadence("style changes",()=>{opt.Theme=1;var f=bar.Before();bar.ClearTiles();bar.SetItems(AllItems());bar.Place();bar.After(f);});opt.Theme=0;bar.ClearTiles();bar.SetItems(AllItems());bar.Place();Wait(400);
  cadence("right block slides",()=>{bar.full=true;bar.UpdateStatus();});bar.full=false;bar.UpdateStatus();Wait(400);

  // Panels
  bar.status.Click();var panel=bar.status.Panel;var body=Inner(panel);double before=((FrameworkElement)panel.Child).PointToScreen(new Point(0,0)).X;Wait(45);double early=body.Opacity,small=((System.Windows.Media.ScaleTransform)body.RenderTransform).ScaleX;Wait(320);
  Checks.Is(early<1&&small<1&&small>=.9&&body.Opacity==1&&((System.Windows.Media.ScaleTransform)body.RenderTransform).ScaleX==1,"a panel grows and appears ("+early.ToString("0.00")+", "+small.ToString("0.00")+")");
  Sound.Now=new Sound.State{Available=true,Volume=.5f};bar.status.SoundChanged();Wait(120);Checks.Is(Math.Abs(((FrameworkElement)panel.Child).PointToScreen(new Point(0,0)).X-before)<1&&Math.Abs(before+(bar.status.Used+16)*bar.scale-bar.screen.Bounds.Right)<1.5,"its place does not depend on the movement or on new contents");
  bar.status.Click();Checks.Is(panel.IsOpen,"it does not vanish at once");Wait(60);double fading=body.Opacity;Checks.Is(fading<1&&fading>0,"it fades");Wait(220);Checks.Is(!panel.IsOpen&&leaving.Count==0,"and is closed");
  bar.status.Click();Wait(300);foreach(var b in bars)b.status.Dismiss();Wait(260);Checks.Is(!bar.status.Panel.IsOpen,"another program in front closes it");

  // An icon that comes and one that goes
  var extra=new[]{"Test",@"C:\Windows\notepad.exe",@"C:\Windows\notepad.exe","notepad"};int kids=bar.canvas.Children.Count;var more=AllItems();more.Add(extra);bar.SetItems(more);var fresh=bar.buttons.Last();Wait(50);var size=(System.Windows.Media.ScaleTransform)fresh.Tag;
  Checks.Is(fresh.Opacity<1&&size.ScaleX<1,"a new icon grows in");Wait(420);Checks.Is(fresh.Opacity==1&&size.ScaleX==1,"to its full size");
  bar.SetItems(AllItems());Wait(50);Checks.Is(bar.canvas.Children.Contains(fresh)&&fresh.Opacity>0&&fresh.Opacity<1,"a closed one fades where it stood");Wait(420);Checks.Is(bar.canvas.Children.Count==kids,"and nothing of it is left");

  // Hover and press
  var tile=bar.buttons[4];var grip=(System.Windows.Media.ScaleTransform)tile.Tag;Lift(tile,1.07,170);Wait(260);Checks.Is(Math.Abs(grip.ScaleX-1.07)<.001,"the icon under the pointer rises");Lift(tile,.88,80);Wait(30);double mid=grip.ScaleX;Wait(120);Checks.Is(mid<1.07&&mid>.88&&Math.Abs(grip.ScaleX-.88)<.001,"and gives way when pressed");Lift(tile,1,200);Wait(260);

  // Dragging: icon 3 is carried over two neighbours
  var item=bar.items[3];tile=bar.buttons[3];var next=bar.buttons[4];double home=System.Windows.Controls.Canvas.GetLeft(next);bar.grab=item;bar.dragging=true;bar.Pull(item,new Vector(bar.step*2.1,-12));Wait(40);double part=home-System.Windows.Controls.Canvas.GetLeft(next);Wait(420);double full=home-System.Windows.Controls.Canvas.GetLeft(next);
  Checks.Is(part>0&&part<bar.step&&Math.Abs(full-bar.step)<.5,"neighbours move aside while an icon is carried ("+part.ToString("0")+" of "+full.ToString("0")+" px)");Checks.Is(bar.room[5]!=0&&bar.room[6]==0,"only those on the way");
  bar.Release(item,tile);bar.grab=null;bar.dragging=false;double let=System.Windows.Controls.Canvas.GetLeft(tile),want=bar.Base(3)+bar.step*2.1-tile.Width/2;Checks.Is(Math.Abs(let-want)<4,"the icon starts from the hand, "+(let-want).ToString("0.0")+" px off");Wait(600);
  Checks.Is(Math.Abs(System.Windows.Controls.Canvas.GetLeft(tile)+tile.Width/2-bar.Base(3))<.5&&Math.Abs(System.Windows.Controls.Canvas.GetLeft(next)-home)<.5,"and everybody glides home");
  Wait(150);Checks.Is(bar.frames==null&&moving==0&&metronome==null,"nothing runs after that");

  // Right block: auto-hide and the player
  opt.Hide=2;bar.Wake();bar.Check();Wait(70);double way=bar.status.Shift;bool seen=bar.status.IsVisible;Wait(500);Checks.Is(seen&&way>0&&!bar.status.IsVisible,"the block slides away with the dock ("+way.ToString("0")+" px on the way)");opt.Hide=0;bar.Wake();bar.Check();Wait(500);Checks.Is(bar.status.IsVisible&&bar.status.Shift==0&&bar.slide.x==0,"and returns");
  double narrow=bar.status.PlateWidth;Media.Now=new Media.State{Active=true,Playing=true,Title="x",Artist="",App=""};bar.status.MediaChanged();Wait(70);double half=bar.status.PlateWidth;Wait(420);Checks.Is(half>narrow&&half<bar.status.PlateWidth&&bar.status.PlateWidth==narrow+95,"the block widens smoothly for the player ("+narrow+", "+half.ToString("0")+", "+bar.status.PlateWidth+")");
  Media.Now=new Media.State();bar.status.MediaChanged();Wait(60);bar.Place();Wait(450);Checks.Is(bar.status.PlateWidth==narrow,"and narrows again, even when the dock is laid out meanwhile");

  // Change of style
  opt.Theme=1;var photo=bar.Before();bar.ClearTiles();bar.SetItems(AllItems());bar.Place();bar.After(photo);Wait(60);Checks.Is(photo!=null&&bar.veil.Children.Count==1&&bar.canvas.Opacity<1,"styles melt into each other");Wait(420);Checks.Is(bar.veil.Children.Count==0&&bar.canvas.Opacity==1,"the old picture is gone");opt.Theme=0;

  // Quick and off
  opt.Speed=3;bar.ClearTiles();bar.SetItems(AllItems());bar.Place();bar.status.Click();Checks.Is(bar.status.Panel.IsOpen&&Inner(bar.status.Panel).Opacity==1,"without animation a panel is there at once");bar.status.Click();Checks.Is(!bar.status.Panel.IsOpen,"and gone at once");opt.Speed=1;
  Wait(200);Checks.Is(moving==0&&leaving.Count==0&&metronome==null,"no movement is left running");bar.retired=true;bar.Close();
 }
 public static void FreshChecks(){
  new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};testing=true;binInTests=true;opt=Profile.LoadOptions();opt.Hide=0;opt.Island=opt.Bell=opt.Bin=opt.LanguageSign=true;pins=Profile.LoadPins();
  Notices.Changed+=delegate{foreach(var b in bars)b.status.NoticesChanged();};
  var bar=new Luna(Forms.Screen.PrimaryScreen);bar.Opacity=0;bars.Add(bar);bar.Show();bar.Place();Wait(250);
  Checks.Is(IsBin(bar.items.Last())&&bar.buttons.Count==pins.Count+PinOffset+1,"the bin stands at the end of the dock");

  // Capsule
  bar.Say("volume",Symbol("\uE994",18,"#FFFFFF"),"Громкость",null,.48);Wait(450);var isle=bar.island;
  Checks.Is(isle.Shown&&isle.IsVisible&&isle.Number=="48 %","capsule appears with the level");
  Shot((FrameworkElement)isle.Content,"isle1.png");
  double foot=isle.Top+isle.Height,plate=bar.Top+bar.edge;Checks.Is(Math.Abs(isle.Left+isle.Width/2-(bar.Left+bar.mid))<1&&foot-16<=plate,"it stands in the middle above the dock, "+(plate-foot+16).ToString("0")+" px away");
  for(int i=0;i<10;i++){bar.Say("volume",Symbol("\uE994",18,"#FFFFFF"),"Громкость",null,.5+i*.02);Wait(30);}
  Checks.Is(bar.island==isle&&isle.Number=="68 %","turning the wheel changes the same capsule");
  bar.Say("track",Symbol("\uE8D6",16,"#FFFFFF"),"Название песни","Исполнитель",-1);Wait(350);Checks.Is(isle.Text=="Название песни","another event takes its place");Shot((FrameworkElement)isle.Content,"isle2.png");
  bar.Say("corner",Symbol("\uE994",18,"#FFFFFF"),"Громкость",null,.3,bar.length-180);Wait(100);Checks.Is(isle.Left+isle.Width<=bar.Left+bar.length+1,"near the corner it stays on the screen");
  Checks.Is(Soon(()=>!isle.IsVisible,3500),"and it leaves by itself");
  bar.full=true;bar.Say("x",new System.Windows.Controls.Border(),"x",null,-1);Checks.Is(!isle.Shown,"nothing appears over a game");bar.full=false;

  // Language
  WatchLanguage();int real=typedWith;Checks.Is(sign==null,"the first look at a window is not a switch");
  if(real!=0){typedWith=real==0x409?0x419:0x409;testing=false;int me=own;WatchLanguage();testing=true;Checks.Is(sign!=null&&sign.IsVisible&&sign.Text.Length==2,"a switch shows the language: "+(sign==null?"-":sign.Text));Checks.Is(Soon(()=>!sign.IsVisible,2500),"the sign goes away");}

  // Volume of one application: our own silent player
  string wav=Paths.Data+"silence.wav";using(var w=new BinaryWriter(File.Create(wav))){int n=8000*40;w.Write("RIFF".ToCharArray());w.Write(36+n);w.Write("WAVEfmt ".ToCharArray());w.Write(16);w.Write((short)1);w.Write((short)1);w.Write(8000);w.Write(8000);w.Write((short)1);w.Write((short)8);w.Write("data".ToCharArray());w.Write(n);w.Write(Enumerable.Repeat((byte)128,n).ToArray());}
  Sound.Start();var player=new Windows.Media.Playback.MediaPlayer{Volume=0};player.CommandManager.IsEnabled=false;player.Source=Windows.Media.Core.MediaSource.CreateFromUri(new Uri(wav));player.Play();Wait(900);
  bool found=false;double level=-1;string self=Process.GetCurrentProcess().ProcessName;for(int i=0;i<5;i++)Sound.NudgeApp(self,-1,(f,l)=>{found=f;level=l;});Sound.Drain();Wait(150);
  Checks.Is(found&&Math.Abs(level-.8)<.011,"five turns of the wheel over an icon: "+Math.Round(level*100)+" %");for(int i=0;i<5;i++)Sound.NudgeApp(self,1,(f,l)=>{level=l;});Sound.Drain();Wait(100);Checks.Is(level>.99,"and back");
  Sound.NudgeApp("no-such-program",1,(f,l)=>{found=f;});Sound.Drain();Wait(80);Checks.Is(!found,"a silent program is reported as silent");player.Dispose();

  // Notifications: ours appears and only ours is removed
  Notices.Start();Notices.Drain();Wait(300);Notices.Drain();Wait(100);Checks.Is(Notices.Allowed,"Windows lets the dock read notifications");int others=Notices.Now.Count;
  string mark="Luna check "+Guid.NewGuid().ToString("N");var xml=new Windows.Data.Xml.Dom.XmlDocument();xml.LoadXml("<toast><visual><binding template='ToastGeneric'><text>"+mark+"</text><text>Body</text></binding></visual><audio silent='true'/></toast>");
  const string shell=@"{1AC14E77-02E7-4E5D-B744-2EB1AE5198B7}\WindowsPowerShell\v1.0\powershell.exe";var clock=Stopwatch.StartNew();
  Windows.UI.Notifications.ToastNotificationManager.CreateToastNotifier(shell).Show(new Windows.UI.Notifications.ToastNotification(xml));
  bool came=Soon(()=>Notices.Now.Any(n=>n.Title==mark),23000);Checks.Is(came&&clock.ElapsedMilliseconds<4000,"a new notification arrives after "+clock.ElapsedMilliseconds+" ms");
  if(came){var mine=Notices.Now.First(n=>n.Title==mark);Checks.Is(Notices.Fresh&&mine.Body=="Body"&&mine.App.Length>0,"with its text and program ("+mine.App+"), the bell gets a dot");Notices.Seen();Checks.Is(!Notices.Fresh,"opening the panel clears the dot");
   Notices.Remove(mine.Id);Notices.Drain();Notices.Ask();Notices.Drain();Wait(200);Notices.Drain();Checks.Is(Notices.Now.All(n=>n.Id!=mine.Id)&&Notices.Now.Count>=others,"only this one is removed, "+others+" others stay");}

  Notices.AskClips();Notices.DrainClips();Wait(50);Checks.Is(Notices.ClipsOn&&Notices.Clips.Count>0,"clipboard history: "+Notices.Clips.Count+" entries");
  var top=Notices.Clips.FirstOrDefault();string held=null;try{if(System.Windows.Clipboard.ContainsText())held=System.Windows.Clipboard.GetText();}catch{}
  // Chosen again only when it is what the clipboard holds anyway.
  if(top!=null&&top.Text!=null&&top.Text==held){bool taken=false;Notices.Take(top,()=>taken=true);Notices.DrainClips();Checks.Is(Soon(()=>taken)&&System.Windows.Clipboard.GetText()==held,"an entry can be chosen");}else Console.WriteLine("info  the clipboard holds something else, choosing is not checked");
  Notices.Clips=new List<Notices.Clip>();

  // Pictures with invented contents
  var kept=Notices.Now;var utc=DateTime.UtcNow;
  Notices.Now=new List<Notices.Item>{new Notices.Item{Id=1,App="Почта",AppId="",Title="Встреча перенесена",Body="Новое время: завтра в 11:00, ссылка прежняя.",Time=utc.AddMinutes(-4)},new Notices.Item{Id=2,App="Почта",AppId="",Title="Заказ доставлен",Body="",Time=utc.AddHours(-3)},new Notices.Item{Id=3,App="Музыка",AppId="",Title="Вышел новый альбом",Body="Послушайте прямо сейчас",Time=utc.AddDays(-2)}};
  Save(bar.status.NoticeSheet(),"notices.png");
  Notices.Clips=new List<Notices.Clip>{new Notices.Clip{Text="Скопированный текст, который можно вставить одним щелчком",Time=utc},new Notices.Clip{Text="https://example.com",Time=utc.AddMinutes(-20)}};Save(bar.status.NoticeSheet(1),"clips.png");Notices.Now=kept;Notices.Clips=new List<Notices.Clip>();
  Sound.Update(true);Sound.Drain();Wait(80);{var sheet=bar.status.SoundSheet();Checks.Is(sheet.Width==bar.status.Used,"the sound panel is as wide as the block");Save(sheet,"control.png");}
  binFull=true;Save(Tile(BinTile,100),"bin-full.png");binFull=false;Save(Tile(BinTile,100),"bin-empty.png");
  foreach(var pair in new[]{new KeyValuePair<string,string[]>("menu-start.png",StartTile),new KeyValuePair<string,string[]>("menu-app.png",pins.First(p=>CanElevate(p)))}){bar.Menu(pair.Value);Wait(200);Shot(bar.popup,pair.Key);bar.popup.IsOpen=false;Wait(60);}

  // Recycle Bin: one file of ours goes in, is found there and is removed again
  string file=Paths.Data+"Luna check "+Guid.NewGuid().ToString("N")+".txt",name=Path.GetFileNameWithoutExtension(file);File.WriteAllText(file,"x");
  Checks.Is(Accepts(BinTile,new[]{file})&&!Accepts(StartTile,new[]{file}),"files can be dropped on the bin");ToBin(new[]{file});Checks.Is(Soon(()=>!File.Exists(file)),"the file leaves its folder");
  string inside=null;dynamic explorer=Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application"));foreach(dynamic i in explorer.NameSpace(10).Items())if(((string)i.Name).StartsWith(name))inside=i.Path;
  Checks.Is(inside!=null&&File.Exists(inside),"and can be restored from the bin");
  if(inside!=null&&Path.GetFileName(inside).StartsWith("$R")){File.Delete(inside);File.Delete(Path.Combine(Path.GetDirectoryName(inside),"$I"+Path.GetFileName(inside).Substring(2)));}

  Checks.Is(!Weather.On,"no city: the weather asks nobody");opt.City="Paris";Weather.Ask();
  Checks.Is(Soon(()=>Weather.Now!=null||Weather.Problem!=null,15000)&&Weather.Now!=null,"weather: "+(Weather.Now==null?Weather.Problem:Weather.Now.Place+" "+Weather.Degrees(Weather.Now.Degrees)+", "+Weather.Words(Weather.Now.Code)+", "+Weather.Now.Days.Count+" days"));
  if(Weather.Now!=null){var box=Status.Sheet(12);box.Padding=new Thickness(14);box.Width=270;box.Child=bar.status.WeatherView();Save(box,"weather.png");}
  Checks.Is(NetMeter.Text()!=null&&Soon(()=>NetMeter.Text().Contains("↓"),3000),"network speed is measured");
  string log=File.Exists(Paths.Data+"checks.log")?File.ReadAllText(Paths.Data+"checks.log"):"";Checks.Is(!log.Contains("Luna check")&&!log.Contains("Paris"),"no contents in the log");
  bar.retired=true;bar.Close();
 }
 public static void WindowChecks(){
  new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};testing=true;opt=Profile.LoadOptions();opt.Hide=0;opt.Dots=true;opt.DotsHere=false;pins=Profile.LoadPins();
  string helper=Paths.Root+"LunaCards.exe",name="LunaCards";File.Copy(Paths.Root+"Checks.exe",helper,true);
  var pin=new[]{"Test",helper,helper,name};pins.Insert(5,pin);Listen();
  Func<string,Process> open=mode=>Process.Start(new ProcessStartInfo(helper,"window -6000 -3000 "+mode){UseShellExecute=false,CreateNoWindow=true});
  Func<List<IntPtr>> all=()=>{List<IntPtr> l;return windows.TryGetValue(name,out l)?l.ToList():new List<IntPtr>();};
  var ghosts=new List<Process>();
  var bar=new Luna(Forms.Screen.PrimaryScreen);bar.Opacity=0;bars.Add(bar);bar.Show();bar.Place();
  try{
   for(int i=1;i<4;i++)ghosts.Add(open("off "+i));Wait(1300);
   var three=all();Checks.Is(three.Count==3,"three windows found");
   var tile=bar.buttons[bar.items.IndexOf(pin)];bar.hover=pin;
   var peek=bar.peek=new Peek(bar,tile,name,three);peek.Show();peek.DrawThumbs();peek.Appear();peek.Reveal();Wait(250);
   Checks.Is(peek.Count==3,"three live thumbnails");double wide=peek.Width;
   using(var shot=new System.Drawing.Bitmap((int)(peek.Width*bar.scale),(int)(peek.Height*bar.scale)))using(var g=System.Drawing.Graphics.FromImage(shot)){
    g.CopyFromScreen((int)(peek.Left*bar.scale),(int)(peek.Top*bar.scale),0,0,shot.Size);shot.Save(Paths.Data+"peek.png");}
   peek.Press(three[1]);Wait(500);
   Checks.Is(!IsWindow(three[1])&&IsWindow(three[0])&&IsWindow(three[2]),"the cross closes exactly its window");
   Checks.Is(bar.peek==peek&&peek.Shown.SequenceEqual(new[]{three[0],three[2]})&&peek.Count==2,"the panel stays open with the other two");
   Checks.Is(peek.IsMouseOver||peek.Width<wide,"and fits them");
   peek.Press(three[0]);peek.Press(three[2]);Wait(500);Checks.Is(bar.peek==null,"the last window closes the panel");

   bar.hover=null;ghosts.Add(open("ask"));Wait(1000);var ask=all().FirstOrDefault();CloseTask(ask);Wait(700);
   
   IntPtr question=IntPtr.Zero;EnumWindows(delegate(IntPtr w,IntPtr u){if(IsWindowVisible(w)&&GetWindow(w,4)==ask)question=w;return true;},IntPtr.Zero);
   Checks.Is(ask!=IntPtr.Zero&&IsWindow(ask)&&!IsWindowEnabled(ask)&&question!=IntPtr.Zero,"a program with unsaved work asks its question and stays open");
   Checks.Is(Question(ask)==question,"the dock finds the question even if it appeared in the background");
   Wait(900);Checks.Is(IsWindow(ask),"cancelling the question keeps the window");ghosts.Last().Kill();Wait(300);

   var many=Enumerable.Range(1,63).Select(i=>new IntPtr(0x7FFF0000+i)).ToList();var big=new Peek(bar,tile,"many",many);
   int page=big.Shown.Count;var top=big.Shown;big.Wheel(1);
   Checks.Is(page<63&&page%5==0&&big.Shown.SequenceEqual(many.Skip(5).Take(page)),"63 windows: "+page+" are visible, the wheel shows the next row");
   for(int i=0;i<20;i++)big.Wheel(1);Checks.Is(big.Shown.Last()==many.Last(),"the last one can be reached");for(int i=0;i<20;i++)big.Wheel(-1);Checks.Is(big.Shown.SequenceEqual(top),"and back");big.Close();

   var dot=bar.dots[bar.items.IndexOf(pin)];string normal=Paint(DotColor).ToString();Checks.Is(Soon(()=>!Calling(name)&&dot.Background.ToString()==normal,2500),"a closed question leaves no colour behind");
   ghosts.Add(open("flash"));Wait(1000);Checks.Is(!Calling(name)&&dot.Opacity==1&&dot.Background.ToString()==normal,"open application has the usual strip");
   var flash=all().FirstOrDefault();var others=bar.dots.Where(d=>d!=dot).Select(d=>d.Background.ToString()).Distinct().ToList();
   Wait(900);Checks.Is(attention.Contains(flash)&&dot.Background.ToString()==Paint(AttentionColor).ToString(),"it asks for attention: the strip changes colour");
   Checks.Is(others.Count==1&&bar.dots.Where(d=>d!=dot).All(d=>d.Background.ToString()==normal),"other strips do not");
   Wait(2600);Checks.Is(dot.Background.ToString()!=normal&&dot.Opacity==1,"blinking is over, the colour stays");
   bar.SetItems(AllItems());Place(bar);Checks.Is(dot.Background.ToString()!=normal,"and survives a redraw of the dock");
   WindowChanged(IntPtr.Zero,3,flash,0,0,0,0);Wait(260);Checks.Is(dot.Background.ToString()==normal&&attention.Count==0,"opening the window returns the usual colour");
   Called(flash);Wait(260);Checks.Is(dot.Background.ToString()!=normal,"a new request is shown again");
   ghosts.Last().Kill();Wait(500);Checks.Is(attention.Count==0&&dot.Opacity==0,"closing the window removes the strip");
  }finally{foreach(var g in ghosts)try{g.Kill();}catch{}Unlisten();bar.retired=true;bar.Close();}
 }
 static void Place(Luna b){b.Place();}
 public static void MonitorChecks(){
  new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};opt=Profile.LoadOptions();opt.OpenHere=true;pins=Profile.LoadPins();
  var all=Forms.Screen.AllScreens;if(all.Length<2){Console.WriteLine("info  one screen, nothing to check");return;}
  var a=all[0];var b=all[1];string helper=Paths.Root+"LunaWin.exe";File.Copy(Paths.Root+"Checks.exe",helper,true);
  var pin=new[]{"Test",helper,helper,"LunaWin"};pins.Add(pin);Listen();
  Func<string,Process> open=mode=>Process.Start(new ProcessStartInfo(helper,"window "+(a.WorkingArea.Left+200)+" "+(a.WorkingArea.Top+150)+" "+mode){UseShellExecute=false,CreateNoWindow=true});
  Func<HashSet<IntPtr>> mine=()=>{dirty=true;Sample();List<IntPtr> l;return new HashSet<IntPtr>(windows.TryGetValue("LunaWin",out l)?l:new List<IntPtr>());};
  Func<HashSet<IntPtr>,IntPtr> fresh=old=>mine().FirstOrDefault(h=>!old.Contains(h));
  Func<IntPtr,string> where=h=>Forms.Screen.FromHandle(h).DeviceName;RectI r,q;
  var ghosts=new List<Process>();
  try{
   ghosts.Add(open("normal"));Wait(900);var first=fresh(new HashSet<IntPtr>());
   Checks.Is(first!=IntPtr.Zero&&where(first)==a.DeviceName,"window opened without the dock stays where the program put it");GetWindowRect(first,out q);
   foreach(string mode in new[]{"normal","max","min","stubborn","full"}){
    var old=mine();Expect(pin,b);ghosts.Add(open(mode));Wait(1250);var h=fresh(old);
    if(h==IntPtr.Zero){Checks.Is(false,mode+": window not found");continue;}
    GetWindowRect(h,out r);bool there=where(h)==b.DeviceName;
    if(mode=="normal")Checks.Is(there&&r.r-r.x==900&&r.b-r.y==600&&r.x-b.WorkingArea.Left==200&&r.y-b.WorkingArea.Top==150,"new window appears on the chosen screen, same size and place");
    if(mode=="max")Checks.Is(there&&(GetLong(h,-16)&0x1000000)!=0,"maximized window stays maximized on the chosen screen");
    if(mode=="min")Checks.Is(there&&IsIconic(h),"minimized window stays minimized and belongs to the chosen screen");
    if(mode=="stubborn")Checks.Is(there,"window that jumps back is moved once more");
    if(mode=="full")Checks.Is(!there,"full screen program is left where it opened");
   }
   GetWindowRect(first,out r);Checks.Is(r.x==q.x&&r.y==q.y,"window that was already open has not moved");
   MoveTo(first,a,b);Wait(200);Checks.Is(where(first)==b.DeviceName,"menu command moves a window to the other screen");
   MoveTo(first,b,a);Wait(200);GetWindowRect(first,out r);Checks.Is(r.x==q.x&&r.y==q.y&&r.r==q.r,"and back to exactly the same place");
   opt.OpenHere=false;openings.Clear();var before=mine();Expect(pin,b);ghosts.Add(open("normal"));Wait(900);var last=fresh(before);
   Checks.Is(last!=IntPtr.Zero&&where(last)==a.DeviceName,"switched off in settings: Windows decides");
  }finally{foreach(var g in ghosts)try{g.Kill();}catch{}Unlisten();}
 }
 static void Wait(int ms){
  var frame=new DispatcherFrame();var t=new DispatcherTimer(DispatcherPriority.Normal){Interval=TimeSpan.FromMilliseconds(ms)};t.Tick+=delegate{t.Stop();frame.Continue=false;};t.Start();Dispatcher.PushFrame(frame);}
 static void Rate(string what,List<long> ticks,string device){
  var gaps=ticks.Zip(ticks.Skip(1),(a,b)=>(b-a)*1000.0/Stopwatch.Frequency).OrderBy(x=>x).ToList();
  Checks.Is(gaps.Count>15&&gaps[gaps.Count/2]<8,what+" "+device+": "+ticks.Count+" steps, median "+gaps[gaps.Count/2].ToString("0.00")+" ms, 95% "+gaps[(int)(gaps.Count*.95)].ToString("0.00")+" ms");}
 // Invisible stand-ins with the size and place of a real Steam notification.
 public static void ToastChecks(){
  new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
  testing=true;opt=Profile.LoadOptions();pins=Profile.LoadPins();opt.Hide=0;
  var one=new Luna(Forms.Screen.AllScreens.Last());one.Opacity=0;bars.Add(one);one.Show();one.Place();Wait(300);
  for(int round=0;round<10;round++)ToastRound();
  one.retired=true;one.Close();
 }
 static void ToastRound(){
  var b0=bars.Last();var area=b0.screen.Bounds;int plate=(int)((b0.status.Top+8)*b0.scale);RectI q;
  Func<int,int,IntPtr> toast=(rightGap,bottom)=>{var h=Checks.Toast(area.Right-rightGap-283,bottom-70,283,70);ShowWindowAsync(h,4);ToastShown(h);return h;};
  var low=toast(0,plate+8);Wait(400);GetWindowRect(low,out q);
  Checks.Is(q.b==plate-ToastGap,"notification resting on the clock is lifted above it");
  var fine=toast(0,plate-8);Wait(300);GetWindowRect(fine,out q);Checks.Is(q.b==plate-8,"notification that does not touch the clock stays");
  var menuLike=toast(120,plate+8);Wait(300);GetWindowRect(menuLike,out q);Checks.Is(q.b==plate+8,"menu at the pointer stays");
  var slider=toast(0,plate+70);bool kept=true;for(int i=0;i<12;i++){int y=plate-i*6;SetWindowPos(slider,IntPtr.Zero,area.Right-283,y,0,0,0x15);Wait(15);GetWindowRect(slider,out q);kept&=q.y==y;}
  Checks.Is(kept,"its own sliding is not disturbed");Wait(400);GetWindowRect(slider,out q);Toast st;toasts.TryGetValue(slider,out st);Checks.Is(q.b==plate-ToastGap,"and it ends above the clock (bottom "+(q.b-plate)+" from the block, moves "+(st==null?-1:st.moves)+", calm "+(st==null?-1:st.calm)+")");
  foreach(var h in new[]{low,fine,menuLike,slider})ShowWindowAsync(h,0);Wait(200);
  Checks.Is(toasts.Count==0&&!toastTimer.IsEnabled,"nothing runs after notifications close");
 }
 public static void DockChecks(){
  new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
  testing=true;opt=Profile.LoadOptions();pins=Profile.LoadPins();opt.Hide=0;opt.Magnify=false;
  // Motion must not depend on the refresh rate.
  var a=new Spring{x=100};var b=new Spring{x=100};for(int i=0;i<60;i++)a.Step(0,37,1/600.0,0);for(int i=0;i<6;i++)b.Step(0,37,1/60.0,0);
  Checks.Is(Math.Abs(a.x-b.x)<1e-6,"same movement at 60 and 600 frames per second");
  a=new Spring{x=100};for(int i=0;i<5;i++)a.Step(0,37,.006,0);double v=a.v;var c=a;c.Step(100,37,1e-6,0);
  Checks.Is(Math.Abs(c.v-v)<1,"reversing keeps the current speed");

  Checks.Is(MainProgram(@"C:\Steam\bin\cef\cef.win7x64\steamwebhelper.exe")==@"C:\Steam\steam.exe"&&MainProgram(@"C:\x\brave.exe")==@"C:\x\brave.exe","Steam windows belong to the Steam icon");
  // Real windows first: read only.
  testing=false;dirty=true;Sample();var free=new List<Forms.Screen>();
  foreach(var s in Forms.Screen.AllScreens){
   RectI r;var top=TopWindow(s.Bounds);bool busy=top!=IntPtr.Zero&&GetWindowRect(top,out r)&&CoversScreen(top,r,s);
   uint pid;GetWindowThreadProcessId(top,out pid);string image=pid==0?"desktop":Path.GetFileName(ImageOf(pid)??"?");
   Console.WriteLine("info  "+s.DeviceName+" in front: "+image+(busy?", full screen, this screen is left alone":""));if(!busy)free.Add(s);
  }
  testing=true;if(free.Count==0){Checks.Is(false,"no free screen for the dock checks");return;}
  foreach(var s in free){
   var bar=new Luna(s);bar.Opacity=0;bars.Add(bar);bar.Show();bar.Place();
  }
  Wait(400);
  var windows0=bars.Select(x=>new WindowInteropHelper(x).Handle).Concat(bars.Select(x=>new WindowInteropHelper(x.status).Handle)).ToList();
  var rects=windows0.Select(h=>{RectI r;GetWindowRect(h,out r);return r;}).ToList();
  var tiles=bars[0].buttons.ToList();var content=bars[0].status.Content;
  var extra=new[]{"Test",@"C:\Windows\notepad.exe",@"C:\Windows\notepad.exe","notepad"};
  foreach(var x in bars)x.drawTimes.Clear();
  var more=AllItems();more.Add(extra);foreach(var x in bars)x.SetItems(more);
  Checks.Is(bars.All(x=>x.buttons.Count==tiles.Count+1)&&bars[0].buttons.Take(tiles.Count).SequenceEqual(tiles),"opening an application adds one tile and keeps the other "+tiles.Count);
  double begin=System.Windows.Controls.Canvas.GetLeft(tiles[0]);Wait(700);double end=System.Windows.Controls.Canvas.GetLeft(tiles[0]);
  Checks.Is(Math.Abs(begin-end)>15,"neighbours glide to their places ("+(begin-end).ToString("0")+" px)");
  foreach(var x in bars)Rate("row movement on",x.drawTimes,x.screen.DeviceName);
  Checks.Is(bars.All(x=>x.frames==null&&!x.idle.IsEnabled),"nothing runs after the movement ends");
  foreach(var x in bars)x.SetItems(AllItems());Wait(700);
  Checks.Is(bars[0].buttons.SequenceEqual(tiles)&&Math.Abs(System.Windows.Controls.Canvas.GetLeft(tiles[0])-begin)<1,"closing it returns the row to the same place");
  foreach(var x in bars){x.SetItems(AllItems());x.Place();}Wait(300);
  var now=bars.Select(x=>new WindowInteropHelper(x).Handle).Concat(bars.Select(x=>new WindowInteropHelper(x.status).Handle)).ToList();
  Checks.Is(now.SequenceEqual(windows0)&&ReferenceEquals(content,bars[0].status.Content),"docks, clocks and their contents are not recreated");
  Checks.Is(now.Select(h=>{RectI r;GetWindowRect(h,out r);return r;}).SequenceEqual(rects),"no window moved or changed size");
  int theme=opt.Theme;opt.Theme=1;foreach(var x in bars){x.ClearTiles();x.SetItems(AllItems());x.Place();}Wait(200);
  Checks.Is(new WindowInteropHelper(bars[0]).Handle==windows0[0]&&bars[0].buttons[0]!=tiles[0],"theme change redraws tiles inside the same window");opt.Theme=theme;

  opt.Hide=2;foreach(var x in bars){x.drawTimes.Clear();x.Wake();}Wait(700);
  foreach(var x in bars)Rate("auto-hide on",x.drawTimes,x.screen.DeviceName);
  Checks.Is(bars.All(x=>x.slide.x>x.ph),"dock is hidden at the edge");
  opt.Hide=0;foreach(var x in bars)x.Wake();Wait(600);foreach(var x in bars)x.Check();Checks.Is(bars.All(x=>x.slide.x==0&&x.status.IsVisible),"dock and clock are back");

  // An invisible borderless window over the last screen stands in for a video or a game.
  var last=bars.Last();var form=new Forms.Form{Text="Luna test",FormBorderStyle=Forms.FormBorderStyle.None,StartPosition=Forms.FormStartPosition.Manual,Bounds=last.screen.Bounds,Opacity=0};
  ShowWindowAsync(form.Handle,4);Wait(150);standIn=form.Handle;
  RectI fr;GetWindowRect(form.Handle,out fr);Checks.Is(CoversScreen(form.Handle,fr,last.screen),"borderless window counts as full screen");
  last.Check();Wait(500);
  Checks.Is(last.parked&&!last.IsVisible&&!last.status.IsVisible,"dock and clock leave the screen with the video");
  Checks.Is(bars.Take(bars.Count-1).All(x=>x.IsVisible&&!x.parked),"docks on other screens stay ("+(bars.Count-1)+" checked)");
  standIn=IntPtr.Zero;form.Close();last.Check();Wait(600);
  Checks.Is(last.IsVisible&&last.slide.x==0&&last.status.IsVisible,"both return after the video");

  var t=Stopwatch.StartNew();for(int i=0;i<50;i++){dirty=true;Sample();}
  Checks.Is(t.ElapsedMilliseconds<1500,"one pass over open windows takes "+(t.ElapsedMilliseconds/50.0).ToString("0.0")+" ms");
  foreach(var x in bars){x.retired=true;x.Close();}
 }
}

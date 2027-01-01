using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Runtime.InteropServices;

// Smaller comforts: keys, recent programs, Caps Lock, removable drives, the desktop.
partial class Luna{
 [DllImport("user32.dll")]static extern bool RegisterHotKey(IntPtr h,int id,uint mods,uint key);
 [DllImport("user32.dll")]static extern bool UnregisterHotKey(IntPtr h,int id);
 [DllImport("user32.dll")]static extern short GetKeyState(int key);
 const int KeySnip=11,KeyAll=12,KeyBack=13,KeyMic=14;static readonly HashSet<int> taken=new HashSet<int>();static string keysNow="";
 // Only free combinations are used. A key of another program stays with that program.
 static void ApplyKeys(){
  if(shellEars==null)return;string want=opt.SnipKey+"|"+opt.SwitchKey+"|"+opt.MicKey;if(want==keysNow)return;keysNow=want;taken.Clear();foreach(int id in new[]{KeySnip,KeyAll,KeyBack,KeyMic})UnregisterHotKey(shellEars.Handle,id);
  Action<int,uint,uint> ask=(id,mods,key)=>{if(!RegisterHotKey(shellEars.Handle,id,mods|0x4000,key)){taken.Add(id);Log.Write("key "+id+" belongs to another program");}};
  if(opt.SnipKey)ask(KeySnip,3,0x53);if(opt.MicKey)ask(KeyMic,3,0x58);if(opt.SwitchKey){ask(KeyAll,1,0xC0);ask(KeyBack,5,0xC0);}}
 static void Hot(int id){if(id==KeySnip)Snip.Start(Snip.Area);else if(id==KeyMic)SwitchMic();else if(id==KeyAll)AllWindows(true,1);else if(id==KeyBack)AllWindows(true,-1);}

 // ---- programs that were closed a moment ago, as in the Dock of macOS
 static class Recents{
  const int Kept=8,Seen=3;static List<string[]> list;static string FilePath{get{return Paths.Data+"recent.tsv";}}
  static List<string[]> All{get{if(list==null){list=new List<string[]>();try{if(opt.Recent&&File.Exists(FilePath))list=File.ReadAllLines(FilePath).Select(l=>l.Split('\t')).Where(a=>a.Length==4&&File.Exists(a[1])).Take(Kept).ToList();}catch{}}return list;}}
  public static bool Has(string[] p){return opt.Recent&&All.Contains(p);}
  public static string[] Of(string name){return opt.Recent?All.FirstOrDefault(p=>String.Equals(p[3],name,StringComparison.OrdinalIgnoreCase)):null;}
  // Nothing is noted while the switch is off. Windows does not let Store programs be started by their path.
  public static void Note(IEnumerable<string[]> open){
   if(!opt.Recent)return;bool changed=false;foreach(var p in open)if(!All.Contains(p)&&p[1].EndsWith(".exe",StringComparison.OrdinalIgnoreCase)&&p[1].IndexOf(@"\WindowsApps\",StringComparison.OrdinalIgnoreCase)<0){All.RemoveAll(x=>x[3].Equals(p[3],StringComparison.OrdinalIgnoreCase));All.Insert(0,p);changed=true;}
   if(changed){while(All.Count>Kept)All.RemoveAt(All.Count-1);Store();}}
  public static IEnumerable<string[]> Closed(){return opt.Recent?All.Where(p=>!running.ContainsKey(p[3])&&!Pinned(p[3])).Take(Seen):Enumerable.Empty<string[]>();}
  static void Store(){if(testing&&Paths.Tag=="")return;try{File.WriteAllLines(FilePath,All.Select(p=>String.Join("\t",p)),new UTF8Encoding(false));}catch{}}
  public static void Drop(string[] p){All.Remove(p);Store();}
  public static void Clear(){list=null;try{File.Delete(FilePath);}catch{}}
 }

 // ---- Caps Lock
 static int capsWas=-1;
 static void WatchCaps(){
  int on=GetKeyState(0x14)&1;if(on==capsWas)return;bool first=capsWas<0;capsWas=on;if(first||!opt.CapsSign)return;TellCaps(on==1);}
 static void TellCaps(bool on){var b=Here();if(b!=null)b.Say("caps",Symbol(on?"\uE72E":"\uE785",17,opt.Theme==1?"#20263B":"#FFFFFF"),on?"Caps Lock включён":"Caps Lock выключен",null,-1);}

 // ---- removable drives
 static class Usb{
  public sealed class Drive{public string Letter,Label;}
  public static volatile List<Drive> Now=new List<Drive>();static bool known;static string leaving1;static int busy;
  public static void Look(){
   if(Interlocked.Exchange(ref busy,1)==1)return;var ui=System.Windows.Threading.Dispatcher.CurrentDispatcher;
   ThreadPool.QueueUserWorkItem(delegate{Thread.Sleep(500);var next=new List<Drive>();foreach(var d in DriveInfo.GetDrives())try{if(d.DriveType==DriveType.Removable&&d.IsReady)next.Add(new Drive{Letter=d.Name.Substring(0,2),Label=d.VolumeLabel});}catch{}Interlocked.Exchange(ref busy,0);ui.BeginInvoke(new Action(()=>Set(next)));});}
  public static void Set(List<Drive> next){
   var old=Now;Now=next;bool first=!known;known=true;if(old.Select(d=>d.Letter).SequenceEqual(next.Select(d=>d.Letter)))return;foreach(var b in bars)if(b.status!=null)b.Place();if(first&&!testing)return;
   var come=next.FirstOrDefault(d=>!old.Any(o=>o.Letter==d.Letter));var gone=old.FirstOrDefault(o=>!next.Any(d=>d.Letter==o.Letter));var at=Here();if(at==null)return;Func<FrameworkElement> face=()=>Symbol("\uE88E",17,opt.Theme==1?"#20263B":"#FFFFFF");
   if(come!=null)at.Say("usb",face(),Name(come),"Нажмите, чтобы открыть",-1,-1,()=>Run("explorer.exe",come.Letter+@"\"));else if(gone!=null)at.Say("usb",face(),Name(gone),leaving1==gone.Letter?"Можно вынимать":"Отключена",-1);if(gone!=null)leaving1=null;}
  public static string Name(Drive d){return (d.Label.Length>0?d.Label:"Флешка")+" ("+d.Letter+")";}
  // The same command as in the menu of Explorer. A drive in use stays, and Windows says why.
  public static void Eject(Drive d){
   leaving1=d.Letter;var t=new Thread(delegate(){try{dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application"));dynamic item=shell.NameSpace(17).ParseName(d.Letter+@"\");item.InvokeVerb("Eject");Thread.Sleep(4000);}catch(Exception ex){Log.Write("drive not ejected: "+ex.GetType().Name);}});t.SetApartmentState(ApartmentState.STA);t.IsBackground=true;t.Start();}
 }
 void UsbMenu(){
  menu=true;popup=new ContextMenu{Resources=MenuLook(),PlacementTarget=this,Placement=System.Windows.Controls.Primitives.PlacementMode.MousePoint};popup.Closed+=delegate{menu=false;Wake();};
  foreach(var x in Usb.Now){var d=x;AddHeading(Usb.Name(d));Add("Открыть",()=>Run("explorer.exe",d.Letter+@"\"),"\uE8DA");Add("Безопасно извлечь",()=>Usb.Eject(d),"\uF847");}popup.IsOpen=true;}

 static void ToggleDesktop(){try{dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application"));shell.ToggleDesktop();}catch(Exception ex){Log.Write("desktop not shown: "+ex.GetType().Name);}}

 // Two soft hops of an icon that asks for attention.
 void Hop(FrameworkElement tile){
  if(!opt.Hop||!Moves||vertical||grab!=null||jumping.Any(j=>j.tile==tile))return;var move=new TranslateTransform();tile.RenderTransform=move;Keep(1100);
  move.BeginAnimation(TranslateTransform.YProperty,new DoubleAnimation(0,(reverse?1:-1)*Math.Min(10,opt.Inset+opt.Zoom+6),TimeSpan.FromMilliseconds(240)){AutoReverse=true,EasingFunction=new QuadraticEase{EasingMode=EasingMode.EaseOut},RepeatBehavior=new RepeatBehavior(2),FillBehavior=FillBehavior.Stop});}

 // Whether the player of Windows belongs to the program of this window.
 static bool Plays(IntPtr h,string name){
  string id=Media.Now.AppId;if(!Media.Now.Visible||String.IsNullOrEmpty(id))return false;if(String.Equals(id,name,StringComparison.OrdinalIgnoreCase)||String.Equals(id,name+".exe",StringComparison.OrdinalIgnoreCase))return true;
  try{IPropertyStore store;var iid=typeof(IPropertyStore).GUID;if(SHGetPropertyStoreForWindow(h,ref iid,out store)==0&&String.Equals(TextOf(store,AppIdKey,5),id,StringComparison.OrdinalIgnoreCase))return true;}catch{}
  return pins.Any(p=>String.Equals(NameFor(p),name,StringComparison.OrdinalIgnoreCase)&&p[1].EndsWith("\\"+id,StringComparison.OrdinalIgnoreCase));}
}

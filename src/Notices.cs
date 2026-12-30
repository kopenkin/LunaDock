using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Collections.Generic;
using System.Collections.Concurrent;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Windows.UI.Notifications;
using Windows.UI.Notifications.Management;
using WinClipboard=Windows.ApplicationModel.DataTransfer.Clipboard;
using ClipItem=Windows.ApplicationModel.DataTransfer.ClipboardHistoryItem;
using ClipStatus=Windows.ApplicationModel.DataTransfer.ClipboardHistoryItemsResultStatus;

// Notifications and the clipboard history that Windows keeps. They are shown, never stored or logged.
partial class Luna{
 static class Notices{
  public sealed class Item{public uint Id;public string AppId,App,Title,Body;public DateTime Time;public BitmapSource Icon;}
  public sealed class Clip{public ClipItem Source;public string Text;public BitmapSource Picture;public DateTime Time;}
  public static volatile List<Item> Now=new List<Item>();public static volatile List<Clip> Clips=new List<Clip>();
  public static volatile bool Allowed=true,ClipsOn=true;public static event Action Changed;
  static readonly BlockingCollection<Action> work=new BlockingCollection<Action>();static readonly Dictionary<string,BitmapSource> icons=new Dictionary<string,BitmapSource>();
  static Dispatcher ui;static UserNotificationListener listener;static Timer counter;static byte[] stamp;static int asked,failures;static DateTime seen;
  static string SeenFile{get{return Paths.Data+"notices-seen";}}
  public static bool Fresh{get{return Now.Any(n=>n.Time>seen);}}
  public static void Start(){
   if(ui!=null)return;ui=Dispatcher.CurrentDispatcher;
   try{seen=File.Exists(SeenFile)?File.GetLastWriteTimeUtc(SeenFile):DateTime.UtcNow;}catch{seen=DateTime.UtcNow;}
   var t=new Thread(delegate(){foreach(var a in work.GetConsumingEnumerable())try{a();failures=0;}catch(Exception ex){if(++failures<=3)Log.Write("notifications: "+ex.GetType().Name+" "+ex.HResult.ToString("X8"));listener=null;}}){IsBackground=true,Name="Luna notifications"};
   t.SetApartmentState(ApartmentState.MTA);t.Start();
   // Windows tells packaged programs only. Its own database counts every change in the first bytes
   // of the index beside it. Reading them once a second is enough, and a slow check covers the rest.
   Stirred();counter=new Timer(delegate{if(opt.Bell&&Stirred())Ask();},null,1000,1000);
   var slow=new DispatcherTimer{Interval=TimeSpan.FromSeconds(20)};slow.Tick+=delegate{if(opt.Bell)Ask();};slow.Start();Ask();
  }
  static bool Stirred(){
   try{
    var now=new byte[48];using(var f=new FileStream(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData)+@"\Microsoft\Windows\Notifications\wpndatabase.db-shm",FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete))if(f.Read(now,0,48)!=48)return false;
    bool changed=stamp!=null&&!now.SequenceEqual(stamp);stamp=now;return changed;
   }catch{return false;}}
  public static void Ask(){if(Interlocked.Exchange(ref asked,1)==0)work.Add(delegate{Thread.Sleep(120);Interlocked.Exchange(ref asked,0);Refresh();});}
  static void Tell(){if(ui!=null)ui.BeginInvoke(new Action(delegate{var c=Changed;if(c!=null)c();}));}
  static void Refresh(){
   if(listener==null){
    var l=UserNotificationListener.Current;var access=l.GetAccessStatus();
    if(access==UserNotificationListenerAccessStatus.Unspecified)access=Media.Wait(l.RequestAccessAsync());
    if(access!=UserNotificationListenerAccessStatus.Allowed){if(Allowed){Allowed=false;Tell();}return;}
    Allowed=true;listener=l;
   }
   var old=Now;var all=Media.Wait(listener.GetNotificationsAsync(NotificationKinds.Toast));
   if(all.Count==old.Count&&all.All(n=>old.Any(o=>o.Id==n.Id)))return;
   var next=new List<Item>();
   foreach(var n in all){
    var have=old.FirstOrDefault(o=>o.Id==n.Id);if(have!=null){next.Add(have);continue;}
    try{
     var words=n.Notification.Visual.GetBinding(KnownNotificationBindings.ToastGeneric).GetTextElements().Select(t=>t.Text??"").Where(t=>t.Trim().Length>0).ToList();if(words.Count==0)continue;
     string id="",name="";BitmapSource icon=null;try{id=n.AppInfo.AppUserModelId??"";name=n.AppInfo.DisplayInfo.DisplayName;icon=IconOf(n,id);}catch{}
     next.Add(new Item{Id=n.Id,AppId=id,App=String.IsNullOrEmpty(name)?"Windows":name,Title=words[0],Body=String.Join("\n",words.Skip(1)),Time=n.CreationTime.UtcDateTime,Icon=icon});
    }catch{}
   }
   Now=next.OrderByDescending(n=>n.Time).ToList();Tell();
  }
  static BitmapSource IconOf(UserNotification n,string id){
   BitmapSource b;if(icons.TryGetValue(id,out b))return b;
   try{b=Media.Picture(n.AppInfo.DisplayInfo.GetLogo(new Windows.Foundation.Size(48,48)));}catch{}icons[id]=b;return b;}
  public static void Seen(){seen=DateTime.UtcNow;try{File.WriteAllText(SeenFile,"");}catch{}Tell();}
  public static void Remove(uint id){Now=Now.Where(n=>n.Id!=id).ToList();Tell();work.Add(delegate{if(listener!=null)listener.RemoveNotification(id);});}
  public static void Clear(){var ids=Now.Select(n=>n.Id).ToList();Now=new List<Item>();Tell();work.Add(delegate{if(listener!=null)foreach(uint id in ids)listener.RemoveNotification(id);});}

  // ---- clipboard history, read only while its panel is open. Windows gives it to single-threaded apartments only.
  static BlockingCollection<Action> clipWork;
  static void ClipDo(Action a){
   if(clipWork==null){
    clipWork=new BlockingCollection<Action>();var t=new Thread(delegate(){foreach(var job in clipWork.GetConsumingEnumerable())try{job();}catch(Exception ex){Log.Write("clipboard: "+ex.GetType().Name+" "+ex.HResult.ToString("X8"));}}){IsBackground=true,Name="Luna clipboard"};
    t.SetApartmentState(ApartmentState.STA);t.Start();}
   clipWork.Add(a);}
  static T ClipWait<T>(Windows.Foundation.IAsyncOperation<T> op){
   for(int i=0;op.Status==Windows.Foundation.AsyncStatus.Started;i++){if(i>400)throw new TimeoutException();System.Windows.Forms.Application.DoEvents();Thread.Sleep(5);}return op.GetResults();}
  public static void AskClips(){ClipDo(delegate{
   ClipsOn=WinClipboard.IsHistoryEnabled();var next=new List<Clip>();
   if(ClipsOn){
    var r=ClipWait(WinClipboard.GetHistoryItemsAsync());if(r.Status!=ClipStatus.Success){ClipsOn=false;Clips=next;Tell();return;}
    foreach(var i in r.Items.Take(25))try{
     var c=new Clip{Source=i,Time=i.Timestamp.UtcDateTime};
     if(i.Content.Contains("Text"))c.Text=ClipWait(i.Content.GetTextAsync());else if(i.Content.Contains("Bitmap"))c.Picture=Media.Picture(ClipWait(i.Content.GetBitmapAsync()));
     if(c.Picture!=null||!String.IsNullOrWhiteSpace(c.Text))next.Add(c);
    }catch{}
   }
   Clips=next;Tell();});}
  public static void Take(Clip c,Action then){ClipDo(delegate{
   var status=WinClipboard.SetHistoryItemAsContent(c.Source);
   if(status==Windows.ApplicationModel.DataTransfer.SetHistoryItemAsContentStatus.Success)ui.BeginInvoke(then);});}
  public static void Forget(Clip c){Clips=Clips.Where(x=>x!=c).ToList();Tell();ClipDo(delegate{WinClipboard.DeleteItemFromHistory(c.Source);});}
#if TEST
  public static void DrainClips(){using(var done=new ManualResetEventSlim()){ClipDo(done.Set);done.Wait(8000);}}
  public static void Drain(){using(var done=new ManualResetEventSlim()){work.Add(done.Set);done.Wait(8000);}}
#endif
 }
}

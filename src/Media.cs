using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Diagnostics;
using System.Collections.Concurrent;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Windows.Media.Control;
using Windows.Storage.Streams;
using AsyncStatus=Windows.Foundation.AsyncStatus;
using PlaybackStatus=Windows.Media.Control.GlobalSystemMediaTransportControlsSessionPlaybackStatus;

// What is playing now, from the same source as the media keys. Titles are shown, never written to the log.
partial class Luna{
 static class Media{
  public sealed class State{
   public bool Active,Playing,CanNext,CanPrevious,CanSeek;public string Title="",Artist="",App="",AppId="";public BitmapSource Art;public System.Windows.Media.Color? Tone;
   public double Length,Position;public long Stamp;public DateTime Since;
   // Programs report the position rarely, so it is continued between the reports.
   public double Second{get{var p=Position+(Playing?(Stopwatch.GetTimestamp()-Stamp)/(double)Stopwatch.Frequency:0);return Length>0?Math.Min(Length,p):p;}}
   public bool Visible{get{return Active&&(Playing||(DateTime.UtcNow-Since).TotalMinutes<5);}}
  }
  public static volatile State Now=new State();
  public static event Action Changed;
  static readonly BlockingCollection<Action> work=new BlockingCollection<Action>();
  static Dispatcher ui;static GlobalSystemMediaTransportControlsSessionManager manager;static GlobalSystemMediaTransportControlsSession session;
  static int asked,failures;static double seekTo;static DateTimeOffset seekAt;static volatile bool newSession=true,newTitle=true,watchTime;
#if TEST
  public static string Only;
#endif
  public static void Start(){
   if(ui!=null)return;ui=Dispatcher.CurrentDispatcher;
   var t=new Thread(Loop){IsBackground=true,Name="Luna media"};t.SetApartmentState(ApartmentState.MTA);t.Start();Ask();
  }
  static void Loop(){
   foreach(var job in work.GetConsumingEnumerable())try{job();failures=0;}
    catch(Exception ex){if(++failures<=3)Log.Write("media: "+ex.GetType().Name+" "+ex.HResult.ToString("X8"));newSession=true;Publish(new State());}
  }
  static void Ask(){if(Interlocked.Exchange(ref asked,1)==0)work.Add(Refresh);}
  public static T Wait<T>(Windows.Foundation.IAsyncOperation<T> op){
   for(int i=0;op.Status==AsyncStatus.Started;i++){if(i>400)throw new TimeoutException();Thread.Sleep(i<20?2:10);}
   return op.GetResults();}

  static void SessionChanged(GlobalSystemMediaTransportControlsSessionManager s,CurrentSessionChangedEventArgs e){newSession=true;Ask();}
  static void SessionsChanged(GlobalSystemMediaTransportControlsSessionManager s,SessionsChangedEventArgs e){newSession=true;Ask();}
  static void TitleChanged(GlobalSystemMediaTransportControlsSession s,MediaPropertiesChangedEventArgs e){newTitle=true;Ask();}
  static void PlaybackChanged(GlobalSystemMediaTransportControlsSession s,PlaybackInfoChangedEventArgs e){Ask();}
  static void TimeChanged(GlobalSystemMediaTransportControlsSession s,TimelinePropertiesChangedEventArgs e){if(watchTime)Ask();}
  static void Detach(){
   var s=session;session=null;if(s==null)return;
   try{s.MediaPropertiesChanged-=TitleChanged;s.PlaybackInfoChanged-=PlaybackChanged;s.TimelinePropertiesChanged-=TimeChanged;}catch{}}
  static GlobalSystemMediaTransportControlsSession Pick(){
#if TEST
   if(Only!=null)return manager.GetSessions().FirstOrDefault(s=>s.SourceAppUserModelId==Only);
#endif
   return manager.GetCurrentSession();
  }
  static void Refresh(){
   Interlocked.Exchange(ref asked,0);
   if(manager==null){manager=Wait(GlobalSystemMediaTransportControlsSessionManager.RequestAsync());manager.CurrentSessionChanged+=SessionChanged;manager.SessionsChanged+=SessionsChanged;}
   if(newSession){
    newSession=false;seekAt=default(DateTimeOffset);Detach();session=Pick();newTitle=true;
    if(session!=null){session.MediaPropertiesChanged+=TitleChanged;session.PlaybackInfoChanged+=PlaybackChanged;session.TimelinePropertiesChanged+=TimeChanged;}
   }
   if(session==null){if(Now.Active)Publish(new State());return;}
   var old=Now;var next=new State{Title=old.Title,Artist=old.Artist,App=old.App,AppId=old.AppId,Art=old.Art,Tone=old.Tone};
   if(newTitle){
    newTitle=false;var p=Wait(session.TryGetMediaPropertiesAsync());
    bool same=p.Title==old.Title&&p.Artist==old.Artist;next.Title=p.Title??"";next.Artist=p.Artist??"";
    var art=Picture(p.Thumbnail);next.Art=art??(same?old.Art:null);next.Tone=ToneOf(next.Art);next.AppId=session.SourceAppUserModelId??"";next.App=AppName(next.AppId);
   }
   var info=session.GetPlaybackInfo();var time=session.GetTimelineProperties();
   next.Playing=info.PlaybackStatus==PlaybackStatus.Playing;
   next.Active=next.Title.Length>0&&(next.Playing||info.PlaybackStatus==PlaybackStatus.Paused);
   next.CanNext=info.Controls.IsNextEnabled;next.CanPrevious=info.Controls.IsPreviousEnabled;next.CanSeek=info.Controls.IsPlaybackPositionEnabled;
   next.Length=(time.EndTime-time.StartTime).TotalSeconds;next.Stamp=Stopwatch.GetTimestamp();
   double late=next.Playing&&time.LastUpdatedTime.Year>2000?(DateTimeOffset.Now-time.LastUpdatedTime).TotalSeconds:0;
   next.Position=Math.Max(0,(time.Position-time.StartTime).TotalSeconds+Math.Max(0,late));
   // Some programs report a new position seconds after the jump. Until then the chosen place counts.
   if(time.LastUpdatedTime<seekAt&&(DateTimeOffset.Now-seekAt).TotalSeconds<10)next.Position=seekTo+(next.Playing?(DateTimeOffset.Now-seekAt).TotalSeconds:0);
   next.Since=next.Playing||old.Playing||!old.Active?DateTime.UtcNow:old.Since;
   Publish(next);
  }
  static void Publish(State s){Now=s;ui.BeginInvoke(DispatcherPriority.Normal,new Action(delegate{var c=Changed;if(c!=null)c();}));}
  public static BitmapSource Picture(IRandomAccessStreamReference source){
   if(source==null)return null;
   try{
    using(var stream=Wait(source.OpenReadAsync()))using(var reader=new DataReader(stream.GetInputStreamAt(0))){
     uint size=(uint)Math.Min(stream.Size,16u*1024*1024);if(size==0)return null;
     var load=reader.LoadAsync(size);for(int i=0;load.Status==AsyncStatus.Started&&i<400;i++)Thread.Sleep(5);
     var bytes=new byte[load.GetResults()];reader.ReadBytes(bytes);
     var image=new BitmapImage();image.BeginInit();image.CacheOption=BitmapCacheOption.OnLoad;image.DecodePixelWidth=220;image.StreamSource=new MemoryStream(bytes);image.EndInit();image.Freeze();return image;
    }
   }catch{return null;}
  }
  static string AppName(string id){
   try{return ShellName(@"shell:AppsFolder\"+id)??Path.GetFileNameWithoutExtension(id);}catch{return "";}}
  public static void Follow(bool time){watchTime=time;if(time)Ask();}
  static void Do(Action<GlobalSystemMediaTransportControlsSession> a){work.Add(delegate{if(session!=null)a(session);});}
  public static void Toggle(){Do(s=>Wait(s.TryTogglePlayPauseAsync()));}
  public static void Next(){Do(s=>Wait(s.TrySkipNextAsync()));}
  public static void Previous(){Do(s=>Wait(s.TrySkipPreviousAsync()));}
  public static void Seek(double second){Do(s=>{

   if(!Wait(s.TryChangePlaybackPositionAsync((long)(second*10000000))))return;
   seekTo=second;seekAt=DateTimeOffset.Now;Ask();});}
#if TEST
  public static void Drain(){using(var done=new ManualResetEventSlim()){work.Add(done.Set);done.Wait(8000);}}
#endif
 }
}

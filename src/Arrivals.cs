using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using System.Runtime.InteropServices;

// Says when a download is complete. Browsers write into a file with an ending of its own and give it
// the real name at the end: that moment is the news. Nothing is opened or read, only the name is seen.
partial class Luna{
 [DllImport("shell32.dll")]static extern int SHGetKnownFolderPath(ref Guid id,uint flags,IntPtr token,out IntPtr path);
 static string KnownFolder(string id){
  var g=new Guid(id);IntPtr p=IntPtr.Zero;try{return SHGetKnownFolderPath(ref g,0,IntPtr.Zero,out p)==0?Marshal.PtrToStringUni(p):null;}finally{Marshal.FreeCoTaskMem(p);}}
 static class Arrivals{
#if TEST
  public static string Home;
#endif
  static string Folder{get{
#if TEST
   if(Home!=null)return Home;
#endif
   return KnownFolder("374DE290-123F-4565-9164-39C4925E467B");}}
  static FileSystemWatcher watch;static Dispatcher ui;static DispatcherTimer settle;static readonly List<string> fresh=new List<string>();
  public static event Action<List<string>> Came;
  static bool Half(string name){return new[]{".crdownload",".part",".partial",".opdownload",".download"}.Contains(Path.GetExtension(name).ToLowerInvariant());}
  // A program is never started by a click on the news: its folder is shown instead.
  public static bool Risky(string file){return Directory.Exists(file)||new[]{".exe",".msi",".msix",".appx",".msixbundle",".appinstaller",".bat",".cmd",".com",".scr",".ps1",".vbs",".vbe",".js",".jse",".wsf",".hta",".reg",".lnk",".url",".jar",".cpl",".msc",".pif",".iso",".img",".vhd",".vhdx"}.Contains(Path.GetExtension(file).ToLowerInvariant());}
  public static void Start(){
   if(watch!=null)return;ui=Dispatcher.CurrentDispatcher;string f=Folder;if(String.IsNullOrEmpty(f)||!Directory.Exists(f))return;
   if(settle==null){settle=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(600)};settle.Tick+=delegate{
    settle.Stop();var l=fresh.Where(File.Exists).Distinct(StringComparer.OrdinalIgnoreCase).ToList();fresh.Clear();var c=Came;if(l.Count>0&&c!=null)c(l);};}
   try{watch=new FileSystemWatcher(f){NotifyFilter=NotifyFilters.FileName,InternalBufferSize=32768};watch.Renamed+=(o,e)=>{
     if(e.OldName==null||!Half(e.OldName)||Half(e.Name)||Path.GetExtension(e.Name).Equals(".tmp",StringComparison.OrdinalIgnoreCase))return;string file=e.FullPath;
     // Several files that end together are one piece of news.
     ui.BeginInvoke(new Action(delegate{fresh.Add(file);settle.Stop();settle.Start();}));};
    watch.EnableRaisingEvents=true;
   }catch(Exception ex){Log.Write("downloads are not followed: "+ex.GetType().Name);watch=null;}}
  public static void Stop(){if(watch!=null){watch.Dispose();watch=null;}}
 }
 static void FollowArrivals(){if(opt.Arrivals)Arrivals.Start();else Arrivals.Stop();}
 static void OpenArrived(List<string> files){
  string f=files[0];if(!File.Exists(f))return;
  if(files.Count==1&&!Arrivals.Risky(f))Run(f);else Run("explorer.exe","/select,\""+f+"\"");}
 static void TellArrived(List<string> files){
  if(!opt.Arrivals)return;string f=files[0],name=Path.GetFileName(f);
  // The picture is made aside, the capsule follows it.
  var t=new Thread(delegate(){BitmapSource b=null;try{b=Apps.Thumb(f,96);}catch{}
   Application.Current.Dispatcher.BeginInvoke(new Action(delegate{
    var at=Here();if(at==null)return;FrameworkElement face;
    if(b==null)face=Symbol("\uE896",17,opt.Theme==1?"#20263B":"#FFFFFF");else{var i=new Image{Source=b,Width=30,Height=30,Stretch=Stretch.Uniform};RenderOptions.SetBitmapScalingMode(i,BitmapScalingMode.HighQuality);face=i;}
    at.Say("arrived",face,files.Count==1?"Файл скачан":"Скачано файлов: "+files.Count,files.Count==1?name:name+" и другие",-1,-1,()=>OpenArrived(files),files);}));
   Dispatcher.CurrentDispatcher.InvokeShutdown();}){IsBackground=true,Name="Luna arrivals"};
  t.SetApartmentState(ApartmentState.STA);t.Start();}
}

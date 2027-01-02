using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using System.Runtime.InteropServices;

// Recycle Bin at the end of the dock, and the system menu of the Start button.
partial class Luna{
 [StructLayout(LayoutKind.Sequential)]struct BinInfo{public int size;public long bytes,items;}
 [DllImport("shell32.dll",CharSet=CharSet.Unicode)]static extern int SHQueryRecycleBin(string root,ref BinInfo info);
 [DllImport("shell32.dll",CharSet=CharSet.Unicode)]static extern int SHEmptyRecycleBin(IntPtr owner,string root,uint flags);
 [DllImport("user32.dll")]static extern bool LockWorkStation();
 static string[] BinTile={"Корзина","shell:RecycleBinFolder","","-bin"};static bool binFull,binInTests;static readonly List<FileSystemWatcher> binWatch=new List<FileSystemWatcher>();static int binAsked;
 static bool IsBin(string[] p){return p[3]=="-bin";}
 static void WatchBin(){
  var ui=Dispatcher.CurrentDispatcher;
  Action check=delegate{if(Interlocked.Exchange(ref binAsked,1)==1)return;ThreadPool.QueueUserWorkItem(delegate{
   Thread.Sleep(400);Interlocked.Exchange(ref binAsked,0);var i=new BinInfo{size=Marshal.SizeOf(typeof(BinInfo))};if(SHQueryRecycleBin(null,ref i)!=0)return;bool full=i.items>0;
   ui.BeginInvoke(new Action(delegate{if(full==binFull)return;binFull=full;
    // A new array makes every dock draw the new picture.
    BinTile=(string[])BinTile.Clone();if(!bars.Any(b=>b.Busy))foreach(var b in bars)b.SetItems(AllItems());else dirty=true;}));});};
  try{
   string sid=System.Security.Principal.WindowsIdentity.GetCurrent().User.Value;
   foreach(var d in DriveInfo.GetDrives().Where(d=>d.DriveType==DriveType.Fixed&&d.IsReady)){
    string home=d.Name+@"$Recycle.Bin\"+sid;if(!Directory.Exists(home))continue;
    try{var w=new FileSystemWatcher(home){NotifyFilter=NotifyFilters.FileName|NotifyFilters.DirectoryName};w.Created+=delegate{check();};w.Deleted+=delegate{check();};w.EnableRaisingEvents=true;binWatch.Add(w);}catch{}
   }
  }catch{}
  check();
 }
 static void DrawBin(Canvas art){
  bool light=opt.Theme==1&&opt.Tiles!=2;var ink=light?Fade("#4D5A78","#2B3550"):Fade("#FFFFFF","#C9D3EA");
  if(binFull)At(art,Shape("M34,33 L41,17 L53,24 L62,15 L69,33 Z",light?Fade("#7FB6FF","#4A8DEB"):Fade("#BFE0FF","#7DB8FF")),0,0);
  At(art,Shape("M22,31 H78 Q81,31 81,34 V36 Q81,39 78,39 H22 Q19,39 19,36 V34 Q19,31 22,31 Z",ink),0,0);
  At(art,Shape("F0 M25,43 H75 L71,79 Q70,85 64,85 H36 Q30,85 29,79 Z M39,51 L41,77 H45 L43,51 Z M57,51 L55,77 H59 L61,51 Z",ink),0,0);
 }
 // To the bin, never past it: Windows warns by itself about files that do not fit.
 static void ToBin(string[] files,Action done=null){
  var ui=Dispatcher.CurrentDispatcher;
  var t=new Thread(delegate(){var op=new FileOperation{what=3,from=String.Join("\0",files)+"\0\0",flags=0x4040};int r=SHFileOperation(ref op);if(r!=0&&!op.aborted)Log.Write("bin: code "+r);if(done!=null)ui.BeginInvoke(done);});t.SetApartmentState(ApartmentState.STA);t.Start();}
 void BinMenu(){
  AddHeading(binFull?"Корзина":"Корзина пуста");Add("Открыть",()=>Launch(BinTile),"\uE8A7");
  // Windows asks before it deletes.
  if(binFull)Add("Очистить корзину…",()=>{var t=new Thread(delegate(){SHEmptyRecycleBin(IntPtr.Zero,null,0);});t.SetApartmentState(ApartmentState.STA);t.Start();},"\uE74D");
  Add("Убрать корзину из дока",()=>{opt.Bin=false;Keep();Refresh();if(studio!=null)studio.Rebuild();},"\uE77A");popup.Items.Add(new Separator());
 }
 static void Run(string file,string arguments=""){
  try{System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(file,arguments){UseShellExecute=true});}catch(System.ComponentModel.Win32Exception ex){if(ex.NativeErrorCode!=1223)MessageBox.Show(ex.Message,"Luna Dock");}}
 // The first click asks, the second one acts.
 void AddCareful(string title,Action a,string glyph){
  var item=new MenuItem{Header=title,InputGestureText=glyph,StaysOpenOnClick=true};
  item.Click+=delegate{if((string)item.Header==title){item.Header=title+"? Нажмите ещё раз";return;}popup.IsOpen=false;a();};popup.Items.Add(item);}
 void SystemMenu(){
  AddHeading("Windows");Add("Все окна",()=>AllWindows(false),"\uE7C4");
  Add("Диспетчер задач",()=>Run("taskmgr.exe"),"\uE9D9");Add("Параметры",()=>Run("ms-settings:"),"\uE713");Add("Проводник",()=>Run("explorer.exe"),"\uEC50");Add("Терминал",()=>{try{System.Diagnostics.Process.Start("wt.exe");}catch{Run("powershell.exe");}},"\uE756");
  Add("Установленные приложения",()=>Run("ms-settings:appsfeatures"),"\uE71D");Add("Диспетчер устройств",()=>Run("devmgmt.msc"),"\uE772");Add("Управление дисками",()=>Run("diskmgmt.msc"),"\uEDA2");popup.Items.Add(new Separator());
  Add("Заблокировать",()=>LockWorkStation(),"\uE72E");Add("Спящий режим",()=>System.Windows.Forms.Application.SetSuspendState(System.Windows.Forms.PowerState.Suspend,false,false),"\uE708");
  AddCareful("Перезагрузить",()=>Run("shutdown.exe","/r /t 0"),"\uE777");AddCareful("Завершить работу",()=>Run("shutdown.exe","/s /t 0"),"\uE7E8");popup.Items.Add(new Separator());
 }
 static bool CanElevate(string[] p){
  if(p[1].EndsWith(@"\explorer.exe",StringComparison.OrdinalIgnoreCase))return false;
  if(p[1].EndsWith(".exe",StringComparison.OrdinalIgnoreCase))return true;if(!p[1].EndsWith(".lnk",StringComparison.OrdinalIgnoreCase))return false;
  try{int n;string exe;Resolve(p[1],out n,out exe);return exe.EndsWith(".exe",StringComparison.OrdinalIgnoreCase);}catch{return false;}}
}

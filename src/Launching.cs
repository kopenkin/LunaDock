using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Runtime.InteropServices;

// The icon jumps until the first window appears. Files dropped on an icon open in that program.
partial class Luna{
 sealed class Jumping{public FrameworkElement tile;public TranslateTransform move;public string name;public HashSet<IntPtr> known;public bool upright;}
 static readonly List<Jumping> jumping=new List<Jumping>();
 void Bounce(string[] p,string[] host=null){
  int k=items.FindIndex(i=>i==(host??p)||IsGroup(i)&&Inside(i).Contains(p));
  if(!opt.Bounce||k<0||!SystemParameters.ClientAreaAnimation)return;
  string name=IsFolder(p)||IsBin(p)?"-explorer":NameFor(p);var tile=buttons[k];Land(tile);
  var move=new TranslateTransform();tile.RenderTransform=move;var j=new Jumping{tile=tile,move=move,name=name,known=new HashSet<IntPtr>(tracked),upright=!vertical};jumping.Add(j);
  double height=(reverse?1:-1)*Math.Min(12,opt.Inset+opt.Zoom+8);
  var a=new DoubleAnimation(0,height,TimeSpan.FromMilliseconds(Math.Max(120,300/Math.Min(Pace,1.8)))){AutoReverse=true,EasingFunction=new QuadraticEase{EasingMode=EasingMode.EaseOut},RepeatBehavior=new RepeatBehavior(TimeSpan.FromSeconds(6)),FillBehavior=FillBehavior.Stop};
  a.Completed+=delegate{jumping.Remove(j);};Keep(6000);
  move.BeginAnimation(vertical?TranslateTransform.XProperty:TranslateTransform.YProperty,a);
 }
 static void Land(FrameworkElement tile){foreach(var j in jumping.Where(x=>x.tile==tile).ToList())Land(j);}
 static void Land(Jumping j){
  jumping.Remove(j);var property=j.upright?TranslateTransform.YProperty:TranslateTransform.XProperty;
  double now=(double)j.move.GetValue(property);j.move.BeginAnimation(property,new DoubleAnimation(now,0,Time(140)){FillBehavior=FillBehavior.Stop});}
 static void LandOpened(){
  foreach(var j in jumping.ToList()){List<IntPtr> l;if(windows.TryGetValue(j.name,out l)&&l.Any(h=>!j.known.Contains(h)))Land(j);}}

 [ComImport,Guid("45BA127D-10A8-46EA-8AB7-56EA9078943C")]class ActivationClass{}
 [ComImport,Guid("2E941141-7F97-4756-BA1D-9DECDE894A3D"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface IActivation{
  [PreserveSig]int ActivateApplication([MarshalAs(UnmanagedType.LPWStr)]string id,[MarshalAs(UnmanagedType.LPWStr)]string arguments,int options,out uint pid);
  [PreserveSig]int ActivateForFile([MarshalAs(UnmanagedType.LPWStr)]string id,[MarshalAs(UnmanagedType.IUnknown)]object items,[MarshalAs(UnmanagedType.LPWStr)]string verb,out uint pid);
 }
 [DllImport("shell32.dll")]static extern int SHCreateShellItemArrayFromShellItem(IShellItem item,ref Guid iid,[MarshalAs(UnmanagedType.IUnknown)]out object array);
 [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]struct FileOperation{public IntPtr hwnd;public uint what;public string from,to;public ushort flags;[MarshalAs(UnmanagedType.Bool)]public bool aborted;public IntPtr names;public string title;}
 [DllImport("shell32.dll",CharSet=CharSet.Unicode)]static extern int SHFileOperation(ref FileOperation op);

 static bool CanPin(string f){return Directory.Exists(f)||new[]{".lnk",".exe",".url"}.Contains(Path.GetExtension(f).ToLowerInvariant());}
 // Programs and shortcuts are pinned to the dock as before. Everything else is meant for the icon under it.
 static bool Accepts(string[] p,string[] files){
  if(files==null||files.Length==0||p==StartTile||IsGroup(p)||IsApps(p)||IsGap(p))return false;if(IsShelf(p))return !Shelf.Leaving;
  return IsBin(p)||Directory.Exists(p[1])||!files.All(CanPin)&&!p[1].EndsWith(@"\explorer.exe",StringComparison.OrdinalIgnoreCase);}
 void BindDrop(FrameworkElement tile,string[] item){
  tile.AllowDrop=true;
  DragEventHandler over=(o,e)=>{
   var files=e.Data.GetDataPresent(DataFormats.FileDrop)?(string[])e.Data.GetData(DataFormats.FileDrop):null;
   if(!Accepts(item,files))return;e.Effects=DragDropEffects.Copy;e.Handled=true;
   if(tile.Opacity==1)tile.Opacity=.72;};
  tile.DragEnter+=over;tile.DragOver+=over;tile.DragLeave+=delegate{tile.Opacity=1;};
  tile.Drop+=(o,e)=>{
   tile.Opacity=1;var files=e.Data.GetDataPresent(DataFormats.FileDrop)?(string[])e.Data.GetData(DataFormats.FileDrop):null;
   if(!Accepts(item,files))return;e.Handled=true;e.Effects=DragDropEffects.Copy&e.AllowedEffects;Dispatcher.BeginInvoke(new Action(delegate{OpenFiles(item,files);}));};
 }
 void OpenFiles(string[] p,string[] files){
  try{
   if(IsShelf(p)){Shelf.Add(files);return;}if(IsBin(p)){ToBin(files);return;}
   if(Directory.Exists(p[1])){CopyTo(files,p[1]);return;}
   Expect(p,screen);Bounce(p);
   if(p[1].StartsWith(@"shell:AppsFolder\",StringComparison.OrdinalIgnoreCase)){
    var activation=(IActivation)new ActivationClass();
    foreach(string f in files){
     var iid=typeof(IShellItem).GUID;IShellItem item;object array;uint pid;var arrayId=new Guid("B63EA76D-1F85-456F-A19C-48159EFA858B");
     int hr=SHCreateItemFromParsingName(f,IntPtr.Zero,ref iid,out item);
     if(hr==0)hr=SHCreateShellItemArrayFromShellItem(item,ref arrayId,out array);else array=null;
     if(hr==0)hr=activation.ActivateForFile(p[1].Substring(17),array,"open",out pid);
     if(hr!=0){Land(buttons[Math.Max(0,items.IndexOf(p))]);MessageBox.Show(p[0]+" не умеет открывать такие файлы.","Luna Dock");return;}
    }
    return;
   }
   Execute(p[1],Path.GetDirectoryName(files[0]),screen,String.Join(" ",files.Select(f=>"\""+f+"\"")));
  }catch(Exception ex){MessageBox.Show(ex.Message,"Luna Dock");}
 }
 // The ordinary Windows copy: with progress, questions about duplicates and undo. Originals stay in place.
 static void CopyTo(string[] files,string folder){
  var t=new Thread(delegate(){
   var op=new FileOperation{what=2,from=String.Join("\0",files)+"\0\0",to=folder+"\0\0",flags=0x40};
   int result=SHFileOperation(ref op);if(result!=0&&!op.aborted)Log.Write("copy ended with code "+result);});
  t.SetApartmentState(ApartmentState.STA);t.Start();}
}

using System;
using System.Collections.Generic;
using System.Linq;
using System.Diagnostics;
using System.Windows;
using System.Windows.Media;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Threading;
using System.Runtime.InteropServices;
using System.Text;
partial class Luna{
 [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern int GetWindowText(IntPtr h,StringBuilder s,int n);
 [DllImport("user32.dll",EntryPoint="GetWindowLongW")]static extern int GetLong(IntPtr h,int idx);
 [DllImport("user32.dll")]static extern IntPtr GetWindow(IntPtr h,uint what);
 [DllImport("user32.dll")]static extern bool IsWindow(IntPtr h);
 [DllImport("dwmapi.dll")]static extern int DwmGetWindowAttribute(IntPtr hwnd,int attr,out int val,int cb);
 [DllImport("dwmapi.dll")]static extern int DwmRegisterThumbnail(IntPtr dest,IntPtr src,out IntPtr thumb);
 [DllImport("dwmapi.dll")]static extern int DwmUnregisterThumbnail(IntPtr thumb);
 [DllImport("dwmapi.dll")]static extern int DwmQueryThumbnailSourceSize(IntPtr thumb,out SizeI size);
 [DllImport("dwmapi.dll")]static extern int DwmUpdateThumbnailProperties(IntPtr thumb,ref Props p);
 struct SizeI{public int w,h;}
 [StructLayout(LayoutKind.Sequential)]struct Props{public int flags;public RectI dest,src;public byte opacity;public int visible,client;}
 static Dictionary<string,List<IntPtr>> windows=new Dictionary<string,List<IntPtr>>(StringComparer.OrdinalIgnoreCase);
 static Dictionary<string,string[]> extras=new Dictionary<string,string[]>(StringComparer.OrdinalIgnoreCase);
 static string NameFor(string[] pin){return pin[3]=="-"&&pin[1].EndsWith(@"\explorer.exe",StringComparison.OrdinalIgnoreCase)?"-explorer":pin[3];}
 static string Caption(IntPtr h){var sb=new StringBuilder(300);GetWindowText(h,sb,sb.Capacity);return sb.ToString();}
 static bool Ordinary(IntPtr h){
 int style=GetLong(h,-20);return (style&0x40000)!=0||(style&0x8000080)==0&&GetWindow(h,4)==IntPtr.Zero;}
 static void Track(IntPtr h,string name,string image,string cls,uint pid){
 if(cls=="Progman"||cls=="WorkerW"){order.Add(IntPtr.Zero);return;}
 if(pid==own||name=="ShellExperienceHost"||name=="StartMenuExperienceHost"||name=="SearchHost"||name=="TextInputHost"||name=="LockApp")return;
 int cloaked;if(!Ordinary(h))return;
 if(DwmGetWindowAttribute(h,14,out cloaked,4)==0&&cloaked!=0)return;
 if(Caption(h).Length==0)return;
 tracked.Add(h);order.Add(h);
 if(name.Equals("explorer",StringComparison.OrdinalIgnoreCase)){if(cls!="CabinetWClass"&&cls!="ExploreWClass")return;name="-explorer";}
 if(opt.GenieEffect)Remember(h);
 if(!windows.ContainsKey(name))windows[name]=new List<IntPtr>();
 windows[name].Add(h);if(!running.ContainsKey(name))running[name]=h;
 if(!opt.Live||extras.ContainsKey(name)||Pinned(name))return;
 string path="",label=name;
 try{path=image;var desc=FileVersionInfo.GetVersionInfo(path).FileDescription;if(!String.IsNullOrWhiteSpace(desc))label=desc;}catch{}
 if(name=="-explorer"){path=Environment.GetFolderPath(Environment.SpecialFolder.Windows)+@"\explorer.exe";label="Проводник";}
 extras[name]=Recents.Of(name)??new[]{label,path,path,name};
 }
 static readonly string[] StartTile={"Пуск","","","-start"};
 static int PinOffset {get{return opt.StartPanel?1:0;}}
 static List<string[]> AllItems(){
 var list=new List<string[]>(pins);if(opt.StartPanel)list.Insert(0,StartTile);
 if(opt.Live&&!testing)list.AddRange(extras.Values.Where(x=>running.ContainsKey(x[3])&&!Pinned(x[3])).OrderBy(x=>x[0]));
 if(opt.Live)list.AddRange(Recents.Closed());
 if(Shelf.Shown)list.Add(ShelfTile);if(opt.Bin&&(!testing||binInTests))list.Add(BinTile);
 return list;}
 Point origin;string[] grab,hover;bool dragging;
 DispatcherTimer hoverTimer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(430)};
 Peek peek;
 static void FocusTask(IntPtr h,bool toggle){
 if(!IsWindow(h))return;
 if(toggle&&!IsIconic(h)){ShowWindowAsync(h,6);return;}
 if(IsIconic(h))ShowWindowAsync(h,9);
 SetForegroundWindow(h);
 }
 void SelectTask(string[] p,FrameworkElement tile){
 if(IsGap(p))return;if(p==StartTile){Combo(0x11,0x1B);return;}if(IsShelf(p)&&Shelf.Now.Count==0)return;if(IsGroup(p)||IsApps(p)||IsShelf(p)){OpenFolder(p,tile);return;}if(IsBin(p)){Launch(p);return;}IntPtr h;
 if(running.TryGetValue(NameFor(p),out h)&&IsWindow(h)){
 var foreground=GetForegroundWindow();List<IntPtr> group;
 if(windows.TryGetValue(NameFor(p),out group)){
 // The window that asks for attention comes first.
 var calling=group.FirstOrDefault(attention.Contains);
 if(calling!=IntPtr.Zero)h=calling;else if(group.Contains(foreground)){
 // The window that was used longest ago comes next, so every click shows another one.
 if(opt.ClickNext&&group.Count>1){AnimateTask(group.Last(),tile,false);return;}
 h=foreground;}}
 AnimateTask(h,tile,h==foreground);return;}
 if(pins.Contains(p)||Recents.Has(p)||Profile.Groups.Values.Any(g=>g.Contains(p)))Launch(p);
 }
 void ClosePeek(){
 hoverTimer.Stop();if(peek!=null){var old=peek;peek=null;old.Leave();}
 }
 void Bind(FrameworkElement tile,string[] item){
 BindDrop(tile,item);tile.MouseWheel+=(o,e)=>{e.Handled=true;TileWheel(item,tile,e.Delta>0?1:-1);};
 tile.MouseEnter+=delegate{
 if(grab!=null||menu||folder!=null||!opt.Previews)return;
 hover=item;string name=NameFor(item);
 // From one open program to the next the thumbnails follow almost at once.
 if(windows.ContainsKey(name)){tile.ToolTip=null;hoverTimer.Stop();if(peek!=null&&peek.AppName==name)return;hoverTimer.Interval=TimeSpan.FromMilliseconds(peek!=null?90:430);hoverTimer.Start();}
 else{ClosePeek();if(opt.Tips&&!IsGap(item))tile.ToolTip=item[0];}};
 tile.MouseLeave+=delegate{if(hover==item){hover=null;hoverTimer.Stop();}};
 tile.MouseLeftButtonDown+=(o,e)=>{
 ClosePeek();Land(tile);grab=item;origin=e.GetPosition(this);tile.CaptureMouse();e.Handled=true;};
 tile.MouseMove+=(o,e)=>{
 if(grab==item&&IsShelf(item)&&e.LeftButton==MouseButtonState.Pressed&&(e.GetPosition(this)-origin).Length>=6){tile.ReleaseMouseCapture();Carry(Shelf.Now.ToList());return;}
 if(grab!=item||!pins.Contains(item)||e.LeftButton!=MouseButtonState.Pressed)return;
 var d=e.GetPosition(this)-origin;
 if(d.Length<5&&!dragging)return;
 dragging=true;Panel.SetZIndex(tile,3);tile.Opacity=.86;tile.RenderTransform=new TranslateTransform(d.X,d.Y);Pull(item,d);};
 tile.MouseLeftButtonUp+=(o,e)=>{
 if(grab!=item)return;
 bool moved=dragging;int here=items.IndexOf(item),to=moved&&here>=0?Along(here):here;bool into=moved&&here>=0&&OverFolder(here,to);
 tile.ReleaseMouseCapture();if(!moved){if(item!=StartTile||tile.IsMouseOver)SelectTask(item,tile);return;}
 int from=pins.IndexOf(item);to-=PinOffset;
 // The middle of a folder takes the icon in, its edges only move it.
 if(into&&from>=0){Lift(buttons[to+PinOffset],1,200,true);IntoGroup(item,pins[to]);return;}
 if(from>=0&&to!=from){pins.RemoveAt(from);pins.Insert(to,item);Save();}};
 tile.LostMouseCapture+=delegate{if(grab==item){Release(item,tile);grab=null;dragging=false;Wake();}};
 tile.MouseRightButtonUp+=(o,e)=>{ClosePeek();e.Handled=true;CloseFolder();Menu(item);};
 }
 void HoverTick(){
 hoverTimer.Stop();
 int at=hover==null?-1:items.IndexOf(hover);
 if(at<0||grab!=null||!IsVisible||!buttons[at].IsMouseOver)return;
 List<IntPtr> list;if(!windows.TryGetValue(NameFor(hover),out list)||list.Count==0)return;
 ClosePeek();peek=new Peek(this,buttons[at],NameFor(hover),list);
 peek.Show();peek.DrawThumbs();peek.Appear();
 }
}

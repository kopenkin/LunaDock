using System;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Runtime.InteropServices;

// Shows the new keyboard language for a moment beside the text cursor.
partial class Luna{
 [StructLayout(LayoutKind.Sequential)]struct ThreadInfo{public int size,flags;public IntPtr active,focus,capture,menuOwner,moveSize,caret;public RectI place;}
 [StructLayout(LayoutKind.Sequential)]struct PointI{public int x,y;}
 [DllImport("user32.dll")]static extern bool GetGUIThreadInfo(uint thread,ref ThreadInfo info);
 [DllImport("user32.dll")]static extern bool ClientToScreen(IntPtr h,ref PointI p);
 [DllImport("user32.dll")]static extern int GetKeyboardLayoutList(int n,[Out]IntPtr[] list);
 static IntPtr[] Layouts(){int n=GetKeyboardLayoutList(0,null);var l=new IntPtr[n];GetKeyboardLayoutList(n,l);return l;}
 static IntPtr LayoutOf(IntPtr h){uint pid;return GetKeyboardLayout(GetWindowThreadProcessId(h,out pid));}
 static IntPtr After(IntPtr now,IntPtr[] all){return all.Length==0?now:all[(Array.IndexOf(all,now)+1)%all.Length];}
 // The dock never takes the focus, so the language changes in the window where the user is typing.
 static void NextLanguage(){var h=GetForegroundWindow();SetLanguage(h,After(LayoutOf(h),Layouts()),true);}
 static void SetLanguage(IntPtr h,IntPtr layout,bool next){
  uint pid,thread=GetWindowThreadProcessId(h,out pid);var info=new ThreadInfo{size=Marshal.SizeOf(typeof(ThreadInfo))};
  PostMessage(GetGUIThreadInfo(thread,ref info)&&info.focus!=IntPtr.Zero?info.focus:h,0x50,IntPtr.Zero,layout);
  var t=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromMilliseconds(160)};
  t.Tick+=delegate{t.Stop();
   // Some programs do not listen to the request. Windows' own shortcut works for them.
   if(next&&!testing&&GetForegroundWindow()==h&&LayoutOf(h)!=layout)Combo(0x5B,0x20);WatchLanguage();foreach(var b in bars)if(b.status!=null)b.status.Tick();};t.Start();}
 static string LanguageName(IntPtr layout){try{var c=CultureInfo.GetCultureInfo((int)(layout.ToInt64()&65535));return c.TextInfo.ToTitleCase(c.Parent.NativeName);}catch{return "Раскладка";}}
 void LanguageMenu(){
  menu=true;popup=new ContextMenu{Resources=MenuLook(),PlacementTarget=this,Placement=System.Windows.Controls.Primitives.PlacementMode.MousePoint};popup.Closed+=delegate{menu=false;Wake();};
  var h=GetForegroundWindow();var now=LayoutOf(h);foreach(var x in Layouts()){var l=x;Add(LanguageName(l),()=>SetLanguage(h,l,false),l==now?"\uE73E":"");}
  popup.Items.Add(new Separator());Add("Параметры клавиатуры…",()=>Run("ms-settings:typing"),"\uE765");popup.IsOpen=true;}
 static IntPtr typedIn;static int typedWith;static LanguageSign sign;
 // A switch is the same window with another layout. Going to a window that has its own layout is not.
 static void WatchLanguage(){
  var front=GetForegroundWindow();if(front==IntPtr.Zero)return;
  uint pid,thread=GetWindowThreadProcessId(front,out pid);int id=(int)(GetKeyboardLayout(thread).ToInt64()&65535);if(id==0)return;
  bool changed=front==typedIn&&typedWith!=0&&typedWith!=id;typedIn=front;typedWith=id;
  if(!changed)return;foreach(var b in bars)if(b.status!=null)b.status.Tick();
  if(!opt.LanguageSign||pid==own)return;
  foreach(var b in bars)if(b.full&&b.screen.DeviceName==System.Windows.Forms.Screen.FromHandle(front).DeviceName)return;
  var info=new ThreadInfo{size=Marshal.SizeOf(typeof(ThreadInfo))};var at=System.Windows.Forms.Cursor.Position;int x=at.X+16,y=at.Y+18;
  if(GetGUIThreadInfo(thread,ref info)&&info.caret!=IntPtr.Zero&&info.place.b>info.place.y){var p=new PointI{x=info.place.x,y=info.place.b};if(ClientToScreen(info.caret,ref p)){x=p.x+4;y=p.y+6;}}
  string name;try{name=CultureInfo.GetCultureInfo(id).TwoLetterISOLanguageName.ToUpperInvariant();}catch{return;}
  if(sign==null)sign=new LanguageSign();sign.Tell(name,x,y);
 }
 sealed class LanguageSign:Window{
  readonly TextBlock text;readonly Border plate;public string Text{get{return text.Text;}}
  public LanguageSign(){
   Title="Luna Dock · Язык";WindowStyle=WindowStyle.None;ResizeMode=ResizeMode.NoResize;AllowsTransparency=true;Background=Brushes.Transparent;ShowInTaskbar=false;ShowActivated=false;Topmost=true;IsHitTestVisible=false;SizeToContent=SizeToContent.WidthAndHeight;WindowStartupLocation=WindowStartupLocation.Manual;
   text=Label("",13,"#FFFFFF",true);plate=Box(8,Paint("#E05B47D6"));plate.Padding=new Thickness(9,4,9,5);plate.Child=text;Content=plate;
   // Clicks go to whatever lies below.
   SourceInitialized+=delegate{var h=new WindowInteropHelper(this).Handle;SetLong(h,-20,GetLong(h,-20)|0x20|0x80|0x8000000);};
  }
  public void Tell(string name,int x,int y){
   text.Text=name;double scale=bars.Count>0?bars[0].scale:1;Left=x/scale;Top=y/scale;if(!IsVisible)Show();
   var a=new DoubleAnimationUsingKeyFrames{Duration=TimeSpan.FromMilliseconds(1100)};
   a.KeyFrames.Add(new LinearDoubleKeyFrame(1,KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(70))));a.KeyFrames.Add(new LinearDoubleKeyFrame(1,KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(800))));a.KeyFrames.Add(new LinearDoubleKeyFrame(0,KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(1100))));
   a.Completed+=delegate{if(plate.Opacity<.02)Hide();};plate.BeginAnimation(OpacityProperty,a);
  }
 }
 [DllImport("user32.dll",EntryPoint="SetWindowLongW")]static extern int SetLong(IntPtr h,int index,int value);
}

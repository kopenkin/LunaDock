using System;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using System.Runtime.InteropServices;
using Screen=System.Windows.Forms.Screen;

// All open windows as large live cards. Alt+Tab of Windows is left alone.
partial class Luna{
 static Switcher switcher;
 static void AllWindows(bool byKey,int step=1){
  if(Snip.Open!=null)return;
  if(switcher!=null){switcher.Step(step);return;}
  foreach(var b in bars){if(b.status!=null)b.status.Dismiss();b.CloseFolder();b.ClosePeek();}
  dirty=true;Sample();var list=order.Where(h=>h!=IntPtr.Zero).Distinct().Take(40).ToList();if(list.Count==0)return;
  var at=System.Windows.Forms.Cursor.Position;var s=Screen.AllScreens.FirstOrDefault(x=>x.Bounds.Contains(at))??Screen.PrimaryScreen;
  switcher=new Switcher(s,list,byKey);switcher.Closed+=delegate{switcher=null;};switcher.Show();switcher.Appear();switcher.Step(byKey&&list.Count>1&&list[0]==GetForegroundWindow()?step:0);}
 static void Rounded(IntPtr h){int round=2;try{DwmSetWindowAttribute(h,33,ref round,4);}catch{}}

 sealed class Switcher:Window{
  sealed class Card{public IntPtr source,thumb;public Border frame,cross;public double x,y;}
  readonly List<Card> cards=new List<Card>();readonly Canvas canvas=new Canvas();readonly Border light;readonly double k,cardW,cardH;readonly int columns;readonly int hold;readonly DispatcherTimer watch=new DispatcherTimer(DispatcherPriority.Normal){Interval=TimeSpan.FromMilliseconds(25)};bool going,placed;int at;
  IntPtr Own{get{return new WindowInteropHelper(this).Handle;}}
  public int Selected{get{return at;}}public int Count{get{return cards.Count;}}public IntPtr Current{get{return cards.Count==0?IntPtr.Zero:cards[at].source;}}
  // The largest cards that still fit on the screen.
  public static double Fit(int n,double width,double height,out int columns){
   double best=0;columns=1;for(int c=1;c<=n;c++){int rows=(n+c-1)/c;double w=Math.Min(width/c,(height/rows-34)*1.6);if(w>best+.5){best=w;columns=c;}}return Math.Max(120,Math.Min(330,best));}
  public Switcher(Screen s,List<IntPtr> list,bool byKey){
   hold=byKey?HoldOf(UseOf(KeyAll).Combo):0;k=bars.Count>0?bars[0].scale:1;var a=s.WorkingArea;cardW=Math.Floor(Fit(list.Count,a.Width/k*.86,a.Height/k*.84,out columns));cardH=Math.Floor(cardW/1.6)+34;columns=Math.Min(columns,Math.Max(1,(int)(a.Width/k*.9/cardW)));int rows=(list.Count+columns-1)/columns;
   Title="Luna Dock · Все окна";WindowStyle=WindowStyle.None;ResizeMode=ResizeMode.NoResize;ShowInTaskbar=false;Topmost=true;WindowStartupLocation=WindowStartupLocation.Manual;Background=Paint(Back("#E7EBF4","#352B56","#1C1D25"));Content=canvas;
   Width=columns*cardW+24;Height=Math.Min(a.Height/k-20,rows*cardH+24);Left=a.Left/k+(a.Width/k-Width)/2;Top=a.Top/k+(a.Height/k-Height)/2;
   light=Box(13,Paint(opt.Theme==1?"#22000000":"#26FFFFFF"));light.BorderThickness=new Thickness(2);light.BorderBrush=Paint(Accent);light.Width=cardW-4;light.Height=cardH-4;light.IsHitTestVisible=false;canvas.Children.Add(light);
   for(int i=0;i<list.Count;i++)Make(list[i]);Lay();
   SourceInitialized+=delegate{Rounded(Own);SetLong(Own,-20,GetLong(Own,-20)|0x80);if(Moves||testing){SetLong(Own,-20,GetLong(Own,-20)|0x80000);Alpha(0);}};
   PreviewKeyDown+=(o,e)=>{e.Handled=true;var key=e.Key==Key.System?e.SystemKey:e.Key;
    if(key==Key.Escape)Leave();else if(key==Key.Enter||key==Key.Space)Choose();else if(key==Key.Right)Step(1);else if(key==Key.Left)Step(-1);else if(key==Key.Down)Step(columns);else if(key==Key.Up)Step(-columns);else if(key==Key.Tab)Step((Keyboard.Modifiers&ModifierKeys.Shift)!=0?-1:1);else if(key==Key.Delete)CloseTask(Current);};
   Deactivated+=delegate{if(!testing)Leave();};MouseWheel+=(o,e)=>Step(e.Delta>0?-1:1);
   // The keys are let go: the chosen window opens, as with Alt+Tab. A key without Ctrl or Alt leaves the cards open.
   watch.Tick+=delegate{if(hold!=0&&!testing&&!Holding(hold)){Choose();return;}var gone=cards.Where(c=>!IsWindow(c.source)).ToList();if(gone.Count==0)return;foreach(var c in gone){Free(c);canvas.Children.Remove(c.frame);cards.Remove(c);}if(cards.Count==0){Leave();return;}at=Math.Min(at,cards.Count-1);Lay();Draw();Step(0);};
   Closed+=delegate{watch.Stop();foreach(var c in cards)Free(c);cards.Clear();};
  }
  void Make(IntPtr h){
   var c=new Card{source=h};string ink=opt.Theme==1?"#232436":"#FAF9FF";uint pid;GetWindowThreadProcessId(h,out pid);string image=null;try{image=ImageOf(pid);}catch{}string name=windows.FirstOrDefault(w=>w.Value.Contains(h)).Key??"";
   var item=pins.Concat(Profile.Groups.Values.SelectMany(g=>g)).FirstOrDefault(p=>NamesOf(p).Contains(name,StringComparer.OrdinalIgnoreCase))??new[]{name,image??"",image??"",name};
   c.frame=new Border{Width=cardW-4,Height=cardH-4,Background=Brushes.Transparent,Cursor=Cursors.Hand};var grid=new Grid();c.frame.Child=grid;
   var head=new DockPanel{Height=22,VerticalAlignment=VerticalAlignment.Top,Margin=new Thickness(8,6,32,0)};var icon=Tile(item,20);DockPanel.SetDock(icon,Dock.Left);head.Children.Add(icon);var text=Label(Caption(h),12.5,ink,true);text.TextTrimming=TextTrimming.CharacterEllipsis;text.Margin=new Thickness(7,0,0,0);head.Children.Add(text);grid.Children.Add(head);
   if(IsIconic(h)){var big=Tile(item,Math.Min(84,cardH*.4));big.HorizontalAlignment=HorizontalAlignment.Center;big.VerticalAlignment=VerticalAlignment.Center;big.Margin=new Thickness(0,30,0,0);big.Opacity=.85;grid.Children.Add(big);}
   c.cross=Box(7,Paint("#30FFFFFF"));c.cross.Width=24;c.cross.Height=21;c.cross.Child=Symbol("\uE711",10,ink);c.cross.HorizontalAlignment=HorizontalAlignment.Right;c.cross.VerticalAlignment=VerticalAlignment.Top;c.cross.Margin=new Thickness(0,6,6,0);c.cross.Opacity=0;c.cross.MouseLeftButtonUp+=(o,e)=>{e.Handled=true;CloseTask(h);};c.cross.MouseEnter+=delegate{c.cross.Background=Paint("#E5484D");};c.cross.MouseLeave+=delegate{c.cross.Background=Paint("#30FFFFFF");};grid.Children.Add(c.cross);
   c.frame.MouseMove+=delegate{int i=cards.IndexOf(c);if(i>=0&&i!=at){at=i;Step(0);}};c.frame.MouseEnter+=delegate{c.cross.Opacity=1;};c.frame.MouseLeave+=delegate{c.cross.Opacity=0;};c.frame.MouseLeftButtonUp+=delegate{at=cards.IndexOf(c);Choose();};c.frame.MouseDown+=(o,e)=>{if(e.ChangedButton==MouseButton.Middle)CloseTask(h);};
   System.Windows.Automation.AutomationProperties.SetName(c.frame,text.Text);canvas.Children.Add(c.frame);cards.Add(c);}
  // A short last row stands in the middle.
  void Lay(){
   for(int i=0;i<cards.Count;i++){int row=i/columns,left=cards.Count-row*columns;double shift=left<columns?(columns-left)*cardW/2:0;cards[i].x=12+i%columns*cardW+shift+2;cards[i].y=12+row*cardH+2;Canvas.SetLeft(cards[i].frame,cards[i].x);Canvas.SetTop(cards[i].frame,cards[i].y);}}
  static void Free(Card c){if(c.thumb!=IntPtr.Zero)DwmUnregisterThumbnail(c.thumb);c.thumb=IntPtr.Zero;}
  void Draw(){
   foreach(var c in cards){
    SizeI size;if(IsIconic(c.source)||c.thumb==IntPtr.Zero&&DwmRegisterThumbnail(Own,c.source,out c.thumb)!=0||DwmQueryThumbnailSourceSize(c.thumb,out size)!=0||size.w==0||size.h==0)continue;
    double w=cardW-24,h=cardH-46,f=Math.Min(w/size.w,h/size.h);int x=(int)((c.x+(cardW-4-size.w*f)/2)*k),y=(int)((c.y+34+(h-size.h*f)/2)*k);
    var p=new Props{flags=13,visible=1,opacity=255,dest=new RectI{x=x,y=y,r=x+(int)(size.w*f*k),b=y+(int)(size.h*f*k)}};DwmUpdateThumbnailProperties(c.thumb,ref p);}}
  public int Pictures{get{return cards.Count(c=>c.thumb!=IntPtr.Zero);}}
  void Alpha(double a){SetLayeredWindowAttributes(Own,0,(byte)(testing?0:Math.Round(255*Math.Max(0,Math.Min(1,a)))),2);}
  public void Appear(){Draw();if(!testing){SetForegroundWindow(Own);Activate();}watch.Start();Run(160,p=>{if(!going)Alpha(Soft(p));});}
  // The light runs from card to card.
  public void Step(int by){
   if(cards.Count==0)return;at=((at+by)%cards.Count+cards.Count)%cards.Count;var c=cards[at];double x=Canvas.GetLeft(light),y=Canvas.GetTop(light);Canvas.SetLeft(light,c.x);Canvas.SetTop(light,c.y);if(!placed){placed=true;return;}if(!Moves)return;light.BeginAnimation(Canvas.LeftProperty,To(x,c.x,170));light.BeginAnimation(Canvas.TopProperty,To(y,c.y,170));}
  public void Choose(){var h=Current;Leave();if(h!=IntPtr.Zero&&!testing)FocusTask(h,false);}
  public void Leave(){if(going)return;going=true;watch.Stop();IsHitTestVisible=false;Run(110,p=>Alpha(1-p),Close);}
 }
}

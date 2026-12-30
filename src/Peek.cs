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

// Live thumbnails above an icon: click opens a window, the cross or the middle button closes it.
partial class Luna{
 [DllImport("user32.dll",SetLastError=true)]static extern bool PostMessage(IntPtr h,uint message,IntPtr w,IntPtr l);
 [DllImport("user32.dll")]static extern bool IsWindowEnabled(IntPtr h);
 [DllImport("user32.dll")]static extern IntPtr GetLastActivePopup(IntPtr h);

 // The window that waits for an answer. Windows names it only if it has been active already.
 static IntPtr Question(IntPtr h){
  var last=GetLastActivePopup(h);if(last!=h&&last!=IntPtr.Zero)return last;
  IntPtr found=h;
  EnumWindows(delegate(IntPtr w,IntPtr unused){
   if(!IsWindowVisible(w)||!IsWindowEnabled(w))return true;
   for(var o=GetWindow(w,4);o!=IntPtr.Zero;o=GetWindow(o,4))if(o==h){found=w;return false;}
   return true;},IntPtr.Zero);
  return found;
 }
 // The same request as the cross of the window itself, so a program can still offer to save its work.
 static bool CloseTask(IntPtr h){
  if(!IsWindow(h))return true;
  if(!PostMessage(h,0x10,IntPtr.Zero,IntPtr.Zero))return false;
  var wait=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(500)};
  wait.Tick+=delegate{wait.Stop();
   // A disabled window shows a question. Bring it to the front, or the answer would never come.
   if(IsWindow(h)&&IsWindowVisible(h)&&!IsWindowEnabled(h)){if(IsIconic(h))ShowWindowAsync(h,9);SetForegroundWindow(Question(h));}};
  wait.Start();return true;
 }
 static void AddCloseItem(string[] p,Action<string,Action,string> add){
  List<IntPtr> list;if(!windows.TryGetValue(NameFor(p),out list)||list.Count==0)return;
  var all=list.ToList();
  add(all.Count==1?"Закрыть окно":"Закрыть все окна  ·  "+all.Count,()=>{foreach(var h in all)CloseTask(h);},"\uE711");
 }

 class Peek:Window{
  sealed class Card{public Border frame,cross,shift,play;public TextBlock title;public IntPtr source,thumb;}
  readonly double CardW=208*Zoom,CardH=46+108*Zoom;static double Zoom{get{return new[]{.8,1,1.35}[Math.Max(0,Math.Min(2,opt.PeekSize))];}}
  readonly List<Card> cards=new List<Card>();readonly Canvas canvas=new Canvas();
  readonly Luna owner;readonly FrameworkElement button;readonly double dpi;
  readonly DispatcherTimer timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(120)};
  List<IntPtr> sources;int missed,columns,rows,first;Border bar;
  public readonly string AppName;

  public Peek(Luna host,FrameworkElement tile,string name,List<IntPtr> list){
   owner=host;button=tile;AppName=name;dpi=host.scale;sources=list.ToList();
   Title="Luna Dock · Окна";WindowStyle=WindowStyle.None;ResizeMode=ResizeMode.NoResize;ShowInTaskbar=false;ShowActivated=false;Topmost=true;
   Background=Paint(Back("#E7EBF4","#352B56","#242630"));Content=canvas;
   Arrange();Fill();
   SourceInitialized+=delegate{((HwndSource)PresentationSource.FromVisual(this)).AddHook(host.NoFocus);Rounded(Own);if(Moves){SetLong(Own,-20,GetLong(Own,-20)|0x80000);Alpha(0);}};
   timer.Tick+=delegate{if(IsMouseOver||owner.hover!=null)missed=0;else if(++missed>=3)owner.ClosePeek();};
   MouseWheel+=(o,e)=>{Scroll(e.Delta>0?-1:1);e.Handled=true;};
   Closed+=delegate{timer.Stop();foreach(var c in cards)Free(c);cards.Clear();};
  }
  double rest;bool going;IntPtr Own{get{return new WindowInteropHelper(this).Handle;}}
  void Alpha(double a){SetLayeredWindowAttributes(Own,0,(byte)Math.Round(255*Math.Max(0,Math.Min(1,a))),2);}
  // Windows blends the pictures of the other windows together with the panel.
  public void Appear(){rest=Top;double way=owner.reverse?-9:9;Run(190,p=>{if(going)return;double q=Soft(p);Alpha(q);if(!owner.vertical)Top=rest+way*(1-q);});}
  public void Leave(){
   if(going)return;going=true;timer.Stop();IsHitTestVisible=false;if(Own==IntPtr.Zero){Close();return;}Run(120,p=>Alpha(1-p),Close);}
  int AllRows{get{return (sources.Count+columns-1)/columns;}}
  void Arrange(){
   var area=owner.screen.Bounds;
   columns=Math.Max(1,Math.Min(5,Math.Min(sources.Count,(int)(area.Width/dpi/(CardW+4)))));
   rows=Math.Min(AllRows,Math.Max(1,(int)((area.Height/dpi-180)/CardH)));
   Width=columns*CardW+12;Height=rows*CardH+12;
   var point=button.PointToScreen(new Point(button.Width/2,button.Height/2));
   double x=point.X/dpi,y=point.Y/dpi,gap=owner.icon/2+16;
   double l=owner.vertical?(owner.reverse?x+gap:x-gap-Width):x-Width/2;
   double t=owner.vertical?y-Height/2:(owner.reverse?y+gap:y-gap-Height);
   Left=Math.Max(area.Left/dpi+4,Math.Min(l,area.Right/dpi-Width-4));Top=rest=Math.Max(area.Top/dpi+4,Math.Min(t,area.Bottom/dpi-Height-4));
  }
  static void Free(Card c){if(c.thumb!=IntPtr.Zero)DwmUnregisterThumbnail(c.thumb);c.thumb=IntPtr.Zero;}
  // Keeps the cards of windows that are still shown.
  void Fill(){
   first=Math.Max(0,Math.Min(first,AllRows-rows));
   var shown=sources.Skip(first*columns).Take(rows*columns).ToList();
   foreach(var c in cards.Where(c=>!shown.Contains(c.source)).ToList()){Free(c);canvas.Children.Remove(c.frame);cards.Remove(c);}
   for(int j=0;j<shown.Count;j++){
    var card=cards.FirstOrDefault(c=>c.source==shown[j]);
    if(card==null){card=Make(shown[j]);cards.Add(card);canvas.Children.Add(card.frame);}
    Canvas.SetLeft(card.frame,j%columns*CardW+10);Canvas.SetTop(card.frame,j/columns*CardH+10);
   }
   cards.Sort((a,b)=>shown.IndexOf(a.source)-shown.IndexOf(b.source));
   if(bar!=null){canvas.Children.Remove(bar);bar=null;}
   if(AllRows>rows){
    bar=Box(2,Paint(opt.Theme==1?"#80475170":"#80FFFFFF"));bar.Width=4;bar.Height=Math.Max(24,(Height-20)*rows/AllRows);bar.IsHitTestVisible=false;
    At(canvas,bar,Width-6,10+(Height-20-bar.Height)*first/Math.Max(1,AllRows-rows));}
  }
  Card Make(IntPtr h){
   bool light=opt.Theme==1;var card=new Card{source=h};
   var frame=card.frame=Box(10,Paint("#16FFFFFF"));frame.Width=CardW-8;frame.Height=CardH-8;frame.Cursor=Cursors.Hand;
   frame.BorderThickness=new Thickness(1.5);frame.BorderBrush=attention.Contains(h)?Paint(AttentionColor):Brushes.Transparent;
   var grid=new Grid();frame.Child=grid;
   var text=card.title=Label(Caption(h),12,light?"#232436":"#FAF9FF",true);text.TextTrimming=TextTrimming.CharacterEllipsis;text.VerticalAlignment=VerticalAlignment.Top;bool sings=Plays(h,AppName);int spots=(Screen.AllScreens.Length>1?2:1)+(sings?1:0);text.Margin=new Thickness(8,5,4+28*spots,0);grid.Children.Add(text);
   var mark=Label("\uE711",10,light?"#232436":"#FFFFFF");mark.FontFamily=new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets");mark.HorizontalAlignment=HorizontalAlignment.Center;
   var cross=card.cross=Box(7,Paint(light?"#18000000":"#24FFFFFF"));cross.Width=24;cross.Height=22;cross.Child=mark;cross.HorizontalAlignment=HorizontalAlignment.Right;cross.VerticalAlignment=VerticalAlignment.Top;cross.Margin=new Thickness(0,3,3,0);cross.Opacity=0;
   System.Windows.Automation.AutomationProperties.SetName(cross,"Закрыть окно");grid.Children.Add(cross);
   cross.MouseEnter+=delegate{cross.Background=Paint("#E5484D");mark.Foreground=Brushes.White;};
   cross.MouseLeave+=delegate{cross.Background=Paint(light?"#18000000":"#24FFFFFF");mark.Foreground=Paint(light?"#232436":"#FFFFFF");};
   cross.MouseLeftButtonUp+=(o,e)=>{e.Handled=true;Dismiss(card);};
   if(Screen.AllScreens.Length>1){
    var arrow=Label("\uE8A7",11,light?"#232436":"#FFFFFF");arrow.FontFamily=mark.FontFamily;arrow.HorizontalAlignment=HorizontalAlignment.Center;
    var shift=card.shift=Box(7,Paint(light?"#18000000":"#24FFFFFF"));shift.Width=24;shift.Height=22;shift.Child=arrow;shift.HorizontalAlignment=HorizontalAlignment.Right;shift.VerticalAlignment=VerticalAlignment.Top;shift.Margin=new Thickness(0,3,31,0);shift.Opacity=0;
    System.Windows.Automation.AutomationProperties.SetName(shift,"На другой монитор");grid.Children.Add(shift);
    shift.MouseEnter+=delegate{shift.Background=Paint("#5B7CF0");};shift.MouseLeave+=delegate{shift.Background=Paint(light?"#18000000":"#24FFFFFF");};
    shift.MouseLeftButtonUp+=(o,e)=>{e.Handled=true;
     var from=Screen.FromHandle(h);var all=Screen.AllScreens;int at=Array.FindIndex(all,s=>s.DeviceName==from.DeviceName);MoveTo(h,from,all[(at+1)%all.Length]);};
   }
   if(sings){
    var sign=Symbol(Media.Now.Playing?"\uE769":"\uE768",11,light?"#232436":"#FFFFFF");var play=card.play=Box(7,Paint(light?"#18000000":"#24FFFFFF"));play.Width=24;play.Height=22;play.Child=sign;play.HorizontalAlignment=HorizontalAlignment.Right;play.VerticalAlignment=VerticalAlignment.Top;play.Margin=new Thickness(0,3,3+28*(spots-1),0);
    System.Windows.Automation.AutomationProperties.SetName(play,"Пауза или воспроизведение");grid.Children.Add(play);play.MouseEnter+=delegate{play.Background=Paint("#5B7CF0");};play.MouseLeave+=delegate{play.Background=Paint(light?"#18000000":"#24FFFFFF");};
    play.MouseLeftButtonUp+=(o,e)=>{e.Handled=true;sign.Text=sign.Text=="\uE769"?"\uE768":"\uE769";Media.Toggle();};
   }
   frame.MouseLeftButtonUp+=delegate{owner.ClosePeek();owner.AnimateTask(h,button,false);};
   frame.MouseDown+=(o,e)=>{if(e.ChangedButton==MouseButton.Middle){e.Handled=true;Dismiss(card);}};
   frame.MouseEnter+=delegate{frame.Background=Paint("#504B94FF");cross.Opacity=1;if(card.shift!=null)card.shift.Opacity=1;};
   frame.MouseLeave+=delegate{frame.Background=Paint("#16FFFFFF");cross.Opacity=0;if(card.shift!=null)card.shift.Opacity=0;};
   return card;
  }
  void Dismiss(Card card){
   if(!CloseTask(card.source))card.title.Text="Запущено от администратора";}
  void Scroll(int by){
   int was=first;first=Math.Max(0,Math.Min(AllRows-rows,first+by));if(first!=was){Fill();DrawThumbs();}}
  // Follows the common list of windows. The panel keeps its size under the pointer,
  // so several windows can be closed without chasing the cross.
  public void Sync(List<IntPtr> list){
   var next=sources.Where(list.Contains).Concat(list.Where(h=>!sources.Contains(h))).ToList();
   foreach(var c in cards)c.frame.BorderBrush=attention.Contains(c.source)?Paint(AttentionColor):Brushes.Transparent;
   if(next.SequenceEqual(sources))return;
   bool grew=next.Count>sources.Count;sources=next;
   if(!IsMouseOver||grew)Arrange();
   Fill();DrawThumbs();
  }
  public int Count{get{return cards.Count(c=>c.thumb!=IntPtr.Zero);}}
  public void DrawThumbs(){
   var self=new WindowInteropHelper(this).Handle;
   for(int j=0;j<cards.Count;j++){
    var card=cards[j];SizeI size;
    if(card.thumb==IntPtr.Zero&&DwmRegisterThumbnail(self,card.source,out card.thumb)!=0){card.thumb=IntPtr.Zero;continue;}
    if(DwmQueryThumbnailSourceSize(card.thumb,out size)!=0||size.w==0||size.h==0)continue;
    double f=Math.Min((CardW-22)/size.w,(CardH-46)/size.h);
    int x=(int)((j%columns*CardW+6+CardW/2-size.w*f/2)*dpi),y=(int)((j/columns*CardH+17+CardH/2-size.h*f/2)*dpi);
    var props=new Props{flags=13,visible=1,opacity=255,dest=new RectI{x=x,y=y,r=x+(int)(size.w*f*dpi),b=y+(int)(size.h*f*dpi)}};
    if(DwmUpdateThumbnailProperties(card.thumb,ref props)!=0&&testing)throw new Exception("Cannot draw DWM thumbnail");
   }
   timer.Start();
  }
#if TEST
  public List<IntPtr> Shown{get{return cards.Select(c=>c.source).ToList();}}
  public void Press(IntPtr h){Dismiss(cards.First(c=>c.source==h));}
  public void Wheel(int by){Scroll(by);}
  public void Reveal(){foreach(var c in cards){c.cross.Opacity=1;if(c.shift!=null)c.shift.Opacity=1;}}
#endif
 }
}

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Net.NetworkInformation;

partial class Luna {
 Status status;
 [DllImport("user32.dll")] static extern IntPtr GetKeyboardLayout(uint tid);
 // Asked once at start and again only when Windows reports a change.
 static volatile bool networkChanged=true;static bool online;
 static void WatchNetwork(){
  NetworkChange.NetworkAvailabilityChanged+=delegate{networkChanged=true;};
  NetworkChange.NetworkAddressChanged+=delegate{networkChanged=true;};
 }
 static bool Online(){
  if(networkChanged){networkChanged=false;try{online=NetworkInterface.GetIsNetworkAvailable();}catch{}}
  return online;
 }
 // Received and sent per second on the connection that leads outside.
 static class NetMeter{
  static string text="";static long down=-1,up;static DateTime last;static int busy;
  static string Short(double b){b*=8;return b<1e6?(b/1e3).ToString("0")+"К":(b/1e6).ToString(b<1e8?"0.0":"0")+"М";}
  public static string Text(){
   if((DateTime.UtcNow-last).TotalMilliseconds>950&&System.Threading.Interlocked.Exchange(ref busy,1)==0)System.Threading.ThreadPool.QueueUserWorkItem(delegate{
    try{
     long d=0,u=0;foreach(var n in NetworkInterface.GetAllNetworkInterfaces()){if(n.OperationalStatus!=OperationalStatus.Up||n.NetworkInterfaceType==NetworkInterfaceType.Loopback||n.GetIPProperties().GatewayAddresses.Count==0)continue;var s=n.GetIPStatistics();d+=s.BytesReceived;u+=s.BytesSent;}
     var now=DateTime.UtcNow;double time=(now-last).TotalSeconds;if(down>=0&&time<5&&d>=down&&u>=up)text="↓"+Short((d-down)/time)+"\n↑"+Short((u-up)/time);else text="↓0К\n↑0К";down=d;up=u;last=now;
    }catch{last=DateTime.UtcNow;}System.Threading.Interlocked.Exchange(ref busy,0);});
   return text;}
 }
 partial class Status : Window {
  static readonly Dictionary<string,double> widths=new Dictionary<string,double>{{"tray",39},{"lang",41},{"net",40},{"sound",40},{"bell",40},{"clock",83},{"gear",39},{"snip",40},{"mic",40},{"usb",40},{"desk",18}};
  static readonly string[] usual={"tray","usb","lang","net","snip","mic","sound","bell","clock","gear","desk"};
  // Order chosen by the user. Unknown names are dropped, missing ones come back at the end.
  public static List<string> Order(){var l=(opt.Block??"").Split(',').Where(widths.ContainsKey).Distinct().ToList();
   // A symbol that is new in this version takes its usual place among the others.
   for(int i=0;i<usual.Length;i++)if(!l.Contains(usual[i])){int at=-1;for(int j=i+1;j<usual.Length&&at<0;j++)at=l.IndexOf(usual[j]);if(at<0)l.Add(usual[i]);else l.Insert(at,usual[i]);}return l;}
  public static bool Visible(string id){return (id!="bell"||opt.Bell)&&(id!="usb"||Usb.Now.Count>0)&&(id!="mic"||Sound.MicHere)&&!(opt.BlockHidden??"").Split(',').Contains(id);}
  static double width{get{return 44+Order().Where(Visible).Sum(k=>widths[k]);}}
  public static double Reserve{get{return width+32+(opt.Media&&Media.Now.Visible?mediaWidth:0);}}
  bool away=true;int turns;public double Shift=80;public bool Away{get{return away;}}
  FrameworkElement snow;Border mark;public void UpdateMark(){if(mark!=null)mark.Visibility=Update.Found!=null?Visibility.Visible:Visibility.Collapsed;}
  Border plate;
  TextBlock time,date,lang,net;
  Popup calendar;
  protected string ink,secondary;
  bool calendarOpen,soundOpen;string look="";
  bool open{get{return calendarOpen||soundOpen||playerOpen||noticesOpen;}}
  static CultureInfo ru=CultureInfo.GetCultureInfo("ru-RU");
  public Status(){
   Title="Luna Dock · Часы";ShowInTaskbar=false;ShowActivated=false;WindowStyle=WindowStyle.None;ResizeMode=ResizeMode.NoResize;
   AllowsTransparency=true;Topmost=true;Background=Brushes.Transparent;WindowStartupLocation=WindowStartupLocation.Manual;
   SourceInitialized+=delegate{((System.Windows.Interop.HwndSource)PresentationSource.FromVisual(this)).AddHook(Steadied);};
   MouseRightButtonUp+=delegate{Settings();};
   Closed+=delegate{gone=true;foreach(var p in new[]{calendar,sound,bubble,player,notices})if(p!=null)p.IsOpen=false;};
  }
  IntPtr Steadied(IntPtr h,int msg,IntPtr wp,IntPtr lp,ref bool handled){return gone?IntPtr.Zero:Follow(Spot,h,msg,lp);}
  protected Border ControlBox(FrameworkElement content,double w,string hint,Action click){
   var b=Box(11,Brushes.Transparent);b.Height=43;b.Width=w;b.Cursor=Cursors.Hand;b.Child=content;
   content.HorizontalAlignment=HorizontalAlignment.Center;content.VerticalAlignment=VerticalAlignment.Center;
   if(opt.Tips)b.ToolTip=hint;
   b.MouseEnter+=delegate{var g=Paint(opt.Theme==1?"#20000000":"#28FFFFFF").Clone();b.Background=g;if(Moves)g.BeginAnimation(Brush.OpacityProperty,To(0,1,130));};
   b.MouseLeave+=delegate{Scale(ScaleOf(content,new Point(.5,.5)),1,160);var g=b.Background;if(!Moves||g.IsFrozen){b.Background=Brushes.Transparent;return;}var a=To(1,0,170);a.Completed+=delegate{if(b.Background==g&&!b.IsMouseOver)b.Background=Brushes.Transparent;};g.Opacity=0;g.BeginAnimation(Brush.OpacityProperty,a);};
   // The button gives way under the finger.
   b.PreviewMouseLeftButtonDown+=delegate{Scale(ScaleOf(content,new Point(.5,.5)),.86,80);};b.PreviewMouseLeftButtonUp+=delegate{Scale(ScaleOf(content,new Point(.5,.5)),1,240,true);};
   b.MouseLeftButtonUp+=delegate{click();};return b;
  }
  static void Open(string uri){
   try{Process.Start(new ProcessStartInfo(uri){UseShellExecute=true});}catch(Exception ex){MessageBox.Show(ex.Message,"Luna Dock");}}
  protected TextBlock Glyph(string glyph){
   var t=Label(glyph,20,ink);t.FontFamily=new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets");return t;}
  public readonly Spot Spot=new Spot();
  public void Place(Luna host){
   owner=host;
   var w=DockArea(host.screen);
   bool light=opt.Theme==1;
   ink=light?"#20263B":"#FFFFFF";secondary=light?"#475170":"#E2E5F7";
   double h=Math.Max(56,host.ph),total=width+(opt.Media?mediaWidth:0)+16,left=w.Right/host.scale-total-8,top=w.Bottom/host.scale-h-16-opt.Inset+8;
   placing=true;if(Width!=total)Width=total;if(Height!=h+16)Height=h+16;if(Left!=left)Left=left;if(Top!=top)Top=top;placing=false;Spot.Keep(this,host.scale);
   // The contents are rebuilt only when their appearance changes.
   string key=h+"|"+opt.Theme+"|"+opt.Opacity+"|"+opt.Tips+"|"+opt.Media+"|"+opt.Bell+"|"+opt.NetSpeed+"|"+opt.Round+"|"+opt.Shade+"|"+opt.Auto+opt.Tint+"|"+Snowing+"|"+opt.Block+"|"+opt.BlockHidden+"|"+(Usb.Now.Count>0)+Sound.MicHere+opt.ClockSeconds+opt.HideDate+"|"+host.scale;
   if(key==look){Tick();return;}look=key;
   Image old=null;try{if(Moves&&IsVisible&&!away&&Content!=null)old=Photo((FrameworkElement)Content,host.scale);}catch{}
   plate=Plate(h);plate.Width=aim=Used;plate.HorizontalAlignment=HorizontalAlignment.Right;plate.Margin=new Thickness(0,0,8,0);var holder=new Grid();holder.Children.Add(plate);Content=holder;snow=null;
   if(Snowing){snow=SnowCap(5,Used);snow.Height=17;snow.VerticalAlignment=VerticalAlignment.Top;snow.HorizontalAlignment=HorizontalAlignment.Right;double round=h*opt.Round/200.0*.6;snow.Margin=new Thickness(0,2,8+round,0);snow.Width=Math.Max(10,Used-2*round);holder.Children.Add(snow);}
   var parts=new Dictionary<string,UIElement>();lang=null;net=null;time=null;date=null;mark=null;bellMark=null;volume=null;mic=null;
   var row=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Right,Margin=new Thickness(0,0,15.5,0)};plate.Child=row;
   var arrow=ControlBox(Glyph("\uE70E"),39,"Скрытые значки Windows",delegate{});
   bool hadTray=false;
   arrow.PreviewMouseLeftButtonDown+=delegate{hadTray=IsWindowVisible(Overflow());};
   arrow.MouseLeftButtonUp+=delegate{
    var pt=arrow.PointToScreen(new Point(arrow.ActualWidth/2,0));
    Tray(host.screen.Bounds,(int)pt.X,(int)((Top+6)*host.scale),hadTray);hadTray=false;};
   parts["tray"]=arrow;
   lang=Label("",14,ink,true);
   parts["lang"]=ControlBox(lang,41,"Сменить язык. Правая кнопка: выбор и параметры",NextLanguage);
   ((Border)parts["lang"]).MouseRightButtonUp+=(o,e)=>{e.Handled=true;host.LanguageMenu();};
   net=Glyph("\uE839");if(opt.NetSpeed){net=Label("",9.5,ink,true);net.TextAlignment=TextAlignment.Right;net.LineHeight=12;net.LineStackingStrategy=LineStackingStrategy.BlockLineHeight;}
   parts["net"]=ControlBox(net,40,"Сеть и Интернет",()=>Open("ms-settings:network-status"));
   if(Visible("mic"))parts["mic"]=MicButton();if(Visible("sound"))parts["sound"]=VolumeButton();if(Visible("bell"))parts["bell"]=BellButton();
   var divider=Box(1,Paint(light?"#45000000":"#50FFFFFF"));divider.Width=1;divider.Height=28;divider.Margin=new Thickness(6,0,6,0);
   var clock=new StackPanel();
   time=Label("",22,ink,true);date=Label("",11.5,secondary,true);
   time.TextAlignment=date.TextAlignment=TextAlignment.Center;
   time.LineStackingStrategy=LineStackingStrategy.BlockLineHeight;time.LineHeight=26;
   time.RenderTransformOrigin=new Point(.5,.5);
   clock.Children.Add(time);clock.Children.Add(date);
   parts["clock"]=ControlBox(clock,83,"Календарь",()=>CalendarView(clock));
   var gear=new Grid();gear.Children.Add(Glyph("\uE713"));
   mark=Box(4,Paint(AttentionColor));mark.Width=mark.Height=8;mark.HorizontalAlignment=HorizontalAlignment.Right;mark.VerticalAlignment=VerticalAlignment.Top;mark.IsHitTestVisible=false;gear.Children.Add(mark);UpdateMark();
   parts["gear"]=ControlBox(gear,39,"Настройки Luna Dock",Settings);
   parts["snip"]=ControlBox(Glyph("\uE8C6"),40,"Снимок экрана, текст с экрана, пипетка"+(opt.SnipKey&&!taken.Contains(KeySnip)?" (Ctrl + Alt + S)":""),()=>Snip.Start(Snip.Area));
   parts["usb"]=ControlBox(Glyph("\uE88E"),40,"Съёмные диски",()=>host.UsbMenu());
   var edge=Box(1,Paint(light?"#60000000":"#70FFFFFF"));edge.Width=1.5;edge.Height=22;parts["desk"]=ControlBox(edge,18,"Показать рабочий стол",ToggleDesktop);
   if(opt.HideDate)date.Visibility=Visibility.Collapsed;
   if(opt.Media)row.Children.Add(MediaButtons());else mediaBox=null;
   var shown=Order().Where(Visible).ToList();
   foreach(string id in shown){if(id=="clock"&&shown[0]!=id)row.Children.Add(divider);row.Children.Add(parts[id]);}
   Tick();MediaChanged();if(mediaBox!=null)mediaBox.Visibility=MediaShown?Visibility.Visible:Visibility.Collapsed;
   if(old!=null){old.HorizontalAlignment=HorizontalAlignment.Right;holder.Children.Add(old);plate.BeginAnimation(OpacityProperty,To(0,1,280));var gone=To(1,0,280);gone.Completed+=delegate{holder.Children.Remove(old);};old.Opacity=0;old.BeginAnimation(OpacityProperty,gone);}
  }
  void CalendarView(FrameworkElement anchor){
   if(calendarOpen){Conceal(calendar);return;}
   ClosePanels();
   var box=calendarSheet=Sheet(19);box.Width=PanelWidth;box.Padding=new Thickness(14);
   var stack=new StackPanel();box.Child=stack;
   DateTime month=DateTime.Today.AddDays(1-DateTime.Today.Day);
   Action draw=null;draw=delegate{
    stack.Children.Clear();if(Weather.On)stack.Children.Add(WeatherView());var head=new DockPanel{Margin=new Thickness(0,0,0,4)};
    var older=ControlBox(Label("‹",22,ink),40,"Назад",()=>{month=month.AddMonths(-1);draw();});var newer=ControlBox(Label("›",22,ink),40,"Вперёд",()=>{month=month.AddMonths(1);draw();});DockPanel.SetDock(older,Dock.Left);DockPanel.SetDock(newer,Dock.Right);head.Children.Add(older);head.Children.Add(newer);
    head.Children.Add(ControlBox(Label(ru.TextInfo.ToTitleCase(month.ToString("MMMM yyyy",ru)),15,ink,true),180,"Сегодня",()=>{month=new DateTime(DateTime.Today.Year,DateTime.Today.Month,1);draw();}));
    stack.Children.Add(head);
    var cells=new UniformGrid{Columns=opt.Weeks?8:7};if(opt.Weeks)cells.Children.Add(new Border());
    foreach(string wd in new[]{"Пн","Вт","Ср","Чт","Пт","Сб","Вс"}){var label=Label(wd,12,secondary,true);label.TextAlignment=TextAlignment.Center;label.Height=25;cells.Children.Add(label);}
    var start=month.AddDays(-(((int)month.DayOfWeek+6)%7));
    for(int i=0;i<42;i++){var dt=start.AddDays(i);bool today=dt==DateTime.Today;
     if(opt.Weeks&&i%7==0){var week=Label(Week(dt).ToString(),11,secondary);week.TextAlignment=TextAlignment.Center;week.Opacity=.55;week.Width=30;cells.Children.Add(week);}
     var cell=Box(11,today?Paint(opt.Accent==0?"#BBAAFF":Accent):Brushes.Transparent);cell.Width=36;cell.Height=30;cell.Margin=new Thickness(1);
     var label=Label(dt.Day.ToString(),13,today?opt.Accent==0?"#1D1539":OnAccent:ink,today);label.TextAlignment=TextAlignment.Center;
     cell.Child=label;cell.Opacity=dt.Month==month.Month?1:.4;cells.Children.Add(cell);}
    stack.Children.Add(cells);
   };draw();redrawCalendar=draw;Weather.Ask();
   calendar=new Popup{PlacementTarget=this,Placement=PlacementMode.Top,AllowsTransparency=true,StaysOpen=true,Child=box,HorizontalOffset=PanelOffset};
   calendar.Closed+=delegate{calendarOpen=false;};calendarOpen=true;Reveal(calendar);CloseOutside();
  }
  // By ISO 8601: the week belongs to the year of its Thursday.
  public static int Week(DateTime d){var t=d.AddDays(3-((int)d.DayOfWeek+6)%7);return (t.DayOfYear-1)/7+1;}
  Border calendarSheet;
#if TEST
  public void Days(){CalendarView(plate);}public Border CalendarBody{get{return calendarSheet;}}
#endif
  Action redrawCalendar;public void WeatherChanged(){if(calendarOpen&&redrawCalendar!=null)redrawCalendar();}
  public FrameworkElement WeatherView(){
   var box=new StackPanel{Margin=new Thickness(4,0,4,10)};var s=Weather.Now;
   if(s==null){box.Children.Add(Label(Weather.Problem??"Узнаю погоду…",12.5,secondary));return box;}
   var symbols=new FontFamily("Segoe UI Emoji, Segoe UI Symbol");
   var top=new DockPanel();var sign=Label(Weather.Sign(s.Code),30,ink);sign.FontFamily=symbols;sign.Margin=new Thickness(0,0,10,0);DockPanel.SetDock(sign,Dock.Left);top.Children.Add(sign);
   var now=Label(Weather.Degrees(s.Degrees),26,ink,true);DockPanel.SetDock(now,Dock.Right);top.Children.Add(now);
   var words=new StackPanel{VerticalAlignment=VerticalAlignment.Center};var place=Label(s.Place,13.5,ink,true);place.TextTrimming=TextTrimming.CharacterEllipsis;words.Children.Add(place);words.Children.Add(Label(Weather.Words(s.Code),12,secondary));top.Children.Add(words);box.Children.Add(top);
   var days=new UniformGrid{Columns=Math.Max(1,s.Days.Count),Margin=new Thickness(0,8,0,0)};
   foreach(var d in s.Days){
    var cell=new StackPanel();var name=Label(d.Date.Date==DateTime.Today?"Сег":ru.TextInfo.ToTitleCase(d.Date.ToString("ddd",ru)),11,secondary,true);var g=Label(Weather.Sign(d.Code),16,ink);g.FontFamily=symbols;var t=Label(Weather.Degrees(d.High)+" "+Weather.Degrees(d.Low),10.5,ink);
    foreach(var x in new[]{name,g,t}){x.HorizontalAlignment=HorizontalAlignment.Center;cell.Children.Add(x);}days.Children.Add(cell);}
   box.Children.Add(days);return box;
  }
  // Align the visible edges of the glyphs, including narrow leading and trailing digits.
  static Rect ClockInk(TextBlock text){
   var face=new Typeface(text.FontFamily,text.FontStyle,text.FontWeight,text.FontStretch);
   var fmt=new FormattedText(text.Text,ru,FlowDirection.LeftToRight,face,text.FontSize,text.Foreground,VisualTreeHelper.GetDpi(text).PixelsPerDip);
   return fmt.BuildGeometry(new Point(-fmt.Width/2,0)).Bounds;
  }
  public void SetClock(DateTime now){
   string value=now.ToString(opt.ClockSeconds?"HH:mm:ss":"HH:mm",ru),day=now.ToString("ddd, d MMM",ru).TrimEnd('.');
   if(time.Text==value&&date.Text==day)return;
   time.Text=value;date.Text=day;
   if(opt.HideDate||opt.ClockSeconds){time.FontSize=opt.ClockSeconds?opt.HideDate?19:17.5:25;time.RenderTransform=Transform.Identity;return;}
   var target=ClockInk(date);
   time.FontSize=Math.Max(19,Math.Min(23,target.Width/2.42));
   var digits=ClockInk(time);
   if(digits.Width<=0||target.Width<=0)return;
   double sx=target.Width/digits.Width;
   time.RenderTransform=new MatrixTransform(sx,0,0,1,target.X-sx*digits.X,0);
  }
  public void Tick(){
   SetClock(DateTime.Now);
   try{uint pid;int id=(int)(GetKeyboardLayout(GetWindowThreadProcessId(GetForegroundWindow(),out pid)).ToInt64()&65535);string code=CultureInfo.GetCultureInfo(id).TwoLetterISOLanguageName.ToUpperInvariant();if(lang.Text!=code)lang.Text=code;}catch{lang.Text="—";}
   string link=opt.NetSpeed?NetMeter.Text():Online()?"\uE839":"\uE774";if(net.Text!=link)net.Text=link;
  }
  // A timer may still come once after the window has gone.
  bool gone;
  public void UpdateVisibility(Luna host,double x,double y){
   if(gone)return;
   bool near=x>=PlateLeft-8&&x<=Left+Width&&y>=Top&&y<=Top+Height+opt.Inset;
   bool hide=host.full||((opt.Hide==2||opt.Hide==1&&host.covered)&&studio==null&&!near&&!open);
   if(host.full&&open)ClosePanels();
   if(hide==away)return;away=hide;int turn=++turns;double from=Shift,to=hide?Height:0;if(!hide)Show();
   // Slides out of the screen and back together with its glass.
   Run(hide?200:270,p=>{if(turn!=turns||gone)return;Shift=from+(to-from)*(hide?p*p:Soft(p));var e=Content as FrameworkElement;if(e!=null)e.RenderTransform=new TranslateTransform(0,Shift);host.UpdateGlass();},()=>{if(turn==turns&&away&&!gone){Hide();host.UpdateGlass();}});
  }
 }
}

using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Screen=System.Windows.Forms.Screen;

// Picture of a part of the screen, with its text on request, and a colour picker on the same still picture.
partial class Luna{
 static class Snip{
  public const int Area=0,OneWindow=1,Whole=2,Colour=3;
  public static int Mode;public static List<Overlay> Open;static Action<Color> chosen;static bool waiting;
  public static List<RectI> Frames=new List<RectI>();
  public static BitmapSource Grab(System.Drawing.Rectangle r){
   using(var b=new System.Drawing.Bitmap(r.Width,r.Height,System.Drawing.Imaging.PixelFormat.Format32bppRgb)){
    using(var g=System.Drawing.Graphics.FromImage(b))g.CopyFromScreen(r.X,r.Y,0,0,r.Size,System.Drawing.CopyPixelOperation.SourceCopy);
    var d=b.LockBits(new System.Drawing.Rectangle(0,0,r.Width,r.Height),System.Drawing.Imaging.ImageLockMode.ReadOnly,b.PixelFormat);
    try{var s=BitmapSource.Create(r.Width,r.Height,96,96,PixelFormats.Bgr32,null,d.Scan0,d.Stride*r.Height,d.Stride);s.Freeze();return s;}finally{b.UnlockBits(d);}}}
  // Panels of the dock go first, so they are not in the picture.
  public static void Start(int mode,Action<Color> done=null){
   if(Open!=null||waiting)return;Mode=mode;chosen=done;waiting=true;foreach(var b in bars){if(b.status!=null)b.status.Dismiss();b.CloseFolder();b.ClosePeek();if(b.island!=null)b.island.Leave();}if(card!=null)card.Leave();
   var t=new DispatcherTimer(DispatcherPriority.Normal){Interval=TimeSpan.FromMilliseconds(Moves?230:60)};t.Tick+=delegate{t.Stop();waiting=false;try{Show();}catch(Exception ex){Cancel();Log.Write("picture of the screen failed: "+ex.GetType().Name);}};t.Start();}
  static void Show(){
   dirty=true;Sample();Frames.Clear();foreach(var h in order){if(h==IntPtr.Zero)break;RectI r;if(!IsIconic(h)&&(GetExtendedFrame(h,9,out r,16)==0||GetWindowRect(h,out r)))Frames.Add(r);}
   var shots=Screen.AllScreens.Select(s=>new{s.Bounds,Picture=Grab(s.Bounds)}).ToList();Open=shots.Select(s=>new Overlay(s.Bounds,s.Picture)).ToList();
   foreach(var o in Open)o.Show();var at=System.Windows.Forms.Cursor.Position;var under=Open.FirstOrDefault(o=>o.Area.Contains(at))??Open[0];under.Activate();under.Look();}
  public static void Cancel(){var all=Open;Open=null;chosen=null;if(all==null)return;foreach(var o in all){o.Close();o.Empty();}Tidy();}
  // Pictures live outside the memory that .NET counts, so it would keep them for long. They are given back at the next quiet moment.
  public static void Tidy(){Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle,new Action(delegate{ThreadPool.QueueUserWorkItem(delegate{GC.Collect();GC.WaitForPendingFinalizers();GC.Collect();});}));}
  public static void SetMode(int m){Mode=m;if(Open!=null)foreach(var o in Open)o.Look();}
  public static void Take(Overlay from,Int32Rect r){
   var p=from.Picture;r=Limit(r,p);if(r.Width<1||r.Height<1)return;var cut=new WriteableBitmap(new CroppedBitmap(p,r));cut.Freeze();Cancel();Deliver(cut);}
  public static Int32Rect Limit(Int32Rect r,BitmapSource p){
   int x=Math.Max(0,r.X),y=Math.Max(0,r.Y),right=Math.Min(p.PixelWidth,r.X+r.Width),bottom=Math.Min(p.PixelHeight,r.Y+r.Height);return new Int32Rect(x,y,Math.Max(0,right-x),Math.Max(0,bottom-y));}
  public static Color At(BitmapSource p,int x,int y){
   var b=new byte[4];x=Math.Max(0,Math.Min(p.PixelWidth-1,x));y=Math.Max(0,Math.Min(p.PixelHeight-1,y));p.CopyPixels(new Int32Rect(x,y,1,1),b,4,0);return Color.FromRgb(b[2],b[1],b[0]);}
  public static void Pick(Color c){
   var done=chosen;Cancel();if(done!=null){done(c);return;}
   bool ok=ToClipboard(new DataObject(DataFormats.UnicodeText,Hex(c)));var b=Here();var face=Box(15,new SolidColorBrush(c));face.BorderThickness=new Thickness(1);face.BorderBrush=Paint("#60FFFFFF");if(b!=null)b.Say("colour",face,Hex(c),ok?"Код цвета скопирован":"Буфер обмена занят",-1);}
  public static DataObject Package(BitmapSource p){
   var png=new MemoryStream();var e=new PngBitmapEncoder();e.Frames.Add(BitmapFrame.Create(p));e.Save(png);var d=new DataObject();d.SetImage(p);d.SetData("PNG",png,false);return d;}
  // Another program may hold the clipboard for a moment.
  public static bool ToClipboard(DataObject d){
   for(int i=0;i<8;i++)try{Clipboard.SetDataObject(d,true);return true;}catch(System.Runtime.InteropServices.COMException){Thread.Sleep(25);}Log.Write("clipboard is busy");return false;}
  static SnipCard card;
  static void Deliver(BitmapSource p){
   bool ok=ToClipboard(Package(p));var at=System.Windows.Forms.Cursor.Position;var b=bars.FirstOrDefault(x=>x.screen.Bounds.Contains(at))??bars.FirstOrDefault();if(b==null)return;
   if(card!=null)card.Close();card=new SnipCard(b,p,ok);card.Closed+=(o,e)=>{if(card==o)card=null;};card.Show();card.Appear();}
  public static string SaveTo(BitmapSource p,string folder){
   Directory.CreateDirectory(folder);string name=Path.Combine(folder,"Снимок "+DateTime.Now.ToString("yyyy-MM-dd HH-mm-ss")),file=name+".png";for(int n=2;File.Exists(file);n++)file=name+" ("+n+").png";
   var e=new PngBitmapEncoder();e.Frames.Add(BitmapFrame.Create(p));using(var s=new FileStream(file,FileMode.CreateNew))e.Save(s);return file;}
 }

 // One still picture for each monitor.
 sealed class Overlay:Window{
  public readonly System.Drawing.Rectangle Area;public BitmapSource Picture;readonly Image image;readonly double k;readonly Canvas root=new Canvas();
  readonly System.Windows.Shapes.Path dim=new System.Windows.Shapes.Path{Fill=Paint("#8C0B0C12"),IsHitTestVisible=false};readonly System.Windows.Shapes.Rectangle line;readonly Border size,glass,bar;readonly TextBlock sizeText,code;readonly System.Windows.Shapes.Ellipse drop;readonly Border zoom;readonly ImageBrush look;
  Point from;bool drawing;public Rect Chosen=Rect.Empty;
  public Overlay(System.Drawing.Rectangle area,BitmapSource picture){
   Area=area;Picture=picture;k=bars.Count>0?bars[0].scale:1;
   Title="Luna Dock · Снимок";WindowStyle=WindowStyle.None;ResizeMode=ResizeMode.NoResize;ShowInTaskbar=false;Topmost=true;WindowStartupLocation=WindowStartupLocation.Manual;Background=Brushes.Black;
   Left=area.X/k;Top=area.Y/k;Width=area.Width/k;Height=area.Height/k;root.Width=Width;root.Height=Height;Content=root;
   image=new Image{Source=picture,Width=Width,Height=Height,Stretch=Stretch.Fill};RenderOptions.SetBitmapScalingMode(image,k==1?BitmapScalingMode.NearestNeighbor:BitmapScalingMode.HighQuality);root.Children.Add(image);root.Children.Add(dim);
   line=new System.Windows.Shapes.Rectangle{Stroke=Paint(Accent),StrokeThickness=2,IsHitTestVisible=false,Visibility=Visibility.Hidden};root.Children.Add(line);
   sizeText=Label("",12,"#FFFFFF",true);size=Box(7,Paint("#E616171E"));size.Padding=new Thickness(8,3,8,4);size.Child=sizeText;size.IsHitTestVisible=false;size.Visibility=Visibility.Hidden;root.Children.Add(size);
   look=new ImageBrush(picture){ViewboxUnits=BrushMappingMode.Absolute,Stretch=Stretch.Fill};zoom=Box(12,look);zoom.Width=zoom.Height=121;RenderOptions.SetBitmapScalingMode(zoom,BitmapScalingMode.NearestNeighbor);
   var cell=new Border{Width=13,Height=13,BorderBrush=Brushes.White,BorderThickness=new Thickness(1.5),HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};zoom.Child=cell;
   drop=new System.Windows.Shapes.Ellipse{Width=16,Height=16,Stroke=Paint("#80FFFFFF"),StrokeThickness=1};code=Label("",13.5,"#FFFFFF",true);code.Margin=new Thickness(8,0,0,0);var foot=new StackPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(2,7,0,1)};foot.Children.Add(drop);foot.Children.Add(code);
   var stack=new StackPanel();stack.Children.Add(zoom);stack.Children.Add(foot);glass=Box(17,Paint("#F016171E"));glass.Padding=new Thickness(7);glass.Child=stack;glass.IsHitTestVisible=false;glass.Visibility=Visibility.Hidden;root.Children.Add(glass);
   bar=Tools();root.Children.Add(bar);bar.Measure(new Size(900,100));Canvas.SetLeft(bar,(Width-bar.DesiredSize.Width)/2);Canvas.SetTop(bar,24);
   if(testing)SourceInitialized+=delegate{var h=new WindowInteropHelper(this).Handle;SetLong(h,-20,GetLong(h,-20)|0x80020);SetLayeredWindowAttributes(h,0,0,2);};
   MouseMove+=delegate{Look();};MouseLeave+=delegate{if(!drawing)Hint(Rect.Empty);};
   MouseLeftButtonDown+=(o,e)=>{from=e.GetPosition(root);if(Snip.Mode==Snip.Area){drawing=true;CaptureMouse();}};
   MouseLeftButtonUp+=(o,e)=>Finish(e.GetPosition(root));MouseRightButtonUp+=delegate{Snip.Cancel();};KeyDown+=(o,e)=>{if(e.Key==Key.Escape)Snip.Cancel();};
   Deactivated+=delegate{if(Snip.Open!=null&&!testing)Dispatcher.BeginInvoke(new Action(delegate{if(Snip.Open!=null&&!Snip.Open.Any(x=>x.IsActive))Snip.Cancel();}));};
   Hint(Rect.Empty);
  }
  public void Empty(){image.Source=null;look.ImageSource=null;zoom.Background=null;root.Children.Clear();Content=null;Picture=null;}
  Border Tools(){
   var row=new StackPanel{Orientation=Orientation.Horizontal};var b=Box(17,Paint("#F01B1C24"));b.BorderBrush=Paint("#40FFFFFF");b.BorderThickness=new Thickness(1);b.Padding=new Thickness(6);b.Child=row;b.Cursor=Cursors.Arrow;
   string[] names={"Область","Окно","Экран","Цвет"},glyphs={"\uE7A8","\uE737","\uE7F4","\uEF3C"};
   for(int i=0;i<4;i++){int m=i;var line2=new StackPanel{Orientation=Orientation.Horizontal};var g=Symbol(glyphs[i],15,"#FFFFFF");g.Margin=new Thickness(0,0,7,0);line2.Children.Add(g);line2.Children.Add(Label(names[i],13,"#FFFFFF",true));
    var c=Box(12,Brushes.Transparent);c.Padding=new Thickness(12,7,13,8);c.Child=line2;c.Tag=m;c.MouseLeftButtonDown+=(o,e)=>e.Handled=true;c.MouseLeftButtonUp+=(o,e)=>{e.Handled=true;Snip.SetMode(m);};row.Children.Add(c);}
   var x=Box(12,Brushes.Transparent);x.Padding=new Thickness(11,9,11,9);x.Child=Symbol("\uE711",12,"#FFFFFF");x.MouseLeftButtonDown+=(o,e)=>e.Handled=true;x.MouseLeftButtonUp+=(o,e)=>{e.Handled=true;Snip.Cancel();};row.Children.Add(x);return b;}
  // The chosen part is clear, the rest is darker.
  void Hint(Rect r){
   Chosen=r;var all=new RectangleGeometry(new Rect(0,0,Width,Height));bool some=!r.IsEmpty&&r.Width>0&&r.Height>0;dim.Data=some?(Geometry)new CombinedGeometry(GeometryCombineMode.Exclude,all,new RectangleGeometry(r)):all;dim.Visibility=Snip.Mode==Snip.Colour?Visibility.Hidden:Visibility.Visible;
   line.Visibility=size.Visibility=some?Visibility.Visible:Visibility.Hidden;if(!some)return;Canvas.SetLeft(line,r.X-1);Canvas.SetTop(line,r.Y-1);line.Width=r.Width+2;line.Height=r.Height+2;
   var px=Pixels(r);sizeText.Text=px.Width+" × "+px.Height;Canvas.SetLeft(size,Math.Max(4,Math.Min(Width-90,r.X)));Canvas.SetTop(size,r.Y>34?r.Y-31:r.Y+8);}
  public Int32Rect Pixels(Rect r){int x=(int)Math.Round(r.X*k),y=(int)Math.Round(r.Y*k);return new Int32Rect(x,y,(int)Math.Round(r.Right*k)-x,(int)Math.Round(r.Bottom*k)-y);}
  public Rect FrameAt(Point p){
   int x=(int)(p.X*k)+Area.X,y=(int)(p.Y*k)+Area.Y;foreach(var f in Snip.Frames)if(x>=f.x&&x<f.r&&y>=f.y&&y<f.b){var r=Rect.Intersect(new Rect((f.x-Area.X)/k,(f.y-Area.Y)/k,(f.r-f.x)/k,(f.b-f.y)/k),new Rect(0,0,Width,Height));if(!r.IsEmpty)return r;}return new Rect(0,0,Width,Height);}
  public void Look(){Look(Mouse.GetPosition(root));}
  public void Look(Point p){
   bool inside=p.X>=0&&p.Y>=0&&p.X<Width&&p.Y<Height;foreach(Border c in ((StackPanel)bar.Child).Children)if(c.Tag is int)c.Background=(int)c.Tag==Snip.Mode?Paint("#38FFFFFF"):Brushes.Transparent;
   Cursor=Cursors.Cross;bar.Visibility=drawing?Visibility.Hidden:Visibility.Visible;
   if(Snip.Mode==Snip.Area)Hint(drawing?new Rect(from,new Point(Math.Max(0,Math.Min(Width,p.X)),Math.Max(0,Math.Min(Height,p.Y)))):Rect.Empty);else if(Snip.Mode==Snip.Colour||!inside)Hint(Rect.Empty);else Hint(Snip.Mode==Snip.Whole?new Rect(0,0,Width,Height):FrameAt(p));
   bool eye=Snip.Mode==Snip.Colour&&inside;glass.Visibility=eye?Visibility.Visible:Visibility.Hidden;if(!eye)return;
   int x=(int)(p.X*k),y=(int)(p.Y*k);var color=Snip.At(Picture,x,y);look.Viewbox=new Rect(x-5,y-5,11,11);drop.Fill=new SolidColorBrush(color);code.Text=Hex(color);
   Canvas.SetLeft(glass,p.X+170>Width?p.X-160:p.X+22);Canvas.SetTop(glass,p.Y+200>Height?p.Y-185:p.Y+22);}
  public void Finish(Point p){
   bool was=drawing;drawing=false;ReleaseMouseCapture();
   if(Snip.Mode==Snip.Colour){Snip.Pick(Snip.At(Picture,(int)(p.X*k),(int)(p.Y*k)));return;}
   if(Snip.Mode==Snip.Area){var r=new Rect(from,p);if(!was||r.Width<4&&r.Height<4){Look(p);return;}Snip.Take(this,Pixels(r));return;}
   Snip.Take(this,Pixels(Snip.Mode==Snip.Whole?new Rect(0,0,Width,Height):FrameAt(p)));}
#if TEST
  public void Begin(Point p){from=p;drawing=true;}
#endif
 }

 // What can be done with the picture that was just taken. It leaves by itself.
 sealed class SnipCard:Window{
  BitmapSource picture;readonly TextBlock state;readonly Border sheet;readonly StackPanel keys=new StackPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(0,9,0,0)};readonly DispatcherTimer timer=new DispatcherTimer{Interval=TimeSpan.FromSeconds(8)};bool going;
  public string State{get{return state.Text;}}
  public SnipCard(Luna host,BitmapSource p,bool copied){
   picture=p;Title="Luna Dock · Снимок готов";WindowStyle=WindowStyle.None;ResizeMode=ResizeMode.NoResize;AllowsTransparency=true;Background=Brushes.Transparent;ShowInTaskbar=false;ShowActivated=false;Topmost=true;WindowStartupLocation=WindowStartupLocation.Manual;SizeToContent=SizeToContent.WidthAndHeight;if(testing)Opacity=0;
   string ink=opt.Theme==1?"#20263B":"#FFFFFF";sheet=Status.Sheet(19);sheet.Padding=new Thickness(12);sheet.Width=300;var stack=new StackPanel();sheet.Child=stack;Content=sheet;
   var view=new Border{CornerRadius=new CornerRadius(10),Height=Math.Max(40,Math.Min(130,p.PixelHeight*276.0/Math.Max(276,p.PixelWidth))),Background=new ImageBrush(p){Stretch=p.PixelWidth<276&&p.PixelHeight<130?Stretch.None:Stretch.Uniform}};stack.Children.Add(view);
   state=Label(copied?"Снимок скопирован":"Буфер обмена занят",13,ink,true);state.TextTrimming=TextTrimming.CharacterEllipsis;state.Margin=new Thickness(2,10,0,0);stack.Children.Add(state);stack.Children.Add(keys);
   if(Reader.Ready)Key("Скопировать текст",()=>{state.Text="Читаю…";timer.Stop();Reader.Read(picture,Got);});
   Key("Сохранить",()=>{try{string file=Snip.SaveTo(picture,Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures),"Screenshots"));state.Text="Сохранено";timer.Stop();timer.Start();keys.Children.Clear();Key("Показать в папке",()=>{Run("explorer.exe","/select,\""+file+"\"");Leave();});}catch(Exception ex){state.Text="Не удалось сохранить";Log.Write("picture not saved: "+ex.GetType().Name);}});
   SourceInitialized+=delegate{((HwndSource)PresentationSource.FromVisual(this)).AddHook(host.NoFocus);};
   Loaded+=delegate{var a=host.screen.WorkingArea;Left=a.Right/host.scale-ActualWidth-16;double top=host.status!=null&&host.status.IsVisible&&host.screen.Bounds.Bottom/host.scale-host.status.Top<200?host.status.Top:a.Bottom/host.scale;Top=Math.Min(top,a.Bottom/host.scale)-ActualHeight-8;};
   MouseLeave+=delegate{timer.Stop();timer.Start();};MouseEnter+=delegate{timer.Stop();};MouseRightButtonUp+=delegate{Leave();};timer.Tick+=delegate{if(!IsMouseOver)Leave();};Closed+=delegate{timer.Stop();view.Background=null;Content=null;picture=null;Snip.Tidy();};
  }
  void Key(string text,Action a){
   var t=Label(text,12.5,opt.Theme==1?"#20263B":"#FFFFFF",true);var b=Box(10,Paint(opt.Theme==1?"#14000000":"#22FFFFFF"));b.Padding=new Thickness(11,6,11,7);b.Margin=new Thickness(0,0,7,0);b.Child=t;b.Cursor=Cursors.Hand;string quiet=opt.Theme==1?"#14000000":"#22FFFFFF",loud=opt.Theme==1?"#26000000":"#3CFFFFFF";
   b.MouseEnter+=delegate{Tone(x=>b.Background=x,b.Background,loud,120);};b.MouseLeave+=delegate{Tone(x=>b.Background=x,b.Background,quiet,160);};b.MouseLeftButtonUp+=(o,e)=>{e.Handled=true;a();};keys.Children.Add(b);}
  public void Got(string text){
   if(String.IsNullOrWhiteSpace(text))state.Text=text==null?"Не удалось прочитать":"Текста не видно";
   else state.Text=testing||Snip.ToClipboard(new DataObject(DataFormats.UnicodeText,text))?"Текст скопирован, слов: "+text.Split(new[]{' ','\r','\n'},StringSplitOptions.RemoveEmptyEntries).Length:"Буфер обмена занят";timer.Stop();timer.Start();}
  public void Appear(){timer.Start();if(!Moves)return;Scale(ScaleOf(sheet,new Point(1,1)),1,260,false,.85);sheet.BeginAnimation(OpacityProperty,To(0,1,170));}
  public void Leave(){if(going)return;going=true;timer.Stop();if(!Moves){Close();return;}Scale(ScaleOf(sheet,new Point(1,1)),.93,140);var a=To(1,0,140);a.Completed+=delegate{Close();};sheet.Opacity=0;sheet.BeginAnimation(OpacityProperty,a);}
 }
}

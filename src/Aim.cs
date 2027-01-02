using System;
using System.Linq;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Text;
using System.Windows.Threading;
using System.Runtime.InteropServices;
using Screen=System.Windows.Forms.Screen;

// An aim in the middle of a game, called and dismissed with a key. It is a small window of the dock that lies
// above and lets the mouse through. The game itself is neither read nor changed.
partial class Luna{
 static class Aim{
  [StructLayout(LayoutKind.Sequential)]struct Pair{public int x,y;}
  [StructLayout(LayoutKind.Sequential,Pack=1)]struct Blend{public byte op,flags,alpha,format;}
  [DllImport("user32.dll")]static extern bool GetClientRect(IntPtr h,out RectI r);
  [DllImport("user32.dll")]static extern IntPtr GetDC(IntPtr h);
  [DllImport("user32.dll")]static extern int ReleaseDC(IntPtr h,IntPtr dc);
  [DllImport("user32.dll")]static extern bool UpdateLayeredWindow(IntPtr h,IntPtr screen,IntPtr at,ref Pair size,IntPtr source,ref Pair from,int key,ref Blend blend,int flags);
  [DllImport("shell32.dll")]static extern int SHQueryUserNotificationState(out int state);
  [DllImport("gdi32.dll")]static extern IntPtr CreateCompatibleDC(IntPtr dc);
  [DllImport("gdi32.dll")]static extern bool DeleteDC(IntPtr dc);
  [DllImport("gdi32.dll")]static extern IntPtr SelectObject(IntPtr dc,IntPtr o);
  [DllImport("gdi32.dll")]static extern bool DeleteObject(IntPtr o);

  public const string Usual="#FF453A";
  // Everything is even, like the sides of a screen: so the middle is exact to the pixel.
  public static Bitmap Draw(int shape,Color colour,int size,double k){
   shape=Math.Max(0,Math.Min(3,shape));size=Math.Max(0,Math.Min(2,size));
   Func<double,int> even=v=>Math.Max(2,2*(int)Math.Round(v*k/2));
   int thick=even(size==2?3:2),arm=(int)Math.Round(new[]{5,7,10}[size]*k),gap=(int)Math.Round(new[]{3,4,5}[size]*k),dot=shape==2?even(new[]{4,6,8}[size]):thick,mid=gap+arm+thick+2;
   var b=new Bitmap(mid*2,mid*2,PixelFormat.Format32bppArgb);
   // Round parts are counted by the distance from the middle, which keeps all their sides the same.
   if(shape>1){
    double ring=gap+arm-thick/2.0;Func<double,double> part=v=>Math.Max(0,Math.Min(1,v+.5));
    for(int y=0;y<mid*2;y++)for(int x=0;x<mid*2;x++){
     double dx=x+.5-mid,dy=y+.5-mid,d=Math.Sqrt(dx*dx+dy*dy),far=shape==2?d-dot/2.0:Math.Abs(d-ring)-thick/2.0,ink=part(-far),all=ink+(1-ink)*part(1-far)*170/255;if(all<=0)continue;
     double own=ink/all;b.SetPixel(x,y,Color.FromArgb((int)Math.Round(all*255),(int)Math.Round(colour.R*own),(int)Math.Round(colour.G*own),(int)Math.Round(colour.B*own)));}}
   if(shape==2)return b;
   using(var g=Graphics.FromImage(b))using(var edge=new SolidBrush(Color.FromArgb(170,0,0,0)))using(var ink=new SolidBrush(colour)){
    g.CompositingMode=CompositingMode.SourceCopy;
    if(shape!=0)g.FillRectangle(edge,mid-dot/2-1,mid-dot/2-1,dot+2,dot+2);
    if(shape<2){
     var arms=new[]{new Rectangle(mid-gap-arm,mid-thick/2,arm,thick),new Rectangle(mid+gap,mid-thick/2,arm,thick),new Rectangle(mid-thick/2,mid-gap-arm,thick,arm),new Rectangle(mid-thick/2,mid+gap,thick,arm)};
     foreach(var r in arms){var o=r;o.Inflate(1,1);g.FillRectangle(edge,o);}g.FillRectangles(ink,arms);}
    if(shape!=0)g.FillRectangle(ink,mid-dot/2,mid-dot/2,dot,dot);}
   return b;}
  public static Bitmap Now(double k){var c=Parse(opt.AimColor,Usual);return Draw(opt.AimShape,Color.FromArgb(c.R,c.G,c.B),opt.AimSize,k);}

  sealed class Face:System.Windows.Forms.NativeWindow{
   int side;double drawn;public bool Seen;
   public Face(){CreateHandle(new System.Windows.Forms.CreateParams{Caption="Luna Dock · Прицел",Style=unchecked((int)0x80000000),ExStyle=0x80800A8|0x80000,Width=1,Height=1});}
   void Paint(double k){
    drawn=k;
    using(var b=Now(k)){
     side=b.Width;IntPtr screen=GetDC(IntPtr.Zero),dc=CreateCompatibleDC(screen),picture=b.GetHbitmap(Color.FromArgb(0)),old=SelectObject(dc,picture);
     try{var size=new Pair{x=side,y=side};var from=new Pair();var blend=new Blend{alpha=255,format=1};UpdateLayeredWindow(Handle,screen,IntPtr.Zero,ref size,dc,ref from,0,ref blend,2);}
     finally{SelectObject(dc,old);DeleteObject(picture);DeleteDC(dc);ReleaseDC(IntPtr.Zero,screen);}}}
   public void Forget(){drawn=0;}
   public void At(Point middle,double k,bool raise){
    if(drawn!=k)Paint(k);int x=middle.X-side/2,y=middle.Y-side/2;RectI r;
    if(Seen&&!raise&&GetWindowRect(Handle,out r)&&r.x==x&&r.y==y)return;
    SetWindowPos(Handle,new IntPtr(-1),x,y,0,0,0x51);Seen=true;}
   public void Away(){if(!Seen)return;Seen=false;SetWindowPos(Handle,IntPtr.Zero,0,0,0,0,0x97);}
   protected override void WndProc(ref System.Windows.Forms.Message m){if(m.Msg==0x84){m.Result=new IntPtr(-1);return;}base.WndProc(ref m);}
  }

  static Face face;static DispatcherTimer care;static uint game;static IntPtr last;static int lost,turns;
#if TEST
  public static Func<IntPtr> Pretend;public static bool Alone;public static IntPtr Handle{get{return face==null?IntPtr.Zero:face.Handle;}}
#endif
  public static bool On{get{return face!=null;}}public static bool Seen{get{return face!=null&&face.Seen;}}
  static IntPtr Front(){
#if TEST
   if(Pretend!=null)return Pretend();
#endif
   return GetForegroundWindow();}
  // The desktop, the taskbar and the dock itself are no game. There the aim can only be looked at.
  static uint Owner(IntPtr h){
   if(h==IntPtr.Zero)return 0;uint pid;GetWindowThreadProcessId(h,out pid);if(pid==own&&!testing)return 0;
   var cls=new StringBuilder(180);GetClassName(h,cls,180);return shellParts.Contains(cls.ToString())?0:pid;}
  // A game that has the screen to itself draws past Windows, and no other window is seen over it.
  static bool Shut(){
#if TEST
   if(testing)return Alone;
#endif
   int state;return SHQueryUserNotificationState(out state)==0&&state==3;}
  // Then the other screen says what to do, or a low sound if there is none.
  static void Tell(){
   var b=opt.Island?bars.FirstOrDefault(x=>x.IsVisible&&!x.parked&&!x.full):null;if(b==null){if(!testing)Chime(new[]{440,330});return;}
   b.Say("aim",Symbol("\uE7BA",17,opt.Theme==1?"#20263B":"#FFFFFF"),"Игра закрывает прицел","Включите в ней режим «В окне»",-1);}
  // The key answers to what is seen: an aim in front goes, one left in another window comes here.
  public static void Switch(){
   if(face!=null){Look(false);if(face.Seen){Off();return;}}
   var h=Front();game=Owner(h);last=h;lost=0;if(face==null)face=new Face();
   if(care==null){care=new DispatcherTimer(DispatcherPriority.Normal){Interval=TimeSpan.FromMilliseconds(250)};care.Tick+=delegate{Look(true);};}care.Start();Look(false);if(game!=0&&Shut())Tell();}
  public static void Off(){if(face==null)return;care.Stop();var f=face;face=null;f.Away();f.DestroyHandle();}
  public static void Restyle(){if(face==null)return;face.Forget();Look(false);}
  public static void Look(bool tick){
   if(face==null)return;var h=Front();uint pid=Owner(h);
   if(pid!=game||pid!=0&&IsIconic(h)){
    face.Away();
    // The game is over. A short wait, as some of them change their window while starting.
    if(game!=0&&tick){if(IsWindow(last))lost=0;else if(++lost>12)Off();}
    return;}
   lost=0;last=h;RectI r=new RectI();var corner=new PointI();Point middle;
   if(pid!=0&&GetClientRect(h,out r)&&r.r>0&&r.b>0&&ClientToScreen(h,ref corner))middle=new Point(corner.x+r.r/2,corner.y+r.b/2);
   else{var s=Screen.FromPoint(System.Windows.Forms.Cursor.Position).Bounds;middle=new Point(s.Left+s.Width/2,s.Top+s.Height/2);}
   // Something else may have been put above since. Once a second is enough.
   face.At(middle,Math.Max(1,Screen.FromPoint(middle).Bounds.Height/1080.0),tick&&++turns%4==0);}
 }

 sealed partial class Studio{
  void AimRows(){
   Head("Прицел для игр");
   Choices("Форма",new[]{"Крест","С точкой","Точка","Круг"},opt.AimShape,n=>{opt.AimShape=n;Aim.Restyle();});
   Choices("Размер прицела",new[]{"Мелкий","Обычный","Крупный"},opt.AimSize,n=>{opt.AimSize=n;Aim.Restyle();});
   Swatches("Цвет прицела",opt.AimColor,c=>{opt.AimColor=c;Aim.Restyle();});
   var u=UseOf(KeyAim);
   var note=Label(u.On()?ComboName(u.Combo)+" в игре показывает прицел, второе нажатие убирает. Посмотреть можно и прямо здесь. Если его не видно, выберите в настройках игры оконный режим или окно без рамки и разрешение во весь экран. На некоторых серверах и турнирах прицелы поверх игры запрещены.":"Включите сочетание «"+u.Name+"» выше, чтобы вызывать прицел в игре.",13,muted);
   note.TextWrapping=System.Windows.TextWrapping.Wrap;note.Margin=new System.Windows.Thickness(8,3,4,2);body.Children.Add(note);}
 }
}

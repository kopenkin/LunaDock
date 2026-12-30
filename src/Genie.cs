using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Threading;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Linq;
partial class Luna{
 sealed class Genie:System.Windows.Forms.NativeWindow,IDisposable{
  readonly List<IntPtr> bands=new List<IntPtr>();
  RectI frame;
  double tx,ty,tip;
  int edge,x0,y0,width,height;
  SizeI source;
  bool vertical,flip;
  public bool ready;
  public readonly bool soft;
  public Genie(IntPtr h,RectI rect,double x,double y,double radius,int side){
   try{
    soft=opt.SoftFade;edge=side;vertical=edge>=2;flip=edge==1||edge==2;frame=rect;tip=radius;
    x0=(int)Math.Floor(Math.Min(rect.x,x-radius))-2;y0=(int)Math.Floor(Math.Min(rect.y,y-radius))-2;
    width=(int)Math.Ceiling(Math.Max(rect.r,x+radius))-x0+2;height=(int)Math.Ceiling(Math.Max(rect.b,y+radius))-y0+2;
    tx=x-x0;ty=y-y0;
    if(width<32||height<32||width>12000||height>8000)return;
    CreateHandle(new System.Windows.Forms.CreateParams{Style=unchecked((int)0x80000000),ExStyle=0x82000A8,X=x0,Y=y0,Width=width,Height=height});
    int n=soft?1:Math.Max(88,Math.Min(148,(vertical?rect.r-rect.x:rect.b-rect.y)/3));
    for(int i=0;i<n;i++){
     IntPtr a;if(DwmRegisterThumbnail(Handle,h,out a)!=0)return;
     bands.Add(a);
     if(i==0){if(DwmQueryThumbnailSourceSize(a,out source)!=0||source.w<=2||source.h<=2)return;n=Math.Min(n,vertical?source.w:source.h);}
    }
    ready=true;
   }catch{ready=false;}
  }
  static double Ease(double t){t=Math.Max(0,Math.Min(1,t));return t*t*(3-2*t);}
  public void Show(double p){Draw(p);SetWindowPos(Handle,new IntPtr(-1),x0,y0,width,height,0x50);}
  // A single live DWM surface keeps the opacity and size change atomic.
  public void DrawSoft(double p){
   double amount=p*p*(2.65-1.65*p);
   double w=frame.r-frame.x,h=frame.b-frame.y;
   double cx=(frame.x+frame.r)*.5-x0,cy=(frame.y+frame.b)*.5-y0;
   double x=cx+Math.Max(-54,Math.Min(54,(tx-cx)*.06))*amount;
   double y=cy+Math.Max(-54,Math.Min(54,(ty-cy)*.06))*amount;
   double factor=1-.085*amount;
   var rect=new RectI{x=(int)Math.Round(x-w*factor*.5),r=(int)Math.Round(x+w*factor*.5),
                     y=(int)Math.Round(y-h*factor*.5),b=(int)Math.Round(y+h*factor*.5)};
   var prop=new Props{flags=13,dest=rect,opacity=(byte)Math.Round(255*(1-Ease(p))),visible=1};
   DwmUpdateThumbnailProperties(bands[0],ref prop);
  }
  public void Draw(double p){
   if(soft){DrawSoft(p);return;}
   double along=vertical?tx:ty,across=vertical?ty:tx;
   double lo=vertical?frame.x-x0:frame.y-y0,hi=vertical?frame.r-x0:frame.b-y0;
   double center=vertical?(frame.b+frame.y)*.5-y0:(frame.r+frame.x)*.5-x0;
   double half=vertical?(frame.b-frame.y)*.5:(frame.r-frame.x)*.5;
   double near=flip?lo:hi,far=flip?hi:lo;
   double leading=near+(along-near)*Ease(p/.55);
   double trailing=far+(along-far)*Ease((p-.16)/.84);
   int size=vertical?source.w:source.h,n=bands.Count;
   byte alpha=(byte)(255*(1-Ease((p-.91)/.09)));
   for(int i=0;i<n;i++){
    double f=(i+.5)/n;if(flip)f=1-f;
    double bend=Ease((p-.38*(1-Ease(f)))/.49);
    double mid=center+(across-center)*bend;
    double extent=half+(tip*.65-half)*bend;
    double a=trailing+(leading-trailing)*(flip?1-i/(double)n:i/(double)n);
    double b=trailing+(leading-trailing)*(flip?1-(i+1)/(double)n:(i+1)/(double)n);
    int t=(int)Math.Round(a),bt=(int)Math.Round(b);
    int l=(int)Math.Round(mid-extent),r=(int)Math.Round(mid+extent);
    int first=i*size/n,end=(i+1)*size/n;
    var src=vertical?new RectI{x=first,y=0,r=end,b=source.h}:new RectI{x=0,y=first,r=source.w,b=end};
    var dest=vertical?new RectI{x=t,y=l,r=bt,b=r}:new RectI{x=l,y=t,r=r,b=bt};
    var props=new Props{flags=15,visible=bt>t?1:0,opacity=alpha,src=src,dest=dest};
    if(bt<=t)props.flags=8;
    DwmUpdateThumbnailProperties(bands[i],ref props);
   }
  }
  public void FadeOut(double t){
   var props=new Props{flags=4,opacity=(byte)Math.Round(255*(1-Ease(t)))};
   foreach(var h in bands)DwmUpdateThumbnailProperties(h,ref props);
  }
  public void Dispose(){if(Handle!=IntPtr.Zero&&ready)SetWindowPos(Handle,IntPtr.Zero,0,0,0,0,0x97);foreach(var h in bands)DwmUnregisterThumbnail(h);bands.Clear();if(Handle!=IntPtr.Zero)DestroyHandle();ready=false;}
  protected override void WndProc(ref System.Windows.Forms.Message m){if(m.Msg==0x84){m.Result=new IntPtr(-1);return;}base.WndProc(ref m);}
 }
}


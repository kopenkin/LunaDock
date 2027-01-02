using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

// Icons as on a phone: every one is a full rounded square of the same size.
partial class Luna{
 static class Faces{
  static readonly ConditionalWeakTable<BitmapSource,BitmapSource>[] made={new ConditionalWeakTable<BitmapSource,BitmapSource>(),new ConditionalWeakTable<BitmapSource,BitmapSource>()};
  // Light and dark icons follow the theme or stay as chosen.
  public static bool Dark{get{return opt.Icons==2||opt.Icons==0&&opt.Theme!=1;}}
  public static LinearGradientBrush Night{get{return Fade("#3A3C47","#16171C");}}public static LinearGradientBrush Day{get{return Fade("#FFFFFF","#EBEEF5");}}
  public static BitmapSource Of(BitmapSource image){bool dark=Dark;var kept=made[dark?1:0];BitmapSource face;if(!kept.TryGetValue(image,out face)){face=Draw(image,224,dark);kept.Add(image,face);}return face;}

  static double Tint(double[] c){return Math.Max(c[0],Math.Max(c[1],c[2]))-Math.Min(c[0],Math.Min(c[1],c[2]));}
  static Brush Rim(double[] up,double[] low){return new LinearGradientBrush(Color.FromRgb((byte)up[2],(byte)up[1],(byte)up[0]),Color.FromRgb((byte)low[2],(byte)low[1],(byte)low[0]),90);}
  // Turns black into white and back. Colours stay.
  static void Turn(byte[] d,int i){
   double k=Math.Max(0,1-(Math.Max(d[i],Math.Max(d[i+1],d[i+2]))-Math.Min(d[i],Math.Min(d[i+1],d[i+2])))/60.0);for(int c=0;c<3;c++)d[i+c]=(byte)(d[i+c]+(255-2*d[i+c])*k);}
  // An icon that already is a full square or circle grows to the edges, on the colour of its own rim.
  // A free shape stands in the middle of a light or dark square. A dark icon keeps its colours for the sign:
  // white on blue becomes blue on black. Pictures with many colours stay as they are.
  public static BitmapSource Draw(BitmapSource image,int size,bool dark){
   int w=image.PixelWidth,h=image.PixelHeight;var data=new byte[w*h*4];new FormatConvertedBitmap(image,PixelFormats.Bgra32,null,0).CopyPixels(data,w*4,0);
   int l=w,t=h,r=-1,b=-1;
   for(int y=0;y<h;y++)for(int x=0;x<w;x++)if(data[(y*w+x)*4+3]>=24){l=Math.Min(l,x);r=Math.Max(r,x);t=Math.Min(t,y);b=Math.Max(b,y);}
   if(r<l){l=t=0;r=w-1;b=h-1;}
   int cw=r-l+1,ch=b-t+1;double solid=0;var rim=new List<int>();
   for(int y=t;y<=b;y++)for(int x=l;x<=r;x++){int i=(y*w+x)*4,a=data[i+3];if(a>=200)solid++;}
   // The rim: a little inside the outline, past its soft edge.
   int deep=Math.Max(1,Math.Min(cw,ch)/24);Func<int,int,bool> full=(x,y)=>data[(y*w+x)*4+3]>=200;
   for(int y=t+deep;y<=b-deep;y++){int x=l;while(x<=r&&!full(x,y))x++;x+=deep;if(x<=r&&full(x,y))rim.Add((y*w+x)*4);x=r;while(x>=l&&!full(x,y))x--;x-=deep;if(x>=l&&full(x,y))rim.Add((y*w+x)*4);}
   for(int x=l+deep;x<=r-deep;x++){int y=t;while(y<=b&&!full(x,y))y++;y+=deep;if(y<=b&&full(x,y))rim.Add((y*w+x)*4);y=b;while(y>=t&&!full(x,y))y--;y-=deep;if(y>=t&&full(x,y))rim.Add((y*w+x)*4);}
   // Its colour above and below: many icons go from one shade to another.
   double[] up=new double[4],low=new double[4];
   foreach(int i in rim){double at=(i/4/w-t)/(double)ch;var to=at<.3?up:at>.7?low:null;if(to!=null){for(int c=0;c<3;c++)to[c]+=data[i+c];to[3]++;}}
   for(int c=0;c<3;c++){up[c]/=Math.Max(1,up[3]);low[c]/=Math.Max(1,low[3]);}
   double spread=0;foreach(int i in rim){double at=Math.Max(0,Math.Min(1,((i/4/w-t)/(double)ch-.1)/.8));for(int c=0;c<3;c++)spread+=Math.Abs(data[i+c]-(up[c]+(low[c]-up[c])*at));}spread/=Math.Max(1,rim.Count);
   double cover=solid/(cw*ch);bool even=Math.Min(cw,ch)>=.92*Math.Max(cw,ch),fills=even&&(cover>.9||cover>.74&&spread<60);
   Brush back=dark?Night:Day;double part=.68;bool ring=false,changed=false;
   double shine=(up[0]+up[1]+up[2]+low[0]+low[1]+low[2])/6,tint=(Tint(up)+Tint(low))/2;
   if(fills){
    part=cover>.9?1.04:1;double[] under=new double[3];int alike=0,all=0;bool pale=shine>190&&tint<40,black=shine<70&&tint<40&&spread<60,sign=false;
    Action<int> ground=i=>{double at=Math.Max(0,Math.Min(1,((i/4/w-t)/(double)ch-.1)/.8));for(int c=0;c<3;c++)under[c]=up[c]+(low[c]-up[c])*at;};
    Func<int,double> white=i=>{double k=1;for(int c=0;c<3;c++)k=Math.Min(k,(data[i+c]-under[c])/Math.Max(1,255-under[c]));return Math.Max(0,k);};
    Func<int,double> light=i=>{double k=0;for(int c=0;c<3;c++)k=Math.Max(k,(data[i+c]-under[c])/Math.Max(1,255-under[c]));return k<.04?0:k;};
    if(black){
     // A sign on a black square of its own, or a picture that only ends in black?
     int empty=0;for(int y=t;y<=b;y++)for(int x=l;x<=r;x++){int i=(y*w+x)*4;if(data[i+3]<200)continue;all++;ground(i);if(light(i)==0)empty++;}
     black=empty>all*.3&&empty<all;}
    if(dark&&spread<60&&tint>=50){
     // Is it one white sign on one colour? Without any white it is no sign, and nothing would be left of it.
     int lit=0;
     for(int y=t;y<=b;y++)for(int x=l;x<=r;x++){int i=(y*w+x)*4;if(data[i+3]<200)continue;all++;ground(i);double k=white(i),off=0;for(int c=0;c<3;c++)off+=Math.Abs(data[i+c]-(under[c]+(255-under[c])*k));if(off<80)alike++;if(k>.5)lit++;}
     sign=alike>all*.93&&lit>all*.01;}
    if(sign){
     changed=true;double top=Math.Max(up[0],Math.Max(up[1],up[2])),bottom=Math.Max(low[0],Math.Max(low[1],low[2])),lift=Math.Max(1,Math.Min(2.2,235/Math.Max(1,(top+bottom)/2)));
     // Deep blue and violet hardly show on black.
     double seen=((up[0]+low[0])*.057+(up[1]+low[1])*.2935+(up[2]+low[2])*.1495)*lift,add=Math.Max(0,Math.Min(.4,(125-seen)/(255-seen)));
     for(int y=t;y<=b;y++)for(int x=l;x<=r;x++){int i=(y*w+x)*4;ground(i);double k=white(i);data[i+3]=(byte)(data[i+3]*k);for(int c=0;c<3;c++){double v=Math.Min(255,under[c]*lift);data[i+c]=(byte)(v+(255-v)*add);}}
    }else if(dark&&spread<60&&pale){
     // The white behind a coloured sign goes away, dark letters turn light.
     changed=true;
     for(int y=t;y<=b;y++)for(int x=l;x<=r;x++){int i=(y*w+x)*4;ground(i);double k=0;for(int c=0;c<3;c++)k=Math.Max(k,1-data[i+c]/Math.Max(1,under[c]));k=Math.Max(0,Math.Min(1,k));
      if(k>0)for(int c=0;c<3;c++)data[i+c]=(byte)Math.Max(0,Math.Min(255,(data[i+c]-under[c]*(1-k))/k));data[i+3]=(byte)(data[i+3]*k);Turn(data,i);}
    }else if(black){
     // Its black square gives way to the common one, a sign that reaches the edges becomes as large as the others.
     changed=true;int sl=w,st=h,sr=-1,sb=-1;
     // The light line around such a square belongs to the square: what is lit and begins at the outline goes, but not deeper than a line.
     var step=new int[w*h];var next=new Queue<int>();int line=Math.Max(2,Math.Min(cw,ch)/16);
     Action<int,int,int> reach=(x,y,n)=>{if(x<l||x>r||y<t||y>b||step[y*w+x]!=0)return;int i=(y*w+x)*4;if(data[i+3]>=200){ground(i);if(n>line||light(i)==0)return;n++;}step[y*w+x]=n;next.Enqueue(y*w+x);};
     for(int x=l;x<=r;x++){reach(x,t,1);reach(x,b,1);}for(int y=t;y<=b;y++){reach(l,y,1);reach(r,y,1);}
     while(next.Count>0){int q=next.Dequeue(),x=q%w,y=q/w,n=step[q];reach(x-1,y,n);reach(x+1,y,n);reach(x,y-1,n);reach(x,y+1,n);}
     for(int y=t;y<=b;y++)for(int x=l;x<=r;x++){int i=(y*w+x)*4;ground(i);double k=step[y*w+x]!=0?0:light(i);if(k>0)for(int c=0;c<3;c++)data[i+c]=(byte)Math.Max(0,Math.Min(255,under[c]+(data[i+c]-under[c])/k));
      data[i+3]=(byte)(data[i+3]*k);if(data[i+3]>=24){sl=Math.Min(sl,x);sr=Math.Max(sr,x);st=Math.Min(st,y);sb=Math.Max(sb,y);}}
     if(!dark)back=Rim(up,low);
     if(sr>=sl){part=Math.Min(.68,part*Math.Max(sr-sl+1,sb-st+1)/Math.Max(cw,ch));l=sl;t=st;cw=sr-sl+1;ch=sb-st+1;}
    }else{back=Rim(up,low);ring=cover<=.9;}
   }else{
    // A black sign on black, or a white one on white, changes sides.
    int same=0,all=0,vivid=0;for(int y=t;y<=b;y++)for(int x=l;x<=r;x++){int i=(y*w+x)*4;if(data[i+3]<200)continue;all++;double v=(data[i]+data[i+1]+data[i+2])/3.0;if(Math.Max(data[i],Math.Max(data[i+1],data[i+2]))-Math.Min(data[i],Math.Min(data[i+1],data[i+2]))>=60)vivid++;if(Math.Max(data[i],Math.Max(data[i+1],data[i+2]))-Math.Min(data[i],Math.Min(data[i+1],data[i+2]))<40&&(dark?v<110:v>200))same++;}
    if(same>all*.78&&vivid<all*.03){changed=true;for(int y=t;y<=b;y++)for(int x=l;x<=r;x++){int i=(y*w+x)*4;Turn(data,i);if(dark)for(int c=0;c<3;c++)data[i+c]=(byte)(255-(255-data[i+c])*.5);}}
   }
   if(changed)image=BitmapSource.Create(w,h,96,96,PixelFormats.Bgra32,null,data,w*4);
   var visual=new DrawingVisual();RenderOptions.SetBitmapScalingMode(visual,BitmapScalingMode.HighQuality);
   using(var d=visual.RenderOpen()){
    var all=new Rect(0,0,size,size);double round=size*.23,ratio=size*part/Math.Max(cw,ch),iw=cw*ratio,ih=ch*ratio;
    d.PushClip(new RectangleGeometry(all,round,round));d.DrawRectangle(back,null,all);
    // The soft edge of a round icon would stay visible as a ring.
    if(ring)d.PushClip(new EllipseGeometry(new Point(size/2.0,size/2.0),iw*.48,ih*.48));
    d.DrawImage(new CroppedBitmap(image,new Int32Rect(l,t,cw,ch)),new Rect((size-iw)/2,(size-ih)/2,iw,ih));if(ring)d.Pop();d.Pop();
    // A hair line keeps a white icon visible on a white panel and a dark one on a dark panel.
    double hair=size/90.0;d.DrawRoundedRectangle(null,new Pen(Paint(dark?"#30FFFFFF":"#1E000000"),hair),new Rect(hair/2,hair/2,size-hair,size-hair),round-hair/2,round-hair/2);
   }
   var target=new RenderTargetBitmap(size,size,96,96,PixelFormats.Pbgra32);target.Render(visual);
   // A plain copy: a rendered picture would hold on to the thread that made it.
   var pixels=new byte[size*size*4];target.CopyPixels(pixels,size*4,0);var face=BitmapSource.Create(size,size,96,96,PixelFormats.Pbgra32,null,pixels,size*4);face.Freeze();return face;}
 }
}

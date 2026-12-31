using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

// Icons as on a phone: every one is a full rounded square of the same size.
partial class Luna{
 static class Faces{
  static readonly ConditionalWeakTable<BitmapSource,BitmapSource> made=new ConditionalWeakTable<BitmapSource,BitmapSource>();
  public static BitmapSource Of(BitmapSource image){BitmapSource face;if(!made.TryGetValue(image,out face)){face=Draw(image,224);made.Add(image,face);}return face;}

  // An icon that already is a full square or circle grows to the edges, on the colour of its own rim.
  // A free shape stands in the middle of a white square, a white one in the middle of a dark square.
  public static BitmapSource Draw(BitmapSource image,int size){
   int w=image.PixelWidth,h=image.PixelHeight;var data=new byte[w*h*4];new FormatConvertedBitmap(image,PixelFormats.Bgra32,null,0).CopyPixels(data,w*4,0);
   int l=w,t=h,r=-1,b=-1;
   for(int y=0;y<h;y++)for(int x=0;x<w;x++)if(data[(y*w+x)*4+3]>=24){l=Math.Min(l,x);r=Math.Max(r,x);t=Math.Min(t,y);b=Math.Max(b,y);}
   if(r<l){l=t=0;r=w-1;b=h-1;}
   int cw=r-l+1,ch=b-t+1;double solid=0,light=0,weight=0;var rim=new List<int>();
   for(int y=t;y<=b;y++)for(int x=l;x<=r;x++){int i=(y*w+x)*4,a=data[i+3];if(a>=200)solid++;light+=(data[i]*.114+data[i+1]*.587+data[i+2]*.299)*a;weight+=255.0*a;}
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
   Brush back;double part;
   if(fills){back=new LinearGradientBrush(Color.FromRgb((byte)up[2],(byte)up[1],(byte)up[0]),Color.FromRgb((byte)low[2],(byte)low[1],(byte)low[0]),90);part=cover>.9?1.04:1;}
   else{back=weight>0&&light/weight>.82?Fade("#454B62","#1F2231"):Fade("#FFFFFF","#EBEEF5");part=.68;}
   var visual=new DrawingVisual();RenderOptions.SetBitmapScalingMode(visual,BitmapScalingMode.HighQuality);
   using(var d=visual.RenderOpen()){
    var all=new Rect(0,0,size,size);double round=size*.23,ratio=size*part/Math.Max(cw,ch),iw=cw*ratio,ih=ch*ratio;
    d.PushClip(new RectangleGeometry(all,round,round));d.DrawRectangle(back,null,all);
    // The soft edge of a round icon would stay visible as a ring.
    if(fills&&cover<=.9)d.PushClip(new EllipseGeometry(new Point(size/2.0,size/2.0),iw*.48,ih*.48));
    d.DrawImage(new CroppedBitmap(image,new Int32Rect(l,t,cw,ch)),new Rect((size-iw)/2,(size-ih)/2,iw,ih));if(fills&&cover<=.9)d.Pop();d.Pop();
    // A hair line keeps a white icon visible on a white panel.
    double hair=size/90.0;d.DrawRoundedRectangle(null,new Pen(Paint("#1E000000"),hair),new Rect(hair/2,hair/2,size-hair,size-hair),round-hair/2,round-hair/2);
   }
   var target=new RenderTargetBitmap(size,size,96,96,PixelFormats.Pbgra32);target.Render(visual);
   // A plain copy: a rendered picture would hold on to the thread that made it.
   var pixels=new byte[size*size*4];target.CopyPixels(pixels,size*4,0);var face=BitmapSource.Create(size,size,96,96,PixelFormats.Pbgra32,null,pixels,size*4);face.Freeze();return face;}
 }
}

using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;

// Snow on the dock. The caps are still pictures; flakes fall for a few seconds when the pointer comes.
partial class Luna{
 static bool Holidays(DateTime d){return d.Month==12&&d.Day>=15||d.Month==1&&d.Day<=14;}
 static bool Snowing{get{return opt.Snow==2||opt.Snow==1&&Holidays(DateTime.Today);}}
 static FrameworkElement SnowCap(int seed,double width){
  var r=new Random(seed);var g=new StreamGeometry();
  using(var c=g.Open()){
   double w=Math.Max(30,width),x=0;c.BeginFigure(new Point(0,7),true,true);
   // Soft hills above, drips of different length below.
   while(x<w){double s=Math.Min(w-x,16+r.NextDouble()*26);c.QuadraticBezierTo(new Point(x+s/2,-2+r.NextDouble()*5),new Point(x+s,x+s>=w?7:3+r.NextDouble()*2),true,true);x+=s;}
   while(x>0){double s=Math.Min(x,9+r.NextDouble()*17),deep=r.NextDouble();c.QuadraticBezierTo(new Point(x-s/2,9+deep*deep*11),new Point(x-s,x-s<=0?7:8),true,true);x-=s;}
  }
  g.Freeze();
  return new Path{Data=g,Fill=Fade("#FFFFFF","#D3E3FB"),Stretch=Stretch.Fill,IsHitTestVisible=false,Opacity=.96};}
 DateTime snowed;
 void Flakes(){
  if(!Snowing||vertical||reverse||panels.Count==0||!SystemParameters.ClientAreaAnimation||(DateTime.UtcNow-snowed).TotalSeconds<6)return;snowed=DateTime.UtcNow;
  var r=new Random();double from=Canvas.GetLeft(panels[0]),to=Canvas.GetLeft(panels.Last())+panels.Last().Width,ground=edge-1;
  for(int i=0;i<26;i++){
   double size=1.8+r.NextDouble()*2.6,x=from+r.NextDouble()*(to-from);var f=new Ellipse{Width=size,Height=size,Fill=Brushes.White,Opacity=0,IsHitTestVisible=false};Canvas.SetLeft(f,x);Canvas.SetTop(f,0);canvas.Children.Add(f);
   var begin=TimeSpan.FromMilliseconds(r.Next(2200));var time=TimeSpan.FromMilliseconds(1100+r.Next(1100));
   var fall=new DoubleAnimation(-size,ground-size,time){BeginTime=begin};var side=new DoubleAnimation(x,x+r.Next(-14,15),time){BeginTime=begin,EasingFunction=new SineEase()};
   var see=new DoubleAnimationUsingKeyFrames{BeginTime=begin,Duration=time,FillBehavior=FillBehavior.Stop};see.KeyFrames.Add(new LinearDoubleKeyFrame(.9,KeyTime.FromPercent(.15)));see.KeyFrames.Add(new LinearDoubleKeyFrame(.9,KeyTime.FromPercent(.85)));see.KeyFrames.Add(new LinearDoubleKeyFrame(0,KeyTime.FromPercent(1)));
   var flake=f;see.Completed+=delegate{canvas.Children.Remove(flake);};
   f.BeginAnimation(Canvas.TopProperty,fall);f.BeginAnimation(Canvas.LeftProperty,side);f.BeginAnimation(OpacityProperty,see);
  }
 }
}

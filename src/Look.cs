using System;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Collections.Generic;

// Every colour of the dock in one place: themes, a colour of one's own and the accent.
partial class Luna{
 static Color Parse(string text,string fallback){try{return (Color)ColorConverter.ConvertFromString(text);}catch{return (Color)ColorConverter.ConvertFromString(fallback);}}
 static Color Mix(Color a,Color b,double t){return Color.FromRgb((byte)(a.R+(b.R-a.R)*t),(byte)(a.G+(b.G-a.G)*t),(byte)(a.B+(b.B-a.B)*t));}
 static string Hex(Color c){return "#"+c.R.ToString("X2")+c.G.ToString("X2")+c.B.ToString("X2");}
 static double Light(Color c){return (c.R*.299+c.G*.587+c.B*.114)/255;}
 static readonly Color Night=Color.FromRgb(16,17,24);
 static bool Tinted{get{return opt.Auto==2;}}
 static Color Tint{get{return Parse(opt.Tint,"#2B3A55");}}
 // The colour of panels, menus and thumbnails.
 static string Back(string light,string lilac,string dark){
  if(!Tinted)return opt.Theme==1?light:opt.Theme==2?lilac:dark;
  return Hex(opt.Theme==1?Mix(Tint,Colors.White,.68):Mix(Tint,Night,.45));}
 static LinearGradientBrush PlateFade(){
  if(Tinted)return Fade(Hex(Mix(Tint,Colors.White,opt.Theme==1?.45:.14)),Hex(Mix(Tint,opt.Theme==1?Colors.White:Night,opt.Theme==1?.12:.4)));
  return opt.Theme==1?Fade("#FFFFFF","#DDE4F1"):opt.Theme==2?Fade("#605591","#2C2252"):Fade("#454954","#1E2029");}
 static LinearGradientBrush TileFade(){
  if(Tinted)return opt.Theme==1?Fade("#FFFFFF",Hex(Mix(Tint,Colors.White,.7))):Fade(Hex(Mix(Tint,Colors.White,.3)),Hex(Mix(Tint,Night,.2)));
  return opt.Theme==1?Fade("#FFFFFF","#E0E6F0"):opt.Theme==2?Fade("#9886D6","#5B4897"):Fade("#606674","#313540");}

 static Color? Chosen(){
  switch(opt.Accent){case 1:return WindowsAccent();case 2:return Media.Now.Active?Media.Now.Tone:null;case 3:return Parse(opt.AccentColor,"#AC98FF");default:return null;}}
 // A colour that would disappear on the panel is made lighter or darker.
 static string Accent{get{
  var c=Chosen();bool light=opt.Theme==1;if(c==null)return light?"#7B5CF0":"#AC98FF";var v=c.Value;
  for(int i=0;i<8&&(light?Light(v)>.56:Light(v)<.42);i++)v=Mix(v,light?Colors.Black:Colors.White,.14);return Hex(v);}}
 static string OnAccent{get{return Light(Parse(Accent,"#AC98FF"))>.55?"#1D1539":"#FFFFFF";}}
 static object Setting(string key,string name){try{using(var k=Microsoft.Win32.Registry.CurrentUser.OpenSubKey(key))return k==null?null:k.GetValue(name);}catch{return null;}}
 static Color? WindowsAccent(){
  var v=Setting(@"Software\Microsoft\Windows\DWM","AccentColor");if(!(v is int))return null;int c=(int)v;return Color.FromRgb((byte)c,(byte)(c>>8),(byte)(c>>16));}
 static bool WindowsLight(){return (1).Equals(Setting(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize","SystemUsesLightTheme"));}
 // The liveliest colour of a cover. Grey pictures give none.
 static Color? ToneOf(BitmapSource art){
  if(art==null)return null;
  try{
   var small=new FormatConvertedBitmap(new TransformedBitmap(art,new ScaleTransform(24.0/art.PixelWidth,24.0/art.PixelHeight)),PixelFormats.Bgra32,null,0);int w=small.PixelWidth,h=small.PixelHeight;var b=new byte[w*h*4];small.CopyPixels(b,w*4,0);
   var sum=new double[12,4];
   for(int i=0;i<b.Length;i+=4){
    double r=b[i+2],g=b[i+1],l=b[i],max=Math.Max(r,Math.Max(g,l)),min=Math.Min(r,Math.Min(g,l)),d=max-min;if(max<50||d<28)continue;
    double hue=max==r?(g-l)/d:max==g?2+(l-r)/d:4+(r-g)/d;if(hue<0)hue+=6;int k=(int)(hue*2)%12;double weight=d/max*d;
    sum[k,0]+=weight;sum[k,1]+=r*weight;sum[k,2]+=g*weight;sum[k,3]+=l*weight;}
   int best=0;for(int k=1;k<12;k++)if(sum[k,0]>sum[best,0])best=k;double s=sum[best,0];if(s<400)return null;
   return Color.FromRgb((byte)(sum[best,1]/s),(byte)(sum[best,2]/s),(byte)(sum[best,3]/s));
  }catch{return null;}}

 // Follows the theme and the accent of Windows, and the cover of the track.
 static string seenLook;static DateTime lookChecked;
 static void WatchLook(){
  if((DateTime.UtcNow-lookChecked).TotalSeconds<2)return;lookChecked=DateTime.UtcNow;FollowTheme();
  string now=opt.Theme+Accent;if(seenLook==null)seenLook=now;if(now==seenLook)return;bool theme=now[0]!=seenLook[0];seenLook=now;
  if(theme)Refresh(true);else foreach(var b in bars)b.Check();
 }
 static bool FollowTheme(){
  int want=opt.Auto==1?(WindowsLight()?1:0):opt.Auto==2?(Light(Tint)>.6?1:0):opt.Theme;if(want==opt.Theme)return false;opt.Theme=want;return true;}

 static double Pace{get{return new[]{.6,1,1.8,60}[Math.Max(0,Math.Min(3,opt.Speed))];}}
 static TimeSpan Time(double ms){Keep(ms/Pace);return TimeSpan.FromMilliseconds(Math.Max(1,ms/Pace));}

 // ---- ready styles. They change the look only: size, place and behaviour stay.
 sealed class Ready{public string Name;public Action<Options> Apply;}
 static void Plain(Options o){o.Auto=0;o.Theme=0;o.Opacity=87;o.Round=65;o.Shade=29;o.Tiles=0;o.Icons=0;o.Mark=0;o.ActiveAccent=false;o.Accent=0;o.Acrylic=true;o.Gap=11;o.Split=false;}
 static readonly Ready[] Styles={
  new Ready{Name="Луна",Apply=Plain},
  new Ready{Name="Стекло",Apply=o=>{Plain(o);o.Opacity=20;o.Round=80;o.Shade=15;o.Mark=1;o.ActiveAccent=true;}},
  new Ready{Name="Минимализм",Apply=o=>{Plain(o);o.Auto=1;o.Theme=WindowsLight()?1:0;o.Opacity=100;o.Acrylic=false;o.Round=40;o.Shade=0;o.Tiles=1;o.Mark=1;o.Gap=9;}},
  new Ready{Name="Неон",Apply=o=>{Plain(o);o.Auto=2;o.Tint="#1B1030";o.Opacity=80;o.Shade=60;o.Tiles=1;o.Mark=2;o.Accent=3;o.AccentColor="#FF4FD8";o.ActiveAccent=true;}},
  new Ready{Name="Mac",Apply=o=>{Plain(o);o.Theme=1;o.Opacity=35;o.Round=62;o.Shade=20;o.Tiles=1;o.Mark=1;o.Accent=3;o.AccentColor="#0A84FF";o.Gap=8;}}};
 static readonly string[] LookFields={"Auto","Theme","Tint","Opacity","Round","Shade","Tiles","Icons","Mark","ActiveAccent","Accent","AccentColor","Acrylic","Gap","Split"};
 static void CopyLook(Options from,Options to){foreach(string f in LookFields){var i=typeof(Options).GetField(f);i.SetValue(to,i.GetValue(from));}}
 static bool SameLook(Options a,Options b){
  return LookFields.All(f=>{var i=typeof(Options).GetField(f);
   // Colours that are not in use do not count.
   if(f=="Tint"&&a.Auto!=2&&b.Auto!=2||f=="AccentColor"&&a.Accent!=3&&b.Accent!=3)return true;return Equals(i.GetValue(a),i.GetValue(b));});}
 static Options Styled(Ready s){var o=new Options();CopyLook(opt,o);s.Apply(o);return o;}
 static string MineFolder{get{return Paths.Data+@"MyLook\";}}
 static bool HasMine{get{return System.IO.File.Exists(MineFolder+"style.xml");}}
 // The look made by hand is put aside before the first ready style, not lost.
 static void Wear(Ready s){
  if(!Styles.Any(x=>SameLook(Styled(x),opt))){System.IO.Directory.CreateDirectory(MineFolder);opt.Store(MineFolder);}
  s.Apply(opt);}
 static void WearMine(){if(HasMine)CopyLook(Options.Load(MineFolder),opt);}
}

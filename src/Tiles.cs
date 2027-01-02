using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Interop;
using System.Runtime.InteropServices;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using Path=System.IO.Path;

partial class Luna {
 static SolidColorBrush Paint(string hex){return (SolidColorBrush)new BrushConverter().ConvertFromString(hex);}
 static LinearGradientBrush Fade(string a,string b){return new LinearGradientBrush(Paint(a).Color,Paint(b).Color,90);}
 static Border Box(double radius,Brush color){return new Border{CornerRadius=new CornerRadius(radius),Background=color};}
 static TextBlock Label(string text,double size,string color,bool bold=false){
 return new TextBlock{Text=text,FontSize=size,Foreground=Paint(color),VerticalAlignment=VerticalAlignment.Center,FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal};}
 static System.Windows.Shapes.Path Shape(string data,Brush fill){
 return new System.Windows.Shapes.Path{Data=Geometry.Parse(data),Fill=fill};}
 static void At(Canvas c,UIElement e,double x,double y){c.Children.Add(e);Canvas.SetLeft(e,x);Canvas.SetTop(e,y);}
 static System.Windows.Media.Effects.DropShadowEffect Shadow(double blur,double depth,double opacity){
 return new System.Windows.Media.Effects.DropShadowEffect{BlurRadius=blur,ShadowDepth=depth,Opacity=opacity,Direction=270};}
 [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern uint PrivateExtractIcons(string file,int index,int x,int y,IntPtr[] handles,uint[] ids,uint count,uint flags);
 static Dictionary<string,BitmapSource> cache=new Dictionary<string,BitmapSource>();
 static string Resolve(string path,out int index,out string exe){
 index=0;exe=path;
 if(path.EndsWith(".lnk",StringComparison.OrdinalIgnoreCase)){
 dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
 dynamic link=shell.CreateShortcut(path);
 exe=Environment.ExpandEnvironmentVariables((string)link.TargetPath);
 string loc=(string)link.IconLocation;
 int comma=loc.LastIndexOf(',');
 if(comma>0){
 string icon=Environment.ExpandEnvironmentVariables(loc.Substring(0,comma).Trim('"'));
 if(File.Exists(icon)){int.TryParse(loc.Substring(comma+1),out index);return icon;}
 }
 return exe;
 }
 return path;
 }
 static BitmapSource Extract(string path,int index){
 if(!File.Exists(path)||path.StartsWith(@"\\")||!new[]{".dll",".exe",".ico",".icl"}.Contains(Path.GetExtension(path).ToLowerInvariant()))return null;
 IntPtr[] h=new IntPtr[1];
 try{
 PrivateExtractIcons(path,index,128,128,h,new uint[1],1,0);
 if(h[0]==IntPtr.Zero)return null;
 var src=new FormatConvertedBitmap(Imaging.CreateBitmapSourceFromHIcon(h[0],Int32Rect.Empty,BitmapSizeOptions.FromEmptyOptions()),PixelFormats.Bgra32,null,0);
 int w=src.PixelWidth,l=w,t=src.PixelHeight,r=0,b=0;
 byte[] bytes=new byte[w*src.PixelHeight*4];src.CopyPixels(bytes,w*4,0);
 for(int y=0;y<src.PixelHeight;y++)for(int x=0;x<w;x++){
 if(bytes[(y*w+x)*4+3]<24)continue;
 l=Math.Min(x,l);t=Math.Min(t,y);r=Math.Max(x,r);b=Math.Max(y,b);}
 if(r<=l||b<=t)return null;
 var crop=new CroppedBitmap(src,new Int32Rect(l,t,r-l+1,b-t+1));crop.Freeze();return crop;
 }finally{if(h[0]!=IntPtr.Zero)DestroyIcon(h[0]);}
 }
 static BitmapSource Art(string[] p){
 string key=p[2];BitmapSource src;
 if(cache.TryGetValue(key,out src))return src;
 try{if(key.StartsWith(@"Icons\",StringComparison.OrdinalIgnoreCase)&&key.EndsWith(".png")){
 var png=new BitmapImage();png.BeginInit();png.CacheOption=BitmapCacheOption.OnLoad;png.UriSource=new Uri(Path.Combine(root,key));png.EndInit();png.Freeze();cache[key]=png;return png;}
 int n;string exe;string icon=Profile.CurrentPackagePath(Resolve(key,out n,out exe));
 src=Extract(icon,n)??Extract(exe,0);
 }catch(Exception ex){Log.Write("icon not read: "+ex.GetType().Name);}
 if(src!=null)Profile.KeepIcon(key,src);else src=Profile.KeptIcon(key);
 cache[key]=src;return src;
 }
 static bool IsFolder(string[] p){return p[1].EndsWith(@"\explorer.exe",StringComparison.OrdinalIgnoreCase)||Directory.Exists(p[1]);}
 static FrameworkElement Tile(string[] p,double size,bool interactive=false,bool highlight=false){
 if(IsGap(p))return GapTile(p,size);
 string app=p[3].ToLowerInvariant();bool folder=IsFolder(p)||IsApps(p);
 var pack=Packs.Of(p);var own=pack??OwnIcons.Of(p);bool plain=opt.Tiles==1&&!IsGroup(p),phone=opt.Tiles==2&&!IsGroup(p);
 // The drawn pictures of the phone look stand on white or black and have the colours of the light theme.
 bool day=opt.Theme==1,light=day||phone,lilac=opt.Theme==2,night=phone&&Faces.Dark;
 double pad=11;
 switch(app){
 case "brave":case "msedge":case "calculatorapp":case "chatgpt":pad=10;break;
 case "discord":case "steam":case "telegram":case "claude":case "windowsterminal":pad=8;break;
 case "code":case "peace":pad=13;break;
 }
 var art=new Canvas{Width=100,Height=100};
 if(plain)pad=own!=null?2:Math.Max(1,pad-8);else if(phone&&pack!=null)pad=15;
 if(!plain){var tile=Box(23,!phone?TileFade():night?Faces.Night:p==StartTile?Fade("#38BDFF","#0A6CF0"):IsBin(p)&&pack==null?Fade("#9AA2B6","#5D6579"):Faces.Day);tile.Width=tile.Height=100;At(art,tile,0,0);}
 // The pictures of a set have their final colours and are not adapted to the tile.
 if(phone&&pack==null&&(own!=null||p!=StartTile&&!IsBin(p)&&!IsShelf(p)&&!folder&&Art(p)!=null)){
 var img=new Image{Source=Faces.Of(own??Art(p)),Width=100,Height=100};RenderOptions.SetBitmapScalingMode(img,BitmapScalingMode.HighQuality);At(art,img,0,0);
 }else if(own!=null){
 var img=new Image{Source=own,Width=100-2*pad,Height=100-2*pad,Stretch=Stretch.Uniform};RenderOptions.SetBitmapScalingMode(img,BitmapScalingMode.HighQuality);At(art,img,pad,pad);
 }else if(p==StartTile){
 var panes=night?Fade("#7CDDFF","#2DADFF"):phone?Paint("#FFFFFF"):(Brush)(light?Fade("#22A6FF","#0067DB"):lilac?Fade("#FFFFFF","#E8EEFF"):Fade("#7CDDFF","#2DADFF"));
 At(art,Shape("M19,19 H47 V47 H19 Z M53,19 H81 V47 H53 Z M19,53 H47 V81 H19 Z M53,53 H81 V81 H53 Z",panes),0,0);
 }else if(IsBin(p)){
 DrawBin(art);
 }else if(IsShelf(p)){
 Shelf.Draw(art);
 }else if(IsGroup(p)){
 DrawGroup(art,p);
 }else if(folder){
 At(art,Shape("M 13,31 Q13,25 20,25 L39,25 C44,25 45,32 51,32 L80,32 Q87,32 87,39 L87,71 Q87,78 80,78 L20,78 Q13,78 13,71 Z",light?Fade("#70C9FF","#1479D4"):Fade("#FFFFFF",lilac?"#D2C6FF":"#BEE6FF")),0,0);
 At(art,Shape("M 13,44 Q13,39 19,39 L81,39 Q87,39 87,44 L87,72 Q87,78 80,78 H20 Q13,78 13,72 Z",light?Fade("#57B8FF","#1B81E0"):Fade("#FFFFFF",lilac?"#E3DBFF":"#C8EDFF")),0,0);
 if(IsApps(p))DrawApps(art);
 else if(Directory.Exists(p[1])&&p[1].EndsWith("Downloads",StringComparison.OrdinalIgnoreCase))
 At(art,Shape("M47,45 H53 V60 L61,52 L65,56 L50,71 L35,56 L39,52 L47,60 Z",Paint(light?"#FFFFFF":lilac?"#6945AC":"#1785E9")),0,0);
 }else{
 var src=Art(p);
 if(src!=null){
 var img=new Image{Source=src,Width=100-2*pad,Height=100-2*pad,Stretch=Stretch.Uniform};
 RenderOptions.SetBitmapScalingMode(img,BitmapScalingMode.HighQuality);
 if(app=="chatgpt"&&!light){
 var mark=Box(0,Brushes.White);mark.Width=mark.Height=100-2*pad;mark.OpacityMask=new ImageBrush(src){Stretch=Stretch.Uniform};At(art,mark,pad,pad);
 }else At(art,img,pad,pad);
 }else{
 var initial=Label(p[0].Length>0?p[0].Substring(0,1).ToUpper():"•",52,light&&!night?"#333960":"#FFFFFF",true);initial.Width=100;initial.TextAlignment=TextAlignment.Center;At(art,initial,0,12);}
 }
 // Without a plate the drawn pictures fill its place.
 if(plain&&own==null&&(p==StartTile||IsBin(p)||IsShelf(p)||folder))art.RenderTransform=new ScaleTransform(p==StartTile?1.32:1.16,p==StartTile?1.32:1.16,50,50);
 if(!plain){var line=Box(23,null);line.Width=line.Height=100;line.BorderBrush=phone?(Brush)Paint(night?"#30FFFFFF":"#1E000000"):day?Fade("#FFFFFF","#400C1D40"):Fade("#92FFFFFF","#29FFFFFF");line.BorderThickness=new Thickness(phone?1.1:1.7);At(art,line,0,0);
 art.Clip=new RectangleGeometry(new Rect(0,0,100,100),23,23);}
 UIElement body=art;ScaleTransform press=null;
 if(interactive){press=new ScaleTransform(1,1,50,50);var stage=new Canvas{Width=100,Height=100,RenderTransform=press};stage.Children.Add(art);body=stage;}
 var view=new Viewbox{Width=size,Height=size,Child=body,Stretch=Stretch.Uniform,Tag=press};
 if(p==StartTile)System.Windows.Automation.AutomationProperties.SetName(view,"Пуск");
 if(interactive||highlight){
 var edge=Box(23,Paint(day?"#164580FF":"#24FFFFFF"));
 edge.Height=edge.Width=100;edge.BorderThickness=new Thickness(4);
 edge.BorderBrush=Paint(day?"#3364D9":"#FFFFFF");edge.IsHitTestVisible=false;
 edge.Opacity=highlight?1:0;if(!plain)At(art,edge,0,0);
 var glow=Shadow(12,0,highlight?.88:0);glow.Color=Paint(day?"#2857DE":lilac?"#D3B7FF":"#C1E5FF").Color;
 Action<bool> hover=on=>{
 if(on)view.Effect=glow;
 var fade=new System.Windows.Media.Animation.DoubleAnimation(on?1:0,Time(on?95:135));
 var halo=new System.Windows.Media.Animation.DoubleAnimation(on?.9:0,Time(on?95:135));
 if(!on)halo.Completed+=delegate{if(!view.IsMouseOver)view.Effect=null;};
 edge.BeginAnimation(OpacityProperty,fade);glow.BeginAnimation(System.Windows.Media.Effects.DropShadowEffect.OpacityProperty,halo);
 };
 if(highlight)view.Effect=glow;
 if(interactive){
 view.MouseEnter+=delegate{hover(true);if(!opt.Magnify)Lift(view,1.07,170);};view.MouseLeave+=delegate{hover(false);Lift(view,1,200);};
 view.PreviewMouseLeftButtonDown+=delegate{Lift(view,.88,80);};view.PreviewMouseLeftButtonUp+=delegate{Lift(view,view.IsMouseOver&&!opt.Magnify?1.07:1,280,true);};}
 }
 return view;
 }
 static Border Plate(double height){
 var brush=PlateFade();
 brush.Opacity=opt.Opacity/100.0;
 var b=Box(height*opt.Round/200.0,brush);b.Height=height;
 b.BorderThickness=new Thickness(1);b.BorderBrush=Fade("#9AFFFFFF","#30FFFFFF");if(opt.Shade>0)b.Effect=Shadow(11,3,opt.Shade/100.0);return b;
 }
}

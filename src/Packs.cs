using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Path=System.IO.Path;

// Official pictures of Microsoft for the bin and the folders. Those of Windows are read from the Windows of this
// computer and never copied. The raised ones are Fluent Emoji, MIT licence, see assets\fluent.
partial class Luna{
 static class Packs{
  static readonly Dictionary<string,BitmapSource> made=new Dictionary<string,BitmapSource>();
  static string Known(Environment.SpecialFolder f){return Environment.GetFolderPath(f).TrimEnd('\\');}
  // What a tile stands for. Programs keep their own icons.
  public static string KindOf(string[] p){
   if(IsBin(p))return binFull?"full":"bin";if(IsApps(p))return "apps";
   if(p==StartTile||IsGroup(p)||IsShelf(p)||IsGap(p)||!IsFolder(p))return null;
   string path=p[1].TrimEnd('\\');Func<string,bool> at=f=>f.Length>0&&path.Equals(f,StringComparison.OrdinalIgnoreCase);
   if(path.EndsWith(@"\explorer.exe",StringComparison.OrdinalIgnoreCase))return "explorer";
   if(path.EndsWith(@"\Downloads",StringComparison.OrdinalIgnoreCase))return "downloads";
   if(at(Known(Environment.SpecialFolder.MyDocuments)))return "documents";if(at(Known(Environment.SpecialFolder.MyPictures)))return "pictures";
   if(at(Known(Environment.SpecialFolder.MyVideos)))return "videos";if(at(Known(Environment.SpecialFolder.MyMusic)))return "music";return "folder";}
  public static BitmapSource Of(string[] p){
   if(opt.IconPack!=1&&opt.IconPack!=2)return null;string kind=KindOf(p);if(kind==null)return null;
   BitmapSource b;string key=opt.IconPack+kind;if(made.TryGetValue(key,out b))return b;
   try{b=opt.IconPack==1?System1(kind):Raised(kind);}catch(Exception ex){Log.Write("icon pack: "+ex.GetType().Name);}made[key]=b;return b;}

  static BitmapSource System1(string kind){
   string windows=Environment.GetFolderPath(Environment.SpecialFolder.Windows),store=Environment.SystemDirectory+@"\imageres.dll";
   if(kind=="explorer")return Extract(windows+@"\explorer.exe",0);if(kind=="apps")return Dotted(Extract(store,-3));
   int n=kind=="bin"?-55:kind=="full"?-54:kind=="downloads"?-184:kind=="documents"?-112:kind=="pictures"?-113:kind=="videos"?-189:kind=="music"?-108:-3;return Extract(store,n)??Extract(store,-3);}
  static BitmapSource Raised(string kind){
   if(kind=="apps")return Dotted(Picture("file_folder"));if(kind=="full")return Filled(Picture("wastebasket"));
   return Picture(kind=="bin"?"wastebasket":kind=="explorer"?"card_file_box":kind=="downloads"?"inbox_tray":kind=="documents"?"bookmark_tabs":kind=="pictures"?"framed_picture":kind=="videos"?"movie_camera":"file_folder");}
  static BitmapSource Picture(string name){
   using(var s=typeof(Luna).Assembly.GetManifestResourceStream("fluent/"+name+".png")){var f=BitmapDecoder.Create(s,BitmapCreateOptions.PreservePixelFormat,BitmapCacheOption.OnLoad).Frames[0];f.Freeze();return f;}}

  // The folder with all applications is an ordinary folder with four dots, as in the drawn set.
  static BitmapSource Dotted(BitmapSource folder){
   if(folder==null)return null;return Paint1(folder,(d,w,h)=>{double u=w*.13,gap=w*.045,x=w/2-u-gap/2,y=h*.6-u-gap/2;
    for(int i=0;i<4;i++)d.DrawRoundedRectangle(Paint("#FFFFFF"),null,new Rect(x+i%2*(u+gap),y+i/2*(u+gap),u,u),u*.28,u*.28);});}
  // Crumpled paper looks out of the full bin.
  static BitmapSource Filled(BitmapSource bin){
   var v=new DrawingVisual();using(var d=v.RenderOpen()){
    foreach(var s in new[]{new{D="M70,92 L58,44 L92,26 L112,50 L120,92 Z",C="#DDE3F0"},new{D="M148,92 L140,40 L176,22 L200,48 L190,92 Z",C="#D3DBEC"},new{D="M98,96 L92,40 L124,8 L160,34 L160,96 Z",C="#FFFFFF"}})d.DrawGeometry(Paint(s.C),null,Geometry.Parse(s.D));
    d.DrawGeometry(null,new Pen(Paint("#B9C3DA"),3),Geometry.Parse("M124,8 L118,40 L136,62 M92,40 L118,40 M176,22 L172,52 M92,26 L88,56"));
    d.DrawImage(bin,new Rect(13,26,230,230));}
   return Still(v,256,256);}
  static BitmapSource Paint1(BitmapSource under,Action<DrawingContext,double,double> over){
   int w=under.PixelWidth,h=under.PixelHeight;var v=new DrawingVisual();using(var d=v.RenderOpen()){d.DrawImage(under,new Rect(0,0,w,h));over(d,w,h);}return Still(v,w,h);}
  // A plain copy, free of the thread that made it.
  static BitmapSource Still(DrawingVisual v,int w,int h){
   var t=new RenderTargetBitmap(w,h,96,96,PixelFormats.Pbgra32);t.Render(v);var pixels=new byte[w*h*4];t.CopyPixels(pixels,w*4,0);var b=BitmapSource.Create(w,h,96,96,PixelFormats.Pbgra32,null,pixels,w*4);b.Freeze();return b;}
 }

 sealed partial class Studio{
  static readonly string[] PackNames={"Мой","Windows","3D"};
  // Every set shows itself. The first one is what the user has: the drawn icons and the pictures chosen by hand.
  void PackCards(){
   string windows=Environment.GetFolderPath(Environment.SpecialFolder.Windows),home=Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);int real=opt.IconPack;
   var sample=new[]{BinTile,new[]{"",windows+@"\explorer.exe","","-"},new[]{"",home+@"\Downloads","","-"},new[]{"",windows,"","-"}};
   var line=new System.Windows.Controls.Primitives.UniformGrid{Columns=PackNames.Length,Margin=new Thickness(0,0,0,2)};
   for(int i=0;i<PackNames.Length;i++){
    int n=i;bool on=n==0?real<1||real>=PackNames.Length:real==n;var card=new Border{CornerRadius=new CornerRadius(14),BorderThickness=new Thickness(2),BorderBrush=on?Paint(purple):Brushes.Transparent,Background=Paint("#23242E"),Margin=new Thickness(2,0,2,0),Padding=new Thickness(6,9,6,6),Cursor=System.Windows.Input.Cursors.Hand};
    var stack=new StackPanel();card.Child=stack;var row=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Center};stack.Children.Add(row);
    try{opt.IconPack=n;foreach(var p in sample){var t=Tile(p,38);t.Margin=new Thickness(3,0,3,0);row.Children.Add(t);}}finally{opt.IconPack=real;}
    var name=Label(PackNames[n],12.5,on?white:muted,true);name.HorizontalAlignment=HorizontalAlignment.Center;name.Margin=new Thickness(0,7,0,2);stack.Children.Add(name);System.Windows.Automation.AutomationProperties.SetName(card,"Пак "+PackNames[n]);
    card.ToolTip=n==0?"Ваши нынешние значки, вместе с картинками, которые вы поставили сами":n==1?"Официальные значки Windows 11":"Объёмные значки Microsoft Fluent";
    card.MouseLeftButtonUp+=delegate{opt.IconPack=n;Change(true);Rebuild();};line.Children.Add(card);}
   body.Children.Add(line);
   var note=Label("Пак меняет корзину и папки. Значки программ остаются своими.",13,muted);note.Margin=new Thickness(8,4,4,0);body.Children.Add(note);}
 }
}

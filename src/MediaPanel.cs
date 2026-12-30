using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Automation;
using System.Windows.Media;
using System.Windows.Threading;

// Cover and pause button in the right block, and the player above it.
partial class Luna{
 partial class Status{
  const double mediaWidth=95;
  StackPanel mediaBox;Border cover;TextBlock playGlyph;Popup player;bool playerOpen;DispatcherTimer playerTimer;Action playerSync;
  double aim;public double PlateWidth{get{return plate==null?Used:plate.Width;}}
  bool MediaShown{get{return opt.Media&&Media.Now.Visible;}}
  public double Used{get{return width+(MediaShown?mediaWidth:0);}}
  public double PlateLeft{get{return Left+Width-8-Used;}}

  UIElement MediaButtons(){
   mediaBox=new StackPanel{Orientation=Orientation.Horizontal};
   cover=Box(9,null);cover.Width=cover.Height=34;
   mediaBox.Children.Add(ControlBox(cover,42,"Сейчас играет",PlayerView));
   playGlyph=Glyph("\uE768");playGlyph.FontSize=18;mediaBox.Children.Add(ControlBox(playGlyph,38,"Пауза или воспроизведение",Media.Toggle));
   var line=Box(1,Paint(opt.Theme==1?"#45000000":"#50FFFFFF"));line.Width=1;line.Height=28;line.Margin=new Thickness(6,0,6,0);mediaBox.Children.Add(line);
   return mediaBox;
  }
  public static void Paste(Border box,double note){
   var art=Media.Now.Art;
   if(art!=null){box.Background=new ImageBrush(art){Stretch=Stretch.UniformToFill};box.Child=null;return;}
   box.Background=Fade("#8E78F2","#5A43C4");var g=Label("\uE8D6",note,"#FFFFFF");g.FontFamily=new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets");g.HorizontalAlignment=HorizontalAlignment.Center;box.Child=g;
  }
  // A pause that lasts long enough hides the player.
  public bool MediaStale{get{return mediaBox!=null&&aim!=Used;}}
  // Returns true when the block became wider or narrower.
  public bool MediaChanged(){
   if(mediaBox==null)return false;
   bool shown=MediaShown;var s=Media.Now;
   bool resized=aim!=Used;FitPanels();
   if(resized){
    // The block grows from its right edge. The buttons appear while it opens and go before it closes.
    double from=plate.Width,to=aim=Used;var box=mediaBox;var body=plate;var cap=snow;double snowFrom=cap==null?0:cap.Width;
    if(shown){box.Visibility=Visibility.Visible;box.Opacity=0;}
    Run(300,p=>{
     if(plate!=body||aim!=to)return;double q=Soft(p);body.Width=from+(to-from)*q;if(cap!=null)cap.Width=Math.Max(10,snowFrom+(to-from)*q);
     box.Opacity=shown?Math.Max(0,p*1.6-.6):Math.Max(0,1-p*2.5);if(owner!=null)owner.UpdateGlass();
    },()=>{if(plate==body&&aim==to&&!shown)box.Visibility=Visibility.Collapsed;});
   }
   if(shown){Paste(cover,16);string g=s.Playing?"\uE769":"\uE768";if(playGlyph.Text!=g)playGlyph.Text=g;}
   if(playerOpen){if(!s.Active)Conceal(player);else if(playerSync!=null)playerSync();}
   return resized;
  }
  public void PlayerView(){
   if(playerOpen){Conceal(player);return;}
   ClosePanels();
   player=new Popup{PlacementTarget=this,Placement=PlacementMode.Top,AllowsTransparency=true,StaysOpen=true,Child=PlayerSheet(),HorizontalOffset=PanelOffset};
   if(playerTimer==null){playerTimer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(500)};playerTimer.Tick+=delegate{if(playerSync!=null)playerSync();};}
   player.Closed+=delegate{playerOpen=false;playerTimer.Stop();Media.Follow(false);playerSync=null;};
   playerOpen=true;Reveal(player);playerTimer.Start();Media.Follow(true);CloseOutside();
  }
  static string Clock(double s){var t=TimeSpan.FromSeconds(Math.Max(0,s));return t.TotalHours>=1?t.ToString(@"h\:mm\:ss"):t.ToString(@"m\:ss");}
  public Border PlayerSheet(){Action s;var b=playerSheet=PlayerSheet(out s,PanelWidth);playerSync=s;return b;}
  // The same player lives in the panel above the clock and in the capsule.
  public Border PlayerSheet(out Action refresh,double wide){
   var box=Sheet(19);box.Width=wide;box.Padding=new Thickness(14);var stack=new StackPanel();box.Child=stack;
   var top=new DockPanel();var art=Box(13,null);art.Width=art.Height=84;DockPanel.SetDock(art,Dock.Left);top.Children.Add(art);
   var text=new StackPanel{Margin=new Thickness(13,0,0,0),VerticalAlignment=VerticalAlignment.Center};top.Children.Add(text);
   var title=Label("",15,ink,true);title.TextWrapping=TextWrapping.Wrap;title.TextTrimming=TextTrimming.CharacterEllipsis;title.MaxHeight=41;
   var artist=Label("",13,secondary);artist.TextTrimming=TextTrimming.CharacterEllipsis;artist.Margin=new Thickness(0,3,0,0);
   var app=Label("",11.5,secondary);app.Opacity=.7;app.Margin=new Thickness(0,4,0,0);
   text.Children.Add(title);text.Children.Add(artist);text.Children.Add(app);stack.Children.Add(top);
   var time=new Grid{Margin=new Thickness(0,9,0,0)};
   var slider=new Slider{Minimum=0,IsMoveToPointEnabled=true,Template=SliderLook(opt.Theme==1?"#C9CFDF":"#494A5A",Accent)};AutomationProperties.SetName(slider,"Позиция");
   var past=Label("",11,secondary);past.VerticalAlignment=VerticalAlignment.Top;past.Margin=new Thickness(4,24,0,0);
   var total=Label("",11,secondary);total.VerticalAlignment=VerticalAlignment.Top;total.HorizontalAlignment=HorizontalAlignment.Right;total.Margin=new Thickness(0,24,4,0);
   slider.VerticalAlignment=VerticalAlignment.Top;time.Children.Add(slider);time.Children.Add(past);time.Children.Add(total);stack.Children.Add(time);
   var unknown=Label("Прямой эфир или длина не указана",11,secondary);unknown.VerticalAlignment=VerticalAlignment.Top;unknown.HorizontalAlignment=HorizontalAlignment.Center;unknown.Margin=new Thickness(0,24,0,0);time.Children.Add(unknown);
   bool syncing=false;double chosen=-1;
   slider.ValueChanged+=(o,e)=>{if(!syncing){chosen=slider.Value;past.Text=Clock(slider.Value);}};
   slider.PreviewMouseLeftButtonUp+=delegate{slider.Dispatcher.BeginInvoke(new Action(delegate{if(chosen>=0)Media.Seek(chosen);chosen=-1;}));};
   Action<double> jump=by=>{var s=Media.Now;if(s.CanSeek&&s.Length>1)Media.Seek(Math.Max(0,Math.Min(s.Length-1,s.Second+by)));};
   time.MouseWheel+=(o,e)=>{e.Handled=true;jump(e.Delta>0?5:-5);};
   var keys=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Center,Margin=new Thickness(0,4,0,0)};
   var back=ControlBox(Glyph("\uE892"),48,"Предыдущий",Media.Previous);var play=Glyph("\uE768");play.FontSize=24;var middle=ControlBox(play,56,"Пауза или воспроизведение",Media.Toggle);var next=ControlBox(Glyph("\uE893"),48,"Следующий",Media.Next);
   var less=ControlBox(Glyph("\uED3C"),46,"Назад на 10 секунд",()=>jump(-10));var more=ControlBox(Glyph("\uED3D"),46,"Вперёд на 30 секунд",()=>jump(30));
   foreach(var key in new[]{back,less,middle,more,next})keys.Children.Add(key);stack.Children.Add(keys);
   System.Windows.Media.Imaging.BitmapSource drawn=null;bool first=true;
   Action update=delegate{
    var s=Media.Now;
    if(first||!ReferenceEquals(drawn,s.Art)){Paste(art,34);drawn=s.Art;first=false;}
    title.Text=s.Title;artist.Text=s.Artist;artist.Visibility=s.Artist.Length>0?Visibility.Visible:Visibility.Collapsed;app.Text=s.App;
    play.Text=s.Playing?"\uE769":"\uE768";
    back.IsHitTestVisible=s.CanPrevious;back.Opacity=s.CanPrevious?1:.3;next.IsHitTestVisible=s.CanNext;next.Opacity=s.CanNext?1:.3;
    // The line is always there. Without a length it is quiet and says why.
    bool known=s.Length>1,free=known&&s.CanSeek;slider.IsHitTestVisible=free;slider.Opacity=known?1:.35;unknown.Visibility=known?Visibility.Collapsed:Visibility.Visible;past.Visibility=total.Visibility=known?Visibility.Visible:Visibility.Collapsed;
    foreach(var key in new[]{less,more}){key.IsHitTestVisible=free;key.Opacity=free?1:.3;}
    if(!slider.IsMouseCaptureWithin&&chosen<0){syncing=true;slider.Maximum=known?s.Length:1;slider.Value=known?s.Second:0;past.Text=Clock(s.Second);total.Text=Clock(s.Length);syncing=false;}
   };
   update();refresh=update;return box;
  }
 }
}

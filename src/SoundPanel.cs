using System;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Automation;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using System.Runtime.InteropServices;

// Volume button and the panel above it.
partial class Luna{
 static ControlTemplate SliderLook(string rail,string fill){
  return (ControlTemplate)System.Windows.Markup.XamlReader.Parse(@"<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' TargetType='Slider'>
 <Grid Height='26' Background='Transparent'>
 <Border Height='5' Background='"+rail+@"' CornerRadius='3' Margin='4,0'/>
 <Track Name='PART_Track'>
 <Track.DecreaseRepeatButton><RepeatButton Command='Slider.DecreaseLarge'><RepeatButton.Template><ControlTemplate TargetType='RepeatButton'><Border Height='5' CornerRadius='3' Background='"+fill+@"' Margin='4,0,-6,0'/></ControlTemplate></RepeatButton.Template></RepeatButton></Track.DecreaseRepeatButton>
 <Track.Thumb><Thumb Width='17' Height='17' Cursor='Hand'><Thumb.Template><ControlTemplate TargetType='Thumb'><Ellipse Fill='#F9F8FF' Stroke='#B4A1FF' StrokeThickness='2'/></ControlTemplate></Thumb.Template></Thumb></Track.Thumb>
 <Track.IncreaseRepeatButton><RepeatButton Command='Slider.IncreaseLarge'><RepeatButton.Template><ControlTemplate TargetType='RepeatButton'><Border Background='Transparent'/></ControlTemplate></RepeatButton.Template></RepeatButton></Track.IncreaseRepeatButton>
 </Track></Grid></ControlTemplate>");
 }
 static string VolumeGlyph(Sound.State s){
  return !s.Available||s.Mute?"\uE74F":s.Percent==0?"\uE992":s.Percent<34?"\uE993":s.Percent<67?"\uE994":"\uE995";}
 [DllImport("user32.dll")]static extern short GetAsyncKeyState(int key);

 partial class Status{
  TextBlock volume,bubbleText;Popup sound,bubble;Border soundButton;
  DispatcherTimer bubbleTimer,outside,appTimer;
  StackPanel soundStack;string soundShape="";bool syncing;
  readonly List<Action> syncs=new List<Action>();
  static readonly Dictionary<Popup,DateTime> closed=new Dictionary<Popup,DateTime>();

  Border VolumeButton(){
   volume=Glyph(VolumeGlyph(Sound.Now));
   var b=soundButton=ControlBox(volume,40,"Громкость. Колесо меняет, средняя кнопка выключает",SoundView);
   AutomationProperties.SetName(b,"Громкость");
   b.MouseWheel+=(o,e)=>{Sound.Nudge(e.Delta>0?1:-1);Shout();e.Handled=true;};
   b.MouseDown+=(o,e)=>{if(e.ChangedButton==MouseButton.Middle){Sound.ToggleMute();Shout();e.Handled=true;}};
   return b;
  }
  public void SoundChanged(){
   if(volume==null)return;
   string g=VolumeGlyph(Sound.Now);if(volume.Text!=g)volume.Text=g;
   if(bubble!=null&&bubble.IsOpen)bubbleText.Text=BubbleText();
   if(owner!=null&&owner.island!=null&&owner.island.Key=="volume")Shout();
   if(soundOpen)DrawSound();
  }
  static string BubbleText(){var s=Sound.Now;return !s.Available?"Нет звука":s.Mute?"Без звука":s.Percent+" %";}
  Luna owner;
  void Shout(){
   if(!opt.Island){Bubble();return;}if(open||owner==null)return;var s=Sound.Now;
   owner.Say("volume",Symbol(VolumeGlyph(s),18,ink),s.Mute?"Без звука":"Громкость",null,s.Mute?-1:s.Volume,PlateLeft+Used/2-owner.Left);}
  // The number appears next to the icon only while the wheel is turning.
  void Bubble(){
   if(soundOpen)return;
   if(bubble==null){
    bubbleText=Label("",14,ink,true);bubbleText.HorizontalAlignment=HorizontalAlignment.Center;
    bubble=new Popup{Placement=PlacementMode.Top,AllowsTransparency=true,StaysOpen=true,IsHitTestVisible=false,VerticalOffset=-14};
    bubbleTimer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(1100)};bubbleTimer.Tick+=delegate{bubbleTimer.Stop();bubble.IsOpen=false;};
   }
   var box=Sheet(11);box.Padding=new Thickness(12,6,12,7);box.MinWidth=64;
   var parent=bubbleText.Parent as Border;if(parent!=null)parent.Child=null;
   bubbleText.Foreground=Paint(ink);box.Child=bubbleText;bubble.Child=box;bubble.PlacementTarget=soundButton;bubble.HorizontalOffset=-12;
   bubbleText.Text=BubbleText();bubble.IsOpen=true;bubbleTimer.Stop();bubbleTimer.Start();
  }
#if TEST
  public Popup Panel{get{return sound;}}
  public void Click(){SoundView();}
#endif
  void ClosePanels(){foreach(var p in new[]{calendar,sound,player,notices,bubble})if(p!=null&&p.IsOpen)p.IsOpen=false;}
  public static Border Sheet(double radius){
   var box=Box(radius,Paint(opt.Theme==1?"#F4F6FD":opt.Theme==2?"#302653":"#272834"));
   box.BorderThickness=new Thickness(1);box.BorderBrush=Paint(opt.Theme==1?"#30000000":"#60FFFFFF");return box;}

  // The dock never takes the focus, so it has to notice clicks in other programs itself.
  void CloseOutside(){
   if(outside==null){
    outside=new DispatcherTimer(DispatcherPriority.Normal){Interval=TimeSpan.FromMilliseconds(60)};
    outside.Tick+=delegate{
     var p=soundOpen?sound:calendarOpen?calendar:playerOpen?player:noticesOpen?notices:null;if(p==null){outside.Stop();return;}
     if((GetAsyncKeyState(1)&0x8000)==0&&(GetAsyncKeyState(2)&0x8000)==0)return;
     var at=System.Windows.Forms.Cursor.Position;var box=(FrameworkElement)p.Child;
     if(!Inside(box,at)&&!Inside(this,at)&&!box.IsMouseCaptureWithin)p.IsOpen=false;};
   }
   outside.Start();
  }
  public static bool Inside(FrameworkElement e,System.Drawing.Point at){
   if(PresentationSource.FromVisual(e)==null)return false;
   var p=e.PointFromScreen(new Point(at.X,at.Y));return p.X>=0&&p.Y>=0&&p.X<=e.ActualWidth&&p.Y<=e.ActualHeight;}
  // The click that closes a panel must not open it again.
  static bool JustClosed(Popup p){DateTime t;return p!=null&&closed.TryGetValue(p,out t)&&(DateTime.UtcNow-t).TotalMilliseconds<250;}

  void SoundView(){
   if(soundOpen){sound.IsOpen=false;return;}
   if(JustClosed(sound))return;
   ClosePanels();
   Sound.Update(true);Brightness.Refresh();
   if(sound!=null)closed.Remove(sound);
   sound=new Popup{PlacementTarget=this,Placement=PlacementMode.Top,AllowsTransparency=true,StaysOpen=false,Child=SoundSheet(),HorizontalOffset=PanelOffset};
   if(appTimer==null){appTimer=new DispatcherTimer{Interval=TimeSpan.FromSeconds(1)};appTimer.Tick+=delegate{Sound.Update(true);};}
   var mine=sound;
   sound.Closed+=delegate{closed[mine]=DateTime.UtcNow;soundOpen=false;appTimer.Stop();Sound.Update(false);syncs.Clear();};
   soundOpen=true;sound.IsOpen=true;appTimer.Start();CloseOutside();
  }
  public Border SoundSheet(){
   var box=Sheet(19);box.Width=326;box.Padding=new Thickness(14,12,14,14);
   box.Resources.Add(typeof(ScrollBar),ThinBar(opt.Theme==1?"#80475170":"#70FFFFFF"));soundStack=new StackPanel();box.Child=soundStack;soundShape="";DrawSound();return box;
  }
  void Heading(string text){
   var h=Label(text,12,secondary,true);h.Margin=new Thickness(4,11,0,5);soundStack.Children.Add(h);}
  // Rows are rebuilt only when devices or applications appear or disappear.
  void DrawSound(){
   var s=Sound.Now;
   string shape=s.Available+"|"+String.Join(";",s.Devices.Select(d=>d.Id+d.Name+d.Current))+"|"+String.Join(";",s.Apps.Select(a=>a.Key))+"|"+String.Join(";",Brightness.Now.Select(d=>d.Device));
   if(shape==soundShape){syncing=true;foreach(var sync in syncs)sync();syncing=false;return;}
   if(soundStack.IsMouseCaptureWithin)return;
   soundShape=shape;syncs.Clear();soundStack.Children.Clear();
   var head=new DockPanel();var gear=ControlBox(Glyph("\uE713"),34,"Параметры звука Windows",()=>{if(sound!=null)sound.IsOpen=false;Open("ms-settings:sound");});gear.Height=32;
   DockPanel.SetDock(gear,Dock.Right);head.Children.Add(gear);var title=Label("Звук",16,ink,true);title.Margin=new Thickness(4,0,0,0);head.Children.Add(title);soundStack.Children.Add(head);
   if(!s.Available){var none=Label("Устройство вывода не найдено",13,secondary);none.Margin=new Thickness(4,10,0,6);soundStack.Children.Add(none);}
   else soundStack.Children.Add(SoundRow("Общая громкость",null,()=>Sound.Now.Percent,()=>Sound.Now.Mute,v=>Sound.SetVolume(v/100),Sound.ToggleMute));
   if(s.Devices.Count>0){
    Heading("Куда выводить");
    foreach(var item in s.Devices){
     var d=item;var line=new DockPanel();
     var mark=Glyph(d.Current?"\uE73E":"");mark.FontSize=14;mark.Width=22;mark.Foreground=Paint(opt.Theme==1?"#6A4BE0":"#B3A5FF");DockPanel.SetDock(mark,Dock.Left);line.Children.Add(mark);
     var name=Label(d.Name,13,ink,d.Current);name.TextTrimming=TextTrimming.CharacterEllipsis;line.Children.Add(name);
     var b=ControlBox(line,296,d.Name,()=>{if(!d.Current)Sound.Use(d.Id);});b.Height=32;b.Padding=new Thickness(8,0,8,0);line.HorizontalAlignment=HorizontalAlignment.Stretch;
     AutomationProperties.SetName(b,d.Name+(d.Current?", выбрано":""));soundStack.Children.Add(b);
    }
   }
   if(Brightness.Now.Count>0){
    Heading("Яркость");
    foreach(var item in Brightness.Now){string id=item.Device;Func<Brightness.Display> find=()=>Brightness.Now.FirstOrDefault(d=>d.Device==id);
     soundStack.Children.Add(SoundRow(item.Name,new Sound.App{Name=item.Name},()=>{var d=find();return d==null?0:d.Percent;},()=>false,v=>{var d=find();if(d!=null)Brightness.Set(d,(int)Math.Round(v));},()=>{},"\uE706"));}
   }
   if(s.Apps.Count>0){
    Heading("Приложения");
    var rows=new StackPanel();
    foreach(var item in s.Apps){
     string key=item.Key;Func<Sound.App> find=()=>Sound.Now.Apps.FirstOrDefault(a=>a.Key==key);
     Func<double> level=()=>{var a=find();return a==null?0:Math.Round(a.Volume*100);};Func<bool> mute=()=>{var a=find();return a!=null&&a.Mute;};
     rows.Children.Add(SoundRow(item.Name,item,level,mute,v=>{var a=find();if(a==null)return;a.Volume=(float)(v/100);if(v>0)a.Mute=false;Sound.SetApp(key,v/100,a.Mute);},
      ()=>{var a=find();if(a==null)return;a.Mute=!a.Mute;Sound.SetApp(key,a.Volume,a.Mute);DrawSound();}));
    }
    soundStack.Children.Add(new ScrollViewer{Content=rows,MaxHeight=184,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
   }
   syncing=true;foreach(var sync in syncs)sync();syncing=false;
  }
  FrameworkElement SoundRow(string name,Sound.App app,Func<double> level,Func<bool> mute,Action<double> set,Action toggle,string sign=null){
   var row=new DockPanel{Height=app==null?38:46,Margin=new Thickness(0,0,4,0)};
   FrameworkElement face;TextBlock glyph=null;
   if(app==null||app.Image==null){glyph=Glyph(sign??"\uE767");face=glyph;}
   else face=Tile(new[]{app.Name,app.Image,app.Image,System.IO.Path.GetFileNameWithoutExtension(app.Image)},27);
   var button=ControlBox(face,36,sign!=null?name:name+": включить или выключить звук",toggle);button.Height=36;DockPanel.SetDock(button,Dock.Left);row.Children.Add(button);
   var number=Label("",13,ink,true);number.Width=34;number.TextAlignment=TextAlignment.Right;DockPanel.SetDock(number,Dock.Right);row.Children.Add(number);
   var slider=new Slider{Minimum=0,Maximum=100,IsMoveToPointEnabled=true,IsSnapToTickEnabled=true,TickFrequency=1,VerticalAlignment=VerticalAlignment.Center,
    Template=SliderLook(opt.Theme==1?"#C9CFDF":"#494A5A",opt.Theme==1?"#7B5CF0":"#AC98FF")};
   AutomationProperties.SetName(slider,name);
   slider.ValueChanged+=(o,e)=>{number.Text=((int)e.NewValue).ToString();if(!syncing)set(e.NewValue);};
   slider.MouseWheel+=(o,e)=>{slider.Value+=e.Delta>0?2:-2;e.Handled=true;};
   if(app==null)row.Children.Add(slider);
   else{
    var pair=new StackPanel{VerticalAlignment=VerticalAlignment.Center};var title=Label(name,12,secondary);title.TextTrimming=TextTrimming.CharacterEllipsis;title.Margin=new Thickness(5,0,0,-3);
    pair.Children.Add(title);pair.Children.Add(slider);row.Children.Add(pair);}
   syncs.Add(delegate{
    bool off=mute();
    if(!slider.IsMouseCaptureWithin&&slider.Value!=level())slider.Value=level();
    number.Text=((int)slider.Value).ToString();slider.Opacity=off?.45:1;number.Opacity=off?.45:1;
    if(sign!=null)return;if(glyph!=null)glyph.Text=app==null?VolumeGlyph(Sound.Now):off?"\uE74F":"\uE767";else face.Opacity=off?.35:1;});
   return row;
  }
 }
}

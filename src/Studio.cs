using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Input;
using System.Linq;
using System.Xml.Serialization;
using System.Windows.Threading;
using System.Windows.Automation;
using Path=System.IO.Path;

partial class Luna{
 static void Proof(){
 still=true;
 var w=new Studio();w.ShowActivated=false;w.ShowInTaskbar=false;w.Left=-6000;w.Top=-6000;w.WindowStartupLocation=WindowStartupLocation.Manual;w.Show();
 for(int i=0;i<6;i++){
 w.page=i;w.Rebuild();w.UpdateLayout();
 var src=new RenderTargetBitmap((int)w.Width,(int)w.Height,96,96,PixelFormats.Pbgra32);src.Render(w.Content as Visual);
 var enc=new PngBitmapEncoder();enc.Frames.Add(BitmapFrame.Create(src));using(var stream=File.Create(Paths.Data+"proof"+(i>2?i+3:i)+".png"))enc.Save(stream);}
 w.Close();
 var saved=opt;
 var samples=AllItems();var proofCanvas=new Canvas{Width=samples.Count*63+32,Height=300};
 int previous=opt.Theme;
 for(int t=0;t<3;t++){
 opt.Theme=t;
 var back=Plate(80);back.Width=proofCanvas.Width-16;At(proofCanvas,back,8,10+100*t);
 for(int k=0;k<samples.Count;k++)At(proofCanvas,Tile(samples[k],52,false,k==6),21+63*k,24+100*t);
 }
 opt.Theme=previous;
 var proofSize=new Size(proofCanvas.Width,proofCanvas.Height);
 proofCanvas.Measure(proofSize);proofCanvas.Arrange(new Rect(proofSize));proofCanvas.UpdateLayout();
 var sheet=new RenderTargetBitmap((int)proofCanvas.Width,300,96,96,PixelFormats.Pbgra32);sheet.Render(proofCanvas);
 var preview=new PngBitmapEncoder();preview.Frames.Add(BitmapFrame.Create(sheet));
 using(var stream=File.Create(Paths.Data+"proof5.png"))preview.Save(stream);
 for(int i=0;i<4;i++){
 opt=new Options{Edge=i,Split=i%2==1,Size=52,Inset=10,StartPanel=i!=3,Theme=i%3,Hide=0,Magnify=i%2==1,Clock=i!=2};
 string sandbox=Path.Combine(Paths.Data,"options-test")+Path.DirectorySeparatorChar;Directory.CreateDirectory(sandbox);opt.Store(sandbox);
 opt=Options.Load(sandbox);if(opt.Edge!=i||opt.Size!=52||opt.Magnify!=(i%2==1)||opt.Clock!=(i!=2)||opt.Split!=(i%2==1))throw new Exception("Configuration");
 foreach(var display in System.Windows.Forms.Screen.AllScreens){
 var bar=new Luna(display);bar.Opacity=0;bar.Show();bar.Place();bar.UpdateLayout();
 if(!bar.items.Skip(PinOffset).SequenceEqual(pins)||(opt.StartPanel&&bar.items[0]!=StartTile)||bar.buttons.Count!=pins.Count+PinOffset||bar.Width<=0||bar.Height<=0||bar.panels.Count<1)throw new Exception("Layout");
 if(bar.buttons.Count>0){
 var hoverTile=bar.buttons[0];double before=hoverTile.Width;
 for(int j=0;j<2;j++){
 hoverTile.RaiseEvent(new MouseEventArgs(Mouse.PrimaryDevice,Environment.TickCount){RoutedEvent=Mouse.MouseEnterEvent});
 if(hoverTile.Effect==null||hoverTile.Width!=before)throw new Exception("Hover");
 hoverTile.RaiseEvent(new MouseEventArgs(Mouse.PrimaryDevice,Environment.TickCount){RoutedEvent=Mouse.MouseLeaveEvent});
 }}
 if(opt.Clock&&(bar.status==null||!bar.status.IsVisible))throw new Exception("Clock");
 if(i==0&&display.Primary){
 bar.status.UpdateLayout();
 var watch=new RenderTargetBitmap((int)bar.status.Width,(int)bar.status.Height,96,96,PixelFormats.Pbgra32);
 watch.Render((Visual)bar.status.Content);var filePng=new PngBitmapEncoder();filePng.Frames.Add(BitmapFrame.Create(watch));
 using(var stream=File.Create(Paths.Data+"proof4.png"))filePng.Save(stream);
 var image=new RenderTargetBitmap((int)bar.Width,(int)bar.Height,96,96,PixelFormats.Pbgra32);image.Render(bar.canvas);
 var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(image));using(var stream=File.Create(Paths.Data+"proof3.png"))png.Save(stream);}
 bar.Close();}}
 opt=saved;
 var fake=new Window{Title="Luna test",Width=250,Height=170,Left=-4500,Top=-4500,WindowStartupLocation=WindowStartupLocation.Manual,ShowActivated=false,ShowInTaskbar=false};fake.Show();
 var handle=new System.Windows.Interop.WindowInteropHelper(fake).Handle;
 var mock=new Luna(System.Windows.Forms.Screen.PrimaryScreen);mock.Opacity=0;mock.Show();mock.Place();
 var peek=new Peek(mock,mock.buttons[0],"",new System.Collections.Generic.List<IntPtr>{handle});peek.Opacity=0;peek.Show();peek.DrawThumbs();
 if(peek.Count==0)throw new Exception("No DWM thumbnail");
 peek.Close();mock.Close();
 FocusTask(handle,true);
 var until=DateTime.UtcNow.AddSeconds(1);while(!IsIconic(handle)&&DateTime.UtcNow<until)System.Windows.Forms.Application.DoEvents();
 if(!IsIconic(handle))throw new Exception("Cannot minimize");
 ShowWindowAsync(handle,4);until=DateTime.UtcNow.AddSeconds(1);while(IsIconic(handle)&&DateTime.UtcNow<until)System.Windows.Forms.Application.DoEvents();
 if(IsIconic(handle))throw new Exception("Cannot restore");
 fake.Close();
 }
 partial class Studio:Window{
 StackPanel body=new StackPanel(),tabs=new StackPanel{Orientation=Orientation.Horizontal};Canvas scene=new Canvas{Width=640,Height=151};
 ScrollViewer scroll; public int page=0; DispatcherTimer update=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(75)};
 const string white="#F5F5FC",muted="#B5B7CA",purple="#B3A5FF",baseColor="#17181F";
 static Button Btn(string label,Action action,bool chosen=false,int width=0){
 var b=new Button{Content=label,Cursor=Cursors.Hand,Foreground=Paint(chosen?"#211A42":white),FontSize=13,FontWeight=FontWeights.SemiBold,Padding=new Thickness(13,7,13,7),Background=Paint(chosen?purple:"#30313E"),BorderThickness=new Thickness(0),Height=34};
 if(width>0)b.Width=width;
 var frame=new FrameworkElementFactory(typeof(Border));frame.SetValue(Border.CornerRadiusProperty,new CornerRadius(9));frame.SetValue(Border.BackgroundProperty,new TemplateBindingExtension(Control.BackgroundProperty));
 var host=new FrameworkElementFactory(typeof(ContentPresenter));host.SetValue(FrameworkElement.HorizontalAlignmentProperty,HorizontalAlignment.Center);host.SetValue(FrameworkElement.VerticalAlignmentProperty,VerticalAlignment.Center);frame.AppendChild(host);
 b.Template=new ControlTemplate(typeof(Button)){VisualTree=frame};
 var bg=b.Background;b.MouseEnter+=delegate{Tone(x=>b.Background=x,b.Background,chosen?"#C9BEFF":"#46485B",130);};b.MouseLeave+=delegate{Tone(x=>b.Background=x,b.Background,((SolidColorBrush)bg).Color.ToString(),180);};
 b.Click+=delegate{action();};b.MinWidth=width>0?width:94;return b;}
 public Studio(){
 Title="Настройки Luna Dock";WindowStartupLocation=WindowStartupLocation.CenterScreen;WindowStyle=WindowStyle.None;AllowsTransparency=true;ResizeMode=ResizeMode.NoResize;Background=Brushes.Transparent;Width=698;Height=764;
 FontFamily=new FontFamily("Segoe UI");UseLayoutRounding=true;
 var outer=Box(23,Paint(baseColor));outer.BorderBrush=Paint("#464751");outer.BorderThickness=new Thickness(1);outer.Margin=new Thickness(4);outer.Padding=new Thickness(24,15,24,16);
 var grid=new DockPanel();outer.Child=grid;Content=outer;
 Loaded+=delegate{if(!Moves||testing)return;Scale(ScaleOf(outer,new Point(.5,.5)),1,240,false,.95);outer.BeginAnimation(OpacityProperty,To(0,1,190));};
 bool gone=false;Closing+=(o,e)=>{if(gone||!Moves||testing||Dispatcher.HasShutdownStarted)return;e.Cancel=true;if(!outer.IsHitTestVisible)return;outer.IsHitTestVisible=false;Scale(ScaleOf(outer,new Point(.5,.5)),.96,140);var a=To(1,0,140);a.Completed+=delegate{gone=true;outer.Opacity=0;Close();};outer.BeginAnimation(OpacityProperty,a);};
 var header=new DockPanel{Height=48,Margin=new Thickness(0,0,0,12)};
 header.MouseLeftButtonDown+=(o,e)=>{if(e.LeftButton==MouseButtonState.Pressed)DragMove();};
 var logo=Box(12,Fade("#CBBEFF","#8367FA"));logo.Height=logo.Width=36;
 var moon=new Canvas();logo.Child=moon;At(moon,Shape("M18,6 C9,6 4,17 10,25 C16,33 28,29 30,20 C21,25 12,14 18,6 Z",Brushes.White),0,0);
 At(moon,Shape("M24,6 L25,10 L29,11 L25,12 L24,16 L23,12 L19,11 L23,10 Z",Brushes.White),0,0);
 header.Children.Add(logo);var title=Label("Luna Dock",22,white,true);title.Margin=new Thickness(12,0,0,0);header.Children.Add(title);
 var close=Btn("×",Close,false,34);close.FontSize=20;close.ToolTip="Закрыть";DockPanel.SetDock(close,Dock.Right);header.Children.Add(close);
 var hint=Label("Настройки",14,muted);hint.Margin=new Thickness(14,3,0,0);header.Children.Add(hint);
 DockPanel.SetDock(header,Dock.Top);grid.Children.Add(header);
 var clip=Box(16,null);clip.Child=scene;clip.Clip=new RectangleGeometry(new Rect(0,0,640,151),16,16);
 DockPanel.SetDock(clip,Dock.Top);grid.Children.Add(clip);
 tabs.Margin=new Thickness(0,16,0,15);DockPanel.SetDock(tabs,Dock.Top);grid.Children.Add(tabs);
 var bottom=new DockPanel{Height=36,Margin=new Thickness(0,10,0,0)};
 var reset=Btn("Сбросить вид",delegate{opt=new Options{Replace=opt.Replace,Reserve=opt.Reserve,SnipCombo=opt.SnipCombo,SwitchCombo=opt.SwitchCombo,MicCombo=opt.MicCombo,AimCombo=opt.AimCombo};Keep();Follow();Refresh(true);Rebuild();},false,122);
 reset.ToolTip="Вернуть исходный вид и поведение, сохранив приложения и сочетания клавиш";bottom.Children.Add(reset);
 var done=Btn("Готово",Close,true,110);DockPanel.SetDock(done,Dock.Right);bottom.Children.Add(done);
 var auto=Label("Изменения сохраняются сразу",12,muted);auto.HorizontalAlignment=HorizontalAlignment.Center;bottom.Children.Add(auto);
 DockPanel.SetDock(bottom,Dock.Bottom);grid.Children.Add(bottom);
 Resources.Add(typeof(ScrollBar),ThinBar("#6A6C80"));
 grid.Children.Add(scroll=new ScrollViewer{Content=body,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled});
 update.Tick+=delegate{Commit();};Closed+=delegate{if(update.IsEnabled)Commit();};
 PreviewKeyDown+=(o,e)=>KeyHeard(e,true);PreviewKeyUp+=(o,e)=>KeyHeard(e,false);Deactivated+=delegate{if(listening!=0)Rebuild();};Closed+=delegate{StopListening();};
 KeyDown+=(o,e)=>{if(e.Key==Key.Escape)Close();};
 Rebuild();}
 void Commit(){update.Stop();Keep();foreach(var bar in bars)bar.Place();}
 void Change(bool refresh=false){
 Preview();update.Stop();if(refresh){Keep();Refresh(true);}else update.Start();}
 void Preview(){
 scene.Children.Clear();scene.Background=Fade("#473E92","#FFAEA5");
 var glow=new System.Windows.Shapes.Ellipse{Width=74,Height=74,Fill=Fade("#FFE4C0","#FFB8AC")};At(scene,glow,454,27);
 At(scene,Shape("M0,105 Q100,51 177,76 T376,66 Q450,45 527,73 T640,44 V151 H0 Z",Fade("#966BBD","#5C4AAF")),0,0);
 At(scene,Shape("M0,60 Q68,77 161,95 C282,118 334,50 469,91 Q551,110 640,65 V151 H0 Z",Fade("#6254B2","#363173")),0,0);
 At(scene,Shape("M0,115 Q113,71 223,111 T473,114 Q584,68 640,90 V151 H0 Z",Fade("#41368D","#211E53")),0,0);
 var entries=AllItems();int n=entries.Count;
 if(n==0){At(scene,Label("Добавьте приложения на вкладке «Ярлыки»",16,white,true),132,64);return;}
 double limit=opt.Clock?500:600;var places=PlacesOf(entries);
 double step=Math.Min((opt.Size+opt.Gap)*.83,(limit-(opt.Split?48:0))/places[n]),size=Math.Min(step-3,step*opt.Size/(opt.Size+opt.Gap)),h=size+20;
 var cuts=new System.Collections.Generic.List<int>{0};
 if(opt.Split&&n>2){if(IsFolder(entries[0]))cuts.Add(1);else if(entries[0]==StartTile&&n>3&&IsFolder(entries[1]))cuts.Add(2);if(IsFolder(entries[n-1]))cuts.Add(n-1);if(cuts.Count==1)cuts.Add(n/2);}
 cuts.Add(n);
 double span=places[n]*step+(cuts.Count-2)*22,x0=20+opt.Align*(limit-span)/2,y=142-opt.Inset*.75-h;
 if(opt.Clock){
 var clock=Plate(h);clock.Width=92;
 var strip=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
 string color=opt.Theme==1?"#242635":"#FFFFFF";
 var glyph=Label("\uE839  \uE767",13,color);glyph.FontFamily=new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets");strip.Children.Add(glyph);
 var now=Label(DateTime.Now.ToString("HH:mm"),12,color,true);now.Margin=new Thickness(7,0,0,0);strip.Children.Add(now);
 clock.Child=strip;At(scene,clock,536,y);}
 for(int g=0;g<cuts.Count-1;g++){
 var plate=Plate(h);plate.Width=step*(places[cuts[g+1]]-places[cuts[g]])+10;At(scene,plate,x0+places[cuts[g]]*step+22*g-5,y);
 for(int i=cuts[g];i<cuts[g+1];i++){
 double x=x0+step*(places[i]+places[i+1])/2+22*g;
 var icon=Tile(entries[i],size);At(scene,icon,x-size/2,y+8);
 if(opt.Dots&&running.ContainsKey(entries[i][3])){var dot=Box(2,Paint(DotColor));dot.Width=size*.48;dot.Height=opt.Mark==0?2:3;At(scene,dot,x-dot.Width/2,y+h-8);}
 }}
 }
 void Row(string name,FrameworkElement control){
 var b=Box(12,Paint("#23242E"));b.Margin=new Thickness(0,0,0,page==2||page==4?5:4);b.Height=page!=2&&page!=4?40:page==2||page==0&&!opt.Magnify?52:45;b.Padding=new Thickness(16,0,10,0);
 var grid=new DockPanel();b.Child=grid;control.HorizontalAlignment=HorizontalAlignment.Right;control.VerticalAlignment=VerticalAlignment.Center;DockPanel.SetDock(control,Dock.Right);grid.Children.Add(control);
 var label=Label(name,14,white,true);grid.Children.Add(label);body.Children.Add(b);}
 void Choices(string name,string[] names,int selected,Action<int> action){
 var panel=new StackPanel{Orientation=Orientation.Horizontal};
 for(int j=0;j<names.Length;j++){int k=j;var b=Btn(names[j],delegate{action(k);Change(true);Rebuild();},selected==j,Math.Min(175,397/names.Length));b.Margin=new Thickness(4,0,0,0);panel.Children.Add(b);}
 Row(name,panel);}
 void Toggle(string name,bool value,Action<bool> action){
 var b=Btn(value?"Вкл":"Выкл",delegate{action(!value);Change(true);Rebuild();},value,70);AutomationProperties.SetName(b,name);Row(name,b);}
 void Range(string name,int val,int min,int max,string unit,Action<int> action){
 var panel=new StackPanel{Orientation=Orientation.Horizontal};
 var track=new Slider{Minimum=min,Maximum=max,Value=val,Width=311,VerticalAlignment=VerticalAlignment.Center,TickFrequency=1,IsSnapToTickEnabled=true,IsMoveToPointEnabled=true,Foreground=Paint(purple)};
 track.Template=SliderLook("#494A5A","#AC98FF");
 AutomationProperties.SetName(track,name);
 var number=Label(val+unit,13,purple,true);number.Width=78;number.TextAlignment=TextAlignment.Right;number.Margin=new Thickness(0,0,9,0);
 track.ValueChanged+=(o,e)=>{number.Text=(int)e.NewValue+unit;action((int)e.NewValue);Change();};
 panel.Children.Add(track);panel.Children.Add(number);Row(name,panel);}
 public void Rebuild(){
 StopListening();tabs.Children.Clear();body.Children.Clear();Preview();
 string[] titles={"Оформление","Поведение","Фишки","Ярлыки","Windows","Профили"};int[] ids={0,1,5,2,3,4};
 for(int j=0;j<6;j++){int n=ids[j];var btn=Btn(titles[j],delegate{int from=Array.IndexOf(ids,page),to=Array.IndexOf(ids,n);page=n;Rebuild();scroll.ScrollToTop();Enter(body,to==from?0:to>from?26:-26,230);},page==n,101);btn.FontSize=12.5;btn.Padding=new Thickness(4,7,4,7);btn.Margin=new Thickness(0,0,5.6,0);tabs.Children.Add(btn);}
 if(page==0){
 LookPage();
 }else if(page==1){
 Choices("Край экрана",new[]{"Снизу","Сверху","Слева","Справа"},opt.Edge,n=>opt.Edge=n);
 Choices("Выравнивание",opt.Edge<2?new[]{"Слева","По центру","Справа"}:new[]{"Сверху","По центру","Снизу"},opt.Align,n=>opt.Align=n);
 Choices("Мониторы",new[]{"Все","Основной"},opt.Primary?1:0,n=>opt.Primary=n==1);
 Choices("Автоскрытие",new[]{"Выкл","По окну","Всегда"},opt.Hide,n=>opt.Hide=n);
 Choices("Анимация окон",new[]{"Затухание","Джинн","Выкл"},!opt.GenieEffect?2:opt.SoftFade?0:1,n=>{opt.GenieEffect=n!=2;opt.SoftFade=n==0;});
 Toggle("Щелчок по значку перебирает окна программы",opt.ClickNext,n=>opt.ClickNext=n);
 Toggle("Недавно закрытые программы за чертой",opt.Recent,n=>{opt.Recent=n;Recents.Clear();dirty=true;});
 Toggle("Подсказки при наведении",opt.Tips,n=>opt.Tips=n);
 if(System.Windows.Forms.Screen.AllScreens.Length>1){
 Toggle("Открывать приложение на экране, где нажат значок",opt.OpenHere,n=>opt.OpenHere=n);
 Choices("Полоски приложений",new[]{"На всех","Где окно","Выкл"},!opt.Dots?2:opt.DotsHere?1:0,n=>{opt.Dots=n!=2;opt.DotsHere=n==1;});
 }else Toggle("Полоски под запущенными приложениями",opt.Dots,n=>opt.Dots=n);
 Toggle("Часы и системная панель справа",opt.Clock,n=>opt.Clock=n);
 if(!SystemParameters.ClientAreaAnimation||!SystemParameters.MinimizeAnimation){var note=Label("Включите анимацию окон в Windows, чтобы использовать эффекты Luna.",13,muted);note.TextWrapping=TextWrapping.Wrap;note.Margin=new Thickness(6,9,4,0);body.Children.Add(note);
 }}else if(page==3){
 Toggle("Скрывать панель задач Windows",opt.Replace&&!SafeMode,n=>{opt.Replace=n;if(n)LeaveSafeMode();});
 Toggle("Оставлять место для дока",opt.Reserve,n=>opt.Reserve=n);
 Toggle("Кнопка «Пуск» в начале дока",opt.StartPanel,n=>opt.StartPanel=n);
 Toggle("Показывать открытые приложения",opt.Live,n=>opt.Live=n);
 Toggle("Миниатюры окон при наведении",opt.Previews,n=>opt.Previews=n);
 Toggle("Размытие фона Acrylic",opt.Acrylic,n=>opt.Acrylic=n);
 UpdateRows();
 Row("Панель задач и рабочая область",Btn("Восстановить",RestoreNormal,false,136));
 var note=Label(SafeMode?"Безопасный режим: панель Windows возвращена и останется на месте, пока вы не включите её скрытие снова.":"Ctrl + Alt + Shift + L возвращает панель Windows в любой момент, даже если док не отвечает. Повторное нажатие снова включает Luna.",13,muted);note.TextWrapping=TextWrapping.Wrap;note.Margin=new Thickness(8,6,0,0);body.Children.Add(note);
 }else if(page==4)ProfilePage();
 else if(page==5)TrickPage();
 else{
 var add=Btn("Добавить…",delegate{var dlg=new Microsoft.Win32.OpenFileDialog{Multiselect=true,DereferenceLinks=false,Filter="Приложения и ярлыки|*.exe;*.lnk;*.url"};if(dlg.ShowDialog(this)==true)Pin(dlg.FileNames);},true,128);
 Row("Закреплено   "+PinnedIcons+" / "+Profile.Limit,add);GapRow();
 for(int j=0;j<pins.Count;j++){
 int k=j;var p=pins[j];var row=new DockPanel{Margin=new Thickness(6,4,3,4)};var icon=Tile(p,33);row.Children.Add(icon);
 var rem=Btn("Убрать",()=>{if(IsGroup(p))Dissolve(p);else{pins.Remove(p);Save();}},false,IsGroup(p)?104:80);if(IsGroup(p))rem.Content="Распустить";DockPanel.SetDock(rem,Dock.Right);row.Children.Add(rem);
 for(int dir=1;dir>=-1;dir-=2){
 int v=k+dir;var move=Btn(dir>0?"↓":"↑",()=>Move(p,v-k),false,36);move.Margin=new Thickness(0,0,6,0);move.FontSize=17;move.IsEnabled=v>=0&&v<pins.Count;if(!move.IsEnabled)move.Opacity=.25;DockPanel.SetDock(move,Dock.Right);row.Children.Add(move);}
 var title=Label(p[0],14,white);title.Margin=new Thickness(12,0,12,0);title.TextTrimming=TextTrimming.CharacterEllipsis;
 if(!IsGroup(p))row.Children.Add(title);
 else{var field=Field(p[0]);field.Margin=new Thickness(12,0,12,0);AutomationProperties.SetName(field,"Название папки");
 field.LostKeyboardFocus+=delegate{string t=field.Text.Replace("\t"," ").Trim();if(t.Length==0||t==p[0]||!pins.Contains(p))return;p[0]=t;Redraw(p);Save();};row.Children.Add(field);}
 body.Children.Add(row);
 }}
 }
 static TextBox Field(string text){
  var t=new TextBox{Text=text,FontSize=14,MaxLength=40,Foreground=Paint(white),Background=Paint("#30313E"),CaretBrush=Brushes.White,BorderThickness=new Thickness(0),Padding=new Thickness(8,6,8,6),VerticalAlignment=VerticalAlignment.Center};
  t.KeyDown+=(o,e)=>{if(e.Key==Key.Enter){e.Handled=true;Keyboard.ClearFocus();}};return t;}
 void Guarded(Action a){try{a();}catch(Exception ex){Log.Write("profile: "+ex.GetType().Name);MessageBox.Show(this,ex.Message,"Luna Dock");}}
 // Reads the replaced files again, the same way as at start.
 public static void Reload(){
  opt=Profile.LoadOptions();FollowTheme();pins=Profile.LoadPins();cache.Clear();OwnIcons.Forget();Signal("Reload");ApplyKeys();Follow();Refresh(true);if(studio!=null)studio.Rebuild();}
 void Head(string text){var h=Label(text,12.5,muted,true);h.Margin=new Thickness(6,body.Children.Count==0?0:12,0,7);body.Children.Add(h);}
 void Swatches(string name,string current,Action<string> action){
  var line=new StackPanel{Orientation=Orientation.Horizontal};
  foreach(string color in new[]{"#AC98FF","#0A84FF","#32D2C9","#34C759","#FFCC00","#FF9500","#FF453A","#FF4FD8","#2B3A55"}){
   string c=color;bool on=String.Equals(current,c,StringComparison.OrdinalIgnoreCase);var ring=new Border{Width=28,Height=28,CornerRadius=new CornerRadius(14),BorderThickness=new Thickness(2),BorderBrush=on?Paint(white):Brushes.Transparent,Cursor=Cursors.Hand,Margin=new Thickness(1,0,1,0),Background=Brushes.Transparent};
   ring.Child=new Border{CornerRadius=new CornerRadius(10),Width=20,Height=20,Background=Paint(c),BorderThickness=new Thickness(1),BorderBrush=Paint("#40FFFFFF")};AutomationProperties.SetName(ring,c);
   ring.MouseLeftButtonUp+=delegate{action(c);Change(true);Rebuild();};line.Children.Add(ring);}
  var eye=Btn("\uEF3C",()=>Snip.Start(Snip.Colour,c=>{action(Hex(c));Change(true);Rebuild();if(studio!=null)studio.Activate();}),false,36);eye.FontFamily=new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets");eye.Padding=new Thickness(0);eye.ToolTip="Взять цвет с экрана";eye.Margin=new Thickness(6,0,0,0);line.Children.Add(eye);
  var more=Btn("Другой…",()=>{using(var d=new System.Windows.Forms.ColorDialog{FullOpen=true}){var now=Parse(current,"#AC98FF");d.Color=System.Drawing.Color.FromArgb(now.R,now.G,now.B);if(d.ShowDialog()==System.Windows.Forms.DialogResult.OK){action("#"+d.Color.R.ToString("X2")+d.Color.G.ToString("X2")+d.Color.B.ToString("X2"));Change(true);Rebuild();}}},false,84);more.Margin=new Thickness(8,0,0,0);line.Children.Add(more);
  Row(name,line);}
 // A small dock drawn with the options of the style.
 static FrameworkElement Sample(Options look){
  var real=opt;var c=new Canvas{Width=116,Height=62,Background=Fade("#6B5BB8","#E79AA0")};
  try{
   var o=new Options();CopyLook(look,o);o.Size=real.Size;opt=o;
   var plate=Plate(40);plate.Width=100;At(c,plate,8,12);
   var three=new[]{StartTile}.Concat(pins.Where(p=>!IsGroup(p)&&!IsGap(p)).Take(2)).ToList();
   for(int i=0;i<three.Count;i++){At(c,Tile(three[i],23),16+i*30,18);var d=Box(2,null);Shape(d,i==1&&o.ActiveAccent?FrontColor:DotColor);d.Width=o.Mark==1?4:11;d.Height=o.Mark==1?4:o.Mark==2?2.4:1.5;if(i>0)At(c,d,16+i*30+11.5-d.Width/2,45);}
  }finally{opt=real;}
  c.Clip=new RectangleGeometry(new Rect(0,0,116,62),11,11);return c;}
 void StyleCards(){
  var line=new UniformGrid{Columns=5,Margin=new Thickness(0,0,0,2)};
  foreach(var style in Styles){
   var s=style;var look=Styled(s);bool on=SameLook(look,opt);
   var card=new Border{CornerRadius=new CornerRadius(14),BorderThickness=new Thickness(2),BorderBrush=on?Paint(purple):Brushes.Transparent,Padding=new Thickness(1),Cursor=Cursors.Hand,Background=Brushes.Transparent,HorizontalAlignment=HorizontalAlignment.Center};
   var stack=new StackPanel();stack.Children.Add(Sample(look));var t=Label(s.Name,12.5,on?white:muted,true);t.HorizontalAlignment=HorizontalAlignment.Center;t.Margin=new Thickness(0,5,0,3);stack.Children.Add(t);card.Child=stack;AutomationProperties.SetName(card,"Стиль "+s.Name);
   card.MouseLeftButtonUp+=delegate{Wear(s);Change(true);Rebuild();};line.Children.Add(card);}
  body.Children.Add(line);
  if(HasMine&&!SameLook(Options.Load(MineFolder),opt)){var back=Btn("Вернуть мой вид",()=>{WearMine();Change(true);Rebuild();},false,150);back.HorizontalAlignment=HorizontalAlignment.Left;back.Margin=new Thickness(4,6,0,0);body.Children.Add(back);}
 }
 void LookPage(){
  Head("Готовые стили");StyleCards();
  Head("Цвет");
  int kind=opt.Auto==1?3:opt.Auto==2?4:opt.Theme;
  Choices("Тема",new[]{"Графит","Светлый","Сирень","Windows","Свой"},kind,n=>{opt.Auto=n==3?1:n==4?2:0;if(n<3)opt.Theme=n;FollowTheme();});
  if(opt.Auto==2)Swatches("Цвет дока",opt.Tint,c=>{opt.Tint=c;FollowTheme();});
  Choices("Акцент",new[]{"Обычный","Windows","Обложка","Свой"},opt.Accent,n=>opt.Accent=n);
  if(opt.Accent==3)Swatches("Цвет акцента",opt.AccentColor,c=>opt.AccentColor=c);
  Range("Непрозрачность",opt.Opacity,20,100," %",n=>opt.Opacity=n);
  Head("Форма");
  Choices("Панель",new[]{"Единая","Островки"},opt.Split?1:0,n=>opt.Split=n==1);
  Range("Скругление",opt.Round,0,100," %",n=>opt.Round=n);
  Range("Тень",opt.Shade,0,80," %",n=>opt.Shade=n);
  Range("Отступ от края",opt.Inset,3,36," пкс",n=>opt.Inset=n);
  Choices("Снег",new[]{"Выкл","На праздники","Всегда"},opt.Snow,n=>opt.Snow=n);
  Head("Пак значков");PackCards();
  Head("Значки");
  Choices("Вид",new[]{"На плитке","Без плитки","Как iPhone"},opt.Tiles,n=>opt.Tiles=n);
  Choices("Значки iPhone",new[]{"Как тема","Светлые","Тёмные"},opt.Icons,n=>opt.Icons=n);
  Range("Размер",opt.Size,34,76," пкс",n=>opt.Size=n);
  if(System.Windows.Forms.Screen.AllScreens.Length>1)Range("Размер на втором мониторе",opt.OtherSize,50,150," %",n=>opt.OtherSize=n);
  Range("Между значками",opt.Gap,5,22," пкс",n=>opt.Gap=n);
  Toggle("Подписи под значками",opt.Labels,n=>opt.Labels=n);
  Toggle("Увеличивать при наведении",opt.Magnify,n=>{opt.Magnify=n;if(n&&opt.Zoom==0)opt.Zoom=22;});
  if(opt.Magnify)Range("Увеличение",opt.Zoom,1,40," пкс",n=>opt.Zoom=n);
  Choices("Отметка открытых",new[]{"Линия","Точка","Свечение"},opt.Mark,n=>opt.Mark=n);
  Toggle("Активное приложение цветом акцента",opt.ActiveAccent,n=>opt.ActiveAccent=n);
  Toggle("Черта перед незакреплёнными",opt.Divider,n=>opt.Divider=n);
  Head("Движение и миниатюры");
  Choices("Скорость анимаций",new[]{"Спокойно","Обычно","Быстро","Сразу"},opt.Speed,n=>opt.Speed=n);
  Choices("Размер миниатюр",new[]{"Мелкие","Обычные","Крупные"},opt.PeekSize,n=>opt.PeekSize=n);
  if(!opt.Clock)return;
  Head("Правый блок");
  Toggle("Секунды на часах",opt.ClockSeconds,n=>opt.ClockSeconds=n);
  Toggle("Дата под часами",!opt.HideDate,n=>opt.HideDate=!n);
  var names=new System.Collections.Generic.Dictionary<string,string>{{"tray","Скрытые значки Windows"},{"lang","Язык"},{"net","Сеть"},{"sound","Звук"},{"bell","Уведомления"},{"snip","Снимок экрана"},{"mic","Микрофон"},{"usb","Съёмные диски (когда вставлены)"},{"desk","Рабочий стол"},{"clock","Часы"},{"gear","Настройки"}};
  var order=Status.Order();
  for(int i=0;i<order.Count;i++){
   int at=i;string id=order[i];var line=new StackPanel{Orientation=Orientation.Horizontal};
   for(int dir=-1;dir<=1;dir+=2){int to=at+dir;var move=Btn(dir<0?"←":"→",()=>{order.RemoveAt(at);order.Insert(to,id);opt.Block=String.Join(",",order);Change(true);Rebuild();},false,36);move.IsEnabled=to>=0&&to<order.Count;if(!move.IsEnabled)move.Opacity=.25;move.Margin=new Thickness(0,0,6,0);line.Children.Add(move);}
   bool on=Status.Visible(id);line.Children.Add(Btn(on?"Вкл":"Выкл",()=>{if(id=="bell"){opt.Bell=!on;if(opt.Bell)Notices.Start();}var h=(opt.BlockHidden??"").Split(',').Where(x=>x.Length>0&&x!=id).ToList();if(on&&id!="bell")h.Add(id);opt.BlockHidden=String.Join(",",h);Change(true);Rebuild();},on,70));Row(names[id],line);}
 }
 void TrickPage(){
  KeyRows();AimRows();Head("Возможности");
  Toggle("Всплывающая капсула над доком",opt.Island,n=>opt.Island=n);
  Toggle("Сигнал, когда Claude или Codex закончил",opt.Agents,n=>{opt.Agents=n;FollowAgents();});
  Toggle("Полка: появляется, когда тянете файлы на док",opt.Shelf,n=>opt.Shelf=n);
  Toggle("Капсула, когда файл скачан",opt.Arrivals,n=>{opt.Arrivals=n;FollowArrivals();});
  Toggle("Рабочий стол: стопки по видам вместо значков",opt.Stacks,n=>{opt.Stacks=n;FollowDesk();});
  if(opt.Stacks)Choices("Стопки",new[]{"Справа","Слева"},opt.StackSide,n=>{opt.StackSide=n;Desk.Place();});
  Toggle("Медиаплеер рядом с часами",opt.Media,n=>opt.Media=n);
  Toggle("Колокольчик: уведомления и буфер обмена",opt.Bell,n=>{opt.Bell=n;if(n)Notices.Start();});
  Toggle("Папка «Приложения»",pins.Any(IsApps),n=>{if(n)AddApps();else pins.RemoveAll(IsApps);Profile.SavePins(pins);});
  Toggle("Корзина в конце дока",opt.Bin,n=>opt.Bin=n);
  Toggle("Язык рядом с курсором при переключении",opt.LanguageSign,n=>opt.LanguageSign=n);
  Toggle("Caps Lock в капсуле",opt.CapsSign,n=>opt.CapsSign=n);
  Toggle("Значок подпрыгивает, когда приложение зовёт",opt.Hop,n=>opt.Hop=n);
  Toggle("Номера недель в календаре",opt.Weeks,n=>opt.Weeks=n);
  Toggle("Значок подпрыгивает при запуске",opt.Bounce,n=>opt.Bounce=n);
  Toggle("Скорость сети вместо значка",opt.NetSpeed,n=>opt.NetSpeed=n);
  var city=Field(opt.City??"");city.Width=230;AutomationProperties.SetName(city,"Город для погоды");
  city.LostKeyboardFocus+=delegate{string t=city.Text.Trim();if(t==opt.City)return;opt.City=t;Keep();Weather.Ask();};Row("Погода в календаре: город",city);
  var note=Label("Погода берётся с open-meteo.com: туда уходит только название города. Оставьте поле пустым, и док никуда не обратится. Стопки ничего не перемещают: файлы остаются на рабочем столе, обычные значки возвращаются при выключении. Колесо мыши над значком меняет громкость этого приложения. Для сигнала от Claude и Codex док смотрит в их журналах на этом компьютере только отметки начала и конца ответа и название беседы, никуда их не отправляет.",13,muted);note.TextWrapping=TextWrapping.Wrap;note.Margin=new Thickness(8,8,0,0);body.Children.Add(note);
 }
 void UpdateRows(){
  var line=new StackPanel{Orientation=Orientation.Horizontal};var state=Label(Update.Message,13,muted);state.Margin=new Thickness(0,0,12,0);line.Children.Add(state);
  var act=Btn(Update.Found!=null?"Обновить":"Проверить",()=>{if(Update.Found!=null)Update.Install();else Update.Check();},Update.Found!=null,112);act.IsEnabled=!Update.Busy;act.Opacity=Update.Busy?.5:1;line.Children.Add(act);
  Row("Версия "+Update.Installed,line);
  Toggle("Проверять обновления раз в день",opt.AutoCheck,n=>opt.AutoCheck=n);
  if(!Update.CanReturn)return;
  Button back=null;back=Btn("Вернуть "+Update.Earlier.Replace(".0.0",".0"),()=>{if((string)back.Content!="Точно?"){back.Content="Точно?";return;}Update.Return();},false,136);Row("Прежняя версия",back);
 }
 void ProfilePage(){
  var name=Field("Профиль "+(Profiles.Names().Count+1));name.Width=250;AutomationProperties.SetName(name,"Название профиля");
  var line=new StackPanel{Orientation=Orientation.Horizontal};line.Children.Add(name);
  var save=Btn("Сохранить",()=>Guarded(()=>{string n=Profiles.Clean(name.Text);if(n.Length==0)n="Профиль "+DateTime.Now.ToString("d MMMM, HH-mm");Keep();Profiles.Save(Profiles.FileOf(n));Rebuild();}),true,112);save.Margin=new Thickness(8,0,0,0);line.Children.Add(save);
  Row("Текущий вид и значки",line);
  Row("Профиль из файла",Btn("Открыть…",()=>Guarded(()=>{var d=new Microsoft.Win32.OpenFileDialog{Filter="Профиль Luna Dock|*.luna"};if(d.ShowDialog(this)==true){Keep();Profiles.Load(d.FileName);Reload();}}),false,112));
  foreach(string item in Profiles.Names()){
   string n=item;var row=new DockPanel{Margin=new Thickness(16,5,10,5)};
   Button remove=null;remove=Btn("Удалить",()=>Guarded(()=>{
    // The second click confirms.
    if((string)remove.Content=="Удалить"){remove.Content="Точно?";return;}
    File.Delete(Profiles.FileOf(n));Rebuild();}),false,90);
   var export=Btn("В файл…",()=>Guarded(()=>{var d=new Microsoft.Win32.SaveFileDialog{FileName=n,DefaultExt=".luna",Filter="Профиль Luna Dock|*.luna"};if(d.ShowDialog(this)==true)File.Copy(Profiles.FileOf(n),d.FileName,true);}),false,90);
   var load=Btn("Загрузить",()=>Guarded(()=>{Keep();string temp=Path.GetTempFileName();try{File.Copy(Profiles.FileOf(n),temp,true);Profiles.Load(temp);}finally{File.Delete(temp);}Reload();}),true,100);
   foreach(var b in new[]{remove,export,load}){b.Margin=new Thickness(6,0,0,0);DockPanel.SetDock(b,Dock.Right);row.Children.Add(b);}
   var title=Label(n,14,white);title.TextTrimming=TextTrimming.CharacterEllipsis;row.Children.Add(title);body.Children.Add(row);
  }
  var note=Label("Профиль хранит настройки, значки и папки. Перед загрузкой текущий вид сохраняется как «"+Profiles.Previous+"».",13,muted);note.TextWrapping=TextWrapping.Wrap;note.Margin=new Thickness(8,8,0,0);body.Children.Add(note);
 }
 }
}

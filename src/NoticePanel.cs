using System;
using System.Linq;
using System.Diagnostics;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Automation;
using System.Windows.Media;

// Bell in the right block: notifications on one page, the clipboard history on the other.
partial class Luna{
 partial class Status{
  Popup notices;bool noticesOpen;int noticePage;StackPanel noticeStack;Border bellMark;
  public bool PanelOpen{get{return open;}}public bool PlayerOpen{get{return playerOpen;}}
  UIElement BellButton(){
   var g=new Grid();g.Children.Add(Glyph("\uEA8F"));bellMark=Box(4,Paint(AttentionColor));bellMark.Width=bellMark.Height=8;bellMark.HorizontalAlignment=HorizontalAlignment.Right;bellMark.VerticalAlignment=VerticalAlignment.Top;bellMark.IsHitTestVisible=false;g.Children.Add(bellMark);
   NoticesChanged();var b=ControlBox(g,40,"Уведомления и буфер обмена",NoticeView);AutomationProperties.SetName(b,"Уведомления");return b;}
#if TEST
  public void Bell(){NoticeView();}public Border NoticeBody{get{return noticeSheet;}}
#endif
  public void NoticesChanged(){
   if(bellMark!=null)bellMark.Visibility=Notices.Fresh&&!noticesOpen?Visibility.Visible:Visibility.Collapsed;if(noticesOpen)DrawNotices();}
  void NoticeView(){
   if(noticesOpen){Conceal(notices);return;}
   ClosePanels();
   noticePage=0;Notices.Ask();
   notices=new Popup{PlacementTarget=this,Placement=PlacementMode.Top,AllowsTransparency=true,StaysOpen=true,Child=NoticeSheet(),HorizontalOffset=PanelOffset};
   notices.Closed+=delegate{noticesOpen=false;Notices.Clips=new List<Notices.Clip>();Notices.Seen();};
   noticesOpen=true;Reveal(notices);Notices.Seen();CloseOutside();
  }
  // Panels are as wide as the block below them, also while the block opens for the player.
  Border noticeSheet,soundSheet,playerSheet;public double PanelWidth{get{return Math.Max(326,Used);}}double PanelOffset{get{return Width-8-PanelWidth;}}
  void FitPanels(){
   Action<bool,Popup,Border> fit=(on,p,sheet)=>{if(!on||p==null||sheet==null||sheet.Width==PanelWidth)return;sheet.Width=PanelWidth;p.HorizontalOffset=PanelOffset;};
   fit(noticesOpen,notices,noticeSheet);fit(soundOpen,sound,soundSheet);fit(playerOpen,player,playerSheet);fit(calendarOpen,calendar,calendarSheet);}
  public Border NoticeSheet(int page=0){
   noticePage=page;var box=noticeSheet=Sheet(19);box.Width=PanelWidth;box.Padding=new Thickness(12);box.Resources.Add(typeof(ScrollBar),ThinBar(opt.Theme==1?"#80475170":"#70FFFFFF"));noticeStack=new StackPanel();box.Child=noticeStack;DrawNotices();return box;}
  static string Age(DateTime t){
   var a=DateTime.UtcNow-t;return a.TotalMinutes<1?"сейчас":a.TotalMinutes<60?(int)a.TotalMinutes+" мин":a.TotalHours<24?(int)a.TotalHours+" ч":t.ToLocalTime().ToString("d MMM",ru).TrimEnd('.');}
  Border TextButton(string text,bool chosen,Action a){
   var t=Label(text,13,ink,true);var b=ControlBox(t,Double.NaN,null,a);b.Height=30;b.Padding=new Thickness(11,0,11,0);b.ToolTip=null;t.Opacity=chosen?1:.6;
   if(chosen){var under=Box(9,Paint(opt.Theme==1?"#18000000":"#24FFFFFF"));b.Child=null;under.Child=t;under.Padding=b.Padding;b.Padding=new Thickness(0);b.Child=under;}return b;}
  void DrawNotices(){
   if(noticeStack==null)return;noticeStack.Children.Clear();
   var head=new DockPanel{Margin=new Thickness(0,0,0,8)};
   if(noticePage==0&&Notices.Now.Count>0){var clear=TextButton("Очистить",false,Notices.Clear);DockPanel.SetDock(clear,Dock.Right);head.Children.Add(clear);}
   head.Children.Add(TextButton("Уведомления",noticePage==0,()=>{noticePage=0;DrawNotices();}));
   var second=TextButton("Буфер",noticePage==1,()=>{noticePage=1;Notices.AskClips();DrawNotices();});second.HorizontalAlignment=HorizontalAlignment.Left;head.Children.Add(second);noticeStack.Children.Add(head);
   var rows=new StackPanel();
   if(noticePage==0){
    foreach(var group in Notices.Now.GroupBy(n=>n.App)){
     var top=new StackPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(5,6,0,5)};var icon=IconFor(group.First().AppId)??group.First().Icon;
     if(icon!=null){var i=new Image{Source=icon,Width=18,Height=18,Margin=new Thickness(0,0,7,0)};RenderOptions.SetBitmapScalingMode(i,BitmapScalingMode.HighQuality);top.Children.Add(i);}
     top.Children.Add(Label(group.Key,12,secondary,true));rows.Children.Add(top);
     foreach(var item in group){var n=item;rows.Children.Add(Card(n.Title,n.Body,null,Age(n.Time),()=>{Conceal(notices);if(n.AppId.Length>0)try{Process.Start("explorer.exe",@"shell:AppsFolder\"+n.AppId);}catch{}Notices.Remove(n.Id);},()=>Notices.Remove(n.Id)));}
    }
    if(Notices.Now.Count==0)rows.Children.Add(Empty(Notices.Allowed?"Новых уведомлений нет":"Windows не разрешает читать уведомления. Нажмите, чтобы открыть настройку.",Notices.Allowed?(Action)null:()=>Open("ms-settings:privacy-notifications")));
   }else{
    foreach(var item in Notices.Clips){var c=item;rows.Children.Add(Card(null,c.Text==null?null:c.Text.Trim(),c.Picture,Age(c.Time),
     // The dock never took the focus, so the text goes where the user was typing, as with Win+V.
     ()=>Notices.Take(c,()=>{Conceal(notices);Combo(0x11,0x56);}),()=>Notices.Forget(c)));}
    if(Notices.Clips.Count==0)rows.Children.Add(Empty(Notices.ClipsOn?"Здесь появится то, что вы копируете":"История буфера выключена. Нажмите, чтобы открыть настройку.",Notices.ClipsOn?(Action)null:()=>Open("ms-settings:clipboard")));
   }
   noticeStack.Children.Add(new ScrollViewer{Content=rows,MaxHeight=440,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
  }
  // The picture from the dock is clearer than the small logo that Windows gives.
  static ImageSource IconFor(string id){
   if(id.Length==0)return null;var p=pins.Concat(Profile.Groups.Values.SelectMany(g=>g)).FirstOrDefault(x=>x[1].EndsWith("\\"+id,StringComparison.OrdinalIgnoreCase));if(p==null)return null;
   var tile=Tile(p,36);tile.Measure(new Size(36,36));tile.Arrange(new Rect(0,0,36,36));tile.UpdateLayout();var b=new System.Windows.Media.Imaging.RenderTargetBitmap(72,72,192,192,PixelFormats.Pbgra32);b.Render(tile);b.Freeze();return b;}
  UIElement Empty(string text,Action a){
   var t=Label(text,13,secondary);t.TextWrapping=TextWrapping.Wrap;t.TextAlignment=TextAlignment.Center;t.Margin=new Thickness(16,22,16,26);if(a!=null){t.Cursor=System.Windows.Input.Cursors.Hand;t.MouseLeftButtonUp+=delegate{a();};}return t;}
  Border Card(string title,string body,ImageSource picture,string age,Action act,Action remove){
   bool light=opt.Theme==1;var plain=Paint(light?"#0C000000":"#14FFFFFF");var card=Box(12,plain);card.Margin=new Thickness(0,0,4,6);card.Padding=new Thickness(12,8,8,9);card.Cursor=System.Windows.Input.Cursors.Hand;
   var grid=new DockPanel();card.Child=grid;
   var side=new Grid{Width=44,VerticalAlignment=VerticalAlignment.Top};DockPanel.SetDock(side,Dock.Right);grid.Children.Add(side);
   var when=Label(age,11,secondary);when.HorizontalAlignment=HorizontalAlignment.Right;when.Margin=new Thickness(0,1,4,0);side.Children.Add(when);
   var mark=Symbol("\uE711",9.5,ink);var cross=Box(7,Paint(light?"#18000000":"#30FFFFFF"));cross.Width=22;cross.Height=20;cross.HorizontalAlignment=HorizontalAlignment.Right;cross.Child=mark;cross.Visibility=Visibility.Hidden;side.Children.Add(cross);AutomationProperties.SetName(cross,"Убрать");
   cross.MouseLeftButtonUp+=(o,e)=>{e.Handled=true;Fold(card,remove);};
   var words=new StackPanel();grid.Children.Add(words);
   if(title!=null){var t=Label(title,13,ink,true);t.TextTrimming=TextTrimming.CharacterEllipsis;words.Children.Add(t);}
   if(!String.IsNullOrEmpty(body)){var t=Label(body.Length>400?body.Substring(0,400):body,12.5,title==null?ink:secondary);t.TextWrapping=TextWrapping.Wrap;t.TextTrimming=TextTrimming.CharacterEllipsis;t.MaxHeight=52;words.Children.Add(t);}
   if(picture!=null)words.Children.Add(new Image{Source=picture,MaxHeight=84,HorizontalAlignment=HorizontalAlignment.Left,Stretch=Stretch.Uniform,StretchDirection=StretchDirection.DownOnly});
   card.MouseEnter+=delegate{card.Background=Paint(light?"#18000000":"#26FFFFFF");cross.Visibility=Visibility.Visible;when.Visibility=Visibility.Hidden;};
   card.MouseLeave+=delegate{card.Background=plain;cross.Visibility=Visibility.Hidden;when.Visibility=Visibility.Visible;};
   card.MouseLeftButtonUp+=delegate{act();};return card;
  }
 }
}

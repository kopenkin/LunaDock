using System;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

// Folders of applications that open above the dock.
partial class Luna{
 static bool IsGroup(string[] p){return p[1].StartsWith("group:",StringComparison.Ordinal);}
 static List<string[]> Inside(string[] group){
  List<string[]> l;string id=group[1].Substring(6);if(!Profile.Groups.TryGetValue(id,out l))Profile.Groups[id]=l=new List<string[]>();return l;}
 static IEnumerable<string> NamesOf(string[] p){return IsGroup(p)?Inside(p).Select(NameFor):new[]{NameFor(p)};}
 static bool Pinned(string name){return pins.Any(p=>NamesOf(p).Any(n=>String.Equals(n,name,StringComparison.OrdinalIgnoreCase)));}
 // A new array makes the dock draw the changed picture of the folder.
 static void Redraw(string[] group){int k=pins.IndexOf(group);if(k>=0)pins[k]=(string[])group.Clone();}
 static void NewGroup(string[] p){
  int k=pins.IndexOf(p);if(k<0)return;string id=Guid.NewGuid().ToString("N").Substring(0,8);
  Profile.Groups[id]=new List<string[]>{p};pins[k]=new[]{"Папка","group:"+id,"","-group-"+id};Save();}
 static void IntoGroup(string[] p,string[] group){
  if(!pins.Contains(group)||IsGroup(p)||IsApps(p)||IsGap(p))return;pins.Remove(p);Inside(group).Add(p);Redraw(group);Save();}
 static void OutOfGroup(string[] p,string[] group){
  int k=pins.IndexOf(group);var list=Inside(group);if(k<0||!list.Remove(p))return;
  pins.Insert(k+1,p);if(list.Count==0){pins.RemoveAt(k);Profile.Groups.Remove(group[1].Substring(6));}else Redraw(group);Save();}
 static void Dissolve(string[] group){
  int k=pins.IndexOf(group);if(k<0)return;pins.RemoveAt(k);pins.InsertRange(k,Inside(group));Profile.Groups.Remove(group[1].Substring(6));Save();}
 static void DrawGroup(Canvas art,string[] p){
  var list=Inside(p);
  for(int i=0;i<list.Count&&i<4;i++)At(art,Tile(list[i],34),13+i%2*40,13+i/2*40);}

 Popup folder;string[] folderItem;DispatcherTimer folderWatch;
 void CloseFolder(){Conceal(folder);}
 void OpenFolder(string[] group,FrameworkElement tile){
  if(folder!=null){bool same=folderItem==group;var old=folder;CloseFolder();if(same)return;if(old.IsOpen){leaving.Remove(old);old.IsOpen=false;}}
  ClosePeek();var box=IsApps(group)?AppsSheet():IsShelf(group)?ShelfSheet():FolderSheet(group);folderItem=group;
  folder=new Popup{PlacementTarget=tile,AllowsTransparency=true,StaysOpen=true,Child=box,
   Placement=!vertical?(reverse?PlacementMode.Bottom:PlacementMode.Top):reverse?PlacementMode.Right:PlacementMode.Left};
  box.Measure(new Size(900,900));
  if(vertical)folder.VerticalOffset=(tile.ActualHeight-box.DesiredSize.Height)/2;else folder.HorizontalOffset=(tile.ActualWidth-box.DesiredSize.Width)/2;
  if(!vertical)folder.VerticalOffset=reverse?22:-22;else folder.HorizontalOffset=reverse?22:-22;
  var mine=folder;if(!IsApps(group))LeaveApps();if(!IsShelf(group))LeaveShelf();folder.Closed+=delegate{if(folder!=mine)return;LeaveApps();LeaveShelf();folderWatch.Stop();folder=null;folderItem=null;Wake();};
  if(folderWatch==null){folderWatch=new DispatcherTimer(DispatcherPriority.Normal){Interval=TimeSpan.FromMilliseconds(30)};folderWatch.Tick+=delegate{
   bool press=Pressed();if(folder==null||menu||!press)return;
   var at=System.Windows.Forms.Cursor.Position;if(!Status.Inside((FrameworkElement)folder.Child,at)&&!Status.Inside(canvas,at))CloseFolder();};}
  Reveal(folder);Pressed();folderWatch.Start();Wake();
 }
 Border FolderSheet(string[] group){
  var list=Inside(group);string ink=opt.Theme==1?"#20263B":"#FFFFFF";
  var box=Status.Sheet(19);box.Padding=new Thickness(12,10,12,10);var stack=new StackPanel();box.Child=stack;
  var title=Label(group[0],13,ink,true);title.HorizontalAlignment=HorizontalAlignment.Center;title.Margin=new Thickness(0,0,0,6);stack.Children.Add(title);
  var grid=new UniformGrid{Columns=Math.Max(1,Math.Min(5,(int)Math.Ceiling(Math.Sqrt(list.Count))))};stack.Children.Add(grid);
  foreach(var item in list){
   var p=item;var cell=new StackPanel{Width=84,Margin=new Thickness(2,4,2,4),Background=Brushes.Transparent,Cursor=Cursors.Hand};
   var tile=Tile(p,54,true);tile.HorizontalAlignment=HorizontalAlignment.Center;tile.Margin=new Thickness(0,4,0,0);cell.Children.Add(tile);
   string name=NameFor(p);bool calling=Calling(name);
   var dot=Box(2,Paint(calling?AttentionColor:DotColor));dot.Width=22;dot.Height=opt.Mark==0?2:3;dot.Margin=new Thickness(0,4,0,5-dot.Height);dot.Opacity=opt.Dots&&running.ContainsKey(name)?1:0;cell.Children.Add(dot);
   var text=Label(p[0],11.5,ink);text.TextAlignment=TextAlignment.Center;text.TextTrimming=TextTrimming.CharacterEllipsis;cell.Children.Add(text);
   cell.MouseLeftButtonUp+=(o,e)=>{e.Handled=true;int k=items.IndexOf(group);CloseFolder();SelectTask(p,k<0?tile:buttons[k]);};
   cell.MouseRightButtonUp+=(o,e)=>{e.Handled=true;CloseFolder();Menu(p,group);};
   grid.Children.Add(cell);
  }
  return box;
 }
}

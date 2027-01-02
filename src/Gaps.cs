using System;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Automation;

// Empty places and thin lines among the icons, as in the Dock of macOS. Each takes half the room of an icon.
// They are kept among the pins, so they are carried, stored and put into profiles like any icon.
partial class Luna{
 const double GapWide=.5;const int GapLimit=12;
 static bool IsLine(string[] p){return p[3]=="-line";}
 static bool IsGap(string[] p){return p[3]=="-gap"||IsLine(p);}
 static string[] NewGap(bool line){return new[]{line?"Разделитель":"Пропуск",(line?"line:":"gap:")+Guid.NewGuid().ToString("N").Substring(0,8),"",line?"-line":"-gap"};}
 // Only icons count towards the limit of the dock.
 static int PinnedIcons{get{return pins.Count(p=>!IsGap(p));}}
 static bool GapsLeft{get{return pins.Count(IsGap)<GapLimit;}}
 static void AddGap(bool line,int at){if(!GapsLeft)return;pins.Insert(Math.Max(0,Math.Min(pins.Count,at)),NewGap(line));Save();}
 static void TurnGap(string[] p){int k=pins.IndexOf(p);if(k<0)return;pins[k]=NewGap(!IsLine(p));Save();}

 // ---- places of different width. Everything is counted in steps, the room of one icon.
 double[] places={0};
 static double WideOf(string[] p){return IsGap(p)?GapWide:1;}
 static double[] PlacesOf(IList<string[]> list){var l=new double[list.Count+1];for(int i=0;i<list.Count;i++)l[i+1]=l[i]+WideOf(list[i]);return l;}
 double Wide(int i){return places[i+1]-places[i];}
 // Where the middle of a carried tile will stand if it is let go at this place.
 double Landing(int k,int to){double half=step*Wide(k)/2,shift=start+24*Group(to);return to>k?shift+step*places[to+1]-half:to<k?shift+step*places[to]+half:Base(k);}
 // The place among the pins that is nearest to the pointer.
 int PlaceAt(double x){int n=0;while(n<pins.Count&&Base(PinOffset+n)<x)n++;return n;}

 static FrameworkElement GapTile(string[] p,double size){
  var g=new Grid{Width=size,Height=size,Background=System.Windows.Media.Brushes.Transparent};AutomationProperties.SetName(g,p[0]);
  // An empty place shows itself only under the pointer, otherwise it could not be found again.
  var mark=Box(8,Paint(opt.Theme==1?"#14000000":"#1CFFFFFF"));mark.Opacity=0;mark.IsHitTestVisible=false;g.Children.Add(mark);
  if(IsLine(p)){
   bool lying=opt.Edge>=2;var line=Box(.75,Paint(opt.Theme==1?"#50000000":"#60FFFFFF"));line.IsHitTestVisible=false;
   var room=new Grid();foreach(double part in new[]{.12,.76,.12}){if(lying)room.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(part,GridUnitType.Star)});else room.RowDefinitions.Add(new RowDefinition{Height=new GridLength(part,GridUnitType.Star)});}
   if(lying){line.Height=1.5;Grid.SetColumn(line,1);}else{line.Width=1.5;Grid.SetRow(line,1);}room.Children.Add(line);g.Children.Add(room);}
  g.MouseEnter+=delegate{mark.Opacity=1;};g.MouseLeave+=delegate{mark.Opacity=0;};return g;}

 // ---- commands
 void AddGapItems(int at,string where){
  if(!GapsLeft)return;Add("Пропуск"+where,()=>AddGap(false,at),"\uE75D");Add("Разделитель"+where,()=>AddGap(true,at),"\uE784");}
 void GapMenu(string[] p,int k){
  AddHeading(p[0]);if(k>0)Add("Сдвинуть влево",()=>Move(p,-1),"\uE76B");if(k<pins.Count-1)Add("Сдвинуть вправо",()=>Move(p,1),"\uE76C");
  Add(IsLine(p)?"Сделать пропуском":"Сделать разделителем",()=>TurnGap(p),IsLine(p)?"\uE75D":"\uE784");
  Add("Убрать",()=>{pins.Remove(p);Save();},"\uE77A");popup.Items.Add(new Separator());}

 sealed partial class Studio{
  void GapRow(){
   var line=new StackPanel{Orientation=Orientation.Horizontal};
   foreach(bool kind in new[]{false,true}){bool k=kind;var b=Btn(k?"+ Разделитель":"+ Пропуск",()=>AddGap(k,pins.Count),false,128);b.Margin=new Thickness(6,0,0,0);b.IsEnabled=GapsLeft;if(!GapsLeft)b.Opacity=.4;line.Children.Add(b);}
   Row("Место между значками",line);}
 }
}

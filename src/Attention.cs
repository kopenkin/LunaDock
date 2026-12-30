using System;
using System.Linq;
using System.Collections.Generic;
using System.Windows.Controls;
using System.Windows.Media.Animation;
using System.Runtime.InteropServices;

// Colours the strip under an application that asks for attention, until its window is opened or closed.
partial class Luna{
 [DllImport("user32.dll")]static extern bool RegisterShellHookWindow(IntPtr h);
 [DllImport("user32.dll")]static extern bool DeregisterShellHookWindow(IntPtr h);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern uint RegisterWindowMessage(string name);
 static readonly HashSet<IntPtr> attention=new HashSet<IntPtr>();
 static ShellEars shellEars;
 sealed class ShellEars:System.Windows.Forms.NativeWindow{
  readonly uint id=RegisterWindowMessage("SHELLHOOK");
  public ShellEars(){
   CreateHandle(new System.Windows.Forms.CreateParams{Caption="Luna attention",Style=unchecked((int)0x80000000),ExStyle=0x8000080,X=-32000,Y=-32000,Width=1,Height=1});
   if(!RegisterShellHookWindow(Handle))Log.Write("attention signals are not available");
  }
  protected override void WndProc(ref System.Windows.Forms.Message m){
   // 8006 asks for attention. The end of blinking and a withdrawn request look the same (6), so neither is used.
   if(m.Msg==id&&id!=0){long code=m.WParam.ToInt64();if(code==0x8006)Called(m.LParam);else if(code==4||code==0x8004)Answered(m.LParam);else if(code==8)WatchLanguage();}
   else if(m.Msg==0x312)Hot(m.WParam.ToInt32());else if(m.Msg==0x219)Usb.Look();
   base.WndProc(ref m);
  }
  public void Stop(){DeregisterShellHookWindow(Handle);DestroyHandle();}
 }
 // A dialog may ask on behalf of the main window.
 static IntPtr MainWindow(IntPtr h){var top=GetAncestor(h,3);return top!=IntPtr.Zero&&!tracked.Contains(h)&&tracked.Contains(top)?top:h;}
 static void Called(IntPtr h){
  h=MainWindow(h);if(h==IntPtr.Zero||h==MainWindow(GetForegroundWindow()))return;
  if(!attention.Add(h))return;foreach(var b in bars){b.Check();for(int i=0;i<b.items.Count;i++)if(NamesOf(b.items[i]).Any(Calling))b.Hop(b.buttons[i]);}
 }
 static void Answered(IntPtr h){
  if(attention.Count>0&&h!=IntPtr.Zero&&attention.Remove(MainWindow(h)))foreach(var b in bars)b.Check();}
 static bool Calling(string name){
  List<IntPtr> list;return attention.Count>0&&windows.TryGetValue(name,out list)&&list.Any(attention.Contains);}
 static string AttentionColor{get{return opt.Theme==1?"#E56B00":"#FFA63D";}}

 readonly Dictionary<string[],string> marked=new Dictionary<string[],string>();
 static void Shape(Border dot,string color){
  Tone(b=>dot.Background=b,dot.Background,color,200);if(opt.Mark!=2){dot.Effect=null;return;}
  var glow=Shadow(9,0,1);glow.Color=Parse(color,"#FFFFFF");dot.Effect=glow;}
 // A grey accent would look like a dimmed strip, so the usual colour of Luna takes its place.
 static string FrontColor{get{var c=Parse(Accent,"#AC98FF");return Math.Max(c.R,Math.Max(c.G,c.B))-Math.Min(c.R,Math.Min(c.G,c.B))<28?(opt.Theme==1?"#7B5CF0":"#AC98FF"):Accent;}}
 // The strip has its usual colour, the accent for the program in front, or the colour of a request.
 void MarkDot(Border dot,string[] item,bool calling,bool front){
  string want=calling?AttentionColor:front&&opt.ActiveAccent?FrontColor:null,have;marked.TryGetValue(item,out have);if(want==have)return;
  dot.BeginAnimation(OpacityProperty,null);
  if(want==null)marked.Remove(item);else marked[item]=want;Shape(dot,want??DotColor);if(!calling)return;
  // Three soft pulses, then a steady colour: noticeable without blinking at the edge of the eye.
  if(System.Windows.SystemParameters.ClientAreaAnimation)
   dot.BeginAnimation(OpacityProperty,new DoubleAnimation(1,.2,TimeSpan.FromMilliseconds(380)){AutoReverse=true,RepeatBehavior=new RepeatBehavior(3),FillBehavior=FillBehavior.Stop});
 }
}

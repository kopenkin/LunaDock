using System;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Automation;
using System.Runtime.InteropServices;

// Keys of the dock. A combination is one number: Alt 1, Ctrl 2, Shift 4 in the upper byte and the key below.
partial class Luna{
 [DllImport("user32.dll")]static extern bool RegisterHotKey(IntPtr h,int id,uint mods,uint key);
 [DllImport("user32.dll")]static extern bool UnregisterHotKey(IntPtr h,int id);
 const int KeySnip=11,KeyAll=12,KeyBack=13,KeyMic=14,KeyAim=15,KeyTrial=19,KeyRescue=0x74C;
 static readonly HashSet<int> taken=new HashSet<int>();static string keysNow="";static bool keysAside;

 sealed class KeyUse{public int Id,Usual;public string Name;public Func<bool> On;public Action<bool> Turn;public Func<int> Read;public Action<int> Write;
  // A damaged or harmful number from a foreign profile is not used.
  public int Combo{get{int c=Read();return Forbidden(c)==null?c:Usual;}}}
 static readonly KeyUse[] KeyUses={
  new KeyUse{Id=KeySnip,Usual=0x353,Name="Снимок и текст с экрана",On=()=>opt.SnipKey,Turn=v=>opt.SnipKey=v,Read=()=>opt.SnipCombo,Write=c=>opt.SnipCombo=c},
  new KeyUse{Id=KeyAll,Usual=0x1C0,Name="Все окна карточками",On=()=>opt.SwitchKey,Turn=v=>opt.SwitchKey=v,Read=()=>opt.SwitchCombo,Write=c=>opt.SwitchCombo=c},
  new KeyUse{Id=KeyMic,Usual=0x358,Name="Микрофон для всех программ",On=()=>opt.MicKey,Turn=v=>opt.MicKey=v,Read=()=>opt.MicCombo,Write=c=>opt.MicCombo=c},
  new KeyUse{Id=KeyAim,Usual=0x350,Name="Прицел поверх игры",On=()=>opt.AimKey,Turn=v=>opt.AimKey=v,Read=()=>opt.AimCombo,Write=c=>opt.AimCombo=c}};
 static KeyUse UseOf(int id){return KeyUses.First(u=>u.Id==id);}

 static readonly Dictionary<int,string> keyNames=new Dictionary<int,string>{{0xC0,"Ё"},{0xBA,";"},{0xBB,"="},{0xBC,","},{0xBD,"-"},{0xBE,"."},{0xBF,"/"},{0xDB,"["},{0xDC,"\\"},{0xDD,"]"},{0xDE,"'"},{0xE2,"<"},
  {0x20,"Пробел"},{0x0D,"Enter"},{0x09,"Tab"},{0x08,"Backspace"},{0x2D,"Insert"},{0x2E,"Delete"},{0x24,"Home"},{0x23,"End"},{0x21,"Page Up"},{0x22,"Page Down"},{0x25,"←"},{0x26,"↑"},{0x27,"→"},{0x28,"↓"},
  {0x2C,"Print Screen"},{0x13,"Pause"},{0x91,"Scroll Lock"},{0x6A,"Num *"},{0x6B,"Num +"},{0x6D,"Num -"},{0x6E,"Num ."},{0x6F,"Num /"}};
 static string KeyName(int key){
  if(key>=0x30&&key<=0x39||key>=0x41&&key<=0x5A)return ((char)key).ToString();
  if(key>=0x60&&key<=0x69)return "Num "+(key-0x60);if(key>=0x70&&key<=0x87)return "F"+(key-0x6F);
  string n;return keyNames.TryGetValue(key,out n)?n:null;}
 static string ComboName(int combo){
  int mods=combo>>8;var parts=new List<string>();if((mods&2)!=0)parts.Add("Ctrl");if((mods&1)!=0)parts.Add("Alt");if((mods&4)!=0)parts.Add("Shift");
  string key=KeyName(combo&255);if(key!=null)parts.Add(key);return String.Join(" + ",parts);}
 // Keys that type or that every program needs are left alone.
 static string Forbidden(int combo){
  int mods=combo>>8,key=combo&255;
  if(mods<0||mods>7||KeyName(key)==null)return "Эту клавишу назначить нельзя.";
  if(combo==KeyRescue)return "Это сочетание возвращает панель Windows, его менять нельзя.";
  if(new[]{0x173,0x109,0x509,0x309,0x120,0x32E}.Contains(combo))return "Это сочетание нужно самой Windows.";
  if(key>=0x70&&key<=0x87||key==0x2C||key==0x13||key==0x91)return null;
  if(mods==0||mods==4)return "Добавьте Ctrl или Alt, иначе эта клавиша перестанет работать в программах.";
  if(mods==2)return "Сочетания вроде Ctrl + C нужны самим программам. Добавьте Alt или Shift.";
  return null;}
 static string Refusal(int id,int combo){
  string why=Forbidden(combo);if(why!=null)return why;
  var other=KeyUses.FirstOrDefault(u=>u.Id!=id&&u.Combo==combo);if(other!=null)return ComboName(combo)+" уже занято в доке: «"+other.Name+"».";
  if(shellEars==null)return null;
  if(!RegisterHotKey(shellEars.Handle,KeyTrial,(uint)(combo>>8)|0x4000,(uint)(combo&255)))return ComboName(combo)+" занято другой программой.";
  UnregisterHotKey(shellEars.Handle,KeyTrial);return null;}

 static void DropKeys(){foreach(int id in new[]{KeySnip,KeyAll,KeyBack,KeyMic,KeyAim})UnregisterHotKey(shellEars.Handle,id);}
 // Only free combinations are used. A key of another program stays with that program.
 static void ApplyKeys(){
  // Without its key nothing could dismiss the aim.
  if(!opt.AimKey)Aim.Off();
  if(shellEars==null||keysAside)return;string want=String.Join("|",KeyUses.Select(u=>u.On()+" "+u.Combo));if(want==keysNow)return;keysNow=want;taken.Clear();DropKeys();
  Func<int,int,bool> ask=(id,combo)=>RegisterHotKey(shellEars.Handle,id,(uint)(combo>>8)|0x4000,(uint)(combo&255));
  foreach(var u in KeyUses)if(u.On()&&!ask(u.Id,u.Combo)){taken.Add(u.Id);Log.Write("key "+u.Id+" belongs to another program");}
  // With Shift the windows go round the other way, if that is free as well.
  int all=UseOf(KeyAll).Combo,back=all|0x400;if(opt.SwitchKey&&back!=all&&Forbidden(back)==null&&!ask(KeyBack,back))taken.Add(KeyBack);}
 // While a new combination is awaited, the old ones must reach the window instead of doing their work.
 static void KeysAside(bool aside){
  if(keysAside==aside)return;keysAside=aside;if(shellEars==null)return;if(aside)DropKeys();else{keysNow="";ApplyKeys();}}
 static void Hot(int id){if(id==KeySnip)Snip.Start(Snip.Area);else if(id==KeyMic)SwitchMic();else if(id==KeyAim)Aim.Switch();else if(id==KeyAll)AllWindows(true,1);else if(id==KeyBack)AllWindows(true,-1);}
 static string KeyHint(int id){var u=UseOf(id);return u.On()&&!taken.Contains(id)?" ("+ComboName(u.Combo)+")":"";}
 // The keys that keep the cards open. Shift alone counts only when there is nothing else: it also turns the direction.
 static int HoldOf(int combo){int mods=combo>>8;return (mods&3)!=0?mods&3:mods&4;}
 static bool Holding(int mods){
  Func<int,bool> down=key=>(GetAsyncKeyState(key)&0x8000)!=0;return (mods&1)!=0&&down(0x12)||(mods&2)!=0&&down(0x11)||(mods&4)!=0&&down(0x10);}

 sealed partial class Studio{
  public int listening;public TextBlock keyWord;readonly Dictionary<int,Button> keyButtons=new Dictionary<int,Button>();
  void KeyRows(){
   Head("Клавиши");keyButtons.Clear();
   foreach(var use in KeyUses){
    var u=use;var line=new StackPanel{Orientation=Orientation.Horizontal};bool on=u.On();
    if(u.Combo!=u.Usual){var usual=Btn("↺",()=>SetKey(u,u.Usual),false,36);usual.FontSize=16;usual.Padding=new Thickness(0);usual.ToolTip="Вернуть "+ComboName(u.Usual);AutomationProperties.SetName(usual,u.Name+": вернуть обычное сочетание");line.Children.Add(usual);}
    var b=Btn(ComboName(u.Combo),()=>{bool same=listening==u.Id;if(listening!=0)Rebuild();if(!same)Listen(u.Id);},false,186);b.Margin=new Thickness(6,0,6,0);b.ToolTip="Нажмите, чтобы назначить другое сочетание";if(!on)b.Opacity=.5;
    AutomationProperties.SetName(b,u.Name+": сочетание");keyButtons[u.Id]=b;line.Children.Add(b);
    var flag=Btn(on?"Вкл":"Выкл",()=>{u.Turn(!on);Applied();},on,70);AutomationProperties.SetName(flag,u.Name);line.Children.Add(flag);
    Row(u.Name+(on&&taken.Contains(u.Id)?"  (занято)":""),line);}
   keyWord=Label("",13,muted);keyWord.TextWrapping=TextWrapping.Wrap;keyWord.Margin=new Thickness(8,3,4,2);body.Children.Add(keyWord);KeyTell(null);
  }
  void KeyTell(string why){
   keyWord.Foreground=Paint(why==null?muted:"#FFB35C");
   keyWord.Text=why??(listening!=0?"Нажмите новое сочетание. Esc: оставить прежнее. Если ничего не меняется, сочетание занято другой программой.":"Щёлкните по сочетанию, чтобы назначить другое. Ctrl + Alt + Shift + L возвращает панель Windows и не меняется.");}
  void Listen(int id){listening=id;KeysAside(true);var b=keyButtons[id];b.Opacity=1;b.Foreground=Paint(purple);b.Content="Нажмите клавиши…";Keyboard.Focus(b);KeyTell(null);}
  void StopListening(){if(listening==0)return;listening=0;KeysAside(false);}
  public void Applied(){Keep();foreach(var bar in bars)bar.Place();Rebuild();}
  void SetKey(KeyUse u,int combo){
   if(listening==0)KeysAside(true);string why=Refusal(u.Id,combo);
   if(why!=null){if(listening==0)KeysAside(false);KeyTell(why);return;}
   u.Write(combo);u.Turn(true);listening=0;KeysAside(false);Applied();}
  static int Mods(ModifierKeys m){return ((m&ModifierKeys.Alt)!=0?1:0)|((m&ModifierKeys.Control)!=0?2:0)|((m&ModifierKeys.Shift)!=0?4:0);}
  // Everything pressed meanwhile belongs to the new combination, so neither Esc nor Alt + F4 closes the window.
  void KeyHeard(KeyEventArgs e,bool down){
   if(listening==0)return;e.Handled=true;var key=e.Key==Key.System?e.SystemKey:e.Key==Key.ImeProcessed?e.ImeProcessedKey:e.Key==Key.DeadCharProcessed?e.DeadCharProcessedKey:e.Key;
   // Print Screen is heard only when it is let go.
   if(!down&&key!=Key.PrintScreen||down&&e.IsRepeat){if(!down)KeyPreview(Mods(Keyboard.Modifiers));return;}
   Heard((Keyboard.Modifiers&ModifierKeys.Windows)!=0||key==Key.LWin||key==Key.RWin,Mods(Keyboard.Modifiers),key);}
  void KeyPreview(int mods){Button b;if(keyButtons.TryGetValue(listening,out b))b.Content=mods==0?"Нажмите клавиши…":ComboName(mods<<8)+" + …";}
  public void Heard(bool win,int mods,Key key){
   if(listening==0)return;
   if(win){KeyTell("Сочетания с клавишей Windows оставлены самой Windows.");return;}
   if(key==Key.Escape&&mods==0){Rebuild();return;}
   if(new[]{Key.LeftCtrl,Key.RightCtrl,Key.LeftAlt,Key.RightAlt,Key.LeftShift,Key.RightShift}.Contains(key)){KeyPreview(mods);return;}
   SetKey(UseOf(listening),mods<<8|KeyInterop.VirtualKeyFromKey(key)&255);}
 }
}

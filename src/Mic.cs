using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Collections.Generic;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Runtime.InteropServices;

// One button that silences the microphone in Windows itself, so for every program at once.
partial class Luna{
 static partial class Sound{
  sealed class Mic{public string Id;public IEndpointVolume Volume;public bool Main;}
  static List<Mic> mics=new List<Mic>();static bool micsKnown;
  // Off only when every microphone is silent: the sign must never promise more than is true.
  public static volatile bool MicHere,MicOff;public static event Action MicChanged;
  static string HeldFile{get{return Paths.Data+"mic-muted.txt";}}
  static List<string> Held(){try{return File.Exists(HeldFile)?File.ReadAllLines(HeldFile).Where(l=>l.Length>0).ToList():new List<string>();}catch{return new List<string>();}}
  static void ForgetMics(){foreach(var m in mics)try{m.Volume.UnregisterControlChangeNotify(events);}catch{}mics=new List<Mic>();micsKnown=false;}
  // Microphones are the ones chosen in Windows and every real one. Virtual channels may carry the sound
  // of a game or a stream, so they are left alone unless they are the chosen microphone.
  static void ListMics(){
   ForgetMics();if(devices==null)return;
   var main=new HashSet<string>();foreach(int role in new[]{0,2}){IDevice d;if(devices.GetDefaultAudioEndpoint(1,role,out d)==0&&d!=null)main.Add(d.GetId());}
   var all=devices.EnumAudioEndpoints(1,1);int n=all.GetCount();
   for(int i=0;i<n;i++)try{
    var d=all.Item(i);string id=d.GetId();bool chosen=main.Contains(id);
    if(!chosen){
     var store=d.OpenPropertyStore(0);long form=0;string bus="";
     var key=new PropertyKey{set=new Guid("1DA5D803-D492-4EDD-8C23-E0C0FFEE7F0E"),id=0};var v=store.GetValue(ref key);if(v.type==19)form=v.text.ToInt64()&0xFFFFFFFF;PropVariantClear(ref v);
     key=new PropertyKey{set=new Guid("A45C254E-DF1C-4EFD-8020-67D146A850E0"),id=24};v=store.GetValue(ref key);if(v.type==31)bus=Marshal.PtrToStringUni(v.text)??"";PropVariantClear(ref v);
     if(!RealMic(form,bus))continue;}
    var iid=typeof(IEndpointVolume).GUID;var m=new Mic{Id=id,Main=chosen,Volume=(IEndpointVolume)d.Activate(ref iid,23,IntPtr.Zero)};m.Volume.RegisterControlChangeNotify(events);mics.Add(m);
   }catch(COMException){}
   micsKnown=true;}
  // 4 is a microphone, 5 a headset.
  public static bool RealMic(long form,string bus){return (form==4||form==5)&&!new[]{"ROOT","SWD","SW"}.Contains(bus.ToUpperInvariant());}
  static void LookMics(){
   bool here=mics.Count>0,off=here&&mics.All(m=>m.Volume.GetMute());if(here==MicHere&&off==MicOff)return;MicHere=here;MicOff=off;
   ui.BeginInvoke(new Action(delegate{var c=MicChanged;if(c!=null)c();}));}
  // A microphone that was silent before stays silent afterwards.
  public static void ToggleMic(Action<bool> done){
   work.Add(delegate{
    Connect();if(!micsKnown)ListMics();if(mics.Count==0)return;
    bool off=!mics.All(m=>m.Volume.GetMute());var held=Held();
    if(off){held=mics.Where(m=>m.Volume.GetMute()?held.Contains(m.Id):true).Select(m=>m.Id).ToList();foreach(var m in mics)m.Volume.SetMute(true,ref context);try{File.WriteAllLines(HeldFile,held);}catch{}}
    else{foreach(var m in mics)if(m.Main||held.Contains(m.Id)||!mics.Any(x=>x.Main))m.Volume.SetMute(false,ref context);try{File.Delete(HeldFile);}catch{}}
    LookMics();bool now=MicOff;if(done!=null)ui.BeginInvoke(new Action(()=>done(now)));});}
 }

 static string MicRed{get{return opt.Theme==1?"#D92D20":"#FF6259";}}
 static void SwitchMic(){Sound.ToggleMic(TellMic);}
 static void TellMic(bool off){
  var b=Here();
  // During a game the capsule is not on the screen, so two quiet notes answer: down is off, up is on.
  if(b==null||!opt.Island){if(!testing)Chime(off?new[]{660,440}:new[]{440,660});return;}
  b.Say("mic",Symbol(off?"\uEC54":"\uE720",18,off?MicRed:opt.Theme==1?"#20263B":"#FFFFFF"),off?"Микрофон выключен":"Микрофон включён",off?"Для всех программ":null,-1);}
 static byte[] Notes(int[] tones){
  const int rate=44100,each=rate/11;var s=new MemoryStream();var w=new BinaryWriter(s);int bytes=tones.Length*each*2;
  w.Write(0x46464952);w.Write(36+bytes);w.Write(0x45564157);w.Write(0x20746D66);w.Write(16);w.Write((short)1);w.Write((short)1);w.Write(rate);w.Write(rate*2);w.Write((short)2);w.Write((short)16);w.Write(0x61746164);w.Write(bytes);
  foreach(int tone in tones)for(int i=0;i<each;i++)w.Write((short)(3600*Math.Sin(2*Math.PI*tone*i/rate)*Math.Sin(Math.PI*i/each)));
  return s.ToArray();}
 static void Chime(int[] tones){ThreadPool.QueueUserWorkItem(delegate{try{using(var p=new System.Media.SoundPlayer(new MemoryStream(Notes(tones))))p.PlaySync();}catch{}});}

 partial class Status{
  TextBlock mic;
  Border MicButton(){
   mic=Glyph("\uE720");var b=ControlBox(mic,40,"Микрофон для всех программ: включить или выключить"+(opt.MicKey&&!taken.Contains(KeyMic)?" (Ctrl + Alt + X)":""),SwitchMic);
   AutomationProperties.SetName(b,"Микрофон");MicLook();return b;}
  public void MicLook(){if(mic==null)return;bool off=Sound.MicOff;mic.Text=off?"\uEC54":"\uE720";mic.Foreground=Paint(off?MicRed:ink);}
#if TEST
  public string MicSign{get{return mic==null?null:mic.Text+mic.Foreground;}}
#endif
 }
}

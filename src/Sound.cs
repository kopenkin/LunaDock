using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Diagnostics;
using System.Collections.Generic;
using System.Collections.Concurrent;
using System.Runtime.InteropServices;
using System.Windows.Threading;

// Windows Core Audio. All calls run on one background thread, so a busy audio service never stops the dock.
partial class Luna{
 [StructLayout(LayoutKind.Sequential)]struct PropertyKey{public Guid set;public int id;}
 [StructLayout(LayoutKind.Explicit,Size=24)]struct PropVariant{[FieldOffset(0)]public short type;[FieldOffset(8)]public IntPtr text;}
 [DllImport("ole32.dll")]static extern int PropVariantClear(ref PropVariant v);

 [ComImport,Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]class DeviceEnumeratorClass{}
 [ComImport,Guid("870AF99C-171D-4F9E-AF0D-E63DF40C2BC9")]class PolicyConfigClass{}
 [ComImport,Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface IDeviceEnumerator{
  IDeviceCollection EnumAudioEndpoints(int flow,int states);
  [PreserveSig]int GetDefaultAudioEndpoint(int flow,int role,out IDevice device);
  IDevice GetDevice([MarshalAs(UnmanagedType.LPWStr)]string id);
  void RegisterEndpointNotificationCallback(IDeviceEvents events);
  void UnregisterEndpointNotificationCallback(IDeviceEvents events);
 }
 [ComImport,Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface IDeviceCollection{int GetCount();IDevice Item(int index);}
 [ComImport,Guid("D666063F-1587-4E43-81F1-B948E807363F"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface IDevice{
  [return:MarshalAs(UnmanagedType.IUnknown)]object Activate(ref Guid iid,int context,IntPtr options);
  IPropertyStore OpenPropertyStore(int access);
  [return:MarshalAs(UnmanagedType.LPWStr)]string GetId();
  int GetState();
 }
 [ComImport,Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface IPropertyStore{int GetCount();PropertyKey GetAt(int index);PropVariant GetValue(ref PropertyKey key);}
 [ComImport,Guid("7991EEC9-7E89-4D85-8390-6C703CEC60C0"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface IDeviceEvents{
  void OnDeviceStateChanged([MarshalAs(UnmanagedType.LPWStr)]string id,int state);
  void OnDeviceAdded([MarshalAs(UnmanagedType.LPWStr)]string id);
  void OnDeviceRemoved([MarshalAs(UnmanagedType.LPWStr)]string id);
  void OnDefaultDeviceChanged(int flow,int role,[MarshalAs(UnmanagedType.LPWStr)]string id);
  void OnPropertyValueChanged([MarshalAs(UnmanagedType.LPWStr)]string id,PropertyKey key);
 }
 [ComImport,Guid("657804FA-D6AD-4496-8A60-352752AF4F89"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface IVolumeEvents{void OnNotify(IntPtr data);}
 [ComImport,Guid("5CDF2C82-841E-4546-9722-0CF74078229A"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface IEndpointVolume{
  void RegisterControlChangeNotify(IVolumeEvents events);
  void UnregisterControlChangeNotify(IVolumeEvents events);
  int GetChannelCount();
  void SetMasterVolumeLevel(float level,ref Guid context);
  void SetMasterVolumeLevelScalar(float level,ref Guid context);
  float GetMasterVolumeLevel();
  float GetMasterVolumeLevelScalar();
  void SetChannelVolumeLevel(int channel,float level,ref Guid context);
  void SetChannelVolumeLevelScalar(int channel,float level,ref Guid context);
  float GetChannelVolumeLevel(int channel);
  float GetChannelVolumeLevelScalar(int channel);
  void SetMute([MarshalAs(UnmanagedType.Bool)]bool mute,ref Guid context);
  [return:MarshalAs(UnmanagedType.Bool)]bool GetMute();
 }
 [ComImport,Guid("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface ISessionManager{IntPtr GetAudioSessionControl(IntPtr id,int flags);IntPtr GetSimpleAudioVolume(IntPtr id,int flags);ISessionEnumerator GetSessionEnumerator();}
 [ComImport,Guid("E2F5BB11-0570-40CA-ACDD-3AA01277DEE8"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface ISessionEnumerator{int GetCount();[return:MarshalAs(UnmanagedType.IUnknown)]object GetSession(int index);}
 [ComImport,Guid("BFB7FF88-7239-4FC9-8FA2-07C950BE9C6D"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface ISession{
  int GetState();
  IntPtr GetDisplayName();void SetDisplayName(IntPtr name,IntPtr context);
  IntPtr GetIconPath();void SetIconPath(IntPtr path,IntPtr context);
  Guid GetGroupingParam();void SetGroupingParam(IntPtr group,IntPtr context);
  void RegisterAudioSessionNotification(IntPtr events);void UnregisterAudioSessionNotification(IntPtr events);
  IntPtr GetSessionIdentifier();IntPtr GetSessionInstanceIdentifier();
  [PreserveSig]int GetProcessId(out uint pid);
  [PreserveSig]int IsSystemSoundsSession();
 }
 [ComImport,Guid("87CE5498-68D6-44E5-9215-6DA47EF883D8"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface ISimpleVolume{
  void SetMasterVolume(float level,ref Guid context);float GetMasterVolume();
  void SetMute([MarshalAs(UnmanagedType.Bool)]bool mute,ref Guid context);
  [return:MarshalAs(UnmanagedType.Bool)]bool GetMute();
 }
 // Windows has no public call for choosing the default device. This is the one its own settings use.
 [ComImport,Guid("F8679F50-850A-41CF-9C72-430F290290C8"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface IPolicyConfig{
  void GetMixFormat();void GetDeviceFormat();void ResetDeviceFormat();void SetDeviceFormat();void GetProcessingPeriod();
  void SetProcessingPeriod();void GetShareMode();void SetShareMode();void GetPropertyValue();void SetPropertyValue();
  [PreserveSig]int SetDefaultEndpoint([MarshalAs(UnmanagedType.LPWStr)]string id,int role);
 }

 static partial class Sound{
  public sealed class Device{public string Id,Name;public bool Current;}
  public sealed class App{public string Key,Name,Image;public float Volume;public bool Mute;}
  public sealed class State{
   public bool Available,Mute;public float Volume;
   public List<Device> Devices=new List<Device>();public List<App> Apps=new List<App>();
   public int Percent{get{return (int)Math.Round(Volume*100);}}
  }
  public static volatile State Now=new State();
  // Raised on the interface thread.
  public static event Action Changed;

  sealed class Events:IDeviceEvents,IVolumeEvents{
   public void OnNotify(IntPtr data){Ask(false);}
   public void OnDeviceStateChanged(string id,int state){Ask(true);}
   public void OnDeviceAdded(string id){Ask(true);}
   public void OnDeviceRemoved(string id){Ask(true);}
   public void OnDefaultDeviceChanged(int flow,int role,string id){Ask(true);}
   public void OnPropertyValueChanged(string id,PropertyKey key){}
  }
  static readonly BlockingCollection<Action> work=new BlockingCollection<Action>();
  static readonly Events events=new Events();
  static readonly Dictionary<string,string> names=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
  static Dispatcher ui;static IDeviceEnumerator devices;static IDevice device;static IEndpointVolume endpoint;static string deviceId;
  static Guid context=new Guid("6E1D7A52-9C0B-4F0E-8E43-4C554E41444B");
  static int asked,askedDevices,detail,failures;
  static float wanted;static int wantedSet;

  public static void Start(){
   if(ui!=null)return;ui=Dispatcher.CurrentDispatcher;
   var thread=new Thread(Loop){IsBackground=true,Name="Luna sound"};thread.SetApartmentState(ApartmentState.MTA);thread.Start();
   Ask(true);
  }
  static void Loop(){
   foreach(var job in work.GetConsumingEnumerable()){
    try{job();failures=0;}
    catch(Exception ex){
     // The service may have restarted or the device is gone. The next request connects again.
     if(++failures<=3)Log.Write("sound: "+ex.GetType().Name+" "+ex.HResult.ToString("X8"));
     Close();ForgetMics();devices=null;Publish(new State());
    }
   }
  }
  // Many notifications in a row become a single pass.
  static void Ask(bool deviceList){
   if(deviceList)Interlocked.Exchange(ref askedDevices,1);
   if(Interlocked.Exchange(ref asked,1)==0)work.Add(Refresh);
  }
  public static void Update(bool withApps){Interlocked.Exchange(ref detail,withApps?1:0);Ask(false);}

  static void Close(){
   if(endpoint!=null)try{endpoint.UnregisterControlChangeNotify(events);}catch{}
   endpoint=null;device=null;deviceId=null;
  }
  static void Connect(){
   if(devices==null){devices=(IDeviceEnumerator)new DeviceEnumeratorClass();devices.RegisterEndpointNotificationCallback(events);askedDevices=1;}
   IDevice current;int hr=devices.GetDefaultAudioEndpoint(0,1,out current);
   if(hr!=0||current==null){Close();return;}
   string id=current.GetId();if(id==deviceId&&endpoint!=null)return;
   Close();var iid=typeof(IEndpointVolume).GUID;
   endpoint=(IEndpointVolume)current.Activate(ref iid,23,IntPtr.Zero);device=current;deviceId=id;
   endpoint.RegisterControlChangeNotify(events);
  }
  static void Refresh(){
   Interlocked.Exchange(ref asked,0);
   Connect();
   bool list=Interlocked.Exchange(ref askedDevices,0)!=0;if(list||!micsKnown)ListMics();LookMics();
   var old=Now;var next=new State{Devices=old.Devices,Apps=old.Apps};
   if(list||next.Devices.Count==0||next.Devices.Any(d=>d.Current!=(d.Id==deviceId)))next.Devices=ListDevices();
   if(endpoint!=null){next.Available=true;next.Volume=endpoint.GetMasterVolumeLevelScalar();next.Mute=endpoint.GetMute();}
   // A change that is still waiting in the queue is newer than what the device reports.
   if(Volatile.Read(ref wantedSet)!=0)next.Volume=Volatile.Read(ref wanted);
   if(detail!=0)next.Apps=ListApps();
   Publish(next);
  }
  static void Publish(State next){
   Now=next;ui.BeginInvoke(DispatcherPriority.Normal,new Action(delegate{var c=Changed;if(c!=null)c();}));}
  static List<Device> ListDevices(){
   var list=new List<Device>();if(devices==null)return list;
   var all=devices.EnumAudioEndpoints(0,1);int n=all.GetCount();
   for(int i=0;i<n;i++){
    var d=all.Item(i);string id=d.GetId(),name="";
    var key=new PropertyKey{set=new Guid("A45C254E-DF1C-4EFD-8020-67D146A850E0"),id=14};
    try{var v=d.OpenPropertyStore(0).GetValue(ref key);if(v.type==31)name=Marshal.PtrToStringUni(v.text);PropVariantClear(ref v);}catch{}
    list.Add(new Device{Id=id,Name=String.IsNullOrEmpty(name)?"Устройство "+(i+1):name,Current=id==deviceId});
   }
   return list.OrderBy(d=>d.Name).ToList();
  }

  // Calls the action for every living session: its key, program path and volume control.
  static void Sessions(Action<string,string,ISimpleVolume> each){
   if(device==null)return;
   var iid=typeof(ISessionManager).GUID;var manager=(ISessionManager)device.Activate(ref iid,23,IntPtr.Zero);
   var list=manager.GetSessionEnumerator();int n=list.GetCount();
   for(int i=0;i<n;i++)try{
    var raw=list.GetSession(i);var s=(ISession)raw;if(s.GetState()==2)continue;
    uint pid;s.GetProcessId(out pid);
    if(s.IsSystemSoundsSession()==0||pid==0){each("",null,(ISimpleVolume)raw);continue;}
    string image=ImageOf(pid);if(image==null)continue;
    image=MainProgram(image);each(image.ToLowerInvariant(),image,(ISimpleVolume)raw);
   }catch(COMException){}
  }
  static string NameOf(string image){
   string name;if(names.TryGetValue(image,out name))return name;
   try{name=FileVersionInfo.GetVersionInfo(image).FileDescription;}catch{}
   if(String.IsNullOrWhiteSpace(name))name=Path.GetFileNameWithoutExtension(image);
   return names[image]=name.Trim();
  }
  static List<App> ListApps(){
   var apps=new Dictionary<string,App>();
   Sessions((key,image,volume)=>{
    App a;float level=volume.GetMasterVolume();bool mute=volume.GetMute();
    // An application may have several streams. They are shown and changed together.
    if(apps.TryGetValue(key,out a)){a.Volume=Math.Max(a.Volume,level);a.Mute&=mute;}
    else apps[key]=new App{Key=key,Image=image,Name=image==null?"Системные звуки":NameOf(image),Volume=level,Mute=mute};});
   return apps.Values.OrderBy(a=>a.Key==""?1:0).ThenBy(a=>a.Name).ToList();
  }

  static float Limit(double v){return (float)Math.Max(0,Math.Min(1,v));}
  // The number on screen follows the hand at once, the device follows from the background thread.
  public static void SetVolume(double level){
   var s=Now;if(!s.Available)return;
   level=Limit(level);bool unmute=s.Mute&&level>0;
   Now=new State{Available=true,Volume=(float)level,Mute=s.Mute&&!unmute,Devices=s.Devices,Apps=s.Apps};
   Volatile.Write(ref wanted,(float)level);
   if(Interlocked.Exchange(ref wantedSet,1)==0)work.Add(delegate{
    Interlocked.Exchange(ref wantedSet,0);Connect();if(endpoint==null)return;
    endpoint.SetMasterVolumeLevelScalar(Volatile.Read(ref wanted),ref context);});
   if(unmute)work.Add(delegate{if(endpoint!=null)endpoint.SetMute(false,ref context);});
   var c=Changed;if(c!=null)c();
  }
  public static void Nudge(int steps){SetVolume((Now.Percent+steps*2)/100.0);}
  public static void ToggleMute(){
   var s=Now;if(!s.Available)return;bool mute=!s.Mute;
   work.Add(delegate{Connect();if(endpoint!=null)endpoint.SetMute(mute,ref context);Ask(false);});
  }
  static int nudge;static string nudged;
  // Quick turns of the wheel over one icon are added up and sent together.
  public static void NudgeApp(string process,int steps,Action<bool,double> done){
   if(nudged!=process){nudged=process;Interlocked.Exchange(ref nudge,0);}
   if(Interlocked.Add(ref nudge,steps)!=steps)return;
   work.Add(delegate{
    int by=Interlocked.Exchange(ref nudge,0);Connect();var mine=new List<ISimpleVolume>();
    Sessions((k,image,volume)=>{if(image!=null&&String.Equals(Path.GetFileNameWithoutExtension(image),process,StringComparison.OrdinalIgnoreCase))mine.Add(volume);});
    double level=0;
    if(mine.Count>0){level=Limit(Math.Round(mine.Max(v=>v.GetMasterVolume())*100+by*4)/100);foreach(var v in mine){v.SetMasterVolume((float)level,ref context);if(by>0)v.SetMute(false,ref context);}}
    ui.BeginInvoke(new Action(delegate{done(mine.Count>0,level);}));});
  }
  public static void SetApp(string key,double level,bool mute){
   float v=Limit(level);
   work.Add(delegate{Connect();Sessions((k,image,volume)=>{if(k!=key)return;volume.SetMasterVolume(v,ref context);volume.SetMute(mute,ref context);});});
  }
  // All three roles, the same as choosing the device in Windows.
  public static void Use(string id){
   work.Add(delegate{
    var policy=(IPolicyConfig)new PolicyConfigClass();
    for(int role=0;role<3;role++){int hr=policy.SetDefaultEndpoint(id,role);if(hr!=0){Log.Write("sound device not changed: "+hr.ToString("X8"));break;}}
    Marshal.ReleaseComObject(policy);Ask(true);});
  }
#if TEST
  public static void Drain(){using(var done=new ManualResetEventSlim()){work.Add(done.Set);done.Wait(5000);}}
#endif
 }
}

using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Windows.Media.Imaging;
using System.Xml.Serialization;

public class Options{
 public int Size=52,Gap=11,Inset=10,Zoom=22,Opacity=87,Theme=0,Edge=0,Align=1,Hide=1;
 public bool GenieEffect=true,SoftFade=true;
 public bool Replace=false,Reserve=false,StartPanel=true,Previews=true,Live=true,Acrylic=true;
 public bool Split=false,Primary=false,Dots=true,Tips=true,Magnify=false,Clock=true;
 public bool OpenHere=true,DotsHere=false,Media=true,Bounce=true,AutoCheck=true;
 public bool Island=true,LanguageSign=true,Bell=true,Bin=true,NetSpeed=false;public string City="";
 // Icons on phone tiles: 0 follow the theme, 1 light, 2 dark.
 // Look: Auto 1 follows Windows, 2 uses Tint. Accent 0 usual, 1 Windows, 2 cover, 3 AccentColor.
 public int Auto=0,Accent=0,Tiles=0,Mark=0,Speed=1,Snow=0,OtherSize=100,PeekSize=1,Icons=0,StackSide=0;public string Tint="#2B3A55",AccentColor="#AC98FF";
 public bool ActiveAccent=false,Labels=false,Divider=false,ClockSeconds=false,HideDate=false;
 public bool SnipKey=true,SwitchKey=true,MicKey=true,AimKey=true,Shelf=true,Agents=false,Arrivals=true,Stacks=false,ClickNext=false,Recent=false,CapsSign=true,Hop=true,Weeks=false;
 // Combinations: Alt 1, Ctrl 2, Shift 4 in the upper byte, the key in the lower one.
 public int SnipCombo=0x353,SwitchCombo=0x1C0,MicCombo=0x358,AimCombo=0x350;
 // Bin and folders: 0 drawn by Luna, 1 of Windows, 2 raised.
 public int IconPack=0;
 // The aim: 0 cross, 1 cross with a dot, 2 dot, 3 circle.
 public int AimShape=0,AimSize=1;public string AimColor="#FF453A";
 // Order of the right block and what is hidden in it.
 public string Block="tray,usb,lang,net,snip,mic,sound,bell,clock,gear,desk",BlockHidden="";
 public int Round=65,Shade=29;
 public static Options Read(string file){
  using(var f=File.OpenRead(file))return (Options)new XmlSerializer(typeof(Options)).Deserialize(f);}
 public static Options Load(string folder){
  foreach(string name in new[]{"style.xml","style.bak"}){
   if(!File.Exists(folder+name))continue;
   try{var o=Read(folder+name);if(name!="style.xml")Log.Write("settings recovered from the last good copy");return o;}
   catch(Exception ex){Log.Write(name+" is damaged: "+ex.GetType().Name);}
  }
  return new Options();
 }
 public void Store(string folder){
  using(var f=File.Create(folder+"style.tmp")){new XmlSerializer(typeof(Options)).Serialize(f,this);f.Flush(true);}
  Read(folder+"style.tmp");
  Profile.Swap(folder+"style.tmp",folder+"style.xml",folder+"style.bak",()=>{Read(folder+"style.xml");});
 }
}

// Pins belong to Luna: shortcuts are copied into the profile, so nothing depends on the Windows taskbar.
// Fields of a pin: title, target, icon, process name, original shortcut (optional), folder it belongs to (optional).
static class Profile{
 public const int Limit=24;
 const string Header="#luna-pins 2 ";
 static string Shortcuts{get{return Paths.Data+@"Shortcuts\";}}
 static string PinFile{get{return Paths.Data+"pins.tsv";}}
 static string PinCopy{get{return Paths.Data+"pins.bak";}}

 // Replaces a file in one step. The old version becomes the backup only while it is still readable.
 public static void Swap(string fresh,string file,string backup,Action check){
  if(!File.Exists(file)){File.Move(fresh,file);return;}
  bool good=true;try{check();}catch{good=false;}
  File.Replace(fresh,file,good?backup:null);
 }
 // Applications inside folders, by the identifier of the folder.
 public static Dictionary<string,List<string[]>> Groups=new Dictionary<string,List<string[]>>();
 public static List<string[]> Parse(string[] lines){
  int count=-1,first=0;
  if(lines.Length>0&&lines[0].StartsWith(Header)){count=int.Parse(lines[0].Substring(Header.Length));first=1;}
  var list=lines.Skip(first).Where(l=>l.Length>0).Select(l=>l.Split('\t')).Where(a=>a.Length>=4).Take(400).ToList();
  if(count>=0?list.Count!=count:list.Count==0)throw new InvalidDataException("incomplete list of pins");
  foreach(var p in list)for(int i=1;i<3;i++)if(p[i].StartsWith(@"Shortcuts\",StringComparison.OrdinalIgnoreCase))p[i]=Paths.Data+p[i];
  return list;
 }
 static string Portable(string path){
  return path.StartsWith(Shortcuts,StringComparison.OrdinalIgnoreCase)?path.Substring(Paths.Data.Length):path;}

 public static List<string[]> LoadPins(){
  foreach(string file in new[]{PinFile,PinCopy}){
   if(!File.Exists(file))continue;
   try{
    var list=Parse(File.ReadAllLines(file));
    if(file==PinCopy){Log.Write("pins recovered from the last good copy");if(File.Exists(PinFile))File.Copy(PinFile,Paths.Data+"pins.damaged",true);}
    return Take(list,file==PinCopy);
   }catch(Exception ex){Log.Write(Path.GetFileName(file)+" is damaged: "+ex.Message);}
  }
 return Take(Import());
 }
 // Copies outside shortcuts, puts applications into their folders and stores the result.
 public static List<string[]> Take(List<string[]> rows,bool store=true){
  Refresh(rows);
  var top=new List<string[]>();var groups=new Dictionary<string,List<string[]>>();
  foreach(var p in rows)if(p[1].StartsWith("group:",StringComparison.Ordinal))groups[p[1].Substring(6)]=new List<string[]>();
  foreach(var p in rows){List<string[]> g;if(p.Length>5&&groups.TryGetValue(p[5],out g))g.Add(p.Take(5).ToArray());else top.Add(p.Length>5?p.Take(5).ToArray():p);}
  Groups=groups;if(store)SavePins(top);return top;
 }
 // First start: take over the list and look of Luna Dock 1.x. Its own files stay as they are.
 static List<string[]> Import(){
  string old=Paths.Root+"pins.tsv";
  if(File.Exists(old))try{
   var list=Parse(File.ReadAllLines(old));
   File.Copy(old,Paths.Data+"pins-1.x.tsv",true);
   Log.Write("imported "+list.Count+" pins");return list;
  }catch(Exception ex){Log.Write("old pins not imported: "+ex.Message);}
  string explorer=Environment.GetFolderPath(Environment.SpecialFolder.Windows)+@"\explorer.exe";
  string downloads=Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)+@"\Downloads";
  return new List<string[]>{new[]{"Проводник",explorer,explorer,"-"},new[]{"Загрузки",downloads,downloads,"-"}};
 }
 public static Options LoadOptions(){
  if(!File.Exists(Paths.Data+"style.xml")&&!File.Exists(Paths.Data+"style.bak")){
   var first=File.Exists(Paths.Root+"style.xml")?Options.Load(Paths.Root):new Options();
   first.Store(Paths.Data);return first;
  }
  return Options.Load(Paths.Data);
 }
 public static void SavePins(List<string[]> pins){
  string temp=Paths.Data+"pins.tmp";
  var rows=pins.ToList();
  foreach(var p in pins){List<string[]> g;if(p[1].StartsWith("group:",StringComparison.Ordinal)&&Groups.TryGetValue(p[1].Substring(6),out g))
   rows.AddRange(g.Select(c=>new[]{c[0],c[1],c[2],c[3],c.Length>4?c[4]:"",p[1].Substring(6)}));}
  var lines=new List<string>{Header+rows.Count};
  lines.AddRange(rows.Select(p=>String.Join("\t",p.Select((v,i)=>i==1||i==2?Portable(v):v))));
  using(var f=File.Create(temp)){
   var bytes=new UTF8Encoding(false).GetBytes(String.Join("\r\n",lines)+"\r\n");f.Write(bytes,0,bytes.Length);f.Flush(true);}
  Parse(File.ReadAllLines(temp));
  Swap(temp,PinFile,PinCopy,()=>Parse(File.ReadAllLines(PinFile)));
 }

 static bool IsLink(string path){return path.EndsWith(".lnk",StringComparison.OrdinalIgnoreCase)||path.EndsWith(".url",StringComparison.OrdinalIgnoreCase);}
 // Copies outside shortcuts and picks up changes made by application updates.
 static void Refresh(List<string[]> pins){
  for(int i=0;i<pins.Count;i++)try{pins[i]=Adopt(pins[i]);}catch(Exception ex){Log.Write("shortcut not copied: "+ex.GetType().Name);}
 }
 public static string[] Adopt(string[] p){
  if(!IsLink(p[1]))return p;
  if(p[1].StartsWith(Shortcuts,StringComparison.OrdinalIgnoreCase)){
   if(p.Length>4&&File.Exists(p[4])&&(!File.Exists(p[1])||File.GetLastWriteTimeUtc(p[4])>File.GetLastWriteTimeUtc(p[1])))File.Copy(p[4],p[1],true);
   return p;
  }
  if(!File.Exists(p[1]))return p;
  Directory.CreateDirectory(Shortcuts);
  string name=Path.GetFileNameWithoutExtension(p[1]),ext=Path.GetExtension(p[1]),copy=Shortcuts+name+ext;
  for(int n=2;File.Exists(copy)&&!Same(copy,p[1]);n++)copy=Shortcuts+name+" "+n+ext;
  File.Copy(p[1],copy,true);
  string icon=p[2].Equals(p[1],StringComparison.OrdinalIgnoreCase)?copy:p[2];
  return p.Length>5?new[]{p[0],copy,icon,p[3],p[1],p[5]}:new[]{p[0],copy,icon,p[3],p[1]};
 }
 static bool Same(string a,string b){
  return new FileInfo(a).Length==new FileInfo(b).Length&&File.ReadAllBytes(a).SequenceEqual(File.ReadAllBytes(b));}
 public static bool Contains(List<string[]> pins,string path){
  return pins.Any(p=>p[1].Equals(path,StringComparison.OrdinalIgnoreCase)||p.Length>4&&p[4].Equals(path,StringComparison.OrdinalIgnoreCase));}

 // Store applications live in a folder with the version in its name. Find the folder of the installed version.
 public static string CurrentPackagePath(string path){
  if(File.Exists(path))return path;
  int at=path.IndexOf(@"\WindowsApps\",StringComparison.OrdinalIgnoreCase);if(at<0)return path;
  string rest=path.Substring(at+13);int slash=rest.IndexOf('\\');if(slash<0)return path;
  string folder=rest.Substring(0,slash);int name=folder.IndexOf('_'),id=folder.LastIndexOf('_');if(name<0||id<=name)return path;
  using(var key=Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Classes\Local Settings\Software\Microsoft\Windows\CurrentVersion\AppModel\Repository\Packages")){
   if(key==null)return path;
   foreach(string package in key.GetSubKeyNames()){
    if(!package.StartsWith(folder.Substring(0,name+1),StringComparison.OrdinalIgnoreCase)||!package.EndsWith(folder.Substring(id),StringComparison.OrdinalIgnoreCase))continue;
    using(var info=key.OpenSubKey(package)){
     string home=info==null?null:info.GetValue("PackageRootFolder") as string;
     if(home!=null&&File.Exists(home+rest.Substring(slash)))return home+rest.Substring(slash);
    }
   }
  }
  return path;
 }
 // Last known picture of an icon, used when its file is temporarily gone.
 static string IconFile(string key){
  using(var md5=MD5.Create())return Paths.Data+@"IconCache\"+BitConverter.ToString(md5.ComputeHash(Encoding.UTF8.GetBytes(key.ToLowerInvariant()))).Replace("-","")+".png";}
 public static void KeepIcon(string key,BitmapSource image){
  try{
   string file=IconFile(key);Directory.CreateDirectory(Path.GetDirectoryName(file));
   var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(image));
   using(var memory=new MemoryStream()){
    encoder.Save(memory);var bytes=memory.ToArray();
    if(!File.Exists(file)||!File.ReadAllBytes(file).SequenceEqual(bytes))File.WriteAllBytes(file,bytes);
   }
  }catch{}
 }
 public static BitmapSource KeptIcon(string key){
  try{
   string file=IconFile(key);if(!File.Exists(file))return null;
   var png=new BitmapImage();png.BeginInit();png.CacheOption=BitmapCacheOption.OnLoad;png.UriSource=new Uri(file);png.EndInit();png.Freeze();return png;
  }catch{return null;}
 }
}

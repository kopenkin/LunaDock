using System;
using System.IO;
using System.Text;
using System.Security.Cryptography;

// Shared by LunaDock.exe and LunaShell.exe.
static class Paths{
 public static readonly string Root=AppDomain.CurrentDomain.BaseDirectory;
 public static readonly string Data;
 // Empty for the normal profile. Test profiles get their own kernel object names.
 public static readonly string Tag="";
 static Paths(){
  Data=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"LunaDock");
  var args=Environment.GetCommandLineArgs();
  int at=Array.IndexOf(args,"--profile");
  if(at>0&&at+1<args.Length){
   Data=Path.GetFullPath(args[at+1]).TrimEnd('\\');
   using(var md5=MD5.Create())Tag="_"+BitConverter.ToString(md5.ComputeHash(Encoding.UTF8.GetBytes(Data.ToLowerInvariant())),0,4).Replace("-","");
  }
  Data+=@"\";
  Directory.CreateDirectory(Data);
 }
 public static string ProfileArgument{get{return Tag==""?"":" --profile \""+Data.TrimEnd('\\')+"\"";}}
 // The marker survives restarts: the Windows taskbar stays until the user enables replacement again.
 public static string SafeMarker{get{return Data+"safe-mode";}}
 public static string Kernel(string name){return @"Local\"+name+Tag;}
 public static string PulseName(int pid){return @"Local\LunaPulse_"+pid;}
}

// Small rotating log. Window titles and document names are never written here.
static class Log{
 static readonly object gate=new object();
 public static string Name="dock";
 public static void Write(string text){
  try{lock(gate){
   string file=Paths.Data+Name+".log";
   var info=new FileInfo(file);
   if(info.Exists&&info.Length>256*1024){File.Copy(file,Paths.Data+Name+".old.log",true);File.Delete(file);}
   File.AppendAllText(file,DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff")+"  "+text+Environment.NewLine);
  }}catch{}
 }
}

// Shared memory between the dock and its guard: heartbeat one way, shell mode the other.
sealed class Pulse:IDisposable{
 public const int Normal=0,Replacing=1,Safe=2,Suspended=3;
 readonly System.IO.MemoryMappedFiles.MemoryMappedFile map;
 readonly System.IO.MemoryMappedFiles.MemoryMappedViewAccessor view;
 public Pulse(int pid,bool create){
  map=create?System.IO.MemoryMappedFiles.MemoryMappedFile.CreateOrOpen(Paths.PulseName(pid),64)
            :System.IO.MemoryMappedFiles.MemoryMappedFile.OpenExisting(Paths.PulseName(pid));
  view=map.CreateViewAccessor(0,64);
 }
 public int Beat{get{return view.ReadInt32(0);}set{view.Write(0,value);}}
 public bool Ready{get{return view.ReadInt32(4)!=0;}set{view.Write(4,value?1:0);}}
 public int Mode{get{return view.ReadInt32(8);}set{view.Write(8,value);}}
 public void Dispose(){view.Dispose();map.Dispose();}
}

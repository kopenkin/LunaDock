using System;
using System.Linq;
using System.Text;
using System.Diagnostics;
using System.Runtime.InteropServices;

// Starts the guard as a child of Explorer. Ending the dock together with its children, as Task Manager
// does, then leaves the guard alive, and it gives the Windows taskbar back.
static class Detach{
 [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]struct Startup{
  public int size;public string reserved,desktop,title;public int x,y,w,h,cols,rows,fill,flags;public short show,extra;public IntPtr extraData,input,output,error,attributes;}
 [StructLayout(LayoutKind.Sequential)]struct Made{public IntPtr process,thread;public int pid,tid;}
 [DllImport("kernel32.dll",SetLastError=true)]static extern bool InitializeProcThreadAttributeList(IntPtr list,int count,int flags,ref IntPtr size);
 [DllImport("kernel32.dll",SetLastError=true)]static extern bool UpdateProcThreadAttribute(IntPtr list,uint flags,IntPtr attribute,IntPtr value,IntPtr size,IntPtr before,IntPtr returned);
 [DllImport("kernel32.dll")]static extern void DeleteProcThreadAttributeList(IntPtr list);
 [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]static extern bool CreateProcess(string file,StringBuilder command,IntPtr a,IntPtr b,bool inherit,uint flags,IntPtr environment,string folder,ref Startup startup,out Made made);
 [DllImport("kernel32.dll",SetLastError=true)]static extern IntPtr OpenProcess(uint access,bool inherit,int pid);
 [DllImport("kernel32.dll")]static extern bool CloseHandle(IntPtr h);
 // Null when Explorer is not there or does not allow it. The caller then starts the guard in the usual way.
 public static Process Start(string file,string arguments){
  Process shell=null;int session=Process.GetCurrentProcess().SessionId;foreach(var p in Process.GetProcessesByName("explorer"))if(shell==null&&p.SessionId==session)shell=p;else p.Dispose();if(shell==null)return null;
  IntPtr parent=IntPtr.Zero,list=IntPtr.Zero,value=IntPtr.Zero;bool ready=false;
  try{
   parent=OpenProcess(0x80,false,shell.Id);if(parent==IntPtr.Zero)return null;
   IntPtr size=IntPtr.Zero;InitializeProcThreadAttributeList(IntPtr.Zero,1,0,ref size);list=Marshal.AllocHGlobal(size);if(!(ready=InitializeProcThreadAttributeList(list,1,0,ref size)))return null;
   value=Marshal.AllocHGlobal(IntPtr.Size);Marshal.WriteIntPtr(value,parent);if(!UpdateProcThreadAttribute(list,0,new IntPtr(0x20000),value,new IntPtr(IntPtr.Size),IntPtr.Zero,IntPtr.Zero))return null;
   var s=new Startup{attributes=list};s.size=Marshal.SizeOf(typeof(Startup));Made m;
   if(!CreateProcess(file,new StringBuilder("\""+file+"\" "+arguments),IntPtr.Zero,IntPtr.Zero,false,0x08080000,IntPtr.Zero,System.IO.Path.GetDirectoryName(file),ref s,out m))return null;
   CloseHandle(m.thread);try{var made=Process.GetProcessById(m.pid);var keep=made.Handle;return made;}finally{CloseHandle(m.process);}
  }catch(Exception ex){Log.Write("independent start failed: "+ex.GetType().Name);return null;}
  finally{if(ready)DeleteProcThreadAttributeList(list);if(list!=IntPtr.Zero)Marshal.FreeHGlobal(list);if(value!=IntPtr.Zero)Marshal.FreeHGlobal(value);if(parent!=IntPtr.Zero)CloseHandle(parent);shell.Dispose();}
 }
}

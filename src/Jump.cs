using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using IStream=System.Runtime.InteropServices.ComTypes.IStream;
using IPersistFile=System.Runtime.InteropServices.ComTypes.IPersistFile;

// Commands and recent files that applications give to Windows for the menu of their icon.
partial class Luna{
 [ComImport,Guid("86BEC222-30F2-47E0-9F25-60D11CD75C28")]class DocumentListsClass{}
 [ComImport,Guid("3C594F9F-9F30-47A1-979A-C9E83D3D0A06"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface IDocumentLists{void SetAppID([MarshalAs(UnmanagedType.LPWStr)]string id);[return:MarshalAs(UnmanagedType.IUnknown)]object GetList(int type,uint count,ref Guid iid);}
 [ComImport,Guid("92CA9DCD-5622-4BBA-A805-5E9F541BD8C9"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface IObjectArray{uint GetCount();[return:MarshalAs(UnmanagedType.IUnknown)]object GetAt(uint i,ref Guid iid);}
 [ComImport,Guid("43826D1E-E718-42EE-BC55-A1E261C37BFE"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface IShellItem{IntPtr BindToHandler(IntPtr context,ref Guid handler,ref Guid iid);IShellItem GetParent();[PreserveSig]int GetDisplayName(uint kind,out IntPtr name);uint GetAttributes(uint mask);int Compare(IShellItem other,uint hint);}
 [ComImport,Guid("00000109-0000-0000-C000-000000000046"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface IPersistStream{void GetClassID(out Guid id);[PreserveSig]int IsDirty();void Load(IStream s);void Save(IStream s,[MarshalAs(UnmanagedType.Bool)]bool clear);long GetSizeMax();}
 [DllImport("shell32.dll",CharSet=CharSet.Unicode)]static extern int SHCreateItemFromParsingName(string path,IntPtr context,ref Guid iid,out IShellItem item);
 [DllImport("shell32.dll",CharSet=CharSet.Unicode)]static extern int SHGetPropertyStoreFromParsingName(string path,IntPtr context,int flags,ref Guid iid,out IPropertyStore store);
 [DllImport("shell32.dll")]static extern int SHGetPropertyStoreForWindow(IntPtr h,ref Guid iid,out IPropertyStore store);
 [DllImport("shlwapi.dll",CharSet=CharSet.Unicode)]static extern int SHLoadIndirectString(string source,StringBuilder text,int size,IntPtr reserved);
 [DllImport("shlwapi.dll")]static extern IStream SHCreateMemStream(byte[] data,int size);

 static string ItemName(IShellItem item,uint kind){
  IntPtr p;if(item.GetDisplayName(kind,out p)!=0||p==IntPtr.Zero)return null;
  try{return Marshal.PtrToStringUni(p);}finally{Marshal.FreeCoTaskMem(p);}}
 static string ShellName(string path){
  var iid=typeof(IShellItem).GUID;IShellItem item;return SHCreateItemFromParsingName(path,IntPtr.Zero,ref iid,out item)==0?ItemName(item,0):null;}
 static string TextOf(IPropertyStore store,string set,int id){
  var key=new PropertyKey{set=new Guid(set),id=id};var v=store.GetValue(ref key);
  try{return v.type==31?Marshal.PtrToStringUni(v.text):null;}finally{PropVariantClear(ref v);}}
 const string AppIdKey="9F4C2855-9F79-4B39-A8D0-E1D42DE1D5F3";

 static class Jump{
  public sealed class Entry{public string Title,Target;}
  public sealed class List{public List<Entry> Recent=new List<Entry>(),Tasks=new List<Entry>();}
  static readonly KeyValuePair<string,Environment.SpecialFolder>[] places={
   new KeyValuePair<string,Environment.SpecialFolder>("{7C5A40EF-A0FB-4BFC-874A-C0F2E0B9FA8E}",Environment.SpecialFolder.ProgramFilesX86),
   new KeyValuePair<string,Environment.SpecialFolder>("{6D809377-6AF0-444B-8957-A3773F02200E}",Environment.SpecialFolder.ProgramFiles),
   new KeyValuePair<string,Environment.SpecialFolder>("{1AC14E77-02E7-4E5D-B744-2EB1AE5198B7}",Environment.SpecialFolder.System),
   new KeyValuePair<string,Environment.SpecialFolder>("{F38BF404-1D43-42F2-9305-67DE0B28FC23}",Environment.SpecialFolder.Windows)};
  // Windows files these lists under a checksum of the application's identifier.
  public static string Checksum(string id){
   ulong c=ulong.MaxValue;
   foreach(byte b in Encoding.Unicode.GetBytes(id.ToUpperInvariant())){c^=b;for(int i=0;i<8;i++)c=(c&1)!=0?(c>>1)^0x92C64265D32139A4UL:c>>1;}
   return c.ToString("x");}
  static string FromPath(string exe){
   foreach(var p in places){string folder=Environment.GetFolderPath(p.Value);if(folder.Length>0&&exe.StartsWith(folder+@"\",StringComparison.OrdinalIgnoreCase))return p.Key+exe.Substring(folder.Length);}
   return exe;}
  public static List<string> Identify(string[] p,IntPtr window){
   var ids=new List<string>();var iid=typeof(IPropertyStore).GUID;IPropertyStore store;
   if(window!=IntPtr.Zero)try{if(SHGetPropertyStoreForWindow(window,ref iid,out store)==0)ids.Add(TextOf(store,AppIdKey,5));}catch{}
   string target=p[1];
   if(target.StartsWith(@"shell:AppsFolder\",StringComparison.OrdinalIgnoreCase))ids.Add(target.Substring(17));
   else if(target.EndsWith(@"\explorer.exe",StringComparison.OrdinalIgnoreCase))ids.Add("Microsoft.Windows.Explorer");
   else{
    if(target.EndsWith(".lnk",StringComparison.OrdinalIgnoreCase)){
     try{if(SHGetPropertyStoreFromParsingName(target,IntPtr.Zero,0,ref iid,out store)==0)ids.Add(TextOf(store,AppIdKey,5));}catch{}
     try{int n;string exe;Resolve(target,out n,out exe);target=exe;}catch{}
    }
    if(target.EndsWith(".exe",StringComparison.OrdinalIgnoreCase)){ids.Add(FromPath(target));ids.Add(target);}
   }
   return ids.Where(s=>!String.IsNullOrEmpty(s)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
  }
  // Follows the Windows switch "Show recently opened items".
  public static bool RecentAllowed{get{
   try{using(var k=Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced"))return k==null||!(0).Equals(k.GetValue("Start_TrackDocs",1));}catch{return false;}}}

  static void Recent(string id,List to){
   var lists=(IDocumentLists)new DocumentListsClass();lists.SetAppID(id);
   var iid=typeof(IObjectArray).GUID;var all=(IObjectArray)lists.GetList(0,12,ref iid);uint n=all.GetCount();var item=typeof(IShellItem).GUID;
   for(uint i=0;i<n&&to.Recent.Count<8;i++)try{
    var s=(IShellItem)all.GetAt(i,ref item);string path=ItemName(s,0x80058000),name=ItemName(s,0);
    if(path!=null&&name!=null)to.Recent.Add(new Entry{Title=name,Target=path});
   }catch(COMException){}catch(InvalidCastException){}
  }
  static int Int(IStream s){return BitConverter.ToInt32(Bytes(s,4),0);}
  static byte[] Bytes(IStream s,int n){
   var b=new byte[n];var got=Marshal.AllocHGlobal(4);try{s.Read(b,n,got);if(Marshal.ReadInt32(got)!=n)throw new EndOfStreamException();}finally{Marshal.FreeHGlobal(got);}return b;}
  static readonly Guid linkClass=new Guid("00021401-0000-0000-C000-000000000046");
  // Reads the list saved by the program. The shortcuts inside are loaded by Windows itself.
  static void Custom(string file,string id,List to){
   var data=File.ReadAllBytes(file);if(data.Length<24||data.Length>4*1024*1024)return;
   var s=SHCreateMemStream(data,data.Length);if(Int(s)!=2)return;
   int groups=Int(s);Int(s);int saved=0;string folder=Paths.Data+@"Jump\";Directory.CreateDirectory(folder);
   for(int g=0;g<groups&&g<16;g++){
    int kind=Int(s);if(kind==0)Bytes(s,BitConverter.ToUInt16(Bytes(s,2),0)*2);
    if(kind==1){Int(s);if(Int(s)!=unchecked((int)0xBABFFBAB))return;continue;}
    int count=Int(s);if(count<0||count>200)return;
    for(int i=0;i<count;i++){
     if(new Guid(Bytes(s,16))!=linkClass)return;
     var link=Activator.CreateInstance(Type.GetTypeFromCLSID(linkClass));((IPersistStream)link).Load(s);
     // Kind 0 holds visited pages and documents, so it follows the same switch as recent files.
     var list=kind==2?to.Tasks:RecentAllowed?to.Recent:null;if(list==null||list.Count>=8)continue;
     string title=TextOf((IPropertyStore)link,"F29F85E0-4FF9-1068-AB91-08002B27B3D9",2);
     if(String.IsNullOrEmpty(title))continue;
     if(title[0]=='@'){var sb=new StringBuilder(260);if(SHLoadIndirectString(title,sb,260,IntPtr.Zero)!=0)continue;title=sb.ToString();}
     string copy=folder+Checksum(id)+"-"+saved+++".lnk";((IPersistFile)link).Save(copy,false);
     list.Add(new Entry{Title=title,Target=copy});
    }
    if(Int(s)!=unchecked((int)0xBABFFBAB))return;
   }
  }
  public static List Load(string[] p,IntPtr window){
   var list=new List();string home=Environment.GetFolderPath(Environment.SpecialFolder.Recent)+@"\CustomDestinations\";
   foreach(string id in Identify(p,window)){
    try{string file=home+Checksum(id)+".customDestinations-ms";if(list.Tasks.Count==0&&File.Exists(file))Custom(file,id,list);}catch(Exception ex){Log.Write("commands not read: "+ex.GetType().Name);}
    try{if(RecentAllowed&&list.Recent.Count==0)Recent(id,list);}catch(Exception ex){Log.Write("recent files not read: "+ex.GetType().Name);}
    if(list.Tasks.Count+list.Recent.Count>0)break;
   }
   return list;
  }
  static readonly Dictionary<string,List> ready=new Dictionary<string,List>();
  // The menu never waits long: a slow list is shown the next time.
  public static List Ask(string[] p,IntPtr window){
   string key=p[1];List found=null;
   var t=new Thread(delegate(){try{var l=Load(p,window);lock(ready)ready[key]=l;found=l;}catch{}}){IsBackground=true};
   t.SetApartmentState(ApartmentState.STA);t.Start();
   if(t.Join(350)&&found!=null)return found;
   lock(ready){List old;return ready.TryGetValue(key,out old)?old:new List();}
  }
 }
 void AddJumpItems(string[] p){
  if(p==StartTile||p[1].Length==0)return;
  IntPtr window;running.TryGetValue(NameFor(p),out window);var list=Jump.Ask(p,window);
  if(list.Recent.Count>0){AddHeading("Недавние");foreach(var e in list.Recent){var x=e;Add(x.Title,()=>OpenEntry(x.Target,p),"\uE8A5");}}
  if(list.Tasks.Count>0){AddHeading("Команды");foreach(var e in list.Tasks){var x=e;Add(x.Title,()=>OpenEntry(x.Target,p),"\uE756");}}
  if(list.Recent.Count+list.Tasks.Count>0)popup.Items.Add(new System.Windows.Controls.Separator());
 }
 void OpenEntry(string target,string[] p){
  try{Expect(p,screen);Execute(target,null,screen);}catch(Exception ex){System.Windows.MessageBox.Show(ex.Message,"Luna Dock");}}
}

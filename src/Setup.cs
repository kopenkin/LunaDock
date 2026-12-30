using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Diagnostics;
using System.Reflection;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Microsoft.Win32;

// LunaSetup.exe: installs, updates, returns the previous version and removes Luna Dock for the current user.
//   --install | --uninstall | --rollback   with --quiet and, for a trial run, --target <folder> (no registration, no start)
static class Setup{
 static readonly string[] Programs={"LunaDock.exe","LunaShell.exe"};
 const string Key=@"Software\Microsoft\Windows\CurrentVersion\Uninstall\LunaDock";
 static string target=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),@"Programs\LunaDock");
 static bool trial;
 static string Data{get{return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"LunaDock");}}
 static string In(string name){return Path.Combine(target,name);}
 static string StartMenu{get{return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs),"Luna Dock.lnk");}}
 static string Autostart{get{return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Startup),"Luna Dock.lnk");}}
 static string Version{get{return Assembly.GetExecutingAssembly().GetName().Version.ToString(3);}}

 delegate bool Each(IntPtr h,IntPtr l);
 [DllImport("user32.dll")]static extern bool EnumWindows(Each e,IntPtr l);
 [DllImport("user32.dll")]static extern uint GetWindowThreadProcessId(IntPtr h,out int pid);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern int GetWindowText(IntPtr h,StringBuilder s,int n);
 [DllImport("user32.dll")]static extern bool PostMessage(IntPtr h,uint m,IntPtr w,IntPtr l);

 static List<Process> Running(string name=null){
  return Programs.Where(p=>name==null||p==name).SelectMany(p=>Process.GetProcessesByName(Path.GetFileNameWithoutExtension(p))).Where(p=>{
   try{return String.Equals(Path.GetDirectoryName(p.MainModule.FileName),target,StringComparison.OrdinalIgnoreCase);}catch{return false;}}).ToList();}
 static bool Gone(int ms){var t=Stopwatch.StartNew();while(Running().Count>0){if(t.ElapsedMilliseconds>ms)return false;Thread.Sleep(150);}return true;}
 // A normal close lets the dock give the Windows taskbar back by itself.
 static void Stop(){
  foreach(var p in Running("LunaDock.exe")){
   int id=p.Id;EnumWindows(delegate(IntPtr h,IntPtr l){int pid;GetWindowThreadProcessId(h,out pid);if(pid!=id)return true;
    var s=new StringBuilder(64);GetWindowText(h,s,64);if(s.ToString()!="Luna Dock")return true;PostMessage(h,16,IntPtr.Zero,IntPtr.Zero);return false;},IntPtr.Zero);}
  if(Gone(8000))return;
  foreach(var p in Running("LunaDock.exe"))try{p.Kill();}catch{}
  if(!Gone(5000))throw new InvalidOperationException("Luna Dock не закрывается. Ничего не изменено.");
 }
 // Through Explorer: the dock must not depend on the program that started the installer, nor inherit its rights.
 static void Launch(){Process.Start(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"explorer.exe"),"\""+In("LunaDock.exe")+"\"");}
 static bool Start(){
  Launch();var t=Stopwatch.StartNew();
  while(!Programs.All(p=>Running(p).Count>0)){if(t.ElapsedMilliseconds>12000)return false;Thread.Sleep(200);}
  // Healthy means that both are still there after the start has settled.
  Thread.Sleep(5000);return Programs.All(p=>Running(p).Count>0);}
 static void Unpack(){
  var self=Assembly.GetExecutingAssembly();
  foreach(string name in self.GetManifestResourceNames()){
   if(!Programs.Contains(name))continue;string to=In(name);
   using(var from=self.GetManifestResourceStream(name))using(var file=File.Create(to))from.CopyTo(file);
  }
 }
 static void Link(string file,string description){
  dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));dynamic l=shell.CreateShortcut(file);
  l.TargetPath=In("LunaDock.exe");l.WorkingDirectory=target;l.Description=description;l.Save();}
 static void Register(bool autostart){
  if(trial)return;
  string copy=In("LunaSetup.exe"),self=Assembly.GetExecutingAssembly().Location;
  if(!String.Equals(copy,self,StringComparison.OrdinalIgnoreCase))File.Copy(self,copy,true);
  Link(StartMenu,"Док с приложениями");
  if(autostart)Link(Autostart,"Запуск Luna Dock вместе с Windows");else if(File.Exists(Autostart))File.Delete(Autostart);
  using(var k=Registry.CurrentUser.CreateSubKey(Key)){
   k.SetValue("DisplayName","Luna Dock");k.SetValue("DisplayVersion",Version);k.SetValue("DisplayIcon",In("LunaDock.exe"));k.SetValue("InstallLocation",target);
   k.SetValue("UninstallString","\""+copy+"\" --uninstall");k.SetValue("QuietUninstallString","\""+copy+"\" --uninstall --quiet");
   k.SetValue("NoModify",1,RegistryValueKind.DWord);k.SetValue("NoRepair",1,RegistryValueKind.DWord);
   k.SetValue("EstimatedSize",(int)(Programs.Sum(p=>new FileInfo(In(p)).Length)/1024),RegistryValueKind.DWord);}
 }
 static void CopyBack(string backup){foreach(string p in Programs)File.Copy(Path.Combine(backup,p),In(p),true);}
 public static void Install(bool autostart){
  Directory.CreateDirectory(target);Stop();string backup=null;
  if(Programs.All(p=>File.Exists(In(p)))){
   backup=In("previous-"+DateTime.Now.ToString("yyyyMMdd-HHmmss"));Directory.CreateDirectory(backup);
   foreach(string p in Programs)File.Copy(In(p),Path.Combine(backup,p));File.WriteAllText(In("last-backup.txt"),backup);}
  try{
   Unpack();if(!trial&&!Start())throw new InvalidOperationException("Новая версия не запустилась.");
  }catch(Exception ex){
   if(backup==null)throw;
   Stop();CopyBack(backup);if(!trial)Launch();throw new InvalidOperationException(ex.Message+" Прежняя версия возвращена.",ex);}
  Register(autostart);
 }
 public static void Rollback(){
  string backup=File.ReadAllText(In("last-backup.txt")).Trim();
  if(!Programs.All(p=>File.Exists(Path.Combine(backup,p))))throw new FileNotFoundException("Копия прежней версии не найдена.");
  Stop();CopyBack(backup);if(!trial)Launch();}
 public static void Remove(bool settings){
  if(!File.Exists(In("LunaDock.exe"))&&!File.Exists(In("LunaShell.exe")))throw new FileNotFoundException("Luna Dock не найдена в "+target);
  Stop();
  if(!trial){
   if(File.Exists(In("LunaShell.exe")))using(var p=Process.Start(In("LunaShell.exe"),"--restore"))p.WaitForExit(8000);
   try{File.Delete(Path.Combine(Data,"safe-mode"));}catch{}
   foreach(string f in new[]{StartMenu,Autostart})if(File.Exists(f))File.Delete(f);
   Registry.CurrentUser.DeleteSubKeyTree(Key,false);
  }
  // Only files that belong to Luna. Anything else in the folder stays.
  foreach(string f in Programs.Concat(new[]{"LunaSetup.exe","Luna.ico","last-backup.txt","layout.log","error.log","shell-error.log","pins.tsv","style.xml","build.ps1"}))if(File.Exists(In(f)))File.Delete(In(f));
  // Pictures installed by version 1.x.
  foreach(string n in new[]{"Blip","CalculatorApp","Claude","Telegram","WindowsTerminal"})if(File.Exists(In(@"Icons\"+n+".png")))File.Delete(In(@"Icons\"+n+".png"));
  foreach(string f in Directory.GetFiles(target,"*.cs"))File.Delete(f);
  foreach(string d in Directory.GetDirectories(target,"previous-*"))Directory.Delete(d,true);
  foreach(string d in new[]{In("Icons"),target})if(Directory.Exists(d)&&!Directory.EnumerateFileSystemEntries(d).Any())Directory.Delete(d);
  if(settings&&!trial&&Directory.Exists(Data))Directory.Delete(Data,true);
 }

 [STAThread]static int Main(string[] args){
  int at=Array.IndexOf(args,"--target");if(at>=0&&at+1<args.Length){target=Path.GetFullPath(args[at+1]).TrimEnd('\\');trial=true;}
  bool quiet=args.Contains("--quiet"),remove=args.Contains("--uninstall");
  // The program cannot delete its own file, so it continues from a temporary copy.
  if(remove&&!trial&&!args.Contains("--moved")&&String.Equals(Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location),target,StringComparison.OrdinalIgnoreCase)){
   string temp=Path.Combine(Path.GetTempPath(),"LunaSetup-"+Guid.NewGuid().ToString("N").Substring(0,8)+".exe");
   File.Copy(Assembly.GetExecutingAssembly().Location,temp);Process.Start(temp,"--moved "+String.Join(" ",args));return 0;}
  if(quiet){
   try{if(remove)Remove(false);else if(args.Contains("--rollback"))Rollback();else Install(trial||File.Exists(Autostart)||!File.Exists(In("LunaDock.exe")));return 0;}
   catch(Exception ex){Console.Error.WriteLine(ex.Message);try{File.WriteAllText(Path.Combine(Path.GetTempPath(),"LunaSetup-error.txt"),ex.ToString());}catch{}return 1;}
  }
  new Application().Run(new SetupWindow(remove,File.Exists(In("LunaDock.exe")),File.Exists(Autostart)));return 0;
 }

 sealed class SetupWindow:Window{
  static Brush Tone(string c){return (Brush)new BrushConverter().ConvertFromString(c);}
  readonly TextBlock text=new TextBlock{FontSize=14,Foreground=Tone("#B5B7CA"),TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,8,0,16)};
  readonly StackPanel buttons=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right,Margin=new Thickness(0,22,0,0)};
  Button Key(string title,bool main,Action a){
   var b=new Button{Content=title,Height=36,MinWidth=112,Margin=new Thickness(8,0,0,0),FontSize=13,FontWeight=FontWeights.SemiBold,Cursor=Cursors.Hand,Foreground=Tone(main?"#211A42":"#F5F5FC"),Background=Tone(main?"#B3A5FF":"#30313E")};
   var f=new FrameworkElementFactory(typeof(Border));f.SetValue(Border.CornerRadiusProperty,new CornerRadius(9));f.SetValue(Border.BackgroundProperty,new TemplateBindingExtension(BackgroundProperty));f.SetValue(Border.PaddingProperty,new Thickness(16,0,16,0));
   var c=new FrameworkElementFactory(typeof(ContentPresenter));c.SetValue(HorizontalAlignmentProperty,HorizontalAlignment.Center);c.SetValue(VerticalAlignmentProperty,VerticalAlignment.Center);f.AppendChild(c);b.Template=new ControlTemplate(typeof(Button)){VisualTree=f};
   b.Click+=delegate{a();};buttons.Children.Add(b);return b;}
  static CheckBox Check(string title,bool on){return new CheckBox{Content=title,IsChecked=on,Foreground=Tone("#F5F5FC"),FontSize=14,Margin=new Thickness(0,4,0,4)};}
  public SetupWindow(bool remove,bool update,bool autostart){
   Title="Luna Dock";Width=470;SizeToContent=SizeToContent.Height;WindowStyle=WindowStyle.None;AllowsTransparency=true;Background=Brushes.Transparent;ResizeMode=ResizeMode.NoResize;WindowStartupLocation=WindowStartupLocation.CenterScreen;FontFamily=new FontFamily("Segoe UI");
   var box=new Border{CornerRadius=new CornerRadius(22),Background=Tone("#17181F"),BorderBrush=Tone("#464751"),BorderThickness=new Thickness(1),Padding=new Thickness(28,24,28,24)};Content=box;
   box.MouseLeftButtonDown+=(o,e)=>{if(e.LeftButton==MouseButtonState.Pressed)DragMove();};
   var stack=new StackPanel();box.Child=stack;
   stack.Children.Add(new TextBlock{Text=remove?"Удаление Luna Dock":"Luna Dock "+Version,FontSize=22,FontWeight=FontWeights.SemiBold,Foreground=Tone("#F5F5FC")});stack.Children.Add(text);
   var option=remove?Check("Удалить также мои настройки, значки и профили",false):Check("Запускать вместе с Windows",autostart||!update);stack.Children.Add(option);stack.Children.Add(buttons);
   text.Text=remove?"Док закроется, а панель задач Windows вернётся на место.":update?"Программа обновится. Значки и настройки сохранятся, прежняя версия останется для возврата.":"Программа установится только для вас, права администратора не нужны.";
   Key("Отмена",false,Close);
   Key(remove?"Удалить":update?"Обновить":"Установить",true,()=>{
    bool on=option.IsChecked==true;buttons.IsEnabled=false;option.Visibility=Visibility.Collapsed;text.Text=remove?"Удаляю…":"Устанавливаю, это займёт несколько секунд…";
    var worker=new Thread(delegate(){
     string result;try{if(remove){Remove(on);result="Готово. Luna Dock удалена.";}else{Install(on);result="Готово. Luna Dock работает.";}}catch(Exception ex){result="Не получилось. "+ex.Message;}
     Dispatcher.BeginInvoke(new Action(delegate{text.Text=result;buttons.Children.Clear();buttons.IsEnabled=true;Key("Закрыть",true,Close);}));});
    worker.SetApartmentState(ApartmentState.STA);worker.Start();});
  }
 }
}

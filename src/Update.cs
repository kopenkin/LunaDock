using System;
using System.IO;
using System.Net;
using System.Linq;
using System.Threading;
using System.Diagnostics;
using System.Collections;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Windows.Threading;

// New versions come from the public releases on GitHub. Nothing about the user or the computer is sent.
partial class Luna{
 static class Update{
  public const string Source="kopenkin/LunaDock";
  const string Asset="LunaSetup.exe";const int Limit=60*1024*1024;
  public sealed class Release{public Version Number;public string Url,Hash;}
  public static volatile Release Found;public static volatile string Message="";public static volatile bool Busy;
  public static event Action Changed;
  static Dispatcher ui;static DispatcherTimer timer;
  static string Folder{get{return Paths.Data+@"Update\";}}
  static string Stamp{get{return Paths.Data+"update-check";}}
  static string Pending{get{return Folder+"pending.txt";}}
#if TEST
  public static Version Current=Read("3.0.0");public static Func<string,byte[]> Get=Download;public static string Target;
#else
  static readonly Version Current=Read(typeof(Luna).Assembly.GetName().Version.ToString(3));static readonly Func<string,byte[]> Get=Download;
#endif
  public static string Installed{get{return Current.ToString(3);}}
  static Version Read(string text){
   Version v;if(!Version.TryParse((text??"").TrimStart('v','V'),out v))return null;return new Version(v.Major,v.Minor,Math.Max(0,v.Build));}

  public static void Start(){
   ui=Dispatcher.CurrentDispatcher;
   try{
    // Left by an update that did not take over.
    if(File.Exists(Pending)){string wanted=File.ReadAllText(Pending).Trim();File.Delete(Pending);
     if(wanted!=Installed){Message="Версия "+wanted+" не установилась, работает прежняя";Log.Write("update to "+wanted+" did not complete");}else Log.Write("updated to "+wanted);}
   }catch{}
   timer=new DispatcherTimer{Interval=TimeSpan.FromMinutes(2)};
   timer.Tick+=delegate{timer.Interval=TimeSpan.FromHours(1);if(opt.AutoCheck&&Due())Check();};timer.Start();
  }
  static bool Due(){try{return !File.Exists(Stamp)||(DateTime.UtcNow-File.GetLastWriteTimeUtc(Stamp)).TotalHours>=24;}catch{return false;}}
  static void Tell(string message){Message=message;if(ui!=null)ui.BeginInvoke(new Action(delegate{var c=Changed;if(c!=null)c();}));}
  static void Work(Action a){
   if(Busy)return;Busy=true;
   ThreadPool.QueueUserWorkItem(delegate{
    string message;try{a();message=Message;}
    catch(WebException ex){var r=ex.Response as HttpWebResponse;message=r!=null&&r.StatusCode==HttpStatusCode.NotFound?"Выпусков пока нет":"Нет связи с GitHub";Log.Write("update: "+ex.Status);}
    catch(Exception ex){message=ex is InvalidDataException?ex.Message:"Не удалось обновить";Log.Write("update: "+ex.GetType().Name);}
    Busy=false;Tell(message);});
  }
  public static byte[] Download(string url){
   ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;
   var request=(HttpWebRequest)WebRequest.Create(url);request.UserAgent="LunaDock";request.Timeout=20000;request.ReadWriteTimeout=20000;
   using(var response=request.GetResponse())using(var from=response.GetResponseStream())using(var to=new MemoryStream()){
    if(response.ResponseUri.Scheme!="https")throw new InvalidDataException("Небезопасный адрес обновления");
    var buffer=new byte[65536];int n;while((n=from.Read(buffer,0,buffer.Length))>0){to.Write(buffer,0,n);if(to.Length>Limit)throw new InvalidDataException("Файл обновления слишком большой");}
    return to.ToArray();}
  }
  // Takes only a finished release with our file, its checksum and an address inside our own repository.
  public static Release Parse(string json){
   var root=new System.Web.Script.Serialization.JavaScriptSerializer().DeserializeObject(json) as Dictionary<string,object>;if(root==null)return null;
   object tag,assets,draft,early;root.TryGetValue("tag_name",out tag);root.TryGetValue("assets",out assets);
   if(root.TryGetValue("draft",out draft)&&true.Equals(draft)||root.TryGetValue("prerelease",out early)&&true.Equals(early))return null;
   var number=Read(tag as string);var list=assets as IEnumerable;if(number==null||list==null)return null;
   foreach(var item in list.OfType<Dictionary<string,object>>()){
    object name,url,hash;item.TryGetValue("name",out name);item.TryGetValue("browser_download_url",out url);item.TryGetValue("digest",out hash);
    string u=url as string,h=hash as string;
    if(name as string!=Asset||u==null||h==null||!u.StartsWith("https://github.com/"+Source+"/releases/download/",StringComparison.OrdinalIgnoreCase)||!h.StartsWith("sha256:")||h.Length!=71)continue;
    return new Release{Number=number,Url=u,Hash=h.Substring(7).ToLowerInvariant()};
   }
   return null;
  }
  public static void Check(){
   Work(delegate{
    var release=Parse(System.Text.Encoding.UTF8.GetString(Get("https://api.github.com/repos/"+Source+"/releases/latest")));
    try{File.WriteAllText(Stamp,"");}catch{}
    bool newer=release!=null&&release.Number>Current;Found=newer?release:null;
    Message=newer?"Доступна версия "+release.Number:"Установлена последняя версия";});
   Tell(Busy?"Проверяю…":Message);
  }
  public static void Install(){
   var release=Found;if(release==null)return;
   Work(delegate{
    var bytes=Get(release.Url);string hash;using(var sha=SHA256.Create())hash=BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-","").ToLowerInvariant();
    if(hash!=release.Hash)throw new InvalidDataException("Файл повреждён при загрузке, ничего не изменено");
    Directory.CreateDirectory(Folder);string file=Folder+Asset;File.WriteAllBytes(file,bytes);
    if(!release.Number.Equals(Read(FileVersionInfo.GetVersionInfo(file).FileVersion)==null?null:new Version(FileVersionInfo.GetVersionInfo(file).FileMajorPart,FileVersionInfo.GetVersionInfo(file).FileMinorPart,FileVersionInfo.GetVersionInfo(file).FileBuildPart)))
     throw new InvalidDataException("Версия файла не совпала с выпуском, ничего не изменено");
    File.WriteAllText(Pending,release.Number.ToString());Log.Write("installing "+release.Number);
    string arguments="--install --quiet";
#if TEST
    arguments+=" --target \""+Target+"\"";
#endif
    // The installer closes the dock, keeps a copy and brings the old version back if the new one does not start.
    var p=Process.Start(new ProcessStartInfo(file,arguments){UseShellExecute=false});Message="Устанавливаю "+release.Number+"…";
#if TEST
    p.WaitForExit(20000);
#endif
   });
   Tell("Скачиваю "+release.Number+"…");
  }
  public static bool CanReturn{get{try{string f=Paths.Root+"last-backup.txt";return File.Exists(Paths.Root+"LunaSetup.exe")&&File.Exists(f)&&File.Exists(Path.Combine(File.ReadAllText(f).Trim(),"LunaDock.exe"));}catch{return false;}}}
  public static string Earlier{get{try{return FileVersionInfo.GetVersionInfo(Path.Combine(File.ReadAllText(Paths.Root+"last-backup.txt").Trim(),"LunaDock.exe")).FileVersion;}catch{return "";}}}
  public static void Return(){Log.Write("returning the previous version");Process.Start(new ProcessStartInfo(Paths.Root+"LunaSetup.exe","--rollback --quiet"){UseShellExecute=false});}
 }
}

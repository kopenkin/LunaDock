using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Collections.Generic;
using System.Collections.Concurrent;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Threading;

// Says when Claude or Codex has finished or waits for an answer. Both keep a journal of every talk on the disk.
// Only the marks of a beginning and an end and the name of the talk are used. Nothing is changed, stored or sent.
partial class Luna{
 static class Agents{
  public sealed class News{public string Id,Agent,Host,Title;public bool Done;public TimeSpan Took;}
  sealed class Talk{
   public string File,Id,Title="",Host="";public bool Codex,Skip,Known,Busy,Done;public long At;
   // What is to be said, and when, if nothing else happens until then.
   public bool Pending,Asked;public DateTime Due,Since,Grew;}
  public static event Action<News> Heard;
  static readonly ConcurrentDictionary<string,bool> touched=new ConcurrentDictionary<string,bool>(StringComparer.OrdinalIgnoreCase);
  static Dictionary<string,Talk> talks;static List<FileSystemWatcher> ears;static AutoResetEvent bell;static Dispatcher ui;static DateTime started;static volatile int turn;
  const int Most=8<<20,Tail=512<<10;
#if TEST
  public static string Home;
#endif
  static string Folder(string variable,string name){
#if TEST
   if(Home!=null)return Path.Combine(Home,name);
#endif
   string own=Environment.GetEnvironmentVariable(variable);return String.IsNullOrEmpty(own)?Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),name):own;}
  static string ClaudeHome{get{return Folder("CLAUDE_CONFIG_DIR",".claude");}}static string CodexHome{get{return Folder("CODEX_HOME",".codex");}}
  public static bool Running{get{return ears!=null;}}

  public static void Start(){
   if(ears!=null)return;ui=Dispatcher.CurrentDispatcher;started=DateTime.UtcNow;talks=new Dictionary<string,Talk>(StringComparer.OrdinalIgnoreCase);touched.Clear();ears=new List<FileSystemWatcher>();var call=bell=new AutoResetEvent(false);
   Listen(ClaudeHome+@"\projects","*.jsonl",true);Listen(ClaudeHome+@"\sessions","*.json",false);Listen(CodexHome+@"\sessions","*.jsonl",true);
   int mine=++turn;var t=new Thread(()=>Loop(mine,call)){IsBackground=true,Name="Luna agents",Priority=ThreadPriority.BelowNormal};t.Start();}
  public static void Stop(){if(ears==null)return;turn++;foreach(var e in ears)e.Dispose();ears=null;bell.Set();}
  static void Listen(string folder,string what,bool deep){
   if(!Directory.Exists(folder))return;
   try{var w=new FileSystemWatcher(folder,what){IncludeSubdirectories=deep,InternalBufferSize=65536,NotifyFilter=NotifyFilters.FileName|NotifyFilters.LastWrite|NotifyFilters.Size};
    FileSystemEventHandler on=(o,e)=>{touched[e.FullPath]=true;var b=bell;if(b!=null)b.Set();};w.Changed+=on;w.Created+=on;w.Renamed+=(o,e)=>on(o,e);w.EnableRaisingEvents=true;ears.Add(w);
   }catch(Exception ex){Log.Write("agents: "+ex.GetType().Name);}}

  // Sleeps while nobody works. Codex keeps its journal open, and Windows reports such files late: they are looked at once a second.
  static void Loop(int mine,AutoResetEvent call){
   while(turn==mine){
    call.WaitOne(talks.Values.Any(t=>t.Pending||t.Busy&&t.Codex)?1000:Timeout.Infinite);if(turn!=mine)return;
    // Several lines are written one after another.
    Thread.Sleep(200);
    try{
     foreach(string f in touched.Keys.ToList()){bool x;touched.TryRemove(f,out x);if(f.EndsWith(".json",StringComparison.OrdinalIgnoreCase))State(f);else Look(f);}
     var now=DateTime.UtcNow;
     foreach(var t in talks.Values.ToList()){
      if(t.Codex&&t.Busy)Read(t);if(t.Busy&&(now-t.Grew).TotalMinutes>45)t.Busy=false;
      if(!t.Pending||t.Due>now)continue;t.Pending=false;if(t.Skip)continue;
      var n=new News{Id=t.Id,Agent=t.Codex?"Codex":"Claude",Host=t.Host,Title=t.Title,Done=t.Done,Took=t.Since==default(DateTime)?TimeSpan.Zero:now-t.Since};
      ui.BeginInvoke(new Action(()=>{var h=Heard;if(h!=null)h(n);}));}
     if(talks.Count>200)foreach(var old in talks.Values.Where(t=>!t.Busy&&!t.Pending).OrderBy(t=>t.Grew).Take(100).ToList())talks.Remove(old.File);
    }catch(Exception ex){Log.Write("agents: "+ex.GetType().Name);}
   }}
  static bool Under(string file,string folder){return file.StartsWith(folder+"\\",StringComparison.OrdinalIgnoreCase);}
  static void Look(string file){
   Talk t;if(!talks.TryGetValue(file,out t)){
    bool codex=Under(file,CodexHome);
    // Helpers of a talk write one folder deeper. Their work is not news.
    if(!codex&&!String.Equals(Path.GetDirectoryName(Path.GetDirectoryName(file)),ClaudeHome+@"\projects",StringComparison.OrdinalIgnoreCase))return;
    t=new Talk{File=file,Codex=codex,Id=Path.GetFileNameWithoutExtension(file),Grew=DateTime.UtcNow};
    if(codex)Meet(t);talks[file]=t;}
   Read(t);}
  static readonly JavaScriptSerializer json=new JavaScriptSerializer{MaxJsonLength=Most*2,RecursionLimit=200};
  static Dictionary<string,object> Parse(string line){try{return json.DeserializeObject(line) as Dictionary<string,object>;}catch{return null;}}
  static string Text(Dictionary<string,object> d,string key){object v;return d!=null&&d.TryGetValue(key,out v)?v as string??"":"";}
  static FileStream Open(string file){return new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete);}
  // The first line of a Codex journal tells which program the talk belongs to.
  static void Meet(Talk t){
   try{using(var r=new StreamReader(Open(t.File),Encoding.UTF8)){
    var d=Parse(r.ReadLine()??"");object p;var m=d!=null&&d.TryGetValue("payload",out p)?p as Dictionary<string,object>:null;if(m==null)return;
    object source;m.TryGetValue("source",out source);t.Skip=!(source is string)||(string)source=="exec";t.Host=Text(m,"originator");t.Id=Text(m,"id").Length>0?Text(m,"id"):t.Id;
   }}catch{}}
  static string CodexTitle(string id){
   try{string index=CodexHome+@"\session_index.jsonl";if(!File.Exists(index))return "";using(var r=new StreamReader(Open(index),Encoding.UTF8)){string line,found="";while((line=r.ReadLine())!=null)if(line.Contains(id)){string n=Text(Parse(line),"thread_name");if(n.Length>0)found=n;}return found;}}catch{return "";}}

  static void Read(Talk t){
   try{using(var f=Open(t.File)){
    long end=f.Length;if(end<t.At)t.At=0;bool first=!t.Known;t.Known=true;if(end==t.At)return;t.Grew=DateTime.UtcNow;
    // The past of a talk is not news. Of a long journal only the last part is read.
    bool cut=first&&end>Tail||end-t.At>Most;if(cut)t.At=end-(first?Tail:Most);
    f.Position=t.At;var data=new byte[end-t.At];int got=0,n;while(got<data.Length&&(n=f.Read(data,got,data.Length-got))>0)got+=n;
    int from=0;if(cut){from=Array.IndexOf(data,(byte)10)+1;if(from==0)return;}
    int last=got==0?-1:Array.LastIndexOf(data,(byte)10,got-1);if(last<from)return;t.At+=last+1;
    while(from<=last){int to=Array.IndexOf(data,(byte)10,from);if(to-from>2)Line(t,Encoding.UTF8.GetString(data,from,to-from),first);from=to+1;}
   }}catch(IOException){}catch(UnauthorizedAccessException){}}
  static readonly Regex time=new Regex("\"timestamp\":\"([0-9T:.\\-]+Z)\"",RegexOptions.Compiled),entry=new Regex("\"entrypoint\":\"([^\"]+)\"",RegexOptions.Compiled);
  static DateTime When(string line,bool early){var m=time.Match(line,0,early?Math.Min(line.Length,200):line.Length);DateTime d;return m.Success&&DateTime.TryParse(m.Groups[1].Value,null,System.Globalization.DateTimeStyles.AdjustToUniversal,out d)?d:default(DateTime);}
  static void Work(Talk t,DateTime since){t.Busy=true;t.Pending=t.Asked=false;if(since!=default(DateTime))t.Since=since;}
  static void Tell(Talk t,bool done,int wait){if(!done&&t.Asked)return;t.Asked=!done;if(done)t.Busy=false;t.Done=done;t.Pending=true;t.Due=DateTime.UtcNow.AddMilliseconds(wait);}
  // Quotes inside of what people write are escaped, so a plain mark is always a mark of the journal itself.
  static void Line(Talk t,string line,bool first){
   if(t.Codex){
    string head=line.Length>400?line.Substring(0,400):line;bool call=head.Contains("\"function_call\"")&&line.Contains("\"name\":\"request_user_input\"");
    if(!call&&!head.Contains("\"event_msg\""))return;if(first&&When(line,true)<started)return;
    if(call)Tell(t,false,1000);
    else if(head.Contains("\"task_started\""))Work(t,When(line,true));
    else if(head.Contains("\"turn_aborted\"")){t.Busy=t.Pending=false;}
    else if(head.Contains("\"task_complete\"")){if(t.Title.Length==0)t.Title=CodexTitle(t.Id);Tell(t,true,1500);}
    else if(t.Asked&&!t.Pending)t.Asked=false;
    return;}
   if(line.Contains("\"type\":\"custom-title\"")){string n=Text(Parse(line),"customTitle");if(n.Length>0)t.Title=n;return;}
   bool answer=line.Contains("\"stop_reason\":\"end_turn\""),tool=!answer&&line.Contains("\"stop_reason\":\"tool_use\""),user=!answer&&!tool&&line.Contains("\"type\":\"user\"");
   if(!answer&&!tool&&!user||line.Contains("\"isSidechain\":true"))return;
   var host=entry.Match(line);if(host.Success){t.Host=host.Groups[1].Value;t.Skip=t.Host.StartsWith("sdk",StringComparison.OrdinalIgnoreCase);}
   var at=When(line,false);if(first&&at<started)return;
   if(user){Work(t,line.Contains("\"type\":\"tool_result\"")?default(DateTime):at);return;}
   if(tool){if(line.Contains("\"name\":\"AskUserQuestion\"")||line.Contains("\"name\":\"ExitPlanMode\""))Tell(t,false,1000);else Work(t,default(DateTime));return;}
   // An answer may be followed at once by the next message of a queue.
   Tell(t,true,2000);}
  // A small file of a running Claude says in one word whether it waits for a permission.
  static void State(string file){
   string all;try{using(var r=new StreamReader(Open(file),Encoding.UTF8))all=r.ReadToEnd();}catch{return;}
   var d=Parse(all);string id=Text(d,"sessionId"),status=Text(d,"status");if(id.Length==0)return;
   var t=talks.Values.FirstOrDefault(x=>!x.Codex&&x.Id==id);if(t==null){if(status!="waiting")return;talks["state:"+id]=t=new Talk{File="state:"+id,Id=id,Host=Text(d,"entrypoint"),Title=Text(d,"name"),Grew=DateTime.UtcNow,Known=true};}
   if(status=="waiting")Tell(t,false,1000);else if(t.Pending&&!t.Done){t.Pending=false;t.Asked=false;}}
 }

 // The program in which the talk takes place, by the name of its process.
 static bool Hosts(string host,string process){
  Func<string,bool> begins=s=>process.StartsWith(s,StringComparison.OrdinalIgnoreCase);string h=(host??"").ToLowerInvariant();
  if(h.StartsWith("t3"))return begins("T3 Code");if(h=="claude-desktop")return begins("Claude");if(h.Contains("vscode"))return begins("Code")||begins("Cursor");
  if(h.Contains("codex")&&(h.Contains("desktop")||h.Contains("work")))return begins("Codex")||begins("ChatGPT");
  return begins("WindowsTerminal");}
 static string Span(TimeSpan t){return t.TotalSeconds<60?"меньше минуты":t.TotalHours<1?Math.Round(t.TotalMinutes)+" мин":(int)t.TotalHours+" ч "+t.Minutes+" мин";}
 static void TellAgent(Agents.News n){
  if(!opt.Agents)return;
  var place=windows.FirstOrDefault(w=>w.Value.Count>0&&Hosts(n.Host,w.Key));var h=place.Key==null?IntPtr.Zero:place.Value[0];
  // Whoever looks at the window sees it without the dock.
  if(place.Key!=null&&place.Value.Contains(MainWindow(GetForegroundWindow())))return;
  if(h!=IntPtr.Zero)Called(h);
  var b=Here();if(b==null)return;
  var tile=pins.Concat(Profile.Groups.Values.SelectMany(g=>g)).FirstOrDefault(p=>Hosts(n.Host,NameFor(p)));
  string more=n.Done&&n.Took>TimeSpan.Zero?Span(n.Took):"";
  b.Say("agent:"+n.Id,tile!=null?Tile(tile,30):Symbol("\uE99A",18,opt.Theme==1?"#20263B":"#FFFFFF"),n.Agent+(n.Done?" закончил":" ждёт ответа"),String.Join("  ·  ",new[]{n.Title,more}.Where(s=>!String.IsNullOrEmpty(s))),-1,-1,()=>{if(h!=IntPtr.Zero)FocusTask(h,false);});}
 static void FollowAgents(){if(opt.Agents)Agents.Start();else Agents.Stop();}
}

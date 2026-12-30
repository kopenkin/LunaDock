using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Collections.Generic;

// Saved looks of the dock: settings, icons, folders and shortcuts in one file.
static class Profiles{
 public const string Previous="Перед последней загрузкой";
 static string Home{get{string d=Paths.Data+@"Profiles\";Directory.CreateDirectory(d);return d;}}
 public static string FileOf(string name){return Home+name+".luna";}
 public static List<string> Names(){
  return new DirectoryInfo(Home).GetFiles("*.luna").OrderByDescending(f=>f.LastWriteTimeUtc).Select(f=>Path.GetFileNameWithoutExtension(f.Name)).ToList();}
 public static string Clean(string name){
  foreach(char c in Path.GetInvalidFileNameChars())name=name.Replace(c,' ');name=name.Trim().TrimEnd('.');return name.Length>40?name.Substring(0,40).Trim():name;}
 public static void Save(string file){
  string temp=file+".tmp";if(File.Exists(temp))File.Delete(temp);
  using(var zip=ZipFile.Open(temp,ZipArchiveMode.Create)){
   zip.CreateEntryFromFile(Paths.Data+"style.xml","style.xml");zip.CreateEntryFromFile(Paths.Data+"pins.tsv","pins.tsv");
   if(File.Exists(Paths.Data+"icons.tsv")&&Directory.Exists(Paths.Data+"Custom")){zip.CreateEntryFromFile(Paths.Data+"icons.tsv","icons.tsv");foreach(string f in Directory.GetFiles(Paths.Data+"Custom","*.png"))zip.CreateEntryFromFile(f,"Custom/"+Path.GetFileName(f));}
   string links=Paths.Data+"Shortcuts";
   if(Directory.Exists(links)){var used=File.ReadAllText(Paths.Data+"pins.tsv");
    foreach(string f in Directory.GetFiles(links))if(used.IndexOf(@"Shortcuts\"+Path.GetFileName(f),StringComparison.OrdinalIgnoreCase)>=0)zip.CreateEntryFromFile(f,"Shortcuts/"+Path.GetFileName(f));}
  }
  if(File.Exists(file))File.Replace(temp,file,null);else File.Move(temp,file);
 }
 // Everything is checked in a separate folder first. The current state is saved before it is replaced.
 public static void Load(string file){
  string temp=Paths.Data+"import-"+Guid.NewGuid().ToString("N").Substring(0,8)+@"\";Directory.CreateDirectory(temp+"Shortcuts");Directory.CreateDirectory(temp+"Custom");
  try{
   using(var zip=ZipFile.OpenRead(file)){
    if(zip.Entries.Count>300||zip.Entries.Sum(e=>e.Length)>64L*1024*1024)throw new InvalidDataException("Файл слишком большой для профиля.");
    foreach(var e in zip.Entries){
     string name=Path.GetFileName(e.FullName),kind=Path.GetExtension(name).ToLowerInvariant();
     // Only known names are taken, so a foreign file cannot write anywhere else.
     if(e.FullName=="style.xml"||e.FullName=="pins.tsv"||e.FullName=="icons.tsv")e.ExtractToFile(temp+name);
     else if(e.FullName=="Shortcuts/"+name&&(kind==".lnk"||kind==".url"))e.ExtractToFile(temp+@"Shortcuts\"+name);
     else if(e.FullName=="Custom/"+name&&kind==".png")e.ExtractToFile(temp+@"Custom\"+name);
    }
   }
   if(!File.Exists(temp+"style.xml")||!File.Exists(temp+"pins.tsv"))throw new InvalidDataException("Это не профиль Luna Dock.");
   var look=Options.Read(temp+"style.xml");var rows=Profile.Parse(File.ReadAllLines(temp+"pins.tsv"));
   Save(FileOf(Previous));
   Directory.CreateDirectory(Paths.Data+"Shortcuts");
   foreach(string f in Directory.GetFiles(temp+"Shortcuts"))File.Copy(f,Paths.Data+@"Shortcuts\"+Path.GetFileName(f),true);
   Directory.CreateDirectory(Paths.Data+"Custom");foreach(string f in Directory.GetFiles(temp+"Custom"))File.Copy(f,Paths.Data+@"Custom\"+Path.GetFileName(f),true);
   if(File.Exists(temp+"icons.tsv"))File.Copy(temp+"icons.tsv",Paths.Data+"icons.tsv",true);else File.Delete(Paths.Data+"icons.tsv");
   Profile.Take(rows);look.Store(Paths.Data);
  }finally{try{Directory.Delete(temp,true);}catch{}}
 }
}

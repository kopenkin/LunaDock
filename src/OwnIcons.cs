using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

// Pictures chosen by the user. The pictures are copied into the profile, the list of pins is not changed.
partial class Luna{
 static class OwnIcons{
  static Dictionary<string,string> list;static string Folder{get{return Paths.Data+@"Custom\";}}static string Index{get{return Paths.Data+"icons.tsv";}}
  static readonly Dictionary<string,BitmapSource> loaded=new Dictionary<string,BitmapSource>();
  public static string KeyOf(string[] p){return p==StartTile?"start":IsBin(p)?"bin":p[1].StartsWith(Paths.Data,StringComparison.OrdinalIgnoreCase)?p[1].Substring(Paths.Data.Length):p[1];}
  public static Dictionary<string,string> Read(string file){
   var d=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
   foreach(var a in File.ReadAllLines(file).Select(l=>l.Split('\t')).Where(a=>a.Length==2&&a[1]==Path.GetFileName(a[1])&&a[1].EndsWith(".png",StringComparison.OrdinalIgnoreCase)))d[a[0]]=a[1];return d;}
  static Dictionary<string,string> All{get{if(list==null){try{list=File.Exists(Index)?Read(Index):new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);}catch{list=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);}}return list;}}
  public static void Forget(){list=null;loaded.Clear();}
  public static bool Has(string[] p){return All.ContainsKey(KeyOf(p));}
  public static BitmapSource Of(string[] p){
   string file;if(All.Count==0||!All.TryGetValue(KeyOf(p),out file))return null;BitmapSource b;if(loaded.TryGetValue(file,out b))return b;
   try{b=Open(Folder+file);}catch{b=null;}loaded[file]=b;return b;}
  static BitmapSource Open(string file){
   using(var s=File.OpenRead(file)){var d=BitmapDecoder.Create(s,BitmapCreateOptions.PreservePixelFormat,BitmapCacheOption.OnLoad);var f=d.Frames.OrderByDescending(x=>x.PixelWidth).First();if(f.CanFreeze)f.Freeze();return f;}}
  static void Store(){string temp=Index+".tmp";File.WriteAllLines(temp,All.Select(x=>x.Key+"\t"+x.Value),new UTF8Encoding(false));if(File.Exists(Index))File.Replace(temp,Index,null);else File.Move(temp,Index);}
  // Takes a picture, or the icon of a program or a shortcut.
  public static void Set(string[] p,string file){
   BitmapSource b;string kind=Path.GetExtension(file).ToLowerInvariant();
   if(new[]{".exe",".dll",".lnk"}.Contains(kind)){int n;string exe;string icon=Resolve(file,out n,out exe);b=Extract(icon,n)??Extract(exe,0);}else b=Open(file);
   if(b==null||b.PixelWidth<1)throw new InvalidDataException("В этом файле нет картинки.");
   double k=256.0/Math.Max(b.PixelWidth,b.PixelHeight);if(k<1)b=new TransformedBitmap(b,new ScaleTransform(k,k));
   Directory.CreateDirectory(Folder);string name=Guid.NewGuid().ToString("N")+".png";
   var e=new PngBitmapEncoder();e.Frames.Add(BitmapFrame.Create(new FormatConvertedBitmap(b,PixelFormats.Bgra32,null,0)));using(var s=File.Create(Folder+name))e.Save(s);
   Remove(p,false);All[KeyOf(p)]=name;Store();}
  public static void Remove(string[] p,bool store=true){
   string old;if(!All.TryGetValue(KeyOf(p),out old))return;All.Remove(KeyOf(p));loaded.Remove(old);if(store)Store();try{File.Delete(Folder+old);}catch{}}
 }
 void AddIconItems(string[] p){
  Add("Сменить значок…",()=>{
   var d=new Microsoft.Win32.OpenFileDialog{Title="Картинка для «"+p[0]+"»",Filter="Картинки, программы и ярлыки|*.png;*.ico;*.jpg;*.jpeg;*.bmp;*.gif;*.exe;*.lnk",DereferenceLinks=false};if(d.ShowDialog()!=true)return;
   // The picture belongs to the set of the user, and that set is shown again. The other sets stay as they are.
   try{OwnIcons.Set(p,d.FileName);if(Packs.Of(p)!=null){opt.IconPack=0;Keep();}Refresh(true);if(studio!=null)studio.Rebuild();}catch(Exception ex){MessageBox.Show(ex is InvalidDataException?ex.Message:"Не удалось открыть картинку.","Luna Dock");}},"\uE91B");
  if(OwnIcons.Has(p)&&Packs.Of(p)==null)Add("Вернуть обычный значок",()=>{OwnIcons.Remove(p);Refresh(true);if(studio!=null)studio.Rebuild();},"\uE7A7");
 }
}

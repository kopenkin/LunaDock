using System;
using System.Linq;
using System.Text;
using System.Threading;
using System.Collections.Generic;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Windows.Media.Ocr;
using Windows.Graphics.Imaging;
using Windows.Storage.Streams;

// Text in a picture, read by the engine that is part of Windows. Nothing leaves the computer.
partial class Luna{
 static class Reader{
  sealed class Word{public string Text;public double X,Y,W,H;}
  public static bool Ready{get{try{return OcrEngine.AvailableRecognizerLanguages.Count>0;}catch{return false;}}}
  // Runs on a worker thread. The answer comes on the interface thread.
  public static void Read(BitmapSource picture,Action<string> done){
   var ui=System.Windows.Threading.Dispatcher.CurrentDispatcher;
   ThreadPool.QueueUserWorkItem(delegate{string t;try{t=Text(picture);}catch(Exception ex){Log.Write("reading failed: "+ex.GetType().Name+" "+ex.HResult.ToString("X8"));t=null;}ui.BeginInvoke(new Action(()=>done(t)));});}
  public static string Text(BitmapSource picture){
   uint limit=OcrEngine.MaxImageDimension;double most=Math.Max(picture.PixelWidth,picture.PixelHeight),zoom=most*3<=limit&&most<1300?3:most*2<=limit&&most<2600?2:Math.Min(1,limit/most);
   BitmapSource b=zoom==1?picture:new TransformedBitmap(picture,new ScaleTransform(zoom,zoom));b=new FormatConvertedBitmap(b,PixelFormats.Pbgra32,null,0);
   int w=b.PixelWidth,h=b.PixelHeight;var bytes=new byte[w*h*4];b.CopyPixels(bytes,w*4,0);
   var writer=new DataWriter();writer.WriteBytes(bytes);
   using(var soft=new SoftwareBitmap(BitmapPixelFormat.Bgra8,w,h,BitmapAlphaMode.Premultiplied)){
    soft.CopyFromBuffer(writer.DetachBuffer());
    // Each engine knows one alphabet well. The picture is read by all of them and the best words are kept.
    var all=new List<List<List<Word>>>();
    foreach(var language in OcrEngine.AvailableRecognizerLanguages.Take(4)){
     var engine=OcrEngine.TryCreateFromLanguage(language);if(engine==null)continue;var r=Media.Wait(engine.RecognizeAsync(soft));
     all.Add(r.Lines.Select(l=>l.Words.Select(x=>new Word{Text=x.Text,X=x.BoundingRect.X,Y=x.BoundingRect.Y,W=x.BoundingRect.Width,H=x.BoundingRect.Height}).ToList()).ToList());}
    return Join(all);
   }
  }
  static bool Cyrillic(char c){return c>=0x400&&c<0x530;}
  static bool Latin(char c){return c<0x250&&Char.IsLetter(c);}
  // How much a word looks like a word: one alphabet, usual capitals, no signs in the middle.
  public static double Sense(string t){
   int n=t.Length;if(n==0)return 0;int cyr=t.Count(Cyrillic),lat=t.Count(Latin),digits=t.Count(Char.IsDigit);double s=1;
   if(cyr>0&&lat>0)s-=.6;if((cyr>0||lat>0)&&digits>0)s-=.15;
   string core=t.Trim('.',',',';',':','!','?','"','\'','(',')','«','»','—','-','…');int odd=core.Count(c=>!Char.IsLetterOrDigit(c)&&"-'’._/@:%+&#".IndexOf(c)<0);s-=.35*odd;
   var letters=core.Where(Char.IsLetter).ToArray();
   if(letters.Length>1){bool upper=letters.All(Char.IsUpper),lower=letters.Skip(1).All(Char.IsLower);if(!upper&&!lower)s-=.4;}
   if("[]{}|\\~^<>".Any(c=>t.IndexOf(c)>=0))s-=.3;return s;}
  static bool Same(Word a,Word b){
   double x=Math.Min(a.X+a.W,b.X+b.W)-Math.Max(a.X,b.X),y=Math.Min(a.Y+a.H,b.Y+b.H)-Math.Max(a.Y,b.Y);return x>0&&y>0&&x>=.5*Math.Min(a.W,b.W)&&y>=.4*Math.Min(a.H,b.H);}
  static string Join(List<List<List<Word>>> all){
   if(all.Count==0)return "";
   // The reading with the most sense gives the lines, the others offer their words for the same places.
   Func<List<List<Word>>,double> total=r=>r.Sum(l=>l.Sum(x=>Sense(x.Text)*x.Text.Length));var first=all.OrderByDescending(total).First();var rest=all.Where(r=>r!=first).Select(r=>r.SelectMany(l=>l).ToList()).ToList();var others=rest.SelectMany(r=>r).ToList();
   // Two words that one engine has glued together are taken apart when another one saw the gap.
   foreach(var line in first)for(int i=0;i<line.Count;i++){var w=line[i];foreach(var r in rest){var parts=r.Where(o=>Same(w,o)&&o.X>=w.X-w.H*.4&&o.X+o.W<=w.X+w.W+w.H*.4).OrderBy(o=>o.X).ToList();if(parts.Count>1&&String.Concat(parts.Select(o=>o.Text))==w.Text){line.RemoveAt(i);line.InsertRange(i,parts);i+=parts.Count-1;break;}}}
   var text=new StringBuilder();double bottom=-1,height=0;
   foreach(var line in first){
    if(line.Count==0)continue;var options=line.Select(w=>{var l=new List<Word>{w};l.AddRange(others.Where(o=>Same(w,o)&&o.W<w.W*1.6&&w.W<o.W*1.6));return l;}).ToList();
    // Words such as "cop" and "сор" look alike. The clear words of the line decide.
    int lean=0;foreach(var o in options){var best=o.OrderByDescending(x=>Sense(x.Text)).First();if(o.Any(x=>x!=best&&Sense(x.Text)>Sense(best.Text)-.2))continue;if(best.Text.Any(Cyrillic))lean++;else if(best.Text.Any(Latin))lean--;}
    double top=line.Min(w=>w.Y);if(text.Length>0)text.Append(bottom>=0&&top-bottom>height*1.1?"\r\n\r\n":"\r\n");
    text.Append(String.Join(" ",options.Select(o=>o.OrderByDescending(x=>Sense(x.Text)+(lean>0&&x.Text.Any(Cyrillic)||lean<0&&x.Text.Any(Latin)?.12:0)).First().Text)));
    height=line.Max(w=>w.H);bottom=top+height;
   }
   return text.ToString();}
 }
}

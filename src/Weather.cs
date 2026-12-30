using System;
using System.Linq;
using System.Threading;
using System.Globalization;
using System.Collections;
using System.Collections.Generic;
using System.Windows.Threading;

// Weather in the calendar, only after the user has typed a city. The city name goes to open-meteo.com and nowhere else.
partial class Luna{
 static class Weather{
  public sealed class Day{public DateTime Date;public int Code;public double High,Low;}
  public sealed class State{public string Asked="",Place="";public double Degrees;public int Code;public List<Day> Days=new List<Day>();public DateTime Time;}
  public static volatile State Now;public static volatile string Problem;public static event Action Changed;static int busy;static DateTime tried;
  public static bool On{get{return opt.City!=null&&opt.City.Trim().Length>0;}}
  static object Json(string url){return new System.Web.Script.Serialization.JavaScriptSerializer().DeserializeObject(System.Text.Encoding.UTF8.GetString(Update.Download(url)));}
  static object At(object o,params object[] path){
   foreach(var k in path){var d=o as Dictionary<string,object>;var a=o as object[];if(d!=null&&k is string){if(!d.TryGetValue((string)k,out o))return null;}else if(a!=null&&k is int&&(int)k<a.Length)o=a[(int)k];else return null;}return o;}
  static double Num(object o){return Convert.ToDouble(o,CultureInfo.InvariantCulture);}
  public static void Ask(){
   if(!On)return;string city=opt.City.Trim();var have=Now;
   if(have!=null&&have.Asked==city&&(DateTime.UtcNow-have.Time).TotalMinutes<30||(DateTime.UtcNow-tried).TotalSeconds<5||Interlocked.Exchange(ref busy,1)==1)return;
   tried=DateTime.UtcNow;var ui=Dispatcher.CurrentDispatcher;
   ThreadPool.QueueUserWorkItem(delegate{
    try{
     var found=At(Json("https://geocoding-api.open-meteo.com/v1/search?count=1&language=ru&name="+Uri.EscapeDataString(city)),"results",0);
     if(found==null){Now=null;Problem="Город не найден";}
     else{
      string where="latitude="+Num(At(found,"latitude")).ToString("0.00",CultureInfo.InvariantCulture)+"&longitude="+Num(At(found,"longitude")).ToString("0.00",CultureInfo.InvariantCulture);
      var r=Json("https://api.open-meteo.com/v1/forecast?"+where+"&current=temperature_2m,weather_code&daily=weather_code,temperature_2m_max,temperature_2m_min&timezone=auto&forecast_days=5");
      var s=new State{Asked=city,Place=(string)At(found,"name"),Degrees=Num(At(r,"current","temperature_2m")),Code=(int)Num(At(r,"current","weather_code")),Time=DateTime.UtcNow};
      for(int i=0;At(r,"daily","time",i)!=null;i++)s.Days.Add(new Day{Date=DateTime.Parse((string)At(r,"daily","time",i),CultureInfo.InvariantCulture),Code=(int)Num(At(r,"daily","weather_code",i)),High=Num(At(r,"daily","temperature_2m_max",i)),Low=Num(At(r,"daily","temperature_2m_min",i))});
      Now=s;Problem=null;
     }
    }catch(Exception ex){Problem="Нет связи с погодой";Log.Write("weather: "+ex.GetType().Name);}
    Interlocked.Exchange(ref busy,0);ui.BeginInvoke(new Action(delegate{var c=Changed;if(c!=null)c();}));});
  }
  public static string Sign(int c){return c==0?"☀":c<=2?"⛅":c==3?"☁":c<=48?"🌫":c<=67||c>=80&&c<=82?"🌧":c<=77||c==85||c==86?"❄":"⛈";}
  public static string Words(int c){return c==0?"Ясно":c<=2?"Переменная облачность":c==3?"Пасмурно":c<=48?"Туман":c<=57?"Морось":c<=67||c>=80&&c<=82?"Дождь":c<=77||c==85||c==86?"Снег":"Гроза";}
  public static string Degrees(double d){double r=Math.Round(d);return (r>0?"+":r<0?"−":"")+Math.Abs(r)+"°";}
 }
}

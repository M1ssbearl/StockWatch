using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace StockWatch {
    class Quote {
        public string Code, Name, Source;
        public DateTime Stamp;
        public double Price, Previous, Open, High, Low, Percent;
        public string Format(double n) {
            bool etf = Code.StartsWith("sh5") || Code.StartsWith("sz1");
            return n > 0 ? n.ToString(etf ? "0.000" : "0.00", CultureInfo.InvariantCulture) : "—";
        }
        public string Change {
            get { return Price <= 0 || Previous <= 0 ? "—" :
                Percent.ToString("+0.00'%';-0.00'%';0.00'%'", CultureInfo.InvariantCulture); }
        }
    }
    class Series {
        public string Day;
        public List<double> Values = new List<double>();
    }
    static class Market {
        public static readonly string[] Indexes = { "sh000001", "sz399001", "sz399006" };
        public static readonly string[] Labels = { "上证指数", "深证成指", "创业板指" };
        public static DateTime Now { get { return DateTime.UtcNow.AddHours(8); } }
        public static bool IsCode(string s) { return Regex.IsMatch(s, @"^(sh|sz|bj)[0-9]{6}$"); }
        public static string Code(string s) {
            s = s.Trim().ToLowerInvariant();
            if (IsCode(s)) return s;
            if (!Regex.IsMatch(s, @"^[0-9]{6}$")) return "";
            if (s.StartsWith("92") || s[0]=='8' || s[0]=='4') return "bj" + s;
            if (s[0]=='6' || s[0]=='5' || s[0]=='9') return "sh" + s;
            return "sz" + s;
        }
        static string Get(string url, bool utf8=false) {
            var req = (HttpWebRequest)WebRequest.Create(url);
            req.UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) StockWatch/1.0";
            req.Referer = url.Contains("sinajs") ? "https://finance.sina.com.cn/" : "https://gu.qq.com/";
            req.Timeout = req.ReadWriteTimeout = 4500;
            req.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate;
            req.CachePolicy = new System.Net.Cache.RequestCachePolicy(System.Net.Cache.RequestCacheLevel.NoCacheNoStore);
            using(var res = req.GetResponse())
            using(var sr = new StreamReader(res.GetResponseStream(), utf8 ? Encoding.UTF8 : Encoding.GetEncoding(936)))
                return sr.ReadToEnd();
        }
        static double Num(string s) {
            double v;
            return double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out v)
                && !double.IsInfinity(v) && !double.IsNaN(v) ? v : 0;
        }
        public static List<Quote> Fetch(string[] codes, bool sina) {
            var data = new List<Quote>();
            if (codes.Length==0) return data;
            string result = Get((sina ? "https://hq.sinajs.cn/list=" : "https://qt.gtimg.cn/q=") + string.Join(",",codes));
            foreach(Match match in Regex.Matches(result, @"(?<id>(?:sh|sz|bj)[0-9]{6})=""(?<body>[^""]*)""")) {
                string id = match.Groups["id"].Value;
                string[] a = match.Groups["body"].Value.Split(sina ? ',' : '~');
                if (!codes.Contains(id) || a.Length < (sina ? 32 : 35)) continue;
                DateTime stamp;
                if (!DateTime.TryParseExact(sina ? a[30]+" "+a[31] : a[30],
                    sina ? "yyyy-MM-dd HH:mm:ss" : "yyyyMMddHHmmss", CultureInfo.InvariantCulture, DateTimeStyles.None, out stamp)) continue;
                var q = new Quote { Code=id, Name=a[sina?0:1].Trim(), Stamp=stamp, Price=Num(a[3]),
                    Previous=Num(a[sina?2:4]), Open=Num(a[sina?1:5]), High=Num(a[sina?4:33]), Low=Num(a[sina?5:34]),
                    Source=sina ? "新浪" : "腾讯" };
                if (q.Name.Length==0 || q.Price<0) continue;
                q.Percent = !sina && a[32].Length>0 ? Num(a[32]) : q.Previous>0 ? (q.Price/q.Previous-1)*100 : 0;
                data.Add(q);
            }
            return data;
        }
        public static List<Quote> Quotes(string[] codes) {
            var list = new List<Quote>();
            try { list = Fetch(codes,false); } catch(WebException) {} catch(IOException) {}
            var missing = codes.Except(list.Select(q=>q.Code)).ToArray();
            if(missing.Length>0) {
                try { list.AddRange(Fetch(missing,true)); } catch(WebException) {} catch(IOException) {}
            }
            return list;
        }
        public static List<Quote> Find(string input) {
            string direct = Code(input);
            if (direct.Length>0) return Quotes(new[]{direct});
            var results = new List<Quote>();
            string data = Get("https://smartbox.gtimg.cn/s3/?q="+Uri.EscapeDataString(input)+"&t=all", true);
            foreach (string item in data.Replace("v_hint=","").Trim(' ', '"', ';', '\r','\n').Split('^')) {
                var f = item.Split('~');
                if(f.Length<3 || !IsCode(f[0]+f[1])) continue;
                string name = Regex.Replace(f[2],@"\\u([a-fA-F0-9]{4})",m=>((char)Convert.ToInt32(m.Groups[1].Value,16)).ToString());
                results.Add(new Quote { Code=f[0]+f[1], Name=name });
            }
            return results;
        }
        public static Series Minutes(string code) {
            string json = Get("https://web.ifzq.gtimg.cn/appstock/app/minute/query?code="+code, true);
            object node = new JavaScriptSerializer().DeserializeObject(json);
            foreach(string key in new[]{"data",code,"data"}) {
                var dict = node as Dictionary<string,object>;
                if (dict==null || !dict.TryGetValue(key,out node)) return null;
            }
            var obj = node as Dictionary<string,object>;
            if (obj==null || !obj.ContainsKey("data") || !obj.ContainsKey("date")) return null;
            var series = new Series{Day=Convert.ToString(obj["date"])};
            foreach(var row in (object[])obj["data"]) {
                var vals = row.ToString().Split(' ');
                if(vals.Length>1 && Num(vals[1])>0) series.Values.Add(Num(vals[1]));
            }
            return series.Values.Count>0 ? series : null;
        }
    }
}

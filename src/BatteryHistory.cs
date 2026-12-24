using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace JiGe {
    internal sealed class UiBatterySample {
        internal readonly string DeviceKey, Name;
        internal readonly DateTime TimeUtc;
        internal readonly int Percent;
        internal readonly bool? Charging;
        internal readonly bool Full, GapBefore;
        internal UiBatterySample(string key,string name,DateTime utc,int percent,bool? charging,bool full=false,bool gap=false) {
            DeviceKey=key; Name=name; TimeUtc=utc; Percent=percent; Charging=charging;
            Full=full && charging==true && percent==100; GapBefore=gap;
        }
        static readonly Regex PrivateText=new Regex(@"(?i)(?:hid|usb|bthenum)[\\#]\S+|[a-z]:\\\S+|\b[0-9a-f]{2}(?:[:-][0-9a-f]{2}){5}\b|(?:serial(?:\s+number)?|s/n|序列号)\s*[:：=#]?\s*\S+",RegexOptions.CultureInvariant);
        internal static string CleanName(string name) {
            name=new string((name??"").Where(c=>!Char.IsControl(c) && !Char.IsSurrogate(c) &&
                CharUnicodeInfo.GetUnicodeCategory(c)!=UnicodeCategory.Format).Take(160).ToArray());
            var clean=PrivateText.Replace(name,"[已隐藏]").Trim();
            return clean.Length==0?"外设":clean.Substring(0,Math.Min(80,clean.Length));
        }
        internal static string KeyFor(string deviceId) {
            if (String.IsNullOrWhiteSpace(deviceId)) return "";
            using(var sha=SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes("JiGe-history-v1:"+deviceId)))
                .Replace("-","").Substring(0,24).ToLowerInvariant();
        }
        internal static UiBatterySample From(WidgetDevice device,DateTime nowUtc) {
            if (device==null || device.Failures!=0 || device.LinkLostAt.HasValue || device.Id==F1Activity.DisplayId ||
                !WidgetDevice.HasLevel(device.Last) || !WidgetDevice.HasReliableDisplayLevel(device,device.Last) || device.Last.Cached) return null;
            var last=device.Last;
            var raw=last.Level;
            int percent;
            if (!raw.EndsWith("%",StringComparison.Ordinal) ||
                !Int32.TryParse(raw.Substring(0,raw.Length-1),NumberStyles.None,CultureInfo.InvariantCulture,out percent) ||
                percent<0 || percent>100) return null;
            var time=last.MeasuredAtUtc??device.LastRead;
            if (time.Kind!=DateTimeKind.Utc) time=time.ToUniversalTime();
            if (time<nowUtc.AddMinutes(-3) || time>nowUtc.AddSeconds(5)) return null;
            var key=KeyFor(device.Id);
            if (key.Length==0) return null;
            bool? charging=(last.Charge=="未充电")?(bool?)false:
                (last.Charge=="充电中" || last.Charge=="已充满")?(bool?)true:null;
            return new UiBatterySample(key,CleanName(device.Name),time,percent,charging,last.Charge=="已充满");
        }
    }

    // All inputs are a current snapshot of real samples, not individual device event updates.
    // Persist the break on the first new valid sample rather than storing a guessed percentage.
    internal sealed class HistoryContinuity {
        readonly HashSet<string> present=new HashSet<string>(StringComparer.Ordinal);
        readonly Dictionary<string,DateTime> previous=new Dictionary<string,DateTime>(StringComparer.Ordinal);
        internal UiBatterySample[] Observe(IEnumerable<UiBatterySample> current) {
            var now=new HashSet<string>(StringComparer.Ordinal);
            var output=new List<UiBatterySample>();
            foreach(var s in current.GroupBy(row=>row.DeviceKey).Select(group=>group.OrderByDescending(v=>v.TimeUtc).First())) {
                DateTime seen;
                bool had=previous.TryGetValue(s.DeviceKey,out seen);
                if(had && s.TimeUtc<=seen) {
                    if(present.Contains(s.DeviceKey)) now.Add(s.DeviceKey);
                    continue;
                }
                now.Add(s.DeviceKey);
                bool gap=s.GapBefore || !present.Contains(s.DeviceKey);
                output.Add(new UiBatterySample(s.DeviceKey,s.Name,s.TimeUtc,s.Percent,s.Charging,s.Full,gap));
                previous[s.DeviceKey]=s.TimeUtc;
            }
            present.Clear();
            foreach(string key in now) present.Add(key);
            if(previous.Count>512)
                foreach(var old in previous.OrderBy(p=>p.Value).Take(previous.Count-512).Select(p=>p.Key).ToArray())
                    previous.Remove(old);
            return output.ToArray();
        }
    }

    internal sealed class HistoryCharge {
        internal readonly DateTime StartedUtc;
        internal readonly DateTime? EndedUtc;
        internal TimeSpan? Duration { get { return EndedUtc.HasValue?(TimeSpan?)(EndedUtc.Value-StartedUtc):null; } }
        internal HistoryCharge(DateTime start,DateTime? end) { StartedUtc=start; EndedUtc=end; }
    }
    internal sealed class BatteryHistoryStats {
        internal int TodayUsed {get;set;}
        internal TimeSpan Online {get;set;}
        internal DateTime? LastFullUtc {get;set;}
        internal TimeSpan? EstimatedRemaining {get;set;}
        internal const int EstimateMinimumIntervals=12;
        internal const int EstimateMinimumDrop=8;
        internal const int EstimateMinimumHours=2;
        internal int EstimateIntervals {get;set;}
        internal int EstimateDrop {get;set;}
        internal TimeSpan EstimateObserved {get;set;}
        internal bool EstimateHasRecentSample {get;set;}
        internal bool? EstimateCharging {get;set;}
        internal readonly List<HistoryCharge> Charges=new List<HistoryCharge>();
    }
    internal sealed class BatteryHistory {
        const long MaxBytes=48L*1024*1024;
        const int MaxQueue=512;
        static readonly TimeSpan Gap=TimeSpan.FromMinutes(8);
        static readonly TimeSpan Recent=TimeSpan.FromMinutes(12);
        static readonly Encoding Utf8=new UTF8Encoding(false);
        static readonly Regex SafeKey=new Regex(@"\A[0-9a-f]{24}\z",RegexOptions.CultureInvariant);
        static readonly BatteryHistory Local=new BatteryHistory(Path.Combine(ApplicationPaths.DataDirectory,"battery-history-v1.tsv"));
        readonly string path;
        readonly string mutex;
        readonly object queueLock=new object();
        readonly Queue<UiBatterySample> pending=new Queue<UiBatterySample>();
        readonly HistoryContinuity continuity=new HistoryContinuity();
        readonly Dictionary<string,UiBatterySample> lastByDevice=new Dictionary<string,UiBatterySample>(StringComparer.Ordinal);
        bool draining;
        int retention=90;
        DateTime lastCompaction, nextIdleCompaction;
        internal BatteryHistory(string file) {
            path=Path.GetFullPath(file);
            mutex=@"Local\JiGe.History."+UiBatterySample.KeyFor(path.ToUpperInvariant());
        }
        static DateTime Cutoff(DateTime now,int days) { return now.AddDays(-Math.Max(1,Math.Min(365,days))); }
        internal static void Record(IEnumerable<UiBatterySample> samples) {
            Local.Schedule(samples,ControlPreferences.Load().HistoryDays);
        }
        internal static List<UiBatterySample> Read(DateTime nowUtc,int days=90) { return Local.Load(nowUtc,days); }
        internal static bool Clear() { return Local.Erase(); }
        internal static void SetRetention(int days) {
            lock(Local.queueLock) Local.retention=Math.Max(1,Math.Min(365,days));
            ThreadPool.QueueUserWorkItem(delegate { Local.Compact(DateTime.UtcNow,days); });
        }

        void Schedule(IEnumerable<UiBatterySample> samples,int days) {
            if (samples==null) return;
            lock(queueLock) {
                retention=days;
                foreach(var sample in continuity.Observe(samples.Where(IsValid).Take(64))) {
                    if (pending.Count>=MaxQueue) pending.Dequeue();
                    pending.Enqueue(sample);
                }
                if(pending.Count==0 && !draining && DateTime.UtcNow>=nextIdleCompaction) {
                    nextIdleCompaction=DateTime.UtcNow.AddHours(12);
                    ThreadPool.QueueUserWorkItem(delegate {
                        int keep;
                        lock(queueLock) keep=retention;
                        Compact(DateTime.UtcNow,keep);
                    });
                }
                if (draining || pending.Count==0) return;
                draining=true;
            }
            ThreadPool.QueueUserWorkItem(delegate {
                while(true) {
                    UiBatterySample[] batch;
                    int keep;
                    lock(queueLock) {
                        if (pending.Count==0) { draining=false; return; }
                        batch=pending.ToArray(); pending.Clear(); keep=retention;
                    }
                    SaveBatch(batch,DateTime.UtcNow,keep);
                }
            });
        }
        static bool IsValid(UiBatterySample s) {
            return s!=null && s.DeviceKey!=null && SafeKey.IsMatch(s.DeviceKey) &&
                s.Name!=null && s.Name.Length<=80 && s.Percent>=0 && s.Percent<=100 &&
                s.TimeUtc.Kind==DateTimeKind.Utc && s.TimeUtc.Year>=2020;
        }
        T Locked<T>(Func<T> action,T onFailure) {
            try {
                using(var m=new Mutex(false,mutex)) {
                    bool taken;
                    try { taken=m.WaitOne(2000); } catch(AbandonedMutexException) { taken=true; }
                    if (!taken) return onFailure;
                    try { return action(); } finally { m.ReleaseMutex(); }
                }
            } catch(IOException) { return onFailure; }
            catch(UnauthorizedAccessException) { return onFailure; }
            catch(System.Security.SecurityException) { return onFailure; }
        }
        string Encode(UiBatterySample s) {
            return String.Join("\t",new[]{s.DeviceKey,s.TimeUtc.Ticks.ToString(CultureInfo.InvariantCulture),
                s.Percent.ToString(CultureInfo.InvariantCulture),(s.GapBefore?"!":"")+(s.Charging==null?"?":s.Charging==true?(s.Full?"F":"1"):"0"),
                Uri.EscapeDataString(UiBatterySample.CleanName(s.Name))});
        }
        static UiBatterySample Decode(string line) {
            if (String.IsNullOrEmpty(line)||line.Length>1400) return null;
            var f=line.Split('\t');
            long ticks; int pct;
            if (f.Length!=5 || !SafeKey.IsMatch(f[0]) || !Int64.TryParse(f[1],NumberStyles.None,CultureInfo.InvariantCulture,out ticks)
                || ticks<new DateTime(2020,1,1).Ticks || ticks>DateTime.MaxValue.Ticks
                || !Int32.TryParse(f[2],NumberStyles.None,CultureInfo.InvariantCulture,out pct) || pct<0 || pct>100) return null;
            bool gap=f[3].StartsWith("!",StringComparison.Ordinal);
            string state=gap?f[3].Substring(1):f[3];
            if(!(state=="?" || state=="1" || state=="0" || state=="F")) return null;
            try { return new UiBatterySample(f[0],UiBatterySample.CleanName(Uri.UnescapeDataString(f[4])),
                new DateTime(ticks,DateTimeKind.Utc),pct,state=="?"?(bool?)null:state!="0",state=="F",gap); }
            catch(UriFormatException) { return null; }
        }
        IEnumerable<UiBatterySample> ReadRows(DateTime now,int days) {
            if (!File.Exists(path)) yield break;
            var cutoff=Cutoff(now,days);
            using(var fs=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read)) {
                if (fs.Length>MaxBytes*2) yield break;
                using(var sr=new StreamReader(fs,Utf8,true)) {
                    string line;
                    while((line=sr.ReadLine())!=null) {
                        var s=Decode(line);
                        if (s!=null && s.TimeUtc>=cutoff && s.TimeUtc<=now.AddSeconds(5)) yield return s;
                    }
                }
            }
        }
        internal List<UiBatterySample> Load(DateTime now,int days) {
            return Locked(()=>ReadRows(now,days).OrderBy(r=>r.TimeUtc).ToList(),new List<UiBatterySample>());
        }
        internal bool Erase() {
            bool success=Locked(()=>{
                if (File.Exists(path)) File.Delete(path);
                // Marker drops batches captured before a deliberate clear by the other process.
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.WriteAllText(path+".cleared",DateTime.UtcNow.Ticks.ToString(CultureInfo.InvariantCulture),Utf8);
                lastByDevice.Clear();
                return true;
            },false);
            return success;
        }
        DateTime ClearedAt() {
            if (!File.Exists(path+".cleared")) return DateTime.MinValue;
            long ticks;
            return Int64.TryParse(File.ReadAllText(path+".cleared"),NumberStyles.None,CultureInfo.InvariantCulture,out ticks)
                && ticks>=0 && ticks<=DateTime.MaxValue.Ticks?new DateTime(ticks,DateTimeKind.Utc):DateTime.MinValue;
        }
        internal int SaveBatch(IEnumerable<UiBatterySample> samples,DateTime now,int days) {
            return Locked(()=>{
                var cleared=ClearedAt();
                var cutoff=Cutoff(now,days);
                var selected=new List<UiBatterySample>();
                foreach(var s in samples.Where(IsValid).Where(s=>s.TimeUtc>=cutoff && s.TimeUtc<=now.AddSeconds(5) && s.TimeUtc>cleared)
                        .OrderBy(s=>s.TimeUtc)) {
                    UiBatterySample prior;
                    if (lastByDevice.TryGetValue(s.DeviceKey,out prior) && prior.TimeUtc>cleared &&
                        (s.TimeUtc<=prior.TimeUtc || (!s.GapBefore && s.Percent==prior.Percent && s.Charging==prior.Charging &&
                        s.Full==prior.Full && s.TimeUtc-prior.TimeUtc<TimeSpan.FromMinutes(3)))) continue;
                    selected.Add(s);
                    lastByDevice[s.DeviceKey]=s;
                }
                if (selected.Count==0) return 0;
                if (lastByDevice.Count>512)
                    foreach(var key in lastByDevice.OrderBy(p=>p.Value.TimeUtc).Take(lastByDevice.Count-512).Select(p=>p.Key).ToArray())
                        lastByDevice.Remove(key);
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.AppendAllLines(path,selected.Select(Encode),Utf8);
                if (now-lastCompaction>TimeSpan.FromHours(12) || new FileInfo(path).Length>MaxBytes) {
                    CompactCore(now,days);
                    lastCompaction=now;
                }
                return selected.Count;
            },0);
        }
        internal bool Compact(DateTime now,int days) {
            return Locked(()=>{CompactCore(now,days);lastCompaction=now;return true;},false);
        }
        void CompactCore(DateTime now,int days) {
            if (!File.Exists(path)) return;
            var keep=new List<string>();
            long bytes=0;
            foreach(var s in ReadRows(now,days).OrderByDescending(s=>s.TimeUtc).Take(420000)) {
                string line=Encode(s);
                bytes+=Utf8.GetByteCount(line)+2;
                if(bytes>MaxBytes-1024*1024) break;
                keep.Add(line);
            }
            keep.Reverse();
            string temp=path+".tmp";
            File.WriteAllLines(temp,keep,Utf8);
            File.Replace(temp,path,null);
        }
        internal static List<UiBatterySample> ChartPoints(IEnumerable<UiBatterySample> samples,int maxPoints=400) {
            var source=samples.Where(IsValid).OrderBy(s=>s.TimeUtc).ToArray();
            if(source.Length==0) return new List<UiBatterySample>();
            int bound=Math.Max(4,Math.Min(2000,maxPoints));
            var indices=new SortedSet<int>();
            if (source.Length<=bound) for(int i=0;i<source.Length;i++) indices.Add(i);
            else {
                indices.Add(0); indices.Add(source.Length-1);
                int buckets=(bound-2)/2;
                for(int b=0;b<buckets;b++) {
                    int a=1+b*(source.Length-2)/buckets, z=1+(b+1)*(source.Length-2)/buckets;
                    int low=a,high=a;
                    for(int i=a+1;i<z;i++) {
                        if(source[i].Percent<source[low].Percent) low=i;
                        if(source[i].Percent>=source[high].Percent) high=i;
                    }
                    indices.Add(low); indices.Add(high);
                }
            }
            var result=new List<UiBatterySample>();
            int last=-1;
            foreach(int i in indices) {
                bool gap=false;
                for(int j=last+1;j<=i && j>0;j++) {
                    if(source[j].TimeUtc-source[j-1].TimeUtc>Gap || source[j].GapBefore) gap=true;
                }
                if(last<0) gap=source[i].GapBefore;
                var s=source[i];
                result.Add(new UiBatterySample(s.DeviceKey,s.Name,s.TimeUtc,s.Percent,s.Charging,s.Full,gap));
                last=i;
            }
            return result;
        }
        internal static BatteryHistoryStats Summarize(IEnumerable<UiBatterySample> samples,DateTime nowUtc) {
            var rows=samples.Where(IsValid).Where(s=>s.TimeUtc<=nowUtc.AddSeconds(5)).OrderBy(s=>s.TimeUtc).ToArray();
            var stats=new BatteryHistoryStats();
            var startOfToday=nowUtc.ToLocalTime().Date.ToUniversalTime();
            DateTime? chargeStart=null;
            int decline=0, contacts=0; double hours=0;
            string key=rows.Length==0?null:rows[0].DeviceKey;
            if(rows.Any(r=>r.DeviceKey!=key)) return stats;
            for(int i=0;i<rows.Length;i++) {
                var r=rows[i];
                if(r.Full) stats.LastFullUtc=r.TimeUtc;
                if(i==0) continue;
                var p=rows[i-1];
                var elapsed=r.TimeUtc-p.TimeUtc;
                bool continuous=elapsed>TimeSpan.Zero && elapsed<=Gap && !r.GapBefore;
                if(!continuous) {
                    if(chargeStart.HasValue) stats.Charges.Add(new HistoryCharge(chargeStart.Value,null));
                    chargeStart=null; decline=contacts=0; hours=0; continue;
                }
                stats.Online+=elapsed;
                if(p.Charging==false && r.Charging==true) chargeStart=r.TimeUtc;
                else if(chargeStart.HasValue && r.Charging!=true) {
                    stats.Charges.Add(new HistoryCharge(chargeStart.Value,r.Charging==false?(DateTime?)r.TimeUtc:null));
                    chargeStart=null;
                }
                if(p.Charging!=false || r.Charging!=false) { decline=contacts=0; hours=0; continue; }
                int drop=p.Percent-r.Percent;
                if(drop>0 && p.TimeUtc>=startOfToday) stats.TodayUsed+=drop;
                if(drop<0 || drop>10) { decline=contacts=0; hours=0; continue; }
                if(p.TimeUtc>=nowUtc.AddDays(-7)) {
                    hours+=elapsed.TotalHours; decline+=drop; contacts++;
                }
            }
            if(chargeStart.HasValue) stats.Charges.Add(new HistoryCharge(chargeStart.Value,null));
            stats.EstimateIntervals=contacts;
            stats.EstimateDrop=decline;
            stats.EstimateObserved=TimeSpan.FromHours(hours);
            stats.EstimateHasRecentSample=rows.Length>0 && nowUtc-rows.Last().TimeUtc<=Recent;
            stats.EstimateCharging=rows.Length==0?(bool?)null:rows.Last().Charging;
            if(stats.EstimateHasRecentSample && stats.EstimateCharging==false &&
                contacts>=BatteryHistoryStats.EstimateMinimumIntervals && hours>=BatteryHistoryStats.EstimateMinimumHours &&
                decline>=BatteryHistoryStats.EstimateMinimumDrop)
                stats.EstimatedRemaining=TimeSpan.FromHours(Math.Min(720,rows.Last().Percent*hours/decline));
            return stats;
        }
        static string Csv(string value) {
            string s=value??"";
            if(s.TrimStart().Length>0 && "=+-@".IndexOf(s.TrimStart()[0])>=0) s="'"+s;
            return "\""+s.Replace("\"","\"\"")+"\"";
        }
        internal static void ExportCsv(string target,IEnumerable<UiBatterySample> samples) {
            var lines=samples.Where(IsValid).OrderBy(s=>s.TimeUtc).Select(s=>
                String.Join(",",new[]{Csv(s.Name),Csv(s.TimeUtc.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss zzz",CultureInfo.InvariantCulture)),
                    s.Percent.ToString(CultureInfo.InvariantCulture),Csv(s.Full?"已充满":s.Charging==true?"充电":s.Charging==false?"未充电":"未知")}));
            File.WriteAllLines(target,new[]{"设备,采样时间,电量百分比,充电状态"}.Concat(lines),new UTF8Encoding(true));
        }
    }
}



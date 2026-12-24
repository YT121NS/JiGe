using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace JiGe {
    internal sealed partial class UiNotificationOptions {
        static readonly string SettingsPath=Path.Combine(ApplicationPaths.DataDirectory,"ui-notifications-v1.ini");
        static readonly Regex DeviceRuleKey=new Regex(@"\A[0-9a-f]{24}\z",RegexOptions.CultureInvariant);
        static readonly Encoding Utf8=new UTF8Encoding(false);
        static int Clamp(int value,int min,int max) { return Math.Max(min,Math.Min(max,value)); }
        static T WithLock<T>(string path,Func<T> change,T fallback) {
            string key=UiBatterySample.KeyFor(Path.GetFullPath(path).ToUpperInvariant());
            try {
                using(var mutex=new Mutex(false,@"Local\JiGe.NotificationSettings."+key)) {
                    bool granted;
                    try { granted=mutex.WaitOne(1500); } catch(AbandonedMutexException) { granted=true; }
                    if(!granted) return fallback;
                    try { return change(); } finally { mutex.ReleaseMutex(); }
                }
            } catch(IOException) { return fallback; }
            catch(UnauthorizedAccessException) { return fallback; }
            catch(System.Security.SecurityException) { return fallback; }
        }
        internal static DateTime Updated() {
            try {return File.GetLastWriteTimeUtc(SettingsPath);}
            catch(IOException){return DateTime.MinValue;} catch(UnauthorizedAccessException){return DateTime.MinValue;}
        }
        internal static UiNotificationOptions Load() { return Load(SettingsPath); }
        internal static UiNotificationOptions Load(string path) {
            var result=new UiNotificationOptions();
            return WithLock(path,()=>{
                if(!File.Exists(path) || new FileInfo(path).Length>16384) return result;
                var values=new Dictionary<string,int>(StringComparer.Ordinal);
                var rules=new Dictionary<string,int[]>(StringComparer.Ordinal);
                foreach(string line in File.ReadAllLines(path,Utf8)) {
                    var fields=line.Split('=');
                    if(fields.Length!=2) continue;
                    string key=fields[0];
                    if(key=="games") {
                        result.GameProcesses=GameModeDetector.ParseGameProcesses(fields[1]);
                    } else if(DeviceRuleKey.IsMatch(key) && rules.Count<64) {
                        var bits=fields[1].Split(',');
                        var nums=new int[4];
                        if(bits.Length==4 && Enumerable.Range(0,4).All(i=>Int32.TryParse(bits[i],NumberStyles.None,CultureInfo.InvariantCulture,out nums[i])))
                            rules[key]=nums;
                    } else {
                        int n;
                        if(Int32.TryParse(fields[1],NumberStyles.None,CultureInfo.InvariantCulture,out n)) values[key]=n;
                    }
                }
                if(!values.ContainsKey("version") || values["version"]!=1) return new UiNotificationOptions();
                Func<string,int,int> get=(key,fallback)=>values.ContainsKey(key)?values[key]:fallback;
                result.Enabled=get("enabled",1)==1; result.DoNotDisturb=get("quiet",0)==1;
                result.Sound=get("sound",1)==1; result.UrgentPopupInGame=get("gameUrgent",0)==1;
                result.AutoGame=get("autoGame",1)==1; result.GameSound=get("gameSound",1)==1;
                result.Low=Clamp(get("low",20),3,100);
                result.Warning=Clamp(get("warning",10),2,result.Low-1);
                result.Critical=Clamp(get("critical",5),0,result.Warning-1);
                result.Volume=Clamp(get("volume",55),0,100);
                result.Seconds=Clamp(get("seconds",4),2,30);
                result.Corner=Clamp(get("corner",0),0,3);
                foreach(var r in rules) {
                    int low=Clamp(r.Value[1],3,100), warning=Clamp(r.Value[2],2,low-1);
                    result.Rules[r.Key]=new UiDeviceNotificationRule { Enabled=r.Value[0]==1,
                        Low=low, Warning=warning, Critical=Clamp(r.Value[3],0,warning-1) };
                }
                return result;
            },result);
        }
        static string Flag(bool value) { return value?"1":"0"; }
        internal bool Save() { return Save(SettingsPath); }
        internal bool Save(string path) {
            return WithLock(path,()=>{
                Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)));
                int low=Clamp(Low,3,100), warning=Clamp(Warning,2,low-1);
                var lines=new List<string> {
                    "version=1","enabled="+Flag(Enabled),"quiet="+Flag(DoNotDisturb),"sound="+Flag(Sound),
                    "gameUrgent="+Flag(UrgentPopupInGame),"gameSound="+Flag(GameSound),"low="+low,"warning="+warning,
                    "critical="+Clamp(Critical,0,warning-1),"volume="+Clamp(Volume,0,100),
                    "seconds="+Clamp(Seconds,2,30),"corner="+Clamp(Corner,0,3),"autoGame="+Flag(AutoGame),
                    "games="+String.Join(";",GameModeDetector.ParseGameProcesses(String.Join(";",GameProcesses??new string[0])))
                };
                foreach(var item in Rules.Where(p=>DeviceRuleKey.IsMatch(p.Key) && p.Value!=null).Take(64)) {
                    var r=item.Value; int l=Clamp(r.Low,3,100), w=Clamp(r.Warning,2,l-1);
                    lines.Add(item.Key+"="+Flag(r.Enabled)+","+l+","+w+","+Clamp(r.Critical,0,w-1));
                }
                string temp=path+".tmp";
                File.WriteAllLines(temp,lines,Utf8);
                if(File.Exists(path)) File.Replace(temp,path,null); else File.Move(temp,path);
                return true;
            },false);
        }
    }
}


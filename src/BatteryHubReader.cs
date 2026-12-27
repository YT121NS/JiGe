using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Web.Script.Serialization;

namespace JiGe {
    // Separate bounded USB read and DPI channels for the bundled BatteryHub bridge.
    internal sealed class BatteryHubReader : IDisposable {
        readonly string executable;
        readonly JavaScriptSerializer json=new JavaScriptSerializer { MaxJsonLength=4000000 };
        readonly object gate=new object();
        Process process;
        bool disposed;

        internal BatteryHubReader(string executable) {
            this.executable=executable;
        }

        internal Dictionary<string,object> Poll(IEnumerable<string> ids, int timeoutMs) {
            return ReadRows("usb",ids,timeoutMs);
        }
        internal Dictionary<string,object> ReadDpi(IEnumerable<string> ids,int timeoutMs) {
            return ReadRows("dpi-read",ids,timeoutMs);
        }
        Dictionary<string,object> ReadRows(string command,IEnumerable<string> ids,int timeoutMs) {
            var requested=ids.Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
            if (requested.Length==0) return new Dictionary<string,object> {
                {"complete",true},{"elapsedMs",0},{"devices",new object[0]}
            };
            if (requested.Any(id=>!System.Text.RegularExpressions.Regex.IsMatch(id,@"\A[0-9a-fA-F]{4}:[0-9a-fA-F]{4}\z")))
                throw new ArgumentException("Invalid USB hardware identifier");
            return Request(command+" "+String.Join(" ",requested),timeoutMs,true);
        }
        internal Dictionary<string,object> SetDpiStage(DpiMouse mouse,int stage) {
            if(mouse==null || !mouse.CanSet || mouse.Engine!="BatteryHub" || stage<0 || stage>=mouse.Stages.Length ||
                !System.Text.RegularExpressions.Regex.IsMatch(mouse.Token??"", @"\A[0-9a-f]{64}\z"))
                throw new InvalidOperationException("DPI 档位或读取目标无效，请重新读取。");
            return Request("dpi-set "+mouse.Token+" "+stage.ToString(CultureInfo.InvariantCulture),8000,false);
        }
        Dictionary<string,object> Request(string command,int timeoutMs,bool allowStart) {
            lock(gate) {
                if (disposed) throw new ObjectDisposedException("BatteryHubReader");
                try {
                    if (process==null || process.HasExited) {
                        if (!allowStart) throw new InvalidOperationException("BatteryHub DPI 目标已失效，请重新读取。");
                        Start();
                    }
                    process.StandardInput.WriteLine(command);
                    process.StandardInput.Flush();
                    var read=process.StandardOutput.ReadLineAsync();
                    if (!read.Wait(timeoutMs)) throw new TimeoutException("BatteryHub query timed out");
                    if (read.Result==null) throw new IOException("BatteryHub exited");
                    var response=json.Deserialize<Dictionary<string,object>>(read.Result);
                    if (response==null || !BackendReader.Flag(response,"complete"))
                        throw new IOException("BatteryHub query failed");
                    return response;
                } catch {
                    Stop();
                    throw;
                }
            }
        }

        void Start() {
            Stop();
            var info=new ProcessStartInfo(executable) {
                WorkingDirectory=Path.GetDirectoryName(executable), UseShellExecute=false, CreateNoWindow=true,
                RedirectStandardInput=true, RedirectStandardOutput=true, RedirectStandardError=true,
                StandardOutputEncoding=Encoding.UTF8
            };
            process=Process.Start(info);
            process.ErrorDataReceived+=delegate {};
            process.BeginErrorReadLine();
        }

        void Stop() {
            if (process==null) return;
            try {
                if (!process.HasExited) {
                    process.StandardInput.WriteLine("exit");
                    process.StandardInput.Flush();
                    if (!process.WaitForExit(500)){process.Kill();process.WaitForExit(700);}
                }
            } catch (InvalidOperationException) {} catch (IOException) {
                try {process.StandardInput.Close();} catch (IOException) {}
            } catch (System.ComponentModel.Win32Exception) {}
            process.Dispose();
            process=null;
        }

        public void Dispose() {
            lock(gate) {
                disposed=true;
                Stop();
            }
        }

        sealed class Route {
            internal readonly string Vid, Physical, Profile, Key, Kind, Product;
            internal readonly Dictionary<string,object> Replaced;
            internal Route(Dictionary<string,object> row,Dictionary<string,object> replaced=null) {
                Vid=BackendReader.VidPid(row);
                Physical=BackendReader.Str(row,"physicalId");
                Profile=BackendReader.Str(row,"profile");
                Key=BackendReader.Str(row,"expectedKey");
                Kind=BackendReader.Str(row,"expectedKind");
                Product=BackendReader.Str(row,"product");
                Replaced=replaced;
            }
            internal bool Proven { get { return Profile!="legacy"; } }
        }
        static readonly DateTime Epoch=new DateTime(1970,1,1,0,0,0,DateTimeKind.Utc);
        static bool Matches(string value,string pattern) {
            return System.Text.RegularExpressions.Regex.IsMatch(value,pattern);
        }
        static bool PhysicalId(string value) { return Matches(value,@"\Adevice-[0-9a-f]{24}\z"); }
        static bool ValidKind(string value) {
            return value=="mouse" || value=="keyboard" || value=="headset" || value=="gamepad";
        }
        static bool ExactBool(Dictionary<string,object> row,string key,bool expected) {
            object value;
            return row.TryGetValue(key,out value) && value is bool && (bool)value==expected;
        }
        static bool ValidPercent(Dictionary<string,object> row,out int percent) {
            return Int32.TryParse(BackendReader.Str(row,"percent"),NumberStyles.None,CultureInfo.InvariantCulture,out percent) &&
                percent>=0 && percent<=100;
        }
        static string Identity(Dictionary<string,object> row) {
            string physical=BackendReader.Str(row,"physicalId");
            if (PhysicalId(physical)) return physical;
            string id=BackendReader.Str(row,"id");
            return physical=="" && PhysicalId(id)?id:"";
        }
        static bool HasCurrent(Dictionary<string,object> row,DateTime now) {
            int percent;
            string at=BackendReader.Str(row,"measuredAtUtc");
            if (at=="") at=BackendReader.Str(row,"confirmedAtUtc");
            DateTime timestamp;
            if(at!="") {
                if(!DateTime.TryParse(at,CultureInfo.InvariantCulture,DateTimeStyles.RoundtripKind,out timestamp)) return false;
                var age=now-timestamp.ToUniversalTime();
                // Allow normal 60s polling plus one scheduling window, never an explicitly stale "current" flag.
                if(age>TimeSpan.FromSeconds(120) || age<TimeSpan.FromSeconds(-5)) return false;
            }
            return
                BackendReader.Str(row,"connectionState")=="connected" && BackendReader.Str(row,"measurementState")=="current" &&
                BackendReader.Flag(row,"fresh") && !BackendReader.Flag(row,"unconfirmed") && ValidPercent(row,out percent);
        }
        static bool IsPair(Dictionary<string,object> row) {
            string id=BackendReader.Str(row,"id");
            return id.StartsWith("jige-pair-",StringComparison.Ordinal) || id==BackendReader.A7DisplayId ||
                id==BackendReader.LogitechDisplayId || id==F1Activity.DisplayId ||
                BackendReader.Str(row,"pairCable")!="" || BackendReader.Str(row,"pairReceiver")!="";
        }

        // Diagnostic inventory is not permission to call the fallback reader.
        static List<Route> Routes(Dictionary<string,object> primary,Snapshot scan,DateTime now) {
            var routes=new List<Route>();
            object version;
            if (scan==null || scan.Skipped!=0 || primary==null ||
                !primary.TryGetValue("batteryHubRoutingVersion",out version) || !Object.Equals(version,1))
                return routes;
            var reserved=new HashSet<string>(StringComparer.OrdinalIgnoreCase) {
                Battery.Logitech,Battery.LogitechWired,Battery.A7,Battery.A7Wired,
                Battery.Mchose,Battery.Keyboard,Battery.RainyWired,Battery.Mouse,Battery.F1
            };
            var protectedPairs=new HashSet<string>(reserved,StringComparer.OrdinalIgnoreCase) {
                Battery.Headset,"373B:1278","03F0:098D"
            };
            var original=BackendReader.Rows(primary,"devices").ToArray();
            foreach (var row in original) {
                string id=BackendReader.VidPid(row), cable=BackendReader.Str(row,"pairCable"), receiver=BackendReader.Str(row,"pairReceiver");
                reserved.Add(id); reserved.Add(cable); reserved.Add(receiver);
                if (IsPair(row)) { protectedPairs.Add(id); protectedPairs.Add(cable); protectedPairs.Add(receiver); }
            }
            var candidates=BackendReader.Rows(primary,"batteryHubCandidates").ToArray();
            foreach(var candidate in candidates) {
                var route=new Route(candidate);
                if (route.Vid=="" || candidates.Count(x=>BackendReader.VidPid(x)==route.Vid)!=1 ||
                    scan.Get(route.Vid).UsbCount!=1 || scan.Get(route.Vid).Ports.Count==0) continue;
                if (!route.Proven) {
                    if (!reserved.Contains(route.Vid) && (route.Physical=="" || PhysicalId(route.Physical))) routes.Add(route);
                    continue;
                }
                if (protectedPairs.Contains(route.Vid) || !PhysicalId(route.Physical) ||
                    candidates.Count(x=>BackendReader.Str(x,"physicalId")==route.Physical)!=1 ||
                    !Matches(route.Profile,@"\A[a-z0-9][a-z0-9_-]{0,63}\z") ||
                    !Matches(route.Key,@"\A[A-Za-z0-9][A-Za-z0-9._:-]{0,127}\z") ||
                    !ValidKind(route.Kind)) continue;
                var physical=original.Where(r=>Identity(r)==route.Physical).ToArray();
                if (physical.Length>1 || physical.Any(r=>HasCurrent(r,now) || IsPair(r) ||
                    BackendReader.VidPid(r)!=route.Vid || BackendReader.Str(r,"id")=="") ||
                    original.Any(r=>BackendReader.VidPid(r)==route.Vid && Identity(r)=="")) continue;
                routes.Add(new Route(candidate,physical.FirstOrDefault()));
            }
            return routes;
        }

        internal static HashSet<string> Candidates(Dictionary<string,object> primary,Snapshot scan) {
            return new HashSet<string>(Routes(primary,scan,DateTime.UtcNow).Select(r=>r.Vid),StringComparer.OrdinalIgnoreCase);
        }
        internal static bool IsProvenCandidate(Dictionary<string,object> primary,Snapshot scan,string vid) {
            return Routes(primary,scan,DateTime.UtcNow).Any(r=>r.Proven && String.Equals(r.Vid,vid,StringComparison.OrdinalIgnoreCase));
        }
        static string DisplayId(string key) {
            using(var sha=SHA256.Create()) {
                return "batteryhub-"+BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(key))).Replace("-","").ToLowerInvariant();
            }
        }

        internal static Dictionary<string,object> Merge(Dictionary<string,object> primary,
            Dictionary<string,object> response,Snapshot scan,DateTime now,IEnumerable<string> attempted=null) {
            var result=new Dictionary<string,object>(primary);
            if (response==null || !BackendReader.Flag(response,"complete")) return result;
            var original=BackendReader.Rows(primary,"devices").ToList();
            var requested=attempted==null?null:new HashSet<string>(attempted,StringComparer.OrdinalIgnoreCase);
            var available=Routes(primary,scan,now).Where(r=>requested==null || requested.Contains(r.Vid)).ToDictionary(r=>r.Vid);
            var candidates=BackendReader.Rows(response,"devices")
                .Where(r=>available.ContainsKey(BackendReader.VidPid(r))).ToArray();
            var rows=new List<Dictionary<string,object>>(original);
            var report=new List<Dictionary<string,object>>();
            foreach(var row in candidates) {
                string key=BackendReader.Str(row,"key");
                string vid=BackendReader.VidPid(row);
                string name=BackendReader.Str(row,"name");
                string type=BackendReader.Str(row,"kind");
                var route=available[vid];
                var diagnostics=new Dictionary<string,object> {
                    {"name",name},{"vendorId",row["vendorId"]},{"productId",row["productId"]},
                    {"provider","BatteryHub"},{"percent",BackendReader.Str(row,"percent")},
                    {"reason","无有效当前读数"}
                };
                report.Add(diagnostics);
                int percent;
                long seconds;
                bool live=route.Proven?ExactBool(row,"connected",true) && ExactBool(row,"asleep",false) &&
                    ExactBool(row,"awaitingReport",false):BackendReader.Flag(row,"connected") &&
                    !BackendReader.Flag(row,"asleep") && !BackendReader.Flag(row,"awaitingReport");
                if (key=="" || name=="" || candidates.Count(r=>BackendReader.Str(r,"key")==key)!=1) {
                    diagnostics["reason"]="设备身份不唯一"; continue;
                }
                if (route.Proven) {
                    string provider=BackendReader.Str(row,"provider"), engine=BackendReader.Str(row,"engine");
                    if (key!=route.Key || type!=route.Kind ||
                        candidates.Count(r=>BackendReader.VidPid(r)==vid)!=1 ||
                        (provider!="" && provider!="BatteryHub") || (engine!="" && engine!="BatteryHub")) {
                        diagnostics["reason"]="BatteryHub 返回身份或类型与已批准路径不一致"; continue;
                    }
                } else {
                    if (original.Any(r=>String.Equals(BackendReader.Str(r,"name"),name,StringComparison.OrdinalIgnoreCase))) {
                        diagnostics["reason"]="已有同名设备，待确认有线无线身份"; continue;
                    }
                    if (candidates.Any(r=>!Object.ReferenceEquals(r,row) && BackendReader.VidPid(r)!=vid &&
                        String.Equals(BackendReader.Str(r,"name"),name,StringComparison.OrdinalIgnoreCase))) {
                        diagnostics["reason"]="同型号不同接口，待验证有线无线配对"; continue;
                    }
                }
                if (!live || !ValidPercent(row,out percent) ||
                    !Int64.TryParse(BackendReader.Str(row,"measuredAt"),out seconds) ||
                    seconds<0 || seconds>(now-Epoch).TotalSeconds+5) continue;
                DateTime measured=Epoch.AddSeconds(seconds);
                if (now-measured>TimeSpan.FromSeconds(15)) { diagnostics["reason"]="读数时间过旧"; continue; }
                if (!ValidKind(type)) { diagnostics["reason"]="设备类型待验证"; continue; }
                bool full=BackendReader.Flag(row,"full");
                bool charging=(full || BackendReader.Flag(row,"charging")) && !BackendReader.Flag(row,"chargingEstimated");
                string id=DisplayId(route.Proven?route.Physical:key);
                if (rows.Any(r=>BackendReader.Str(r,"id")==id)) { diagnostics["reason"]="显示身份重复"; continue; }
                var output=new Dictionary<string,object> {
                    {"id",id},{"name",name},{"vendorId",row["vendorId"]},{"productId",row["productId"]},
                    {"kind",type},{"transport",BackendReader.Str(row,"via")},{"provider","BatteryHub"},
                    {"engine","BatteryHub"},{"percent",percent},{"fresh",true},{"measurementState","current"},
                    {"connectionState","connected"},{"charging",charging},{"chargingKnown",charging},
                    {"chargeState",charging?(full?"已充满":"充电中"):"未知"},
                    {"measuredAtUtc",measured.ToString("o",CultureInfo.InvariantCulture)}
                };
                if (route.Proven) {
                    output["physicalId"]=route.Physical;
                    if (route.Replaced!=null) {
                        rows.Remove(route.Replaced);
                        output["replacedPrimaryId"]=BackendReader.Str(route.Replaced,"id");
                    }
                }
                rows.Add(output);
                diagnostics["reason"]="当前读数可用";
            }
            foreach(var route in available.Values.Where(r=>!candidates.Any(row=>BackendReader.VidPid(row)==r.Vid))) {
                report.Add(new Dictionary<string,object> {
                    {"name",route.Product},
                    {"vendorId",Convert.ToInt32(route.Vid.Substring(0,4),16)},
                    {"productId",Convert.ToInt32(route.Vid.Substring(5),16)},
                    {"provider","BatteryHub"},{"percent","未知"},{"reason","BatteryHub 未返回设备"}
                });
            }
            result["devices"]=rows;
            result["batteryHubDiagnostics"]=report;
            return result;
        }
    }
}




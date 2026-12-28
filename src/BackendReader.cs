using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;

namespace JiGe {
    internal sealed partial class BackendReader : IDisposable {
        readonly JavaScriptSerializer json=new JavaScriptSerializer { MaxJsonLength=4000000 };
        readonly object gate=new object();
        Process process;
        int request;
        volatile bool disposed;
        internal static string Str(Dictionary<string,object> row,string key) {
            object value;
            return row.TryGetValue(key,out value) && value!=null?Convert.ToString(value):"";
        }
        internal static bool Flag(Dictionary<string,object> row,string key) {
            return String.Equals(Str(row,key),"True",StringComparison.OrdinalIgnoreCase);
        }
        internal static IEnumerable<Dictionary<string,object>> Rows(Dictionary<string,object> row,string key) {
            object value;
            if (!row.TryGetValue(key,out value)) return Enumerable.Empty<Dictionary<string,object>>();
            var list=value as System.Collections.IEnumerable;
            return list==null?Enumerable.Empty<Dictionary<string,object>>():list.OfType<Dictionary<string,object>>();
        }
        internal static string VidPid(Dictionary<string,object> row) {
            ushort vid,pid;
            return UInt16.TryParse(Str(row,"vendorId"),out vid) && UInt16.TryParse(Str(row,"productId"),out pid)
                ?vid.ToString("X4")+":"+pid.ToString("X4"):"";
        }
        internal const string A7DisplayId="jige-a7-pro";
        static bool IsPairRow(Dictionary<string,object> row,bool logitech) {
            return Str(row,"kind")=="mouse" && (logitech?
                (VidPid(row)==Battery.Logitech || VidPid(row)==Battery.LogitechWired) &&
                String.Equals(Str(row,"name"),"PRO X Wireless",StringComparison.OrdinalIgnoreCase):
                Battery.IsA7Model(VidPid(row),Str(row,"name")));
        }
        internal const string LogitechDisplayId="jige-logitech-pro-x";
        internal static List<Dictionary<string,object>> ReadVerifiedPairs(Snapshot scan,bool knownLogitech) {
            var result=new List<Dictionary<string,object>>();
            if (scan.Skipped!=0) return result;
            foreach(bool logitech in new[]{true,false}) {
                string receiver=logitech?Battery.Logitech:Battery.A7;
                string cable=logitech?Battery.LogitechWired:Battery.A7Wired;
                if (scan.Get(receiver).UsbCount>1 || scan.Get(cable).UsbCount>1) continue;
                string route=scan.Get(cable).Present?cable:receiver;
                var device=scan.Get(route);
                if (!device.Present) continue;
                if (logitech && !knownLogitech &&
                    !(route==cable && String.Equals(device.Product,"PRO X Wireless",StringComparison.OrdinalIgnoreCase))) continue;
                if (!logitech && !Battery.IsA7Model(route,device.Product)) continue;
                var reading=Battery.Query(scan,route);
                int percent;
                if (!WidgetDevice.HasLevel(reading) || !Int32.TryParse(reading.Level.TrimEnd('%'),out percent)) continue;
                result.Add(new Dictionary<string,object> {
                    {"id",logitech?LogitechDisplayId:A7DisplayId},
                    {"name",logitech?"PRO X Wireless":"MCHOSE A7 Pro"},{"kind","mouse"},
                    {"vendorId",logitech?0x046D:0x5253},
                    {"productId",Convert.ToInt32(route.Substring(5),16)},
                    {"transport",route==cable?"USB":"USB / 2.4G"},
                    {"percent",percent},{"charging",WidgetDevice.HasExternalPower(reading)},{"chargeState",reading.Charge},
                    {"chargingKnown",reading.Charge!="未知"},{"fresh",true},{"measurementState","current"},
                    {"connectionState","connected"},{"provider","几格实时查询"},
                    {"measuredAtUtc",DateTime.UtcNow.ToString("o")}
                });
            }
            return result;
        }
        internal static Dictionary<string,object> MergeVerifiedPairs(Dictionary<string,object> snapshot,
            IEnumerable<Dictionary<string,object>> verified,Snapshot scan=null) {
            var rows=Rows(snapshot,"devices").ToList();
            foreach(var row in verified) {
                bool logitech=Str(row,"id")==LogitechDisplayId;
                string cable=logitech?Battery.LogitechWired:Battery.A7Wired;
                string receiver=logitech?Battery.Logitech:Battery.A7;
                if (scan!=null && scan.Skipped==0 &&
                    (!scan.Get(VidPid(row)).Present ||
                     (scan.Get(cable).Present?cable:receiver)!=VidPid(row))) continue;
                var matching=rows.Where(r=>IsPairRow(r,logitech) || Str(r,"id")==Str(row,"id")).ToArray();
                if (matching.Count(r=>WidgetDevice.HasLevel(Read(r)))>1) continue;
                // A newly completed compatibility read on the same route can
                // resolve contradictory direct samples; do not replace it with
                // a materially different battery percentage.
                if (scan!=null && logitech && matching.Any(r=>VidPid(r)==VidPid(row) &&
                    WidgetDevice.HasLevel(Read(r)) && Math.Abs(Convert.ToInt32(r["percent"])-Convert.ToInt32(row["percent"]))>5)) continue;
                rows.RemoveAll(r=>matching.Contains(r));
                rows.Add(row);
            }
            var result=new Dictionary<string,object>(snapshot);
            result["devices"]=rows;
            return result;
        }
        internal static Dictionary<string,object> NormalizeA7Snapshot(Dictionary<string,object> snapshot,Snapshot scan) {
            return NormalizePair(snapshot,scan,false);
        }
        internal static Dictionary<string,object> NormalizeConnections(Dictionary<string,object> snapshot,Snapshot scan) {
            var normalized=NormalizePair(NormalizePair(snapshot,scan,false),scan,true);
            var rows=Rows(normalized,"devices").Select(row=>{
                string display=Str(row,"displayId");
                string cable=Str(row,"pairCable"), receiver=Str(row,"pairReceiver");
                if (!display.StartsWith("jige-pair-") || cable=="" || receiver=="") return row;
                if (scan!=null && scan.Skipped==0 &&
                    (scan.Get(cable).UsbCount>1 || scan.Get(receiver).UsbCount>1)) return row;
                var copy=new Dictionary<string,object>(row);
                copy["id"]=display;
                return copy;
            }).ToArray();
            var result=new Dictionary<string,object>(normalized);
            result["devices"]=rows;
            return result;
        }
        static Dictionary<string,object> NormalizePair(Dictionary<string,object> snapshot,Snapshot scan,bool logitech) {
            string receiver=logitech?Battery.Logitech:Battery.A7;
            string cable=logitech?Battery.LogitechWired:Battery.A7Wired;
            string displayId=logitech?LogitechDisplayId:A7DisplayId;
            var rows=Rows(snapshot,"devices").ToArray();
            var interfaces=rows.Where(row=>IsPairRow(row,logitech)).ToArray();
            if (interfaces.Length==0) return snapshot;
            bool complete=scan!=null && scan.Skipped==0;
            if (complete && (scan.Get(receiver).UsbCount>1 || scan.Get(cable).UsbCount>1))
                return snapshot;
            var candidates=interfaces.Where(row=>!complete || scan.Get(VidPid(row)).Present).ToArray();
            if (candidates.GroupBy(VidPid).Any(group=>group.Count()>1)) return snapshot;
            var current=candidates.Where(row=>WidgetDevice.HasLevel(Read(row))).ToArray();
            if (current.Length==2) {
                int first,second;
                if (Int32.TryParse(Str(current[0],"percent"),out first) &&
                    Int32.TryParse(Str(current[1],"percent"),out second) &&
                    Math.Abs(first-second)>5) return snapshot;
            }
            var selected=candidates.OrderBy(row=>!WidgetDevice.HasLevel(Read(row)))
                .ThenBy(row=>VidPid(row)!=cable).FirstOrDefault();
            var visible=new List<Dictionary<string,object>>();
            foreach(var row in rows) {
                if (!IsPairRow(row,logitech)) visible.Add(row);
                else if (Object.ReferenceEquals(row,selected)) {
                    var unified=new Dictionary<string,object>(row);
                    unified["id"]=displayId;
                    visible.Add(unified);
                }
            }
            var result=new Dictionary<string,object>(snapshot);
            result["devices"]=visible;
            result[logitech?"logitechInterfaces":"a7Interfaces"]=interfaces;
            return result;
        }
        // The exact office 1EA7:0064 receiver can return a cached families
        // value even before its local F1 identity has been confirmed. This is
        // raw diagnostic evidence, never a current battery measurement. Do not
        // broaden the rule to unrelated VID/PIDs or fresh supported routes.
        internal static bool UnverifiedOfficeFamily(Dictionary<string,object> row) {
            if(row==null||VidPid(row)!=Battery.Mouse||Str(row,"kind")!="mouse"||
                Str(row,"provider")!="families"||Str(row,"id")==F1Activity.DisplayId)return false;
            string transport=Str(row,"transport");
            if(transport.IndexOf("Bluetooth",StringComparison.OrdinalIgnoreCase)>=0||
                transport.IndexOf("蓝牙",StringComparison.Ordinal)>=0||
                transport.IndexOf("BLE",StringComparison.OrdinalIgnoreCase)>=0)return false;
            return Str(row,"measurementState")!="current"||!Flag(row,"fresh")||Flag(row,"unconfirmed")||
                Str(row,"connectionState")!="connected";
        }
        internal static Reading Read(Dictionary<string,object> row) {
            if(Str(row,"connectionState")=="disconnected")return null;
            bool confirmedReceiver=Str(row,"id")==F1Activity.DisplayId && (VidPid(row)==Battery.F1 || VidPid(row)==Battery.Mouse);
            bool officeCache=UnverifiedOfficeFamily(row);
            bool receiverUnverified=confirmedReceiver||officeCache;
            int percent;
            bool numeric=Int32.TryParse(Str(row,"percent"),out percent)&&percent>=0&&percent<=100;
            if(!numeric&&!receiverUnverified)return null;
            // Keep the raw row unchanged for diagnostics. The normalized
            // reading itself has no exposed number if the radio battery
            // measurement is not verified, even after a host query succeeds.
            bool cached=receiverUnverified || Str(row,"measurementState")!="current" || !Flag(row,"fresh") || Flag(row,"unconfirmed") ||
                Str(row,"connectionState")!="connected";
            string engine=Str(row,"engine")=="BatteryHub"?"BatteryHub 读取引擎":
                confirmedReceiver && Str(row,"engine")!="MyFinder"?"几格原生（接收器未核实读数）":"MyFinder 读取引擎";
            var reading=new Reading(engine) {
                Level=receiverUnverified?"未知":percent+"%", Cached=cached, UnverifiedReceiverBattery=receiverUnverified,
                Online=confirmedReceiver&&Flag(row,"activityVerified")?"已响应":cached?"未知":"已响应",
                Charge=cached || !Flag(row,"chargingKnown")?"未知":Flag(row,"charging")?
                    (Str(row,"chargeState")=="已充满"?"已充满":"充电中"):"未充电",
                Source=engine+" / "+Str(row,"provider")+(officeCache?"（接收器缓存未核实）":"")
            };
            DateTime timestamp;
            if (DateTime.TryParse(Str(row,"measuredAtUtc"),out timestamp)) reading.MeasuredAtUtc=timestamp.ToUniversalTime();
            if (!receiverUnverified && Flag(row,"approximate")) reading.Level=percent<=10?"极低":percent<=30?"低":percent>=90?"满档":"良好";
            return reading;
        }
        internal Dictionary<string,object> Poll(bool hotplug,bool readDpi=false) {
            lock(gate) {
                if (disposed) throw new ObjectDisposedException("BackendReader");
                if (process==null || process.HasExited) { Start(); hotplug=false; }
                int id=++request;
                return Request(new { command=hotplug?"hotplug_sync":"poll",
                    requestId=id, force=true, readDpi=readDpi, parkEmptyReaders=true },id);
            }
        }
        internal Dictionary<string,object> SetDpiStage(DpiMouse selected,int stage,bool quick=false) {
            lock(gate) {
                // Re-read the exact physical target, current value and available stages
                // before sending one user-requested write. No write is retried.
                var snapshot=quick?null:Poll(false,true);
                var fresh=quick?selected:DpiMouse.FromSnapshot(snapshot).FirstOrDefault(d=>d.Id==selected.Id);
                if (!DpiMouse.SameSelection(selected,fresh,stage))
                    throw new InvalidOperationException("鼠标或 DPI 档位已变化，请刷新后再选择。");
                if (disposed) throw new ObjectDisposedException("BackendReader");
                int id=++request;
                return Request(new { command="set_dpi", requestId=id, deviceId=fresh.Id,
                    dpi=fresh.Stages[stage], expectedDpi=fresh.Current, targetToken=fresh.Token,
                    mode="stage", stageIndex=fresh.Source=="onboard"?(int?)stage:null },id);
            }
        }
        Dictionary<string,object> Request(object command,int id) {
                try {
                    process.StandardInput.WriteLine(json.Serialize(command));
                    process.StandardInput.Flush();
                    var clock=Stopwatch.StartNew();
                    while (clock.ElapsedMilliseconds<30000) {
                        var read=process.StandardOutput.ReadLineAsync();
                        if (!read.Wait(Math.Max(1,30000-(int)clock.ElapsedMilliseconds))) throw new TimeoutException();
                        if (read.Result==null) throw new IOException();
                        var row=json.Deserialize<Dictionary<string,object>>(read.Result);
                        if (Str(row,"requestId")==id.ToString() && Flag(row,"complete")) return row;
                    }
                    throw new TimeoutException();
                } catch { Stop(); throw; }
        }
        void Start() {
            Stop();
            var engine=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"backend","engine");
            if (!Directory.Exists(engine)) engine=Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"..","backend","engine"));
            string entry=Path.Combine(engine,"server_bootstrap.py");
            if(!File.Exists(entry))entry=Path.Combine(engine,"server.py");
            var info=new ProcessStartInfo(Path.Combine(engine,"runtime","python.exe"),"-I -B \""+entry+"\" --probe-families off") {
                WorkingDirectory=engine, UseShellExecute=false, CreateNoWindow=true, RedirectStandardInput=true,
                RedirectStandardOutput=true, RedirectStandardError=true, StandardOutputEncoding=Encoding.UTF8
            };
            process=Process.Start(info);
            process.ErrorDataReceived+=delegate {};
            process.BeginErrorReadLine();
        }
        void Stop() {
            if (process==null) return;
            try {
                if (!process.HasExited) {
                    process.StandardInput.WriteLine("{\"command\":\"exit\"}");
                    process.StandardInput.Flush();
                    if (!process.WaitForExit(1200)){process.Kill();process.WaitForExit(700);}
                }
            } catch (InvalidOperationException) {} catch (IOException) {
                try {process.StandardInput.Close();} catch (IOException) {}
            } catch (System.ComponentModel.Win32Exception) {}
            process.Dispose();
            process=null;
        }
        internal void StopOnWorker() {
            disposed=true;
            lock(gate) Stop();
        }
        public void Dispose() {
            disposed=true;
            // Do not block the UI while a reader is completing a bounded request.
            ThreadPool.QueueUserWorkItem(delegate { lock(gate) Stop(); });
        }
    }
}

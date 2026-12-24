using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace JiGe {
    // The F1 receiver answers its battery query even with the mouse switched off.
    // Mouse activity proves only that the physical mouse is online, not that its
    // radio has sent a new battery sample. The user selected BatteryHub's
    // reported percentage for this receiver; its absolute accuracy remains unverified.
    // A new host query can return exactly the same old radio payload. It is not a
    // new mouse battery sample, and must never produce a current battery reading.
    internal sealed class F1Activity {
        internal const string DisplayId="jige-f1-32c2";
        internal static readonly TimeSpan IdlePeriod=TimeSpan.FromMinutes(5);
        DateTime? lastActivity;
        static readonly string ConfirmedOffice=Path.Combine(WidgetUiPreferences.DataDirectory,"f1-1ea7.receiver");
        static string Fingerprint(Port port) {
            using(var sha=SHA256.Create())
                return Convert.ToBase64String(sha.ComputeHash(Encoding.UTF8.GetBytes(port.Path.ToUpperInvariant())));
        }
        internal static bool ConfirmOfficeReceiver(Snapshot scan) {
            if(scan==null || scan.Skipped!=0) return false;
            var port=Battery.SelectPort(scan.Get(Battery.Mouse));
            if(port==null || String.IsNullOrEmpty(port.Path))return false;
            try {
                Directory.CreateDirectory(Path.GetDirectoryName(ConfirmedOffice));
                File.WriteAllText(ConfirmedOffice,Fingerprint(port));
                return true;
            } catch(IOException) {return false;} catch(UnauthorizedAccessException) {return false;}
        }
        static bool OfficeConfirmed(Port port) {
            if(port==null || String.IsNullOrEmpty(port.Path))return false;
            try { return File.ReadAllText(ConfirmedOffice).Trim()==Fingerprint(port); }
            catch(IOException) {return false;} catch(UnauthorizedAccessException) {return false;}
        }
        internal static string ReceiverFor(Snapshot scan,Func<Port,bool> officeKnown=null) {
            if(scan==null || scan.Skipped!=0)return null;
            if(Battery.SelectPort(scan.Get(Battery.F1))!=null)return Battery.F1;
            var port=Battery.SelectPort(scan.Get(Battery.Mouse));
            if(port!=null && (officeKnown??OfficeConfirmed)(port))return Battery.Mouse;
            return null;
        }

        internal bool Active(DateTime now) {
            return lastActivity.HasValue && now>=lastActivity.Value && now-lastActivity.Value<IdlePeriod;
        }

        internal bool Observe(DateTime now) {
            bool woke=!Active(now);
            lastActivity=now;
            return woke;
        }

        internal void Clear() { lastActivity=null; }

        internal static bool Eligible(Snapshot scan) {
            return ReceiverFor(scan)!=null;
        }

        // The verified office receiver already has a normal MyFinder B5 01
        // battery query. Do not send an additional B5 05 status-page query.
        // If that primary report is missing, motion may wake once, but the
        // retry path stays at the existing ordinary 60-second poll cadence.
        internal static bool ShouldRequestBatteryHub(string receiverId) { return receiverId!=Battery.Mouse; }
        internal static TimeSpan MissingRetryPeriod(string receiverId) {
            return TimeSpan.FromSeconds(receiverId==Battery.Mouse?60:5);
        }
        internal static bool IsReceiverRow(Dictionary<string,object> row,string receiverId=Battery.F1) {
            return BackendReader.VidPid(row)==receiverId;
        }

        internal Dictionary<string,object> Confirm(Dictionary<string,object> response,Snapshot scan,DateTime now,string receiverId=Battery.F1,Func<Port,bool> officeKnown=null) {
            int percent;
            long seconds;
            if (!Active(now) || ReceiverFor(scan,officeKnown)!=receiverId || response==null || !BackendReader.Flag(response,"complete")) return null;
            var samples=BackendReader.Rows(response,"devices").Where(row=>IsReceiverRow(row,receiverId)).ToArray();
            if (samples.Length!=1) return null;
            var sample=samples[0];
            var epoch=new DateTime(1970,1,1,0,0,0,DateTimeKind.Utc);
            if (BackendReader.Str(sample,"kind")!="mouse" || !BackendReader.Flag(sample,"connected") ||
                BackendReader.Flag(sample,"asleep") || BackendReader.Flag(sample,"awaitingReport") ||
                !Int32.TryParse(BackendReader.Str(sample,"percent"),out percent) || percent<0 || percent>100 ||
                !Int64.TryParse(BackendReader.Str(sample,"measuredAt"),out seconds) ||
                seconds<0 || seconds>(now-epoch).TotalSeconds+2) return null;
            var measured=epoch.AddSeconds(seconds);
            if (now-measured>TimeSpan.FromSeconds(5)) return null;
            return new Dictionary<string,object> {
                {"id",DisplayId},{"name","2.4G 鼠标（F1 接收器）"},{"kind","mouse"},
                {"vendorId",receiverId==Battery.Mouse?0x1EA7:0x32C2},{"productId",0x0064},{"transport","USB / 2.4G"},
                {"percent",percent},{"charging",false},{"chargingKnown",false},{"chargeState","未知"},
                {"fresh",true},{"measurementState","receiver-unverified"},{"unconfirmed",true},{"connectionState","connected"},
                {"activityVerified",true},{"provider",receiverId==Battery.Mouse?"F1 B5 05/67 状态字段（可能是链路状态，未核实电量） / 鼠标活动确认在线":"F1 接收器读数（未核实，可能是上次无线报告） / 鼠标活动确认在线"},
                {"engine","BatteryHub"},{"measuredAtUtc",measured.ToString("o")}
            };
        }

        // MyFinder's only built-in family matching the verified 1EA7/32C2:0064
        // FFB5:0001 collection is raigor_1ea7, which asks B5 01 and extracts
        // status byte 3 (7-bit battery field). Upstream HS6209 documentation
        // identifies B5 05 page / B5 67 heartbeat values as link evidence,
        // not a portable battery field. Prefer the actual battery-shaped
        // report while retaining both values as diagnostics. A valid reply
        // can still be a retained radio value; no host query certifies fresh
        // mouse battery or charging state.
        internal static Dictionary<string,object> BatteryStatusCandidate(IEnumerable<Dictionary<string,object>> matching,string receiverId) {
            if(receiverId!=Battery.Mouse) return null; // Narrowly confirmed office F1 only.
            var candidates=matching.Where(candidate=>IsReceiverRow(candidate,receiverId) &&
                BackendReader.Str(candidate,"id")!=DisplayId).ToArray();
            if (candidates.Length!=1) return null;
            var row=candidates[0];
            int percent;
            DateTime measured;
            if (BackendReader.Str(row,"provider")!="families" ||
                BackendReader.Str(row,"kind")!="mouse" ||
                BackendReader.Str(row,"measurementState")!="cached" ||
                !Int32.TryParse(BackendReader.Str(row,"percent"),out percent) || percent<1 || percent>100 ||
                !DateTime.TryParse(BackendReader.Str(row,"measuredAtUtc"),out measured)) return null;
            return new Dictionary<string,object> {
                {"id",DisplayId},{"name","2.4G 鼠标（F1 接收器）"},{"kind","mouse"},
                {"vendorId",receiverId==Battery.Mouse?0x1EA7:0x32C2},{"productId",0x0064},{"transport","USB / 2.4G"},
                {"percent",percent},{"charging",false},{"chargingKnown",false},{"chargeState","未知"},
                {"fresh",false},{"measurementState","receiver-unverified"},{"unconfirmed",true},{"connectionState","connected"},
                {"activityVerified",true},{"provider","F1 B5 01 电量字段（未核实，可能为上次无线报告） / 鼠标活动确认在线"},
                {"engine","MyFinder"},{"measuredAtUtc",measured.ToUniversalTime().ToString("o")},
                {"f1BatteryReport","B5 01"}
            };
        }

        internal static Dictionary<string,object> Merge(Dictionary<string,object> snapshot,
            Dictionary<string,object> current,bool active,string receiverId=Battery.F1) {
            var result=new Dictionary<string,object>(snapshot);
            var original=BackendReader.Rows(snapshot,"devices").ToArray();
            var diagnostics=original.Where(r=>IsReceiverRow(r,receiverId) && BackendReader.Str(r,"id")!=DisplayId).ToArray();
            if (diagnostics.Length==0 && active && original.Any(r=>BackendReader.Str(r,"id")==DisplayId))
                diagnostics=BackendReader.Rows(snapshot,"f1ReceiverDiagnostics").Where(r=>IsReceiverRow(r,receiverId)).ToArray();
            if (diagnostics.Length==0 && !active && current==null && !snapshot.ContainsKey("f1Status") &&
                !original.Any(r=>IsReceiverRow(r,receiverId))) return result;
            if (diagnostics.Length!=0) result["f1ReceiverDiagnostics"]=diagnostics;
            else result.Remove("f1ReceiverDiagnostics");
            var rows=original.Where(r=>!IsReceiverRow(r,receiverId) && BackendReader.Str(r,"id")!=DisplayId).ToList();
            var battery=active?BatteryStatusCandidate(diagnostics,receiverId):null;
            bool receiverValue=active && current!=null && IsReceiverRow(current,receiverId);
            if (battery!=null) rows.Add(battery);
            else if (receiverValue && ShouldRequestBatteryHub(receiverId)) rows.Add(current);
            result["devices"]=rows;
            string comparison=receiverValue?"；BatteryHub B5 05/67 对照="+BackendReader.Str(current,"percent")+"（可能为链路字段）":"；未额外查询 BatteryHub 状态页";
            result["f1Status"]=!active?"等待鼠标活动，未确认在线":receiverId!=Battery.Mouse?
                (receiverValue?"已确认鼠标活动；BatteryHub 仅取得接收器数值（未核实），充电状态未知；不用于提醒和续航":"鼠标活动已确认，等待 BatteryHub 读数"):battery!=null?
                "已确认鼠标活动；优先显示 B5 01 电量字段（未核实/上次值）"+comparison+"；充电未知，不用于提醒和续航":
                !receiverValue?"鼠标活动已确认，等待接收器电量字段":
                "已确认鼠标活动；未取得可靠 B5 01 电量字段"+comparison+"；状态字段仅供诊断，不显示为电量；充电未知，不用于提醒和续航";
            return result;
        }
    }
}


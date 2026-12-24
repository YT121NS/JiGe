using System;

namespace JiGe {
    internal sealed class WidgetDevice {
        internal readonly string Id;
        internal string Name, Kind, VidPid, Transport, Reader, PairCable, PairReceiver;
        internal DateTime? LinkLostAt;
        internal Reading Last { get; private set; }
        internal DateTime LastRead { get; private set; }
        internal DateTime NextRead { get; private set; }
        internal int Failures { get; private set; }
        internal string VerifiedPath { get; set; }
        DateTime firstMiss;
        internal static bool HasExternalPower(Reading reading) {
            return reading!=null && (reading.Charge=="充电中" || reading.Charge=="已充满");
        }
        internal bool Charging { get { return Failures==0 && HasExternalPower(Last); } }
        internal bool Visible { get { return Last!=null; } }
        internal bool Pending { get {return Last!=null && Last.Source==Rainy0102.PendingSource;} }
        internal void ShowRainyWaiting(string status) {
            Last=new Reading(status){Level="",Charge=status,Source=Rainy0102.PendingSource};
            Failures=0;
        }
        internal void ShowF1Waiting(DateTime now) {
            Last=new Reading("鼠标活动确认在线，电量未知"){Level="未知",Online="已响应",Charge="未知",Cached=true,Source="F1 鼠标活动确认在线；未取得电量字段"};
            LastRead=DateTime.MinValue; Failures=0; LinkLostAt=null;
            NextRead=now.AddSeconds(60);
        }
        internal bool Cached { get { return Visible && Last.Cached; } }
        internal bool IsA7Pro { get { return Battery.IsA7Model(VidPid,Name); } }
        internal string LastA7Notice;
        // A7's radio receiver retains historical samples after sleep or power-off.
        // The widget may show this model only with a current verified reading.
        internal void ApplyA7Reading(Reading reading,DateTime now) {
            if (!HasLevel(reading)) ConfirmLinkLost(now);
            else Apply(true,reading,now);
        }
        internal string Detail {
            get {
                if (!Visible) return Name;
                if(Pending) return Name+"\n"+Last.Note;
                if(Id==F1Activity.DisplayId && Last.Level=="未知") return Name+"\n电量未知 · 鼠标活动确认在线，充电未知";
                string state=Cached?(Last.Source==Rainy0102.LastSource?"上次无线读数，当前充电及在线状态未知":Id==Widget.RainyDisplayId?"上次有线读数，当前充电及在线状态未知":"接收器缓存，在线未知"):Failures>=3?"状态未知":Failures>0?"等待设备回复":
                    Id==F1Activity.DisplayId?"鼠标活动确认在线，充电未知":Last.Charge;
                return Name+"\n"+Last.Level+"  ·  "+state+(Cached?"\n缓存查询 ":"\n最后读数 ")+LastRead.ToLocalTime().ToString("HH:mm:ss")+"\n数据来源："+Last.Source;
            }
        }

        internal const string AudioId="jige-audio-output";
        internal bool IsAudio { get { return Id==AudioId && Kind=="audio"; } }
        internal static WidgetDevice AudioTile(OutputSnapshot snapshot) {
            if(snapshot==null || snapshot.Devices.Length==0)return null;
            var current=Array.FindIndex(snapshot.Devices,d=>snapshot.IsCurrent(d.Id));
            string output=current<0?"尚未选择":snapshot.Devices[current].Name;
            return new WidgetDevice(AudioId,"音频") {
                Kind="audio",VidPid="",Transport="Windows 音频",
                Last=new Reading(output) { Level="音频",Online="已响应",Charge="当前输出："+output,Source="Windows 音频输出" }
            };
        }

        internal WidgetDevice(string id,string name) {
            Id=id; Name=name; VidPid=id;
            Kind=id==Battery.Mchose || id==Battery.Keyboard?"keyboard":"mouse";
        }

        internal static bool HasLevel(Reading reading) {
            return reading!=null && reading.Online=="已响应" && HasDisplayLevel(reading);
        }
        // UI confidence is intentionally separate from protocol validity and polling.
        // D-grade failures are scoped to the exact observed receiver AND device name,
        // never a broad compatibility-index or brand-wide denylist.
        internal static bool KnownBatteryFailure(WidgetDevice device) {
            if(device==null)return false;
            if(device.Id==F1Activity.DisplayId)return true; // active F1 receiver, uncalibrated percentage
            string id=device.VidPid??"",name=(device.Name??"").Trim(),transport=device.Transport??"";
            bool bluetooth=transport.IndexOf("bluetooth",StringComparison.OrdinalIgnoreCase)>=0 ||
                transport.IndexOf("蓝牙",StringComparison.Ordinal)>=0 || transport.IndexOf("BLE",StringComparison.OrdinalIgnoreCase)>=0 ||
                transport.IndexOf("HFP",StringComparison.OrdinalIgnoreCase)>=0;
            Func<string,bool> isName=n=>String.Equals(name,n,StringComparison.OrdinalIgnoreCase);
            Func<string,bool> isId=n=>String.Equals(id,n,StringComparison.OrdinalIgnoreCase);
            if(bluetooth)return false; // do not suppress valid alternate-route evidence
            if(isId("05AC:024F") && (isName("INFI75-1.1")||isName("RKGK890")))return true;
            if(isId("10D6:4801")&&(isName("K02BS")||isName("XIBERIA K02BS")||isName("WG500S")||isName("XIBERIA WG500S")||
                isName("S21GS")||isName("XIBERIA S21GS")||isName("K01S")||isName("XIBERIA K01S")))return true;
            if(isId("0E6A:0110")&&isName("iKF-V11 Pro (7.1)"))return true;
            if(isId("35BB:A209")&&(isName("HECATE G2无线版")||isName("HECATE G2 无线版")))return true;
            if(isId("35BB:A008")&&(isName("HECATE G5无线版")||isName("HECATE G5 无线版")))return true;
            return isId("4C4A:4155")&&isName("ZhuAudio ZG2");
        }
        // Presentation-only neutral tile, only after existing connection metadata confirms presence.
        internal void ShowKnownBatteryUnavailable(DateTime now) {
            Last=new Reading("设备已连接，电量未知"){Level="未知",Online="已响应",Charge="未知",Source="设备连接状态"};
            Failures=0;LinkLostAt=null;NextRead=now.AddSeconds(60);
        }
        internal static bool HasReliableDisplayLevel(WidgetDevice device,Reading reading) {
            return HasDisplayLevel(reading)&&!reading.UnverifiedReceiverBattery&&!KnownBatteryFailure(device)&&
                (reading.Source??"").IndexOf("未核实",StringComparison.Ordinal)<0 &&
                (reading.Source??"").IndexOf("unverified",StringComparison.OrdinalIgnoreCase)<0;
        }
        internal static bool IsControllerKind(string kind){return kind=="controller"||kind=="gamepad";}
        internal static string DisplayKind(string kind) {
            switch(kind) {
                case "mouse":return "鼠标";
                case "keyboard":return "键盘";
                case "audio":return "音频";
                case "headset":case "headphone":return "耳机";
                case "controller":case "gamepad":return "手柄";
                default:return "设备";
            }
        }
        internal static bool HasDisplayLevel(Reading reading) {
            if (reading==null || String.IsNullOrEmpty(reading.Level) || (reading.Online!="已响应" && !reading.Cached)) return false;
            int percent;
            if (reading.Level.EndsWith("%") &&
                Int32.TryParse(reading.Level.Substring(0,reading.Level.Length-1),out percent))
                return percent>=0 && percent<=100;
            return reading.Level=="极低" || reading.Level=="低" || reading.Level=="良好" || reading.Level=="满档";
        }

        internal void Apply(bool? present,Reading reading,DateTime now) {
            if (present!=false && LinkLostAt.HasValue && reading!=null) {
                if (reading.Cached || (reading.MeasuredAtUtc.HasValue && reading.MeasuredAtUtc.Value<=LinkLostAt.Value)) return;
                LinkLostAt=null;
            }
            if (present==false) {
                Last=null;
                Failures=0;
            } else if (reading!=null&&reading.UnverifiedReceiverBattery) {
                // A present receiver may be displayed as an unknown-battery
                // device, but it must replace any previous percentage rather
                // than hold it as a fallback. No power/history sample is valid.
                Last=reading;LastRead=reading.MeasuredAtUtc??DateTime.MinValue;Failures=0;
            } else if (HasDisplayLevel(reading)) {
                Last=reading;
                LastRead=now;
                Failures=0;
            } else {
                if (Failures==0) firstMiss=now;
                Failures++;
                if (Last!=null && now-firstMiss>=TimeSpan.FromSeconds(30)) Last=null;
            }
            int seconds=present==false?60:Failures>0?(Last==null?15:10):Charging?30:60;
            NextRead=now.AddSeconds(seconds);
        }
        internal void ConfirmLinkLost(DateTime now) {
            LinkLostAt=now;
            Apply(false,null,now);
            NextRead=now.AddSeconds(15);
        }
    }
}

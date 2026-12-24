using System;
using System.Linq;
using System.Globalization;
using System.IO;



namespace JiGe {
    internal sealed partial class Widget {
        internal const string RainyDisplayId="jige-rainy75-wired";

        Reading rainyLastWired;

        bool rainyCacheLoaded;
        static readonly string RainyCachePath=Path.Combine(WidgetUiPreferences.DataDirectory,"rainy75-last-wired.txt");


        internal static Reading ParseRainyCache(string[] lines,DateTime now) {
            int percent;DateTime stamp;
            if(lines==null || lines.Length!=2 || !lines[0].EndsWith("%") ||
                !Int32.TryParse(lines[0].TrimEnd('%'),out percent) || percent<1 || percent>100 ||
                !DateTime.TryParseExact(lines[1],"o",CultureInfo.InvariantCulture,DateTimeStyles.RoundtripKind,out stamp))return null;
            stamp=stamp.ToUniversalTime();
            if(stamp>now || now-stamp>TimeSpan.FromDays(90))return null;
            return new Reading("上次有线读数"){Level=percent+"%",Cached=true,Source="Rainy75 上次有线读取",MeasuredAtUtc=stamp};
        }
        void RefreshRainyWiredDisplay(Snapshot scan,DateTime now) {
            if(scan==null || scan.Skipped!=0)return;
            var receiver=Battery.SelectPort(scan.Get(Battery.Keyboard));
            bool confirmedReceiver=KeyboardProfile.IsRainy75(receiver);
            if(!rainyCacheLoaded && confirmedReceiver) {
                rainyCacheLoaded=true;
                try {rainyLastWired=ParseRainyCache(File.ReadAllLines(RainyCachePath),now);}
                catch(IOException) {} catch(UnauthorizedAccessException) {}
            }
            if((rainyConfirmedPath!=null || Rainy0102.Confirmed(Rainy0102.Candidate(scan),rainyProfile)))return;
            if(rainyLastWired==null)return;
            var cable=Battery.RainyWiredPort(scan);
            bool sameCable=cable!=null;

            var device=devices.FirstOrDefault(d=>d.Id==RainyDisplayId);
            if(!sameCable && !confirmedReceiver) {
                if(device!=null && device.Visible) {device.Apply(false,null,now);UpdateBatteryDisplay();}
                return;
            }

            string transport=sameCable?"USB 有线":"2.4G 接收器在场，未查询";
            if(device!=null && device.Visible && device.Cached &&
                String.Equals(device.Transport,transport,StringComparison.Ordinal) &&
                device.Last.MeasuredAtUtc==rainyLastWired.MeasuredAtUtc)return;
            if(device==null) {
                device=new WidgetDevice(RainyDisplayId,"Rainy75");device.Kind="keyboard";devices.Add(device);
            }
            device.VidPid=sameCable?Battery.RainyWired:Battery.Keyboard;
            device.Transport=transport;
            var reading=new Reading("上次有线读数，当前充电和在线状态未知") {
                Level=rainyLastWired.Level, Cached=true,Source="Rainy75 上次有线读取",MeasuredAtUtc=rainyLastWired.MeasuredAtUtc
            };
            device.Apply(true,reading,rainyLastWired.MeasuredAtUtc.GetValueOrDefault(now));
            UpdateBatteryDisplay();
        }
    }
}

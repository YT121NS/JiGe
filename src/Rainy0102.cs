using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Linq;
using System.IO;
using System.Text;
using System.Security.Cryptography;
using System.Threading;

namespace JiGe {
    internal static class Rainy0102 {
        internal static bool Exact(Port port) {
            return port!=null && port.Id==Battery.Keyboard && port.Version==0x0102 && port.Mi=="MI_01" &&
                port.Path!=null && port.Path.IndexOf("#vid_320f&pid_5088&mi_01&col04#",StringComparison.OrdinalIgnoreCase)>=0 &&
                port.Matches(0xff1c,0x92,64,"04") && port.Feature==0;
        }
        internal static Port Candidate(Snapshot scan) {
            if(scan==null || scan.Skipped!=0)return null;
            var d=scan.Get(Battery.Keyboard);
            if(d.UsbCount!=1 || d.Product!="Wireless Gaming Keyboard")return null;
            var ports=d.Ports.Where(Exact).ToArray();
            return ports.Length==1?ports[0]:null;
        }
        internal static bool Same(Port port,string confirmed) {
            return port!=null && !String.IsNullOrEmpty(confirmed) && String.Equals(port.Path,confirmed,StringComparison.OrdinalIgnoreCase);
        }
        static readonly string Profile=Path.Combine(WidgetUiPreferences.DataDirectory,"rainy75-0102-auto.txt");
        internal static string Fingerprint(Port port) {
            if(!Exact(port))return null;
            using(var sha=SHA256.Create())return Convert.ToBase64String(sha.ComputeHash(Encoding.UTF8.GetBytes(port.Path.ToUpperInvariant())));
        }
        internal static bool Confirmed(Port port,string profile) {
            return !String.IsNullOrEmpty(profile) && String.Equals(profile,Fingerprint(port),StringComparison.Ordinal);
        }
        internal static string LoadProfile() {
            try {
                var f=new FileInfo(Profile);
                if(!f.Exists || f.Length>96)return null;
                return File.ReadAllText(Profile).Trim();
            } catch(IOException) {return null;} catch(UnauthorizedAccessException) {return null;}
        }
        internal static bool PauseForGame(bool manual,bool gameInUserList) {return manual || gameInUserList;}

        internal const string PendingSource="Rainy75 接收器已连接";
        internal const string Source="Rainy75 无线实时读取";
        internal const string LastSource="Rainy75 上次无线读数";
        internal static byte[] Request() {
            var frame=new byte[64]; frame[0]=4; frame[1]=0x20; frame[3]=0x1a; frame[4]=6;
            return frame;
        }
        internal static Reading Parse(byte[] r,DateTime utc) {
            if(r==null || r.Length!=64 || r[0]!=4 || r[1]!=0x20 || r[2]!=0 || r[4]!=6 ||
                r[5]!=0 || r[6]!=0 || r[7]!=0)return null;
            if(r[3]==0xff && r.Skip(8).All(b=>b==0))
                return new Reading("接收器明确无响应，可能休眠或离线"){Online="未响应",Source=Source,MeasuredAtUtc=utc};
            if(r[3]!=0x1a || r[8]==0 || r[8]>100)return null;
            return new Reading("经确认的 Rainy75 0102 接收器回复"){Level=r[8]+"%",Online="已响应",
                Charge=r[9]==1?"充电中":r[9]==0?"未充电":"未知",Source=Source,MeasuredAtUtc=utc};
        }
        internal const long MinimumReadInterval=30000;
        // A charging cable may be power-only: check true device status on the same verified
        // receiver even without a USB topology notification. Never infer charging from USB.
        internal static long RecheckAt(long clock,long lastCommand) {
            return lastCommand<0?clock:Math.Max(clock,lastCommand+MinimumReadInterval);
        }
        internal static Reading Read(string confirmed,string profile,CancellationToken cancellation,Action markSent) {
            cancellation.ThrowIfCancellationRequested();

            var port=Candidate(WindowsProbe.Scan());
            if(!Same(port,confirmed) || !Confirmed(port,profile))return new Reading("接口不再符合已确认的 0102 无线路线");
            lock(Battery.Gate(port.Path)) {
                cancellation.ThrowIfCancellationRequested();
                using(var h=WindowsProbe.CreateFile(port.Path,0xc0000000,3,IntPtr.Zero,3,0x40000000,IntPtr.Zero)) {
                    if(h.IsInvalid || !Exact(WindowsProbe.Inspect(h,port.Path,Battery.Keyboard)))
                        return new Reading("接口已变化，未发送无线查询");
                    try {
                        using(var reader=new Battery.Transfer(h)) {
                            var q=Request();
                            reader.Start(null,q.Length);
                            using(var writer=new Battery.Transfer(h)) {
                                cancellation.ThrowIfCancellationRequested();

                                cancellation.ThrowIfCancellationRequested();
                                markSent();
                                writer.Start(q,q.Length);
                                if(writer.Finish(800,cancellation).Length!=q.Length)throw new TimeoutException();
                            }
                            var clock=Stopwatch.StartNew();
                            while(clock.ElapsedMilliseconds<20000) {
                                var r=Parse(reader.Finish(20000-(int)clock.ElapsedMilliseconds,cancellation),DateTime.UtcNow);
                                if(r!=null)return r;
                                reader.Start(null,64);
                            }
                        }
                    } catch(TimeoutException) { return new Reading("无线查询超时，在线与充电状态未知"); }
                    catch(Win32Exception) { return new Reading("无线查询未取得有效回复，在线与充电状态未知"); }
                    return new Reading("无线查询未取得有效回复");
                }
            }
        }
    }
}

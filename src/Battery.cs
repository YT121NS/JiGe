using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Linq;
using System.Collections.Concurrent;
using System.Runtime.InteropServices;
using System.Threading;
using Microsoft.Win32.SafeHandles;

namespace JiGe {
    internal class Reading {
        internal string Level="未知", Online="未知", Charge="未知", Note;
        internal byte BatteryFeature;
        internal bool Cached, UnverifiedReceiverBattery;
        internal string Source="几格自有读取器";
        internal DateTime? MeasuredAtUtc;
        internal Reading(string note) { Note=note; }
        internal string Summary {
            get { return "在线状态 "+Online+"    电量 "+Level+"    充电 "+Charge+"    "+Note; }
        }
    }

    internal static class Battery {
        static readonly ConcurrentDictionary<string,object> gates=new ConcurrentDictionary<string,object>(StringComparer.OrdinalIgnoreCase);
        internal static object Gate(string path) { return gates.GetOrAdd(path,p=>new object()); }
        internal const string Mouse="1EA7:0064", F1="32C2:0064", Keyboard="320F:5088", RainyWired="320F:5055", Headset="0E6A:0110", Logitech="046D:C547",
            Mchose="41E4:2004", LogitechWired="046D:C094", A7="5253:1021", A7Wired="5253:0010";
        internal static bool IsA7Model(string vidPid,string name) {
            return (vidPid==A7 || vidPid==A7Wired) &&
                (String.Equals(name,"MCHOSE A7 Pro",StringComparison.OrdinalIgnoreCase) ||
                 String.Equals(name,"A7 Pro",StringComparison.OrdinalIgnoreCase));
        }
        internal static string Name(string id) {
            switch(id) {
                case F1: case Mouse: return "2.4G 鼠标";
                case Keyboard: return "无线键盘";
                case Headset: return "iKF V11 Pro";
                case Logitech: return "罗技 LIGHTSPEED"; case LogitechWired: return "罗技鼠标（USB 有线）";
                case Mchose: return "迈从键盘接收器";
                case A7: return "迈从 A7 Pro 鼠标";
                case "38B1:3412": return "iKF V11 Pro⁺ 音频接口";
                default: return id.Contains(":") ? "其他 HID 接口" : id;
            }
        }
        static bool Eligible(string id,Port p) {
            if (p.Id!=id) return false;
            switch (id) {
                case F1: case Mouse: return p.Matches(0xFFB5,1,8,"B5");
                case Keyboard: return p.Mi=="MI_02" && p.Matches(0xFF1C,0x92,64,"04");
                case LogitechWired: case Logitech: return p.Mi=="MI_02" && p.Matches(0xFF00,2,20,"11");
                case Mchose: return p.Mi=="MI_01" && p.Matches(0xFF02,2,20,"13");
                case A7Wired: case A7: return p.Error==null && p.Mi=="MI_02" && p.Page==0xFF01 && p.Usage==1 &&
                    p.Feature==65 && p.A7Feature;
                default: return false;
            }
        }
        internal static Port SelectPort(Device d) {
            if (d.UsbCount!=1 || d.Ports.Any(p=>p.Error!=null)) return null;
            if ((d.Id==A7 || d.Id==A7Wired) && !IsA7Model(d.Id,d.Product)) return null;
            if ((d.Id==Mouse || d.Id==F1) && !String.Equals(d.Product,"2.4G Mouse",StringComparison.OrdinalIgnoreCase)) return null;
            if (d.Id==Keyboard && !String.Equals(d.Product,"Wireless Gaming Keyboard",StringComparison.OrdinalIgnoreCase)) return null;
            if ((d.Id==Logitech || d.Id==LogitechWired) && d.Ports.Count(p=>p.Mi=="MI_02" && p.Matches(0xFF00,1,7,"10"))!=1) return null;
            if (d.Id==Mchose &&
                (!String.Equals(d.Product,"MCHOSE 2.4G Wireless",StringComparison.OrdinalIgnoreCase) ||
                !d.Ports.Any(p=>p.Mi=="MI_01" && p.Page==0xFF00 && p.Usage==1 &&
                    p.Input==0 && p.Output==0 && p.Feature!=0))) return null;
            var matches=d.Ports.Where(p=>Eligible(d.Id,p)).ToList();
            return matches.Count==1?matches[0]:null;
        }
        internal static string Reason(Device d) {
            if (!d.Present) return "未发现对应的 USB 设备";
            if (d.Id==Headset) return "暂无已核实的电量协议，只检查系统属性";
            if (d.UsbCount>1) return "同编号设备有多台，已禁用查询";
            if (d.Id!=Keyboard && d.Id!=Mouse && d.Id!=Logitech && d.Id!=LogitechWired && d.Id!=Mchose && d.Id!=A7) return "仅检查系统属性，不向该设备发送指令";
            if (SelectPort(d)==null) return "产品名、接口或报告格式未通过核对";
            if (d.Id==Keyboard) return "电量读取已暂停，以排查输入异常";
            return "可手动查询一次电量";
        }
        internal static Reading ParseVendor(string id,byte[] r) {
            if (id==Mouse && r.Length==8 && r[0]==0xB5 && r[1]==1) {
                int percent=r[3]&0x7F;
                if (percent>=1 && percent<=100)
                    return new Reading("接收器缓存电量，无法确认外设在线") { Level=percent+"%", Cached=true };
            }
            if (id==Keyboard && r.Length==64 && r[0]==4 && r[1]==0 && r[2]==0 && r[4]==6) {
                if (r[3]==0xFF) return new Reading("可能休眠或离线，无法区分");
                if (r[3]==0x1A && r[8]>=1 && r[8]<=100)
                    return new Reading("键盘状态回复，待开关机对照") { Level=r[8]+"%", Online="已响应" };
            }
            return null;
        }
        internal static Reading Unified(byte[] caps,byte[] status) {
            var result=new Reading("HID++ 统一电量，槽位 1") { Online="已响应" };
            if ((caps[5]&2)!=0) {
                if (status[4]>=1 && status[4]<=100) result.Level=status[4]+"%";
            } else if ((status[5]&caps[4])==status[5]) {
                switch(status[5]) {
                    case 1: result.Level="极低"; break;
                    case 2: result.Level="低"; break;
                    case 4: result.Level="良好"; break;
                    case 8: result.Level="满档"; break;
                }
            }
            switch(status[6]) {
                case 0: result.Charge="放电中"; break;
                case 1: case 2: result.Charge="充电中"; break;
                case 3: result.Charge=(status[7]==1 || status[7]==2) && status[4]==100?"已充满":"放电中"; break;
                case 4: result.Charge="充电异常"; break;
            }
            return result;
        }
        static bool MchoseHeader(byte[] report,byte command) {
            return report.Length==20 && report[0]==0x13 && report[1]==command && report[2]==1 && report[3]==0;
        }
        internal static bool IsG98V2(byte[] report) {
            return MchoseHeader(report,5) && report[5]==0x0A && report[6]==0 &&
                report[7]==0 && report[8]==0 && report[9]==0 && report[10]==0x18;
        }
        internal static Reading ParseG98Battery(byte[] report) {
            if (!MchoseHeader(report,0x4A)) return null;
            return G98Level(report[5],report[6]);
        }
        internal static Reading ParseG98Notification(byte[] report) {
            if (report.Length!=20 || report[0]!=0x13 || report[1]!=0x0A || report[5]!=5) return null;
            return G98Level(report[6],report[7]);
        }
        static Reading G98Level(int level,int flags) {
            if (level<1 || level>100) return null;
            int charging=flags>>4, full=flags&15;
            if (charging>1 || full>1) return null;
            return new Reading("迈从 G98 V2 · 2.4G 状态回复") {
                Level=level+"%", Online="已响应",
                Charge=level==100 && full==1?"已充满":charging==1?"充电中":"未充电"
            };
        }
        static byte[] MchoseRequest(SafeFileHandle handle,byte command,Predicate<byte[]> accept) {
            var frame=new byte[20];
            frame[0]=0x13;
            frame[1]=command;
            frame[2]=1;
            frame[19]=(byte)(frame[0]+frame[1]+frame[2]);
            return Exchange(handle,frame,false,accept,2200);
        }
        static Reading ReadMchose(SafeFileHandle handle) {
            var model=MchoseRequest(handle,5,r=>MchoseHeader(r,5));
            if (!IsG98V2(model)) return new Reading("接收器回复的型号不在已支持列表");
            return ParseG98Battery(MchoseRequest(handle,0x4A,r=>ParseG98Battery(r)!=null));
        }
        static int hidppSequence;
        static byte[] Command(SafeFileHandle h,byte device,byte feature,byte function,byte a=0,byte b=0,byte c=0) {
            var q=new byte[20];
            q[0]=0x11; q[1]=device; q[2]=feature; q[3]=(byte)(function|(1+(Interlocked.Increment(ref hidppSequence)&0x7FFFFFFF)%9));
            q[4]=a; q[5]=b; q[6]=c;
            var reply=Exchange(h,q,false,r=>r[0]==q[0] && r[1]==device && r[2]==feature && r[3]==q[3] &&
                (feature!=0 || function!=0x10 || r[6]==c));
            return reply;
        }
        static Reading ReadLogitech(SafeFileHandle h,byte device) {
            byte mark=(byte)new Random().Next(1,256);
            var ping=Command(h,device,0,0x10,0,0,mark);
            if (ping[4]<2 || ping[4]>5) return new Reading("无法确认 HID++ 版本");
            foreach (byte low in new byte[]{4,0,1}) {
                var feature=Command(h,device,0,0,0x10,low);
                byte index=feature[4];
                if (index==0) continue;
                if (index>=0x80) return new Reading("功能索引异常，停止查询");
                var data=Command(h,device,index,0);
                if (low==4) {
                    var result=Unified(data,Command(h,device,index,0x10));
                    result.BatteryFeature=index;
                    return result;
                }
                if (low==0) {
                    var r=new Reading("HID++ 电池状态，槽位 1") { Online="已响应" };
                    r.BatteryFeature=index;
                    if (data[4]>0 && data[4]<=100) r.Level=data[4]+"%";
                    if (data[6]==0) r.Charge="放电中";
                    if (data[6]==1 || data[6]==2) r.Charge="充电中";
                    if (data[6]==3) r.Charge="已充满";
                    return r;
                }
                int mv=data[4]*256+data[5];
                if (mv>=2500 && mv<=5000)
                    return new Reading("槽位 1 仅取得电压 "+mv+" mV，不换算百分比") { Online="已响应" };
            }
            return new Reading("槽位 1 未提供支持的电量功能") { Online="已响应" };
        }

        internal static Reading Query(Snapshot s,string id) {
            if (id==Keyboard) return new Reading("无线键盘电量读取已暂停，以排查输入异常");
            var port=SelectPort(s.Get(id));
            if (port==null) return new Reading("未通过接口核对，未发送查询");
            lock(Gate(port.Path)) return QueryCore(s,id,port);
        }
        static Reading QueryCore(Snapshot s,string id,Port port) {
            if (s.Skipped!=0 || port==null || port.Id!=id ||
                (id!=Mouse && id!=A7 && id!=A7Wired && id!=Logitech && id!=LogitechWired && id!=Mchose))
                return new Reading("未通过接口核对，未发送查询");
            try {
                using(var h=WindowsProbe.CreateFile(port.Path,0xC0000000,3,IntPtr.Zero,3,0x40000000,IntPtr.Zero)) {
                    if (h.IsInvalid) return new Reading("无法打开接口，系统代码 "+Marshal.GetLastWin32Error());
                    if (!Eligible(id,WindowsProbe.Inspect(h,port.Path,id))) return new Reading("接口已变化，已取消");
                    if (id==A7 || id==A7Wired) return ReadA7(h,id==A7Wired);
                    if (id==Logitech || id==LogitechWired) { var result=ReadLogitech(h,id==LogitechWired?(byte)0xFF:(byte)1); result.Note=id==LogitechWired?"HID++ USB 有线状态回复":result.Note; return result; }
                    if (id==Mchose) return ReadMchose(h);
                    if (id!=Mouse) return new Reading("不支持该设备");
                    byte[] q={0xB5,1,0,0,0,0,0,0};
                    var reply=Exchange(h,q,true,r=>ParseVendor(id,r)!=null);
                    return ParseVendor(id,reply);
                }
            } catch (TimeoutException) { return new Reading("未收到匹配回复，无法判断是否离线"); }
            catch (Win32Exception ex) { return new Reading("通信失败，系统代码 "+ex.NativeErrorCode); }
        }

        // Explicit wired-only test. General readers continue to reject both Rainy interfaces.
        internal static Port RainyWiredPort(Snapshot scan) {
            if(scan==null || scan.Skipped!=0)return null;
            var d=scan.Get(RainyWired);
            if(d.UsbCount!=1 || d.Product!="Rainy 75" || d.Ports.Any(p=>p.Error!=null))return null;
            var matches=d.Ports.Where(IsRainyWiredPort).ToArray();
            return matches.Length==1?matches[0]:null;
        }
        static bool IsRainyWiredPort(Port p) {
            return p!=null && p.Id==RainyWired && p.Mi=="MI_01" && p.Path!=null &&
                p.Path.IndexOf("#vid_320f&pid_5055&mi_01&col04#",StringComparison.OrdinalIgnoreCase)>=0 &&
                p.Matches(0xff1c,0x92,64,"04");
        }
        static int rainyWiredSequence;
        internal static Reading ParseRainyWired(byte[] data,int sequence,DateTime time) {
            if(data==null || data.Length!=64 || data[0]!=4 || data[1]!=(byte)sequence ||
                data[2]!=(byte)(sequence>>8) || data[3]!=0x1a || data[5]!=0 ||
                data[6]!=0 || data[7]==0xff || data[7]==0xfe || data[8]==0 || data[8]>100)return null;
            return new Reading("Rainy75 有线单次回复"){Level=data[8]+"%",Online="已响应",
                Charge=data[9]==1?"充电中":data[9]==0?"未充电":"未知",
                Source="Rainy75 有线手动读取",MeasuredAtUtc=time};
        }
        internal static Reading ReadRainyWiredOnce(Snapshot scan) {
            var port=RainyWiredPort(scan);
            if(port==null)return null;
            lock(Gate(port.Path)) {
                using(var h=WindowsProbe.CreateFile(port.Path,0xc0000000,3,IntPtr.Zero,3,0x40000000,IntPtr.Zero)) {
                    if(h.IsInvalid || !IsRainyWiredPort(WindowsProbe.Inspect(h,port.Path,RainyWired)))return null;
                    int sequence=(Interlocked.Increment(ref rainyWiredSequence)&0x7fff)+1;
                    var q=new byte[64];q[0]=4;q[1]=(byte)sequence;q[2]=(byte)(sequence>>8);q[3]=0x1a;
                    try {
                        var reply=Exchange(h,q,false,r=>ParseRainyWired(r,sequence,DateTime.UtcNow)!=null,2500);
                        return ParseRainyWired(reply,sequence,DateTime.UtcNow);
                    } catch(TimeoutException) {return null;} catch(Win32Exception) {return null;}
                }
            }
        }
        internal static Reading ParseRainyBattery(byte[] reply) {
            var result=ParseVendor(Keyboard,reply);
            if (result==null || result.Online!="已响应") return result;
            result.Note="Rainy75 · 2.4G 状态回复";
            // Verified on the company keyboard: 0 unplugged, 1 while charging.
            if (reply[9]==0) result.Charge="未充电";
            if (reply[9]==1) result.Charge="充电中";
            return result;
        }
        [DllImport("kernel32.dll", SetLastError=true)] static extern bool ReadFile(SafeFileHandle h,IntPtr buf,int n,IntPtr size,IntPtr ov);
        [DllImport("kernel32.dll", SetLastError=true)] static extern bool WriteFile(SafeFileHandle h,IntPtr buf,int n,IntPtr size,IntPtr ov);
        [DllImport("kernel32.dll", SetLastError=true)] static extern bool GetOverlappedResult(SafeFileHandle h,IntPtr ov,out int n,bool wait);
        [DllImport("kernel32.dll")] static extern bool CancelIoEx(SafeFileHandle h,IntPtr ov);
        [DllImport("hid.dll",SetLastError=true)] static extern bool HidD_SetOutputReport(SafeFileHandle h,byte[] buf,int n);
        [DllImport("hid.dll",SetLastError=true)] static extern bool HidD_SetFeature(SafeFileHandle h,byte[] buf,int n);
        [DllImport("hid.dll",SetLastError=true)] static extern bool HidD_GetFeature(SafeFileHandle h,byte[] buf,int n);

        static Reading ReadA7(SafeFileHandle handle,bool wired) {
            for(int attempt=0;attempt<4;attempt++) {
                var reading=ReadA7Once(handle,wired);
                if (reading.Online=="已响应") return reading;
            }
            return new Reading("鼠标暂未返回有效电量，可能已休眠或失联");
        }
        static Reading ReadA7Once(SafeFileHandle handle,bool wired) {
            var frame=Enumerable.Repeat((byte)0xFF,21).ToArray();
            frame[0]=0x11;
            frame[1]=0xF9;
            if (!HidD_SetFeature(handle,frame,frame.Length)) throw new Win32Exception();
            Thread.Sleep(150);
            frame=new byte[21];
            frame[0]=0x11;
            if (!HidD_GetFeature(handle,frame,frame.Length)) throw new Win32Exception();
            return ParseA7(frame,wired);
        }
        internal static Reading ParseA7(byte[] raw,bool wired=false) {
            if (raw==null || raw.Length!=21) return new Reading("鼠标回复长度无效");
            var frame=(byte[])raw.Clone();
            if (frame[0]!=0x11 || frame[1]!=0xF9) return new Reading("未收到匹配的鼠标信息回复");
            for(int i=2;i<frame.Length;i++) frame[i]^=0xFF;
            int percent=frame[11], charge=frame[12], mode=frame[10];
            if (frame[2]!=0x53 || frame[3]!=0x52 || frame[4]!=0x10 || frame[5]!=0 ||
                (!wired && (mode&0x08)==0) || percent<1 || percent>100 || charge>1)
                return new Reading("回复内容未通过验证");
            return new Reading("迈从 A7 Pro 设备信息回复") {
                Level=percent+"%", Online="已响应", Charge=charge==1?"充电中":"未充电"
            };
        }
        internal static Reading ParseA7Notification(byte[] report) {
            if ((report.Length!=21 && report.Length!=65) || report[0]!=0x13 ||
                report[1]!=0x1D || report[2]!=0xFE || report[3]!=0xFE || report[9]!=0xD9) return null;
            const string model="A7 Pro";
            for(int i=0;i<model.Length;i++) if ((report[10+i]^0xFF)!=model[i]) return null;
            int level=report[5]^0xFF, charge=report[6]^0xFF;
            if (level<1 || level>100 || charge>1) return null;
            return new Reading("迈从 A7 Pro · 设备主动上报") {
                Level=level+"%", Online="已响应", Charge=charge==1?"充电中":"未充电"
            };
        }

        // This receiver repeats old device-info notifications, including its
        // charging bit. They are only a reason to query live status.
        internal static string A7NotificationKey(byte[] report) {
            var info=ParseA7Notification(report);
            if (info!=null) return "info:"+info.Level+":"+info.Charge;
            // Observed around a link transition. Do not declare power-off from
            // this packet alone; the following live query decides visibility.
            if ((report.Length==21 || report.Length==65) && report[0]==0x13 &&
                report[1]==0x1D && report[2]==0xFE && report[3]==0xFD &&
                report.Skip(4).Take(17).All(value=>value==0xFF)) return "link";
            return null;
        }

        // Post a read before the request. Cancel and drain pending I/O before
        // releasing the OVERLAPPED and its buffer, even on timeout or unplug.
        internal sealed class Transfer : IDisposable {
            readonly SafeFileHandle handle;
            readonly EventWaitHandle ready=new EventWaitHandle(false,EventResetMode.ManualReset);
            readonly IntPtr ov=Marshal.AllocHGlobal(32), data=Marshal.AllocHGlobal(65);
            bool pending;
            internal Transfer(SafeFileHandle h) { handle=h; }
            internal void Start(byte[] write,int size) {
                if (size<1 || size>65) throw new ArgumentOutOfRangeException("size");
                ready.Reset();
                Marshal.Copy(new byte[32],0,ov,32);
                Marshal.WriteIntPtr(ov,IntPtr.Size*2+8,ready.SafeWaitHandle.DangerousGetHandle());
                if (write!=null) Marshal.Copy(write,0,data,size);
                bool done=write==null ? ReadFile(handle,data,size,IntPtr.Zero,ov) : WriteFile(handle,data,size,IntPtr.Zero,ov);
                if (!done && Marshal.GetLastWin32Error()!=997) throw new Win32Exception();
                pending=true;
            }
            internal byte[] Finish(int timeout,CancellationToken cancellation) {
                cancellation.ThrowIfCancellationRequested();
                if(timeout<=0 || WaitHandle.WaitAny(new WaitHandle[]{ready,cancellation.WaitHandle},timeout)==WaitHandle.WaitTimeout)
                    throw new TimeoutException();
                cancellation.ThrowIfCancellationRequested();
                return Finish(timeout);
            }
            internal byte[] Finish(int timeout) {
                if (timeout<=0 || !ready.WaitOne(timeout)) throw new TimeoutException();
                int n;
                if (!GetOverlappedResult(handle,ov,out n,true)) throw new Win32Exception();
                pending=false;
                byte[] result=new byte[n];
                Marshal.Copy(data,result,0,n);
                return result;
            }
            public void Dispose() {
                if (pending) { int n; CancelIoEx(handle,ov); GetOverlappedResult(handle,ov,out n,true); }
                Marshal.FreeHGlobal(ov); Marshal.FreeHGlobal(data); ready.Dispose();
            }
        }
        static byte[] Exchange(SafeFileHandle h,byte[] q,bool control,Predicate<byte[]> valid,int timeout=1000) {
            using(var read=new Transfer(h)) {
                int size=q.Length;
                read.Start(null,size);
                if (control) {
                    if (!HidD_SetOutputReport(h,q,size)) throw new Win32Exception();
                } else using(var write=new Transfer(h)) {
                    write.Start(q,size);
                    if (write.Finish(800).Length!=size) throw new TimeoutException();
                }
                var timer=Stopwatch.StartNew();
                for(int i=0;i<32;i++) {
                    byte[] r=read.Finish(timeout-(int)timer.ElapsedMilliseconds);
                    if (r.Length==size && !r.SequenceEqual(q) && valid(r)) return r;
                    read.Start(null,size);
                }
                throw new TimeoutException();
            }
        }
    }
}


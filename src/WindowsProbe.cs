using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Win32.SafeHandles;

namespace JiGe {
    internal sealed class Port {
        internal string Path, Id, Mi, Error;
        internal ushort Page, Usage, Input, Output, Feature, Version;
        internal string InIds, OutIds;
        internal bool A7Feature;
        internal bool Matches(ushort page, ushort usage, int length, string report) {
            return Error == null && Page == page && Usage == usage &&
                Input == length && Output == length && InIds == report && OutIds == report;
        }
        internal string Summary {
            get {
                if (Error != null) return Mi + "  " + Error;
                return String.Format("{0}  {1:X4}:{2:X4}   输入 {3} [{4}]   输出 {5} [{6}]   特征 {7}",
                    Mi, Page, Usage, Input, InIds, Output, OutIds, Feature);
            }
        }
    }

    internal sealed class Device {
        internal string Id, Product = "";
        internal int UsbCount;
        internal List<Port> Ports = new List<Port>();
        internal SortedSet<int> Levels = new SortedSet<int>();
        internal bool Present { get { return UsbCount > 0 || Ports.Count > 0 || Levels.Count > 0; } }
        internal string WindowsBattery {
            get {
                if (Levels.Count == 0) return "未知";
                if (Levels.Count > 1) return "读数冲突";
                return Levels.Min + "%（系统缓存）";
            }
        }
    }

    internal sealed class Snapshot {
        internal readonly SortedDictionary<string,Device> Devices = new SortedDictionary<string,Device>();
        internal int Skipped, PropertyErrors;
        internal DateTime Time = DateTime.Now;
        internal Device Get(string id) {
            Device d;
            if (!Devices.TryGetValue(id,out d)) Devices.Add(id,d = new Device { Id=id });
            return d;
        }
    }

    internal static class WindowsProbe {
        [StructLayout(LayoutKind.Sequential)]
        struct Info { public int Size; public Guid Class; public uint Number; public IntPtr Reserved; }
        [StructLayout(LayoutKind.Sequential)]
        struct Key { public Guid Format; public uint Pid; }
        [StructLayout(LayoutKind.Sequential)]
        struct Attributes { public int Size; public ushort Vendor, Product, Version; }
        [StructLayout(LayoutKind.Sequential, Size=64)]
        struct Caps {
            public ushort Usage, Page, Input, Output, Feature;
            [MarshalAs(UnmanagedType.ByValArray, SizeConst=17)] public ushort[] Reserved;
            public ushort Links, InButtons, InValues, InIndices, OutButtons, OutValues, OutIndices;
        }

        [DllImport("setupapi.dll", CharSet=CharSet.Unicode, SetLastError=true)]
        static extern IntPtr SetupDiGetClassDevs(IntPtr guid, string enumerator, IntPtr owner, int flags);
        [DllImport("setupapi.dll", CharSet=CharSet.Unicode, SetLastError=true)]
        static extern IntPtr SetupDiGetClassDevs(ref Guid guid, string enumerator, IntPtr owner, int flags);
        [DllImport("setupapi.dll")] static extern bool SetupDiDestroyDeviceInfoList(IntPtr set);
        [DllImport("setupapi.dll",SetLastError=true)] static extern bool SetupDiEnumDeviceInfo(IntPtr set, uint index, ref Info info);
        [DllImport("setupapi.dll",CharSet=CharSet.Unicode,SetLastError=true)]
        static extern bool SetupDiGetDeviceInstanceId(IntPtr set, ref Info info, StringBuilder id, int length, out int size);
        [DllImport("setupapi.dll",CharSet=CharSet.Unicode,SetLastError=true)]
        static extern bool SetupDiGetDeviceProperty(IntPtr set, ref Info info, ref Key key, out int type,
            byte[] data, int length, out int actual, int flags);
        [DllImport("setupapi.dll",SetLastError=true)]
        static extern bool SetupDiEnumDeviceInterfaces(IntPtr set, IntPtr dev, ref Guid guid, uint index, ref Info row);
        [DllImport("setupapi.dll",CharSet=CharSet.Unicode,SetLastError=true)]
        static extern bool SetupDiGetDeviceInterfaceDetail(IntPtr set, ref Info row, IntPtr buffer, int size, out int bytes, IntPtr data);
        [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
        internal static extern SafeFileHandle CreateFile(string name, uint access, int share, IntPtr security, int creation, int flags, IntPtr template);
        [DllImport("hid.dll")] static extern void HidD_GetHidGuid(out Guid guid);
        [DllImport("hid.dll")] static extern bool HidD_GetAttributes(SafeFileHandle h, ref Attributes attributes);
        [DllImport("hid.dll")] static extern bool HidD_GetPreparsedData(SafeFileHandle h,out IntPtr data);
        [DllImport("hid.dll")] static extern bool HidD_FreePreparsedData(IntPtr data);
        [DllImport("hid.dll")] static extern int HidP_GetCaps(IntPtr data, out Caps caps);
        [DllImport("hid.dll")] static extern int HidP_GetValueCaps(int kind, IntPtr values, ref ushort size, IntPtr data);
        [DllImport("hid.dll")] static extern int HidP_GetButtonCaps(int kind, IntPtr values, ref ushort size, IntPtr data);

        static readonly Regex Usb = new Regex(@"^USB\\VID_([A-F0-9]{4})&PID_([A-F0-9]{4})(?:&[^\\]*)?\\",RegexOptions.IgnoreCase);
        static readonly Regex Hid = new Regex(@"^\\\\\?\\hid#vid_([A-F0-9]{4})&pid_([A-F0-9]{4})(?:&[^#]*)?#",RegexOptions.IgnoreCase);
        internal static string Extract(string value, bool hid) {
            Match m=(hid?Hid:Usb).Match(value);
            return m.Success ? (m.Groups[1].Value+":"+m.Groups[2].Value).ToUpperInvariant() : null;
        }
        internal static int? Battery(int type, int length, byte[] data) {
            if (type==3 && length==1 && data[0]<=100) return data[0];
            if (type==7 && length==4 && BitConverter.ToUInt32(data,0)<=100) return data[0];
            return null;
        }
        static void CheckEnd() {
            int err=Marshal.GetLastWin32Error();
            if (err != 259) throw new Win32Exception(err);
        }
        static void ScanDevices(Snapshot result) {
            var power=new Key { Format=new Guid("104EA319-6EE2-4701-BD47-8DDBF425BBE5"), Pid=2 };
            var name=new Key { Format=new Guid("540B947E-8B40-45BC-A8A2-6A0B894CBDA2"), Pid=4 };
            IntPtr set=SetupDiGetClassDevs(IntPtr.Zero,null,IntPtr.Zero,6); // present, all classes
            if (set==new IntPtr(-1)) throw new Win32Exception();
            try {
                Info row=new Info { Size=Marshal.SizeOf(typeof(Info)) };
                var buf=new byte[1024];
                var id=new StringBuilder(1024);
                int bt=0, size, type;
                for (uint i=0; ; i++) {
                    if (!SetupDiEnumDeviceInfo(set,i,ref row)) { CheckEnd(); break; }
                    if (!SetupDiGetDeviceInstanceId(set,ref row,id,id.Capacity,out size)) { result.Skipped++; continue; }
                    string path=id.ToString().ToUpperInvariant();
                    string key=Extract(path,false);
                    bool bluetooth=path.StartsWith("BTHENUM\\") || path.StartsWith("BTHLE\\") || path.StartsWith("BTHLEDEVICE\\");
                    if (key==null && !bluetooth && !path.StartsWith("HID\\")) continue;
                    if (key!=null && path.Split('\\')[1].Length==17) {
                        var d=result.Get(key);
                        d.UsbCount++;
                        if (SetupDiGetDeviceProperty(set,ref row,ref name,out type,buf,buf.Length,out size,0) && type==18)
                            d.Product=Encoding.Unicode.GetString(buf,0,size).TrimEnd('\0').Trim();
                    }
                    if (!SetupDiGetDeviceProperty(set,ref row,ref power,out type,buf,buf.Length,out size,0)) {
                        if (Marshal.GetLastWin32Error()!=1168) result.PropertyErrors++;
                        continue;
                    }
                    int? level=Battery(type,size,buf);
                    if (!level.HasValue) { result.PropertyErrors++; continue; }
                    if (key==null) key=(bluetooth?"蓝牙节点 ":"HID 节点 ")+(++bt);
                    result.Get(key).Levels.Add(level.Value);
                }
            } finally { SetupDiDestroyDeviceInfoList(set); }
        }

        // Both native arrays use 72-byte entries. Some drivers expose an opaque
        // vendor report as one button. Its ID must be unique in that direction.
        static string ReportIds(IntPtr data,int kind,ushort count,ushort buttons,ushort length,bool vendorByteRange=false) {
            if (length==0) return "无";
            if (buttons==1 && count==0) {
                IntPtr one=Marshal.AllocHGlobal(72);
                try {
                    if (HidP_GetButtonCaps(kind,one,ref buttons,data)==0x110000 && buttons==1 &&
                        Marshal.ReadByte(one,3)==0 && (Marshal.ReadByte(one,12)==0 ||
                        (vendorByteRange && length==64 && Marshal.ReadInt16(one,0)==unchecked((short)0xFF1C) &&
                        Marshal.ReadByte(one,2)==4 && Marshal.ReadInt16(one,8)==0x92 && Marshal.ReadByte(one,12)==1 &&
                        Marshal.ReadInt16(one,56)==0 && Marshal.ReadInt16(one,58)==255)))
                        return Marshal.ReadByte(one,2).ToString("X2");
                    return "?";
                } finally { Marshal.FreeHGlobal(one); }
            }
            if (buttons!=0 || count==0 || count>256) return "?";
            IntPtr mem=Marshal.AllocHGlobal(72*count);
            try {
                if (HidP_GetValueCaps(kind,mem,ref count,data)!=0x110000) return "?";
                var ids=new SortedSet<string>();
                for(int i=0;i<count;i++) {
                    int offset=72*i;
                    if (Marshal.ReadInt16(mem,offset+18)!=8 || Marshal.ReadInt16(mem,offset+20)!=length-1) return "?";
                    if (!ids.Add(Marshal.ReadByte(mem,offset+2).ToString("X2"))) return "?";
                }
                return String.Join(",",ids);
            } finally { Marshal.FreeHGlobal(mem); }
        }
        internal static Port Inspect(SafeFileHandle h,string path,string id) {
            var mi=Regex.Match(path.Split('#')[1],@"&MI_([0-9A-F]{2})(?:&|$)",RegexOptions.IgnoreCase);
            var p=new Port { Path=path, Id=id, Mi=mi.Success?"MI_"+mi.Groups[1].Value.ToUpperInvariant():"MI_--" };
            Attributes a=new Attributes { Size=Marshal.SizeOf(typeof(Attributes)) };
            IntPtr data;
            p.Error="接口描述不可读";
            if (h.IsInvalid || !HidD_GetAttributes(h,ref a) || String.Format("{0:X4}:{1:X4}",a.Vendor,a.Product)!=id ||
                !HidD_GetPreparsedData(h,out data)) return p;
            try {
                Caps c;
                if (HidP_GetCaps(data,out c)!=0x110000) return p;
                p.Version=a.Version; p.Page=c.Page; p.Usage=c.Usage; p.Input=c.Input; p.Output=c.Output; p.Feature=c.Feature;
                bool vendorByteRange=c.Page==0xFF1C && c.Usage==0x92 &&
                    ((id==JiGe.Battery.Keyboard && (p.Mi=="MI_02" || (p.Mi=="MI_01" && p.Version==0x0102))) ||
                     (id==JiGe.Battery.RainyWired && p.Mi=="MI_01"));
                p.InIds=ReportIds(data,0,c.InValues,c.InButtons,c.Input,vendorByteRange);
                p.OutIds=ReportIds(data,1,c.OutValues,c.OutButtons,c.Output,vendorByteRange);
                if ((id==JiGe.Battery.A7 || id==JiGe.Battery.A7Wired) && p.Page==0xFF01 && p.Usage==1) {
                    ushort count=256;
                    IntPtr values=Marshal.AllocHGlobal(72*count);
                    try {
                        if (HidP_GetValueCaps(2,values,ref count,data)==0x110000) {
                            int matches=0;
                            for(int i=0;i<count;i++) {
                                int offset=i*72;
                                if (Marshal.ReadByte(values,offset+2)!=0x11) continue;
                                matches++;
                                p.A7Feature=Marshal.ReadByte(values,offset+3)==0 &&
                                    Marshal.ReadByte(values,offset+12)==0 &&
                                    Marshal.ReadInt16(values,offset+18)==8 &&
                                    Marshal.ReadInt16(values,offset+20)==20;
                            }
                            p.A7Feature=p.A7Feature && matches==1;
                        }
                    } finally { Marshal.FreeHGlobal(values); }
                }
                p.Error=null;
                return p;
            } finally { HidD_FreePreparsedData(data); }
        }
        static void ScanHid(Snapshot result) {
            Guid guid;
            HidD_GetHidGuid(out guid);
            IntPtr set=SetupDiGetClassDevs(ref guid,null,IntPtr.Zero,18);
            if (set==new IntPtr(-1)) throw new Win32Exception();
            try {
                Info row=new Info { Size=Marshal.SizeOf(typeof(Info)) };
                for (uint i=0; ; i++) {
                    if (!SetupDiEnumDeviceInterfaces(set,IntPtr.Zero,ref guid,i,ref row)) { CheckEnd(); break; }
                    int size;
                    SetupDiGetDeviceInterfaceDetail(set,ref row,IntPtr.Zero,0,out size,IntPtr.Zero);
                    if (size<8 || size>65536) { result.Skipped++; continue; }
                    IntPtr mem=Marshal.AllocHGlobal(size);
                    try {
                        Marshal.WriteInt32(mem,IntPtr.Size==8?8:6);
                        if (!SetupDiGetDeviceInterfaceDetail(set,ref row,mem,size,out size,IntPtr.Zero)) { result.Skipped++; continue; }
                        string path=Marshal.PtrToStringUni(IntPtr.Add(mem,4));
                        string id=Extract(path,true);
                        if (id==null) continue;
                        using (var h=CreateFile(path,0,3,IntPtr.Zero,3,0,IntPtr.Zero))
                            result.Get(id).Ports.Add(Inspect(h,path,id));
                    } finally { Marshal.FreeHGlobal(mem); }
                }
            } finally { SetupDiDestroyDeviceInfoList(set); }
        }
        internal static Snapshot ScanUsbPresence() {
            var snapshot=new Snapshot();
            ScanDevices(snapshot);
            return snapshot;
        }
        internal static Snapshot Scan() {
            Snapshot s=new Snapshot();
            ScanDevices(s);
            ScanHid(s);
            return s;
        }
    }
}

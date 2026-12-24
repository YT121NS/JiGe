using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;

namespace JiGe {
    internal enum OutputRole { Console=0, Multimedia=1 }
    internal sealed class OutputDevice {
        internal readonly string Id, Name;
        internal readonly bool Headphones;
        internal OutputDevice(string id,string name,bool headphones) { Id=id; Name=name; Headphones=headphones; }
    }
    internal sealed class OutputSnapshot {
        internal readonly OutputDevice[] Devices;
        internal readonly string Console, Multimedia;
        internal OutputSnapshot(OutputDevice[] devices,string console,string multimedia) { Devices=devices; Console=console; Multimedia=multimedia; }
        internal bool IsCurrent(string id) { return AudioSwitch.Equal(id,Multimedia??Console); }
        internal bool IsDefault(string id) { return AudioSwitch.Equal(id,Console) && AudioSwitch.Equal(id,Multimedia); }
    }
    internal interface IAudioOutput : IDisposable {
        OutputSnapshot Read();
        void SetDefault(string id,OutputRole role);
    }
    internal static class AudioSwitch {
        internal static bool Equal(string a,string b) { return String.Equals(a,b,StringComparison.OrdinalIgnoreCase); }
        internal static bool Select(IAudioOutput audio,string id) {
            var before=audio.Read();
            if (String.IsNullOrEmpty(id) || !before.Devices.Any(d=>Equal(d.Id,id))) return false;
            if (!Equal(before.Console,id)) audio.SetDefault(id,OutputRole.Console);
            if (!Equal(before.Multimedia,id) && !Equal(audio.Read().Multimedia,id)) audio.SetDefault(id,OutputRole.Multimedia);
            for(int i=0;i<5;i++) {
                if (audio.Read().IsDefault(id)) return true;
                if (i<4) Thread.Sleep(40);
            }
            return false;
        }
    }
    // Only render endpoints (eRender=0) and the console/multimedia roles are used. No capture or communications writes.
    internal sealed class WindowsAudioOutput : IAudioOutput, IAudioEndpointControls {
        static readonly Guid EnumeratorClass=new Guid("BCDE0395-E52F-467C-8E3D-C4579291692E");
        static readonly Guid PolicyClass=new Guid("870AF99C-171D-4F9E-AF0D-E63DF40C2BC9");
        const int NotFound=unchecked((int)0x80070490);
        readonly Enumerator enumerator;
        Policy policy;
        internal WindowsAudioOutput() { enumerator=(Enumerator)Create(EnumeratorClass); }
        static object Create(Guid clsid) { return Activator.CreateInstance(Type.GetTypeFromCLSID(clsid,true)); }
        static void Release(object obj) { if (obj!=null) Marshal.ReleaseComObject(obj); }
        static void Check(int hr) { if(hr<0) Marshal.ThrowExceptionForHR(hr); }
        public OutputSnapshot Read() { return ReadEndpoints(AudioDirection.Playback); }
        public OutputSnapshot ReadEndpoints(AudioDirection direction) {
            if(!AudioEndpointSwitch.Valid(direction)) throw new ArgumentOutOfRangeException("direction");
            Collection collection;
            Check(enumerator.EnumAudioEndpoints((int)direction,1,out collection));
            var results=new List<OutputDevice>();
            try {
                uint count;
                Check(collection.GetCount(out count));
                for(uint i=0;i<count;i++) {
                    Device endpoint;
                    if (collection.Item(i,out endpoint)<0) continue;
                    try {
                        string id;
                        if (endpoint.GetId(out id)<0 || String.IsNullOrEmpty(id)) continue;
                        Store properties;
                        string name=null;
                        int shape=-1;
                        if (endpoint.OpenPropertyStore(0,out properties)>=0) {
                            try {
                                var nameKey=new Key("A45C254E-DF1C-4EFD-8020-67D146A850E0",14);
                                var shapeKey=new Key("1DA5D803-D492-4EDD-8C23-E0C0FFE78ED0",0);
                                Variant value;
                                int hr=properties.GetValue(ref nameKey,out value);
                                try { if (hr>=0 && value.Type==31) name=Marshal.PtrToStringUni(value.Pointer); }
                                finally { PropVariantClear(ref value); }
                                hr=properties.GetValue(ref shapeKey,out value);
                                try { if (hr>=0 && value.Type==19) shape=value.Number; }
                                finally { PropVariantClear(ref value); }
                            } finally { Release(properties); }
                        }
                        if (String.IsNullOrWhiteSpace(name)) name=(direction==AudioDirection.Recording?"录音设备 ":"扬声设备 ")+(i+1);
                        bool phones=shape==3 || shape==5 || name.IndexOf("耳机",StringComparison.Ordinal)>=0 ||
                            name.IndexOf("headset",StringComparison.OrdinalIgnoreCase)>=0 ||
                            name.IndexOf("headphone",StringComparison.OrdinalIgnoreCase)>=0;
                        results.Add(new OutputDevice(id,name,phones));
                    } finally { Release(endpoint); }
                }
            } finally { Release(collection); }
            return new OutputSnapshot(results.ToArray(),ReadDefault(direction,OutputRole.Console),ReadDefault(direction,OutputRole.Multimedia));
        }
        string ReadDefault(AudioDirection direction,OutputRole role) {
            Device endpoint;
            int hr=enumerator.GetDefaultAudioEndpoint((int)direction,(int)role,out endpoint);
            if (hr==NotFound) return null;
            Check(hr);
            try {
                string id; Check(endpoint.GetId(out id)); return id;
            } finally { Release(endpoint); }
        }
        internal void CheckPolicyAvailable() { if(policy==null) policy=(Policy)Create(PolicyClass); }
        public void SetDefault(string id,OutputRole role) {
            if (role!=OutputRole.Console && role!=OutputRole.Multimedia) throw new ArgumentOutOfRangeException("role");
            CheckPolicyAvailable();
            Check(policy.SetDefaultEndpoint(id,(int)role));
        }
        public void SetEndpointDefault(AudioDirection direction,string id,OutputRole role) {
            if(!AudioEndpointSwitch.Valid(direction) || (role!=OutputRole.Console && role!=OutputRole.Multimedia))
                throw new ArgumentOutOfRangeException();
            if(String.IsNullOrEmpty(id) || !ReadEndpoints(direction).Devices.Any(x=>AudioSwitch.Equal(x.Id,id)))
                throw new InvalidOperationException("设备已断开，未切换默认设备。");
            CheckPolicyAvailable();
            Check(policy.SetDefaultEndpoint(id,(int)role));
        }
        Device CurrentEndpoint(AudioDirection direction,string expectedId) {
            if(!AudioEndpointSwitch.Valid(direction) || String.IsNullOrEmpty(expectedId)) return null;
            Device device;
            int hr=enumerator.GetDefaultAudioEndpoint((int)direction,(int)OutputRole.Multimedia,out device);
            if(hr==NotFound) hr=enumerator.GetDefaultAudioEndpoint((int)direction,(int)OutputRole.Console,out device);
            if(hr==NotFound) return null;
            Check(hr);
            string actual;
            if(device.GetId(out actual)>=0 && AudioSwitch.Equal(actual,expectedId)) return device;
            Release(device); return null;
        }
        static readonly Guid VolumeId=new Guid("5CDF2C82-841E-4546-9722-0CF74078229A");
        static readonly Guid MeterId=new Guid("C02216F6-8C67-4B5B-9D00-D008E73E0064");
        static int Percent(float value) { return Single.IsNaN(value) || Single.IsInfinity(value)?-1:Math.Min(100,Math.Max(0,(int)Math.Round(value*100))); }
        public EndpointLevel ReadCurrentLevel(AudioDirection direction,string expectedId,bool renderMeter) {
            Device device=CurrentEndpoint(direction,expectedId);
            if(device==null) return null;
            object raw=null,meter=null;
            try {
                Guid volId=VolumeId;
                Check(device.Activate(ref volId,23,IntPtr.Zero,out raw));
                var volume=(EndpointVolume)raw;
                float level; bool muted;
                Check(volume.GetMasterVolumeLevelScalar(out level));
                Check(volume.GetMute(out muted));
                int peak=-1;
                if(renderMeter && !muted) {
                    Guid meterId=MeterId;
                    if(device.Activate(ref meterId,23,IntPtr.Zero,out meter)>=0) {
                        float sample;
                        var source=meter as EndpointMeter;
                        if(source!=null && source.GetPeakValue(out sample)>=0) peak=Percent(sample);
                    }
                }
                return new EndpointLevel(Percent(level),muted,peak);
            } finally { Release(meter); Release(raw); Release(device); }
        }
        public bool SetCurrentLevel(AudioDirection direction,string expectedId,int? value,bool? muted) {
            if((!value.HasValue && !muted.HasValue) || (value.HasValue && (value.Value<0 || value.Value>100))) return false;
            Device device=CurrentEndpoint(direction,expectedId);
            if(device==null) return false;
            object raw=null;
            try {
                Guid volId=VolumeId;
                Check(device.Activate(ref volId,23,IntPtr.Zero,out raw));
                var volume=(EndpointVolume)raw;
                // Only the explicit change is applied; opening the panel never writes.
                if(value.HasValue) Check(volume.SetMasterVolumeLevelScalar(value.Value/100f,IntPtr.Zero));
                if(muted.HasValue) Check(volume.SetMute(muted.Value,IntPtr.Zero));
                float read; bool confirmedMute;
                Check(volume.GetMasterVolumeLevelScalar(out read));
                Check(volume.GetMute(out confirmedMute));
                var stillCurrent=CurrentEndpoint(direction,expectedId);
                if(stillCurrent==null) return false;
                Release(stillCurrent);
                return (!value.HasValue || (Percent(read)>=0 && Math.Abs(Percent(read)-value.Value)<=1)) &&
                    (!muted.HasValue || confirmedMute==muted.Value);
            } finally { Release(raw); Release(device); }
        }
        public void Dispose() { Release(policy); Release(enumerator); }

        [DllImport("ole32.dll")] static extern int PropVariantClear(ref Variant value);
        [StructLayout(LayoutKind.Sequential)]
        struct Key {
            public Guid Format; public uint Id;
            internal Key(string format,uint id) { Format=new Guid(format); Id=id; }
        }
        [StructLayout(LayoutKind.Explicit,Size=24)]
        struct Variant {
            [FieldOffset(0)] public ushort Type;
            [FieldOffset(8)] public IntPtr Pointer;
            [FieldOffset(8)] public int Number;
        }
        [ComImport,Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface Enumerator {
            [PreserveSig] int EnumAudioEndpoints(int flow,uint states,out Collection devices);
            [PreserveSig] int GetDefaultAudioEndpoint(int flow,int role,out Device device);
        }
        [ComImport,Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface Collection {
            [PreserveSig] int GetCount(out uint count);
            [PreserveSig] int Item(uint index,out Device device);
        }
        [ComImport,Guid("D666063F-1587-4E43-81F1-B948E807363F"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface Device {
            [PreserveSig] int Activate(ref Guid iid,uint context,IntPtr parameters,
                [MarshalAs(UnmanagedType.IUnknown)] out object instance);
            [PreserveSig] int OpenPropertyStore(uint mode,out Store store);
            [PreserveSig] int GetId([MarshalAs(UnmanagedType.LPWStr)] out string id);
        }
        // endpointvolume.h: keep all slots preceding the called methods in SDK order.
        [ComImport,Guid("5CDF2C82-841E-4546-9722-0CF74078229A"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface EndpointVolume {
            void Register(); void Unregister(); void ChannelCount(); void SetMasterDb();
            [PreserveSig] int SetMasterVolumeLevelScalar(float level,IntPtr context);
            void GetMasterDb();
            [PreserveSig] int GetMasterVolumeLevelScalar(out float level);
            void SetChannelDb(); void SetChannelScalar(); void GetChannelDb(); void GetChannelScalar();
            [PreserveSig] int SetMute([MarshalAs(UnmanagedType.Bool)] bool muted,IntPtr context);
            [PreserveSig] int GetMute([MarshalAs(UnmanagedType.Bool)] out bool muted);
        }
        [ComImport,Guid("C02216F6-8C67-4B5B-9D00-D008E73E0064"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface EndpointMeter {
            [PreserveSig] int GetPeakValue(out float peak);
        }
        [ComImport,Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface Store {
            void ReservedCount();
            void ReservedAt();
            [PreserveSig] int GetValue(ref Key key,out Variant value);
        }
        // The slots that precede the policy method are deliberately never invoked.
        [ComImport,Guid("F8679F50-850A-41CF-9C72-430F290290C8"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface Policy {
            void Slot0(); void Slot1(); void Slot2(); void Slot3(); void Slot4();
            void Slot5(); void Slot6(); void Slot7(); void Slot8(); void Slot9();
            [PreserveSig] int SetDefaultEndpoint([MarshalAs(UnmanagedType.LPWStr)] string id,int role);
        }
    }
}





using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace JiGe {
    internal sealed class HidNotifications : NativeWindow, IDisposable {
        [StructLayout(LayoutKind.Sequential)]
        struct Registration {
            public ushort Page, Usage;
            public int Flags;
            public IntPtr Window;
        }
        [DllImport("user32.dll",SetLastError=true)]
        static extern bool RegisterRawInputDevices(Registration[] devices,uint count,uint size);
        [DllImport("user32.dll")]
        static extern uint GetRawInputData(IntPtr input,uint command,IntPtr data,ref uint size,uint header);
        [DllImport("user32.dll",CharSet=CharSet.Unicode)]
        static extern uint GetRawInputDeviceInfo(IntPtr device,uint command,StringBuilder data,ref uint size);

        readonly Registration[] registrations;
        readonly Action<string,byte[]> received;
        readonly Action mouseActivity;
        bool f1Registered;
        string f1Receiver;
        readonly Dictionary<IntPtr,string> paths=new Dictionary<IntPtr,string>();
        readonly IntPtr buffer=Marshal.AllocHGlobal(4096);
        internal bool Registered { get; private set; }

        internal HidNotifications(Action<string,byte[]> callback,Action f1Activity=null) {
            received=callback;
            mouseActivity=f1Activity;
            CreateHandle(new CreateParams { Caption="JiGe HID notifications" });
            registrations=new[] {
                For(0xFF00,1),For(0xFF00,2),For(0xFF01,1),For(0xFF02,2)
            };
            Registered=RegisterRawInputDevices(registrations,(uint)registrations.Length,
                (uint)Marshal.SizeOf(typeof(Registration)));
        }
        Registration For(ushort page,ushort usage) {
            return new Registration { Page=page,Usage=usage,Flags=0x2100,Window=Handle };
        }
        internal bool SetF1Activity(string receiver) {
            bool enabled=!String.IsNullOrEmpty(receiver);
            f1Receiver=receiver;
            if (mouseActivity==null || enabled==f1Registered) return f1Registered;
            var mouse=For(1,2);
            if (!enabled) { mouse.Flags=1; mouse.Window=IntPtr.Zero; }
            if (RegisterRawInputDevices(new[]{mouse},1,(uint)Marshal.SizeOf(typeof(Registration))))
                f1Registered=enabled;
            return f1Registered;
        }
        protected override void WndProc(ref Message message) {
            if (message.Msg==0x00FE) paths.Remove(message.LParam);
            if (message.Msg==0x00FF) Receive(message.LParam);
            base.WndProc(ref message);
        }
        void Receive(IntPtr input) {
            int header=8+2*IntPtr.Size;
            uint headerSize=(uint)header;
            uint headerBytes=GetRawInputData(input,0x10000005,buffer,ref headerSize,(uint)header);
            if (headerBytes==UInt32.MaxValue || headerBytes<header) return;
            int type=Marshal.ReadInt32(buffer);
            if (type!=2 && (type!=0 || !f1Registered)) return;
            var device=Marshal.ReadIntPtr(buffer,8);
            string path;
            if (!paths.TryGetValue(device,out path)) {
                uint chars=0;
                if (GetRawInputDeviceInfo(device,0x20000007,null,ref chars)==UInt32.MaxValue || chars==0 || chars>2048) return;
                var name=new StringBuilder((int)chars);
                if (GetRawInputDeviceInfo(device,0x20000007,name,ref chars)==UInt32.MaxValue) return;
                path=name.ToString();
                paths[device]=path;
            }
            if (type==0) {
                // Header only: no mouse coordinates, buttons, or other input data.
                if (WindowsProbe.Extract(path,true)==f1Receiver) mouseActivity();
                return;
            }
            uint capacity=4096;
            uint bytes=GetRawInputData(input,0x10000003,buffer,ref capacity,(uint)header);
            if (bytes==UInt32.MaxValue || bytes<header+8) return;
            int length=Marshal.ReadInt32(buffer,header), count=Marshal.ReadInt32(buffer,header+4);
            if (length<=0 || count<=0 || count>(bytes-header-8)/length) return;
            for(int i=0;i<count;i++) {
                var report=new byte[length];
                Marshal.Copy(IntPtr.Add(buffer,header+8+i*length),report,0,length);
                received(path,report);
            }
        }
        public void Dispose() {
            SetF1Activity(null);
            if (Registered) {
                for(int i=0;i<registrations.Length;i++) {
                    registrations[i].Flags=1;
                    registrations[i].Window=IntPtr.Zero;
                }
                RegisterRawInputDevices(registrations,(uint)registrations.Length,
                    (uint)Marshal.SizeOf(typeof(Registration)));
                Registered=false;
            }
            DestroyHandle();
            Marshal.FreeHGlobal(buffer);
        }
    }
}

using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace JiGe {
    internal sealed class DockDib : IDisposable {
        [StructLayout(LayoutKind.Sequential)] struct Header {
            public uint Size; public int Width,Height; public ushort Planes,Bits;
            public uint Compression,SizeImage; public int X,Y;public uint Used,Important;
        }
        [StructLayout(LayoutKind.Sequential)] struct Blend {public byte Op,Flags,Opacity,Format;}
        [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr h);
        [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr h);
        [DllImport("gdi32.dll")] static extern IntPtr CreateDIBSection(IntPtr dc,ref Header info,uint colors,out IntPtr bits,IntPtr section,uint offset);
        [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr h,IntPtr item);
        [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr h);
        [DllImport("user32.dll",SetLastError=true)] static extern bool UpdateLayeredWindow(IntPtr win,IntPtr screen,ref Point pos,ref Size size,IntPtr paint,ref Point src,uint key,ref Blend blend,uint flags);
        IntPtr dc,hbmp,old;Bitmap buffer;
        internal int Allocations { get; private set; }
        internal Bitmap Ensure(int w,int h) {
            if(buffer!=null && buffer.Width>=w && buffer.Height>=h)return buffer;
            int cw=Math.Max(w,buffer==null?0:buffer.Width),ch=Math.Max(h,buffer==null?0:buffer.Height);
            Dispose();
            cw=Math.Max(64,(cw+63)/64*64);ch=Math.Max(64,(ch+63)/64*64);
            var bi=new Header{Size=(uint)Marshal.SizeOf(typeof(Header)),Width=cw,Height=-ch,Planes=1,Bits=32};
            dc=CreateCompatibleDC(IntPtr.Zero);
            if(dc==IntPtr.Zero)throw new System.ComponentModel.Win32Exception();
            IntPtr pixels;hbmp=CreateDIBSection(dc,ref bi,0,out pixels,IntPtr.Zero,0);
            if(hbmp==IntPtr.Zero || pixels==IntPtr.Zero){Dispose();throw new System.ComponentModel.Win32Exception();}
            old=SelectObject(dc,hbmp);
            if(old==IntPtr.Zero || old==new IntPtr(-1)){Dispose();throw new System.ComponentModel.Win32Exception();}
            buffer=new Bitmap(cw,ch,cw*4,PixelFormat.Format32bppPArgb,pixels);
            Allocations++;return buffer;
        }
        internal bool Present(IntPtr win,Rectangle frame,bool remember=false,byte opacity=255) {
            if(dc==IntPtr.Zero)return false;
            var loc=frame.Location;var size=frame.Size;var origin=Point.Empty;var blend=new Blend{Opacity=opacity,Format=1};
            bool ok=UpdateLayeredWindow(win,IntPtr.Zero,ref loc,ref size,dc,ref origin,0,ref blend,2);
            if(ok&&remember&&buffer!=null)GlassSourceCapture.Remember(win,buffer,opacity,frame.Size);return ok;
        }
        public void Dispose() {
            if(buffer!=null){buffer.Dispose();buffer=null;}
            if(dc!=IntPtr.Zero&&old!=IntPtr.Zero&&old!=new IntPtr(-1))SelectObject(dc,old);
            if(hbmp!=IntPtr.Zero)DeleteObject(hbmp);
            if(dc!=IntPtr.Zero)DeleteDC(dc);
            dc=hbmp=old=IntPtr.Zero;
        }
    }
    internal sealed class DockFramePump : IDisposable {
        [DllImport("winmm.dll")] static extern uint timeBeginPeriod(uint period);
        [DllImport("winmm.dll")] static extern uint timeEndPeriod(uint period);
        [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)] static extern IntPtr CreateWaitableTimerEx(IntPtr attr,string name,uint flags,uint access);
        [DllImport("kernel32.dll",SetLastError=true)] static extern bool SetWaitableTimer(IntPtr timer,ref long due,int ms,IntPtr completion,IntPtr args,bool resume);
        readonly Control owner;
        readonly Action frame;
        System.Threading.Timer fallback;
        Run live;
        int pending,epoch;
        bool resolution;
        sealed class Run {
            internal readonly EventWaitHandle Tick,Stop=new EventWaitHandle(false,EventResetMode.ManualReset);
            internal Run(IntPtr timer) {
                Tick=new EventWaitHandle(false,EventResetMode.AutoReset);
                Tick.SafeWaitHandle=new Microsoft.Win32.SafeHandles.SafeWaitHandle(timer,true);
            }
        }
        internal bool Active {get{return live!=null||fallback!=null;}}
        internal DockFramePump(Control owner,Action frame){this.owner=owner;this.frame=frame;}
        void Post(int key) {
            if(key!=Volatile.Read(ref epoch) || Interlocked.Exchange(ref pending,1)!=0)return;
            try {
                owner.BeginInvoke(new Action(delegate {
                    try {if(key==Volatile.Read(ref epoch)&&!owner.IsDisposed)frame();}
                    finally{Interlocked.Exchange(ref pending,0);}
                }));
            } catch(InvalidOperationException) {Interlocked.Exchange(ref pending,0);}
        }
        internal void Start() {
            if(Active || owner.IsDisposed || !owner.IsHandleCreated)return;
            int key=Interlocked.Increment(ref epoch);
            IntPtr timer=IntPtr.Zero;
            try {timer=CreateWaitableTimerEx(IntPtr.Zero,null,2,0x00100002);}
            catch(EntryPointNotFoundException){}
            if(timer!=IntPtr.Zero) {
                var run=new Run(timer);
                long due=-1;
                if(SetWaitableTimer(timer,ref due,16,IntPtr.Zero,IntPtr.Zero,false)) {
                    live=run;
                    var worker=new Thread(delegate() {
                        try {
                            var waits=new WaitHandle[]{run.Stop,run.Tick};
                            while(WaitHandle.WaitAny(waits)==1)Post(key);
                        } finally {run.Tick.Dispose();run.Stop.Dispose();}
                    }){ IsBackground=true,Name="JiGe dock frame clock" };
                    worker.Start();return;
                }
                run.Tick.Dispose();run.Stop.Dispose();
            }
            resolution=timeBeginPeriod(1)==0;
            fallback=new System.Threading.Timer(delegate{Post(key);},null,0,16);
        }
        internal void Stop() {
            Interlocked.Increment(ref epoch);
            var run=live;live=null;
            if(run!=null)run.Stop.Set();
            if(fallback!=null){fallback.Dispose();fallback=null;}
            if(resolution){timeEndPeriod(1);resolution=false;}
        }
        public void Dispose(){Stop();}
    }

}
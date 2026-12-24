using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace JiGe {
    // Captures ONLY the target mini panel rectangle, with our own panel and widget
    // temporarily excluded from capture, not from the visible desktop. Never persists pixels.
    internal static class MiniBackdropCapture {
        [StructLayout(LayoutKind.Sequential)] struct NativeRect {internal int L,T,R,B;}
        [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr hwnd,out NativeRect rect);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr hwnd);
        [DllImport("user32.dll")] static extern bool GetWindowDisplayAffinity(IntPtr hwnd,out uint affinity);
        [DllImport("user32.dll")] static extern bool SetWindowDisplayAffinity(IntPtr hwnd,uint affinity);
        [DllImport("user32.dll")] static extern IntPtr SetThreadDpiAwarenessContext(IntPtr context);
        [DllImport("user32.dll")] static extern int GetSystemMetrics(int index);
        [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr hwnd);
        [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr hwnd,IntPtr dc);
        [DllImport("gdi32.dll")] static extern bool BitBlt(IntPtr dst,int x,int y,int w,int h,IntPtr src,int sx,int sy,uint op);
        [DllImport("dwmapi.dll")] static extern int DwmFlush();
        static bool Exclude(IntPtr window, out uint original,out bool changed){
            original=0;changed=false;if(window==IntPtr.Zero||!IsWindowVisible(window))return true;
            if(!GetWindowDisplayAffinity(window,out original))return false;
            if(original==0x11)return true;
            if(!SetWindowDisplayAffinity(window,0x11))return false;
            changed=true;uint actual;return GetWindowDisplayAffinity(window,out actual)&&actual==0x11;
        }
        internal static Bitmap Capture(IntPtr panel,IntPtr widget,out Rectangle physicalBounds) {
            physicalBounds=Rectangle.Empty;IntPtr prior=IntPtr.Zero;uint panelAffinity=0,widgetAffinity=0;bool panelChanged=false,widgetChanged=false;
            try {
                try{prior=SetThreadDpiAwarenessContext(new IntPtr(-4));}catch(EntryPointNotFoundException){}
                NativeRect rect;if(panel==IntPtr.Zero||!GetWindowRect(panel,out rect))return null;
                var bounds=Rectangle.FromLTRB(rect.L,rect.T,rect.R,rect.B);
                var desktop=new Rectangle(GetSystemMetrics(76),GetSystemMetrics(77),GetSystemMetrics(78),GetSystemMetrics(79));
                if(bounds.Width<2||bounds.Height<2||(long)bounds.Width*bounds.Height>2000000||!desktop.Contains(bounds))return null;
                if(!Exclude(panel,out panelAffinity,out panelChanged)||!Exclude(widget,out widgetAffinity,out widgetChanged))return null;
                if(DwmFlush()!=0)return null;
                using(var full=new Bitmap(bounds.Width,bounds.Height,PixelFormat.Format32bppRgb)){
                    using(var g=Graphics.FromImage(full)){
                        var src=GetDC(IntPtr.Zero);if(src==IntPtr.Zero)return null;var dst=g.GetHdc();
                        try{if(!BitBlt(dst,0,0,bounds.Width,bounds.Height,src,bounds.X,bounds.Y,0x40cc0020))return null;}
                        finally{g.ReleaseHdc(dst);ReleaseDC(IntPtr.Zero,src);}
                    }
                    NativeRect after;if(!GetWindowRect(panel,out after)||Rectangle.FromLTRB(after.L,after.T,after.R,after.B)!=bounds)return null;
                    int w=Math.Min(280,bounds.Width),h=Math.Min(280,bounds.Height);var reduced=new Bitmap(w,h,PixelFormat.Format32bppArgb);
                    using(var g=Graphics.FromImage(reduced)){g.InterpolationMode=InterpolationMode.HighQualityBicubic;g.DrawImage(full,new Rectangle(0,0,w,h));}
                    physicalBounds=bounds;return reduced;
                }
            } catch(ArgumentException) {return null;} catch(ExternalException){return null;} catch(EntryPointNotFoundException){return null;}
            finally {
                if(widgetChanged)SetWindowDisplayAffinity(widget,widgetAffinity);
                if(panelChanged)SetWindowDisplayAffinity(panel,panelAffinity);
                if(prior!=IntPtr.Zero)try{SetThreadDpiAwarenessContext(prior);}catch(EntryPointNotFoundException){}
            }
        }
        // Borderless control window uses physical coordinates even on a secondary DPI monitor.
        internal static bool TryPhysicalWindowBounds(IntPtr window,out Rectangle bounds){
            bounds=Rectangle.Empty;IntPtr prior=IntPtr.Zero;
            try{try{prior=SetThreadDpiAwarenessContext(new IntPtr(-4));}catch(EntryPointNotFoundException){}
                NativeRect rect;if(!GetWindowRect(window,out rect))return false;
                bounds=Rectangle.FromLTRB(rect.L,rect.T,rect.R,rect.B);return bounds.Width>1&&bounds.Height>1;
            }finally{if(prior!=IntPtr.Zero)try{SetThreadDpiAwarenessContext(prior);}catch(EntryPointNotFoundException){}}
        }
        // A navigation-only absolute desktop sample with a small translation margin.
        // The main panel is excluded only from capture, never hidden from the display.
        // It deliberately does not sample the full maximized window (which exceeds
        // the original 2M-pixel mini-panel guard at ordinary 1080p).
        internal static Rectangle NavigationCaptureBounds(Rectangle rail,Rectangle desktop){var r=rail;r.Inflate(Math.Min(220,Math.Max(80,rail.Width)),160);r.Intersect(desktop);if((long)r.Width*r.Height>2000000)r=Rectangle.Intersect(rail,desktop);return r;}
        internal static Bitmap CaptureNavigation(IntPtr panel,Rectangle rail,out Rectangle physicalBounds){
            physicalBounds=Rectangle.Empty;IntPtr prior=IntPtr.Zero;uint original=0;bool changed=false;
            try{
                try{prior=SetThreadDpiAwarenessContext(new IntPtr(-4));}catch(EntryPointNotFoundException){}
                var desktop=new Rectangle(GetSystemMetrics(76),GetSystemMetrics(77),GetSystemMetrics(78),GetSystemMetrics(79));
                var bounds=NavigationCaptureBounds(rail,desktop);
                if(bounds.Width<2||bounds.Height<2||(long)bounds.Width*bounds.Height>2000000||!IsWindowVisible(panel))return null;
                if(!Exclude(panel,out original,out changed)||DwmFlush()!=0)return null;
                using(var full=new Bitmap(bounds.Width,bounds.Height,PixelFormat.Format32bppRgb)){
                    using(var g=Graphics.FromImage(full)){var src=GetDC(IntPtr.Zero);if(src==IntPtr.Zero)return null;var dst=g.GetHdc();
                        try{if(!BitBlt(dst,0,0,bounds.Width,bounds.Height,src,bounds.X,bounds.Y,0x40cc0020))return null;}
                        finally{g.ReleaseHdc(dst);ReleaseDC(IntPtr.Zero,src);}
                    }
                    float zoom=Math.Min(1,Math.Min(580f/bounds.Width,680f/bounds.Height));
                    var reduced=new Bitmap(Math.Max(2,(int)Math.Round(bounds.Width*zoom)),Math.Max(2,(int)Math.Round(bounds.Height*zoom)),PixelFormat.Format32bppArgb);
                    using(var g=Graphics.FromImage(reduced)){g.InterpolationMode=InterpolationMode.HighQualityBicubic;g.DrawImage(full,new Rectangle(0,0,reduced.Width,reduced.Height));}
                    physicalBounds=bounds;return reduced;
                }
            }catch(ArgumentException){return null;}catch(ExternalException){return null;}catch(EntryPointNotFoundException){return null;}
            finally{if(changed)SetWindowDisplayAffinity(panel,original);if(prior!=IntPtr.Zero)try{SetThreadDpiAwarenessContext(prior);}catch(EntryPointNotFoundException){}}
        }
        internal static long Fingerprint(Bitmap b){
            unchecked{long hash=1469598103934665603L;for(int y=0;y<b.Height;y+=4)for(int x=0;x<b.Width;x+=4){hash^=b.GetPixel(x,y).ToArgb();hash*=1099511628211L;}return hash;}
        }
    }
}
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace JiGe {
    // Sample only while opening. Never change capture visibility on a live window.
    internal static class MiniBackdropCapture {
        [StructLayout(LayoutKind.Sequential)] struct NativeRect {internal int L,T,R,B;}
        [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr hwnd,out NativeRect rect);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr hwnd);
        [DllImport("user32.dll")] static extern IntPtr SetThreadDpiAwarenessContext(IntPtr context);
        [DllImport("user32.dll")] static extern int GetSystemMetrics(int index);
        // Called on the UI thread for hosted and standalone panels. Resolve
        // physical bounds rather than applying a second layout/DPI transform.
        static Bitmap Sample(Rectangle bounds,Size reduced,IntPtr owner=default(IntPtr)){
            Rectangle skip=Rectangle.Empty;
            if(owner!=IntPtr.Zero&&IsWindowVisible(owner)){
                if(!TryPhysicalWindowBounds(owner,out skip))return null;
                skip.Inflate(2,2);
            }else foreach(System.Windows.Forms.Form f in System.Windows.Forms.Application.OpenForms){
                if(!(f is Widget)||!f.IsHandleCreated||!f.Visible)continue;
                if(!TryPhysicalWindowBounds(f.Handle,out skip))return null;
                skip.Inflate(2,2);
                break;
            }
            return GlassSourceCapture.CaptureArea(bounds,skip,reduced,true);
        }
        internal static Bitmap Capture(IntPtr panel,IntPtr owner,out Rectangle physicalBounds){
            physicalBounds=Rectangle.Empty;
            Rectangle bounds,after;
            if(!TryPhysicalWindowBounds(panel,out bounds))return null;
            var sample=Sample(bounds,new Size(Math.Min(280,bounds.Width),Math.Min(280,bounds.Height)),owner);
            if(sample==null)return null;
            if(!TryPhysicalWindowBounds(panel,out after)||after!=bounds){sample.Dispose();return null;}
            physicalBounds=bounds;return sample;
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
        internal static Rectangle NavigationCaptureBounds(Rectangle rail,Rectangle desktop){var r=rail;r.Inflate(Math.Min(220,Math.Max(80,rail.Width)),160);r.Intersect(desktop);if((long)r.Width*r.Height>2000000)r=Rectangle.Intersect(rail,desktop);return r;}
        internal static Bitmap CaptureNavigation(IntPtr panel,Rectangle rail,out Rectangle physicalBounds){
            physicalBounds=Rectangle.Empty;IntPtr prior=IntPtr.Zero;
            try{
                try{prior=SetThreadDpiAwarenessContext(new IntPtr(-4));}catch(EntryPointNotFoundException){}
                var desktop=new Rectangle(GetSystemMetrics(76),GetSystemMetrics(77),GetSystemMetrics(78),GetSystemMetrics(79));
                var bounds=NavigationCaptureBounds(rail,desktop);
                if(bounds.Width<2||bounds.Height<2||(long)bounds.Width*bounds.Height>2000000||IsWindowVisible(panel))return null;
                float zoom=Math.Min(1,Math.Min(580f/bounds.Width,680f/bounds.Height));
                var sample=Sample(bounds,new Size(Math.Max(2,(int)Math.Round(bounds.Width*zoom)),Math.Max(2,(int)Math.Round(bounds.Height*zoom))));
                if(sample!=null)physicalBounds=bounds;
                return sample;
            }catch(ArgumentException){return null;}catch(ExternalException){return null;}catch(EntryPointNotFoundException){return null;}
            finally{if(prior!=IntPtr.Zero)try{SetThreadDpiAwarenessContext(prior);}catch(EntryPointNotFoundException){}}
        }
        internal static long Fingerprint(Bitmap b){
            unchecked{long hash=1469598103934665603L;for(int y=0;y<b.Height;y+=4)for(int x=0;x<b.Width;x+=4){hash^=b.GetPixel(x,y).ToArgb();hash*=1099511628211L;}return hash;}
        }
    }
}
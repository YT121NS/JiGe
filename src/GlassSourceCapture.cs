using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace JiGe {
    // Only the registered widget HWND is tracked. No window hiding, external window
    // capture, global snapshots or screen persistence. Reverse its known source-over
    // layer from the exact local CAPTUREBLT result before the scene reaches optics.
    internal sealed class GlassSourceCapture : IDisposable {
        static readonly Dictionary<IntPtr,GlassSourceCapture> owners=new Dictionary<IntPtr,GlassSourceCapture>();
        IntPtr owner;
        int width,height;
        byte opacity;
        int[] source,previousSource,screenPixels,plainPixels,scaledSource,dist;
        int previousWidth,previousHeight; byte previousOpacity; DateTime presentAt,previousAt;
        byte[] valid;
        bool hasSource;
        [StructLayout(LayoutKind.Sequential)] struct NativeRect {public int L,T,R,B;}
        [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr hwnd);
        [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr hwnd,IntPtr dc);
        [DllImport("gdi32.dll")] static extern bool BitBlt(IntPtr dst,int x,int y,int w,int h,IntPtr src,int sx,int sy,uint op);
        [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr hwnd,uint command);
        [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr hwnd,out NativeRect rect);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr hwnd);
        [DllImport("user32.dll")] static extern bool IsIconic(IntPtr hwnd);
        [DllImport("user32.dll",EntryPoint="GetWindowLongW")] static extern int GetWindowLong(IntPtr hwnd,int index);
        [DllImport("user32.dll")] static extern int GetSystemMetrics(int index);
        [DllImport("user32.dll")] static extern IntPtr SetThreadDpiAwarenessContext(IntPtr context);
        [DllImport("dwmapi.dll")] static extern int DwmFlush();
        [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr hwnd,int attr,out int value,int size);
        internal void Attach(IntPtr hwnd,bool enabled){
            if(!enabled)hwnd=IntPtr.Zero;
            if(hwnd==owner)return;
            if(owner!=IntPtr.Zero)owners.Remove(owner);
            owner=hwnd;hasSource=false;source=null;previousSource=null;presentAt=previousAt=DateTime.MinValue;previousWidth=previousHeight=0;screenPixels=null;plainPixels=null;scaledSource=null;dist=null;valid=null;width=height=0;
            if(owner!=IntPtr.Zero)owners[owner]=this;
        }
        internal static void Remember(IntPtr hwnd,Bitmap bitmap,byte alpha,Size viewSize=default(Size)){
            GlassSourceCapture capture;
            if(!owners.TryGetValue(hwnd,out capture))return;
            bool oldValid=capture.hasSource;capture.hasSource=false;
            int w=viewSize.IsEmpty?bitmap.Width:Math.Min(bitmap.Width,viewSize.Width),h=viewSize.IsEmpty?bitmap.Height:Math.Min(bitmap.Height,viewSize.Height),n=w*h;
            if(n<=0||n>2000000)return;
            try {
                // Retain only the immediately preceding actual layer for a short,
                // independently verified DWM handoff; reuse both buffers.
                var spare=capture.previousSource;capture.previousSource=oldValid?capture.source:null;
                capture.previousWidth=capture.width;capture.previousHeight=capture.height;capture.previousOpacity=capture.opacity;capture.previousAt=oldValid?capture.presentAt:DateTime.MinValue;
                capture.source=spare!=null&&spare.Length>=n?spare:new int[n];
                var bits=bitmap.LockBits(new Rectangle(0,0,w,h),ImageLockMode.ReadOnly,PixelFormat.Format32bppPArgb);
                try{for(int y=0;y<h;y++)Marshal.Copy(IntPtr.Add(bits.Scan0,y*bits.Stride),capture.source,y*w,w);}
                finally{bitmap.UnlockBits(bits);}
                capture.width=w;capture.height=h;capture.opacity=alpha;capture.presentAt=DateTime.UtcNow;capture.hasSource=true;
            } catch(ArgumentException){} catch(ExternalException){}
        }
        bool OwnerRect(out Rectangle bounds){
            bounds=Rectangle.Empty;
            NativeRect rect;
            if(owner==IntPtr.Zero||!IsWindowVisible(owner)||IsIconic(owner)||!GetWindowRect(owner,out rect))return false;
            bounds=Rectangle.FromLTRB(rect.L,rect.T,rect.R,rect.B);
            return bounds.Width>0&&bounds.Height>0;
        }
        bool Unoccluded(Rectangle bounds) {
            Rectangle actual;
            if(!OwnerRect(out actual)||actual!=bounds)return false;
            int count=0;
            // Layered helper windows frequently cover large rectangles but
            // draw no pixels here; verify the screen against our own layer.
            for(IntPtr h=GetWindow(owner,3);h!=IntPtr.Zero;h=GetWindow(h,3)){
                if(++count>512)return false;
                if(!IsWindowVisible(h)||IsIconic(h))continue;
                int cloaked;if(DwmGetWindowAttribute(h,14,out cloaked,4)==0&&cloaked!=0)continue;
                int ex=GetWindowLong(h,-20);
                if((ex&(0x80000|0x20))!=0)continue;
                NativeRect above;
                if(GetWindowRect(h,out above)&&Rectangle.FromLTRB(above.L,above.T,above.R,above.B).IntersectsWith(bounds))return false;
            }
            return true;
        }
        static IntPtr PhysicalDpi(){
            try{return SetThreadDpiAwarenessContext(new IntPtr(-4));}
            catch(EntryPointNotFoundException){return IntPtr.Zero;}
        }
        static void RestoreDpi(IntPtr previous){
            if(previous!=IntPtr.Zero)try{SetThreadDpiAwarenessContext(previous);}catch(EntryPointNotFoundException){}
        }
        // UpdateLayeredWindow bitmap size and DWM physical size may differ
        // across DPI monitors. Do not scale a transient incompatible layout.
        internal static bool CompatibleSize(int w,int h,int pw,int ph){
            if(w<=0||h<=0||pw<=0||ph<=0)return false;
            double sx=(double)pw/w,sy=(double)ph/h;
            return sx>=.45&&sx<=2.75&&sy>=.45&&sy<=2.75&&Math.Abs(sx-sy)<.035*Math.Max(sx,sy)+.02;
        }
        static int LerpArgb(int a,int b,int c,int d,double x,double y){
            int p=0;
            for(int s=0;s<=24;s+=8){
                double l=((a>>s)&255)*(1-x)+((b>>s)&255)*x;
                double r=((c>>s)&255)*(1-x)+((d>>s)&255)*x;
                p|=((int)(l*(1-y)+r*y+.5))<<s;
            }
            return p;
        }
        int[] LayerFor(int w,int h){
            if(w==width&&h==height)return source;
            int n=w*h;if(scaledSource==null||scaledSource.Length<n)scaledSource=new int[n];
            for(int y=0;y<h;y++)for(int x=0;x<w;x++){
                double fx=Math.Max(0,Math.Min(width-1,(x+.5)*width/w-.5)),fy=Math.Max(0,Math.Min(height-1,(y+.5)*height/h-.5));
                int ix=(int)fx,iy=(int)fy,rx=Math.Min(ix+1,width-1),dy=Math.Min(iy+1,height-1);
                scaledSource[y*w+x]=LerpArgb(source[iy*width+ix],source[iy*width+rx],source[dy*width+ix],source[dy*width+rx],fx-ix,fy-iy);
            }
            return scaledSource;
        }
        static bool ReadPixels(Bitmap full,IntPtr dc,Rectangle bounds,uint op,int[] pixels){
            using(var g=Graphics.FromImage(full)){
                var dst=g.GetHdc();
                try{if(!BitBlt(dst,0,0,bounds.Width,bounds.Height,dc,bounds.X,bounds.Y,op))return false;}
                finally{g.ReleaseHdc(dst);}
            }
            var bits=full.LockBits(new Rectangle(0,0,full.Width,full.Height),ImageLockMode.ReadOnly,PixelFormat.Format32bppArgb);
            try{for(int y=0;y<full.Height;y++)Marshal.Copy(IntPtr.Add(bits.Scan0,y*bits.Stride),pixels,y*full.Width,full.Width);}
            finally{full.UnlockBits(bits);}
            return true;
        }
        // One local, bounded capture before a notice is shown. The known dock
        // rectangle is excluded, and nothing is persisted or captured per frame.
        internal static Bitmap CaptureNoticeBackdrop(Rectangle bounds,Rectangle excluded,Size reduced){
            if(SystemInformation.TerminalServerSession||(long)bounds.Width*bounds.Height>700000)return null;
            return CaptureArea(bounds,excluded,reduced,false);
        }
        internal static Bitmap CaptureArea(Rectangle bounds,Rectangle excluded,Size reduced,bool panel){
            IntPtr previous=PhysicalDpi();
            try{
                var desktop=new Rectangle(GetSystemMetrics(76),GetSystemMetrics(77),GetSystemMetrics(78),GetSystemMetrics(79));
                if(bounds.Width<=0||bounds.Height<=0||!desktop.Contains(bounds)||(long)bounds.Width*bounds.Height>2000000||
                   reduced.Width<=0||reduced.Height<=0||(long)reduced.Width*reduced.Height>700000||DwmFlush()!=0)return null;
                return ComposeArea(bounds,excluded,reduced,delegate(Graphics g,List<Rectangle> parts){
                    IntPtr screen=GetDC(IntPtr.Zero);if(screen==IntPtr.Zero)return false;IntPtr dest=IntPtr.Zero;
                    try{
                        dest=g.GetHdc();
                        foreach(var area in parts){
                            if(!BitBlt(dest,area.X-bounds.X,area.Y-bounds.Y,area.Width,area.Height,screen,area.X,area.Y,panel?0x40cc0020u:0x00cc0020u))return false;
                        }
                        return true;
                    }finally{if(dest!=IntPtr.Zero)g.ReleaseHdc(dest);ReleaseDC(IntPtr.Zero,screen);}
                });
            }catch(ArgumentException){return null;}catch(ExternalException){return null;}finally{RestoreDpi(previous);}
        }
        internal static Bitmap ComposeArea(Rectangle bounds,Rectangle excluded,Size reduced,Func<Graphics,List<Rectangle>,bool> paint){
                Rectangle cut=Rectangle.Intersect(bounds,excluded);
                var parts=new List<Rectangle>();
                if(cut.IsEmpty)parts.Add(bounds);
                else{
                    parts.Add(Rectangle.FromLTRB(bounds.Left,bounds.Top,bounds.Right,cut.Top));
                    parts.Add(Rectangle.FromLTRB(bounds.Left,cut.Bottom,bounds.Right,bounds.Bottom));
                    parts.Add(Rectangle.FromLTRB(bounds.Left,cut.Top,cut.Left,cut.Bottom));
                    parts.Add(Rectangle.FromLTRB(cut.Right,cut.Top,bounds.Right,cut.Bottom));
                }
                using(var full=new Bitmap(bounds.Width,bounds.Height,PixelFormat.Format24bppRgb)){
                    using(var g=Graphics.FromImage(full)){
                        g.Clear(Color.FromArgb(100,120,135));
                        parts.RemoveAll(r=>r.Width<=0||r.Height<=0);
                        if(parts.Count==0||!paint(g,parts))return null;
                    }
                    if(cut.Width>0&&cut.Height>0){
                        cut.Offset(-bounds.X,-bounds.Y);
                        // Extend a clean desktop edge along the shorter axis. The
                        // source tile never enters the sample, even before downsampling.
                        bool lateral=(cut.Width<=cut.Height&&cut.Width<full.Width)||cut.Height==full.Height;
                        Rectangle edge=lateral
                            ?new Rectangle(cut.Left>0?cut.Left-1:cut.Right,cut.Top,1,cut.Height)
                            :new Rectangle(cut.Left,cut.Top>0?cut.Top-1:cut.Bottom,cut.Width,1);
                        using(var strip=full.Clone(edge,PixelFormat.Format24bppRgb))
                        using(var g=Graphics.FromImage(full)){
                            g.InterpolationMode=InterpolationMode.NearestNeighbor;g.PixelOffsetMode=PixelOffsetMode.Half;
                            g.DrawImage(strip,cut,0,0,strip.Width,strip.Height,GraphicsUnit.Pixel);
                        }
                    }
                    var result=new Bitmap(reduced.Width,reduced.Height,PixelFormat.Format32bppArgb);
                    using(var g=Graphics.FromImage(result)){g.InterpolationMode=InterpolationMode.HighQualityBicubic;g.DrawImage(full,new Rectangle(Point.Empty,reduced));}
                    return result;
                }
        }

        internal bool Capture(Rectangle bounds,Bitmap reduced){
            if(!hasSource)return false;
            // Use the registered native widget physical rectangle for the DC,
            // not WinForms virtualized bounds on another DPI monitor.
            IntPtr previous=PhysicalDpi();
            try{
                if(!OwnerRect(out bounds)||!CompatibleSize(width,height,bounds.Width,bounds.Height)||!Unoccluded(bounds))return false;
                var desktop=new Rectangle(GetSystemMetrics(76),GetSystemMetrics(77),GetSystemMetrics(78),GetSystemMetrics(79));
                if(!desktop.Contains(bounds))return false;
                if(DwmFlush()!=0)return false;
                // A move may have completed during compositor synchronization.
                Rectangle afterFlush;if(!OwnerRect(out afterFlush)||afterFlush!=bounds||!Unoccluded(bounds))return false;
                int w=bounds.Width,h=bounds.Height,n=w*h;
                if(n<=0||n>2000000)return false;
                if(screenPixels==null||screenPixels.Length<n){screenPixels=new int[n];plainPixels=new int[n];dist=new int[n];valid=new byte[n];}
                int[] layer=LayerFor(w,h);
                using(var full=new Bitmap(w,h,PixelFormat.Format32bppArgb)){
                    var dc=GetDC(IntPtr.Zero);if(dc==IntPtr.Zero)return false;
                    bool plain;
                    try{
                        plain=ReadPixels(full,dc,bounds,0x00CC0020,plainPixels);
                        if(!ReadPixels(full,dc,bounds,0x40CC0020,screenPixels))return false;
                    }finally{ReleaseDC(IntPtr.Zero,dc);}
                    if(!Unoccluded(bounds))return false;
                    // Some drivers omit layered windows only without CAPTUREBLT;
                    // trust that clean pass only if it predicts the composite
                    // and demonstrably differs at our own ink.
                    bool clean=plain&&PlainPredictsComposite(plainPixels,screenPixels,layer,opacity,n);
                    // A DWM-presented frame can be one layer behind. Only accept the
                    // independent clean pass when the prior actual layer predicts it;
                    // no inverse reconstruction from a guessed old source.
                    double precedingAge=(DateTime.UtcNow-previousAt).TotalMilliseconds;
                    if(!clean&&plain&&previousSource!=null&&previousWidth==w&&previousHeight==h&&
                       precedingAge>=0&&precedingAge<=160)
                        clean=PlainPredictsComposite(plainPixels,screenPixels,previousSource,previousOpacity,n);
                    if(clean){
                        for(int i=0;i<n;i++)screenPixels[i]=unchecked((int)0xff000000)|(plainPixels[i]&0x00ffffff);
                    }else if(!RecoverPixels(screenPixels,layer,opacity,w,h,valid,dist))return false;
                    var bits=full.LockBits(new Rectangle(0,0,w,h),ImageLockMode.WriteOnly,PixelFormat.Format32bppArgb);
                    try{for(int y=0;y<h;y++)Marshal.Copy(screenPixels,y*w,IntPtr.Add(bits.Scan0,y*bits.Stride),w);}
                    finally{full.UnlockBits(bits);}
                    using(var paint=Graphics.FromImage(reduced)){
                        paint.InterpolationMode=InterpolationMode.HighQualityBicubic;
                        using(var a=new ImageAttributes()){a.SetWrapMode(WrapMode.TileFlipXY);paint.DrawImage(full,new Rectangle(0,0,reduced.Width,reduced.Height),0,0,w,h,GraphicsUnit.Pixel,a);}
                    }
                }
                return true;
            }finally{RestoreDpi(previous);}
        }
        internal static bool PlainPredictsComposite(int[] plain,int[] composite,int[] layer,byte opacity,int n){
            int mismatch=0,changed=0,visibleExpected=0;
            for(int i=0;i<n;i++){
                int a=Mul255((layer[i]>>24)&255,opacity),remain=255-a;
                int err=0,difference=0,expected=0;
                for(int s=0;s<24;s+=8){
                    int raw=(plain[i]>>s)&255,shown=(composite[i]>>s)&255;
                    int predict=Mul255((layer[i]>>s)&255,opacity)+Mul255(raw,remain);
                    err=Math.Max(err,Math.Abs(shown-predict));
                    difference=Math.Max(difference,Math.Abs(shown-raw));
                    expected=Math.Max(expected,Math.Abs(predict-raw));
                }
                if(err>12)mismatch++;
                if(expected>18)visibleExpected++;
                if(difference>18&&err<=12)changed++;
            }
            return visibleExpected>=Math.Max(20,n/150)&&changed>=Math.Max(20,visibleExpected/2)&&mismatch<=Math.Max(24,n/20);
        }
        static int Mul255(int a,int b){return(a*b+127)/255;}
        static int RecoverChannel(int observed,int premul,int remaining){
            int x=((observed-premul)*255+remaining/2)/remaining;return Math.Max(0,Math.Min(255,x));
        }
        static bool Compatible(int obs,int pre,int remaining){return obs>=pre-7&&obs<=pre+remaining+7;}
        internal static bool RecoverPixels(int[] shown,int[] layer,byte opacity,int w,int h,byte[] valid,int[] distance){
            int n=w*h,validCount=0,mismatches=0,nonOpaque=0;
            for(int i=0;i<n;i++){
                int p=layer[i],o=shown[i],a=Mul255((p>>24)&255,opacity),remain=255-a;
                int rr=Mul255((p>>16)&255,opacity),gg=Mul255((p>>8)&255,opacity),bb=Mul255(p&255,opacity);
                int ro=(o>>16)&255,go=(o>>8)&255,bo=o&255;
                valid[i]=0;distance[i]=1000000;
                // Opaque glyph pixels have no underlying information. Don't invent ink
                // through division by a tiny alpha remainder; fill only from nearby real scene.
                if(remain<17)continue;
                nonOpaque++;
                if(!Compatible(ro,rr,remain)||!Compatible(go,gg,remain)||!Compatible(bo,bb,remain)){mismatches++;continue;}
                int r=RecoverChannel(ro,rr,remain),g=RecoverChannel(go,gg,remain),b=RecoverChannel(bo,bb,remain);
                shown[i]=unchecked((int)0xff000000)|(r<<16)|(g<<8)|b;valid[i]=1;distance[i]=0;validCount++;
            }
            // Strong evidence of a stale frame or occlusion: hold last clean sample.
            if(validCount<n/6||mismatches>Math.Max(24,nonOpaque/12))return false;
            // Bounded two-pass Manhattan nearest valid reconstruction. Transparent areas
            // are exact; only masked opaque glyph or anomalous pixels use neighbor recovery.
            for(int y=0;y<h;y++)for(int x=0;x<w;x++){
                int i=y*w+x;if(valid[i]!=0)continue;
                if(x>0)Propagate(shown,distance,i,i-1);
                if(y>0)Propagate(shown,distance,i,i-w);
            }
            for(int y=h-1;y>=0;y--)for(int x=w-1;x>=0;x--){
                int i=y*w+x;if(valid[i]!=0)continue;
                if(x+1<w)Propagate(shown,distance,i,i+1);
                if(y+1<h)Propagate(shown,distance,i,i+w);
            }
            return true;
        }
        static void Propagate(int[] pixels,int[] dist,int target,int src){
            if(dist[src]+1<dist[target]){dist[target]=dist[src]+1;pixels[target]=pixels[src];}
        }
        public void Dispose(){Attach(IntPtr.Zero,false);}
    }
}

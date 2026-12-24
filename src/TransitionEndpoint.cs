using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace JiGe {
    // Interpolate premultiplied pixels for endpoint handoff. Source-over of
    // two partly transparent shells creates a visible brightness pulse.
    internal static class TransitionEndpoint {
        internal static float Blend(float progress) {return DockV2.Smooth(progress);}
        internal static void Crossfade(Bitmap motion,Size size,Image endpoint,Point origin,float amount) {
            if(endpoint==null||amount<=0||size.Width<=0||size.Height<=0)return;
            amount=DockV2.Clamp(amount);
            using(var target=new Bitmap(size.Width,size.Height,PixelFormat.Format32bppPArgb)){
                using(var g=Graphics.FromImage(target)){
                    g.CompositingMode=CompositingMode.SourceCopy;
                    g.DrawImageUnscaled(endpoint,origin);
                }
                var area=new Rectangle(Point.Empty,size);
                var dst=motion.LockBits(area,ImageLockMode.ReadWrite,PixelFormat.Format32bppPArgb);
                try{
                    var src=target.LockBits(area,ImageLockMode.ReadOnly,PixelFormat.Format32bppPArgb);
                    try {
                        var a=new byte[4*size.Width];var b=new byte[a.Length];
                        int t=(int)Math.Round(amount*256);
                        for(int y=0;y<size.Height;y++){
                            var dp=IntPtr.Add(dst.Scan0,dst.Stride*y);
                            Marshal.Copy(dp,a,0,a.Length);
                            Marshal.Copy(IntPtr.Add(src.Scan0,src.Stride*y),b,0,b.Length);
                            for(int x=0;x<a.Length;x++)a[x]=(byte)((a[x]*(256-t)+b[x]*t+128)>>8);
                            Marshal.Copy(a,0,dp,a.Length);
                        }
                    }finally{target.UnlockBits(src);}
                }finally{motion.UnlockBits(dst);}
            }
        }
    }
}
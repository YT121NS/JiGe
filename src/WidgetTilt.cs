using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Threading.Tasks;

namespace JiGe {
    internal struct WidgetTiltFrame {
        internal readonly double X,Y;
        internal WidgetTiltFrame(double x,double y){X=x;Y=y;}
        internal bool Active {get{return Math.Abs(X)>.0001 || Math.Abs(Y)>.0001;}}
    }

    // A single plane on which shell, rim, glyphs and text all travel.
    // Its exact inverse is retained for production hit testing.
    internal struct WidgetTiltProjection {
        internal readonly int Width,Height;
        internal readonly double Ca,Sa,Cb,Sb,Distance,Fit;
        internal bool Active {get{return Width>1 && Height>1 && Fit>0;}}
        internal WidgetTiltProjection(int w,int h,double ca,double sa,double cb,double sb,double distance,double fit) {
            Width=w;Height=h;Ca=ca;Sa=sa;Cb=cb;Sb=sb;Distance=distance;Fit=fit;
        }
        internal PointF Forward(double x,double y) {
            if(!Active)return new PointF((float)x,(float)y);
            double cx=(Width-1)*.5,cy=(Height-1)*.5,u=x-cx,v=y-cy;
            double z=Math.Max(.05,1-(-Sa*Cb*u+Sb*v)/Distance);
            return new PointF((float)(cx+Fit*Ca*u/z),(float)(cy+Fit*(Sa*Sb*u+Cb*v)/z));
        }
        internal bool TryInverse(double x,double y,out PointF p) {
            if(!Active){p=new PointF((float)x,(float)y);return true;}
            double cx=(Width-1)*.5,cy=(Height-1)*.5,xx=(x-cx)/Fit,yy=(y-cy)/Fit;
            double den=1+Sb*yy/(Cb*Distance)-Sa*xx/(Ca*Cb*Distance);
            if(den<=.05){p=PointF.Empty;return false;}
            double u=xx/(den*Ca)+cx,v=(yy-Sa*Sb*xx/Ca)/(den*Cb)+cy;
            p=new PointF((float)u,(float)v);
            return u>=0 && v>=0 && u<=Width-1 && v<=Height-1;
        }
        internal PointF[] Corners(Rectangle area) {
            return new[]{Forward(area.Left,area.Top),Forward(area.Right-1,area.Top),
                Forward(area.Right-1,area.Bottom-1),Forward(area.Left,area.Bottom-1)};
        }
        internal Rectangle Bounds(Rectangle area) {
            var corners=Corners(area);
            float l=corners[0].X,r=l,t=corners[0].Y,b=t;
            foreach(var p in corners){l=Math.Min(l,p.X);r=Math.Max(r,p.X);t=Math.Min(t,p.Y);b=Math.Max(b,p.Y);}
            // Antialiased bilinear edge can project one additional pixel.
            return Rectangle.Intersect(new Rectangle(0,0,Width,Height),Rectangle.FromLTRB(
                (int)Math.Floor(l)-2,(int)Math.Floor(t)-2,(int)Math.Ceiling(r)+3,(int)Math.Ceiling(b)+3));
        }
    }

    // Real-time drag uses cursor deltas rather than the widget's snapped position.
    // The analytic critically-damped solution remains stable across timer jitter.
    internal sealed class WidgetTilt {
        double x,y,vx,vy,tx,ty,last;
        bool hasTime;
        internal bool IsInteracting {get;private set;}
        internal static bool Supports(int theme){return theme==10 || theme==12;}
        internal void Begin(double now) {
            Advance(now);
            IsInteracting=true;tx=ty=0;last=now;hasTime=true;
        }
        internal void Drag(double dx,double dy,float dpiScale,double now) {
            if(!IsInteracting)return;
            Advance(now);
            double dpi=Math.Max(.01f,dpiScale);
            tx=Math.Tanh(dx/(89.0/1.5*dpi));
            ty=Math.Tanh(dy/(66.0/1.5*dpi));
        }
        internal void Release(double now) {
            Advance(now);
            IsInteracting=false;tx=ty=0;
        }
        internal void Reset(){x=y=vx=vy=tx=ty=last=0;IsInteracting=hasTime=false;ReleaseBuffers();}
        static void Step(ref double value,ref double speed,double target,double span,double rate) {
            double delta=value-target;
            double b=speed+rate*delta;
            double fall=Math.Exp(-span*rate);
            value=target+(delta+b*span)*fall;
            speed=(speed-rate*b*span)*fall;
            double bounded=Math.Max(-1,Math.Min(1,value));
            if(bounded!=value){value=bounded;speed=0;}
        }
        internal WidgetTiltFrame Advance(double now){
            if(!hasTime){last=now;hasTime=true;}
            double dt=Math.Max(0,now-last);
            if(now>=last)last=now;
            double rate=IsInteracting?24:15;
            Step(ref x,ref vx,tx,dt,rate);
            Step(ref y,ref vy,ty,dt,rate);
            if(!IsInteracting && Math.Abs(x)<.00015 && Math.Abs(y)<.00015 && Math.Abs(vx)<.001 && Math.Abs(vy)<.001){x=y=vx=vy=0;ReleaseBuffers();}
            return new WidgetTiltFrame(x,y);
        }
        internal bool NeedsFrame {get{return IsInteracting?
            Math.Abs(x-tx)>.00015 || Math.Abs(y-ty)>.00015 || Math.Abs(vx)>.001 || Math.Abs(vy)>.001:
            Math.Abs(x)>.0001 || Math.Abs(y)>.0001 || Math.Abs(vx)>.001 || Math.Abs(vy)>.001;}}
        internal static double PerspectiveDistance(float dpiScale){return 800.0/1.5*Math.Max(.01f,dpiScale);}
        internal static WidgetTiltProjection Projection(int w,int h,Rectangle active,double a,double b,float dpiScale) {
            double A=Math.Max(-1,Math.Min(1,a))*16*Math.PI/180;
            double B=-Math.Max(-1,Math.Min(1,b))*13*Math.PI/180;
            double ca=Math.Cos(A),sa=Math.Sin(A),cb=Math.Cos(B),sb=Math.Sin(B);
            // The original dual-card reference is 232 x 144 DIP. Pull the
            // camera back proportionally for a wider row/taller grid so its
            // actual dimensions remain readable without a singular near edge.
            double distance=Math.Max(PerspectiveDistance(dpiScale),
                Math.Max(active.Width/232.0,active.Height/144.0)*(800.0/1.5));
            distance=Math.Max(distance,(Math.Abs(sa*cb)*w+Math.Abs(sb)*h)*.65);
            double cx=(w-1)*.5,cy=(h-1)*.5,mx=0,my=0;
            var wide=new WidgetTiltProjection(w,h,ca,sa,cb,sb,distance,1);
            foreach(var p in wide.Corners(active)) {
                mx=Math.Max(mx,Math.Abs(p.X-cx));my=Math.Max(my,Math.Abs(p.Y-cy));
            }
            // Fit only the real alpha content rather than the whole empty
            // layered canvas. Preserve its full edge and all glyphs together.
            double fit=Math.Min(1,Math.Min(Math.Max(.5,cx-2)/Math.Max(.5,mx),Math.Max(.5,cy-2)/Math.Max(.5,my)));
            return new WidgetTiltProjection(w,h,ca,sa,cb,sb,distance,fit);
        }
        [ThreadStatic] static byte[] cachedSource;
        [ThreadStatic] static byte[] cachedDestination;
        [ThreadStatic] static WidgetTiltProjection lastProjection;
        internal static WidgetTiltProjection LastProjection {get{return lastProjection;}}
        static void ReleaseBuffers(){cachedSource=null;cachedDestination=null;lastProjection=default(WidgetTiltProjection);}
        static byte Interpolate(byte[] b,int p,int p2,int p3,int p4,int fx,int fy) {
            int a=((b[p]*(256-fx)+b[p2]*fx+128)>>8);
            int c=((b[p3]*(256-fx)+b[p4]*fx+128)>>8);
            return (byte)((a*(256-fy)+c*fy+128)>>8);
        }
        static Rectangle AlphaContent(byte[] source,int w,int h) {
            int row=w*4,left=w,right=-1,top=h,bottom=-1;
            // The frame is mostly opaque fill; read only each row's first
            // and last covered pixel, not every interior alpha.
            for(int y=0;y<h;y++) {
                int x=0,offset=y*row+3;
                while(x<w && source[offset+x*4]==0)x++;
                if(x==w)continue;
                left=Math.Min(left,x);top=Math.Min(top,y);bottom=y;
                x=w-1;while(x>=0 && source[offset+x*4]==0)x--;
                right=Math.Max(right,x);
            }
            return right<0?Rectangle.Empty:Rectangle.FromLTRB(left,top,right+1,bottom+1);
        }
        static void ProjectRows(byte[] src,byte[] buf,WidgetTiltProjection projection,Rectangle projected,int top,int bottom) {
            int w=projection.Width,h=projection.Height,row=w*4;
            double ca=projection.Ca,sa=projection.Sa,cb=projection.Cb,sb=projection.Sb,distance=projection.Distance,invFit=1/projection.Fit;
            double cx=(w-1)*.5,cy=(h-1)*.5,invCa=1/ca,invCb=1/cb;
            double xcoef=-sa*invCa*invCb/distance,ycoef=sb*invCb/distance,cross=sa*sb*invCa;
            for(int j=top;j<bottom;j++) {
                double yy=(j-cy)*invFit,yyz=1+ycoef*yy;
                for(int i=projected.Left;i<projected.Right;i++) {
                    double xx=(i-cx)*invFit,zDen=yyz+xcoef*xx;
                    if(zDen<=.05)continue;
                    double z=1/zDen,u=xx*z*invCa+cx,v=(yy-cross*xx)*z*invCb+cy;
                    if(u<0 || v<0 || u>w-1 || v>h-1)continue;
                    int iu=(int)u,iv=(int)v,iu2=Math.Min(w-1,iu+1),iv2=Math.Min(h-1,iv+1);
                    int p=iv*row+iu*4,p2=iv*row+iu2*4,p3=iv2*row+iu*4,p4=iv2*row+iu2*4;
                    int fx=Math.Min(256,(int)((u-iu)*256+.5)),fy=Math.Min(256,(int)((v-iv)*256+.5)),q=j*row+i*4;
                    for(int k=0;k<4;k++)buf[q+k]=Interpolate(src,p+k,p2+k,p3+k,p4+k,fx,fy);
                }
            }
        }
        internal static Bitmap Project(Bitmap face,double a,double b,float dpiScale) {
            if(face==null)throw new ArgumentNullException("face");
            int w=face.Width,h=face.Height;
            var dst=new Bitmap(w,h,PixelFormat.Format32bppPArgb);
            lastProjection=default(WidgetTiltProjection);
            if(w<2 || h<2 || Math.Abs(a)+Math.Abs(b)<.0001){
                using(var g=Graphics.FromImage(dst))g.DrawImageUnscaled(face,0,0);
                return dst;
            }
            var rect=new Rectangle(0,0,w,h);
            BitmapData input=null,output=null;
            try {
                input=face.LockBits(rect,ImageLockMode.ReadOnly,PixelFormat.Format32bppPArgb);
                output=dst.LockBits(rect,ImageLockMode.WriteOnly,PixelFormat.Format32bppPArgb);
                int row=w*4,len=checked(row*h);
                if(cachedSource==null || cachedSource.Length<len)cachedSource=new byte[len];
                if(cachedDestination==null || cachedDestination.Length<len)cachedDestination=new byte[len];
                var src=cachedSource;var buf=cachedDestination;
                Array.Clear(buf,0,len);
                for(int j=0;j<h;j++)Marshal.Copy(IntPtr.Add(input.Scan0,j*input.Stride),src,j*row,row);
                var active=AlphaContent(src,w,h);
                if(!active.IsEmpty) {
                    var projection=Projection(w,h,active,a,b,dpiScale);
                    lastProjection=projection;
                    var projected=projection.Bounds(active);
                    // An unusually large/high-DPI board can exceed a single UI
                    // frame budget. Independent row partitions retain exactly the
                    // same perspective/bilinear pixels, no downsampling or omission.
                    int workers=projected.Width*projected.Height>=280000?Math.Min(4,Environment.ProcessorCount):1;
                    if(workers>1)Parallel.For(0,workers,new ParallelOptions{MaxDegreeOfParallelism=workers},i=>{
                        int top=projected.Top+projected.Height*i/workers;
                        int bottom=projected.Top+projected.Height*(i+1)/workers;
                        ProjectRows(src,buf,projection,projected,top,bottom);
                    });
                    else ProjectRows(src,buf,projection,projected,projected.Top,projected.Bottom);
                }
                for(int j=0;j<h;j++)Marshal.Copy(buf,j*row,IntPtr.Add(output.Scan0,j*output.Stride),row);
            } catch {if(output!=null){dst.UnlockBits(output);output=null;}dst.Dispose();throw;}
            finally {if(input!=null)face.UnlockBits(input);if(output!=null)dst.UnlockBits(output);}
            return dst;
        }
    }
}

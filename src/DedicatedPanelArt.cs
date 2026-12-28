using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace JiGe {
    internal struct DedicatedPose {
        internal float Shell,Ring,Others,Press,Ripple,Rebound,A0,A1,A2,A3;
        internal float Section(int i){return i==0?A0:i==1?A1:i==2?A2:A3;}
        internal static DedicatedPose Closed {get{return new DedicatedPose{Others=1,Ripple=1};}}
        internal static DedicatedPose Open {get{return new DedicatedPose{Shell=1,Ring=1,Ripple=1,A0=1,A1=1,A2=1,A3=1};}}
    }
    internal sealed class DedicatedPanelMotion {
        internal const int PressMs=120,ExpandMs=560,RingMs=380,StaggerMs=47,FadeMs=110,CollapseMs=460;
        readonly bool star;internal DedicatedPanelMotion(bool star=false){this.star=star;}DedicatedPose from=DedicatedPose.Closed;
        bool opening=true,fresh=true;
        long origin;
        internal bool Opening {get{return opening;}}
        internal bool Finished(long now){return now-origin>=(star?(opening?800:700):(opening?PressMs+ExpandMs:FadeMs+CollapseMs));}
        static float C(float t){return Math.Max(0,Math.Min(1,t));}
        static float S(float t){t=C(t);return t*t*(3-2*t);}
        static float L(float a,float b,float t){return a+(b-a)*t;}
        internal void Begin(long now){origin=now;from=DedicatedPose.Closed;opening=true;fresh=true;}
        internal void Reverse(bool open,long now){from=At(now);origin=now;opening=open;fresh=false;}
        internal DedicatedPose At(long now) {
            float t=Math.Max(0,now-origin);
            if(Finished(now))return opening?DedicatedPose.Open:DedicatedPose.Closed;if(star){float duration=opening?800f:700f;float u=C((opening?t:duration-t)/duration);float eased=.64f*S(u)+.36f*u;float q=opening?L(from.Shell,1,eased):from.Shell*eased;return new DedicatedPose{Shell=q,Ring=q,Others=1-q,Ripple=1,A0=q,A1=q,A2=q,A3=q};}
            if(opening) {
                // The outer silhouette settles once, monotonically. Keep the small
                // tactile rebound on the moving glyph, never on a second shell.
                float shell=S((t-PressMs)/(ExpandMs-150f)),ring=S((t-PressMs-10)/RingMs);
                float pressure=fresh?S(t/PressMs)*(1-S((t-PressMs)/140f)):L(from.Press,0,S(t/140f));
                var p=new DedicatedPose{Shell=L(from.Shell,1,shell),Ring=L(from.Ring,1,ring),
                    Others=L(from.Others,0,S((t-10)/180f)),Press=pressure,Ripple=fresh?C(t/510f):L(from.Ripple,1,S(t/180f)),
                    Rebound=fresh?3.6f*(float)Math.Exp(-Math.Pow((t-220)/75f,2)):L(from.Rebound,0,S(t/145f))};
                // Header starts while the shell is expanding. The other sections
                // follow in a readable stagger, instead of appearing in the final tick.
                p.A0=L(from.A0,1,S((t-200)/280f));p.A1=L(from.A1,1,S((t-240)/300f));
                p.A2=L(from.A2,1,S((t-290)/310f));p.A3=L(from.A3,1,S((t-340)/340f));
                return p;
            } else {
                // Collapse and content fade overlap. Secondary rings and their
                // exact labels return in the shrinking card from the beginning.
                float shell=S((t-25)/475f),ring=S((t-30)/440f);
                return new DedicatedPose{Shell=L(from.Shell,0,shell),Ring=L(from.Ring,0,ring),
                    Others=L(from.Others,1,S((t-65)/505f)),Press=L(from.Press,0,S(t/100f)),Ripple=L(from.Ripple,1,S(t/100f)),Rebound=L(from.Rebound,0,S(t/100f)),
                    A0=L(from.A0,0,S((t-60)/200f)),A1=L(from.A1,0,S((t-45)/185f)),A2=L(from.A2,0,S((t-20)/180f)),A3=L(from.A3,0,S(t/150f))};
            }
        }
    }
    internal static class DedicatedPanelGeometry {
        internal static Rectangle Target(Rectangle entry,Size size,Rectangle work){
            int x=entry.Right-work.Left>work.Right-entry.Left?entry.Right-size.Width:entry.Left;
            int y=entry.Bottom-work.Top>work.Bottom-entry.Top?entry.Bottom-size.Height:entry.Top;
            return new Rectangle(Math.Max(work.Left,Math.Min(x,work.Right-size.Width)),Math.Max(work.Top,Math.Min(y,work.Bottom-size.Height)),size.Width,size.Height);
        }
        internal static RectangleF Lerp(RectangleF a,RectangleF b,float t){return new RectangleF(Mix(a.X,b.X,t),Mix(a.Y,b.Y,t),Mix(a.Width,b.Width,t),Mix(a.Height,b.Height,t));}
        internal static float Mix(float a,float b,float t){return a+(b-a)*t;}
        internal static PointF Lerp(PointF a,PointF b,float t){return new PointF(Mix(a.X,b.X,t),Mix(a.Y,b.Y,t));}
    }
    internal sealed class DedicatedAudioLayers:IDisposable {
        // The native audio controls fill a much larger card. Preserve their exact
        // painted pixels, but avoid five GDI+ affine/color-matrix operations per
        // frame. The section images are integer-aligned and premultiplied; only
        // sections which are actively fading need their opacity pixels updated.
        sealed class Layer:IDisposable {
            internal readonly Rectangle Bounds;
            readonly Bitmap original,faded;
            readonly int[] pixels,work;
            int lastOpacity=-1;
            internal Layer(Bitmap panel,Rectangle bounds){
                Bounds=bounds;
                original=panel.Clone(bounds,PixelFormat.Format32bppPArgb);
                faded=new Bitmap(bounds.Width,bounds.Height,PixelFormat.Format32bppPArgb);
                pixels=new int[bounds.Width*bounds.Height];work=new int[pixels.Length];
                var area=new Rectangle(Point.Empty,bounds.Size);
                var bits=original.LockBits(area,ImageLockMode.ReadOnly,PixelFormat.Format32bppPArgb);
                try{for(int y=0;y<bounds.Height;y++)Marshal.Copy(IntPtr.Add(bits.Scan0,y*bits.Stride),pixels,y*bounds.Width,bounds.Width);}
                finally{original.UnlockBits(bits);}
            }
            internal void Paint(Graphics g,Point point,float alpha){
                int opacity=Math.Max(0,Math.Min(256,(int)Math.Round(alpha*256)));
                if(opacity==0)return;
                if(opacity==256){g.DrawImageUnscaled(original,point);return;}
                if(opacity!=lastOpacity){
                    uint q=(uint)opacity;
                    for(int i=0;i<pixels.Length;i++){
                        uint v=(uint)pixels[i];
                        uint rb=(((v&0x00ff00ffu)*q+0x00800080u)>>8)&0x00ff00ffu;
                        uint ga=((((v>>8)&0x00ff00ffu)*q+0x00800080u)>>8)&0x00ff00ffu;
                        work[i]=(int)(rb|(ga<<8));
                    }
                    var area=new Rectangle(Point.Empty,Bounds.Size);
                    var bits=faded.LockBits(area,ImageLockMode.WriteOnly,PixelFormat.Format32bppPArgb);
                    try{for(int y=0;y<Bounds.Height;y++)Marshal.Copy(work,y*Bounds.Width,IntPtr.Add(bits.Scan0,y*bits.Stride),Bounds.Width);}
                    finally{faded.UnlockBits(bits);}
                    lastOpacity=opacity;
                }
                g.DrawImageUnscaled(faded,point);
            }
            public void Dispose(){original.Dispose();faded.Dispose();}
        }
        readonly Layer[] layers=new Layer[5];
        internal DedicatedAudioLayers(Bitmap panel,RectangleF[] sections,PointF headerRing,Rectangle target,float radius){
            var interior=new Rectangle(6,6,Math.Max(1,panel.Width-12),Math.Max(1,panel.Height-12));
            var first=Rectangle.Intersect(Rectangle.Round(sections[0]),interior);
            int top=Math.Max(first.Top,Math.Min(first.Bottom,(int)Math.Round(headerRing.Y-target.Y-1.43f*radius)));
            Store(panel,0,Rectangle.FromLTRB(first.Left,first.Top,first.Right,top));
            Store(panel,1,Rectangle.FromLTRB(first.Left,top,first.Right,first.Bottom));
            for(int i=1;i<sections.Length;i++)Store(panel,i+1,Rectangle.Intersect(Rectangle.Round(sections[i]),interior));
        }
        void Store(Bitmap panel,int i,Rectangle bounds){if(bounds.Width>0&&bounds.Height>0)layers[i]=new Layer(panel,bounds);}
        internal void Paint(Graphics g,RectangleF shape,DedicatedPose p){
            float detail=p.A0*DockV2.Smooth((p.Ring-.64f)/.30f);
            int x=(int)Math.Round(shape.X),y=(int)Math.Round(shape.Y);
            for(int i=0;i<layers.Length;i++){
                var layer=layers[i];if(layer==null)continue;
                float alpha=i==0?p.A0:i==1?detail:p.Section(i-1);
                var r=layer.Bounds;var dest=new Rectangle(x+r.X,y+r.Y,r.Width,r.Height);
                if(alpha>.001f&&shape.IntersectsWith(dest))layer.Paint(g,dest.Location,alpha);
            }
        }
        public void Dispose(){foreach(var layer in layers)if(layer!=null)layer.Dispose();}
    }
    internal static class DedicatedPanelArt {
        internal static Color Ink=Color.FromArgb(19,39,58), Teal=Color.FromArgb(0,144,117);
        internal static Color Light=Color.FromArgb(241,246,250);
        static GraphicsPath TransitionOutline(RectangleF r,float radius,int theme,float blend,float scale){
            if(theme!=6)return Round(r,radius);
            // Preserve the source's eight straight chamfer endpoints, then
            // continuously grow and curve each corner towards the native mini shape.
            float c=Math.Min(13*scale,Math.Min(r.Width,r.Height)*.22f),d=c*.5f;
            float a=DedicatedPanelGeometry.Mix(c,radius,blend),b=DedicatedPanelGeometry.Mix(d,radius,blend);
            a=Math.Min(a,Math.Min(r.Width,r.Height)*.5f);b=Math.Min(b,Math.Min(r.Width,r.Height)*.5f);
            float t=DedicatedPanelGeometry.Mix(0,.55228475f,blend);
            var p=new GraphicsPath(); float l=r.Left,top=r.Top,right=r.Right,bot=r.Bottom;
            p.StartFigure();
            p.AddLine(l+a,top,right-b,top);
            p.AddBezier(right-b,top,right-b+b*t,top,right,top+b-b*t,right,top+b);
            p.AddLine(right,top+b,right,bot-a);
            p.AddBezier(right,bot-a,right,bot-a+a*t,right-a+a*t,bot,right-a,bot);
            p.AddLine(right-a,bot,l+b,bot);
            p.AddBezier(l+b,bot,l+b-b*t,bot,l,bot-b+b*t,l,bot-b);
            p.AddLine(l,bot-b,l,top+a);
            p.AddBezier(l,top+a,l,top+a-a*t,l+a-a*t,top,l+a,top);
            p.CloseFigure();return p;
        }
        internal static GraphicsPath Round(RectangleF r,float radius){var p=new GraphicsPath();float d=Math.Max(1,Math.Min(2*radius,Math.Min(r.Width,r.Height)));p.AddArc(r.X,r.Y,d,d,180,90);p.AddArc(r.Right-d,r.Y,d,d,270,90);p.AddArc(r.Right-d,r.Bottom-d,d,d,0,90);p.AddArc(r.X,r.Bottom-d,d,d,90,90);p.CloseFigure();return p;}
        internal static void ImageAlpha(Graphics g,Image image,RectangleF to,RectangleF source,float alpha,bool fast=false){
            if(image==null || alpha<=.001f||to.Width<=0||to.Height<=0||source.Width<=0||source.Height<=0)return;
            if(fast){
                // Audio is almost twice the surface area of the mouse mini. The
                // rectangular blit avoids GDI+'s general affine parallelogram path.
                // Content groups are unscaled and pixel-aligned; the moving outer
                // clip/ring retain the original continuous floating point geometry.
                var dst=Rectangle.Round(to);
                if(dst.Width<=0||dst.Height<=0)return;
                if(alpha>=.99999f){
                    g.DrawImage(image,dst,source.X,source.Y,source.Width,source.Height,GraphicsUnit.Pixel);
                    return;
                }
                using(var attributes=new ImageAttributes()){
                    var matrix=new ColorMatrix();matrix.Matrix33=Math.Min(1,alpha);attributes.SetColorMatrix(matrix);
                    g.DrawImage(image,dst,source.X,source.Y,source.Width,source.Height,GraphicsUnit.Pixel,attributes);
                }return;
            }
            using(var attr=new ImageAttributes()){var m=new ColorMatrix();m.Matrix33=Math.Min(1,alpha);attr.SetColorMatrix(m);
                g.DrawImage(image,new[]{new PointF(to.Left,to.Top),new PointF(to.Right,to.Top),new PointF(to.Left,to.Bottom)},source,GraphicsUnit.Pixel,attr);}
        }
        static void ImageAlphaOutline(Graphics g,Image image,RectangleF to,RectangleF src,float alpha,GraphicsPath outline){
            if(image==null||alpha<.001f||to.Width<=0||to.Height<=0||src.Width<=0||src.Height<=0)return;
            using(var attr=new ImageAttributes()){
                var m=new ColorMatrix();m.Matrix33=Math.Min(1,alpha);attr.SetColorMatrix(m);
                using(var brush=new TextureBrush(image,new Rectangle(0,0,image.Width,image.Height),attr))
                using(var transform=new Matrix(to.Width/src.Width,0,0,to.Height/src.Height,to.X-src.X*to.Width/src.Width,to.Y-src.Y*to.Height/src.Height)){
                    brush.WrapMode=WrapMode.TileFlipXY;brush.Transform=transform;g.FillPath(brush,outline);
                }
            }
        }
        internal static void Ring(Graphics g,QuickDeviceContext c,PointF center,float r,float alpha,Color fg,Color accent){
            if(alpha<=.001)return;float k=r/38f;int a=(int)(255*Math.Min(1,alpha));var rect=new RectangleF(center.X-r,center.Y-r,r*2,r*2);
            using(var rail=new Pen(Color.FromArgb((int)(a*.15f),fg),3.4f*k))g.DrawEllipse(rail,rect);
            int percent;
            if(!c.Audio && !c.F1 && (!c.Controller || c.HasDisplayPercent) && c.Level!=null&&c.Level.EndsWith("%")&&Int32.TryParse(c.Level.TrimEnd('%'),out percent)&&percent>0&&percent<=100)
                using(var stroke=new Pen(Color.FromArgb(a,c.Cached?ThemeCatalog.C(0x929292):accent),3.4f*k)){stroke.StartCap=stroke.EndCap=LineCap.Round;g.DrawArc(stroke,rect,-90,Math.Min(359.9f,3.6f*percent));}
            using(var brush=new SolidBrush(Color.FromArgb(a,fg)))using(var hole=new SolidBrush(Color.FromArgb(a,Color.White))){
                float x=center.X,y=center.Y;
                if(c.Audio){WidgetArt.DrawAudioGlyph(g,center,k,fg,c.IconStyle,alpha);
                }else if(c.Controller){WidgetArt.DrawMiniControllerGlyph(g,center,k,fg,c.IconStyle,alpha);
                }else if(c.Kind=="mouse"){
                    using(var p=Round(new RectangleF(x-10*k,y-14*k,20*k,28*k),10*k))g.FillPath(brush,p);g.FillRectangle(hole,x-k,y-13*k,2*k,11*k);
                } else {
                    using(var p=Round(new RectangleF(x-16*k,y-10*k,32*k,20*k),3*k))g.FillPath(brush,p);
                    for(int i=0;i<6;i++)for(int j=0;j<2;j++)g.FillRectangle(hole,x+(-13+i*4.6f)*k,y+(-6+j*4.6f)*k,3*k,3*k);
                    g.FillRectangle(hole,x-8*k,y+4*k,16*k,2*k);
                }
            }
        }
        internal static float ToNative(DedicatedPose p){
            // Never overlay a stationary native rectangle while the silhouette
            // is still moving. It generates a visible second card outline.
            if(p.Shell<.99999f||p.Ring<.99999f||p.Press>.001f)return 0;
            float content=Math.Min(Math.Min(p.A0,p.A1),Math.Min(p.A2,p.A3));
            return DockV2.Smooth((content-.63f)/.37f);
        }
        internal static float ToSource(DedicatedPose p){
            // At time zero Ripple starts at zero rather than one. It is a
            // ring decoration, not the state of the card silhouette.
            // The exact painted source fades only as the press, size and ring
            // physically depart; no instant loss of the outside metal rim.
            float departure=Math.Max(Math.Max(p.Shell/.14f,p.Ring/.18f),Math.Max(p.Press/.80f,(1-p.Others)/.77f));
            return 1-DockV2.Smooth(departure);
        }
 static GraphicsPath StepPath(Rectangle r){int s=4;var path=new GraphicsPath();path.AddPolygon(new[]{new Point(r.X+2*s,r.Y),new Point(r.Right-2*s,r.Y),new Point(r.Right-2*s,r.Y+s),new Point(r.Right-s,r.Y+s),new Point(r.Right-s,r.Y+2*s),new Point(r.Right,r.Y+2*s),new Point(r.Right,r.Bottom-2*s),new Point(r.Right-s,r.Bottom-2*s),new Point(r.Right-s,r.Bottom-s),new Point(r.Right-2*s,r.Bottom-s),new Point(r.Right-2*s,r.Bottom),new Point(r.X+2*s,r.Bottom),new Point(r.X+2*s,r.Bottom-s),new Point(r.X+s,r.Bottom-s),new Point(r.X+s,r.Bottom-2*s),new Point(r.X,r.Bottom-2*s),new Point(r.X,r.Y+2*s),new Point(r.X+s,r.Y+2*s),new Point(r.X+s,r.Y+s),new Point(r.X+2*s,r.Y+s)});return path;}
 static void ImagePart(Graphics g,Bitmap src,Rectangle dst,Rectangle from,float a){if(dst.Width<1||dst.Height<1||a<=.001)return;if(a>=.999f){g.DrawImage(src,dst,from.X,from.Y,from.Width,from.Height,GraphicsUnit.Pixel);return;}using(var attr=new ImageAttributes()){attr.SetColorMatrix(new ColorMatrix{Matrix33=a});g.DrawImage(src,dst,from.X,from.Y,from.Width,from.Height,GraphicsUnit.Pixel,attr);}}
 static void Nine(Graphics g,Bitmap img,Rectangle box,int srcCorner,int dstCorner,float a){int[] sx={0,srcCorner,img.Width-srcCorner,img.Width},sy={0,srcCorner,img.Height-srcCorner,img.Height},dx={box.Left,box.Left+dstCorner,box.Right-dstCorner,box.Right},dy={box.Top,box.Top+dstCorner,box.Bottom-dstCorner,box.Bottom};for(int y=0;y<3;y++)for(int x=0;x<3;x++){if(x==1&&y==1)continue;ImagePart(g,img,Rectangle.FromLTRB(dx[x],dy[y],dx[x+1],dy[y+1]),Rectangle.FromLTRB(sx[x],sy[y],sx[x+1],sy[y+1]),a);}}
        internal static Bitmap Render(DedicatedPose p,Rectangle canvas,Rectangle entry,Rectangle target,Bitmap source,Bitmap shell,Bitmap others,
                Bitmap selected,Bitmap panel,PointF originalRing,PointF headerRing,float sourceRadius,float targetRadius,QuickDeviceContext context,RectangleF[] sections,Color finalColor,Bitmap reusable=null,Color originalForeground=default(Color),Bitmap panelWithoutRing=null,Bitmap panelBackdrop=null,Bitmap nativeRing=null,int luxuryTheme=0,DedicatedAudioLayers audioLayers=null,float sourceZoom=0,float sourceCorner=30,int sourceTheme=0){
            var result=reusable??new Bitmap(Math.Max(1,canvas.Width),Math.Max(1,canvas.Height),PixelFormat.Format32bppPArgb);
            using(var g=Graphics.FromImage(result)){
                g.Clear(Color.Transparent);g.SmoothingMode=SmoothingMode.AntiAlias;g.InterpolationMode=InterpolationMode.Bilinear;if(context.Audio)g.CompositingQuality=CompositingQuality.HighSpeed;
                g.TranslateTransform(-canvas.Left,-canvas.Top);
                if(p.Shell==0&&p.Ring==0&&p.Press==0&&p.Others>=1){g.ResetTransform();g.CompositingMode=CompositingMode.SourceCopy;g.DrawImageUnscaled(source,entry.X-canvas.X,entry.Y-canvas.Y);return result;}
                if(p.Shell>=1&&p.Ring>=1&&p.A0>=1&&p.A1>=1&&p.A2>=1&&p.A3>=1){g.ResetTransform();g.CompositingMode=CompositingMode.SourceCopy;g.DrawImageUnscaled(panel,target.X-canvas.X,target.Y-canvas.Y);return result;}
                if(sourceTheme==14){
                    float q=Math.Max(0,Math.Min(1,p.Shell)),r=Math.Max(0,Math.Min(1,p.Ring));
                    var gardenShape=DedicatedPanelGeometry.Lerp(entry,target,q);gardenShape.Inflate(-5*p.Press,-3*p.Press);
                    float srcA=1-DockV2.Smooth((q-.05f)/.47f),mat=DockV2.Smooth((q-.08f)/.58f);
                    float z=Math.Min(gardenShape.Width/source.Width,gardenShape.Height/source.Height);
                    var dst=new RectangleF(gardenShape.X+(gardenShape.Width-source.Width*z)/2,gardenShape.Y+(gardenShape.Height-source.Height*z)/2,source.Width*z,source.Height*z);
                    using(var clip=Round(gardenShape,DedicatedPanelGeometry.Mix(36,24,q))){
                        if(mat>0)using(var b=new LinearGradientBrush(gardenShape,Color.FromArgb((int)(255*mat),218,239,255),Color.FromArgb((int)(255*mat),197,226,250),LinearGradientMode.Vertical))g.FillPath(b,clip);
                        if(q>.82f&&panelBackdrop!=null){var old=g.Save();g.SetClip(clip);
                            var rr=new RectangleF(4,4,Math.Max(1,panel.Width-8),Math.Max(1,panel.Height-8));ImageAlpha(g,panelBackdrop,new RectangleF(gardenShape.X+rr.X,gardenShape.Y+rr.Y,rr.Width,rr.Height),rr,DockV2.Smooth((q-.82f)/.18f));g.Restore(old);}
                    }
                    ImageAlpha(g,shell,dst,new RectangleF(0,0,shell.Width,shell.Height),srcA);
                    ImageAlpha(g,others,dst,new RectangleF(0,0,others.Width,others.Height),srcA*p.Others);
                    using(var clip=Round(gardenShape,DedicatedPanelGeometry.Mix(36,24,q))){
                        var old=g.Save();g.SetClip(clip);
                        for(int i=0;i<sections.Length;i++){
                            var rr=RectangleF.Intersect(sections[i],new RectangleF(3,3,panel.Width-6,panel.Height-6));
                            if(rr.Width<=0||rr.Height<=0)continue;
                            float a=p.Section(i)*(i==0?1:DockV2.Smooth((r-.72f)/.24f));
                            if(i==0){
                                float hh=Math.Min(rr.Height,Math.Max(1,headerRing.Y-target.Y-1.43f*targetRadius-rr.Y));
                                var title=new RectangleF(rr.X,rr.Y,rr.Width,hh);
                                ImageAlpha(g,panelWithoutRing??panel,new RectangleF(gardenShape.X+title.X,gardenShape.Y+title.Y,title.Width,title.Height),title,a);
                                var detail=new RectangleF(rr.X,rr.Y+hh,rr.Width,rr.Height-hh);
                                if(detail.Height>0)ImageAlpha(g,panelWithoutRing??panel,new RectangleF(gardenShape.X+detail.X,gardenShape.Y+detail.Y,detail.Width,detail.Height),detail,a*DockV2.Smooth((r-.64f)/.30f));
                            }else ImageAlpha(g,panelWithoutRing??panel,new RectangleF(gardenShape.X+rr.X,gardenShape.Y+rr.Y,rr.Width,rr.Height),rr,a);
                        }g.Restore(old);
                    }
                    PointF gardenCenter=DedicatedPanelGeometry.Lerp(originalRing,headerRing,r);
                    float gardenRadius=DedicatedPanelGeometry.Mix(sourceRadius*(1-.15f*p.Press)+p.Rebound*sourceRadius/36f,targetRadius,r);
                    gardenCenter.X=Math.Max(gardenShape.Left+gardenRadius+2,Math.Min(gardenCenter.X,gardenShape.Right-gardenRadius-2));gardenCenter.Y=Math.Max(gardenShape.Top+gardenRadius+2,Math.Min(gardenCenter.Y,gardenShape.Bottom-gardenRadius-2));
                    if(selected!=null&&sourceRadius>0){
                        float w=selected.Width*gardenRadius/sourceRadius,h=selected.Height*gardenRadius/sourceRadius;
                        ImageAlpha(g,selected,new RectangleF(gardenCenter.X-w/2,gardenCenter.Y-h/2,w,h),new RectangleF(0,0,selected.Width,selected.Height),1-r);
                    }
                    if(nativeRing!=null&&targetRadius>0){
                        float w=nativeRing.Width*gardenRadius/targetRadius,h=nativeRing.Height*gardenRadius/targetRadius;
                        ImageAlpha(g,nativeRing,new RectangleF(gardenCenter.X-w/2,gardenCenter.Y-h/2,w,h),new RectangleF(0,0,nativeRing.Width,nativeRing.Height),r);
                    }
                    TransitionEndpoint.Crossfade(result,canvas.Size,panel,new Point(target.X-canvas.X,target.Y-canvas.Y),ToNative(p));
                    TransitionEndpoint.Crossfade(result,canvas.Size,source,new Point(entry.X-canvas.X,entry.Y-canvas.Y),ToSource(p));
                    return result;
                }
                if(sourceTheme==13){
                    float q=Math.Max(0,Math.Min(1,p.Shell));
                    g.SmoothingMode=SmoothingMode.None;g.InterpolationMode=InterpolationMode.NearestNeighbor;g.PixelOffsetMode=PixelOffsetMode.Half;
                    var visual=Rectangle.FromLTRB((int)Math.Round(entry.Left+(target.Left-entry.Left)*q),(int)Math.Round(entry.Top+(target.Top-entry.Top)*q),(int)Math.Round(entry.Right+(target.Right-entry.Right)*q),(int)Math.Round(entry.Bottom+(target.Bottom-entry.Bottom)*q));
                    // Both directions use the same normalized progress. The widget
                    // settles just outside the panel front, never as a final full-frame swap.
                    float sx=Math.Max(Math.Abs(target.Left-originalRing.X),Math.Abs(target.Right-originalRing.X));
                    float sy=Math.Max(Math.Abs(target.Top-originalRing.Y),Math.Abs(target.Bottom-originalRing.Y));
                    float span=Math.Max(1,(float)Math.Sqrt(sx*sx+sy*sy));
                    const int cell=8;
                    if(q<1f){
                      float front=(q-.12f)/.88f*1.18f-.03f;
                      for(int y=0;y<entry.Height;y+=cell){
                        int h=Math.Min(cell,entry.Height-y),run=-1;
                        for(int x=0;x<entry.Width+cell;x+=cell){
                          int w=Math.Min(cell,entry.Width-x);
                          float dx=entry.X+x+w*.5f-originalRing.X,dy=entry.Y+y+h*.5f-originalRing.Y;
                          float distance=(float)Math.Sqrt(dx*dx+dy*dy)/span;
                          float delta=Math.Min(distance,.98f)-front+((x/cell*37+y/cell*17)%7-3)*.009f;
                          if(w>0&&delta>=.055f){if(run<0)run=x;continue;}
                          if(run>=0){
                            int length=Math.Min(x,entry.Width)-run;
                            ImagePart(g,source,new Rectangle(entry.X+run,entry.Y+y,length,h),new Rectangle(run,y,length,h),1);run=-1;
                          }
                          if(w>0&&delta>-.055f){
                            float a=DockV2.Smooth((delta+.055f)/.11f);
                            ImagePart(g,source,new Rectangle(entry.X+x,entry.Y+y,w,h),new Rectangle(x,y,w,h),a);
                          }
                        }
                      }
                    }
                    var save=g.Save();
                    {
                     var interior=visual;g.SetClip(interior);
                     float max=1;foreach(var pt in new[]{new Point(target.Left,target.Top),new Point(target.Right,target.Top),new Point(target.Left,target.Bottom),new Point(target.Right,target.Bottom)}){float dx=pt.X-originalRing.X,dy=pt.Y-originalRing.Y;max=Math.Max(max,(float)Math.Sqrt(dx*dx+dy*dy));}
                     float wave=Math.Max(0,(q-.12f)/.88f)*1.18f;int step=8;var frontier=new System.Collections.Generic.List<Rectangle>();
                     for(int yy=0;yy<target.Height;yy+=step){int bh=Math.Min(step,target.Height-yy),run=-1,last=-1;
                       for(int xx=0;xx<target.Width;xx+=step){int bw=Math.Min(step,target.Width-xx);bool reveal=false;
                         if(bw>0){var r=new Rectangle(target.X+xx,target.Y+yy,bw,bh);if(interior.IntersectsWith(r)){
                           float dx=r.Left+bw*.5f-originalRing.X,dy=r.Top+bh*.5f-originalRing.Y;float age=wave-(float)Math.Sqrt(dx*dx+dy*dy)/max-((xx/step*37+yy/step*17)%7)*.008f;reveal=age>=.105f;
                           if(age>=-.015f&&age<.105f&&q>.015f&&q<.985f){int k=age<.03f?3:age<.065f?5:7;int pad=(step-k)/2;frontier.Add(new Rectangle(r.X+pad,r.Y+pad,Math.Min(k,bw),Math.Min(k,bh)));}}}
                         if(reveal){if(run<0)run=xx;last=xx+bw;}
                         else if(run>=0){var dest=new Rectangle(target.X+run,target.Y+yy,last-run,bh);var cs=g.CompositingMode;g.CompositingMode=CompositingMode.SourceCopy;ImagePart(g,panel,dest,new Rectangle(run,yy,last-run,bh),1);g.CompositingMode=cs;run=-1;}
                       }
                       if(run>=0){var dest=new Rectangle(target.X+run,target.Y+yy,last-run,bh);var cs=g.CompositingMode;g.CompositingMode=CompositingMode.SourceCopy;ImagePart(g,panel,dest,new Rectangle(run,yy,last-run,bh),1);g.CompositingMode=cs;}
                     }
                     int phaseX=(Math.Max(400,target.Width)-target.Width)/2-target.X,phaseY=(Math.Max(400,target.Height)-target.Height)/2-target.Y;
                     foreach(var r in frontier){StarSkin.F(g,((r.X+phaseX)/8+(r.Y+phaseY)/8)%3==0?StarSkin.Cyan:((r.X+phaseX)/8+(r.Y+phaseY)/8)%3==1?StarSkin.C(0xda83fb):StarSkin.C(0x9868da),r.X,r.Y,r.Width,r.Height);if(r.Width>=5){StarSkin.F(g,StarSkin.C(0xeac9ff),r.X,r.Y,r.Width-1,1);StarSkin.F(g,StarSkin.C(0x7547aa),r.X,r.Bottom-1,r.Width,1);}}
                    }g.Restore(save);
                    return result;
                }
                float v=Math.Min(1,p.Shell);
                float sourceScale=sourceZoom>0?sourceZoom:sourceRadius/36f;
                var sourceRect=new RectangleF(6*sourceScale,4*sourceScale,shell.Width-12*sourceScale,shell.Height-16*sourceScale);
                var sourceSurface=new RectangleF(entry.X+sourceRect.X,entry.Y+sourceRect.Y,sourceRect.Width,sourceRect.Height);
                var shape=DedicatedPanelGeometry.Lerp(sourceSurface,target,p.Shell);
                shape.Inflate(-5*p.Press,-3*p.Press);
                float sourceR=Math.Max(.5f,Math.Min(sourceCorner*sourceScale,Math.Min(sourceSurface.Width,sourceSurface.Height)/2-.5f));
                float radius=DedicatedPanelGeometry.Mix(sourceR,28*target.Width/380f,v);
                using(var clip=TransitionOutline(shape,radius,sourceTheme,v,sourceScale)){
                    // One antialiased silhouette throughout. Keep the source material under
                    // the interpolated destination fill instead of reducing both
                    // separately (the alpha dip made the second edge prominent).
                    ImageAlphaOutline(g,shell,shape,sourceRect,1,clip);
                    if(panelBackdrop!=null)ImageAlphaOutline(g,panelBackdrop,shape,new RectangleF(0,0,panelBackdrop.Width,panelBackdrop.Height),v,clip);
                    else using(var fill=new SolidBrush(Color.FromArgb((int)(255*v),finalColor)))g.FillPath(fill,clip);
                    g.SetClip(clip); // Interior controls only, not outer shape coverage.
                    // Reveal the actual WinForms groups, never text or controls invented by the animation.
                    if(audioLayers!=null)audioLayers.Paint(g,shape,p);
                    else for(int i=0;i<sections.Length;i++){
                        // Reveal native content on the travelling card, never a
                        // stationary picture of the outer target border. The
                        // inset excludes the native window's rounded perimeter;
                        // the single moving clip is authoritative for all art.
                        var interior=new RectangleF(6,6,Math.Max(1,panel.Width-12),Math.Max(1,panel.Height-12));
                        var src=RectangleF.Intersect(sections[i],interior);
                        if(i==0){
                            // The title can already read while the selected icon
                            // travels. Reveal header details once the moving ring
                            // has passed their horizontal lane (avoids text under
                            // the keyboard/third-device glyph).
                            float headerTop=Math.Max(src.Top,Math.Min(src.Bottom,headerRing.Y-target.Y-1.43f*targetRadius));
                            var title=RectangleF.FromLTRB(src.Left,src.Top,src.Right,headerTop);
                            var summary=RectangleF.FromLTRB(src.Left,headerTop,src.Right,src.Bottom);
                            ImageAlpha(g,panelWithoutRing??panel,new RectangleF(shape.X+title.X,shape.Y+title.Y,title.Width,title.Height),title,p.A0);
                            float detail=p.A0*DockV2.Smooth((p.Ring-.64f)/.30f);
                            ImageAlpha(g,panelWithoutRing??panel,new RectangleF(shape.X+summary.X,shape.Y+summary.Y,summary.Width,summary.Height),summary,detail);
                        }else{
                            var dst=new RectangleF(shape.X+src.X,shape.Y+src.Y,src.Width,src.Height);
                            ImageAlpha(g,panelWithoutRing??panel,dst,src,p.Section(i));
                        }
                    }
                    // Restore the white card where the moving ring lands; the ring itself is one continuous object.
                    float cardAlpha=p.A0;
                    if(panelWithoutRing==null&&cardAlpha>0)using(var brush=new SolidBrush(Color.FromArgb((int)(cardAlpha*255),Color.White)))
                        g.FillEllipse(brush,shape.X+(headerRing.X-target.X)-targetRadius-5,shape.Y+(headerRing.Y-target.Y)-targetRadius-5,2*targetRadius+10,2*targetRadius+10);
                    ImageAlpha(g,others,entry,new RectangleF(0,0,others.Width,others.Height),p.Others,context.Audio);
                }
                g.ResetClip();
                // The source artwork and destination fill share the moving
                // outline above. Do not add another white contour on top.
                var center=DedicatedPanelGeometry.Lerp(originalRing,headerRing,p.Ring);
                float ringRadius=DedicatedPanelGeometry.Mix(sourceRadius*(1-.15f*p.Press)+p.Rebound*sourceRadius/36f,targetRadius,p.Ring);
                center.X=Math.Max(shape.Left+ringRadius+3,Math.Min(center.X,shape.Right-ringRadius-3));
                center.Y=Math.Max(shape.Top+ringRadius+3,Math.Min(center.Y,shape.Bottom-ringRadius-3));
                // Crop from the exact painted original theme and morph to the exact native header glyph.
                var srcRing=new RectangleF(0,0,selected.Width,selected.Height);
                float sourceExtent=selected.Width/2f*ringRadius/Math.Max(1,sourceRadius);
                var dstRing=new RectangleF(center.X-sourceExtent,center.Y-sourceExtent,sourceExtent*2,sourceExtent*2);
                ImageAlpha(g,selected,dstRing,srcRing,1-p.Ring,context.Audio);
                if(nativeRing!=null){
                    float extent=nativeRing.Width/2f*ringRadius/Math.Max(1,targetRadius);
                    ImageAlpha(g,nativeRing,new RectangleF(center.X-extent,center.Y-extent,2*extent,2*extent),new RectangleF(0,0,nativeRing.Width,nativeRing.Height),p.Ring,context.Audio);
                }else Ring(g,context,center,ringRadius,p.Ring,Ink,Teal);
                if(p.Ripple<.999f)using(var halo=new Pen(Color.FromArgb((int)(195*(1-p.Ripple)),context.RingAccent.IsEmpty?(luxuryTheme==0?Color.FromArgb(137,255,213):LuxuryMiniSkin.Gold(luxuryTheme)):context.RingAccent),Math.Max(1,3*(1-p.Ripple)))){
                    float rr=ringRadius+3+15*p.Ripple;g.DrawEllipse(halo,center.X-rr,center.Y-rr,rr*2,rr*2);
                }
                // No fabricated moving percentage or audio text: the source stays in others, the destination is native.
            }
            // Converge on the exact native/surface images, including controls, glyphs,
            // shadow and text. No single tick switches between two different drawings.
            float native=ToNative(p),original=ToSource(p);
            TransitionEndpoint.Crossfade(result,canvas.Size,panel,new Point(target.X-canvas.X,target.Y-canvas.Y),native);
            TransitionEndpoint.Crossfade(result,canvas.Size,source,new Point(entry.X-canvas.X,entry.Y-canvas.Y),original);
            return result;
        }
    }
    internal sealed class DedicatedOverlay:Form {
        internal event Action Pressed;
        protected override bool ShowWithoutActivation {get{return true;}}
        protected override CreateParams CreateParams {get{var p=base.CreateParams;p.ExStyle|=0x80000|0x08000000|0x80;return p;}}
        internal DedicatedOverlay(Rectangle canvas){StartPosition=FormStartPosition.Manual;FormBorderStyle=FormBorderStyle.None;ShowInTaskbar=false;TopMost=true;Bounds=canvas;}
        protected override void OnMouseDown(MouseEventArgs e){base.OnMouseDown(e);if(e.Button==MouseButtons.Left){var callback=Pressed;if(callback!=null)callback();}}
        internal void Draw(DockDib dib,Rectangle canvas){if(!dib.Present(Handle,canvas))throw new System.ComponentModel.Win32Exception();if(!Visible)Show();}
    }
}








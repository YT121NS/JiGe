using System;
using System.Drawing;
using System.Collections.Generic;
using System.Linq;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Runtime.CompilerServices;
using System.Windows.Forms;

namespace JiGe {
    // Memory-only local compositor. Read only the rectangle occupied by our own widget.
    // The DWM compositor can include layered widgets even without CAPTUREBLT. Reverse our exact last presented layer.
    internal sealed class GlassInkZone {
        internal readonly string Id;
        internal readonly RectangleF Unit;
        internal GlassInkZone(string id,RectangleF unit){Id=id;Unit=unit;}
        internal static GlassInkZone Around(string id,float x,float y,float halfWidth,float above,float below,float width,float height){
            return new GlassInkZone(id,new RectangleF((x-halfWidth)/Math.Max(1,width),(y-above)/Math.Max(1,height),2*halfWidth/Math.Max(1,width),(above+below)/Math.Max(1,height)));
        }
    }
    // Independently hysteretic per-device ink. Strong, verified scene changes
    // commit immediately; ambiguous boundary crossings need a second sample.
    internal sealed class GlassTileInk {
        internal const int BlendMs=170;
        float start,target;
        DateTime at,last,candidateAt;float candidate;
        bool initialized;
        internal bool Running(DateTime now){return initialized&&start!=target&&(now-at).TotalMilliseconds<BlendMs;}
        float Value(DateTime now){return DockV2.Mix(start,target,DockV2.Smooth((float)(now-at).TotalMilliseconds/BlendMs));}
        internal Color ColorAt(DateTime now){float v=Value(now);return ThemeCatalog.Blend(Color.White,Color.FromArgb(28,36,44),v);}
        internal bool Observe(double mean,double bright,double dark,DateTime now,bool allow,bool animate){
            if(!initialized){initialized=true;start=target=0;at=now;}
            if(!allow){candidateAt=DateTime.MinValue;last=now;return false;}
            float next=mean>=182&&bright>=.56?1f:mean<=168||bright<.44?0f:target;
            bool strong=next==1?mean>=205&&bright>=.70:mean<=142&&dark>=.55;
            if((now-last).TotalMilliseconds>500||next==target){candidateAt=DateTime.MinValue;}
            last=now;
            if(next==target)return false;
            if(!strong){
                if(candidateAt==DateTime.MinValue||candidate!=next){candidate=next;candidateAt=now;return false;}
                if((now-candidateAt).TotalMilliseconds<55)return false;
            }
            start=animate?Value(now):next;target=next;at=now;candidateAt=DateTime.MinValue;return true;
        }
        internal bool Finish(DateTime now){if(start==target||(now-at).TotalMilliseconds<BlendMs)return false;start=target;return true;}
        internal void Miss(){candidateAt=DateTime.MinValue;}
        internal bool Expire(DateTime now,bool allow,bool animate){
            if(!allow||target==0||(now-last).TotalMilliseconds<900)return false;
            start=animate?Value(now):0;target=0;at=now;candidateAt=DateTime.MinValue;return true;
        }
        internal DateTime Last {get{return last;}}
    }
    internal sealed class DesktopGlass : IDisposable {
        Bitmap frame;
        readonly GlassSourceCapture capture=new GlassSourceCapture();
        internal int CaptureAttempts {get;private set;}
        internal long CaptureTicks {get;private set;}
        readonly Dictionary<string,GlassTileInk> inks=new Dictionary<string,GlassTileInk>(StringComparer.Ordinal);
        GlassInkZone[] zones=new GlassInkZone[0];bool localInk;
        double[] luma;
        internal void SetZones(GlassInkZone[] next,bool useLocal){
            localInk=useLocal;zones=next??new GlassInkZone[0];
            if(!useLocal)inks.Clear();
        }
        internal Color DeviceForeground(string id){
            if(!localInk)return Color.Empty;
            GlassTileInk s;return id!=null&&inks.TryGetValue(id,out s)?s.ColorAt(DateTime.UtcNow):Color.White;
        }
        internal static bool MeasureZone(double[] values,int width,int height,RectangleF unit,out double mean,out double bright,out double dark){
            int left=Math.Max(0,(int)Math.Floor(unit.Left*width)),top=Math.Max(0,(int)Math.Floor(unit.Top*height));
            int right=Math.Min(width,(int)Math.Ceiling(unit.Right*width)),bottom=Math.Min(height,(int)Math.Ceiling(unit.Bottom*height));
            double sum=0,weight=0,l=0,d=0;
            for(int y=top;y<bottom;y++)for(int x=left;x<right;x++){
                double p=values[y*width+x];sum+=p;weight++;
                if(p>175)l++;if(p<139)d++;
            }
            mean=weight>0?sum/weight:0;bright=weight>0?l/weight:0;dark=weight>0?d/weight:0;
            return weight>=8;
        }
        internal bool ObserveZones(double[] values,int width,int height,DateTime now,bool allow,bool animate){
            if(!localInk)return false;
            bool changed=false;
            foreach(var zone in zones){
                if(zone==null||String.IsNullOrEmpty(zone.Id))continue;
                double mean,bright,dark;if(!MeasureZone(values,width,height,zone.Unit,out mean,out bright,out dark))continue;
                GlassTileInk s;if(!inks.TryGetValue(zone.Id,out s)){s=new GlassTileInk();inks[zone.Id]=s;}
                changed|=s.Observe(mean,bright,dark,now,allow,animate);
            }
            if(inks.Count>48){foreach(var id in inks.Where(p=>(now-p.Value.Last).TotalSeconds>20).Select(p=>p.Key).ToArray())inks.Remove(id);}
            return changed;
        }
        internal void Attach(IntPtr hwnd,bool enabled){capture.Attach(hwnd,enabled);if(!enabled){captureMisses=0;Clear();inks.Clear();localInk=false;sampledContrast=false;nextAt=DateTime.MinValue;}}
        Rectangle lastBounds;
        DateTime nextAt;
        ulong lastKey;
        int lastBlur=-1; bool lastSharp; int attemptedBlur=-1; bool attemptedSharp; DateTime frameAt; int captureMisses;
        float contrastStart,contrastTarget;
        DateTime contrastAt;
        bool sampledContrast; bool strictGlassProfile;
        float candidate; DateTime candidateAt, lastContrastSample;
        internal static bool DarkGlyph(double luminance,bool wasDark) {return luminance>(wasDark?145:185);}
        internal bool ContrastAnimating {get{return (!localInk && sampledContrast && contrastStart!=contrastTarget && (DateTime.UtcNow-contrastAt).TotalMilliseconds<280) || (localInk&&inks.Values.Any(s=>s.Running(DateTime.UtcNow)));}}
        float ContrastValue(DateTime now) {return DockV2.Mix(contrastStart,contrastTarget,DockV2.Smooth((float)(now-contrastAt).TotalMilliseconds/280));}
        internal Color Foreground {
            get {
                if(!sampledContrast)return Color.Empty;
                float v=ContrastValue(DateTime.UtcNow);
                return Color.FromArgb((int)DockV2.Mix(255,28,v),(int)DockV2.Mix(255,36,v),(int)DockV2.Mix(255,44,v));
            }
        }
        // Movement endpoints own a new physical scene. Request one immediate
        // fresh sample rather than waiting for the previous geometry's timer.
        internal void RequestFreshSample(){nextAt=DateTime.MinValue;captureMisses=0;}
        internal Image Frame { get { return frame; } }
        internal double SampleLuminance {get;private set;}
        internal bool UpdateContrast(double mean,double lightFraction,double darkFraction,DateTime now,bool allowChange=true,bool animate=true,bool glassProfile=false) {
            SampleLuminance=mean;
            if(strictGlassProfile!=glassProfile){strictGlassProfile=glassProfile;sampledContrast=false;candidateAt=DateTime.MinValue;}
            // Color classification uses the unobstructed central scene and majority,
            // not isolated white text, small highlights, bright glass rim or corners.
            // Glass defaults white. Only a genuinely bright majority commits dark; midtones return white irrespective of the dark-pixel fraction.
            float next=glassProfile?(mean>=190 && lightFraction>=.66?1f:mean<=175 || lightFraction<.52?0f:(sampledContrast?contrastTarget:0f)):
                (mean>=185 && lightFraction>=.66?1f:mean<=165 || lightFraction<.48?0f:(sampledContrast?contrastTarget:0f));
            if(!sampledContrast){contrastStart=contrastTarget=glassProfile?0f:next;contrastAt=now;sampledContrast=true;candidateAt=glassProfile&&next==1?now:DateTime.MinValue;candidate=next;lastContrastSample=now;return true;}
            if(!allowChange||next==contrastTarget){candidateAt=DateTime.MinValue;lastContrastSample=now;return false;}
            if(candidateAt==DateTime.MinValue||candidate!=next||(now-lastContrastSample).TotalMilliseconds>1250){candidate=next;candidateAt=now;}
            lastContrastSample=now;
            // Require sustained support in ordinary rendering, never a single hover or minor movement.
            if((now-candidateAt).TotalMilliseconds<(glassProfile&&next==0?400:620))return false;
            contrastStart=animate?ContrastValue(now):next;contrastTarget=next;contrastAt=now;candidateAt=DateTime.MinValue;return true;
        }
        internal bool RestoreWhiteIfStale(DateTime now,bool allowChange=true,bool animate=true) {
            if(!sampledContrast||!allowChange||contrastTarget==0||(now-lastContrastSample).TotalMilliseconds<1800)return false;
            contrastStart=animate?ContrastValue(now):0f;contrastTarget=0f;contrastAt=now;candidateAt=DateTime.MinValue;return true;
        }
        internal bool CommitContrastEndpoint(DateTime now){
            bool changed=false;if(sampledContrast&&contrastStart!=contrastTarget&&(now-contrastAt).TotalMilliseconds>=280){contrastStart=contrastTarget;changed=!localInk;}
            if(localInk)foreach(var s in inks.Values)changed|=s.Finish(now);
            return changed;
        }
        internal bool Refresh(Rectangle bounds,bool enabled,DateTime now,int blur=0,bool sharpGlass=false,bool allowContrast=true,bool animateContrast=true) {
            // If a slow paint crosses the interpolation deadline, commit exactly
            // one endpoint repaint; a getter sampling white does not prove the
            // previous DWM frame was actually white.
            bool endpoint=CommitContrastEndpoint(now);
            bool profileChanged=enabled&&strictGlassProfile!=sharpGlass;
            if(profileChanged){captureMisses=0;
                strictGlassProfile=sharpGlass;sampledContrast=false;candidateAt=DateTime.MinValue;nextAt=DateTime.MinValue;Clear();
            }
            if(!enabled){captureMisses=0;
                bool removed=Clear();bool hadContrast=sampledContrast||inks.Count>0;inks.Clear();sampledContrast=false;candidateAt=DateTime.MinValue;nextAt=DateTime.MinValue;
                return removed||hadContrast||profileChanged||endpoint;
            }
            if(bounds.Width<8 || bounds.Height<8)return HandleCaptureMiss(bounds,now,allowContrast,animateContrast)||profileChanged||endpoint;
            if(now<nextAt && attemptedBlur==blur && attemptedSharp==sharpGlass)return (captureMisses>0&&HandleCaptureMiss(bounds,now,allowContrast,animateContrast))||endpoint;
            attemptedBlur=blur;attemptedSharp=sharpGlass;
            nextAt=now.AddMilliseconds(localInk?70:sharpGlass?155:350);
            int divisor=2,limit=280;
            int w=Math.Max(4,Math.Min(limit,bounds.Width/divisor));
            int h=Math.Max(4,Math.Min(limit,bounds.Height/divisor));
            using(var sample=new Bitmap(w,h,PixelFormat.Format24bppRgb)) {
                    long begin=System.Diagnostics.Stopwatch.GetTimestamp();CaptureAttempts++;bool captured=capture.Capture(bounds,sample);
                    CaptureTicks+=System.Diagnostics.Stopwatch.GetTimestamp()-begin;
                    if(!captured){captureMisses=Math.Min(3,captureMisses+1);if(captureMisses<=2)nextAt=now.AddMilliseconds(70);return HandleCaptureMiss(bounds,now,allowContrast,animateContrast)||profileChanged||endpoint;}
                    frameAt=now; captureMisses=0;
                    if(localInk&&(luma==null||luma.Length<w*h))luma=new double[w*h];
                    double lum=0,total=0,light=0,dark=0; ulong key=14695981039346656037UL ^ (sharpGlass?1UL:0UL);
                    var locked=sample.LockBits(new Rectangle(0,0,w,h),ImageLockMode.ReadOnly,PixelFormat.Format24bppRgb);
                    try {
                        var row=new byte[w*3];
                        for(int y=0;y<h;y++){
                            Marshal.Copy(IntPtr.Add(locked.Scan0,y*locked.Stride),row,0,row.Length);
                            for(int x=0;x<w;x++){
                                int p=x*3,b=row[p],g=row[p+1],r=row[p+2];
                                double yLum=.2126*r+.7152*g+.0722*b;if(localInk)luma[y*w+x]=yLum;
                                // A soft interior mask excludes empty window padding and corners.
                                double px=(x+.5)/w,py=(y+.5)/h;
                                double weight=px>.10&&px<.90&&py>.14&&py<.82?1:.12;
                                lum+=weight*yLum;total+=weight;
                                if(yLum>(sharpGlass?175:174))light+=weight;if(yLum<139)dark+=weight;
                                key=unchecked((key^(uint)(((r<<16)|(g<<8)|b)&0x00F8F8F8))*1099511628211UL);
                            }
                        }
                    }finally{sample.UnlockBits(locked);}
                    bool contrastChanged=UpdateContrast(lum/total,light/total,dark/total,now,allowContrast,animateContrast,sharpGlass);
                    if(localInk)contrastChanged=ObserveZones(luma,w,h,now,allowContrast,animateContrast);
                    if(localInk&&!sharpGlass&&blur==0){bool removed=Clear();return contrastChanged||endpoint||removed;}
                    if(frame!=null && key==lastKey && bounds==lastBounds && lastBlur==blur && lastSharp==sharpGlass) return contrastChanged||endpoint;
                    var next=new Bitmap(w,h,PixelFormat.Format24bppRgb);
                    using(var paint=Graphics.FromImage(next)) {
                        paint.InterpolationMode=InterpolationMode.HighQualityBicubic;
                        using(var edge=new ImageAttributes()) {
                            edge.SetWrapMode(WrapMode.TileFlipXY);
                            paint.DrawImage(sample,new Rectangle(0,0,next.Width,next.Height),0,0,w,h,GraphicsUnit.Pixel,edge);
                        }
                    }
                    Clear(); frame=next; lastBounds=bounds; lastKey=key;lastBlur=blur;lastSharp=sharpGlass;
                    return true;
                }

        }
        internal static bool ShouldDiscardFrame(Rectangle captured,Rectangle current,DateTime last,DateTime now,bool sharp){
            double age=Math.Max(0,(now-last).TotalMilliseconds);
            // A move can briefly race the compositor. Hold a real, recent sample through
            // at most a couple of sampling ticks; never promote it to newly captured data.
            return age>=(captured!=current?(sharp?210:250):(sharp?300:500));
        }
        bool HandleCaptureMiss(Rectangle bounds,DateTime now,bool allowContrast,bool animateContrast){
            // Hold only a strictly bounded recent real sample during the DWM transition.
            // Optical pixels belong to the covered scene at the moment of
            // capture, never paint an old wallpaper over a newly opened app.
            bool dropped=frame!=null&&ShouldDiscardFrame(lastBounds,bounds,frameAt,now,strictGlassProfile)&&Clear();
            candidateAt=DateTime.MinValue;
            bool localChanged=false;if(localInk)foreach(var s in inks.Values){s.Miss();localChanged|=s.Expire(now,allowContrast,animateContrast);}
            return RestoreWhiteIfStale(now,allowContrast,animateContrast)||dropped||localChanged;
        }
        bool Clear() {if(frame==null)return false; frame.Dispose(); frame=null; return true;}
        public void Dispose() {capture.Dispose();Clear();}
    }
    // Native V3 material translated from 02-Windows/Art.cs. Its signed rounded
    // distance defines a continuous perimeter, not a cursor-centred magnifier.
    // The layer contains only the altered component of the sampled background;
    // unchanged raw wallpaper stays transparent and is composited by Windows.
    internal static class GlassLens {
        sealed class Pixels {
            internal readonly int W,H;
            internal readonly int[] Data; int[] blur,work; int blurRadius=-1;
            internal Pixels(Image image) {
                W=Math.Max(2,Math.Min(280,image.Width));H=Math.Max(2,Math.Min(280,image.Height));
                using(var bitmap=new Bitmap(W,H,PixelFormat.Format32bppArgb)) {
                    using(var g=Graphics.FromImage(bitmap)) {
                        g.InterpolationMode=InterpolationMode.HighQualityBicubic;
                        using(var a=new ImageAttributes()){a.SetWrapMode(WrapMode.TileFlipXY);g.DrawImage(image,new Rectangle(0,0,W,H),0,0,image.Width,image.Height,GraphicsUnit.Pixel,a);}
                    }
                    var b=bitmap.LockBits(new Rectangle(0,0,W,H),ImageLockMode.ReadOnly,PixelFormat.Format32bppArgb);
                    try {Data=new int[W*H];for(int y=0;y<H;y++)Marshal.Copy(IntPtr.Add(b.Scan0,y*b.Stride),Data,y*W,W);}
                    finally {bitmap.UnlockBits(b);}
                }
            }
            internal int[] GetBlur(int strength) {
                strength=Math.Max(0,Math.Min(100,strength));
                if(strength==0)return Data;
                // Radius and contribution both rise from zero to 100; radius varies in physical
                // proportions rather than changing sharp capture resolution.
                int radius=Math.Max(1,(int)Math.Round(Math.Min(W,H)*(.006+.154*strength/100.0)));
                if(blurRadius==radius && blur!=null)return blur;
                if(blur==null){blur=new int[Data.Length];work=new int[Data.Length];}
                Array.Copy(Data,blur,Data.Length);
                for(int pass=0;pass<3;pass++){Box(blur,work,radius,true);Box(work,blur,radius,false);}
                blurRadius=radius;return blur;
            }
            void Box(int[] src,int[] dst,int radius,bool horizontal){
                int axis=horizontal?W:H,other=horizontal?H:W,span=2*radius+1;
                for(int p=0;p<other;p++){
                    int r=0,g=0,b=0;
                    for(int q=-radius;q<=radius;q++){
                        int k=Math.Max(0,Math.Min(axis-1,q));int c=src[horizontal?p*W+k:k*W+p];
                        r+=(c>>16)&255;g+=(c>>8)&255;b+=c&255;
                    }
                    for(int x=0;x<axis;x++){
                        dst[horizontal?p*W+x:x*W+p]=unchecked((int)0xff000000)|(r/span<<16)|(g/span<<8)|b/span;
                        int lo=Math.Max(0,x-radius),hi=Math.Min(axis-1,x+radius+1);
                        int a=src[horizontal?p*W+lo:lo*W+p],c=src[horizontal?p*W+hi:hi*W+p];
                        r+=((c>>16)&255)-((a>>16)&255);g+=((c>>8)&255)-((a>>8)&255);b+=(c&255)-(a&255);
                    }
                }
            }
        }
        struct Cell {
            internal float U,V,X,Y,Nx,Ny,Depth,Cover,Bend,Light;
        }
        // One reusable geometry cache per drawing thread. A moving pointer cannot allocate
        // or rebuild the geometry; resizing a dock updates it in-place.
        sealed class Geometry {
            internal Cell[] Cells=new Cell[0];
            float width,height,radius;int w,h;bool liquid;
            internal void Prepare(float dw,float dh,float r,int pw,int ph,bool water) {
                if(width==dw&&height==dh&&radius==r&&w==pw&&h==ph&&liquid==water)return;
                width=dw;height=dh;radius=r;w=pw;h=ph;liquid=water;
                int n=w*h;if(Cells.Length<n)Cells=new Cell[n];
                // Reference constants are physical pixels at 150% DPI. Transform our
                // DIPs into that base space so the edge width is identical across DPI.
                float rw=dw*1.5f,rh=dh*1.5f,halfW=rw*.5f,halfH=rh*.5f,rr=r*1.5f;
                float softness=Math.Max(.5f,Math.Max(rw/w,rh/h)*.48f);
                for(int j=0;j<h;j++){
                    float y=(j+.5f)*rh/h-halfH,ay=Math.Abs(y)-halfH+rr;
                    for(int i=0;i<w;i++){
                        float x=(i+.5f)*rw/w-halfW,ax=Math.Abs(x)-halfW+rr;
                        float a=Math.Max(0,ax),b=Math.Max(0,ay),len=(float)Math.Sqrt(a*a+b*b);
                        float d=rr-len-Math.Min(0,Math.Max(ax,ay));
                        var c=new Cell{U=(i+.5f)/w,V=(j+.5f)/h,X=x,Y=y,Depth=d,Cover=Sat((d+softness)/(2*softness))};
                        if(c.Cover<=0){Cells[j*w+i]=c;continue;}
                        c.Nx=Math.Sign(x)*(len>0?a/len:ax>ay?1:0);c.Ny=Math.Sign(y)*(len>0?b/len:ax>ay?0:1);
                        float key=Math.Max(0,-.56f*c.Nx-.83f*c.Ny),rim=Math.Abs(.65f*c.Nx+.76f*c.Ny);
                        float u=x/Math.Max(1,halfW)*174,v=y/Math.Max(1,halfH)*108;
                        if(water){
                            c.Bend=14*Bell((d-3)/14);
                            c.Light=.060f+.11f*key*Bell((d-4)/9)+(.11f+.39f*rim)*Bell((d-.7f)/1.25f)+.095f*(1-key)*Bell((d-5)/4.5f)*rim+.035f*Bell((d-13)/8)*rim;
                            c.Light+=.18f*Bell((d-5)/5)*Bell((u+132)/43)*Sat(-c.Ny)+.14f*Bell((d-4)/5)*Bell((u-126)/48)*Sat(c.Ny);
                        }else {
                            // White glass is genuine shallow optical glass, not a translucent cover.
                            // 5.4 physical pixels at 150% DPI, smoothly tapered to a clear center.
                            c.Bend=5.4f*Bell((d-2.7f)/7.2f);
                            c.Light=.29f-.00028f*v+.023f*Bell((v+48)/48)+(.12f+.22f*rim)*Bell((d-.7f)/.95f)+.048f*key*Bell((d-2.8f)/4.8f)+.025f*(1-key)*rim*Bell((d-3.2f)/4.2f);
                        }
                        Cells[j*w+i]=c;
                    }
                }
            }
        }
        static readonly ConditionalWeakTable<Image,Pixels> samples=new ConditionalWeakTable<Image,Pixels>();
        [ThreadStatic]static Geometry geometry;
        [ThreadStatic]static int[] buffer;
        static float Sat(float x){return Math.Max(0,Math.Min(1,x));}
        static float Bell(float x){return (float)Math.Exp(-x*x);}
        static int Blend(int a,int b,int shift,float t){return (int)(((a>>shift)&255)*(1-t)+((b>>shift)&255)*t+.5f);}
        static int Sample(Pixels src,int[] values,float x,float y){
            x=Sat(x)*(src.W-1);y=Sat(y)*(src.H-1);
            int i=(int)x,j=(int)y,k=Math.Min(i+1,src.W-1),l=Math.Min(j+1,src.H-1);
            int a=values[j*src.W+i],b=values[j*src.W+k],c=values[l*src.W+i],d=values[l*src.W+k];
            float fx=x-i,fy=y-j;
            int r=(int)(Blend(a,b,16,fx)*(1-fy)+Blend(c,d,16,fx)*fy+.5f);
            int g=(int)(Blend(a,b,8,fx)*(1-fy)+Blend(c,d,8,fx)*fy+.5f);
            int bl=(int)(Blend(a,b,0,fx)*(1-fy)+Blend(c,d,0,fx)*fy+.5f);
            return (r<<16)|(g<<8)|bl;
        }
        static int Channel(Pixels p,float x,float y,int shift){
            x=Sat(x)*(p.W-1);y=Sat(y)*(p.H-1);
            int i=(int)x,j=(int)y,k=Math.Min(i+1,p.W-1),l=Math.Min(j+1,p.H-1);float fx=x-i,fy=y-j;
            return (int)(Blend(p.Data[j*p.W+i],p.Data[j*p.W+k],shift,fx)*(1-fy)+Blend(p.Data[l*p.W+i],p.Data[l*p.W+k],shift,fx)*fy+.5f);
        }
        internal static Bitmap BlurredBackdrop(Image image,int strength) {
            if(image==null||strength<=0)return null;
            var src=samples.GetValue(image,x=>new Pixels(x));var data=src.GetBlur(strength);
            var result=new Bitmap(src.W,src.H,PixelFormat.Format32bppArgb);
            var bits=result.LockBits(new Rectangle(0,0,src.W,src.H),ImageLockMode.WriteOnly,PixelFormat.Format32bppArgb);
            try{for(int y=0;y<src.H;y++)Marshal.Copy(data,y*src.W,IntPtr.Add(bits.Scan0,y*bits.Stride),src.W);}
            finally{result.UnlockBits(bits);}
            return result;
        }
        internal static Bitmap Render(Image image,float width,float height,float radius,float strength,bool liquid,PointF motion=default(PointF),float energy=0,PointF pointer=default(PointF),RectangleF uv=default(RectangleF),int blurStrength=0){
            if(image==null||width<1||height<1)return null;
            if(uv.Width<=0||uv.Height<=0)uv=new RectangleF(0,0,1,1);
            strength=Sat(strength);energy=Sat(energy);
            radius=Math.Min(Math.Min(width,height)*.5f,Math.Max(1,radius));
            // Max 45k material pixels, adaptive to the actual aspect ratio. Rim path
            // is antialiased at the full output scale by the caller.
            float scale=Math.Min(1.5f,(float)Math.Sqrt(45000f/(width*height)));
            scale=Math.Min(scale,Math.Min(480f/width,480f/height));
            int w=Math.Max(2,(int)Math.Ceiling(width*scale)),h=Math.Max(2,(int)Math.Ceiling(height*scale)),count=w*h;
            if(geometry==null)geometry=new Geometry();geometry.Prepare(width,height,radius,w,h,liquid);
            if(buffer==null||buffer.Length<count)buffer=new int[count];
            var src=samples.GetValue(image,x=>new Pixels(x));
            float rw=width*1.5f,rh=height*1.5f,hw=rw/2,hh=rh/2;
            float mx=pointer.X*hw,my=pointer.Y*hh;
            float vx=Math.Max(-1,Math.Min(1,motion.X)),vy=Math.Max(-1,Math.Min(1,motion.Y));
            float blurAmount=(liquid?.84f:.88f)*(float)Math.Pow(Sat(blurStrength/100f),1.55);
            var blurredPixels=src.GetBlur(blurStrength);
            for(int i=0;i<count;i++){
                var c=geometry.Cells[i];if(c.Cover<=0||strength<.001f){buffer[i]=0;continue;}
                float rx=c.X-mx,ry=c.Y-my,sweep=rx+.38f*ry+.0009f*c.Y*c.Y,light=c.Light;
                float sx=0,sy=0;
                if(energy>.001f){
                    if(liquid){
                        float flow=energy*Bell(sweep/119f)*1.20f;
                        sx=flow*(vx*4.8f+mx*.012f);sy=flow*(vy*4.8f+my*.019f+3.5f*sweep/92);
                        light+=energy*(.106f*Bell((sweep+12)/76)+.047f*Bell((sweep-22)/39));
                        light+=.14f*Bell((c.Depth-4)/7)*energy*(Bell(rx/89)*Math.Abs(c.Ny)+Bell(ry/77)*Math.Abs(c.Nx)*Bell(rx/138));
                    }else {
                        // A flat white optical plate: smaller full-surface displacement, broad soft sheen.
                        // The shallow optical shoulder and low-amplitude movement distinguish it from liquid,
                        // not by a new rubber-like warp or a center mask.
                        float flow=energy*Bell(sweep/135f)*.42f;
                        sx=flow*(vx*4.8f+mx*.012f);
                        sy=flow*(vy*4.8f+my*.019f+3.5f*sweep/92);
                        light+=energy*(.048f*Bell((sweep+12)/110)+.016f*Bell((sweep-22)/62));
                        light+=.035f*Bell((c.Depth-3)/5)*energy*(Bell(rx/89)*Math.Abs(c.Ny)+Bell(ry/77)*Math.Abs(c.Nx)*Bell(rx/138));
                    }
                }
                light=Sat(light);float raw=1-light;
                float u=uv.X+c.U*uv.Width,v=uv.Y+c.V*uv.Height;
                int blurred=blurAmount>0?Sample(src,blurredPixels,u,v):0;
                // White/blur contribution can be composited exactly over live underlying
                // desktop without painting the raw 84% into an opaque picture.
                float aLight=light,aBlur=raw*blurAmount,aRefract=0;
                int rr=0,gg=0,bb=0;
                if(liquid){
                    float bend=c.Bend,delta=Math.Abs(bend)+Math.Abs(sx)+Math.Abs(sy);
                    // Unaltered center remains transparent; disturbed pixels retain the
                    // original reference's 96% refracted/4% blurred background.
                    aRefract=raw*(1-blurAmount)*.71f*(1-Bell(delta/3.9f));
                    if(aRefract>.0001f){
                        float dx=(c.Nx*bend+sx)/rw*uv.Width,dy=(c.Ny*bend+sy)/rh*uv.Height;
                        float cx=c.Nx*bend*.065f/rw*uv.Width,cy=c.Ny*bend*.065f/rh*uv.Height;
                        rr=Channel(src,u-dx-cx,v-dy-cy,16);gg=Channel(src,u-dx,v-dy,8);bb=Channel(src,u-dx+cx,v-dy+cy,0);
                    }
                }
                else {
                    float bend=c.Bend,delta=Math.Abs(bend)+Math.Abs(sx)+Math.Abs(sy);
                    // Smoothly mix the displaced sharp background only in the optical shoulder.
                    // The 84% raw center remains transparent, preserving the white skin's identity.
                    aRefract=raw*(1-blurAmount)*.71f*(1-Bell(delta/3.9f));
                    if(aRefract>.0001f){
                        float dx=(c.Nx*bend+sx)/rw*uv.Width,dy=(c.Ny*bend+sy)/rh*uv.Height;
                        int refracted=Sample(src,src.Data,u-dx,v-dy);
                        rr=(refracted>>16)&255;gg=(refracted>>8)&255;bb=refracted&255;
                    }
                }
                float weight=strength*c.Cover,alpha=(aLight+aBlur+aRefract)*weight;
                int a=(int)(255*alpha+.5f);
                // This is deliberately premultiplied ARGB: interpolation at an edge
                // cannot introduce black RGB from fully transparent pixels.
                int red=Math.Min(a,(int)((255*aLight+((blurred>>16)&255)*aBlur+rr*aRefract)*weight+.5f));
                int green=Math.Min(a,(int)((255*aLight+((blurred>>8)&255)*aBlur+gg*aRefract)*weight+.5f));
                int blue=Math.Min(a,(int)((255*aLight+(blurred&255)*aBlur+bb*aRefract)*weight+.5f));
                buffer[i]=(a<<24)|(red<<16)|(green<<8)|blue;
            }
            var result=new Bitmap(w,h,PixelFormat.Format32bppPArgb);
            var bits=result.LockBits(new Rectangle(0,0,w,h),ImageLockMode.WriteOnly,PixelFormat.Format32bppPArgb);
            try {for(int y=0;y<h;y++)Marshal.Copy(buffer,y*w,IntPtr.Add(bits.Scan0,y*bits.Stride),w);}
            finally {result.UnlockBits(bits);}
            return result;
        }
    }
}
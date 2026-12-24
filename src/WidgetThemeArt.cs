using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Reflection;

namespace JiGe {
    internal static partial class WidgetArt {
        static Color TC(int rgb){return ThemeCatalog.C(rgb);}
        static float Clamp01(float x){return Math.Max(0,Math.Min(1,x));}
        static float Bell(float x){return (float)Math.Exp(-x*x);}
        static readonly Lazy<Bitmap> oakTexture=new Lazy<Bitmap>(()=>LoadThemeTexture("JiGe.ThemeOak.png",false));
        static readonly Lazy<Bitmap> inkTexture=new Lazy<Bitmap>(()=>LoadThemeTexture("JiGe.ThemeInk.png",true));
        static readonly Lazy<Bitmap> feltTexture=new Lazy<Bitmap>(CreateFeltTexture);

        // Material textures are the small finished artwork, never a screenshot or baked device data.
        static Bitmap LoadThemeTexture(string resource,bool porcelain){
            using(var s=Assembly.GetExecutingAssembly().GetManifestResourceStream(resource)){
                if(s!=null)using(var src=new Bitmap(s))return new Bitmap(src);
            }
            var image=new Bitmap(348,216,PixelFormat.Format32bppPArgb);
            using(var g=Graphics.FromImage(image)){
                if(porcelain){
                    using(var b=new LinearGradientBrush(new Rectangle(0,0,348,216),TC(0xf2f9f4),TC(0xb6d9dd),LinearGradientMode.Vertical))g.FillRectangle(b,0,0,348,216);
                    for(int j=0;j<4;j++){
                        var p=new PointF[20];p[0]=new PointF(0,216);p[19]=new PointF(348,216);
                        for(int i=1;i<19;i++)p[i]=new PointF((i-1)*348/17f,142+j*19-(float)(43*Math.Abs(Math.Sin(i*.68+j))));
                        using(var b=new SolidBrush(Color.FromArgb(52+j*26,43,116,150)))g.FillPolygon(b,p);
                    }
                } else {
                    g.Clear(TC(0xd9ad78));
                    for(int x=0;x<348;x++){
                        using(var b=new SolidBrush(Color.FromArgb(Math.Max(0,Math.Min(255,32+(int)(24*Math.Sin(x*.43)+10*Math.Sin(x*.11)))),100,54,22)))
                            g.FillRectangle(b,x,0,1,216);
                    }
                }
            }
            return image;
        }
        static Bitmap CreateFeltTexture(){
            var image=new Bitmap(64,64,PixelFormat.Format32bppArgb);
            int seed=94;
            for(int j=0;j<64;j++)for(int i=0;i<64;i++){
                seed=(int)((long)seed*16807%2147483647);
                image.SetPixel(i,j,Color.FromArgb(seed%22,210,255,222));
            }
            return image;
        }
        internal static GraphicsPath ThemeOutline(RectangleF surface,float radius,int theme){
            if(theme!=6)return Rounded(surface.X,surface.Y,surface.Width,surface.Height,radius);
            var p=new GraphicsPath();
            float c=Math.Min(13,Math.Min(surface.Width,surface.Height)*.22f),d=c*.5f;
            float l=surface.Left,t=surface.Top,r=surface.Right,b=surface.Bottom;
            p.AddPolygon(new[]{new PointF(l+c,t),new PointF(r-d,t),new PointF(r,t+d),new PointF(r,b-c),
                new PointF(r-c,b),new PointF(l+d,b),new PointF(l,b-d),new PointF(l,t+c)});
            p.CloseFigure();return p;
        }
        static void ThemeTexture(Graphics g,RectangleF bounds,Bitmap image,float shrink,float alpha){
            using(var attr=new ImageAttributes()){
                var m=new ColorMatrix();m.Matrix33=alpha;attr.SetColorMatrix(m);
                using(var b=new TextureBrush(image,new Rectangle(0,0,image.Width,image.Height),attr)){
                    b.WrapMode=WrapMode.TileFlipXY;b.ScaleTransform(shrink,shrink);b.TranslateTransform(bounds.X/shrink,bounds.Y/shrink);
                    g.FillRectangle(b,bounds);
                }
            }
        }
        static float PorcelainWaterline(RectangleF surface){
            return surface.Top+Math.Min(144, surface.Height*(surface.Height>180?.52f:.76f));
        }
        static void DrawPorcelainWater(Graphics g,RectangleF surface,Bitmap ink,float alpha){
            float horizon=PorcelainWaterline(surface),skyHeight=horizon-surface.Top;
            var sky=new RectangleF(surface.Left,surface.Top,surface.Width,skyHeight);
            var water=new RectangleF(surface.Left,horizon,surface.Width,surface.Bottom-horizon);
            float sx=2f/3,sy=skyHeight/ink.Height;
            using(var attributes=new ImageAttributes()){
                var topMatrix=new ColorMatrix();topMatrix.Matrix33=alpha;attributes.SetColorMatrix(topMatrix);
                using(var skyBrush=new TextureBrush(ink,new Rectangle(0,0,ink.Width,ink.Height),attributes))
                using(var transform=new Matrix(sx,0,0,sy,surface.Left,surface.Top)){
                    skyBrush.WrapMode=WrapMode.TileFlipX;skyBrush.Transform=transform;g.FillRectangle(skyBrush,sky);
                }
                using(var wash=new LinearGradientBrush(water,Tint(TC(0x9ecbd5),(int)(255*alpha)),Tint(TC(0xe3f1f1),(int)(255*alpha)),LinearGradientMode.Vertical))g.FillRectangle(wash,water);
                // Reflect the same mountains into water, not a substitute texture.
                // The source's dark ridgeline meets its mirror at the waterline.
                float reflectedHeight=Math.Min(water.Height,skyHeight*.68f);
                var reflection=new RectangleF(water.Left,water.Top,water.Width,reflectedHeight);
                var reflectionMatrix=new ColorMatrix();reflectionMatrix.Matrix33=.9f*alpha;attributes.SetColorMatrix(reflectionMatrix);
                using(var waterBrush=new TextureBrush(ink,new Rectangle(0,0,ink.Width,ink.Height),attributes))
                using(var transform=new Matrix(sx,0,0,-sy*.68f,surface.Left,horizon+skyHeight*.68f)){
                    waterBrush.WrapMode=WrapMode.TileFlipX;waterBrush.Transform=transform;g.FillRectangle(waterBrush,reflection);
                }
                var terminal=ThemeCatalog.Blend(TC(0x9ecbd5),TC(0xe3f1f1),reflection.Height/water.Height);
                using(var veil=new LinearGradientBrush(reflection,Tint(terminal,0),Tint(terminal,(int)(255*alpha)),LinearGradientMode.Vertical))g.FillRectangle(veil,reflection);
                // Fine horizontal water ripples gently break up the mirror.
                using(var ripple=new Pen(Color.FromArgb((int)(8*alpha),238,249,247),.55f))
                    for(float y=horizon+3;y<surface.Bottom-3;y+=4.4f)g.DrawLine(ripple,surface.Left+4,y,surface.Right-4,y);
            }
        }
        static LinearGradientBrush Metal(RectangleF rect,float a=0,float b=0){
            var brush=new LinearGradientBrush(rect,Color.White,Color.Black,45+12*a-8*b);
            brush.InterpolationColors=new ColorBlend{
                Colors=new[]{TC(0x956334),TC(0xfff1b6),TC(0xa97133),TC(0xf6c975),TC(0xfff4cf),TC(0x9e6323),TC(0xffe9a1)},
                Positions=new[]{0f,1f/6+a*.025f,2f/6+a*.037f,.5f+a*.05f,4f/6+a*.037f,5f/6+a*.025f,1f}};
            return brush;
        }
        static Bitmap CreateSatinLobe(RectangleF bounds,float dpi,float width,float phase,int peak){
            int w=Math.Max(1,(int)Math.Ceiling(bounds.Width*dpi)),h=Math.Max(1,(int)Math.Ceiling(bounds.Height*dpi));
            var image=new Bitmap(w,h,PixelFormat.Format32bppPArgb);
            // The sampled color profile is identical for every scanline except
            // the continuous sine offset. Premultiplied alpha avoids edge halos.
            var profile=new byte[1025];for(int i=0;i<profile.Length;i++)profile[i]=(byte)Math.Round(peak*.5*(1+Math.Cos(Math.PI*i/1024)));
            var bytes=new byte[w*h*4];float step=bounds.Width/w,half=width*.5f;
            for(int y=0;y<h;y++){
                float yy=bounds.Top+(y+.5f)*bounds.Height/h;
                float center=13*(float)Math.Sin(yy/43+phase);
                int from=Math.Max(0,(int)Math.Floor((center-half-bounds.Left)/step)),to=Math.Min(w-1,(int)Math.Ceiling((center+half-bounds.Left)/step));
                for(int x=from;x<=to;x++){
                    float z=Math.Abs(bounds.Left+(x+.5f)*step-center)/half;
                    if(z>=1)continue;
                    int a=profile[(int)(z*1024+.5f)],i=(y*w+x)*4;
                    bytes[i]=(byte)((226*a+127)/255);bytes[i+1]=(byte)((247*a+127)/255);bytes[i+2]=(byte)a;bytes[i+3]=(byte)a;
                }
            }
            var bits=image.LockBits(new Rectangle(0,0,w,h),ImageLockMode.WriteOnly,PixelFormat.Format32bppPArgb);
            try{System.Runtime.InteropServices.Marshal.Copy(bytes,0,bits.Scan0,bytes.Length);}finally{image.UnlockBits(bits);}
            return image;
        }
        // Preserve the same three rotated, phase-shifted raised-cosine lobes.
        // Rasterize their exact continuous alpha at physical pixel centers into
        // one PArgb overlay instead of three costly clipped GDI+ image warps.
        // Fallback to the existing bitmap warps for arbitrary transforms.
        static bool DrawSatinOverlay(Graphics g,RectangleF inner,RectangleF ribbon,float dpi,float width,float tx,float ty,int peak){
            if(DisableMaterialCaches)return false;
            float[] t;using(var m=g.Transform)t=m.Elements;
            if(t[1]!=0||t[2]!=0||t[0]!=t[3]||t[4]!=0||t[5]!=0||t[0]<=0)return false;
            int x0=(int)Math.Floor(inner.Left*dpi),y0=(int)Math.Floor(inner.Top*dpi);
            int w=(int)Math.Ceiling(inner.Right*dpi)-x0,h=(int)Math.Ceiling(inner.Bottom*dpi)-y0;
            if(w<=0||h<=0||(long)w*h*4>16*1024*1024)return false;
            var table=new byte[1025];for(int i=0;i<table.Length;i++)table[i]=(byte)Math.Round(peak*.5*(1+Math.Cos(Math.PI*i/1024)));
            float a=(-24+12*ty)*(float)Math.PI/180,ca=(float)Math.Cos(a),sa=(float)Math.Sin(a);
            float phase=tx*1.08f+ty*.68f,half=width*.5f,invHalf=1/half,invDpi=1/dpi;
            var originX=new float[3];float originY=inner.Top+inner.Height*(.46f+.17f*ty);
            for(int i=0;i<3;i++)originX[i]=inner.Left+inner.Width*(.13f+.35f*i+.19f*tx);
            // Tabulate the same continuously evaluated sine center at subphysical
            // precision; linearly interpolated to avoid a sine call per pixel.
            int centerCount=Math.Max(2,(int)Math.Ceiling(ribbon.Height*dpi*4)+1);float centerStep=ribbon.Height/(centerCount-1);
            var centers=new float[centerCount];for(int i=0;i<centerCount;i++)centers[i]=13*(float)Math.Sin((ribbon.Top+i*centerStep)/43+phase);
            var buffer=new byte[w*h*4];
            Action<int,int> rows=(top,bottom)=>{
                for(int y=top;y<bottom;y++){
                    float yy=(y0+y+.5f)*invDpi-originY;
                    for(int lobe=0;lobe<3;lobe++){
                        float ox=originX[lobe];
                        // Rotated lobe support is bounded by |lx| <= radius + 13.
                        float left=ox+(-half-13-sa*yy)/ca,right=ox+(half+13-sa*yy)/ca;
                        int from=Math.Max(0,(int)Math.Floor(left*dpi-x0)),to=Math.Min(w-1,(int)Math.Ceiling(right*dpi-x0));
                        for(int x=from;x<=to;x++){
                            float xx=(x0+x+.5f)*invDpi-ox;
                            float lx=ca*xx+sa*yy,ly=-sa*xx+ca*yy;
                            if(ly<ribbon.Top||ly>=ribbon.Bottom)continue;
                            float cp=(ly-ribbon.Top)/centerStep;
                            int ci=Math.Min(centerCount-2,(int)cp);
                            float center=centers[ci]+(centers[ci+1]-centers[ci])*(cp-ci);
                            float z=Math.Abs(lx-center)*invHalf;
                            if(z>=1)continue;
                            int alpha=table[(int)(z*1024+.5f)],p=(y*w+x)*4;
                            if(alpha==0)continue;
                            int v=alpha+(buffer[p+3]*(255-alpha)+127)/255;
                            buffer[p]=(byte)((226*v+127)/255);buffer[p+1]=(byte)((247*v+127)/255);buffer[p+2]=(byte)v;buffer[p+3]=(byte)v;
                        }
                    }
                }
            };
            int workers=w*h>=280000?Math.Min(4,Environment.ProcessorCount):1;
            if(workers>1)System.Threading.Tasks.Parallel.For(0,workers,new System.Threading.Tasks.ParallelOptions{MaxDegreeOfParallelism=workers},i=>rows(h*i/workers,h*(i+1)/workers));
            else rows(0,h);
            using(var image=new Bitmap(w,h,PixelFormat.Format32bppPArgb)){
                var bits=image.LockBits(new Rectangle(0,0,w,h),ImageLockMode.WriteOnly,PixelFormat.Format32bppPArgb);
                try{System.Runtime.InteropServices.Marshal.Copy(buffer,0,bits.Scan0,buffer.Length);}finally{image.UnlockBits(bits);}
                var state=g.Save();g.ResetTransform();g.DrawImageUnscaled(image,x0,y0);g.Restore(state);
            }
            return true;
        }
        sealed class FeltLayerEntry : IDisposable {
            internal Bitmap Image;
            internal RectangleF Bounds;
            internal float Scale,Radius;
            public void Dispose(){if(Image!=null){Image.Dispose();Image=null;}}
        }
        [ThreadStatic] static FeltLayerEntry feltLayer;
        [ThreadStatic] internal static bool DisableMaterialCaches=false; // deterministic before/after fixture
        static void ReleaseFeltIfChanged(int theme,RectangleF surface,float radius,float scale){
            if(feltLayer==null)return;
            var inner=surface;inner.Inflate(-1.3f,-1.3f);
            if(theme!=12||feltLayer.Bounds!=inner||feltLayer.Radius!=Math.Max(1,radius-1.3f)||feltLayer.Scale!=scale){
                feltLayer.Dispose();feltLayer=null;
            }
        }
        static void DrawFeltLayer(Graphics g,GraphicsPath innerPath,RectangleF inner,float radius){
            float[] t;using(var transform=g.Transform)t=transform.Elements;
            if(DisableMaterialCaches||t[1]!=0||t[2]!=0||t[0]!=t[3]||t[4]!=0||t[5]!=0||t[0]<=0||inner.Left<0||inner.Top<0){
                using(var grain=new TextureBrush(feltTexture.Value,WrapMode.Tile))g.FillRectangle(grain,inner);
                return;
            }
            float scale=t[0];
            int w=Math.Max(1,(int)Math.Ceiling(inner.Right*scale)+1),h=Math.Max(1,(int)Math.Ceiling(inner.Bottom*scale)+1);
            if((long)w*h*4>16*1024*1024){using(var grain=new TextureBrush(feltTexture.Value,WrapMode.Tile))g.FillRectangle(grain,inner);return;}
            if(feltLayer==null||feltLayer.Bounds!=inner||feltLayer.Scale!=scale||feltLayer.Radius!=radius){
                if(feltLayer!=null){feltLayer.Dispose();feltLayer=null;}
                var image=new Bitmap(w,h,PixelFormat.Format32bppPArgb);
                try{
                    using(var a=Graphics.FromImage(image))using(var grain=new TextureBrush(feltTexture.Value,WrapMode.Tile)){
                        a.SmoothingMode=SmoothingMode.AntiAlias;a.ScaleTransform(scale,scale);a.SetClip(innerPath);a.FillRectangle(grain,inner);
                    }
                }catch{image.Dispose();throw;}
                feltLayer=new FeltLayerEntry{Image=image,Bounds=inner,Scale=scale,Radius=radius};
            }
            var saved=g.Save();g.ResetTransform();g.DrawImageUnscaled(feltLayer.Image,0,0);g.Restore(saved);
        }
        static void ThinRim(Graphics g,GraphicsPath outline,RectangleF surface,Color color,float width,int alpha){
            using(var shade=new LinearGradientBrush(surface,Tint(Color.White,alpha),Tint(color,alpha),LinearGradientMode.ForwardDiagonal))
            using(var pen=new Pen(shade,width)){pen.LineJoin=LineJoin.Round;g.DrawPath(pen,outline);}
        }
        // Pointer-driven satin shimmer. A directional dark lobe and fine
        // champagne reflection travel together, confined inside the metal rim.
        // Shell and device geometry remain untouched; stationary cache is reused.
        static void DrawLuxuryHoverShimmer(Graphics g,GraphicsPath outline,RectangleF surface,PointF motion,float energy,PointF pointer){
            float a=Clamp01(energy);if(a<.005f||surface.Width<8||surface.Height<8)return;
            RectangleF inner=surface;inner.Inflate(-5,-5);
            float px=inner.Left+inner.Width*(.5f+.45f*Math.Max(-1,Math.Min(1,pointer.X)));
            float py=inner.Top+inner.Height*(.5f+.45f*Math.Max(-1,Math.Min(1,pointer.Y)));
            float span=Math.Max(inner.Width,inner.Height)*1.7f,w=Math.Max(32,Math.Min(90,inner.Width*.38f));
            var save=g.Save();g.SetClip(outline,CombineMode.Intersect);g.SetClip(inner,CombineMode.Intersect);
            g.TranslateTransform(px,py);g.RotateTransform(-27+motion.Y*13+motion.X*8);
            var band=new RectangleF(-w/2,-span/2,w,span);
            using(var b=new LinearGradientBrush(band,Color.Transparent,Color.Transparent,LinearGradientMode.Horizontal)){
                b.InterpolationColors=new ColorBlend{Colors=new[]{Color.Transparent,Color.FromArgb((int)(95*a),1,2,4),Color.FromArgb((int)(135*a),0,0,1),Color.FromArgb((int)(100*a),195,177,150),Color.FromArgb((int)(47*a),100,95,90),Color.Transparent},Positions=new[]{0f,.23f,.42f,.57f,.72f,1f}};
                g.FillRectangle(b,band);
            }
            g.Restore(save);
        }
        static void DrawMaterialShell(Graphics g,GraphicsPath outline,RectangleF surface,float radius,int opacity,WidgetUiPreferences ui,float tiltX,float tiltY){
            int id=ui.WidgetTheme;
            var colors=WidgetPalette.For(id);
            int materialAlpha=Math.Max(0,Math.Min(255,(int)(opacity*2.96f)));
            var state=g.Save();
            g.SetClip(outline);
            if(id==6){
                using(var brush=new LinearGradientBrush(surface,Tint(TC(0x192337),materialAlpha),Tint(TC(0x080913),materialAlpha),74f))g.FillPath(brush,outline);
                using(var pen=new Pen(Color.FromArgb(19,117,195,252),.7f))for(float x=surface.Left;x<surface.Right+surface.Height;x+=7)g.DrawLine(pen,x,surface.Top,x-surface.Height,surface.Bottom);
                float c=Math.Min(13,Math.Min(surface.Width,surface.Height)*.22f);
                var accent=TC(0x45ffef);var pink=TC(0xff50bc);
                using(var pen=new Pen(accent,2.1f))g.DrawLines(pen,new[]{new PointF(surface.Left+1,surface.Top+c*3.5f),new PointF(surface.Left+1,surface.Top+c),new PointF(surface.Left+c,surface.Top+1),new PointF(surface.Left+c*2,surface.Top+1)});
                using(var pen=new Pen(pink,2.1f))g.DrawLines(pen,new[]{new PointF(surface.Right-1,surface.Bottom-c*3.5f),new PointF(surface.Right-1,surface.Bottom-c),new PointF(surface.Right-c,surface.Bottom-1),new PointF(surface.Right-c*2,surface.Bottom-1)});
                int marks=5;float mp=Math.Max(.6f,Math.Min(6.5f,(surface.Width-c*2-2)/marks));
                for(int i=0;i<marks;i++){
                    DockFill(g,accent,surface.Left+c+i*mp,surface.Top+2,Math.Min(4,mp*.66f),2.5f,.6f,1);
                    DockFill(g,pink,surface.Right-c-i*mp-Math.Min(4,mp*.66f),surface.Bottom-4.5f,Math.Min(4,mp*.66f),2.5f,.6f,1);
                }
            } else if(id==7){
                ThemeTexture(g,surface,oakTexture.Value,2f/3,materialAlpha/255f);
                using(var stain=new LinearGradientBrush(surface,Color.FromArgb(18,255,225,185),Color.FromArgb(45,76,41,18),LinearGradientMode.ForwardDiagonal))g.FillPath(stain,outline);
            } else if(id==8){
                using(var brush=new LinearGradientBrush(surface,Tint(TC(0xd2daa9),materialAlpha),Tint(TC(0x93a779),materialAlpha),74f))g.FillPath(brush,outline);
                using(var pen=new Pen(Color.FromArgb(13,33,59,30),.7f))for(float y=surface.Top+2;y<surface.Bottom;y+=2.67f)g.DrawLine(pen,surface.Left,y,surface.Right,y);
            } else if(id==9){
                DrawPorcelainWater(g,surface,inkTexture.Value,materialAlpha/255f);
            } else if(id==10||id==12){
                bool green=id==12;
                using(var metal=Metal(surface,tiltX,tiltY))using(var rim=new Pen(metal,2.8f)){rim.LineJoin=LineJoin.Round;g.DrawPath(rim,outline);}
                var inner=surface;inner.Inflate(-1.3f,-1.3f);
                if(inner.Width>1&&inner.Height>1)using(var path=Rounded(inner.X,inner.Y,inner.Width,inner.Height,Math.Max(1,radius-1.3f))){
                    using(var brush=new SolidBrush(Tint(TC(green?0x063529:0x110f0d),materialAlpha)))g.FillPath(brush,path);
                    var innerState=g.Save();g.SetClip(path);
                    using(var ellipse=new GraphicsPath()){
                        float w=inner.Width*1.55f,h=inner.Height*2.2f;
                        ellipse.AddEllipse(inner.Left-w*.14f,inner.Top-h*.32f,w,h);
                        using(var glow=new PathGradientBrush(ellipse)){
                            glow.CenterPoint=new PointF(inner.Left+inner.Width*(.42f+.18f*tiltX),inner.Top+inner.Height*(.28f+.19f*tiltY));
                            glow.CenterColor=Tint(TC(green?0x127858:0x37363a),materialAlpha);glow.SurroundColors=new[]{Tint(TC(green?0x002c23:0x030405),materialAlpha)};g.FillPath(glow,path);
                        }
                    }
                    if(green)DrawFeltLayer(g,path,inner,Math.Max(1,radius-1.3f));
                    float ribbonWidth=Math.Max(18,Math.Min(78,inner.Width*.25f)),span=inner.Height*1.65f;
                    // One continuous raised-cosine lobe, sampled at the real DPI,
                    // reused for all three fabric reflections. Direction and phase
                    // remain continuous; unlike stroked layers it has no band edges.
                    float dpi;using(var transform=g.Transform){var m=transform.Elements;dpi=Math.Max(.5f,(float)Math.Sqrt(m[0]*m[0]+m[1]*m[1]));}
                    RectangleF ribbonBounds=new RectangleF(-ribbonWidth/2-15,-span,ribbonWidth+30,span*2);
                    if(!DrawSatinOverlay(g,inner,ribbonBounds,dpi,ribbonWidth,tiltX,tiltY,green?26:48))
                    using(var satin=CreateSatinLobe(ribbonBounds,dpi,ribbonWidth,tiltX*1.08f+tiltY*.68f,green?26:48)){
                        for(int i=0;i<3;i++){
                            var light=g.Save();
                            g.TranslateTransform(inner.Left+inner.Width*(.13f+.35f*i+.19f*tiltX),inner.Top+inner.Height*(.46f+.17f*tiltY));
                            g.RotateTransform(-24+12*tiltY);
                            g.DrawImage(satin,ribbonBounds);
                            g.Restore(light);
                        }
                    }
                    g.Restore(innerState);
                    var inset=inner;inset.Inflate(-3.1f,-3.1f);if(inset.Width>2&&inset.Height>2)using(var line=Rounded(inset.X,inset.Y,inset.Width,inset.Height,Math.Max(1,radius-4.4f)))using(var pen=new Pen(TC(green?0xbca76a:0xc79a54),.65f))g.DrawPath(pen,line);
                }
            } else if(id==11){
                using(var brush=new LinearGradientBrush(surface,Tint(TC(0xffe7ef),materialAlpha),Tint(TC(0xffafbf),materialAlpha),74f))g.FillPath(brush,outline);
                float inset=Math.Min(16,Math.Min(surface.Width,surface.Height)*.20f);
                for(int i=0;i<2;i++){
                    float x=i==0?surface.Left+inset:surface.Right-inset,y=i==0?surface.Top+inset:surface.Bottom-inset;
                    for(int j=0;j<5;j++)DockFill(g,Color.FromArgb(240,255,252,252),x+5.3f*(float)Math.Sin(j*1.257)-3.2f,y+5.3f*(float)Math.Cos(j*1.257)-3.2f,6.4f,6.4f,3.2f,1);
                    DockFill(g,TC(0xffbc41),x-3,y-3,6,6,3,1);
                }
            } else { // Windows 11
                using(var b=new LinearGradientBrush(surface,Tint(colors.Top,Math.Min(255,(int)(opacity*2.80f))),Tint(colors.Bottom,Math.Min(255,(int)(opacity*2.82f))),74f))g.FillPath(b,outline);
            }
            g.Restore(state);
            if(id==10||id==12)using(var metal=Metal(surface,tiltX,tiltY))using(var p=new Pen(metal,1.15f))g.DrawPath(p,outline);
            else if(id==6)using(var p=new Pen(Tint(TC(0x45ffef),180),1f))g.DrawPath(p,outline);
            else {
                var rim=id==7?TC(0x73421f):id==8?TC(0x263c31):id==9?TC(0x1b6291):id==11?TC(0xfff5f5):TC(0xbcc8d4);
                ThinRim(g,outline,surface,rim,id==8?2.5f:1.2f,id==8?220:170);
            }
            if(id==7||id==8||id==11){
                var inner=surface;inner.Inflate(-4,-4);
                if(inner.Width>2&&inner.Height>2)using(var path=Rounded(inner.X,inner.Y,inner.Width,inner.Height,Math.Max(1,radius-4)))
                using(var pen=new Pen(Tint(id==11?Color.White:colors.Edge,128),id==8?2.1f:1f))g.DrawPath(pen,path);
            }
        }

        static void DrawGem(Graphics g,float x,float y,float width,float height,float rot,double light,float alpha=1){
            var state=g.Save();g.TranslateTransform(x,y);g.RotateTransform(rot);
            var p=new PointF[9];var q=new PointF[9];
            for(int j=0;j<9;j++){double t=(j+.5)*Math.PI/4;p[j]=new PointF(width*(float)Math.Cos(t),height*(float)Math.Sin(t));q[j]=new PointF(p[j].X*.52f,p[j].Y*.52f);}
            using(var brush=new SolidBrush(Tint(Color.LightSteelBlue,(int)(255*alpha)))){
                g.FillPolygon(brush,p);
                for(int j=0;j<8;j++){
                    float l=.5f+.5f*(float)Math.Cos(2.3*j+light);
                    brush.Color=Tint(ThemeCatalog.Blend(Color.SlateGray,Color.White,l),(int)(255*alpha));
                    g.FillPolygon(brush,new[]{p[j],p[j+1],q[j]});
                    brush.Color=Tint(ThemeCatalog.Blend(Color.LightBlue,Color.Ivory,1-l),(int)(255*alpha));
                    g.FillPolygon(brush,new[]{p[j+1],q[j],q[j+1]});
                    brush.Color=Tint(ThemeCatalog.Blend(Color.LightSteelBlue,Color.AliceBlue,l),(int)(255*alpha));
                    g.FillPolygon(brush,new[]{PointF.Empty,q[j],q[j+1]});
                }
            }
            g.Restore(state);
        }
        static void DrawStar(Graphics g,float x,float y,float r){
            var p=new PointF[8];for(int i=0;i<8;i++){float n=i%2==0?r:r*.16f;p[i]=new PointF(x+n*(float)Math.Cos(i*Math.PI/4),y+n*(float)Math.Sin(i*Math.PI/4));}g.FillPolygon(Brushes.White,p);
        }
        static RectangleF ThemeRingBounds(float x,float y,float radius){return new RectangleF(x-radius,y-radius,2*radius,2*radius);}
        static void ArcInk(Graphics g,Color color,float thick,RectangleF r,float angle,float span,bool round){
            if(r.Width<=0||r.Height<=0||thick<=0||span<=.1f)return;
            using(var p=new Pen(color,thick)){if(round)p.StartCap=p.EndCap=LineCap.Round;
                if(span>=359.99f)g.DrawEllipse(p,r);else g.DrawArc(p,r,angle,span);
            }
        }
        static void DrawThemeRing(Graphics g,RectangleF ring,float fill,float fade,WidgetUiPreferences ui,Color ink,Color color,bool muted,bool hovered,float tiltX=0,float tiltY=0,bool audio=false,float width=0,float hoverAmount=-1){
            int t=ui.WidgetTheme;float hover=hoverAmount>=0?Clamp01(hoverAmount):hovered?1:0;
            float r=ring.Width/2,cx=ring.Left+r,cy=ring.Top+r;
            float ratio=Math.Max(.27f,Math.Min(1.35f,r/36f));
            float thick=width>0?width:ThemeCatalog.Stroke(ui);
            var track=Tint(ink,(int)((t==2?75:t==3?64:t==5?34:43)*fade));
            if(t==8&&hover>0)using(var b=new SolidBrush(Color.FromArgb((int)(65*hover*fade),215,255,146)))g.FillEllipse(b,ring);
            if(t==4&&hover>0)DockFill(g,Color.White,ring.Left-6*ratio,ring.Top-8*ratio,ring.Width+12*ratio,ring.Height+41*ratio,8*ratio,.20f*hover*fade);
            if(t==11){
                var raised=ThemeRingBounds(cx,cy+2*ratio,r+3*ratio);
                using(var b=new SolidBrush(Tint(TC(0xeb809e),(int)(255*fade))))g.FillEllipse(b,raised);
                raised.Y-=2.5f*ratio;
                using(var b=new SolidBrush(Tint(TC(0xfff5f5),(int)(255*fade))))g.FillEllipse(b,raised);
            }
            if(t==6||t==8){
                int seg=t==8?32:60;
                float segWidth=thick;
                int count=(int)Math.Round(Clamp01(fill)*seg,MidpointRounding.AwayFromZero);
                for(int j=0;j<seg;j++){
                    bool active=!audio&&j<count;
                    ArcInk(g,Tint(color,(int)((active?255:t==8?37:57)*fade)),segWidth,ring,-90+j*360f/seg,360f/seg*.71f,false);
                }
                if(t==6&&!audio&&fill>0){
                    ArcInk(g,Tint(color,(int)(255*fade)),Math.Max(.8f,1.05f*ratio),ThemeRingBounds(cx,cy,r*.82f),-90,fill*360,false);
                    if(hover>0)ArcInk(g,Tint(Color.White,(int)(110*fade*hover)),Math.Max(.8f,ratio),ThemeRingBounds(cx,cy,r*.77f),-90,fill*360,false);
                }
            } else if(ThemeCatalog.Luxury(t)){
                bool green=t==12;
                using(var metal=Metal(ring,tiltX,tiltY))using(var p=new Pen(metal,Math.Max(.9f,2*ratio)))g.DrawEllipse(p,ThemeRingBounds(cx,cy,r+3*ratio));
                int count=green?24:96;double light=tiltX*3+tiltY*1.9;
                var tickBounds=ThemeRingBounds(cx,cy,r+2*ratio);
                using(var tick=new Pen(Color.White,Math.Max(1,ratio*(green?2.6f:3.8f)))){
                    for(int j=0;j<count;j++){
                        double a=j*2*Math.PI/count;
                        Color metalTick=green?ThemeCatalog.Blend(TC(j%2==0?0xd3a556:0xeee0b0),TC(0xfff2ce),.16f*(1+(float)Math.Cos(a*3+light))):ThemeCatalog.Blend(TC(0x936032),TC(0xffdf9d),.5f+.5f*(float)Math.Cos(a*3+light+j*2));
                        tick.Color=Tint(metalTick,(int)(235*fade));
                        g.DrawArc(tick,tickBounds,j*360f/count,360f/count*(green?.46f:.71f));
                    }
                }
                var inner=ThemeRingBounds(cx,cy,Math.Max(1,r-4.6f*ratio));
                ArcInk(g,Tint(TC(green?0x236c59:0x494233),(int)(255*fade)),thick,inner,0,360,false);
                if(!audio&&fill>0){
                    if(muted||fill<=.20f)ArcInk(g,Tint(color,(int)(255*fade)),thick,inner,-90,360*fill,true);
                    else using(var metal=Metal(inner,tiltX,tiltY))using(var p=new Pen(metal,thick))Stroke(g,p,inner,fill);
                }
                if(!green&&r>3){
                    for(int j=0;j<12;j++){double a=j*Math.PI/6;float x=cx+r*.68f*(float)Math.Sin(a),y=cy-r*.68f*(float)Math.Cos(a);
                        DrawGem(g,x,y,1.8f*ratio,3f*ratio,j*30,light+j,fade);
                        if(r>8&&Math.Cos(j*2.2+light)>.96)DrawStar(g,x,y,3*ratio);
                    }
                }
            } else {
                if(t==7&&!audio&&fill>0){
                    var shadow=ring;shadow.Y+=1.2f*ratio;
                    ArcInk(g,Tint(Color.White,(int)(131*fade)),thick+ratio,shadow,-90,fill*360,true);
                }
                ArcInk(g,track,thick,ring,0,360,true);
                if(!audio&&fill>0){
                    if((t==0||t==3||t==5)&&!muted)ArcInk(g,Tint(color,(int)((t==0?45:26)*fade)),thick+3.1f*ratio,ring,-90,fill*360,true);
                    if(t==0&&!muted)using(var gradient=new LinearGradientBrush(ring,Tint(color,(int)(255*fade)),
                            Tint(Color.FromArgb(Math.Min(255,color.R+25),Math.Min(255,color.G+10),Math.Min(255,color.B+29)),(int)(255*fade)),LinearGradientMode.ForwardDiagonal))
                        using(var progress=new Pen(gradient,thick))Stroke(g,progress,ring,fill);
                    else ArcInk(g,Tint(color,(int)(255*fade)),thick,ring,-90,fill*360,true);
                }
            }
            if(hover>0&&!audio&&fill>.005f&&(t==0||t==3||t==5||t==7||t==10||t==11||t==12)){
                var sheen=ThemeCatalog.Luxury(t)?ThemeRingBounds(cx,cy,Math.Max(1,r-4.6f*ratio)):ring;
                float end=fill*360,center=end*(.62f+.10f*tiltX);
                for(int i=-8;i<=8;i++){
                    float start=center+i*1.6f;
                    if(start<0||start>=end)continue;
                    ArcInk(g,Tint(Color.White,(int)(190*fade*hover*Bell(i/4.2f))),Math.Max(.7f,thick*.49f),sheen,-90+start,Math.Min(1.9f,end-start),false);
                }
            }
        }
        static void DrawThemeCharge(Graphics g,RectangleF ring,float fill,float fade,WidgetUiPreferences ui,WidgetPowerFrame frame,float width=0){
            frame=WidgetChargeMotion.Style(frame,ui.ChargeEffect?ui.Motion:0);
            float a=Clamp01(frame.Alpha)*fade;
            if(a<=.001f)return;
            int id=ui.WidgetTheme;
            float r=ring.Width/2,cx=ring.Left+r,cy=ring.Top+r,k=Math.Max(.25f,r/36f);
            float thick=width>0?width:ThemeCatalog.Stroke(ui);double phase=WidgetChargeWave.Phase(frame.PhaseSeconds);
            var c=ThemeCatalog.ChargeColor(id);
            var edge=TC(ThemeCatalog.Luxury(id)?0xf7d58b:id==7?0xffe1ac:id==8?0xc6d39c:id==6?0x64ffda:0xffffff);
            if(ui.ChargeEffect&&frame.FlowAlpha>0&&fill>0){
                float end=360*fill;
                var sweep=ThemeCatalog.Luxury(id)?ThemeRingBounds(cx,cy,r-4.6f*k):ring;
                int segments=id==6?60:id==8?32:24;
                for(int j=0;j<segments;j++){
                    float z=j/(float)segments;
                    float angle=id==6||id==8?z*360:z*end;
                    if(angle>=end)continue;
                    float span=Math.Min(id==6||id==8?360f/segments*.66f:end/segments,end-angle);
                    float strength=WidgetChargeWave.Strength((angle+span*.5f)/end,phase)*frame.FlowAlpha;
                    if(strength<=0)continue;
                    ArcInk(g,Tint(edge,(int)(a*218*strength)),Math.Max(.9f,.68f*thick),sweep,-90+angle,span,false);
                }
            }
            if(ui.ChargeEffect&&frame.Pulse>0&&frame.Pulse<1){
                float pulse=frame.Pulse;float radius=r+k*(2+10*pulse);
                ArcInk(g,Tint(c,(int)(a*150*(1-pulse))),Math.Max(.8f,1.6f*k),ThemeRingBounds(cx,cy,radius),0,360,false);
            }
            float growth=ui.ChargeEffect?(1+(frame.Pulse<1?.13f*(float)Math.Sin(Math.PI*Clamp01((frame.Pulse-.24f)*1.45f)):0)+(ui.Motion==3?.09f:.055f)*frame.FlowAlpha*(float)Math.Sin(frame.PhaseSeconds*Math.PI/2)):1;
            float size=Math.Max(5,16.7f*k)*growth*Clamp01(frame.Alpha);
            if(size<.2f)return;
            var badge=new RectangleF(cx+r*.70f-size/2,cy+r*.70f-size/2,size,size);
            float corner=id==8?size*.12f:id==6?size*.22f:size*.5f;
            var back=TC(id==7?0x684024:id==8?0x263c31:id==12?0x024338:id==10?0x292019:id==11?0xbc3067:id==6?0x063646:0x00765b);
            if(id!=7&&id!=8)DrawAeGlow(g,new RectangleF(badge.X-2*k,badge.Y-2*k,size+4*k,size+4*k),Tint(c,(int)(a*79)));
            using(var path=Rounded(badge.X,badge.Y,Math.Max(.2f,size),Math.Max(.2f,size),corner))
            using(var b=new SolidBrush(Tint(back,(int)(255*a))))
            using(var p=new Pen(Tint(edge,(int)(222*a)),Math.Max(.5f,.8f*k))){
                g.FillPath(b,path);g.DrawPath(p,path);
            }
            var ss=g.Save();g.TranslateTransform(badge.X+size/2,badge.Y+size/2);g.ScaleTransform(size/25,size/25);
            using(var b=new SolidBrush(Tint(edge,(int)(255*a))))
                g.FillPolygon(b,new[]{new PointF(1,-8.6f),new PointF(6,-8.6f),new PointF(1,-1.6f),new PointF(6.8f,-1.6f),new PointF(-3,9),new PointF(-.5f,1.5f),new PointF(-6,1.5f)});
            g.Restore(ss);
        }
        static readonly Lazy<string> LuxuryCjkFamily=new Lazy<string>(()=>{
            foreach(string name in new[]{"Source Han Serif SC Heavy","Noto Serif SC Black","Noto Serif SC","SimSun","宋体"}){
                try{using(var f=new FontFamily(name))if(f.IsStyleAvailable(FontStyle.Bold))return f.Name;}catch(ArgumentException){}
            }
            return "Microsoft YaHei UI";
        });
        static void ThemeLabel(Graphics g,string label,RectangleF bounds,float size,Color ink,bool bold,WidgetUiPreferences ui){
            string family=System.Linq.Enumerable.Any(label,c=>c>127)?(ThemeCatalog.Luxury(ui.WidgetTheme)?LuxuryCjkFamily.Value:"Microsoft YaHei UI"):ThemeCatalog.Luxury(ui.WidgetTheme)?"Georgia":ui.WidgetTheme==6||ui.WidgetTheme==8?"Consolas":"Microsoft YaHei UI";
            using(var f=new Font(family,size,bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel))
            using(var b=new SolidBrush(ink))
            using(var format=new StringFormat{Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center,FormatFlags=StringFormatFlags.NoWrap,Trimming=StringTrimming.EllipsisCharacter})
                g.DrawString(label,f,b,bounds,format);
        }
    }
}

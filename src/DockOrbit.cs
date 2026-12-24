using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;

namespace JiGe {
    internal static class DockOrbit {
        internal static float Ease(float t) {
            t=DockV2.Clamp(t);return t*t*t*(t*(t*6-15)+10);
        }
        internal static float RingStroke(WidgetUiPreferences ui,float q) {
            float original=ThemeCatalog.Stroke(ui);
            return original*DockV2.Mix(1,.61f,q);
        }
        internal static Color RingTint(DockV2Device d,WidgetUiPreferences ui) {
            var state=new Reading("dock-render"){Level=d.Percent<0?"未知":d.Percent+"%",Charge=d.Power&&!d.Cached?"充电中":"未知",Online="已响应",Cached=d.Cached||d.Percent<0};
            if(d.Kind=="audio")return ThemeCatalog.Foreground(ui,Color.Empty);
            return ThemeCatalog.Ring(state,0,ui,false,d.Kind,state.Cached?0:d.PowerFrame.Initialized?d.PowerFrame.Alpha:d.Power?1:0,d.GlobalIndex);
        }
        internal static float Radius(float q) {return DockV2.Mix(36,14,q);}
        internal static float TextAlpha(float q) {
            return 1-DockV2.Smooth((q-.018f)/.16f);
        }
        internal static float ExtraAlpha(float q) {return 1-DockV2.Smooth((q-.045f)/.21f);}
        internal static float OrbitInset(DockSide side,float q) {
            return DockV2.Mix(side==DockSide.Top?4:side==DockSide.Bottom?12:6,.8f,q);
        }
        internal static Rectangle Place(Rectangle work,PointF pin,SizeF size,DockSide side,float q,float zoom) {
            int w=Math.Max(2,Math.Min(work.Width,(int)Math.Round(size.Width*zoom)));
            int h=Math.Max(2,Math.Min(work.Height,(int)Math.Round(size.Height*zoom)));
            // The outer visible glass edge, rather than the transparent window padding, stays still.
            int margin=(int)Math.Round((14-OrbitInset(side,q))*zoom);
            int x=side==DockSide.Left?work.Left+margin:side==DockSide.Right?work.Right-margin-w:(int)Math.Round(pin.X-w/2f);
            int y=side==DockSide.Top?work.Top+margin:side==DockSide.Bottom?work.Bottom-margin-h:(int)Math.Round(pin.Y-h/2f);
            return new Rectangle(Math.Max(work.Left,Math.Min(work.Right-w,x)),Math.Max(work.Top,Math.Min(work.Bottom-h,y)),w,h);
        }
        internal static Rectangle PlaceLive(Rectangle work,Rectangle screen,PointF pin,SizeF size,DockSide side,float q,float zoom) {
            var r=Place(work,pin,size,side,0,zoom);
            // Reserve one scaled device pixel outside the window and a further
            // drawing inset inside it. The physical edge is still in EdgeHoverArea.
            int clearance=PhysicalClearance(zoom);
            switch(side) {
                case DockSide.Left:r.X=(int)Math.Round(MixCoordinate(r.Left,screen.Left+clearance,q));break;
                case DockSide.Right:r.X=(int)Math.Round(MixCoordinate(r.Right,screen.Right-clearance,q))-r.Width;break;
                case DockSide.Top:r.Y=(int)Math.Round(MixCoordinate(r.Top,screen.Top+clearance,q));break;
                case DockSide.Bottom:r.Y=(int)Math.Round(MixCoordinate(r.Bottom,screen.Bottom-clearance,q))-r.Height;break;
            }
            return r;
        }
        internal static int PhysicalClearance(float zoom) {return Math.Max(1,(int)Math.Round(zoom,MidpointRounding.AwayFromZero));}
        static double MixCoordinate(int from,int to,float q) {return from+(to-from)*DockV2.Smooth(q);}
        static PointF Mean(PointF[] p) {return new PointF(p.Average(x=>x.X),p.Average(x=>x.Y));}
        static double Dist(PointF a,PointF b) {float x=b.X-a.X,y=b.Y-a.Y;return Math.Sqrt(x*x+y*y);}
        static PointF Add(PointF a,PointF b){return new PointF(a.X+b.X,a.Y+b.Y);}
        static PointF Sub(PointF a,PointF b){return new PointF(a.X-b.X,a.Y-b.Y);}
        static PointF Mul(PointF p,float n){return new PointF(p.X*n,p.Y*n);}
        static PointF ClosedCenter(int i,int count,DockSide side) {
            float d=(i-(count-1)/2f)*38;
            return DockV2.Across(side)?new PointF(d,0):new PointF(0,d);
        }
        internal static PointF[] Positions(PointF[] original,DockSide side,float q,int theme=0) {
            var points=PositionsCore(original,side,q);
            if(!ThemeCatalog.Luxury(theme))return points;
            // Keep the original ring diameters, spacing and orbital path. Only
            // move the group into the reserved trailing lane as it settles.
            float shift=9*DockV2.Smooth(q);
            return points.Select(p=>new PointF(p.X+(DockV2.Across(side)?shift:0),p.Y+(DockV2.Across(side)?0:shift))).ToArray();
        }
        static PointF[] PositionsCore(PointF[] original,DockSide side,float q) {
            int count=original.Length;
            if(count==0)return original;
            var center=Mul(Mean(original),1-q);
            if(count==1)return new[]{center};
            var normal=Sub(original[count-1],original[0]);
            var closed=Sub(ClosedCenter(count-1,count,side),ClosedCenter(0,count,side));
            double a=Math.Atan2(normal.Y,normal.X),b=Math.Atan2(closed.Y,closed.X),d=b-a;
            while(d>Math.PI)d-=2*Math.PI;
            while(d<-Math.PI)d+=2*Math.PI;
            double angle=a+d*q;
            float spaced=Math.Max(2*Radius(q)+7,DockV2.Mix((float)(Dist(original[0],original[count-1])/(count-1)),38,q));
            var results=new PointF[count];
            for(int i=0;i<count;i++){
                var linear=Add(Mean(original),new PointF((float)Math.Cos(a)*(i-(count-1)/2f)*(float)(Dist(original[0],original[count-1])/(count-1)),
                    (float)Math.Sin(a)*(i-(count-1)/2f)*(float)(Dist(original[0],original[count-1])/(count-1))));
                var drift=Mul(Sub(original[i],linear),(1-q)*(1-q));
                float step=(i-(count-1)/2f)*spaced;
                results[i]=Add(Add(center,drift),new PointF((float)Math.Cos(angle)*step,(float)Math.Sin(angle)*step));
            }
            // Non-linear starting grids keep their initial individual offsets. During rotation,
            // local separation guarantees that the visible circular outlines cannot collide.
            if(count>2&&q>0&&q<1)for(int pass=0;pass<9;pass++)
                for(int i=0;i<count;i++)for(int j=i+1;j<count;j++) {
                    var v=Sub(results[j],results[i]);double length=Dist(results[j],results[i]);
                    float min=2*Radius(q)+5;
                    if(length>=min)continue;
                    if(length<.001){v=new PointF((float)Math.Cos(angle),(float)Math.Sin(angle));length=1;}
                    var push=Mul(v,(float)((min-length)/length*.50));
                    results[i]=Sub(results[i],push);results[j]=Add(results[j],push);
                }
            return results;
        }
        internal static PointF[] SourceOffsets(DockV2Device[] page,DockV2Device[] selected,PointF[] layout,DockSide side) {
            var src=new PointF[selected.Length];
            for(int i=0;i<src.Length;i++) {
                int k=Array.FindIndex(page,d=>d.Id==selected[i].Id);
                if(k>=0 && layout!=null && k<layout.Length) src[i]=layout[k];
                else if(k>=0)src[i]=new PointF((k-(page.Length-1)/2f)*104,-16);
                else src[i]=ClosedCenter(i,src.Length,side);
            }
            return src;
        }
        internal static SizeF Fit(SizeF body,PointF[] centers,float q) {
            if(centers.Length==0||q<=.001f||q>=.999f)return body;
            float ring=Radius(q),padding=DockV2.Mix(11,7,q);
            float w=2*(centers.Max(p=>Math.Abs(p.X))+ring+padding);
            float h=2*(centers.Max(p=>Math.Abs(p.Y))+ring+padding);
            return new SizeF(Math.Max(w,body.Width),Math.Max(h,body.Height));
        }
    }
}

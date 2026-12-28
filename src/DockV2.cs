using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;

namespace JiGe {
    internal enum DockSide { None=-1,Left,Right,Top,Bottom }
    internal sealed class DockV2Device {
        internal string Id,Kind;
        internal int GlobalIndex=-1;
        internal int Percent;
        internal bool Power,Audio,Cached;
        internal WidgetPowerFrame PowerFrame;
        internal Image Picture;
        // The visible-page tile is attached by the actual desktop widget. Near
        // open we retain its real read, fill, global color and label style.
        internal WidgetTile SourceTile;
        internal static DockV2Device From(WidgetDevice d,Image image) {
            int level;
            if(d==null || !d.Visible || d.LinkLostAt.HasValue)return null;
            if(d.IsAudio)return new DockV2Device{Id=d.Id,Kind="audio",Audio=true,Percent=-1,Picture=image};
            // F1 activity gate has already established connection; the raw receiver
            // percentage is not verified. Retain its exact user-selected slot visibly
            // as unknown/neutral, never treat the raw percentage as real low battery.
            bool uncertain=!WidgetDevice.HasReliableDisplayLevel(d,d.Last) || d.Pending;
            if(uncertain||!Int32.TryParse((d.Last.Level??"").TrimEnd('%'),NumberStyles.None,CultureInfo.InvariantCulture,out level) || level<0 || level>100)
                level=-1;
            bool cached=uncertain||d.Cached||d.Failures>0;
            return new DockV2Device{Id=d.Id,Kind=d.Kind,Percent=level,Cached=cached,
                Power=!cached&&d.Charging,PowerFrame=WidgetPowerTrack.StaticFrame(d.Last,d.Failures),Picture=image};
        }
    }
    internal static class DockV2 {
        internal static readonly string[] Names={"A 光痕","B 双环","C 微点","D 低电优先"};
        internal static readonly string[] SpecialNames={"完整贴边","黑框收纳"};
        internal static bool Special(int style,int theme){return (theme==14&&style>=6&&style<=8)||(theme==10||theme==12||theme==13)&&(style==4||style==5);}
        internal static string StyleName(int style){return style>=6&&style<=8?new[]{"Kitty 探头","Kitty 趴边","彩虹"}[style-6]:style>=4&&style<=5?SpecialNames[style-4]:Names[Math.Max(0,Math.Min(3,style))];}
        internal static float Clamp(float x){return Math.Max(0,Math.Min(1,x));}
        internal static float Smooth(float t){t=Clamp(t);return t*t*(3-2*t);}
        internal static float Mix(float a,float b,float t){return a+(b-a)*t;}
        internal static PointF Mix(PointF a,PointF b,float t){return new PointF(Mix(a.X,b.X,t),Mix(a.Y,b.Y,t));}
        internal static bool Across(DockSide side){return side==DockSide.Top||side==DockSide.Bottom;}
        internal static SizeF ClosedSize(int style,int count,DockSide side,int theme=0) {
            if(theme==14&&style>=6&&style<=8)return GardenGrip.Closed(style,side);if(theme==13)return StarEdgePreview.ClosedFor(style,side,count);if(Special(style,theme))return style==4?new SizeF(54,54):Across(side)?new SizeF(54,52):new SizeF(52,54);
            count=Math.Max(1,Math.Min(3,count));
            var dim=style==0?new SizeF(14,70):style==1?new SizeF(48,50+38*(count-1)):
                style==2?new SizeF(20,24+14*(count-1)):new SizeF(94,44);
            if(ThemeCatalog.Ornamental(theme))dim=style==0?new SizeF(18,76):style==1?new SizeF(48,62+38*(count-1)):
                style==2?new SizeF(26,32+14*(count-1)):new SizeF(94,54);
            // Luxury light-trace and dual-ring have an actual ornament lane.
            // The ring diameter and the original 40 DIP grip are not reduced.
            if(ThemeCatalog.Luxury(theme)&&style==0)dim=new SizeF(30,88);
            if(ThemeCatalog.Luxury(theme)&&style==1)dim=new SizeF(48,70+38*(count-1));
            if(ThemeCatalog.Luxury(theme)&&style==3)dim=new SizeF(94,78);
            return style!=3&&Across(side)?new SizeF(dim.Height,dim.Width):dim;
        }
        internal static SizeF FrameSize(SizeF open,SizeF closed,float q,float t,bool back,int motion) {
            float wave=(float)Math.Sin(Math.PI*Clamp(t));float overshoot=motion==3?1.2f:motion==1?0:1;
            float w=Mix(open.Width,closed.Width,q)+(back?12*overshoot:-Math.Min(4,closed.Width*.15f))*wave*wave*wave;
            if(back)w+=7*overshoot*(float)Math.Exp(-Math.Pow((t-.86)/.09,2))*wave*3;
            return new SizeF(w,Mix(open.Height,closed.Height,q)+wave*(back?6*overshoot:10));
        }
        internal static float EaseLive(float phase,bool open) {
            return DockOrbit.Ease(phase);
        }
        internal static SizeF LiveSize(SizeF open,SizeF shut,float q,float t,bool opening,int motion) {
            float w=Mix(open.Width,shut.Width,q),h=Mix(open.Height,shut.Height,q);
            if(!opening || motion<=1)return new SizeF(w,h);
            float stage=Clamp((t-.74f)/.26f);
            float tap=stage<=0||stage>=1?0:(float)Math.Pow(Math.Sin(stage*Math.PI),2);
            float energy=motion==3?.022f:.020f;
            return new SizeF(w+open.Width*tap*energy,
                h+open.Height*tap*energy);
        }
        internal static Rectangle Place(Rectangle work,PointF pin,SizeF size,DockSide side,float q,float zoom) {
            int w=Math.Max(1,Math.Min(work.Width,(int)Math.Round(size.Width*zoom))),h=Math.Max(1,Math.Min(work.Height,(int)Math.Round(size.Height*zoom)));
            int edge=(int)Math.Round(Mix(16,6,q)*zoom);
            int x=side==DockSide.Left?work.Left+edge:side==DockSide.Right?work.Right-edge-w:(int)Math.Round(pin.X-w/2f);
            int y=side==DockSide.Top?work.Top+edge:side==DockSide.Bottom?work.Bottom-edge-h:(int)Math.Round(pin.Y-h/2f);
            return new Rectangle(Math.Max(work.Left,Math.Min(work.Right-w,x)),Math.Max(work.Top,Math.Min(work.Bottom-h,y)),w,h);
        }
        internal static DockSide Edge(Rectangle window,Rectangle work,int gap,DockSide last) {
            int[] distances={Math.Abs(window.Left-work.Left),Math.Abs(work.Right-window.Right),Math.Abs(window.Top-work.Top),Math.Abs(work.Bottom-window.Bottom)};
            int min=distances.Min();
            if(min>gap)return DockSide.None;
            if(last!=DockSide.None && distances[(int)last]<=min+2)return last;
            return (DockSide)Array.IndexOf(distances,min);
        }
        internal static Rectangle HoverArea(Rectangle visible,Rectangle work,DockSide side,float zoom) {
            var a=visible;int min=(int)Math.Ceiling(24*zoom);
            if(Across(side) && a.Height<min){if(side==DockSide.Bottom)a.Y-=min-a.Height;a.Height=min;}
            else if(!Across(side) && a.Width<min){if(side==DockSide.Right)a.X-=min-a.Width;a.Width=min;}
            return Rectangle.Intersect(a,work);
        }
        internal static Rectangle EdgeHoverArea(Rectangle visible,Rectangle screen,DockSide side,float zoom) {
            // Include the farthest physical cursor pixel while retaining the original along-edge lane.
            var r=HoverArea(visible,screen,side,zoom);
            if(r.IsEmpty)return r;
            switch(side) {
                case DockSide.Left:r=Rectangle.FromLTRB(screen.Left,r.Top,r.Right,r.Bottom);break;
                case DockSide.Right:r=Rectangle.FromLTRB(r.Left,r.Top,screen.Right,r.Bottom);break;
                case DockSide.Top:r=Rectangle.FromLTRB(r.Left,screen.Top,r.Right,r.Bottom);break;
                case DockSide.Bottom:r=Rectangle.FromLTRB(r.Left,r.Top,r.Right,screen.Bottom);break;
            }
            return r;
        }
        internal static DockV2Device[] Select(DockV2Device[] pool,int style,int limit,IEnumerable<string> pins,string prior) {
            var ids=(pins??new string[0]).Where(x=>!String.IsNullOrEmpty(x)).ToArray();
            var pinned=ids.Select(id=>pool.FirstOrDefault(d=>String.Equals(d.Id,id,StringComparison.Ordinal) ||
                String.Equals(ControlPreferences.Key(d.Id),id,StringComparison.Ordinal))).Where(d=>d!=null);
            if(style==3) {
                var fixedDevice=pinned.FirstOrDefault();
                var best=fixedDevice??pool.OrderBy(x=>x.Audio).ThenBy(x=>x.Cached || x.Percent<0)
                    .ThenBy(x=>x.Cached || x.Percent<0?Int32.MaxValue:x.Percent)
                    .ThenByDescending(x=>x.Id==prior).FirstOrDefault();
                return best==null?new DockV2Device[0]:new[]{best};
            }
            // Exact saved slots first, then remaining battery devices, then audio;
            // no accidental replacement of a connected unverified fixed mouse.
            return pinned.Concat(pool.Where(d=>!d.Audio)).Concat(pool.Where(d=>d.Audio))
                .GroupBy(d=>d.Id).Select(g=>g.First()).Take(Math.Max(1,Math.Min(3,limit))).ToArray();
        }
        internal static Color Status(DockV2Device d,int accent,bool warn) {
            if(d.Audio)return Color.FromArgb(255,Color.FromArgb(accent));
            if(d.Cached || d.Percent<0)return Color.FromArgb(146,146,146);
            if(d.Power)return Color.FromArgb(133,255,218);
            if(warn && d.Percent<=5)return Color.FromArgb(255,98,108);
            if(warn && d.Percent<=10)return Color.FromArgb(255,148,50);
            if(warn && d.Percent<=20)return Color.FromArgb(255,213,91);
            return Color.FromArgb(255,Color.FromArgb(accent));
        }
        internal static PointF Target(int style,int i,int count,SizeF dim,DockSide side) {
            float pos=(i-(count-1)/2f)*(style==1?38:14);
            if(style==3)return new PointF(22,dim.Height/2);
            return new PointF(dim.Width/2+(Across(side)?pos:0),dim.Height/2+(Across(side)?0:pos));
        }
        // All non-orbit styles share a reversible, progress-only tile trajectory.
        // Coordinates are relative to the moving frame centre, so neither a resize
        // nor a change in animation direction re-seeds a tile's position.
        internal static PointF ItemCenter(int style,int index,int count,SizeF size,DockSide side,float q,PointF expanded,int selectedIndex,int selectedCount) {
            q=Clamp(q);var center=new PointF(size.Width/2,size.Height/2);
            PointF end=selectedIndex>=0 && (style==2||style==3)?Target(style,selectedIndex,selectedCount,size,side):center;
            if(style>=4)end=WidgetArt.SpecialEdgeCenter(size,side,style,q);
            // Linear normalized offsets are continuous under resizing; a small
            // side-aligned curve gives the moving glyphs direction without overlap.
            var from=new PointF(center.X+expanded.X,center.Y+expanded.Y);
            float travel=style==3&&selectedIndex>=0?Smooth((q-.18f)/.82f):q;
            return Mix(from,end,travel);
        }
        internal static float ItemAlpha(int style,bool selected,float q) {
            if(style==3&&selected)return 1;
            return style==3?1-Smooth((q-.12f)/.61f):1-Smooth((q-.20f)/.69f);
        }
        internal static float ItemRadius(int style,bool selected,float q) {
            if(style==3&&selected)return Mix(36,14,q);
            // Shrink ahead of convergence to keep the still-visible rings separate.
            return Math.Max(1,Mix(36,style==2&&selected?3.5f:1,q)*Mix(1,.58f,q));
        }
        internal static float ItemIconScale(int style,bool selected,float q) {
            return style==3&&selected?1-.52f*q:Math.Max(0,ItemRadius(style,selected,q)/36);
        }
        internal static SizeF FitTransit(SizeF size,int style,DockSide side,float q,DockV2Device[] page,DockV2Device[] selected,PointF[] layout) {
            if(style==1||q<=0||q>=.89f||layout==null)return size;
            // Protect visible moving rings from the contracting silhouette. The
            // weighted bound returns to the exact original endpoints smoothly.
            float w=size.Width,h=size.Height;
            float weight=Smooth(q/.06f)*(1-Smooth((q-.64f)/.25f));
            for(int i=0;i<page.Length&&i<layout.Length;i++) {
                int k=Array.FindIndex(selected,x=>x.Id==page[i].Id);
                if(ItemAlpha(style,k>=0,q)<.015f)continue;
                PointF p=ItemCenter(style,i,page.Length,size,side,q,layout[i],k,selected.Length);
                float r=ItemRadius(style,k>=0,q)+5;
                w=Math.Max(w,Mix(size.Width,2*(Math.Abs(p.X-size.Width/2)+r),weight));
                h=Math.Max(h,Mix(size.Height,2*(Math.Abs(p.Y-size.Height/2)+r),weight));
            }
            return new SizeF(w,h);
        }
        // Settle geometry and each piece of content on the exact open pose.
        // Never alpha-blend a second stationary card onto moving art.
        internal static float EndpointBlend(float q){return 1-Smooth((q-.006f)/.17f);}
        internal static float VisualProgress(float q){return Clamp(q)*(1-EndpointBlend(q));}
        internal static SizeF TransitSize(SizeF open,SizeF closed,float q,float phase,bool opening,int motion,
                int style,int theme,DockSide side,DockV2Device[] page,DockV2Device[] chosen,PointF[] layout){
            var size=LiveSize(open,closed,q,phase,opening,motion);if(theme==13)return size;if(theme==14)style=0;
            if(style==1)size=DockOrbit.Fit(size,DockOrbit.Positions(DockOrbit.SourceOffsets(page,chosen,layout,side),side,q,theme),q);
            else size=FitTransit(size,style,side,q,page,chosen,layout);
            float finish=EndpointBlend(q);
            return new SizeF(Mix(size.Width,open.Width,finish),Mix(size.Height,open.Height,finish));
        }
        internal static Rectangle EndpointFrame(Rectangle moving,Rectangle normal,float finish){
            if(normal.IsEmpty)return moving;
            return new Rectangle((int)Math.Round(Mix(moving.X,normal.X,finish)),(int)Math.Round(Mix(moving.Y,normal.Y,finish)),
                Math.Max(1,(int)Math.Round(Mix(moving.Width,normal.Width,finish))),Math.Max(1,(int)Math.Round(Mix(moving.Height,normal.Height,finish))));
        }
        internal static int Duration(bool open){return open?480:420;}
    }
    internal sealed class DockV2Motion {
        internal float Q,Phase;
        internal bool Open,Running;
        float a,b,v;
        long start,last; int span;
        internal void Reset() {Q=Phase=v=0;Running=false;Open=true;last=0;SampleVelocity=0;}
        bool Set(bool open,long now,int motion,int duration) {
            if(Running && Open==open || !Running && Q==(open?0:1))return false;
            Open=open;a=Q;b=open?0:1;start=now;
            span=Math.Max(115,(int)Math.Round((duration>0?duration:DockV2.Duration(open))*Math.Sqrt(Math.Abs(b-a))));
            v=SampleVelocity*span;
            last=now;
            if(motion==0){Q=b;Running=false;v=0;Phase=1;return true;}
            Phase=0;Running=true;return true;
        }
        internal bool Tick(long now,int maxAdvanceMs=0) {
            if(!Running)return false;
            // For the portal only, do not skip visible easing positions when the UI thread misses a frame.
            long step=last>0?Math.Max(0,now-last):0;if(maxAdvanceMs>0&&step>maxAdvanceMs)start+=step-maxAdvanceMs;
            float t=DockV2.Clamp((now-start)/(float)span);Phase=t;
            float prev=Q;
            // Hermite continuation carries the incoming derivative on an interrupted transition.
            float h=t*(1-t)*(1-t);
            Q=DockV2.Clamp(DockV2.Mix(a,b,DockV2.EaseLive(t,Open))+v*h);
            if(last>0 && now>last && t<1 && now-start>0)SampleVelocity=(Q-prev)/Math.Max(1,maxAdvanceMs>0?Math.Min(step,maxAdvanceMs):step);
            last=now;
            if(t>=1){Q=b;Running=false;v=0;SampleVelocity=0;}
            return true;
        }
        float SampleVelocity;
        internal bool Reverse(bool open,long now,int motion,int duration=0,int maxAdvanceMs=0) {
            Tick(now,maxAdvanceMs);
            if(!Running)SampleVelocity=0;

            return Set(open,now,motion,duration);
        }
    }
}


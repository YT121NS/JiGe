using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;

namespace JiGe {
    internal sealed class MiniHitTarget {
        internal readonly string Id;
        internal readonly PointF Center;
        internal MiniHitTarget(string id,PointF center) {Id=id;Center=center;}
    }
    internal static class MiniHitRouting {
        // Star's vertical device cells start under the painted header.  Hit the
        // same separator-defined row and full right-hand device column as the art.
        // Never let a lower battery bar resolve to the next device. Keep footer,
        // left-side decoration and partly transitioned pages out of this route.
        internal static WidgetTile StarVerticalPress(IEnumerable<WidgetTile> source,PointF p,float width,float height,bool numbers,bool paged){
            float start=numbers?59:52,pitch=numbers?91:73,origin=start-3;
            float end=height-(paged?21:numbers?18:15);
            if(p.X<110||p.X>=width-17||p.Y<start||p.Y>=end)return null;
            return source.Where(t=>t.Alpha>.15f&&p.Y>=t.Y+origin&&p.Y<t.Y+origin+pitch)
                .OrderBy(t=>Math.Abs(p.Y-(t.Y+origin+pitch/2))).FirstOrDefault();
        }
        internal static string Nearest(IEnumerable<MiniHitTarget> source,PointF cursor) {
            if(source==null)return null;
            return source.Select((target,index)=>new{target,index}).Where(x=>x.target!=null && !String.IsNullOrEmpty(x.target.Id))
                .OrderBy(x=>Math.Pow(x.target.Center.X-cursor.X,2)+Math.Pow(x.target.Center.Y-cursor.Y,2))
                .ThenByDescending(x=>x.index).Select(x=>x.target.Id).FirstOrDefault();
        }
        // These positions mirror the painted dock morph, not the expanded tile hit boxes.
        // Capture once per successfully presented frame. Moving/morphing after a press
        // then cannot change which device receives that press.
        internal static MiniHitTarget[] DockTargets(SizeF size,int style,DockSide side,float q,
                DockV2Device[] page,DockV2Device[] selected,PointF[] layout,int theme=0) {
            if(selected==null)selected=new DockV2Device[0];
            if(page==null)page=new DockV2Device[0];
            var center=new PointF(size.Width/2,size.Height/2);
            if(style==0 && q>=.58f && selected.Length>0)
                return new[]{new MiniHitTarget(selected[0].Id,center)};
            if(style==2 && q>=.89f)
                return selected.Select((d,i)=>new MiniHitTarget(d.Id,DockV2.Target(style,i,selected.Length,size,side))).ToArray();
            if(style==3 && q>=.89f && selected.Length>0)
                return new[]{new MiniHitTarget(selected[0].Id,DockV2.Target(style,0,1,size,side))};
            var keep=selected.Select(x=>x.Id).ToArray();
            var all=page.Concat(selected.Where(x=>!page.Any(d=>d.Id==x.Id))).ToArray();
            var orbit=style==1?DockOrbit.Positions(DockOrbit.SourceOffsets(page,selected,layout,side),side,q,theme):null;
            var result=new List<MiniHitTarget>();
            for(int i=0;i<all.Length;i++) {
                var d=all[i];int k=Array.IndexOf(keep,d.Id);
                bool kept=(style==1 || style==3)&&k>=0;
                var expanded=layout!=null && i<layout.Length?new PointF(center.X+layout[i].X,center.Y+layout[i].Y):
                    new PointF(center.X+(i-(page.Length-1)/2f)*104,center.Y-16);
                var end=k<0?center:DockV2.Target(style,k,selected.Length,size,side);
                var point=style==1?DockV2.Mix(expanded,end,q):DockV2.ItemCenter(style,i,all.Length,size,side,q,new PointF(expanded.X-center.X,expanded.Y-center.Y),k,selected.Length);
                if(style==1&&kept)point=DockV2.Mix(expanded,new PointF(center.X+orbit[k].X,center.Y+orbit[k].Y),DockV2.Smooth(q/.16f));
                if(style==1&&!kept) {
                    float pull=DockV2.Mix(1,.66f,1-DockOrbit.ExtraAlpha(q));
                    point=new PointF(center.X+(expanded.X-center.X)*pull,center.Y+(expanded.Y-center.Y)*pull);
                }
                
                float visible=kept?1:style==1?DockOrbit.ExtraAlpha(q):DockV2.ItemAlpha(style,k>=0,q);
                float glyph=kept?1:visible;
                if(i>=page.Length) {float alpha=DockV2.Smooth(q/.47f);visible*=alpha;glyph*=alpha;}
                if(Math.Max(glyph,visible)>.08f)result.Add(new MiniHitTarget(d.Id,point));
            }
            // Microdots become visible while the departing ring still travels.
            // Both click targets now reflect the actual drawn marks, not a
            // guessed midpoint from the old 0.8.4 fade-only implementation.
            if(style==2&&DockV2.Smooth((q-.53f)/.47f)>.08f)
                for(int i=0;i<selected.Length;i++)result.Add(new MiniHitTarget(selected[i].Id,DockV2.Target(style,i,selected.Length,size,side)));
            if(result.Count==0)for(int i=0;i<selected.Length;i++)
                result.Add(new MiniHitTarget(selected[i].Id,DockV2.Target(style,i,selected.Length,size,side)));
            return result.ToArray();
        }
    }
    internal sealed class MiniPressResult {
        internal string Id;
        internal int Clicks;
        internal bool Page,Dedicated;
    }
    internal sealed class MiniPressRoute {
        MiniPressResult pending;
        Point at;
        internal void Begin(string id,Point screen,int clicks,bool page=false,bool dedicated=false) {
            pending=new MiniPressResult{Id=id,Clicks=clicks,Page=page,Dedicated=dedicated};at=screen;
        }
        internal void Cancel(){pending=null;}
        internal MiniPressResult Release(Point screen,int threshold,bool moved) {
            var result=pending;pending=null;
            if(result==null || moved || Math.Abs(screen.X-at.X)>threshold || Math.Abs(screen.Y-at.Y)>threshold)return null;
            return result;
        }
    }
}

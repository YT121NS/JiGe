using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;

namespace JiGe {
    internal static class ThemeOrnaments {
        // Slot bounds are reserved in the real device geometry; no fixed card-width
        // gating and no device-count dispatch. A single-device column gets its own lane.
        internal static PointF[] Slots(RectangleF surface,IEnumerable<PointF> tileOrigins,int theme,bool showPercent=true){
            var rows=new List<List<PointF>>();
            foreach(var p in tileOrigins.OrderBy(q=>q.Y).ThenBy(q=>q.X)){
                var row=rows.FirstOrDefault(r=>Math.Abs(r[0].Y-p.Y)<6);
                if(row==null){row=new List<PointF>();rows.Add(row);}row.Add(p);
            }
            var result=new List<PointF>();
            if(ThemeCatalog.Luxury(theme)&&rows.Count==1&&rows[0].Count==1) return new[]{new PointF(rows[0][0].X,surface.Top+21)};
            if(!ThemeCatalog.Ornamental(theme)&&theme!=4)return result.ToArray();
            if(ThemeCatalog.Luxury(theme)&&rows.Count>1&&rows.All(r=>r.Count==1)&&rows.All(r=>Math.Abs(r[0].X-rows[0][0].X)<1)){
                for(int i=0;i<rows.Count-1;i++){
                    float y=(rows[i][0].Y+(showPercent?137:96)+rows[i+1][0].Y+24)/2;
                    result.Add(new PointF(rows[i][0].X,y));
                }return result.ToArray();
            }
            foreach(var r in rows){
                var row=r.OrderBy(p=>p.X).ToArray();float y=row.Average(p=>p.Y);
                if(row.Length<2){
                    if(theme==4)continue;
                    float left=row[0].X-surface.Left,right=surface.Right-row[0].X;
                    if(right>=59)result.Add(new PointF(row[0].X+52,y));
                    else if(left>=59)result.Add(new PointF(row[0].X-52,y));
                    // A legacy preview constructed without a theme lane can still
                    // reserve a small ornament nook above the ring rather than hide it.
                    else result.Add(new PointF(row[0].X,y-15));
                    continue;
                }
                for(int i=0;i<row.Length-1;i++){
                    if(theme==4||(ThemeCatalog.Luxury(theme)&&rows.Count==1)||(row.Length%2==0?i==row.Length/2-1:(i==row.Length/2-1||i==row.Length/2))){
                        float x=(row[i].X+row[i+1].X)/2;
                        result.Add(new PointF(x,y));
                    }
                }
            }
            return result.ToArray();
        }
        internal static bool FitsLane(RectangleF surface,IEnumerable<PointF> tiles,PointF slot){
            var positions=tiles.ToArray();
            // Single-device luxury top niche: validate real upper space rather
            // than requiring a lateral lane that is deliberately absent.
            if(positions.Length==1&&Math.Abs(positions[0].X-slot.X)<.1f&&slot.Y<positions[0].Y+24){
                return slot.X-25>=surface.Left+3&&slot.X+25<=surface.Right-3
                    &&slot.Y-6>=surface.Top+5&&slot.Y+6<=positions[0].Y+24-4;
            }
            if(positions.Length>1&&positions.All(t=>Math.Abs(t.X-slot.X)<1)&&positions.Any(t=>t.Y+80<slot.Y)&&positions.Any(t=>t.Y+24>slot.Y+6))
                return slot.X-30>=surface.Left+3&&slot.X+30<=surface.Right-3&&slot.Y-7>=surface.Top+4&&slot.Y+7<=surface.Bottom-4;
            if(slot.X-9<surface.Left+2||slot.X+9>surface.Right-2||slot.Y+18<surface.Top+2||slot.Y+98>surface.Bottom-2)return false;
            return tiles.All(t=>Math.Abs(t.Y-slot.Y)>6||Math.Abs(t.X-slot.X)>=47);
        }
    }

    internal static partial class WidgetArt {
        static void DrawFrostShell(Graphics g,GraphicsPath outline,RectangleF surface,int opacity,WidgetUiPreferences ui){
            var baseColor=WidgetPalette.FrostBase(ui);int a=(int)Math.Round(255*(1-Math.Pow(1-Math.Max(0,Math.Min(100,opacity))/100.0,1.95)));
            var top=ui.FrostTint<0?TC(0x333541):ThemeCatalog.Blend(baseColor,Color.White,.08f);
            var middle=ui.FrostTint<0?TC(0x292b34):baseColor;
            var bottom=ui.FrostTint<0?TC(0x17181e):ThemeCatalog.Blend(baseColor,Color.Black,.09f);
            using(var b=new LinearGradientBrush(surface,Tint(top,a),Tint(bottom,a),LinearGradientMode.Vertical)){
                b.InterpolationColors=new ColorBlend{Colors=new[]{Tint(top,a),Tint(middle,a),Tint(bottom,a)},Positions=new[]{0f,.5f,1f}};
                g.FillPath(b,outline);
            }
            using(var p=new Pen(Tint(ui.FrostTint<0?TC(0xa2a9b3):ThemeCatalog.Blend(baseColor,Color.White,.58f),112),.8f)){
                p.LineJoin=LineJoin.Round;g.DrawPath(p,outline);
            }
        }
        static void DrawSuit(Graphics g,int i,float x,float y,float size,Color ink){
            if(size<=.4f||ink.A==0)return;
            using(var p=new GraphicsPath(FillMode.Winding)){
                float s=size/2;
                if(i==1){p.AddPolygon(new[]{new PointF(x,y-s),new PointF(x+s*.70f,y),new PointF(x,y+s),new PointF(x-s*.70f,y)});}
                else if(i==2){
                    float r=s*.46f;
                    p.AddEllipse(x-r,y-s,r*2,r*2);p.AddEllipse(x-s,y-s*.08f,r*2,r*2);
                    p.AddEllipse(x+s-r*2,y-s*.08f,r*2,r*2);
                    p.AddPolygon(new[]{new PointF(x-s*.20f,y),new PointF(x+s*.20f,y),new PointF(x+s*.37f,y+s),new PointF(x-s*.37f,y+s)});
                } else if(i==0){
                    p.AddEllipse(x-s*.88f,y-s*.22f,s*.89f,s*.86f);p.AddEllipse(x,y-s*.22f,s*.89f,s*.86f);
                    p.AddPolygon(new[]{new PointF(x,y-s),new PointF(x+s*.75f,y-s*.08f),new PointF(x,y+s*.34f),new PointF(x-s*.75f,y-s*.08f)});
                    p.AddPolygon(new[]{new PointF(x-s*.19f,y+s*.14f),new PointF(x+s*.19f,y+s*.14f),new PointF(x+s*.32f,y+s),new PointF(x-s*.32f,y+s)});
                } else {
                    p.AddEllipse(x-s*.92f,y-s*.83f,s*.99f,s*.99f);p.AddEllipse(x-s*.07f,y-s*.83f,s*.99f,s*.99f);
                    p.AddPolygon(new[]{new PointF(x-s*.84f,y-s*.25f),new PointF(x+s*.84f,y-s*.25f),new PointF(x,y+s)});
                }
                using(var b=new SolidBrush(ink))g.FillPath(b,p);
            }
        }
        static void DrawPorcelainMotif(Graphics g,float x,float y,float scale,float alpha){
            // Porcelain keeps its delicate distant birds; no red sun.
            using(var pen=new Pen(Tint(TC(0x123d60),(int)(255*alpha)),Math.Max(.45f,.9f*scale))){
                pen.StartCap=pen.EndCap=LineCap.Round;
                for(int j=0;j<3;j++){
                    float xx=x+(j-1)*5.2f*scale,yy=y+(19-j*3.0f)*scale;
                    g.DrawArc(pen,xx-2.8f*scale,yy-2.8f*scale,5.5f*scale,3.4f*scale,212,97);
                    g.DrawArc(pen,xx+.7f*scale,yy-2.6f*scale,5.2f*scale,3.4f*scale,230,90);
                }
            }
        }
        static void DrawPorcelainSunOnWater(Graphics g,RectangleF surface,PointF[] slots,PointF[] points,float alpha){
            if(slots.Length==0)return;
            float top=slots.Min(s=>s.Y);
            float x=slots.Where(s=>Math.Abs(s.Y-top)<6).OrderBy(s=>Math.Abs(s.X-(surface.Left+surface.Width/2))).First().X;
            float y=surface.Top+12;
            // A single sun, deliberately above the rings and distant birds.
            using(var disk=new GraphicsPath()){
                disk.AddEllipse(x-7.4f,y-7.4f,14.8f,14.8f);
                using(var haze=new PathGradientBrush(disk)){
                    haze.CenterColor=Tint(TC(0xf7bd79),(int)(100*alpha));haze.SurroundColors=new[]{Color.Transparent};
                    g.FillPath(haze,disk);
                }
            }
            using(var solar=new LinearGradientBrush(new RectangleF(x-4.9f,y-4.9f,9.8f,9.8f),Tint(TC(0xffd6a2),(int)(242*alpha)),Tint(TC(0xdb8d60),(int)(212*alpha)),LinearGradientMode.Vertical))
                g.FillEllipse(solar,x-4.9f,y-4.9f,9.8f,9.8f);
            // Gold-peach reflection in broken horizontal ripple marks,
            // vertically aligned with the sun, reserved only in clear lanes.
            float line=PorcelainWaterline(surface),length=Math.Min(28,surface.Bottom-line-4);
            for(int j=0;j<8;j++){
                float yy=line+3+j*length/8;
                float w=(7+5*(float)Math.Sin(j*.78f))*Math.Max(.4f,1-j*.07f);
                if(points.Any(p=>Math.Abs(p.X-x)<42+w/2&&yy>p.Y+17&&yy<p.Y+131))continue;
                float a=(.43f-j*.043f)*alpha;
                using(var brush=new LinearGradientBrush(new RectangleF(x-w/2,yy,w,1.4f),Color.Transparent,Tint(TC(0xe9b177),(int)(180*a)),LinearGradientMode.Horizontal)){
                    brush.InterpolationColors=new ColorBlend{Colors=new[]{Color.Transparent,Tint(TC(0xecc18d),(int)(180*a)),Color.Transparent},Positions=new[]{0f,.5f,1f}};
                    g.FillEllipse(brush,x-w/2,yy,w,1.4f);
                }
            }
        }
        internal static GemSpot[] GemSpots(RectangleF surface,WidgetUiPreferences ui,IEnumerable<PointF> origins){
            if(ui==null||ui.WidgetTheme!=10)return new GemSpot[0];var pts=origins.ToArray();if(pts.Length==0)return new GemSpot[0];
            if(pts.Length==1)return new[]{new GemSpot(pts[0].X,surface.Top+21,.8f)};
            bool vertical=pts.All(t=>Math.Abs(t.X-pts[0].X)<1)&&pts.Any(t=>Math.Abs(t.Y-pts[0].Y)>20);
            return ThemeOrnaments.Slots(surface,pts,10,ui.ShowPercent).Select(slot=>vertical?new GemSpot(slot.X,slot.Y,.8f):ThemeOrnaments.FitsLane(surface,pts,slot)?new GemSpot(slot.X,slot.Y+25,1):new GemSpot(slot.X,Math.Max(surface.Top+8,slot.Y+20),.48f)).ToArray();
        }
        static void DrawGemSpark(Graphics g,GraphicsPath outline,RectangleF surface,WidgetUiPreferences ui,IEnumerable<WidgetTile> tiles,GemSparkFrame frame){
            if(!frame.Active||ui.WidgetTheme!=10)return;float t=Clamp01(frame.Progress),a=(float)Math.Pow(Math.Sin(Math.PI*t),1.35);if(a<.002f)return;
            var hit=GemSpots(surface,ui,tiles.Select(z=>new PointF(z.X,z.Y))).Where(z=>Math.Abs(z.Center.X-frame.Center.X)+Math.Abs(z.Center.Y-frame.Center.Y)<3).ToArray();if(hit.Length==0)return;
            var gem=hit[0];float s=gem.Scale,x=gem.Center.X,y=gem.Center.Y;var save=g.Save();g.SetClip(outline,CombineMode.Intersect);
            using(var facet=new GraphicsPath()){var p=new PointF[8];for(int j=0;j<8;j++){double q=(j+.5)*Math.PI/4;p[j]=new PointF(x+8.2f*s*(float)Math.Cos(q),y+5.8f*s*(float)Math.Sin(q));}facet.AddPolygon(p);
              var state=g.Save();g.SetClip(facet,CombineMode.Intersect);g.TranslateTransform(x,y);g.RotateTransform(-32);float u=(-14+28*t)*s;
              using(var br=new LinearGradientBrush(new RectangleF(u-4*s,-15*s,8*s,30*s),Color.Transparent,Color.Transparent,LinearGradientMode.Horizontal)){br.InterpolationColors=new ColorBlend{Colors=new[]{Color.Transparent,Color.FromArgb((int)(125*a),213,237,255),Color.FromArgb((int)(245*a),255,252,232),Color.Transparent},Positions=new[]{0f,.25f,.58f,1f}};g.FillRectangle(br,u-4*s,-15*s,8*s,30*s);}g.Restore(state);}
            float sx=x+4.9f*s,sy=y-4.8f*s,r=(4+6*a)*s;var star=new PointF[8];for(int j=0;j<8;j++){double q=j*Math.PI/4;float l=j%2==0?r:r*.12f;star[j]=new PointF(sx+l*(float)Math.Cos(q),sy+l*(float)Math.Sin(q));}
            using(var br=new SolidBrush(Color.FromArgb((int)(255*a),255,255,246)))g.FillPolygon(br,star);
            using(var br=new SolidBrush(Color.FromArgb((int)(200*a),255,249,229)))g.FillEllipse(br,sx-s,sy-s,2*s,2*s);g.Restore(save);
        }
        static void DrawLuxuryGemMotif(Graphics g,float x,float y,float scale,float tiltX,float tiltY,float alpha){
            if(alpha<=0)return;
            // Matched reference centerpiece: faceted gemstone, two fine rails and
            // direction-sensitive glints. In a small nook, keep every component scaled.
            double light=tiltX*3+tiltY*1.9;
            using(var p=new Pen(Tint(TC(0xc79a54),(int)(235*alpha)),Math.Max(.45f,.72f*scale))){
                g.DrawLine(p,x-29*scale,y,x-12*scale,y);g.DrawLine(p,x+12*scale,y,x+29*scale,y);
            }
            DrawGem(g,x+2*tiltX*scale,y+1.5f*tiltY*scale,8.2f*scale,5.8f*scale,tiltX*6,light,alpha);
            float shine=.4f+.55f*(float)Math.Abs(Math.Cos(light+.2));
            using(var b=new SolidBrush(Color.FromArgb((int)(220*shine*alpha),255,255,250))){
                float px=x+4.9f*scale+tiltX*2,py=y-4.8f*scale+tiltY;
                float r=(2.9f+1.5f*shine)*scale;
                var path=new PointF[8];
                for(int k=0;k<8;k++){float l=k%2==0?r:r*.13f;path[k]=new PointF(px+l*(float)Math.Cos(k*Math.PI/4),py+l*(float)Math.Sin(k*Math.PI/4));}
                g.FillPolygon(b,path);
            }
        }
        static void DrawMaterialOrnaments(Graphics g,GraphicsPath outline,RectangleF surface,WidgetUiPreferences ui,IEnumerable<WidgetTile> tiles,float tiltX,float tiltY,float alpha=1){
            DrawMaterialOrnamentsAt(g,outline,surface,ui,tiles.Select(t=>new PointF(t.X,t.Y)),tiltX,tiltY,alpha);
        }
        static void DrawMaterialOrnamentsAt(Graphics g,GraphicsPath outline,RectangleF surface,WidgetUiPreferences ui,IEnumerable<PointF> origins,float tiltX,float tiltY,float alpha){
            if(alpha<=0)return;
            var points=origins.ToArray();
            if(points.Length==1&&ThemeCatalog.Luxury(ui.WidgetTheme)){
                // Upper emblem, vertically spaced away from both the outer
                // frame and metal ring; the normal tile geometry is unchanged.
                var topClip=g.Save();g.SetClip(outline,CombineMode.Intersect);
                float x=points[0].X,y=surface.Top+21;
                if(ui.WidgetTheme==10)DrawLuxuryGemMotif(g,x,y,.8f,tiltX,tiltY,alpha);
                else DrawSuit(g,0,x,y,11.8f,Tint(TC(0xf2d98d),(int)(255*alpha)));
                g.Restore(topClip);return;
            }
            var slots=ThemeOrnaments.Slots(surface,points,ui.WidgetTheme,ui.ShowPercent);
            if(slots.Length==0)return;
            var clipped=g.Save();g.SetClip(outline,CombineMode.Intersect);
            if(ui.WidgetTheme==9)DrawPorcelainSunOnWater(g,surface,slots,points,alpha);
            bool verticalLuxury=ThemeCatalog.Luxury(ui.WidgetTheme)&&points.Length>1&&points.All(t=>Math.Abs(t.X-points[0].X)<1)&&points.Any(t=>Math.Abs(t.Y-points[0].Y)>20);
            foreach(var slot in slots){
                if(verticalLuxury){
                    if(ui.WidgetTheme==10)DrawLuxuryGemMotif(g,slot.X,slot.Y,.8f,tiltX,tiltY,alpha);
                    else for(int j=0;j<4;j++)DrawSuit(g,j,slot.X+(j-1.5f)*18,slot.Y,10.5f,Tint(TC(j%2==0?0xf2d98d:0xedaf90),(int)(255*alpha)));
                    continue;
                }
                bool room=ThemeOrnaments.FitsLane(surface,points,slot);
                float x=slot.X,y=slot.Y;
                if(!room && ui.WidgetTheme!=4){
                    // This is only the legacy preview with no reserved lane;
                    // render the complete emblem, reduced to a top ornamental band.
                    float yy=Math.Max(surface.Top+8,y+20);
                    if(ui.WidgetTheme==10)DrawLuxuryGemMotif(g,x,yy,.48f,tiltX,tiltY,alpha);
                    else if(ui.WidgetTheme==9)DrawPorcelainMotif(g,x,yy,.44f,alpha);
                    else for(int j=0;j<4;j++)DrawSuit(g,j,x+(j-1.5f)*8,yy,6,Tint(TC(j%2==0?0xf2d98d:0xedaf90),(int)(255*alpha)));
                    continue;
                }
                if(ui.WidgetTheme==10)DrawLuxuryGemMotif(g,x,y+25,1,tiltX,tiltY,alpha);
                else if(ui.WidgetTheme==12){
                    for(int j=0;j<4;j++)DrawSuit(g,j,x,y+31+j*21,10.5f,Tint(TC(j%2==0?0xf2d98d:0xedaf90),(int)(255*alpha)));
                } else if(ui.WidgetTheme==9)DrawPorcelainMotif(g,x,y+24,1,alpha);
                else if(ui.WidgetTheme==4)using(var p=new Pen(Color.FromArgb((int)(35*alpha),27,59,92),.7f))
                    g.DrawLine(p,x,y+23,x,Math.Min(surface.Bottom-12,y+119));
            }
            g.Restore(clipped);
        }

        internal static RectangleF CompactSlot(GraphicsPath outline,RectangleF bounds,IList<RectangleF> occupied,float want){
            // Choose an actual free nook with all corners inside the silhouette.
            // Search largest first; never paint under an icon, number, dot or grip.
            for(float size=want;size>=2;size-=1){
                float half=size/2,pad=1;
                var candidates=new List<PointF>();
                candidates.Add(new PointF(bounds.Left+bounds.Width/2,bounds.Top+half+pad));
                candidates.Add(new PointF(bounds.Left+bounds.Width/2,bounds.Bottom-half-pad));
                candidates.Add(new PointF(bounds.Left+half+pad,bounds.Top+bounds.Height/2));
                candidates.Add(new PointF(bounds.Right-half-pad,bounds.Top+bounds.Height/2));
                foreach(var o in occupied){candidates.Add(new PointF(o.Left-half-pad,o.Top+o.Height/2));candidates.Add(new PointF(o.Right+half+pad,o.Top+o.Height/2));candidates.Add(new PointF(o.Left+o.Width/2,o.Top-half-pad));candidates.Add(new PointF(o.Left+o.Width/2,o.Bottom+half+pad));}
                for(int iy=0;iy<7;iy++)for(int ix=0;ix<7;ix++)candidates.Add(new PointF(bounds.Left+half+pad+(bounds.Width-size-2*pad)*ix/6f,bounds.Top+half+pad+(bounds.Height-size-2*pad)*iy/6f));
                foreach(var p in candidates){
                    var box=new RectangleF(p.X-half,p.Y-half,size,size);
                    if(box.Left<bounds.Left+pad||box.Right>bounds.Right-pad||box.Top<bounds.Top+pad||box.Bottom>bounds.Bottom-pad||occupied.Any(b=>b.IntersectsWith(box)))continue;
                    if(!outline.IsVisible(box.Left,box.Top)||!outline.IsVisible(box.Right,box.Top)||!outline.IsVisible(box.Left,box.Bottom)||!outline.IsVisible(box.Right,box.Bottom))continue;
                    return box;
                }
            }
            return RectangleF.Empty;
        }
        static void DrawDockOrnaments(Graphics g,GraphicsPath outline,RectangleF bounds,WidgetUiPreferences ui,DockSide side,float q,PointF[] original,IList<RectangleF> occupied,bool includeOpen=true){
            if(original.Length==0 || (!ThemeCatalog.Ornamental(ui.WidgetTheme)&&ui.WidgetTheme!=4))return;
            // Full-size ornaments stay at the actual open layout locations and
            // fade continuously before folding the shell. Never search the
            // moving occupied rectangles: that caused visible random jumps.
            float openAlpha=1-DockV2.Smooth(q/.23f);
            if(includeOpen&&openAlpha>.0001f)DrawMaterialOrnamentsAt(g,outline,bounds,ui,original,0,0,openAlpha);
            if(ui.WidgetTheme==4||ui.EffectiveDockStyle>=4)return;
            int style=ui.EffectiveDockStyle;
            if(ThemeCatalog.Luxury(ui.WidgetTheme)&&style==2)return;
            if(ThemeCatalog.Luxury(ui.WidgetTheme)&&(style==0||style==1||style==3)){
                // Real, reserved leading-end ornament lane. Its location does not
                // depend on the moving devices, so reversing cannot teleport it.
                float vis=DockV2.Smooth((q-.82f)/.18f);if(vis<=0)return;
                bool horizontal=style!=3&&DockV2.Across(side);
                float along=style==0?20:style==1?18:16;
                float ox=horizontal?bounds.Left+along:bounds.Left+bounds.Width/2;
                float oy=horizontal?bounds.Top+bounds.Height/2:bounds.Top+along;
                if(ui.WidgetTheme==10){
                    // Same blue-white facet geometry and highlight as the widget;
                    // aspect ratio and scale are identical on all edge directions.
                    DrawGem(g,ox,oy,9.5f,6.7f,style==0?90:0,0,vis);
                }else if(style==0||style==1){
                    DrawSuit(g,0,ox,oy,11.8f,Tint(TC(0xf2d98d),(int)(255*vis)));
                }else{
                    // Preserve each original suit as a true vector shape, never
                    // downsample a combined icon into a clipped pixel cluster.
                    for(int j=0;j<4;j++){
                        float dx,dy;
                        if(style==0){dx=(j%2==0?-1:1)*5.5f;dy=(j<2?-1:1)*5.5f;}
                        else{dx=(j-1.5f)*10.4f;dy=0;}
                        if(horizontal){float swap=dx;dx=dy;dy=swap;}
                        DrawSuit(g,j,ox+dx,oy+dy,8.5f,Tint(TC(j%2==0?0xf2d98d:0xedaf90),(int)(255*vis)));
                    }
                }
                return;
            }
            float alpha=DockV2.Smooth((q-.73f)/.27f);if(alpha<=0)return;
            bool across=DockV2.Across(side);
            float unit=ui.EffectiveDockStyle==0?5:ui.EffectiveDockStyle==1?8:ui.EffectiveDockStyle==2?5:6;
            float x=across?bounds.Left+unit*.5f+3:bounds.Left+bounds.Width/2;
            float y=across?bounds.Top+bounds.Height/2:bounds.Top+unit*.5f+3;
            // This end nook is deterministic, reserved by closed layout. Never
            // relocate to another nook during a frame if clipped.
            if(ui.WidgetTheme==10){using(var rail=new Pen(Tint(TC(0xc79a54),(int)(255*alpha)),.55f)){g.DrawLine(rail,x-unit*.48f,y,x-unit*.34f,y);g.DrawLine(rail,x+unit*.34f,y,x+unit*.48f,y);}DrawGem(g,x,y,unit*.32f,unit*.25f,0,0,alpha);}
            else if(ui.WidgetTheme==12)for(int j=0;j<4;j++)DrawSuit(g,j,x+(j%2==0?-1:1)*unit*.23f,y+(j<2?-1:1)*unit*.23f,unit*.39f,Tint(TC(j%2==0?0xf2d98d:0xedaf90),(int)(255*alpha)));
            else DrawPorcelainMotif(g,x,y-unit*.14f,unit/40,alpha);
        }
    }
}

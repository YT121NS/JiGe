using System;
using System.Drawing;
using System.Collections.Generic;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Linq;

namespace JiGe {
    internal static partial class WidgetArt {
        static void DockLabel(Graphics g,string label,PointF pos,float size,float a,Color color,WidgetUiPreferences ui) {
            if(size<1 || a<=0 || String.IsNullOrEmpty(label))return;
            float w=Math.Max(60,size*4.7f),h=Math.Max(20,size*1.5f);
            ThemeLabel(g,label,new RectangleF(pos.X-w/2,pos.Y-h/2,w,h),size,Tint(color,(int)(255*a)),true,ui);
        }
        static void DockFill(Graphics g,Color c,float x,float y,float w,float h,float r,float a) {
            if(a<=0 || w<=0 || h<=0)return;
            using(var path=Rounded(x,y,w,h,r))using(var b=new SolidBrush(Tint(c,(int)(255*a))))g.FillPath(b,path);
        }
        static void GlyphBody(Graphics g,Color fill,Color edge,bool outline,float x,float y,float width,float height,float radius,float alpha) {
            using(var path=Rounded(x,y,width,height,radius)) {
                using(var b=new SolidBrush(Tint(fill,(int)(255*alpha))))g.FillPath(b,path);
                if(outline)using(var pen=new Pen(Tint(edge,(int)(174*alpha)),.9f))g.DrawPath(pen,path);
            }
        }
        // One geometry, three user-selectable treatments. Theme foreground and alpha
        // are identical in main widget, edge and dedicated native panel.
        internal static void DrawAudioOutline(Graphics g,PointF center,float scale,Color ink,float alpha=1){
            DrawAudioGlyph(g,center,scale,ink,1,alpha);
        }
        internal static void DrawAudioGlyph(Graphics g,PointF center,float scale,Color ink,int style,float alpha=1){
            if(scale<=0||alpha<=0)return;style=Math.Max(0,Math.Min(2,style));
            var save=g.Save();g.TranslateTransform(center.X,center.Y);g.ScaleTransform(scale,scale);
            var color=Color.FromArgb(Math.Min(ink.A,(int)(255*Math.Min(1,alpha))),ink);
            using(var pen=new Pen(color,style==0?3.8f:style==1?1.6f:3f)){
                pen.StartCap=pen.EndCap=LineCap.Round;pen.LineJoin=LineJoin.Round;
                g.DrawArc(pen,-12,-13,24,24,180,180);
                g.DrawLine(pen,-12,-1,-12,1);g.DrawLine(pen,12,-1,12,1);
                using(var l=Rounded(-15,0,7,11,3.3f))using(var r=Rounded(8,0,7,11,3.3f)){
                    if(style==0)using(var brush=new SolidBrush(color)){g.FillPath(brush,l);g.FillPath(brush,r);}
                    else {g.DrawPath(pen,l);g.DrawPath(pen,r);}
                }
            }g.Restore(save);
        }
        static void DrawDeviceGlyph(Graphics g,string kind,Image picture,PointF p,float scale,float a,WidgetUiPreferences ui,Color white,bool adaptive=false) {
            if(a<=0 || scale<=0)return;
            var state=g.Save();g.TranslateTransform(p.X,p.Y);g.ScaleTransform(scale,scale);
            var ink=ThemeCatalog.GlyphInk(ui,white,adaptive);
            bool outline=!adaptive && ui.WidgetTheme==1 && WidgetPalette.FrostText(ui)!=Color.White;
            if((kind=="audio"||kind=="headset")&&picture==null){DrawAudioGlyph(g,PointF.Empty,1,white,ui.IconStyle,a);}else if(picture!=null) {
                float r=Math.Min(37f/picture.Width,31f/picture.Height);
                int w=Math.Max(1,(int)(picture.Width*r)),h=Math.Max(1,(int)(picture.Height*r));
                using(var attr=new ImageAttributes()) {
                    var m=new ColorMatrix();m.Matrix33=a;attr.SetColorMatrix(m);
                    g.DrawImage(picture,new Rectangle(-w/2,-h/2,w,h),0,0,picture.Width,picture.Height,GraphicsUnit.Pixel,attr);
                }
            } else if(kind=="gamepad"||kind=="controller"){DrawControllerGlyph(g,white,ink,outline,ui.IconStyle,a);
            } else if(ui.IconStyle!=0) {
                using(var pen=new Pen(outline?Tint(ink,(int)(232*a)):white,ui.IconStyle==1?1.7f:2.9f)) {
                    pen.StartCap=pen.EndCap=LineCap.Round;
                    if(kind=="mouse") {
                        using(var shape=Rounded(-9,-13,18,25,8))g.DrawPath(pen,shape);g.DrawLine(pen,0,-10,0,-3);
                    } else if(kind=="headset"||kind=="audio") {
                        g.DrawArc(pen,-12,-14,24,22,180,180);g.DrawLine(pen,-13,-3,-13,8);g.DrawLine(pen,13,-3,13,8);
                    } else if(kind=="gamepad") {
                        using(var shape=Rounded(-15,-9,30,19,7))g.DrawPath(pen,shape);
                        g.DrawLine(pen,-10,-1,-5,-1);g.DrawLine(pen,-7.5f,-4,-7.5f,2);g.DrawEllipse(pen,5,-4,4,4);
                    } else {
                        using(var shape=Rounded(-15,-9,30,17,3))g.DrawPath(pen,shape);
                        for(int k=0;k<4;k++)g.DrawLine(pen,-9+k*6,-4,-8+k*6,-4);
                        g.DrawLine(pen,-5,3,5,3);
                    }
                }
            } else if(kind=="mouse") {
                GlyphBody(g,white,ink,outline,-9,-13,18,25,8,a);DockFill(g,ink,-1,-10,2,7,1,a);
            } else if(kind=="headset"||kind=="audio") {
                using(var p1=new Pen(Tint(outline?ink:white,(int)(255*a)),4)){p1.StartCap=p1.EndCap=LineCap.Round;g.DrawArc(p1,-12,-11,24,27,180,180);}
                GlyphBody(g,white,ink,outline,-14,-1,7,12,3,a);GlyphBody(g,white,ink,outline,7,-1,7,12,3,a);
            } else if(kind=="gamepad") {
                GlyphBody(g,white,ink,outline,-15,-10,30,20,7,a);
                DockFill(g,ink,-10,-1,8,2,1,a);DockFill(g,ink,-7,-4,2,8,1,a);
                DockFill(g,ink,6,-2,4,4,2,a);
            } else {
                GlyphBody(g,white,ink,outline,-16,-10,32,20,3,a);
                for(int k=0;k<6;k++)for(int j=0;j<2;j++)DockFill(g,ink,-13+k*4.6f,-6+j*4.5f,3,3,.4f,a);
                DockFill(g,ink,-8,4,16,2,1,a);
            }
            g.Restore(state);
        }
        static Color DockLabelColor(WidgetUiPreferences ui) { return ThemeCatalog.Foreground(ui,Color.Empty); }
        static Color WidgetGlyphColor(WidgetUiPreferences ui) { return ThemeCatalog.Foreground(ui,Color.Empty); }
        static WidgetTile DockTile(DockV2Device d,PointF p,float alpha){
            var original=d.SourceTile;
            var device=original==null?new WidgetDevice(d.Id,d.Id){Kind=d.Kind}:original.Device;
            var reading=original==null?new Reading("dock-render"){Level=d.Audio?"音频":d.Percent<0?"未知":d.Percent+"%",Charge=d.Power&&!d.Cached?"充电中":"未知",Online="已响应",Cached=d.Cached}:original.Reading;
            return new WidgetTile{Device=device,Reading=reading,Alpha=alpha,Fill=original==null?Fill(reading):original.Fill,
                X=p.X,Y=p.Y-60,Picture=original==null?d.Picture:original.Picture,Failures=original==null?0:original.Failures,GlobalIndex=d.GlobalIndex,PowerFrame=original==null?d.PowerFrame:original.PowerFrame};
        }
        static void DockRing(Graphics g,DockV2Device d,PointF pt,float r,float thick,float vis,float iconScale,float iconA,float powerAlpha,WidgetUiPreferences ui,Color foreground,float q=1) {
            var tile=DockTile(d,pt,vis);var state=tile.Device;var read=tile.Reading;
            if(read==null)return;
            bool audio=state.Kind=="audio";
            bool reliable=WidgetDevice.HasReliableDisplayLevel(state,read);
            bool muted=!audio&&(tile.Failures>0||read.Cached||!reliable);
            float settled=1-DockV2.Smooth(q/.42f);
            float visibleScale=d.SourceTile==null?1:DockV2.Mix(1,d.SourceTile.Size,settled);
            float sourceAlpha=d.SourceTile==null?1:DockV2.Mix(1,d.SourceTile.Alpha,settled);
            r*=visibleScale;thick*=visibleScale;iconScale*=visibleScale;vis*=sourceAlpha;iconA*=sourceAlpha;powerAlpha*=sourceAlpha;
            float fill=audio||!reliable?0:DockV2.Mix(d.Percent<0?tile.Fill:d.Percent/100f,tile.Fill,settled);
            var frame=tile.PowerFrame.Initialized?tile.PowerFrame:WidgetPowerTrack.StaticFrame(read,tile.Failures);
            var ink=ThemeCatalog.Foreground(ui,foreground);
            var color=ThemeCatalog.Ring(read,tile.Failures,ui,false,state.Kind,audio||!reliable?0:frame.Alpha,tile.GlobalIndex);
            var area=ThemeRingBounds(pt.X,pt.Y,r);
            if(vis>0&&r>0)DrawThemeRing(g,area,fill,vis,ui,ink,color,muted,false,0,0,audio||!reliable,thick);
            // Match the real open glyph scale and muted ink, and preserve the
            // approved compact treatment at the folded endpoint.
            float ordinaryGlyph=ThemeCatalog.Luxury(ui.WidgetTheme)?.94f:1.12f;
            float gs=iconScale*DockV2.Mix(1,ordinaryGlyph,settled);
            if(gs>.0001f&&iconA>.0001f){var glyph=g.Save();g.TranslateTransform(pt.X,pt.Y);g.ScaleTransform(gs,gs);
            if(ui.WidgetTheme==2||ui.WidgetTheme==7){var sh=g.Save();g.TranslateTransform(0,1.2f);DrawDeviceGlyph(g,state.Kind,tile.Picture,PointF.Empty,1,iconA*.65f*settled,ui,ui.WidgetTheme==2?Color.Black:Color.White,false);g.Restore(sh);}
            DrawDeviceGlyph(g,state.Kind,tile.Picture,PointF.Empty,1,iconA,ui,Tint(ink,(int)(iconA*DockV2.Mix(255,muted?191:255,settled))),ThemeCatalog.Adaptive(ui.WidgetTheme));g.Restore(glyph);}
            if(!audio&&reliable&&!muted&&powerAlpha>0&&r>0)DrawThemeCharge(g,area,fill,powerAlpha,ui,frame,thick);
        }
        static void DockRegularLabel(Graphics g,DockV2Device d,PointF center,float q,float alpha,WidgetUiPreferences ui,Color foreground){
            if(alpha<=.001f)return;
            float settle=1-DockV2.Smooth(q/.42f);
            var tile=DockTile(d,center,alpha*(d.SourceTile==null?1:DockV2.Mix(1,d.SourceTile.Alpha,settle)));
            float scale=DockV2.Mix(1,.85f,q)*(d.SourceTile==null?1:DockV2.Mix(1,d.SourceTile.Size,settle));
            var state=g.Save();g.TranslateTransform(center.X,center.Y);g.ScaleTransform(scale,scale);g.TranslateTransform(-center.X,-60);
            DrawTile(g,tile,false,ui,WidgetPalette.For(ui.WidgetTheme),0,0,foreground,tileLabels:true,tileGlyphs:false,globalIndex:tile.GlobalIndex);
            g.Restore(state);
        }
        static void DockOpenOrnaments(Graphics g,GraphicsPath shape,SizeF size,SizeF openLogical,WidgetUiPreferences ui,float q,DockV2Device[] open,PointF[] offsets){
            float a=1-DockV2.Smooth(q/.23f);if(a<=.0001f||open.Length==0)return;
            if(openLogical.IsEmpty)openLogical=size;
            var origSurface=new RectangleF(6,4,Math.Max(1,openLogical.Width-12),Math.Max(1,openLogical.Height-16));
            var original=open.Select((d,i)=>d.SourceTile==null?(offsets!=null&&i<offsets.Length?new PointF(openLogical.Width/2+offsets[i].X,openLogical.Height/2+offsets[i].Y-60):new PointF(openLogical.Width/2+(i-(open.Length-1)/2f)*104,openLogical.Height/2-76)):new PointF(d.SourceTile.X,d.SourceTile.Y)).ToArray();
            // Preserve the original lane topology even while the window shrinks.
            // Determining slots against a moving card changes rows at one tick.
            var saved=g.Save();g.SetClip(shape,CombineMode.Intersect);
            g.TranslateTransform((size.Width-openLogical.Width)/2,(size.Height-openLogical.Height)/2);
            using(var outline=ThemeOutline(origSurface,FrameRadius(origSurface,ThemeCatalog.CornerRadius(ui)),ui.WidgetTheme))
                DrawMaterialOrnamentsAt(g,outline,origSurface,ui,original,0,0,a);
            g.Restore(saved);
        }
        static void DockOpenExtras(Graphics g,SizeF size,WidgetUiPreferences ui,int page,int pages,string info,float q){
            float a=DockOrbit.TextAlpha(q);if(a<=.001f)return;var colors=WidgetPalette.For(ui.WidgetTheme);
            if(pages>1){float start=size.Width/2-(pages-1)*4.5f;for(int i=0;i<pages;i++)using(var dot=new SolidBrush(Tint(colors.Text,(int)((i==page?244:115)*a))))g.FillEllipse(dot,start+9*i-2,size.Height-20,4,4);}
            if(!String.IsNullOrEmpty(info)){var tag=new RectangleF(Math.Max(10,size.Width/2-83),Math.Max(6,size.Height-37),Math.Min(size.Width-20,166),23);
                using(var path=Rounded(tag.X,tag.Y,tag.Width,tag.Height,9))using(var brush=new SolidBrush(Tint(colors.Bottom,(int)(246*a))))g.FillPath(brush,path);
                Text(g,info,tag,11,Tint(colors.Text,(int)(255*a)),true);}
        }
        static string DockDeviceLabel(DockV2Device d){return d.Kind=="audio"?"音频":d.Percent<0?(d.Kind=="mouse"?"鼠标":d.Kind=="keyboard"?"键盘":d.Kind=="headset"?"耳机":d.Kind=="gamepad"?"手柄":"设备"):d.Percent+"%"+(d.Cached?"*":"");}

        internal static Bitmap RenderDockV2(SizeF size,float zoom,WidgetUiPreferences ui,DockSide side,float q,
                DockV2Device[] open,DockV2Device[] selected,DockV2Device oldSelected,float cross,Image backdrop,
                PointF[] layout=null,Image specialOpen=null,float specialPulse=0) {
            int bw=Math.Max(2,(int)Math.Round(size.Width*zoom)),bh=Math.Max(2,(int)Math.Round(size.Height*zoom));
            var stage=new Bitmap(bw,bh,PixelFormat.Format32bppPArgb);
            using(var g=Graphics.FromImage(stage))DrawDockV2(g,size,zoom,ui,side,q,open,selected,oldSelected,cross,backdrop,layout,specialOpen:specialOpen,specialPulse:specialPulse);
            return stage;
        }
        internal static void DrawDockV2(Graphics g,SizeF size,float zoom,WidgetUiPreferences ui,DockSide side,float q,
                DockV2Device[] open,DockV2Device[] selected,DockV2Device oldSelected,float cross,Image backdrop,
                PointF[] layout=null,float detailed=1,bool regularLabels=true,Color foreground=default(Color),bool flushEdge=false,Image specialOpen=null,float specialPulse=0,bool liveSpecial=false,SizeF openLogical=default(SizeF),int pageIndex=0,int pages=1,string information=null,Func<string,Color> deviceForeground=null) {
            var isolation=g.Save();
            try {
                g.SmoothingMode=SmoothingMode.AntiAlias;g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;g.ScaleTransform(zoom,zoom);
                int effective=ui.EffectiveDockStyle;
                if(openLogical.IsEmpty){var l=new WidgetUiLayout(Math.Max(1,open.Length),ui.Layout,ui.Dense,ui.ShowPercent,ui.ItemGap,ui.WidgetTheme);openLogical=new SizeF(l.Width,l.PanelHeight);}
                if(DockV2.Special(effective,ui.WidgetTheme)){DrawSpecialDock(g,size,ui,side,q,open,layout,specialOpen,specialPulse,foreground,liveSpecial,openLogical,pageIndex,pages,information);return;}
                bool orbit=effective==1;
                float lx=DockV2.Mix(6,.8f,q),ty=DockV2.Mix(4,.8f,q),rb=DockV2.Mix(12,.8f,q);
                float left=lx,right=lx;
                if(flushEdge) {
                    if(side==DockSide.Left)left+=.4f*q;if(side==DockSide.Right)right+=.4f*q;
                    if(side==DockSide.Top)ty+=.4f*q;if(side==DockSide.Bottom)rb+=.4f*q;
                }
                var bounds=new RectangleF(left,ty,Math.Max(1,size.Width-left-right),Math.Max(1,size.Height-ty-rb));
                
                float round=FrameRadius(bounds,DockV2.Mix(ThemeCatalog.CornerRadius(ui),Math.Min(size.Width,size.Height)/2,q));
                using(var shape=ThemeOutline(bounds,round,ui.WidgetTheme)) {
                    PaintWidgetShell(g,shape,bounds,round,backdrop,ui.Opacity,ui,foreground,glassCanvas:size);
                    DockOpenOrnaments(g,shape,size,openLogical,ui,q,open,layout);
                    g.SetClip(shape);
                    int style=effective;
                    var keep=selected.Select(s=>s.Id).ToArray();
                    var all=open.Concat(selected.Where(s=>!open.Any(d=>d.Id==s.Id))).ToArray();
                    var occupied=new List<RectangleF>();var origins=new List<PointF>();
                    var arc=orbit?DockOrbit.Positions(DockOrbit.SourceOffsets(open,selected,layout,side),side,q,ui.WidgetTheme):null;
                    for(int i=0;i<all.Length;i++) {
                        var d=all[i];int k=Array.IndexOf(keep,d.Id);
                        Color local=ThemeCatalog.Adaptive(ui.WidgetTheme)&&deviceForeground!=null?deviceForeground(d.Id):Color.Empty;
                        if(local.IsEmpty)local=foreground;
                        bool kept=(style==1 || style==3) && k>=0;
                        float cx=size.Width/2,cy=size.Height/2;
                        var expanded=layout!=null && i<layout.Length?new PointF(cx+layout[i].X,cy+layout[i].Y):
                            new PointF(cx+(i-(open.Length-1)/2f)*104,cy-16);
                        var end=k<0?new PointF(cx,cy):DockV2.Target(style,k,selected.Length,size,side);
                        var p=orbit?DockV2.Mix(expanded,end,q):DockV2.ItemCenter(style,i,all.Length,size,side,q,new PointF(expanded.X-cx,expanded.Y-cy),k,selected.Length);
                        if(orbit && kept)p=DockV2.Mix(expanded,new PointF(cx+arc[k].X,cy+arc[k].Y),DockV2.Smooth(q/.16f));
                        if(orbit && !kept) {
                            float pull=DockV2.Mix(1,.66f,1-DockOrbit.ExtraAlpha(q));
                            p=new PointF(cx+(expanded.X-cx)*pull,cy+(expanded.Y-cy)*pull);
                        }
                        
                        float v=kept?1:orbit?DockOrbit.ExtraAlpha(q):DockV2.ItemAlpha(style,k>=0,q);
                        float ia=kept?1:v;
                        if(i>=open.Length){float inAlpha=DockV2.Smooth(q/.47f);v*=inAlpha;ia*=inAlpha;}
                        if(style==3&&kept&&oldSelected!=null){v*=cross;ia*=cross;}
                        float ringRadius=orbit?DockV2.Mix(36,kept?14:2,q):DockV2.ItemRadius(style,k>=0,q);
                        if(v*detailed>.08f||ia*detailed>.08f)occupied.Add(new RectangleF(p.X-ringRadius-3,p.Y-ringRadius-3,2*ringRadius+6,2*ringRadius+6));
                        if(i<open.Length||open.Length==0)origins.Add(new PointF(expanded.X,expanded.Y-60));
                        DockRing(g,d,p,ringRadius,DockOrbit.RingStroke(ui,q),v*detailed,
                            orbit?(kept?1-.52f*q:1-q):DockV2.ItemIconScale(style,k>=0,q),ia*detailed,ia*detailed,ui,local,q);
                        if(regularLabels && ui.ShowPercent && i<open.Length && q<.32f) {
                            occupied.Add(new RectangleF(p.X-34,p.Y+DockOrbit.Radius(q)+2,68,24));
                            DockRegularLabel(g,d,p,q,DockOrbit.TextAlpha(q)*detailed,ui,local);
                        }
                    }
                    float grip=DockV2.Smooth((q-.53f)/.47f);
                    if(style==0) {
                        float shift=ThemeCatalog.Luxury(ui.WidgetTheme)?10*DockV2.Smooth(q):0;
                        float gx=size.Width/2+(DockV2.Across(side)?shift:0),gy=size.Height/2+(DockV2.Across(side)?0:shift);
                        if(grip>.05f)occupied.Add(DockV2.Across(side)?new RectangleF(gx-21,gy-3,42,6):new RectangleF(gx-3,gy-21,6,42));
                        var color=ThemeCatalog.C(ui.Accent);
                        if(DockV2.Across(side))DockFill(g,color,gx-20,gy-1.8f,40,3.6f,2,grip);
                        else DockFill(g,color,gx-1.8f,gy-20,3.6f,40,2,grip);
                    } else if(style==2)for(int i=0;i<selected.Length;i++) {
                        var p=DockV2.Target(style,i,selected.Length,size,side);
                        if(grip>.05f)occupied.Add(new RectangleF(p.X-4,p.Y-4,8,8));
                        DockFill(g,DockOrbit.RingTint(selected[i],ui),p.X-3.5f,p.Y-3.5f,7,7,4,grip);
                    } else if(style==3 && selected.Length>0 && q>.87f) {
                        Color currentInk=ThemeCatalog.Foreground(ui,deviceForeground==null?foreground:deviceForeground(selected[0].Id));
                        float alpha=DockV2.Smooth((q-.87f)/.13f);occupied.Add(new RectangleF(40,size.Height/2-12,48,24));
                        if(oldSelected!=null && cross<1) {
                            DockRing(g,oldSelected,DockV2.Target(3,0,1,size,side),14,DockOrbit.RingStroke(ui,1),1-cross,.48f,1-cross,1-cross,ui,deviceForeground==null?foreground:deviceForeground(oldSelected.Id));
                            DockLabel(g,DockDeviceLabel(oldSelected),new PointF(63,size.Height/2-1),18,alpha*(1-cross),ThemeCatalog.Foreground(ui,deviceForeground==null?foreground:deviceForeground(oldSelected.Id)),ui);
                        }
                        DockLabel(g,DockDeviceLabel(selected[0]),new PointF(63,size.Height/2-1),18,alpha*cross,currentInk,ui);
                    }

                    DrawDockOrnaments(g,shape,bounds,ui,side,q,origins.ToArray(),occupied,false);
                    DockOpenExtras(g,size,ui,pageIndex,pages,information,q);
                }
            } finally {g.Restore(isolation);}
        }
    }
}

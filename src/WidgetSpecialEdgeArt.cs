using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Linq;

namespace JiGe {
    internal static partial class WidgetArt {
        // Special-edge reference 02 PNGs: art centered 28/24 DIP from physical edge.
        internal static PointF SpecialEdgeCenter(SizeF s,DockSide side,int style,float q){
            float x=s.Width*.5f,y=s.Height*.5f;
            if(style==5){
                float n=3*DockV2.Smooth(q);
                if(side==DockSide.Right)x+=n;else if(side==DockSide.Left)x-=n;
                else if(side==DockSide.Bottom)y+=n;else if(side==DockSide.Top)y-=n;
            }
            return new PointF(x,y);
        }
        static int EdgeAlpha(float a){return (int)(255*DockV2.Clamp(a)+.5f);}
        static LinearGradientBrush EdgeGradient(RectangleF rect,float angle,float alpha,params int[] rgb){
            var brush=new LinearGradientBrush(rect,Color.White,Color.Black,angle);
            var blend=new ColorBlend(rgb.Length);
            for(int i=0;i<rgb.Length;i++){blend.Colors[i]=Tint(TC(rgb[i]),EdgeAlpha(alpha));blend.Positions[i]=i/(float)(rgb.Length-1);}
            brush.InterpolationColors=blend;return brush;
        }
        static void EdgePolygon(Graphics g,PointF[] pts,int rgb,float a){
            using(var b=new SolidBrush(Tint(TC(rgb),EdgeAlpha(a))))g.FillPolygon(b,pts);
        }
        static void EdgeStar(Graphics g,float x,float y,float radius,float a){
            var p=new PointF[8];for(int i=0;i<8;i++){float rr=i%2==0?radius:radius*.15f;p[i]=new PointF(x+rr*(float)Math.Cos(i*Math.PI/4),y+rr*(float)Math.Sin(i*Math.PI/4));}
            EdgePolygon(g,p,0xfffef2,a);
        }
        static void EdgeGem(Graphics g,float a){
            // The same eight-sector polygon tessellation and exact facet colors in themes.html/gem().
            var p=new PointF[9];var inner=new PointF[9];
            for(int j=0;j<=8;j++){double ang=(j+.5)*Math.PI/4;p[j]=new PointF(26*(float)Math.Cos(ang),18*(float)Math.Sin(ang));inner[j]=new PointF(p[j].X*.52f,p[j].Y*.52f);}
            for(int j=0;j<8;j++){
                double l=Math.Cos(2.3*j);
                EdgePolygon(g,new[]{p[j],p[j+1],inner[j]},l>.34?0xffffff:l>-.3?0xacbccb:0x6b7a8e,a);
                EdgePolygon(g,new[]{p[j+1],inner[j],inner[j+1]},l<0?0xfffdf5:0xcbdaf0,a);
                EdgePolygon(g,new[]{PointF.Empty,inner[j],inner[j+1]},l>0?0xf5faff:0xa8bdd4,a);
            }
            EdgeStar(g,10,-12,7,a);
        }
        static void EdgeChip(Graphics g,float a,float pulse,bool tray){
            var b=new RectangleF(-25,-25,50,50);
            using(var shadow=new SolidBrush(Tint(TC(0x72471b),EdgeAlpha(a))))g.FillEllipse(shadow,-25,tray?-25:-23,50,tray?50:51);
            using(var green=new SolidBrush(Tint(TC(0x064c39),EdgeAlpha(a))))g.FillEllipse(green,b);
            using(var m=EdgeGradient(b,46,a,0x9b6824,0xfff2b4,0xc48938,0xffe3a1)){
                using(var pen=new Pen(m,2))g.DrawEllipse(pen,b);
                using(var pen=new Pen(m,6))for(int j=0;j<12;j++)g.DrawArc(pen,-21,-21,42,42,j*30+6.3f,14.3f);
                using(var p=new Pen(m,1))g.DrawEllipse(p,-16,-16,32,32);
                {
                    // A symmetric vector spade ensures the tip and stem share the exact
                    // chip/tray center axis at every DPI; font side bearings cannot tilt it.
                    using(var spade=new GraphicsPath()){
                        spade.StartFigure();
                        spade.AddBezier(0,-10,-2,-7.4f,-9.4f,-3.5f,-9.4f,2);
                        spade.AddBezier(-9.4f,2,-9.4f,6,-5.4f,7.4f,-2.2f,4.8f);
                        spade.AddBezier(-2.2f,4.8f,-2.3f,7.1f,-3.2f,9,-5.3f,10);
                        spade.AddLine(-5.3f,10,5.3f,10);
                        spade.AddBezier(5.3f,10,3.2f,9,2.3f,7.1f,2.2f,4.8f);
                        spade.AddBezier(2.2f,4.8f,5.4f,7.4f,9.4f,6,9.4f,2);
                        spade.AddBezier(9.4f,2,9.4f,-3.5f,2,-7.4f,0,-10);
                        spade.CloseFigure(); using(var shapeScale=new Matrix()){shapeScale.Scale(.80f,.85f);spade.Transform(shapeScale);}g.FillPath(m,spade);
                    }
                }
            }
            using(var pen=new Pen(Tint(TC(0x6dae82),EdgeAlpha(a)),.7f))g.DrawEllipse(pen,-14,-14,28,28);
            EdgeStar(g,15,-17,3+2*pulse,a);
        }
        static void EdgeTray(Graphics g,PointF anchor,DockSide side,float alpha){
            // The right-edge source is 70x54; clip the portion beyond 23 DIP
            // from its anchor. Mirror/rotate only the tray, not the upright emblem.
            var st=g.Save();g.TranslateTransform(anchor.X,anchor.Y);
            if(side==DockSide.Left)g.ScaleTransform(-1,1);
            else if(side==DockSide.Top)g.RotateTransform(-90);
            else if(side==DockSide.Bottom)g.RotateTransform(90);
            for(int j=4;j>0;j--){
                float spread=j*.9f;using(var p=Rounded(-28-spread,-27-spread+1,70+2*spread,54+2*spread,19+spread))
                using(var b=new SolidBrush(Tint(Color.Black,EdgeAlpha(alpha*.075f))))g.FillPath(b,p);
            }
            var tray=new RectangleF(-28,-27,70,54);
            using(var p=Rounded(tray.X,tray.Y,tray.Width,tray.Height,19))
            using(var b=EdgeGradient(tray,57,alpha,0x444348,0x101014,0x08090b,0x28272a))
            using(var pen=new Pen(Tint(TC(0x100f13),EdgeAlpha(alpha)),1)){g.FillPath(b,p);g.DrawPath(pen,p);}
            using(var p=Rounded(-26.5f,-25.5f,68,51,18))
            using(var pen=new Pen(Tint(Color.White,EdgeAlpha(alpha*.27f)),.8f))g.DrawPath(pen,p);
            using(var p=Rounded(-23,-22,46,44,15))
            using(var b=new SolidBrush(Tint(TC(0x08090a),EdgeAlpha(alpha))))
            using(var pen=new Pen(Tint(TC(0xb7975d),EdgeAlpha(alpha*.60f)),.75f)){g.FillPath(b,p);g.DrawPath(pen,p);}
            g.Restore(st);
        }
        static Bitmap SpecialSource(DockV2Device[] page,WidgetUiPreferences ui){
            var l=new WidgetUiLayout(Math.Max(1,page.Length),ui.Layout,ui.Dense,ui.ShowPercent,ui.ItemGap,ui.WidgetTheme);
            var tiles=page.Select((d,i)=>{
                var xy=l.At(i);var dev=new WidgetDevice(d.Id,d.Id){Kind=d.Kind};
                var reading=new Reading("dock-preview"){Level=d.Kind=="audio"?"音频":d.Percent<0?"未知":d.Percent+"%",Online="已响应",Charge=d.Power?"充电中":"未充电",Cached=d.Cached};
                return new WidgetTile{Device=dev,Reading=reading,Alpha=1,Fill=Fill(reading),X=xy.X,Y=xy.Y,Picture=d.Picture,PowerFrame=d.PowerFrame};
            }).ToArray();
            return Render(l.Width,l.PanelHeight,1.5f,ui.Opacity,tiles,0,"",null,ui);
        }
        static void SpecialDrawSource(Graphics g,Image image,SizeF size,float alpha) {
            if(image==null||alpha<=.001f)return;
            var old=g.InterpolationMode;g.InterpolationMode=InterpolationMode.HighQualityBicubic;
            using(var attrs=new ImageAttributes()){
                var m=new ColorMatrix();m.Matrix33=alpha;attrs.SetColorMatrix(m);
                attrs.SetWrapMode(WrapMode.TileFlipXY);
                g.DrawImage(image,new[]{new PointF(0,0),new PointF(size.Width,0),new PointF(0,size.Height)},
                    new RectangleF(0,0,image.Width,image.Height),GraphicsUnit.Pixel,attrs);
            }g.InterpolationMode=old;
        }
        static void DrawSpecialBody(Graphics g,SizeF size,SizeF openLogical,WidgetUiPreferences ui,DockSide side,float q,DockV2Device[] open,PointF[] layout,Color foreground,int pageIndex,int pages,string information){
            float inset=DockV2.Mix(6,.8f,q),top=DockV2.Mix(4,.8f,q),bottom=DockV2.Mix(12,.8f,q);
            var bounds=new RectangleF(inset,top,Math.Max(1,size.Width-2*inset),Math.Max(1,size.Height-top-bottom));
            float radius=FrameRadius(bounds,DockV2.Mix(ThemeCatalog.CornerRadius(ui),Math.Min(size.Width,size.Height)/2,q));
            using(var outline=ThemeOutline(bounds,radius,ui.WidgetTheme)){
                PaintWidgetShell(g,outline,bounds,radius,null,ui.Opacity,ui,foreground,glassCanvas:size);
                DockOpenOrnaments(g,outline,size,openLogical,ui,q,open,layout);
                var clipped=g.Save();g.SetClip(outline);
                for(int i=0;i<open.Length;i++){
                    var offset=layout!=null&&i<layout.Length?layout[i]:new PointF((i-(open.Length-1)/2f)*104,-16);
                    var p=DockV2.ItemCenter(ui.EffectiveDockStyle,i,open.Length,size,side,q,offset,-1,0);
                    var r=DockV2.ItemRadius(ui.EffectiveDockStyle,false,q);var a=DockV2.ItemAlpha(ui.EffectiveDockStyle,false,q);
                    DockRing(g,open[i],p,r,DockOrbit.RingStroke(ui,q),a,DockV2.ItemIconScale(ui.EffectiveDockStyle,false,q),a,a,ui,foreground,q);
                    if(ui.ShowPercent&&q<.30f)DockRegularLabel(g,open[i],p,q,DockOrbit.TextAlpha(q),ui,foreground);
                }
                DockOpenExtras(g,size,ui,pageIndex,pages,information,q);g.Restore(clipped);
            }
        }
        static void DrawSpecialDock(Graphics g,SizeF size,WidgetUiPreferences ui,DockSide side,float q,
                DockV2Device[] open,PointF[] layout,Image image,float pulse,Color foreground,bool liveOnly=false,SizeF openLogical=default(SizeF),int pageIndex=0,int pages=1,string information=null){
            q=DockV2.Clamp(q);pulse=DockV2.Clamp(pulse);
            bool tray=ui.EffectiveDockStyle==5,chip=ui.WidgetTheme==12;
            var prior=g.Save();g.SetClip(new RectangleF(0,0,size.Width,size.Height),CombineMode.Intersect);
            if(!liveOnly&&q<=.000001f&&image!=null){SpecialDrawSource(g,image,size,1);g.Restore(prior);return;}
            float shell=1-DockV2.Smooth((q-.53f)/.43f);
            // Draw the live card directly whenever opaque. Only the material-to-
            // emblem phase needs a translucent body layer; never overlay a
            // second static card during convergence.
            if(shell>=.9999f)DrawSpecialBody(g,size,openLogical,ui,side,q,open,layout,foreground,pageIndex,pages,information);
            else if(shell>.001f){
                float scale;using(var matrix=g.Transform)scale=Math.Max(.25f,matrix.Elements[0]);
                int w=Math.Max(2,(int)Math.Ceiling(size.Width*scale)),h=Math.Max(2,(int)Math.Ceiling(size.Height*scale));
                using(var body=new Bitmap(w,h,PixelFormat.Format32bppPArgb)){
                    using(var b=Graphics.FromImage(body)){b.ScaleTransform(scale,scale);b.SmoothingMode=SmoothingMode.AntiAlias;b.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                        DrawSpecialBody(b,size,openLogical,ui,side,q,open,layout,foreground,pageIndex,pages,information);}
                    SpecialDrawSource(g,body,size,shell);
                }
            }

            float vis=DockV2.Smooth((q-.29f)/.62f);
            if(vis>.001f){
                var p=SpecialEdgeCenter(size,side,ui.EffectiveDockStyle,q);
                // Symbol is never cropped by the tray. Its initial tiny turn disappears
                // before the final upright artwork; an approach pulse uses the same phase.
                if(tray)EdgeTray(g,p,side,vis);
                var st=g.Save();g.TranslateTransform(p.X,p.Y);
                float u=.44f+.56f*vis+.11f*pulse+.085f*(float)Math.Sin(Math.PI*vis);
                float scale=(tray?.67f:.78f)*u;g.ScaleTransform(scale,scale);
                g.RotateTransform((1-vis)*(chip?74.48f:-19.48f));
                for(int j=4;j>0;j--){
                    float e=j*1.1f;using(var b=new SolidBrush(Tint(TC(0x08132e),EdgeAlpha(vis*.055f))))
                        g.FillEllipse(b,-(chip?25:24)-e,-(chip?25:17)-e+2,2*((chip?25:24)+e),2*((chip?25:17)+e));
                }
                if(chip)EdgeChip(g,vis,pulse,tray);else EdgeGem(g,vis);
                g.Restore(st);
            }
            g.Restore(prior);
        }
    }
}

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Linq;
using System.Runtime.InteropServices;

namespace JiGe {
    internal sealed class WidgetTile {
        internal WidgetDevice Device;
        internal Reading Reading;
        internal Image Picture;
        internal int Failures,GlobalIndex=-1;
        internal WidgetPowerFrame PowerFrame;
        internal float HoverAmount=-1;
        internal float X, Y, Alpha, Fill, Size=1, HitBottom=120, HitHalfWidth=49;
        internal bool Hit(float x,float y) {
            return Math.Abs(X-x)<HitHalfWidth && y>=Y+10 && y<=Y+HitBottom;
        }
    }

    internal static partial class WidgetArt {
        internal const float Height=144;
        const float RowPitch=128;
        internal static float Width(int count) { return count==0?284:24+(count==4?2:count)*104; }
        internal static float LayoutHeight(int count) { return Height+(count==4?RowPitch:0); }
        internal static PointF TilePosition(int index,int count) {
            return count==4 ? new PointF(64+index%2*104,index/2*RowPitch) : new PointF(64+index*104,0);
        }

        internal static float Fill(Reading reading) {
            int value;
            if (reading.Level.EndsWith("%") && Int32.TryParse(reading.Level.TrimEnd('%'),out value))
                return value/100f;
            switch(reading.Level) {
                case "极低": return 0.15f;
                case "低": return 0.30f;
                case "良好": return 0.70f;
                case "满档": return 1f;
                default: return 0;
            }
        }

        static Color Tint(Color color,int alpha) { return Color.FromArgb(Math.Max(0,Math.Min(255,alpha)),color); }
        static GraphicsPath Rounded(float x,float y,float width,float height,float radius) {
            var path=new GraphicsPath();
            float d=Math.Max(1,Math.Min(2*radius,Math.Min(width,height)));
            path.AddArc(x,y,d,d,180,90);
            path.AddArc(x+width-d,y,d,d,270,90);
            path.AddArc(x+width-d,y+height-d,d,d,0,90);
            path.AddArc(x,y+height-d,d,d,90,90);
            path.CloseFigure();
            return path;
        }
        static void Text(Graphics g,string content,RectangleF bounds,float size,Color color,bool bold) {
            using(var brush=new SolidBrush(color))
            using(var font=new Font("Microsoft YaHei UI",size,bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel))
            using(var format=new StringFormat { Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center,
                FormatFlags=StringFormatFlags.NoWrap,Trimming=StringTrimming.EllipsisCharacter })
                g.DrawString(content,font,brush,bounds,format);
        }
        internal static Bitmap Render(float width,float height,float scale,int opacity,IEnumerable<WidgetTile> tiles,
                float emptyAlpha,string emptyTitle,string hovered,WidgetUiPreferences ui=null,int page=0,int pages=1,
                string feedback=null,float clickScale=1,float tilt=0,float pulse=0,bool brand=false,Image backdrop=null,string tapped=null,float tapProgress=0,bool surfacePaint=true,Color foreground=default(Color),WidgetTiltFrame tiltFrame=default(WidgetTiltFrame),PointF glassMotion=default(PointF),float glassEnergy=0,PointF glassPointer=default(PointF),bool cacheLuxuryShell=true,GemSparkFrame gemSpark=default(GemSparkFrame),bool tileLabels=true,bool tileGlyphs=true,Func<string,Color> deviceForeground=null,LayoutOrnament[] motionOrnaments=null,GardenFrame gardenFrame=default(GardenFrame)) {
            ui=ui??new WidgetUiPreferences();
            var colors=WidgetPalette.For(ui.WidgetTheme);
            var layoutTiles=tiles.ToArray();if(ui.LocalSkin!=null&&ui.LocalSkin.IsGarden)return GardenRuntime.Render(width,height,scale,opacity,layoutTiles,ui,surfacePaint,tileLabels,tileGlyphs,page,pages,feedback,gardenFrame);GardenRuntime.Release();GardenDockNative.Release();if(ui.WidgetTheme==13)return RealStarArt.Render(width,height,scale,opacity,layoutTiles,ui,page,pages,surfacePaint,tileLabels,tileGlyphs);
            var bitmap=new Bitmap((int)Math.Ceiling(width*scale),(int)Math.Ceiling(height*scale),PixelFormat.Format32bppPArgb);
            using(var g=Graphics.FromImage(bitmap)) {
                g.SmoothingMode=SmoothingMode.AntiAlias;
                g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;
                g.ScaleTransform(scale,scale);
                if(clickScale!=1 || tilt!=0) {
                    g.TranslateTransform(width/2,height/2);
                    g.RotateTransform(tilt);
                    g.ScaleTransform(clickScale,clickScale);
                    g.TranslateTransform(-width/2,-height/2);
                }
                var surface=new RectangleF(6,4,width-12,height-16);
                float radius=FrameRadius(surface,ThemeCatalog.CornerRadius(ui));
                using(var outline=ThemeOutline(surface,radius,ui.WidgetTheme)) {
                    if(surfacePaint){
                        ReleaseFeltIfChanged(ui.WidgetTheme,surface,radius,scale);
                        bool stationary=!DisableMaterialCaches&&cacheLuxuryShell&&clickScale==1&&tilt==0&&tiltFrame.X==0&&tiltFrame.Y==0&&ThemeCatalog.Luxury(ui.WidgetTheme);
                        if(ui.LocalSkin!=null)ui.LocalSkin.Paint(g,outline,surface,opacity);
                        else if(!DrawCachedLuxuryShell(g,outline,surface,radius,width,height,scale,opacity,ui,stationary))
                            PaintWidgetShell(g,outline,surface,radius,backdrop,opacity,ui,foreground,(float)tiltFrame.X,(float)tiltFrame.Y,glassMotion,glassEnergy,glassPointer,new SizeF(width,height));
                    }
                    if(surfacePaint && ui.WidgetTheme==10 && glassEnergy>0)DrawLuxuryHoverShimmer(g,outline,surface,glassMotion,glassEnergy,glassPointer);
                    if(surfacePaint){if(motionOrnaments!=null)DrawLayoutMotionOrnaments(g,outline,surface,motionOrnaments,layoutTiles,(float)tiltFrame.X,(float)tiltFrame.Y);else DrawMaterialOrnaments(g,outline,surface,ui,layoutTiles.Where(t=>t.Alpha>.0001f),(float)tiltFrame.X,(float)tiltFrame.Y);}
                    if(surfacePaint&&ui.WidgetTheme==10&&motionOrnaments==null)DrawGemSpark(g,outline,surface,ui,layoutTiles,gemSpark);
                    var saved=g.Save();
                    g.SetClip(outline);
                    for(int tileIndex=0;tileIndex<layoutTiles.Length;tileIndex++) {
                        var tile=layoutTiles[tileIndex];
                        var tileTransform=g.Save();
                        g.TranslateTransform(tile.X,tile.Y+60);
                        float candy=ui.WidgetTheme==11?1+.028f*(tile.HoverAmount>=0?Clamp01(tile.HoverAmount):hovered==tile.Device.Id?1:0):1;
                        g.ScaleTransform(tile.Size*candy,tile.Size*candy);
                        g.TranslateTransform(-tile.X,-60);
                        Color tileInk=ThemeCatalog.Adaptive(ui.WidgetTheme)&&deviceForeground!=null?deviceForeground(tile.Device.Id):Color.Empty;
                        DrawTile(g,tile,hovered==tile.Device.Id,ui,colors,pulse,
                            tapped==tile.Device.Id ? tapProgress : 0,tileInk.IsEmpty?foreground:tileInk,(float)tiltFrame.X,(float)tiltFrame.Y,tileLabels,tileGlyphs,
                            tile.GlobalIndex>=0?tile.GlobalIndex:tileIndex);
                        g.Restore(tileTransform);
                    }
                    if(brand) {
                        using(var pen=new Pen(Tint(colors.Edge,210),2)) g.DrawEllipse(pen,width/2-14,height/2-16,28,28);
                        Text(g,"几",new RectangleF(width/2-13,height/2-15,26,26),16,colors.Text,true);
                    }
                    if(pages>1) {
                        float start=width/2-(pages-1)*4.5f;
                        for(int i=0;i<pages;i++)
                            using(var dot=new SolidBrush(Tint(colors.Text,i==page?244:115)))
                                g.FillEllipse(dot,start+9*i-2,height-20,4,4);
                    }
                    if(!String.IsNullOrEmpty(feedback)) {
                        var tag=new RectangleF(Math.Max(10,width/2-83),Math.Max(6,height-37),Math.Min(width-20,166),23);
                        using(var path=Rounded(tag.X,tag.Y,tag.Width,tag.Height,9))
                        using(var brush=new SolidBrush(Tint(colors.Bottom,246))) g.FillPath(brush,path);
                        Text(g,feedback,tag,11,colors.Text,true);
                    }
                    if (emptyAlpha>0) {
                        int textAlpha=(int)(255*emptyAlpha);
                        Text(g,emptyTitle,new RectangleF(16,39,width-32,28),16,Tint(colors.Text,textAlpha),true);
                        Text(g,"连接受支持的设备后自动显示",new RectangleF(16,72,width-32,26),12,
                            Tint(Color.FromArgb(205,226,242),textAlpha),false);
                    }
                    g.Restore(saved);
                }
            }
            if(ThemeCatalog.Luxury(ui.WidgetTheme) && tiltFrame.Active) {using(bitmap)return WidgetTilt.Project(bitmap,tiltFrame.X,tiltFrame.Y,scale);}
            return bitmap;
        }
        // Cache only the complete shell drawn on a blank physical canvas, never
        // devices, data, ornaments, battery levels or any pointer-dependent light.
        // The cache is single-entry, per render thread and disposed on key changes.
        sealed class LuxuryShellEntry : IDisposable {
            internal Bitmap Image;
            internal int Theme,Opacity;
            internal float Width,Height,Scale,Radius;
            internal bool Matches(int theme,int opacity,float width,float height,float scale,float radius){
                return Theme==theme&&Opacity==opacity&&Width==width&&Height==height&&Scale==scale&&Radius==radius;
            }
            public void Dispose(){if(Image!=null){Image.Dispose();Image=null;}}
        }
        [ThreadStatic] static LuxuryShellEntry cachedLuxuryShell;
        static bool DrawCachedLuxuryShell(Graphics target,GraphicsPath outline,RectangleF surface,float radius,float width,float height,float scale,int opacity,WidgetUiPreferences ui,bool stationary){
            bool legacy=ThemeCatalog.Luxury(ui.WidgetTheme);
            var old=cachedLuxuryShell;
            bool match=old!=null&&old.Matches(ui.WidgetTheme,opacity,width,height,scale,radius);
            if(!match&&old!=null){old.Dispose();cachedLuxuryShell=null;}
            if(!legacy||!stationary)return false;
            int w=(int)Math.Ceiling(width*scale),h=(int)Math.Ceiling(height*scale);
            if(w<1||h<1||(long)w*h*4>16*1024*1024)return false;
            if(cachedLuxuryShell==null){
                var image=new Bitmap(w,h,PixelFormat.Format32bppPArgb);
                try{
                    using(var g=Graphics.FromImage(image)){
                        g.SmoothingMode=SmoothingMode.AntiAlias;
                        g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;
                        g.ScaleTransform(scale,scale);
                        PaintWidgetShell(g,outline,surface,radius,null,opacity,ui);
                    }
                }catch{image.Dispose();throw;}
                cachedLuxuryShell=new LuxuryShellEntry{Image=image,Theme=ui.WidgetTheme,Opacity=opacity,Width=width,Height=height,Scale=scale,Radius=radius};
            }
            var state=target.Save();
            target.ResetTransform();target.CompositingMode=CompositingMode.SourceCopy;
            target.DrawImageUnscaled(cachedLuxuryShell.Image,0,0);target.Restore(state);
            return true;
        }
        internal static Bitmap DockGlyph(int width,int height,WidgetUiPreferences ui) {
            var image=new Bitmap(width,height,PixelFormat.Format32bppPArgb);
            var surface=new RectangleF(1,1,width-2,height-2);
            using(var g=Graphics.FromImage(image))
            using(var path=Rounded(surface.X,surface.Y,surface.Width,surface.Height,Math.Min(width,height)/2f-1))
            using(var glass=new LinearGradientBrush(surface,Color.FromArgb(180,66,100,125),
                    Color.FromArgb(210,18,33,56),LinearGradientMode.Vertical))
            using(var rim=new Pen(Color.FromArgb(144,227,245,255),1))
            using(var bead=new SolidBrush(Color.FromArgb(255,(ui.Accent>>16)&255,(ui.Accent>>8)&255,ui.Accent&255))) {
                g.SmoothingMode=SmoothingMode.AntiAlias;
                g.FillPath(glass,path);g.DrawPath(rim,path);
                float d=Math.Max(5,Math.Min(width,height)*.36f);
                g.FillEllipse(bead,(width-d)/2,(height-d)/2,d,d);
            }
            return image;
        }
        static float FrameRadius(RectangleF surface,float wanted) {
            return Math.Max(.5f,Math.Min(wanted,Math.Min(surface.Width,surface.Height)/2-.5f));
        }
        static void PaintWidgetShell(Graphics g,GraphicsPath outline,RectangleF surface,float radius,Image backdrop,int opacity,WidgetUiPreferences ui,Color foreground=default(Color),float tiltX=0,float tiltY=0,PointF glassMotion=default(PointF),float glassEnergy=0,PointF glassPointer=default(PointF),SizeF glassCanvas=default(SizeF)) {
            if(ui.WidgetTheme==2)return;
            if(ui.WidgetTheme==WidgetUiPreferences.ClearGlassTheme || ui.WidgetTheme==3){DrawClearGlass(g,outline,surface,radius,backdrop,opacity,ui.WidgetTheme==3,foreground,glassMotion,glassEnergy,glassPointer,glassCanvas,ui.BlurStrength);return;}
            if(ui.WidgetTheme==1) {DrawFrostShell(g,outline,surface,opacity,ui);return;}
            // Shadows use the same silhouette as the glass at all animation positions.
            for(int n=4;n>=1;n--) {
                float spread=n*.9f;
                using(var blur=Rounded(surface.X-spread,surface.Y+1-spread,surface.Width+spread*2,
                        surface.Height+spread*2,radius+spread))
                using(var sh=new SolidBrush(Color.FromArgb(10,4,11,26)))g.FillPath(sh,blur);
            }
            if(ui.WidgetTheme==0){DrawAeGlass(g,outline,surface,backdrop,opacity,ui.BlurStrength);return;}
            if(ui.WidgetTheme>=4){DrawMaterialShell(g,outline,surface,radius,opacity,ui,tiltX,tiltY);return;}
            var colors=WidgetPalette.For(ui.WidgetTheme);

            int alpha=(int)(opacity*2.36);
            using(var paint=new LinearGradientBrush(surface,Tint(colors.Top,alpha),Tint(colors.Bottom,alpha),67f))
                g.FillPath(paint,outline);
            var state=g.Save();
            g.SetClip(outline);
            using(var glow=new LinearGradientBrush(surface,Color.FromArgb(36,156,213,255),
                    Color.FromArgb(0,156,213,255),LinearGradientMode.Vertical))g.FillRectangle(glow,surface);
            g.Restore(state);
            using(var sheen=new LinearGradientBrush(surface,Tint(colors.Edge,130),Tint(colors.Edge,19),LinearGradientMode.Vertical))
            using(var border=new Pen(sheen,ui.WidgetTheme==3?1.7f:1.2f))g.DrawPath(border,outline);
        }
        // This skin lets the desktop compositor show the real wallpaper through it.
        // The center stays clear; the rounded edge displaces the sampled background.
        static void DrawClearGlass(Graphics g,GraphicsPath outline,RectangleF surface,float radius,Image backdrop,int opacity,bool liquid,Color foreground,PointF motion,float energy,PointF pointer,SizeF canvas,int blurStrength) {
            float strength=opacity/100f;energy=Clamp01(energy);
            var uv=new RectangleF(0,0,1,1);
            if(canvas.Width>0 && canvas.Height>0) {
                uv=new RectangleF(surface.X/canvas.Width,surface.Y/canvas.Height,surface.Width/canvas.Width,surface.Height/canvas.Height);
                pointer=new PointF(((pointer.X+1)*canvas.Width*.5f-surface.X)/surface.Width*2-1,
                    ((pointer.Y+1)*canvas.Height*.5f-surface.Y)/surface.Height*2-1);
            }
            using(var lens=GlassLens.Render(backdrop,surface.Width,surface.Height,radius,strength,liquid,motion,energy,pointer,uv,blurStrength)) {
                if(lens!=null){
                    // Fill the antialiased path directly; Graphics.SetClip is a binary mask.
                    using(var brush=new TextureBrush(lens,WrapMode.TileFlipXY))
                    using(var transform=new Matrix(surface.Width/lens.Width,0,0,surface.Height/lens.Height,surface.Left,surface.Top)){
                        brush.Transform=transform;g.FillPath(brush,outline);
                    }
                }
                else {
                    // No cached desktop sample yet: genuinely translucent fallback, without fabricating refraction.
                    using(var veil=new LinearGradientBrush(surface,Tint(Color.White,(int)((liquid?20:82)*strength)),Tint(Color.White,(int)((liquid?12:70)*strength)),LinearGradientMode.Vertical))g.FillPath(veil,outline);
                }
            }
            // Single antialiased edge. The V3 shader itself provides continuous specular thickness from the rounded SDF.
            using(var border=new LinearGradientBrush(surface,Tint(Color.White,(int)(80*strength)),Tint(Color.White,(int)(46*strength)),LinearGradientMode.ForwardDiagonal))
            using(var rim=new Pen(border,liquid?.55f:.48f)){rim.LineJoin=LineJoin.Round;g.DrawPath(rim,outline);}
        }

        static void DrawAeGlass(Graphics g,GraphicsPath outline,RectangleF surface,Image backdrop,int opacity,int blurStrength=0) {
            float opacityRatio=Math.Max(.45f,Math.Min(1f,opacity/100f));
            var restore=g.Save();
            g.SetClip(outline);
            if(backdrop!=null) {
                var oldInterpolation=g.InterpolationMode;
                g.InterpolationMode=InterpolationMode.HighQualityBicubic;
                using(var attrs=new ImageAttributes()) {
                    attrs.SetWrapMode(WrapMode.TileFlipXY);
                    var color=new ColorMatrix();
                    color.Matrix33=(.22f+.66f*opacityRatio)*Math.Max(0,Math.Min(1,blurStrength/100f));
                    attrs.SetColorMatrix(color);
                    using(var blurred=GlassLens.BlurredBackdrop(backdrop,blurStrength))if(blurred!=null)g.DrawImage(blurred,Rectangle.Round(surface),0,0,blurred.Width,blurred.Height,GraphicsUnit.Pixel,attrs);
                }
                g.InterpolationMode=oldInterpolation;
            }
            int shade=(int)(opacityRatio*DockV2.Mix(153,124,Math.Max(0,Math.Min(1,blurStrength/100f))));
            using(var tint=new LinearGradientBrush(surface,Color.FromArgb(shade,115,146,174),
                Color.FromArgb(Math.Min(230,shade+73),9,26,50),74f))
                g.FillRectangle(tint,surface);
            // The bright near corner, quieter middle of the rim, and soft opposing glint
            // follow one continuous path instead of doubling the entire shell.
            float span=Math.Min(surface.Width,160f),rise=Math.Min(surface.Height*.57f,82f);
            DrawAeGlow(g,new RectangleF(surface.Left-span*.22f,surface.Top-rise*.53f,span*1.20f,rise*1.45f),
                Color.FromArgb(135,216,231,255));
            DrawAeGlow(g,new RectangleF(surface.Right-span*.72f,surface.Bottom-rise*.67f,span*.89f,rise*1.23f),
                Color.FromArgb(62,190,219,253));
            // A concentrated specular cap like the reference: centered on the small
            // pill; in the wide shape the same cap moves continuously onto its upper shoulder.
            float compact=1-DockV2.Smooth((surface.Width-48)/126f);
            float hotX=surface.Left+surface.Width*DockV2.Mix(.23f,.52f,compact);
            float hotW=Math.Min(62,Math.Max(8,surface.Width*.60f));
            DrawAeGlow(g,new RectangleF(hotX-hotW/2,surface.Top-6,hotW,17),
                Color.FromArgb(211,249,254,255));
            var lip=surface;
            using(var veil=new LinearGradientBrush(lip,Color.FromArgb(42,223,237,255),Color.FromArgb(0,223,237,255),
                    LinearGradientMode.Vertical))g.FillRectangle(veil,lip);
            using(var inset=new LinearGradientBrush(surface,Color.FromArgb(97,211,229,255),
                    Color.FromArgb(70,166,192,231),LinearGradientMode.ForwardDiagonal))
            using(var edge=new Pen(inset,2.4f))g.DrawPath(edge,outline);
            g.Restore(restore);
            using(var edgeFade=new LinearGradientBrush(surface,Color.White,Color.White,LinearGradientMode.ForwardDiagonal)) {
                edgeFade.InterpolationColors=new ColorBlend {
                    Colors=new[]{Color.FromArgb(244,251,254,255),Color.FromArgb(201,223,242,255),Color.FromArgb(187,206,224,243),
                        Color.FromArgb(173,205,229,251),Color.FromArgb(225,244,250,255)},
                    Positions=new[]{0f,.18f,.50f,.78f,1f}
                };
                using(var rim=new Pen(edgeFade,1.25f)){rim.LineJoin=LineJoin.Round;g.DrawPath(rim,outline);}
            }
        }
        static void DrawAeGlow(Graphics g,RectangleF area,Color center) {
            using(var ellipse=new GraphicsPath()) {
                ellipse.AddEllipse(area);
                using(var glow=new PathGradientBrush(ellipse)) {
                    glow.CenterColor=center; glow.SurroundColors=new[]{Tint(center,0)};
                    g.FillPath(glow,ellipse);
                }
            }
        }
        static void DrawTile(Graphics g,WidgetTile tile,bool hovered,WidgetUiPreferences ui,WidgetPalette palette,float pulse,float tap,Color foreground,float tiltX=0,float tiltY=0,bool tileLabels=true,bool tileGlyphs=true,int globalIndex=-1) {
            float x=tile.X,fade=tile.Alpha;float hover=tile.HoverAmount>=0?Clamp01(tile.HoverAmount):hovered?1:0;
            var state=tile.Device;var reading=tile.Reading;
            if(fade<=0||reading==null||state==null)return;
            bool audio=state.Kind=="audio";
            var power=tile.PowerFrame.Initialized?tile.PowerFrame:WidgetPowerTrack.StaticFrame(reading,tile.Failures);
            bool reliable=WidgetDevice.HasReliableDisplayLevel(state,reading);
            bool muted=!audio&&(tile.Failures>0||reading.Cached||!reliable);
            float batteryFill=audio||!reliable?0:tile.Fill;
            var ink=ThemeCatalog.Foreground(ui,foreground);
            var white=Tint(ink,(int)(fade*(muted?191:255)));
            // Transparent text has no panel fill, so keep its original dark-side
            // legibility shadow, but smoothly retire it as adaptive ink darkens.
            // Drawing a translated black copy under dark ink doubles glyph strokes.
            float clearShadow=ui.WidgetTheme==2?Clamp01((ink.GetBrightness()-.55f)/.45f):0;
            var typeInk=ui.WidgetTheme==2?Tint(ink,(int)(255*fade)):white;
            
            if(tileGlyphs){
            // Stable ring/label geometry shared across all themes, no baked 2-device data.
            var ring=new RectangleF(x-36,24,72,72);
            var color=ThemeCatalog.Ring(reading,tile.Failures,ui,false,state.Kind,audio||!reliable?0:power.Alpha,globalIndex);
            float cy=ring.Top+ring.Height/2;
            if (hover>0) {
                var hoverInk=ink.GetBrightness()<.5f?Color.FromArgb(39,73,99):Color.FromArgb(225,244,255);
                var halo=ring;halo.Inflate(5.5f,5.5f);
                DrawAeGlow(g,halo,Tint(hoverInk,(int)(42*fade*hover)));
                using(var shine=new Pen(Tint(hoverInk,(int)(72*fade*hover)),.85f))g.DrawEllipse(shine,halo);
            }
            DrawThemeRing(g,ring,batteryFill,fade,ui,ink,color,muted,hovered,tiltX,tiltY,audio||!reliable,hoverAmount:hover);
            if(tap>0&&tap<1) {
                var accentRing=ring;float spread=ui.RingWidth/2f+1.5f+tap*1.25f;
                accentRing.Inflate(spread,spread);float envelope=(float)Math.Sin(Math.PI*tap)*fade;
                var flash=audio||!reliable?ThemeCatalog.DeviceAccent(ui,globalIndex,state.Kind):color;
                using(var light=new Pen(Tint(flash,(int)(176*envelope)),2.2f)){
                    light.StartCap=light.EndCap=LineCap.Round;g.DrawArc(light,accentRing,-120+tap*296,64);
                }
            }
            var glyph=g.Save();float spring=tap>0?(float)(Math.Sin(Math.PI*2*tap)*(1-tap)):0;
            g.TranslateTransform(x,cy-3.5f*spring);g.RotateTransform(5*spring);
            float glyphScale=(ThemeCatalog.Luxury(ui.WidgetTheme)?.94f:1.12f)+.07f*spring;
            if(ui.WidgetTheme==11)glyphScale*=1+.06f*hover;
            g.ScaleTransform(glyphScale,glyphScale);g.TranslateTransform(-x,-52);
            if(ui.WidgetTheme==7||ui.WidgetTheme==2&&clearShadow>0){
                var sh=g.Save();g.TranslateTransform(0,1.2f);
                DrawDeviceGlyph(g,state.Kind,tile.Picture,new PointF(x,52),1,fade*.65f*(ui.WidgetTheme==2?clearShadow:1),ui,
                    ui.WidgetTheme==2?Color.Black:Color.White,false);g.Restore(sh);
            }
            DrawDeviceGlyph(g,state.Kind,tile.Picture,new PointF(x,52),1,fade,ui,white,ThemeCatalog.Adaptive(ui.WidgetTheme));
            g.Restore(glyph);
            if(!audio&&reliable&&!muted)DrawThemeCharge(g,ring,batteryFill,fade,ui,power);
            }
            if(!tileLabels)return;
            if(reading.Source==Rainy0102.PendingSource) {
                string status=reading.Note.IndexOf("重试",StringComparison.Ordinal)>=0?"待重试":"读取中";
                Text(g,status,new RectangleF(x-45,ui.ShowPercent?95:79,90,25),ui.ShowPercent?15:11,white,true);
                if(ui.ShowPercent)Text(g,"接收器已连接",new RectangleF(x-49,121,98,15),10,white,false);
                return;
            }
            if(audio||!reliable){
                if(ui.ShowPercent){
                    var label=new RectangleF(x-46,100,92,31);
                    // Han glyphs occupy roughly the full em; the digits use a
                    // cap-height. Match their actual visible size and baseline.
                    float size=ThemeCatalog.Luxury(ui.WidgetTheme)?16.5f:20f;
                    if(ThemeCatalog.Luxury(ui.WidgetTheme))label.Offset(0,-.67f);
                    if(ui.WidgetTheme==7||ui.WidgetTheme==2&&clearShadow>0){
                        var shadow=label;shadow.Offset(1,1.3f);
                        ThemeLabel(g,WidgetDevice.DisplayKind(state.Kind),shadow,size,Tint(ui.WidgetTheme==7?Color.White:Color.Black,(int)(125*fade*(ui.WidgetTheme==2?clearShadow:1))),true,ui);
                    }
                    ThemeLabel(g,WidgetDevice.DisplayKind(state.Kind),label,size,typeInk,true,ui);
                }return;
            }
            string level=DisplayLevel(tile);
            if(ui.ShowPercent) {
                var bounds=new RectangleF(x-46,100,92,31);
                if(ui.WidgetTheme==7||ui.WidgetTheme==2&&clearShadow>0){
                    var shadow=bounds;shadow.Offset(1,1.3f);
                    ThemeLabel(g,level,shadow,22,Tint(ui.WidgetTheme==7?Color.White:Color.Black,(int)(125*fade*(ui.WidgetTheme==2?clearShadow:1))),true,ui);
                }
                ThemeLabel(g,level,bounds,22,white,true,ui);
                // The asterisk is the only secondary cache marker; keep its row aligned.
            }
        }

        internal static bool IsStoredRainy(WidgetTile tile) {
            return tile.Device.Id==Widget.RainyDisplayId && tile.Failures==0 &&
                tile.Reading!=null && tile.Reading.Cached && WidgetDevice.HasDisplayLevel(tile.Reading) &&
                tile.Reading.MeasuredAtUtc.HasValue &&
                tile.Reading.Source=="Rainy75 上次有线读取";
        }
        internal static string DisplayLevel(WidgetTile tile) {
            if(tile==null||tile.Device==null)return "—";
            if(!WidgetDevice.HasReliableDisplayLevel(tile.Device,tile.Reading))return WidgetDevice.DisplayKind(tile.Device.Kind);
            return tile.Reading.Level+(tile.Reading.Cached||tile.Failures>0?"*":"");
        }
        static void Stroke(Graphics g,Pen pen,RectangleF ring,float fill) {
            // GDI+ can fail on near-zero arcs with round end caps.
            // Wait until the animated sweep is large enough to draw reliably.
            if (Single.IsNaN(fill) || Single.IsInfinity(fill) || fill*360<1) return;
            pen.StartCap=pen.EndCap=LineCap.Round;
            if (fill>=1) g.DrawEllipse(pen,ring);
            else g.DrawArc(pen,ring,-90,fill*360);
        }

        [StructLayout(LayoutKind.Sequential)]
        struct Blend { public byte Operation, Flags, Opacity, Format; }
        [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr window);
        [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr window,IntPtr dc);
        [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr dc);
        [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr dc);
        [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr dc,IntPtr item);
        [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr item);
        [DllImport("user32.dll",SetLastError=true)]
        static extern bool UpdateLayeredWindow(IntPtr window,IntPtr screen,ref Point position,
            ref Size size,IntPtr content,ref Point origin,int key,ref Blend blend,int flags);

        internal static void Present(IntPtr window,Bitmap bitmap,Point position,byte opacity=255) {
            IntPtr screen=GetDC(IntPtr.Zero);
            if (screen==IntPtr.Zero) throw new InvalidOperationException("无法取得屏幕绘图环境");
            IntPtr content=IntPtr.Zero, dib=IntPtr.Zero, previous=IntPtr.Zero;
            try {
                content=CreateCompatibleDC(screen);
                if (content==IntPtr.Zero) throw new InvalidOperationException("无法建立组件绘图环境");
                dib=bitmap.GetHbitmap(Color.FromArgb(0));
                previous=SelectObject(content,dib);
                var size=bitmap.Size;
                var origin=Point.Empty;
                var blend=new Blend { Opacity=opacity,Format=1 };
                if (!UpdateLayeredWindow(window,screen,ref position,ref size,content,ref origin,0,ref blend,2))
                    throw new System.ComponentModel.Win32Exception();
                GlassSourceCapture.Remember(window,bitmap,opacity);
            } finally {
                if (previous!=IntPtr.Zero && previous!=new IntPtr(-1)) SelectObject(content,previous);
                if (dib!=IntPtr.Zero) DeleteObject(dib);
                if (content!=IntPtr.Zero) DeleteDC(content);
                ReleaseDC(IntPtr.Zero,screen);
            }
        }
    }
}


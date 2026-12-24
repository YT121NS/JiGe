using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Diagnostics;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace JiGe {
    // Full control panel shares the production mini panel optical material. Only
    // navigation and toolbar surfaces are glass; content remains readable matte UI.
    internal sealed partial class ControlPanelWindow {
        Bitmap controlScene, railGlass, headerGlass, railPanelBase;
        DateTime nextBackdropCapture;
        Size lastRailSize,lastHeaderSize; bool lastMaterialDark,lastMaterialHighContrast, materialReady; int materialRevision;
        readonly Dictionary<string,Bitmap> staticPreviewFrames=new Dictionary<string,Bitmap>(); long previewBytes;
        readonly Dictionary<string,Bitmap> quietPills=new Dictionary<string,Bitmap>(); long quietPillBytes;
        long controlSceneHash;
        Rectangle controlSceneBounds;
        readonly Timer controlMaterialTimer=new Timer{Interval=33};
        readonly Timer pageMotionTimer=new Timer{Interval=16};
        readonly Stopwatch pageMotionClock=new Stopwatch();
        SmoothPanel pageMotionOverlay;
        Bitmap pageMotionFrom,pageMotionTo;
        Label railSection,railSettingsSection; PanelButton railLight,railDark; RectangleF navPill,navFrom,navTo; Bitmap navPillFrame; Point navPillFrameAt; readonly Timer navMotionTimer=new Timer{Interval=16}; readonly Stopwatch navClock=new Stopwatch();
        internal bool AppleMotionAllowed {get{return !SystemInformation.HighContrast && SystemInformation.IsMenuAnimationEnabled;}}
        void BuildApplePanel(){
            railSection=Label("设备",small,true);railSettingsSection=Label("偏好设置",small,true);railLight=(PanelButton)Button("☀  浅色",false);railDark=(PanelButton)Button("☾  深色",false);railLight.AccessibleName="左栏浅色模式";railDark.AccessibleName="左栏深色模式";railLight.Font=railDark.Font=small;rail.Controls.AddRange(new Control[]{railLight,railDark});railLight.Click+=delegate{SelectRailTheme(1);};railDark.Click+=delegate{SelectRailTheme(2);};tips.SetToolTip(railLight,"完整控制面板：浅色模式");tips.SetToolTip(railDark,"完整控制面板：深色模式");
            foreach(var l in new[]{railSection,railSettingsSection}){l.BackColor=Color.Transparent;rail.Controls.Add(l);} railSection.Visible=railSettingsSection.Visible=false; navMotionTimer.Tick+=delegate{float t=Math.Min(1,navClock.ElapsedMilliseconds/280f);float q=1-(1-t)*(1-t)*(1-t);navPill=new RectangleF(navFrom.X+(navTo.X-navFrom.X)*q,navFrom.Y+(navTo.Y-navFrom.Y)*q,navFrom.Width+(navTo.Width-navFrom.Width)*q,navFrom.Height+(navTo.Height-navFrom.Height)*q);if(t>=1){navPill=navTo;navMotionTimer.Stop();}UpdateNavFrame();rail.Invalidate(true);};
            rail.Paint+=delegate(object sender,PaintEventArgs e){PaintGlassPanel(e.Graphics,rail,railGlass);};
            header.Paint+=delegate(object sender,PaintEventArgs e){PaintGlassPanel(e.Graphics,header,headerGlass);};
            rail.Resize+=delegate{RebuildControlMaterial();RequestNavigationMotion();};
            rail.LocationChanged+=delegate{RequestNavigationMotion();};
            header.Resize+=delegate{RebuildControlMaterial();};
            LocationChanged+=delegate{RequestNavigationMotion();};
            Resize+=delegate{RequestNavigationMotion();};
            InitializeNavigationPointer(); navigationProjectionTimer.Tick+=delegate{ProjectNavigation(false);bool pointerActive=TickNavigationPointer();if(!pointerActive&&DateTime.UtcNow-lastNavigationMotion>TimeSpan.FromMilliseconds(180)&&!navigationProjectionPending&&!projectionDirty)navigationProjectionTimer.Stop();};
            controlMaterialTimer.Tick+=delegate{if(!testMode&&Visible&&WindowState!=FormWindowState.Minimized)RefreshControlMaterial();};
            Shown+=delegate {StartThemeThumbWarmup();if(!testMode){nextBackdropCapture=DateTime.MinValue;RefreshControlMaterial();controlMaterialTimer.Start();}};
            Deactivate+=delegate{nextBackdropCapture=DateTime.UtcNow.AddMilliseconds(350);};
            Activated+=delegate{nextBackdropCapture=DateTime.UtcNow.AddMilliseconds(100);};
            pageMotionTimer.Tick+=delegate{
                if(pageMotionOverlay==null||pageMotionOverlay.IsDisposed){EndPageMotion();return;}
                if(pageMotionClock.ElapsedMilliseconds>=210){EndPageMotion();return;}
                pageMotionOverlay.Invalidate();
            };
            foreach(var c in new Control[]{brand,brandMark,title,hint,message})c.BackColor=Color.Transparent;
        }
        void SyncRailTheme(){if(railLight==null||railDark==null)return;railLight.Tag=!dark;railDark.Tag=dark;StyleButton(railLight,!dark,false);StyleButton(railDark,dark,false);railLight.AccessibleDescription=!dark?"当前显示浅色":"切换为浅色";railDark.AccessibleDescription=dark?"当前显示深色":"切换为深色";railLight.Invalidate();railDark.Invalidate();}
        void SelectRailTheme(int mode){if(prefs.Theme==mode)return;int scroll=ContentPosition();var old=SnapshotPage();prefs.Theme=mode;Save();RestyleCurrentPanel();SyncRailTheme();SetContentScroll(scroll);BeginPageMotion(old);}
        void ArrangeRailTheme(bool narrow){if(railLight==null||railDark==null)return;int y=(int)(rail.Height/scale);if(narrow){railLight.Text="☀";railDark.Text="☾";Place(rail,railLight,8,y-84,40,36);Place(rail,railDark,8,y-44,40,36);}else{railLight.Text="☀  浅色";railDark.Text="☾  深色";Place(rail,railLight,12,y-48,88,36);Place(rail,railDark,104,y-48,88,36);}}
        void ClearControlScene(){if(controlScene!=null)controlScene.Dispose();controlScene=null;controlSceneHash=0;controlSceneBounds=Rectangle.Empty;navigationSourceRevision++;}
        void RefreshControlMaterial(){
            if(IsDisposed||!IsHandleCreated||testMode||SystemInformation.HighContrast||Form.ActiveForm!=this||DateTime.UtcNow<nextBackdropCapture||WindowState==FormWindowState.Minimized)return;
            QueueNavigationCapture();
        }
        // Actual optical renderer with synthetic, coordinate-known input in native fixtures.
        internal void SetControlDesignScene(Bitmap image){
            Rectangle bounds;if(!MiniBackdropCapture.TryPhysicalWindowBounds(Handle,out bounds))bounds=Bounds;
            SetNavigationSceneFixture(image,bounds);
        }
        Bitmap InternalDesignScene(){
            var b=new Bitmap(200,140,PixelFormat.Format32bppPArgb);
            using(var g=Graphics.FromImage(b)){
                var r=new Rectangle(0,0,b.Width,b.Height);
                using(var baseFill=new LinearGradientBrush(r,dark?Color.FromArgb(25,34,40):Color.FromArgb(220,235,250),dark?Color.FromArgb(38,30,45):Color.FromArgb(255,248,234),55))g.FillRectangle(baseFill,r);
                using(var path=new GraphicsPath()){
                    path.AddEllipse(-35,-45,180,180);
                    using(var glow=new PathGradientBrush(path)){glow.CenterColor=dark?Color.FromArgb(135,26,94,91):Color.FromArgb(155,184,217,249);glow.SurroundColors=new[]{Color.Transparent};g.FillPath(glow,path);}
                }
                using(var path=new GraphicsPath()){
                    path.AddEllipse(95,30,155,170);
                    using(var glow=new PathGradientBrush(path)){glow.CenterColor=dark?Color.FromArgb(115,95,65,111):Color.FromArgb(140,252,232,195);glow.SurroundColors=new[]{Color.Transparent};g.FillPath(glow,path);}
                }
            }return b;
        }
        Bitmap GlassFor(Control c,Bitmap scene){
            if(c.Width<2||c.Height<2||ClientSize.Width<=0||ClientSize.Height<=0)return null;
            Rectangle at=c.Parent==this?c.Bounds:new Rectangle(c.Parent.Left+c.Left,c.Parent.Top+c.Top,c.Width,c.Height);
            RectangleF crop=new RectangleF(at.X*scene.Width/(float)ClientSize.Width,at.Y*scene.Height/(float)ClientSize.Height,at.Width*scene.Width/(float)ClientSize.Width,at.Height*scene.Height/(float)ClientSize.Height);
            return RenderGlassMaterial(c,scene,crop);
        }
        Bitmap RenderGlassMaterial(Control c,Bitmap scene,RectangleF crop){return RenderGlassMaterial(c.Size,scene,crop,dark,P(22));}
        static Bitmap RenderGlassMaterial(Size size,Bitmap scene,RectangleF crop,bool dark,int radius){
            using(var source=new Bitmap(Math.Max(4,Math.Min(220,size.Width)),Math.Max(4,Math.Min(250,size.Height)),PixelFormat.Format32bppPArgb)){
                using(var g=Graphics.FromImage(source)){g.InterpolationMode=InterpolationMode.HighQualityBicubic;g.DrawImage(scene,new Rectangle(0,0,source.Width,source.Height),crop,GraphicsUnit.Pixel);}
                Bitmap material;
                if(dark){
                    material=new Bitmap(size.Width,size.Height,PixelFormat.Format32bppPArgb);
                    using(var g=Graphics.FromImage(material)){
                        var r=new Rectangle(0,0,size.Width,size.Height);g.DrawImage(source,r);
                        using(var lens=GlassLens.Render(source,size.Width,size.Height,radius,1,true,blurStrength:40)){if(lens!=null)g.DrawImage(lens,r);}
                        using(var tint=new SolidBrush(Color.FromArgb(194,28,34,39)))g.FillRectangle(tint,r);
                    }
                }else{
                    // Use the accepted mini optical renderer and a regular, text-safe
                    // neutral wash. This keeps the underlying scene visible without a blue slab.
                    material=AppleMiniDesign.Material(source,size,PointF.Empty,PointF.Empty,0);
                    if(material!=null)using(var g=Graphics.FromImage(material))using(var tint=new SolidBrush(Color.FromArgb(142,255,255,255)))g.FillRectangle(tint,0,0,size.Width,size.Height);
                }
                return material;
            }
        }
        void RebuildControlMaterial(bool forced=false){
            if(rail==null||header==null||IsDisposed)return;
            if(!forced&&materialReady&&rail.Size==lastRailSize&&header.Size==lastHeaderSize&&lastMaterialDark==dark&&lastMaterialHighContrast==SystemInformation.HighContrast)return;
            lastRailSize=rail.Size;lastHeaderSize=header.Size;lastMaterialDark=dark;lastMaterialHighContrast=SystemInformation.HighContrast;materialReady=true;materialRevision++;ClearQuietPills();
            if(railPanelBase!=null){railPanelBase.Dispose();railPanelBase=null;}
            if(railGlass!=null){railGlass.Dispose();railGlass=null;}if(headerGlass!=null){headerGlass.Dispose();headerGlass=null;}
            if(!SystemInformation.HighContrast){
                using(var fallback=controlScene==null?InternalDesignScene():null){
                    var scene=controlScene??fallback;railGlass=controlScene==null?GlassFor(rail,scene):ProjectedNavigationGlass();
                    using(var headerScene=InternalDesignScene())headerGlass=GlassFor(header,headerScene);
                }
            }
            if(rail.Width>1&&rail.Height>1)railPanelBase=BuildRailShell(rail.Size,railGlass,paper,rail.BackColor,dark,scale);
            lastProjectedNavigation=PhysicalNavigationRect();UpdateNavFrame();rail.Invalidate(true);header.Invalidate(true);
        }
        void PaintGlassPanel(Graphics g,Panel owner,Bitmap bmp){
            if(owner==rail&&railPanelBase!=null){g.DrawImageUnscaled(railPanelBase,0,0);if(navPillFrame!=null)g.DrawImageUnscaled(navPillFrame,navPillFrameAt);PaintNavigationPointer(g);return;}
            PaintGlassPanelBase(g,owner,bmp);if(owner==rail){if(navPillFrame!=null)g.DrawImageUnscaled(navPillFrame,navPillFrameAt);PaintNavigationPointer(g);}
        }
        void PaintGlassPanelBase(Graphics g,Panel owner,Bitmap bmp){
            if(owner==header){g.Clear(paper);return;}
            PaintRailShell(g,owner.Size,bmp,paper,owner.BackColor,dark,scale);
        }
        static Bitmap BuildRailShell(Size size,Bitmap bmp,Color background,Color fallback,bool shade,float factor){
            if(size.Width<2||size.Height<2)return null;
            var frame=new Bitmap(size.Width,size.Height,PixelFormat.Format32bppPArgb);
            try{using(var g=Graphics.FromImage(frame))PaintRailShell(g,size,bmp,background,fallback,shade,factor);return frame;}
            catch{frame.Dispose();throw;}
        }
        // Paint bitmap material into a smooth geometric path; SetClip uses a
        // binary pixel region in GDI+, leaving jagged colored corners.
        static void FillMaskedBitmap(Graphics g,Bitmap bitmap,Rectangle target,GraphicsPath shape){
            if(bitmap==null||target.Width<1||target.Height<1)return;
            using(var brush=new TextureBrush(bitmap,WrapMode.Clamp)){
                brush.ScaleTransform(target.Width/(float)bitmap.Width,target.Height/(float)bitmap.Height,MatrixOrder.Append);
                brush.TranslateTransform(target.X,target.Y,MatrixOrder.Append);
                g.FillPath(brush,shape);
            }
        }
        // Analytic antialiasing: compose glass, neutral veil and moving light
        // first, then apply ONE sub-pixel coverage mask. No overlapping
        // anti-aliased paths or native regions can darken/duplicate this rim.
        static float PillDepth(float x,float y,RectangleF box,float radius) {
            float hx=box.Width*.5f,hy=box.Height*.5f;
            float dx=Math.Abs(x-(box.X+hx))-hx+radius;
            float dy=Math.Abs(y-(box.Y+hy))-hy+radius;
            float a=Math.Max(0,dx),b=Math.Max(0,dy);
            if(a==0&&b==0)return radius-Math.Max(dx,dy);
            if(a==0)return radius-b;if(b==0)return radius-a;
            return radius-(float)Math.Sqrt(a*a+b*b);
        }
        static float PillCoverage(int x,int y,RectangleF box,float radius,float depth){
            if(depth>=1.21f)return 1f;if(depth<=-1.21f)return 0;
            // Integrate a half-pixel optical feather as well as geometric coverage.
            // A straight tangent then transitions as gently as the curved cap.
            float n=0;
            for(int sy=0;sy<8;sy++)for(int sx=0;sx<8;sx++){
                float sd=PillDepth(x+(sx+.5f)/8f,y+(sy+.5f)/8f,box,radius);
                float t=Math.Max(0,Math.Min(1,sd+.5f));n+=t*t*(3-2*t);
            }
            return n/64f;
        }
        static int RimChannel(int c,int target,float amount){return Math.Max(0,Math.Min(255,(int)(c+(target-c)*amount+.5f)));}
        static void CompositeSmoothPill(Graphics g,Bitmap glass,Rectangle target,RectangleF local,float radius,
             Color topRim,Color bottomRim,float lightAngle,float shoulder){
            local.Inflate(-.30f,-.30f);
            if(local.Width<1||local.Height<1)return;
            radius=Math.Max(.5f,Math.Min(radius-.3f,Math.Min(local.Width,local.Height)*.5f));
            int w=glass.Width,h=glass.Height, count=w*h; int[] pixels=new int[count];
            var info=glass.LockBits(new Rectangle(0,0,w,h),ImageLockMode.ReadWrite,PixelFormat.Format32bppPArgb);
            try{
                for(int y=0;y<h;y++)Marshal.Copy(IntPtr.Add(info.Scan0,y*info.Stride),pixels,y*w,w);
                float kx=(float)Math.Cos(lightAngle*Math.PI/180),ky=(float)Math.Sin(lightAngle*Math.PI/180);
                for(int y=0;y<h;y++)for(int x=0;x<w;x++){
                    int i=y*w+x;float d=PillDepth(x+.5f,y+.5f,local,radius);
                    float cov=PillCoverage(x,y,local,radius,d);if(cov<=0){pixels[i]=0;continue;}
                    int c=pixels[i],alpha=(int)((uint)c>>24),r=(c>>16)&255,gr=(c>>8)&255,b=c&255;
                    if(alpha>0&&alpha<255){float undo=255f/alpha;r=Math.Min(255,(int)(r*undo+.5f));gr=Math.Min(255,(int)(gr*undo+.5f));b=Math.Min(255,(int)(b*undo+.5f));}
                    // A broad monotonic optical shoulder is softer than two
                    // concentric thin strokes. It remains within the silhouette.
                    if(d<shoulder*4f){
                        float u=Math.Max(0,Math.Min(1,.5f+.52f*(kx*(x+.5f-local.X-local.Width*.5f)/Math.Max(1,local.Width*.5f)+ky*(y+.5f-local.Y-local.Height*.5f)/Math.Max(1,local.Height*.5f))));
                        float amount=(topRim.A+(bottomRim.A-topRim.A)*u)/255f*(float)Math.Exp(-Math.Max(0,d)/shoulder);
                        int tr=(int)(topRim.R+(bottomRim.R-topRim.R)*u+.5f),tg=(int)(topRim.G+(bottomRim.G-topRim.G)*u+.5f),tb=(int)(topRim.B+(bottomRim.B-topRim.B)*u+.5f);
                        r=RimChannel(r,tr,amount);gr=RimChannel(gr,tg,amount);b=RimChannel(b,tb,amount);
                    }
                    int a=(int)(255*cov+.5f);
                    pixels[i]=(a<<24)|((r*a+127)/255<<16)|((gr*a+127)/255<<8)|(b*a+127)/255;
                }
                for(int y=0;y<h;y++)Marshal.Copy(pixels,y*w,IntPtr.Add(info.Scan0,y*info.Stride),w);
            }finally{glass.UnlockBits(info);}
            g.DrawImageUnscaled(glass,target.X,target.Y);
        }
        Color FieldFace{get{return Blend(surface,Color.White,dark?.055f:.04f);}}
        static void FeatherFieldFace(Graphics g,Rectangle r,Color color,Rectangle nativeEdit) {
            var soft=Rectangle.Intersect(r,Rectangle.Inflate(nativeEdit,5,4));
            if(soft.Width<2||soft.Height<2)return;
            using(var path=Round(soft,Math.Max(2,Math.Min(5,soft.Height/2))))
            using(var blend=new PathGradientBrush(path)){
                blend.CenterColor=color; blend.SurroundColors=new[]{Color.FromArgb(0,color)};
                blend.FocusScales=new PointF(Math.Min(.99f,nativeEdit.Width/(float)soft.Width),Math.Min(.99f,nativeEdit.Height/(float)soft.Height));
                g.FillPath(blend,path);
            }
            using(var fill=new SolidBrush(color))g.FillRectangle(fill,nativeEdit);
        }
        static void PaintRailShell(Graphics g,Size size,Bitmap bmp,Color background,Color fallback,bool shade,float factor){
            Func<int,int> px=n=>(int)Math.Round(n*factor);
            g.SmoothingMode=SmoothingMode.AntiAlias;g.Clear(background);
            var r=new Rectangle(px(3),px(2),Math.Max(1,size.Width-px(7)),Math.Max(1,size.Height-px(4)-1));
            using(var shape=Round(r,px(26))){
                if(bmp!=null)FillMaskedBitmap(g,bmp,new Rectangle(Point.Empty,bmp.Size),shape);else using(var fill=new SolidBrush(fallback))g.FillPath(fill,shape);
                using(var sheen=new LinearGradientBrush(r,Color.FromArgb(shade?14:78,Color.White),Color.FromArgb(5,Color.White),112f))g.FillPath(sheen,shape);
                using(var shine=new LinearGradientBrush(r,shade?Color.FromArgb(115,227,252,249):Color.FromArgb(255,255,255,255),shade?Color.FromArgb(60,104,130,126):Color.FromArgb(125,171,188,186),112f))
                using(var edge=new Pen(shine,Math.Max(1.3f,factor*1.4f)))g.DrawPath(edge,shape);
                var inner=Rectangle.Inflate(r,-px(2),-px(2));if(inner.Width>2&&inner.Height>2)using(var lip=Round(inner,px(24)))using(var gloss=new Pen(Color.FromArgb(shade?35:90,Color.White),Math.Max(.85f,factor*.85f)))g.DrawPath(gloss,lip);
            }
        }
        void UpdateNavFrame(){
            if(navPillFrame!=null){navPillFrame.Dispose();navPillFrame=null;}
            if(navPill.IsEmpty||rail.Width<2||rail.Height<2||SystemInformation.HighContrast)return;
            // Only the moving pill rectangle needs a transparent drawing surface.
            // Its optical source coordinates still refer to the original full rail.
            var dirty=Rectangle.Intersect(Rectangle.Inflate(Rectangle.Round(navPill),P(8)+4,P(8)+4),rail.ClientRectangle);
            if(dirty.Width<2||dirty.Height<2)return;
            navPillFrameAt=dirty.Location;
            navPillFrame=new Bitmap(dirty.Width,dirty.Height,PixelFormat.Format32bppPArgb);
            using(var gg=Graphics.FromImage(navPillFrame)){
                gg.SmoothingMode=SmoothingMode.AntiAlias;gg.TranslateTransform(-dirty.X,-dirty.Y);
                PaintFunctionalPill(gg,rail,Rectangle.Round(navPill),true,false,navMotionTimer.Enabled?.8f:0,0,new PointF(0,navMotionTimer.Enabled?.6f:0));
            }
        }
        void MoveNavPill(bool animate){int p=page==1?0:page;if(rail==null||p<0||p>=navigation.Length||navigation[p]==null||navigation[p].Parent!=rail)return;var b=navigation[p].Bounds;navTo=new RectangleF(b.Left+2,b.Top+2,b.Width-5,b.Height-5);if(!animate||navPill.IsEmpty||!AppleMotionAllowed){if(navPill==navTo&&navPillFrame!=null&&!navMotionTimer.Enabled)return;navMotionTimer.Stop();navPill=navTo;UpdateNavFrame();rail.Invalidate(true);return;}navFrom=navPill;navClock.Restart();navMotionTimer.Start();}
        Bitmap GlassParent(Control c){return c==rail||c.Parent==rail?railGlass:c.Parent==header?headerGlass:null;}
        bool PaintGlassChildBase(Graphics g,Control c){
            if(c.Parent==header){g.Clear(paper);return false;}
            var material=GlassParent(c);if(material==null)return false;
            var state=g.Save(); g.TranslateTransform(-c.Left,-c.Top); PaintGlassPanel(g,rail,material); g.Restore(state);return true;
        }
        // Same GlassLens used by AppleMiniDesign.UtilityGlass, applied to a real
        // control's surface. Text and hit bounds stay invariant throughout motion.
        static int safeEdge(bool selected,bool primary){return primary?105:selected?82:36;}
        void PaintFunctionalPill(Graphics g,Control c,Rectangle box,bool selected,bool primary,float hover,float press,PointF pointer){
            // The exact original renderer is reused for idle glass. Cache only
            // fully settled frames; pointer motion and spring frames are live.
            if(hover!=0||press!=0||c==rail||SystemInformation.HighContrast||c.Width<8||c.Height<8){PaintFunctionalPillCore(g,c,box,selected,primary,hover,press,pointer);return;}
            var parent=c.Parent;bool sampled=GlassParent(c)!=null;
            string key=String.Join("|",new object[]{materialRevision,c.Width,c.Height,box,selected,primary,c.Enabled,dark,parent==null?0:parent.BackColor.ToArgb(),sampled?c.Left:0,sampled?c.Top:0,parent==rail,parent==header,pointer.X,pointer.Y,c.Controls.OfType<TextBox>().Any()});
            Bitmap cached;if(!quietPills.TryGetValue(key,out cached)){
                long bytes=(long)c.Width*c.Height*4;if(bytes>2*1024*1024){PaintFunctionalPillCore(g,c,box,selected,primary,hover,press,pointer);return;}
                if(quietPills.Count>=128||quietPillBytes+bytes>12*1024*1024)ClearQuietPills();
                cached=new Bitmap(c.Width,c.Height,PixelFormat.Format32bppPArgb);
                using(var cg=Graphics.FromImage(cached)){cg.SmoothingMode=SmoothingMode.AntiAlias;PaintFunctionalPillCore(cg,c,box,selected,primary,hover,press,pointer);}
                quietPills.Add(key,cached);quietPillBytes+=bytes;
            }
            g.DrawImageUnscaled(cached,0,0);
        }
        void PaintCachedPreview(Graphics g,Size size,string key,Action<Graphics> render){
            if(size.Width<2||size.Height<2)return;
            long bytes=(long)size.Width*size.Height*4;
            if(bytes>4*1024*1024){render(g);return;}
            key=size.Width+"x"+size.Height+"|"+key;
            Bitmap frame;if(!staticPreviewFrames.TryGetValue(key,out frame)){
                if(staticPreviewFrames.Count>=48||previewBytes+bytes>16*1024*1024)ClearPreviewFrames();
                frame=new Bitmap(size.Width,size.Height,PixelFormat.Format32bppPArgb);
                using(var gg=Graphics.FromImage(frame)){gg.SmoothingMode=g.SmoothingMode;gg.InterpolationMode=g.InterpolationMode;gg.PixelOffsetMode=g.PixelOffsetMode;gg.TextRenderingHint=g.TextRenderingHint;render(gg);}
                staticPreviewFrames.Add(key,frame);previewBytes+=bytes;
            }
            g.DrawImageUnscaled(frame,0,0);
        }
        void ClearPreviewFrames(){foreach(var b in staticPreviewFrames.Values)b.Dispose();staticPreviewFrames.Clear();previewBytes=0;}
        void ClearQuietPills(){foreach(var p in quietPills.Values)p.Dispose();quietPills.Clear();quietPillBytes=0;}
        void PaintFunctionalPillCore(Graphics g,Control c,Rectangle box,bool selected,bool primary,float hover,float press,PointF pointer){
            if(box.Width<7||box.Height<7)return;
            float lift=Math.Max(0,Math.Min(1,Math.Max(.40f*hover,press))), optical=Math.Min(1,.07f+.58f*hover+.61f*press);
            float shrink=P(1)*press, expansion=P(1)*hover;
            var actual=RectangleF.Intersect(new RectangleF(box.X+shrink-expansion,box.Y+shrink-expansion-1.2f*hover,box.Width-2*shrink+2*expansion,box.Height-2*shrink+2*expansion),new RectangleF(1,1,c.Width-3,c.Height-3));
            Rectangle r=Rectangle.FromLTRB((int)Math.Floor(actual.Left),(int)Math.Floor(actual.Top),(int)Math.Ceiling(actual.Right),(int)Math.Ceiling(actual.Bottom));
            if(r.Width<4||r.Height<4)return;
            var local=new RectangleF(actual.X-r.X,actual.Y-r.Y,actual.Width,actual.Height);
            float round=Math.Max(2f,Math.Min(P(18),actual.Height*.5f));
            Color baseFill=primary?(dark?Color.FromArgb(16,115,98):Color.FromArgb(8,136,112)):selected?(dark?Color.FromArgb(53,90,83):Color.FromArgb(226,240,250)):(c.Parent==rail||c.Parent==header?paper:c.Parent.BackColor);
            if(!c.Enabled){optical=.1f;lift=0;}
            using(var source=new Bitmap(r.Width,r.Height,PixelFormat.Format32bppPArgb)){
                using(var sg=Graphics.FromImage(source)){
                    sg.SmoothingMode=SmoothingMode.AntiAlias;
                    var sample=GlassParent(c);sg.Clear(c.Parent==null?surface:c.Parent.BackColor);
                    if(sample!=null){sg.DrawImage(sample,new Rectangle(0,0,r.Width,r.Height),new Rectangle((c==rail?0:c.Left)+r.X,(c==rail?0:c.Top)+r.Y,r.Width,r.Height),GraphicsUnit.Pixel);}
                    else sg.Clear(c.Parent==null?surface:c.Parent.BackColor);
                    // Regular glass, not a solid paint: the neutral veil preserves
                    // underlying content and adds only enough contrast for text.
                    using(var b=new LinearGradientBrush(new Rectangle(0,0,r.Width,r.Height),Color.FromArgb(primary?130:(int)((dark?12:18)+90*lift),Blend(baseFill,Color.White,dark?.18f:.48f)),Color.FromArgb(primary?168:(int)((dark?8:12)+95*lift),Blend(baseFill,dark?Color.Black:Color.FromArgb(171,200,210),dark?.18f:.13f)),105))sg.FillRectangle(b,0,0,r.Width,r.Height);
                    using(var light=new LinearGradientBrush(new Rectangle(0,0,r.Width,r.Height),Color.FromArgb(primary?45:(int)((dark?4:7)+86*lift),Color.White),Color.FromArgb(0,Color.White),67f))sg.FillRectangle(light,0,0,r.Width,r.Height);
                }
                using(var lens=GlassLens.Render(source,r.Width,r.Height,round,1,true,new PointF(pointer.X*.75f,pointer.Y*.75f),optical,pointer,blurStrength:0))if(lens!=null)using(var ia=new ImageAttributes()){
                    var cm=new ColorMatrix();cm.Matrix33=.18f+.82f*lift;ia.SetColorMatrix(cm);
                    using(var sg=Graphics.FromImage(source))sg.DrawImage(lens,new Rectangle(0,0,r.Width,r.Height),0,0,lens.Width,lens.Height,GraphicsUnit.Pixel,ia);
                }
                using(var sg=Graphics.FromImage(source)){
                    var full=new Rectangle(0,0,r.Width,r.Height);
                    using(var veil=new SolidBrush(Color.FromArgb(primary?125:selected?77:dark?12:8,baseFill)))sg.FillRectangle(veil,full);
                    using(var shape=Round(full,(int)Math.Round(round)))using(var glow=new PathGradientBrush(shape)){
                        glow.CenterPoint=new PointF(r.Width*(pointer.X*.37f+.5f),r.Height*(pointer.Y*.31f+.5f));
                        glow.CenterColor=Color.FromArgb((int)((dark?3:6)+lift*(dark?124:150)),Color.White);
                        glow.SurroundColors=new[]{Color.FromArgb(0,Color.White)};glow.FocusScales=new PointF(.18f,.06f);sg.FillRectangle(glow,full);
                    }
                }
                float angle=110+pointer.X*58+pointer.Y*17;
                Color rimTop=Color.FromArgb((int)((primary?72:selected?66:dark?49:46)+lift*96),dark||primary||selected?Color.White:Color.FromArgb(184,208,217));
                Color rimBottom=Color.FromArgb((int)((primary?50:selected?50:dark?41:61)+lift*52),primary?Color.FromArgb(0,58,51):dark?Color.FromArgb(128,184,190):Color.FromArgb(91,128,139));
                CompositeSmoothPill(g,source,r,local,round,rimTop,rimBottom,angle,Math.Max(.9f,scale*1.15f));
                var editor=c.Controls.OfType<TextBox>().FirstOrDefault();if(editor!=null)FeatherFieldFace(g,r,FieldFace,editor.Bounds);
            }
        }
        void PaintInputMaterial(Graphics g,Rectangle r,Color fill,float hover,bool pressed){
            if(r.Width<2||r.Height<2)return;
            using(var path=Round(r,P(15)))using(var source=new Bitmap(r.Width,r.Height,PixelFormat.Format32bppPArgb)){
                using(var sg=Graphics.FromImage(source))using(var tint=new LinearGradientBrush(new Rectangle(0,0,r.Width,r.Height),Blend(fill,Color.White,dark?.18f:.7f),Blend(fill,mint,dark?.36f:.26f),90f))sg.FillRectangle(tint,0,0,r.Width,r.Height);
                using(var lens=GlassLens.Render(source,r.Width,r.Height,P(15),1,true,new PointF(hover*.5f,0),.35f+hover*.5f+(pressed?.15f:0),new PointF(.1f,-.4f),blurStrength:0)){
                    if(lens!=null)using(var sg=Graphics.FromImage(source))sg.DrawImageUnscaled(lens,0,0);FillMaskedBitmap(g,source,r,path);
                }
                using(var veil=new SolidBrush(Color.FromArgb(dark?65:40,fill)))g.FillPath(veil,path);
                using(var outline=new LinearGradientBrush(r,Color.FromArgb(245,Color.White),Color.FromArgb(175,113,153,165),104))using(var rim=new Pen(outline,Math.Max(1.15f,scale)))g.DrawPath(rim,path);
            }
        }        static Color Blend(Color a,Color b,float t){t=Math.Max(0,Math.Min(1,t));return Color.FromArgb((int)(a.R+(b.R-a.R)*t),(int)(a.G+(b.G-a.G)*t),(int)(a.B+(b.B-a.B)*t));}
        Bitmap SnapshotPage(){
            if(body.Width<1||body.Height<1||!Visible||!IsHandleCreated||!AppleMotionAllowed)return null;
            var b=new Bitmap(body.Width,body.Height,PixelFormat.Format32bppPArgb);
            // Compose only the on-screen viewport from native control paintings.
            // DrawToBitmap on the entire WinForms scroll parent paints every
            // off-screen card (including live optical demos), delaying input.
            using(var g=Graphics.FromImage(b)){
                g.Clear(paper);
                if(pageMotionOverlay!=null&&!pageMotionOverlay.IsDisposed){DrawSnapshotControl(g,pageMotionOverlay,pageMotionOverlay.Location);return b;}
                DrawSnapshotControl(g,header,header.Location);
                var viewport=contentClip.Bounds;var save=g.Save();g.SetClip(viewport);
                foreach(Control card in list.Controls){
                    if(!card.Visible)continue;
                    Point at=new Point(viewport.X+list.Left+card.Left,viewport.Y+list.Top+card.Top);
                    if(!viewport.IntersectsWith(new Rectangle(at,card.Size)))continue;
                    DrawSnapshotControl(g,card,at);
                }
                g.Restore(save);DrawSnapshotControl(g,contentRail,contentRail.Location);
            }return b;
        }
        static void DrawSnapshotControl(Graphics g,Control c,Point at){if(c==null||!c.Visible||c.Width<1||c.Height<1)return;using(var img=new Bitmap(c.Width,c.Height,PixelFormat.Format32bppPArgb)){c.DrawToBitmap(img,new Rectangle(Point.Empty,img.Size));g.DrawImageUnscaled(img,at);}}
        void BeginPageMotion(Bitmap old){
            if(old==null)return;EndPageMotion();var next=SnapshotPage();
            if(next==null||next.Size!=old.Size){old.Dispose();if(next!=null)next.Dispose();return;}
            pageMotionFrom=old;pageMotionTo=next;
            pageMotionOverlay=new SmoothPanel{Enabled=false,TabStop=false,BackColor=paper,Bounds=body.ClientRectangle};
            pageMotionOverlay.Paint+=delegate(object sender,PaintEventArgs e){
                float t=Math.Min(1,(float)pageMotionClock.Elapsed.TotalMilliseconds/210f);float q=1-(1-t)*(1-t)*(1-t);var g=e.Graphics;
                g.Clear(paper);g.DrawImageUnscaled(pageMotionFrom,0,0);
                using(var ia=new ImageAttributes()){var m=new ColorMatrix();m.Matrix33=q;ia.SetColorMatrix(m);
                    int dy=(int)Math.Round(P(9)*(1-q));g.DrawImage(pageMotionTo,new Rectangle(0,dy,pageMotionTo.Width,pageMotionTo.Height),0,0,pageMotionTo.Width,pageMotionTo.Height,GraphicsUnit.Pixel,ia);}
            };
            body.Controls.Add(pageMotionOverlay);pageMotionOverlay.BringToFront();pageMotionClock.Restart();pageMotionTimer.Start();
        }
        void EndPageMotion(){pageMotionTimer.Stop();if(pageMotionOverlay!=null){pageMotionOverlay.Dispose();pageMotionOverlay=null;}
            if(pageMotionFrom!=null){pageMotionFrom.Dispose();pageMotionFrom=null;}if(pageMotionTo!=null){pageMotionTo.Dispose();pageMotionTo=null;}}
        void DisposeApplePanel(){navMotionTimer.Stop();navMotionTimer.Dispose();if(navPillFrame!=null)navPillFrame.Dispose();EndPageMotion();pageMotionTimer.Dispose();controlMaterialTimer.Dispose();DisposeNavigationMotion();ClearControlScene();ClearQuietPills();ClearPreviewFrames();if(railPanelBase!=null)railPanelBase.Dispose();DisposeThemeThumbs();if(railGlass!=null)railGlass.Dispose();if(headerGlass!=null)headerGlass.Dispose();}
    }
}
using System.IO;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;
namespace JiGe {
    internal sealed class DedicatedPanelHost:IDisposable {
        readonly DockFramePump pump;
        readonly DockDib dib=new DockDib();
        RectangleF[] sections;
        readonly Stopwatch clock=Stopwatch.StartNew();
        readonly DedicatedPanelMotion motion;
        readonly DedicatedOverlay overlay;
        readonly QuickCenter panel;
        readonly QuickDeviceContext context;
        readonly Rectangle entry,work;
        Rectangle target,canvas;
        readonly PointF startRing;
        PointF endRing;
        readonly float startRadius,sourceZoom,sourceCorner; readonly int sourceTheme;
        float endRadius;readonly Color originalForeground;
        readonly Bitmap source,shell,others,selected;
        Bitmap snapshot,snapshotWithoutRing,snapshotBackdrop,snapshotNativeRing;
        DedicatedAudioLayers audioLayers;
        int capturedRevision=-1;
        internal int BufferAllocations {get{return dib.Allocations;}}
        internal double LastRenderMs {get;private set;}
        bool ready,disposed,down,ticking,presenting,snapshotting;
        readonly bool animated,observePointer;
        Action completed;
        [DllImport("user32.dll")] static extern short GetAsyncKeyState(int key);
        internal DedicatedPanelHost(QuickCenter pane,QuickDeviceContext c,Rectangle entry,Rectangle work,
            Bitmap source,Bitmap shell,Bitmap others,Bitmap selected,PointF startRing,float startRadius,
            bool animated,Action completed,bool observePointer=true,Color originalForeground=default(Color),IntPtr liveBackdropOwner=default(IntPtr),float sourceZoom=0,float sourceCorner=30,int sourceTheme=0){
            this.panel=pane;this.context=c;this.entry=entry;this.work=work;this.source=source;this.shell=shell;this.others=others;this.selected=selected;
            this.originalForeground=originalForeground.IsEmpty?Color.White:originalForeground;this.startRing=startRing;this.startRadius=startRadius;this.sourceZoom=sourceZoom;this.sourceCorner=sourceCorner;this.sourceTheme=sourceTheme;motion=new DedicatedPanelMotion(sourceTheme==13);this.animated=animated;this.completed=completed;this.observePointer=observePointer;
            panel.ApplyDedicatedScale(1);panel.Location=DedicatedPanelGeometry.Target(entry,pane.Size,work).Location;
            panel.PrepareHostedDedicated();panel.Show();panel.ConcealDedicated();panel.EnforceDedicatedSize();
            // DPI autoscale may settle in the initial native handle creation; compute the final
            // geometry only once that actual native Size is available.
            RefreshGeometry();
            overlay=new DedicatedOverlay(canvas);
            panel.DedicatedLayoutChanged=()=>{if(ready&&!disposed)RefreshGeometry();};
            pump=new DockFramePump(overlay,Tick);
            overlay.Pressed+=delegate {if(observePointer && !ready && clock.ElapsedMilliseconds>100)Reverse(!motion.Opening);};
            panel.DedicatedClose=()=>Reverse(false);
            if(liveBackdropOwner!=IntPtr.Zero)panel.CaptureOpeningBackdrop(liveBackdropOwner);Snapshot();
            down=IsPressed();
        }
        void RefreshGeometry(){
            target=DedicatedPanelGeometry.Target(entry,panel.Size,work);
            if(sourceTheme==13){
                int x=entry.Left+entry.Width/2-panel.Width/2,y=entry.Top+entry.Height/2-panel.Height/2;
                target.Location=new Point(Math.Max(work.Left,Math.Min(work.Right-panel.Width,x)),Math.Max(work.Top,Math.Min(work.Bottom-panel.Height,y)));
            }
            panel.Location=target.Location;
            canvas=Rectangle.Union(entry,target);canvas.Inflate(12,12);canvas=Rectangle.Intersect(canvas,work);
            endRing=new PointF(target.X+panel.DedicatedRingCenter.X,target.Y+panel.DedicatedRingCenter.Y);
            endRadius=panel.DedicatedRingRadius;sections=panel.DedicatedSections;
            if(overlay!=null&&!overlay.Visible)overlay.Bounds=canvas;
        }
        internal Rectangle Target {get{return target;}}
        internal Rectangle Canvas {get{return canvas;}}
        internal bool Ready {get{return ready;}}
        internal bool Opening {get{return motion.Opening;}}
        internal event Action<Bitmap,Rectangle> FramePresented;
        internal void Start(){
            motion.Begin(clock.ElapsedMilliseconds);
            if(!animated){Handoff();return;}
            // Commit an exact source bitmap before starting the press clock.
            // The original HWND will then go transparent without an abrupt
            // corner switch or a missing border on the initial compositor tick.
            Draw(DedicatedPose.Closed);
            motion.Begin(clock.ElapsedMilliseconds);pump.Start();
        }
        bool IsPressed(){return observePointer && ((GetAsyncKeyState(1)&0x8000)!=0 || (GetAsyncKeyState(2)&0x8000)!=0);}
        // Pixel transitions in DedicatedPanelArt read only the full source and full
        // panel. Building independent layers here also builds a cold, unused mask.
        internal static bool NeedsLayers(int theme){return theme!=13;}
        void Snapshot(){
            if(panel.IsDisposed||snapshotting||disposed)return;snapshotting=true;
            try{
                var next=panel.SnapshotDedicated();
                if(!NeedsLayers(sourceTheme)){
                    if(snapshot!=null)snapshot.Dispose();
                    snapshot=next;capturedRevision=panel.DedicatedVisualRevision;return;
                }
                var without=context.Audio?panel.SnapshotAudioWithoutRing(next):panel.SnapshotDedicated(true);var backdrop=panel.DedicatedBackdropSnapshot();var ring=panel.DedicatedRingSnapshot();
                if(snapshot!=null)snapshot.Dispose();if(snapshotWithoutRing!=null)snapshotWithoutRing.Dispose();if(snapshotBackdrop!=null)snapshotBackdrop.Dispose();if(snapshotNativeRing!=null)snapshotNativeRing.Dispose();
                snapshot=next;snapshotWithoutRing=without;snapshotBackdrop=backdrop;snapshotNativeRing=ring;capturedRevision=panel.DedicatedVisualRevision;
                if(audioLayers!=null)audioLayers.Dispose();audioLayers=context.Audio?new DedicatedAudioLayers(without,sections,endRing,target,endRadius):null;
            }
            finally{snapshotting=false;}
        }
        internal void Reverse(bool open){
            if(disposed || (!ready && motion.Opening==open))return;
            if(!animated){if(!open)Finish();return;}
            if(ready){panel.StopDedicatedDpiResize();RefreshGeometry();Snapshot();motion.Reverse(false,clock.ElapsedMilliseconds);ready=false;
                Draw();panel.ConcealDedicated();pump.Start();return;}
            motion.Reverse(open,clock.ElapsedMilliseconds);
            Draw();pump.Start();
        }
        void Tick(){
            if(disposed||ticking)return;ticking=true;
            try{TickCore();}finally{ticking=false;}
        }
        void TickCore(){
            if(disposed)return;
            if(panel.IsDisposed){Finish();return;}
            long now=clock.ElapsedMilliseconds;
            if(!ready && observePointer){
                bool p=IsPressed();var state=motion.At(now);
                var shape=DedicatedPanelGeometry.Lerp(entry,target,state.Shell);
                if(p&&!down&&!shape.Contains(Cursor.Position))Reverse(false);
                down=p;
            }
            if(disposed || ready)return;
            if(motion.Opening && capturedRevision!=panel.DedicatedVisualRevision && motion.At(now).A0>0)Snapshot();
            if(motion.Finished(now)){
                if(motion.Opening){if(capturedRevision!=panel.DedicatedVisualRevision)Snapshot();Draw();Handoff();}
                else{Draw();Finish();}
            } else Draw();
        }
        internal Bitmap Frame(DedicatedPose p){return DedicatedPanelArt.Render(p,canvas,entry,target,source,shell,others,selected,snapshot,
            startRing,endRing,startRadius,endRadius,context,sections,panel.DedicatedBackground,dib.Ensure(canvas.Width,canvas.Height),originalForeground,snapshotWithoutRing,snapshotBackdrop,snapshotNativeRing,panel.DedicatedLuxuryTheme,audioLayers,sourceZoom,sourceCorner,sourceTheme);}
        void Draw(DedicatedPose? exact=null){
            if(disposed||presenting||snapshot==null)return;presenting=true;
            try{
                var watch=Stopwatch.StartNew();var frame=Frame(exact??motion.At(clock.ElapsedMilliseconds));overlay.Draw(dib,canvas);LastRenderMs=watch.Elapsed.TotalMilliseconds;
                var observer=FramePresented;if(observer!=null)observer(frame,canvas);
            }
            finally{presenting=false;}
        }
        void Handoff(){
            ready=true;pump.Stop();panel.ReadyDedicated();overlay.Hide();
        }
        void Finish(){
            if(disposed)return;
            var run=completed;completed=null;
            // Restore the source HWND underneath the final overlay frame before
            // removing the overlay. Otherwise a transparent/empty compositor frame
            // can appear between the two windows.
            if(run!=null)run();Dispose();
        }
        public void Dispose(){
            if(disposed)return;disposed=true;pump.Dispose();
            // Source widget is restored by the owner before any subsequent ordinary paint.
            if(!panel.IsDisposed){panel.DedicatedLayoutChanged=null;panel.StopDedicatedDpiResize();panel.ConcealDedicated();panel.DisposeDedicated();}
            overlay.Hide();overlay.Dispose();dib.Dispose();
            if(snapshot!=null)snapshot.Dispose();
            if(snapshotWithoutRing!=null)snapshotWithoutRing.Dispose();if(snapshotBackdrop!=null)snapshotBackdrop.Dispose();if(snapshotNativeRing!=null)snapshotNativeRing.Dispose();
            if(audioLayers!=null)audioLayers.Dispose();
            source.Dispose();if(shell!=null)shell.Dispose();if(others!=null)others.Dispose();if(selected!=null)selected.Dispose();
        }
    }
    internal sealed partial class Widget {
        DedicatedPanelHost dedicatedPanel;
        internal bool DedicatedPanelActive {get{return dedicatedPanel!=null;}}
        internal bool PendingDedicatedDock {get;private set;}
        int dedicatedDockSerial;
        async void AwaitDedicatedDock(string id){
            int token=++dedicatedDockSerial;PendingDedicatedDock=true;
            try{
                if(!dockMotion.Open)DockMoveTo(true);
                var wait=Stopwatch.StartNew();
                while(dockMotion.Running && wait.ElapsedMilliseconds<2500 && token==dedicatedDockSerial && !closing)
                    await System.Threading.Tasks.Task.Delay(16);
                if(token!=dedicatedDockSerial || closing || gameActive || !Visible)return;
                if(dockMotion.Running||dockMotion.Q>.001f){var fallback=OrderedTiles().FirstOrDefault(d=>d.Id==id);if(fallback!=null)ShowQuickCenter(fallback,false,true,true);return;}
                var visible=OrderedTiles();int index=visible.FindIndex(d=>d.Id==id);
                if(index<0)return;
                int cap=WidgetUiLayout.PageCapacity(ui.PageSize,ui.Layout,ui.Dense,Zoom,UiWorkingArea().Size,ui.ShowPercent,ui.ItemGap,ui.LayoutTheme);
                if(index/cap!=uiPage){
                    requestedPageDirection=Math.Sign(index/cap-uiPage);uiPage=index/cap;ChangeLayout();
                    while(motion.IsRunning && wait.ElapsedMilliseconds<3100 && token==dedicatedDockSerial && !closing)
                        await System.Threading.Tasks.Task.Delay(16);
                }
                if(token!=dedicatedDockSerial||closing||gameActive||!Visible)return;
                var selected=OrderedTiles().FirstOrDefault(d=>d.Id==id);
                if(selected!=null)ShowQuickCenter(selected,false,true);
            } finally{if(token==dedicatedDockSerial)PendingDedicatedDock=false;}
        }
        Bitmap DedicatedWidgetImage(IEnumerable<WidgetTile> input,bool surface=true,bool labels=true,bool glyphs=true){
            return WidgetArt.Render(width,height,Zoom,ui.Opacity,input,0,"",null,ui,surface?uiPage:0,surface?uiPages:1,
                backdrop:ui.BlurStrength==0&&ui.WidgetTheme!=3&&ui.WidgetTheme!=5?null:desktopGlass.Frame,
                surfacePaint:surface,foreground:SystemInformation.HighContrast?Color.Empty:desktopGlass.Foreground,tileLabels:labels,tileGlyphs:glyphs,deviceForeground:DeviceGlassInk);
        }
        bool StartDedicatedPanel(QuickCenter pane,WidgetDevice device,QuickDeviceContext context){
            // A valid displayed device morphs from its own live tile.
            if(device==null || !IsModernMini(device) || !Visible || dockMotion.Q>.001f||dockMotion.Running)return false;
            var chosen=tiles.FirstOrDefault(t=>t.Device.Id==device.Id && t.Alpha>.25f);
            if(chosen==null)return false;
            var entry=new Rectangle(Position(),new Size(Pixels(width),Pixels(height)));
            var work=Screen.FromRectangle(entry).WorkingArea;
            // Test before applying scale so the same pane can be fitted if the anchor is unavailable.
            float panelScale=pane.FitMiniScale(dpi,work.Size);
            if(panelScale<dpi)return false;
            pane.ApplyDedicatedScale(panelScale);
            var all=tiles.ToArray();
            var original=DedicatedWidgetImage(all);
            float cx=chosen.X*Zoom,cy=(chosen.Y+60)*Zoom,rad=(ui.LayoutTheme==14?28*GardenRuntime.GardenScale(width,ui.ShowPercent):36)*Zoom*chosen.Size;
            Bitmap shell=null,others=null,cut=null;
            if(DedicatedPanelHost.NeedsLayers(ui.WidgetTheme)){
                // Keep the real layout ornaments in the transition shell: zero-alpha tiles are not painted, but reserve the identical decoration slots.
                shell=DedicatedWidgetImage(all.Select(t=>new WidgetTile{Device=t.Device,Reading=t.Reading,X=t.X,Y=t.Y,Size=t.Size,Alpha=0}));
                // Keep every source label (including the selected one) at its actual position.
                // The source label layer uses the real WidgetArt typography/state, never hand-painted clone text.
                others=DedicatedWidgetImage(all.Where(t=>t.Device.Id!=device.Id),false);
                using(var labels=DedicatedWidgetImage(new[]{chosen},false,true,false))using(var g=Graphics.FromImage(others))g.DrawImageUnscaled(labels,0,0);
                int cropRadius=(int)Math.Ceiling(rad+8*Zoom*chosen.Size);
                cut=new Bitmap(cropRadius*2,cropRadius*2,PixelFormat.Format32bppPArgb);
                using(var selected=DedicatedWidgetImage(new[]{chosen},false,false,true))using(var g=Graphics.FromImage(cut))
                    g.DrawImage(selected,new Rectangle(Point.Empty,cut.Size),new Rectangle((int)cx-cropRadius,(int)cy-cropRadius,cut.Width,cut.Height),GraphicsUnit.Pixel);
            }
            dedicatedPanel=new DedicatedPanelHost(pane,context,entry,work,original,shell,others,cut,new PointF(entry.Left+cx,entry.Top+cy+(ui.WidgetTheme==13?32*Zoom:0)),rad,
                MotionAllowed,EndDedicatedPanel,!candidateLiveCheck,ThemeCatalog.Foreground(ui,ThemeCatalog.Adaptive(ui.WidgetTheme)?desktopGlass.DeviceForeground(device.Id):desktopGlass.Foreground),Handle,Zoom,ThemeCatalog.CornerRadius(ui),ui.LayoutTheme);
            miniPress.Cancel();tapMotion.Reset();hovered=null;
            // Keep widget's ordinary Bounds/anchor and Window.Visible intact. Alpha zero removes its hit-test pixels.
            if(candidateLiveCheck){int frameNo=0;string name=device.Kind;string proof=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"实际程序回归");Directory.CreateDirectory(proof);dedicatedPanel.FramePresented+=delegate(Bitmap bitmap,Rectangle rect){int n=frameNo++;if(n%3!=0)return;using(var shot=(Bitmap)bitmap.Clone())shot.Save(Path.Combine(proof,"实际-"+name+"-转场-"+n.ToString("D3")+".png"),ImageFormat.Png);CaptureCandidateDesktop(rect,Path.Combine(proof,"桌面实机-"+name+"-转场-"+n.ToString("D3")+".png"));};} dedicatedPanel.Start();
            using(var invisible=new Bitmap(Math.Max(1,entry.Width),Math.Max(1,entry.Height),PixelFormat.Format32bppPArgb))
                WidgetArt.Present(Handle,invisible,entry.Location,0);
            return true;
        }
        void EndDedicatedPanel(){
            dedicatedPanel=null;quickCenter=null;leaveSince=-1;nearSince=-1;
            if(!closing && initialized && Visible){Render();SyncDock(false);}
        }
        void AbortDedicatedPanel(){
            dedicatedDockSerial++;PendingDedicatedDock=false;
            var host=dedicatedPanel;if(host==null)return;
            dedicatedPanel=null;quickCenter=null;host.Dispose();leaveSince=-1;nearSince=-1;
            if(!closing && initialized && Visible)Render();
        }
    }
}


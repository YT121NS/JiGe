using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Threading;
using System.Runtime.InteropServices;
using System.Windows.Forms;
namespace JiGe {
    internal sealed partial class ControlPanelWindow {
        readonly System.Windows.Forms.Timer navigationProjectionTimer=new System.Windows.Forms.Timer{Interval=16};
        DateTime lastNavigationMotion;
        Rectangle lastProjectedNavigation,requestedNavigation; int requestedNavigationRevision=-1;
        volatile bool navigationDisposed;
        bool navigationCapturePending,navigationProjectionPending,projectionDirty; int navigationSourceRevision,navigationQuietCaptures;
        internal int NavigationProjectionCount{get;private set;}
        internal double LastNavigationProjectionMs{get;private set;}
        internal Func<Rectangle,Tuple<Bitmap,Rectangle>> NavigationCaptureFixture=null;
        internal int NavigationCaptureCount{get;private set;}
        Rectangle PhysicalNavigationRect(){
            if(rail==null||rail.Width<2||rail.Height<2||ClientSize.Width<2||ClientSize.Height<2)return Rectangle.Empty;
            Rectangle window;if(!IsHandleCreated||!MiniBackdropCapture.TryPhysicalWindowBounds(Handle,out window))window=Bounds;
            if(window.Width<2||window.Height<2)return Rectangle.Empty;
            float sx=window.Width/(float)ClientSize.Width,sy=window.Height/(float)ClientSize.Height;
            return Rectangle.FromLTRB(window.Left+(int)Math.Round(rail.Left*sx),window.Top+(int)Math.Round(rail.Top*sy),
                window.Left+(int)Math.Round(rail.Right*sx),window.Top+(int)Math.Round(rail.Bottom*sy));
        }
        internal static RectangleF NavigationSampleCrop(Rectangle sample,Size pixels,Rectangle target){
            if(sample.Width<1||sample.Height<1||pixels.Width<2||pixels.Height<2||target.Width<1||target.Height<1)return RectangleF.Empty;
            // Absolute desktop coordinates, never the window-relative old crop.
            // When moving beyond the margin, hold the nearest valid material
            // until a fresh capture arrives instead of exposing black or wrapping.
            float sx=pixels.Width/(float)sample.Width,sy=pixels.Height/(float)sample.Height;
            float w=Math.Min(pixels.Width,Math.Max(1,target.Width*sx)),h=Math.Min(pixels.Height,Math.Max(1,target.Height*sy));
            float x=Math.Max(0,Math.Min(pixels.Width-w,(target.Left-sample.Left)*sx));
            float y=Math.Max(0,Math.Min(pixels.Height-h,(target.Top-sample.Top)*sy));
            return new RectangleF(x,y,w,h);
        }
        Bitmap ProjectedNavigationGlass(){
            if(controlScene==null)return null;
            var target=PhysicalNavigationRect();var crop=NavigationSampleCrop(controlSceneBounds,controlScene.Size,target);
            if(crop.IsEmpty)return null;
            return RenderGlassMaterial(rail,controlScene,crop);
        }
        void RequestNavigationMotion(){
            if(GameBackgroundPaused||navigationDisposed||rail==null||!IsHandleCreated||!Visible||WindowState==FormWindowState.Minimized)return;
            lastNavigationMotion=DateTime.UtcNow;
            // Do not push the capture deadline further out on every mouse event.
            var soon=lastNavigationMotion.AddMilliseconds(70);
            if(nextBackdropCapture>soon)nextBackdropCapture=soon;
            if(!navigationProjectionTimer.Enabled)navigationProjectionTimer.Start();
            // Native WM_MOVE requests use the latest real position immediately. A single worker coalesces bursts; the timer only finishes the tail.
            ProjectNavigation(false);
            if(!testMode && Form.ActiveForm==this && controlScene!=null){var at=PhysicalNavigationRect(); var padded=at; padded.Inflate(36,36); if(!controlSceneBounds.Contains(padded) && DateTime.UtcNow>=nextBackdropCapture)QueueNavigationCapture();}
        }
        void ProjectNavigation(bool forced){
            if(GameBackgroundPaused||navigationDisposed||!Visible||WindowState==FormWindowState.Minimized||SystemInformation.HighContrast||controlScene==null)return;
            var at=PhysicalNavigationRect();
            if(at.IsEmpty||(!forced&&at==lastProjectedNavigation&&!projectionDirty))return;
            if(navigationProjectionPending){if(at!=requestedNavigation||requestedNavigationRevision!=navigationSourceRevision)projectionDirty=true;return;}
            projectionDirty=false;navigationProjectionPending=true;requestedNavigation=at;requestedNavigationRevision=navigationSourceRevision;
            var size=rail.Size;bool shade=dark;int revision=navigationSourceRevision,radius=P(22); Color background=paper,fallback=rail.BackColor;float factor=scale;
            var crop=NavigationSampleCrop(controlSceneBounds,controlScene.Size,at);
            if(crop.IsEmpty){navigationProjectionPending=false;return;}
            // Clone the bounded source on the UI thread so capture replacement and
            // window disposal cannot race a render using the previous bitmap.
            var sample=(Bitmap)controlScene.Clone();
            ThreadPool.QueueUserWorkItem(delegate{
                Bitmap next=null,shell=null;
                try{using(sample)next=RenderGlassMaterial(size,sample,crop,shade,radius);if(next!=null)shell=BuildRailShell(size,next,background,fallback,shade,factor);}
                catch(ArgumentException){}catch(System.Runtime.InteropServices.ExternalException){}
                if(navigationDisposed){if(next!=null)next.Dispose();if(shell!=null)shell.Dispose();return;}
                try{BeginInvoke(new Action(delegate{
                    navigationProjectionPending=false;
                    if(GameBackgroundPaused||navigationDisposed||IsDisposed||!Visible||WindowState==FormWindowState.Minimized){if(next!=null)next.Dispose();if(shell!=null)shell.Dispose();return;}
                    var currentAt=PhysicalNavigationRect();
                    // Projection jobs are serial: if a fresher capture landed while
                    // the previous sample was rendering, present that position-correct
                    // frame once during motion, then immediately render the new sample.
                    // Never allow a stale frame after the current sample has been drawn.
                    bool recentMotion=DateTime.UtcNow-lastNavigationMotion<TimeSpan.FromMilliseconds(180);
                    bool usableRevision=revision==navigationSourceRevision || (recentMotion&&controlScene!=null&&navigationSourceRevision-revision==1&&!currentAt.IsEmpty&&Math.Abs(currentAt.X-at.X)<60&&Math.Abs(currentAt.Y-at.Y)<60);
                    if(next!=null&&shell!=null&&usableRevision&&rail.Size==size&&dark==shade&&factor==scale&&background==paper&&fallback==rail.BackColor&&!SystemInformation.HighContrast){
                        var elapsed=System.Diagnostics.Stopwatch.StartNew();
                        var old=railGlass;railGlass=next;if(old!=null)old.Dispose();
                        var previous=railPanelBase;railPanelBase=shell;

                        if(previous!=null)previous.Dispose();
                        lastProjectedNavigation=at;NavigationProjectionCount++;
                        materialRevision++;ClearQuietPills();UpdateNavFrame();if(navigationPointerInside||navigationPointerStrength>0)TickNavigationPointer();rail.Invalidate(true);
                        LastNavigationProjectionMs=elapsed.Elapsed.TotalMilliseconds;
                    }else{if(next!=null)next.Dispose();if(shell!=null)shell.Dispose();}
                    if(projectionDirty||at!=currentAt||revision!=navigationSourceRevision)ProjectNavigation(projectionDirty||revision!=navigationSourceRevision);
                }));}catch(InvalidOperationException){if(next!=null)next.Dispose();if(shell!=null)shell.Dispose();}
            });
        }
        // Equivalent to MiniBackdropCapture.Fingerprint for the navigation capture's
        // packed ARGB samples, without tens of thousands of GDI GetPixel calls.
        internal static long NavigationFingerprint(Bitmap image){
            if(image.PixelFormat!=PixelFormat.Format32bppArgb)return MiniBackdropCapture.Fingerprint(image);
            var bits=image.LockBits(new Rectangle(0,0,image.Width,image.Height),ImageLockMode.ReadOnly,PixelFormat.Format32bppArgb);
            try{unchecked{long hash=1469598103934665603L;var row=new int[image.Width];for(int y=0;y<image.Height;y+=4){Marshal.Copy(IntPtr.Add(bits.Scan0,y*bits.Stride),row,0,row.Length);for(int x=0;x<row.Length;x+=4){hash^=row[x];hash*=1099511628211L;}}return hash;}}
            finally{image.UnlockBits(bits);}
        }
        void QueueNavigationCapture(){
            if(GameBackgroundPaused||navigationCapturePending||navigationDisposed||(testMode&&NavigationCaptureFixture==null))return;
            bool moving=DateTime.UtcNow-lastNavigationMotion<TimeSpan.FromMilliseconds(245);
            if(Control.MouseButtons!=MouseButtons.None&&!moving)return;
            Rectangle target=PhysicalNavigationRect();if(target.IsEmpty)return;
            nextBackdropCapture=DateTime.UtcNow.AddMilliseconds(moving?50:(navigationQuietCaptures>=4?240:75));
            IntPtr hwnd=Handle;navigationCapturePending=true;
            ThreadPool.QueueUserWorkItem(delegate {
                Rectangle bounds;Bitmap sample;
                if(testMode){var fixture=NavigationCaptureFixture(target);sample=fixture==null?null:fixture.Item1;bounds=fixture==null?Rectangle.Empty:fixture.Item2;}else sample=MiniBackdropCapture.CaptureNavigation(hwnd,target,out bounds);
                long hash=sample==null?0:NavigationFingerprint(sample);
                if(navigationDisposed){if(sample!=null)sample.Dispose();return;}
                try{BeginInvoke(new Action(delegate{
                    navigationCapturePending=false;
                    if(GameBackgroundPaused||navigationDisposed||IsDisposed||!Visible||WindowState==FormWindowState.Minimized||(!testMode&&Form.ActiveForm!=this)){if(sample!=null)sample.Dispose();return;}
                    if(sample==null)return; // Last successful glass remains visible.
                    if(!bounds.IntersectsWith(PhysicalNavigationRect())){sample.Dispose();nextBackdropCapture=DateTime.MinValue;return;}
                    if(controlScene!=null&&hash==controlSceneHash&&bounds==controlSceneBounds){navigationQuietCaptures=Math.Min(4,navigationQuietCaptures+1);sample.Dispose();return;}
                    navigationQuietCaptures=0;
                    ClearControlScene();controlScene=sample;controlSceneBounds=bounds;controlSceneHash=hash;NavigationCaptureCount++;
                    ProjectNavigation(true);
                }));}catch(InvalidOperationException){if(sample!=null)sample.Dispose();}
            });
        }
        internal void SetNavigationSceneFixture(Bitmap image,Rectangle physicalBounds){
            if(image==null||physicalBounds.Width<2||physicalBounds.Height<2)return;
            ClearControlScene();controlScene=(Bitmap)image.Clone();controlSceneBounds=physicalBounds;controlSceneHash=NavigationFingerprint(controlScene);
            RebuildControlMaterial(true);
        }
        void DisposeNavigationMotion(){navigationDisposed=true;ResetNavigationPointer();navigationProjectionTimer.Stop();navigationProjectionTimer.Dispose();}
    }
}

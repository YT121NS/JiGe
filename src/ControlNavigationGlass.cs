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
        bool navigationProjectionPending,projectionDirty; int navigationSourceRevision;
        internal int NavigationProjectionCount{get;private set;}
        internal double LastNavigationProjectionMs{get;private set;}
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
            // instead of exposing black or wrapping.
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
            if(!navigationProjectionTimer.Enabled)navigationProjectionTimer.Start();
            // Native WM_MOVE requests use the latest real position immediately. A single worker coalesces bursts; the timer only finishes the tail.
            ProjectNavigation(false);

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
        // Form.Load runs before the first visible frame. Keep the sample local
        // and reproject it on move. If unavailable the glass uses the design scene.
        void CaptureOpeningGlass(){
            if(GameBackgroundPaused||navigationDisposed||SystemInformation.HighContrast||!IsHandleCreated)return;
            var target=PhysicalNavigationRect();if(target.IsEmpty)return;
            Rectangle bounds;
            var sample=MiniBackdropCapture.CaptureNavigation(Handle,target,out bounds);
            if(sample==null)return;
            ClearControlScene();controlScene=sample;controlSceneBounds=bounds;
            NavigationCaptureCount++;RebuildControlMaterial(true);
        }
        internal void SetNavigationSceneFixture(Bitmap image,Rectangle physicalBounds){
            if(image==null||physicalBounds.Width<2||physicalBounds.Height<2)return;
            ClearControlScene();controlScene=(Bitmap)image.Clone();controlSceneBounds=physicalBounds;
            RebuildControlMaterial(true);
        }
        void DisposeNavigationMotion(){navigationDisposed=true;ResetNavigationPointer();navigationProjectionTimer.Stop();navigationProjectionTimer.Dispose();}
    }
}


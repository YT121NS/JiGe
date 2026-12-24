using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows.Forms;
namespace JiGe {
    internal sealed partial class ControlPanelWindow {
        bool navigationPointerInside;
        float navigationPointerStrength,surfaceEnergy;
        PointF surfacePointer,surfaceTarget,surfaceDirection=new PointF(0,1);
        Bitmap navigationSurfaceFrame;
        Rectangle navigationSurfaceBox;
        int navigationPointerMaterial=-1;
        readonly Stopwatch navigationPointerClock=new Stopwatch();
        internal int NavigationPointerFrames{get;private set;}
        internal int NavigationSurfaceFrames{get;private set;}
        internal bool NavigationPointerActive{get{return navigationPointerInside||navigationPointerStrength>.018f;}}
        void InitializeNavigationPointer(){
            HookNavigationPointer(rail);
            rail.ControlAdded+=delegate(object sender,ControlEventArgs e){HookNavigationPointer(e.Control);};
            rail.Resize+=delegate{ResetNavigationPointer();};
        }
        void HookNavigationPointer(Control c){
            c.MouseEnter+=delegate{if(!testMode)TrackNavigationPointer(rail.PointToClient(Cursor.Position),true);};
            c.MouseMove+=delegate(object sender,MouseEventArgs e){if(!testMode)TrackNavigationPointer(rail.PointToClient(c.PointToScreen(e.Location)),true);};
            c.MouseLeave+=delegate{if(!testMode){var p=rail.PointToClient(Cursor.Position);TrackNavigationPointer(p,rail.ClientRectangle.Contains(p));}};
        }
        internal void TrackNavigationPointer(Point p,bool inside){
            if(GameBackgroundPaused||IsDisposed||navigationDisposed||!AppleMotionAllowed||railPanelBase==null)return;
            inside=inside&&rail.ClientRectangle.Contains(p);
            // The same continuous surface is used over every menu, icon and
            // empty part of the glass rail. No control-snapping hover platter.
            if(inside){
                if(!navigationPointerInside){surfacePointer=p;surfaceTarget=p;}
                surfaceTarget=p;
            }
            navigationPointerInside=inside;
            if(!navigationPointerClock.IsRunning)navigationPointerClock.Start();
            if(!navigationProjectionTimer.Enabled)navigationProjectionTimer.Start();
        }
        void ResetNavigationPointer(){
            var old=navigationSurfaceBox;
            if(navigationSurfaceFrame!=null){navigationSurfaceFrame.Dispose();navigationSurfaceFrame=null;}
            navigationSurfaceBox=Rectangle.Empty;surfaceEnergy=0;navigationPointerInside=false;navigationPointerStrength=0;navigationPointerClock.Reset();
            if(rail!=null&&!rail.IsDisposed&&!old.IsEmpty)rail.Invalidate(old,true);
        }
        bool TickNavigationPointer(){
            if(GameBackgroundPaused||navigationDisposed||!Visible||!AppleMotionAllowed||railPanelBase==null){ResetNavigationPointer();return false;}
            if(navigationPointerStrength==0&&!navigationPointerInside)return false;
            float dt=Math.Max(8,Math.Min(50,(float)navigationPointerClock.Elapsed.TotalMilliseconds));navigationPointerClock.Restart();
            float fast=1-(float)Math.Exp(-dt/24f);
            float kf=1-(float)Math.Exp(-dt/(navigationPointerInside?72f:110f));
            var prevSurface=surfacePointer;float oldEnergy=surfaceEnergy,oldStrength=navigationPointerStrength;
            if(navigationPointerInside){
                surfacePointer.X+=(surfaceTarget.X-surfacePointer.X)*fast;surfacePointer.Y+=(surfaceTarget.Y-surfacePointer.Y)*fast;
                if(Math.Abs(surfacePointer.X-surfaceTarget.X)+Math.Abs(surfacePointer.Y-surfaceTarget.Y)<.2f)surfacePointer=surfaceTarget;
            }
            float mx=surfacePointer.X-prevSurface.X,my=surfacePointer.Y-prevSurface.Y,distance=(float)Math.Sqrt(mx*mx+my*my);
            if(distance>.12f){
                var direction=new PointF(mx/distance,my/distance);
                surfaceDirection.X+=(direction.X-surfaceDirection.X)*fast;surfaceDirection.Y+=(direction.Y-surfaceDirection.Y)*fast;
                float len=(float)Math.Sqrt(surfaceDirection.X*surfaceDirection.X+surfaceDirection.Y*surfaceDirection.Y);
                if(len>.05f){surfaceDirection.X/=len;surfaceDirection.Y/=len;}else surfaceDirection=direction;
            }
            float energyGoal=navigationPointerInside?Clamp01(distance/Math.Max(.5f,P(2)*dt/16f)):0;
            surfaceEnergy+=(energyGoal-surfaceEnergy)*(1-(float)Math.Exp(-dt/(energyGoal>surfaceEnergy?30f:105f)));
            if(surfaceEnergy<.015f&&energyGoal<.015f)surfaceEnergy=0;
            navigationPointerStrength+=((navigationPointerInside?1f:0f)-navigationPointerStrength)*kf;
            if(!navigationPointerInside&&navigationPointerStrength<.018f){ResetNavigationPointer();return false;}
            if(navigationPointerInside&&navigationPointerStrength>.985f)navigationPointerStrength=1;
            bool hasWater=surfaceEnergy*navigationPointerStrength>=.014f;
            bool changed=(hasWater&&(distance>.12f||Math.Abs(oldEnergy-surfaceEnergy)>.009f||Math.Abs(oldStrength-navigationPointerStrength)>.009f||navigationPointerMaterial!=materialRevision||navigationSurfaceFrame==null))||(!hasWater&&navigationSurfaceFrame!=null);
            if(changed){
                var old=navigationSurfaceBox;
                if(navigationSurfaceFrame!=null)navigationSurfaceFrame.Dispose();
                navigationSurfaceFrame=BuildNavigationSurfaceFrame();
                if(navigationSurfaceFrame!=null)NavigationSurfaceFrames++;
                navigationPointerMaterial=materialRevision;NavigationPointerFrames++;
                var invalid=old.IsEmpty?navigationSurfaceBox:navigationSurfaceBox.IsEmpty?old:Rectangle.Union(old,navigationSurfaceBox);
                if(!invalid.IsEmpty)rail.Invalidate(invalid,true);
            }
            // No steady hover or idle water painting.
            return !navigationPointerInside ? navigationPointerStrength>0 : surfaceEnergy>.015f||Math.Abs(surfacePointer.X-surfaceTarget.X)+Math.Abs(surfacePointer.Y-surfaceTarget.Y)>.2f;
        }
        static float Clamp01(float v){return Math.Max(0,Math.Min(1,v));}
        static int Bilinear(int[] pixels,int w,int h,float x,float y,int channel){
            x=Math.Max(0,Math.Min(w-1.001f,x));y=Math.Max(0,Math.Min(h-1.001f,y));
            int ix=(int)x,iy=(int)y;float fx=x-ix,fy=y-iy;
            int i=iy*w+ix;float a=((pixels[i]>>channel)&255)*(1-fx)+((pixels[i+1]>>channel)&255)*fx;
            int j=i+w;float b=((pixels[j]>>channel)&255)*(1-fx)+((pixels[j+1]>>channel)&255)*fx;
            return (int)Math.Round(a*(1-fy)+b*fy);
        }
        // A moving surface disturbance, not a lens or a control-border overlay.
        // A low-frequency stream deformation creates a soft asymmetric wake along the
        // true cursor velocity; the transparent scene itself bends in place.
        Bitmap BuildNavigationSurfaceFrame(){
            float energy=surfaceEnergy*navigationPointerStrength;
            if(energy<.014f){navigationSurfaceBox=Rectangle.Empty;return null;}
            int radius=P(86);
            var box=Rectangle.Intersect(new Rectangle((int)surfacePointer.X-radius,(int)surfacePointer.Y-radius,radius*2+1,radius*2+1),rail.ClientRectangle);
            navigationSurfaceBox=box;if(box.Width<2||box.Height<2)return null;
            using(var source=new Bitmap(box.Width,box.Height,PixelFormat.Format32bppArgb)){
                using(var gg=Graphics.FromImage(source)){gg.DrawImage(railPanelBase,new Rectangle(0,0,box.Width,box.Height),box,GraphicsUnit.Pixel);if(navPillFrame!=null)gg.DrawImageUnscaled(navPillFrame,navPillFrameAt.X-box.X,navPillFrameAt.Y-box.Y);}
                int w=source.Width,h=source.Height;var pixels=new int[w*h];var data=new int[w*h];
                var bits=source.LockBits(new Rectangle(0,0,w,h),ImageLockMode.ReadOnly,PixelFormat.Format32bppArgb);
                try{for(int y=0;y<h;y++)Marshal.Copy(IntPtr.Add(bits.Scan0,y*bits.Stride),pixels,y*w,w);}finally{source.UnlockBits(bits);}
                float cx=surfacePointer.X-box.X,cy=surfacePointer.Y-box.Y,dx=surfaceDirection.X,dy=surfaceDirection.Y;
                float trail=P(76),ahead=P(28),span=P(47);
                for(int y=0;y<h;y++)for(int x=0;x<w;x++){
                    float rx=x-cx,ry=y-cy;
                    float u=rx*dx+ry*dy,v=-rx*dy+ry*dx;
                    if(u>ahead||u<-trail||Math.Abs(v)>span)continue;
                    // Smooth compact support with zero slope at the boundary.
                    // One low-frequency sheet deformation, no ripple bands,
                    // circles, perimeter or repeated light/dark creases.
                    float length=u>=0?ahead:trail, un=u/Math.Max(1,length);
                    float longitudinal=Clamp01(1-un*un);
                    float cross=span*(.74f+.26f*Clamp01(-u/trail)),t=v/Math.Max(1,cross);
                    float lateral=Clamp01(1-t*t);
                    float envelope=longitudinal*longitudinal*lateral*lateral;
                    float env=envelope*energy;if(env<.004f)continue;
                    // An approximately area-preserving stream field: background
                    // detail shears forward with the water and gently returns at
                    // the sides, without radial expansion or magnification.
                    float shift=energy*longitudinal*longitudinal*lateral*(1-4.2f*t*t)*P(12);
                    float curl=energy*4*un*longitudinal*t*lateral*lateral*cross/Math.Max(1,length)*P(9);
                    curl=Math.Max(-P(6),Math.Min(P(6),curl));
                    float sx=x+dx*shift-dy*curl,sy=y+dy*shift+dx*curl;
                    int r=Bilinear(pixels,w,h,sx,sy,16),g=Bilinear(pixels,w,h,sx,sy,8),b=Bilinear(pixels,w,h,sx,sy,0);
                    // Low-contrast broad directional slope, not a luminous
                    // spot. Support fades smoothly and underlying color survives.
                    float lift=env*(dark?20:14)*(.76f*t+.24f*un);
                    int rr=Math.Max(0,Math.Min(255,(int)(r+lift))),ggg=Math.Max(0,Math.Min(255,(int)(g+lift))),bb=Math.Max(0,Math.Min(255,(int)(b+lift)));
                    float alpha=Clamp01((float)Math.Sqrt(env)*.82f);
                    data[y*w+x]=((int)(alpha*255)<<24)|(rr<<16)|(ggg<<8)|bb;
                }
                var result=new Bitmap(w,h,PixelFormat.Format32bppArgb);
                bits=result.LockBits(new Rectangle(0,0,w,h),ImageLockMode.WriteOnly,PixelFormat.Format32bppArgb);
                try{for(int y=0;y<h;y++)Marshal.Copy(data,y*w,IntPtr.Add(bits.Scan0,y*bits.Stride),w);}finally{result.UnlockBits(bits);}
                return result;
            }
        }
        void PaintNavigationPointer(Graphics g){
            if(navigationSurfaceFrame==null||GameBackgroundPaused)return;
            var saved=g.Save();
            var bounds=new Rectangle(P(5),P(2),Math.Max(1,rail.Width-P(11)),Math.Max(1,rail.Height-P(5)));
            using(var clip=Round(bounds,P(24))){g.SetClip(clip,CombineMode.Intersect);g.DrawImageUnscaled(navigationSurfaceFrame,navigationSurfaceBox.Location);}
            g.Restore(saved);
        }
    }
}

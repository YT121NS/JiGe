using System;
using System.Drawing;

namespace JiGe {
    internal struct GlassMotionFrame {
        internal readonly PointF Direction,Pointer;
        internal readonly float Energy;
        internal GlassMotionFrame(PointF direction,PointF pointer,float energy) {Direction=direction;Pointer=pointer;Energy=energy;}
    }
    // Native V3 hover follows target pointer with a damped lag. Monotonic timing means
    // irregular frame intervals never restart or snap the wave. No pointer storage, capture,
    // global input or hardware reads; clients supply only their own window coordinates.
    internal sealed class GlassMotionTracker {
        double last,lastMove,px,py,tx,ty,vx,vy,energy,impulse;
        double halfW=1,halfH=1;
        bool initialized,inside;
        internal bool NeedsFrame {get{return initialized && (energy>.0015 || Math.Abs(tx-px)+Math.Abs(ty-py)>.0015 || Math.Abs(vx)+Math.Abs(vy)>.002);}}
        static double Clamp(double v,double lo,double hi){return Math.Min(hi,Math.Max(lo,v));}
        static double Factor(double perFrame,double seconds){return 1-Math.Pow(1-perFrame,seconds*60);}
        internal void Move(PointF p,SizeF size,double now) {
            if(size.Width<=0 || size.Height<=0 || Double.IsNaN(now)||Double.IsInfinity(now))return;
            if(p.X<0 || p.Y<0 || p.X>=size.Width || p.Y>=size.Height){Leave(now);return;}
            Advance(now);
            halfW=Math.Max(1,size.Width*.5);halfH=Math.Max(1,size.Height*.5);
            double x=Clamp((p.X-halfW)/halfW,-1,1),y=Clamp((p.Y-halfH)/halfH,-1,1);
            if(!initialized || !inside){
                px=tx=x;py=ty=y;vx=vy=0;impulse=.45;initialized=true;inside=true;last=lastMove=now;
            }else {
                double dx=(x-tx)*halfW,dy=(y-ty)*halfH;
                if(Math.Abs(dx)+Math.Abs(dy)<.05)return; // Duplicate pointer events never replay animation.
                double span=Clamp(now-lastMove,1.0/120,.12),speed=Math.Sqrt(dx*dx+dy*dy)/span;
                impulse=Math.Max(.38, Math.Min(1,.3+speed/650));
                tx=x;ty=y;lastMove=now;
            }
        }
        internal void Leave(double now) {Advance(now);inside=false;impulse=0;}
        internal void Reset(){initialized=inside=false;last=lastMove=px=py=tx=ty=vx=vy=energy=impulse=0;halfW=halfH=1;}
        void Advance(double now) {
            if(!initialized || now<=last)return;
            if(now-last>2){px=tx;py=ty;vx=vy=energy=0;last=now;return;}
            // Approximate the reference's .32/.40/.26 filters at 60 Hz, with bounded
            // integration steps only when the render pump was interrupted.
            double elapsed=now-last;
            int steps=Math.Max(1,(int)Math.Ceiling(elapsed/(1.0/60)));
            for(int i=1;i<=steps;i++){
                double dt=elapsed/steps,t=last+dt*i;
                double targetEnergy=inside?impulse*Math.Exp(-Math.Max(0,t-lastMove-.085)/.13):0;
                vx+=Factor(.32,dt)*(Math.Tanh((tx-px)*halfW/11.333333)-vx);
                vy+=Factor(.32,dt)*(Math.Tanh((ty-py)*halfH/11.333333)-vy);
                px+=Factor(.40,dt)*(tx-px);py+=Factor(.40,dt)*(ty-py);
                energy+=Factor(.26,dt)*(targetEnergy-energy);
            }
            last=now;
            if(!NeedsFrame && now-lastMove>.16){px=tx;py=ty;vx=vy=energy=0;}
        }
        internal GlassMotionFrame Frame(double now) {
            Advance(now);
            return new GlassMotionFrame(new PointF((float)vx,(float)vy),new PointF((float)px,(float)py),(float)Clamp(energy,0,1));
        }
    }
}
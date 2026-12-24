using System;
using System.Drawing;
using System.Linq;
using System.Collections.Generic;
namespace JiGe {
 internal struct GemSparkFrame {internal PointF Center; internal float Progress;internal bool Active;}
 internal struct GemSpot {internal PointF Center;internal float Scale;internal GemSpot(float x,float y,float s){Center=new PointF(x,y);Scale=s;}}
 internal sealed class GemSparkTracker {
  PointF old,target;bool hasOld,latched,active;double start;
  internal bool NeedsFrame{get{return active;}}
  static float Dist(PointF p,PointF q){float x=p.X-q.X,y=p.Y-q.Y;return (float)Math.Sqrt(x*x+y*y);}
  static float Segment(PointF a,PointF b,PointF p){float x=b.X-a.X,y=b.Y-a.Y,m=x*x+y*y;if(m<.001)return Dist(b,p);float t=Math.Max(0,Math.Min(1,((p.X-a.X)*x+(p.Y-a.Y)*y)/m));return Dist(new PointF(a.X+x*t,a.Y+y*t),p);}
  internal void Move(PointF p,IEnumerable<GemSpot> gems,double now){Frame(now);var arr=gems.ToArray();bool near=arr.Any(g=>Dist(p,g.Center)<13*g.Scale+3);
   if(!latched){var hit=arr.Where(g=>(hasOld?Segment(old,p,g.Center):Dist(p,g.Center))<8.5*g.Scale+3).OrderBy(g=>Dist(p,g.Center)).ToArray();if(hit.Length>0){target=hit[0].Center;start=now;active=latched=true;}}
   if(!near)latched=false;old=p;hasOld=true;
  }
  internal void Leave(){latched=hasOld=false;}
  internal void Reset(){latched=hasOld=active=false;}
  internal GemSparkFrame Frame(double now){if(!active)return default(GemSparkFrame);float t=(float)((now-start)/.4);if(t>=1){active=false;return default(GemSparkFrame);}return new GemSparkFrame{Center=target,Progress=Math.Max(0,t),Active=true};}
 }
}
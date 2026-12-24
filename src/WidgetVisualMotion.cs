using System;
using System.Collections.Generic;
using System.Linq;
using System.Drawing;

namespace JiGe {
    internal static class WidgetVisualMotion {
        internal static float Clamp(float t){return Math.Max(0,Math.Min(1,t));}
        // Stable ease-in/ease-out, no first-frame velocity spike on a layout retarget.
        internal static float LayoutEase(float progress) {
            float t=Clamp(progress);
            return t*t*(3-2*t);
        }
        // Shared original live reflow interpolation, also used by the safe tutorial preview.
        internal static void ApplyLayoutTiles(float t,float ease,IList<WidgetTile> tiles,IList<WidgetTile> leaving,Dictionary<string,WidgetTile> fromTiles,WidgetUiLayout activeLayout,float fromWidth,float fromHeight,float targetWidth,float targetHeight,float width,float height,int animationPageDirection){
            for(int i=0;i<tiles.Count;i++) {
                var tile=tiles[i];
                PointF end=activeLayout.At(i);
                WidgetTile previous;
                fromTiles.TryGetValue(tile.Device.Id,out previous);
                float x=previous==null?(animationPageDirection==0?Math.Max(14,Math.Min(fromWidth-14,end.X*fromWidth/Math.Max(1,targetWidth))):end.X+animationPageDirection*fromWidth*.35f):previous.X;
                float fill=previous==null?WidgetArt.Fill(tile.Reading):previous.Fill;
                float alpha=previous==null?0:previous.Alpha;
                tile.Alpha=alpha+(1-alpha)*ease;
                float startSize=previous==null?.85f:previous.Size;
                tile.Size=startSize+(1-startSize)*ease;
                tile.X=x+(end.X-x)*ease;
                float y=previous==null?(animationPageDirection==0?Math.Max(0,Math.Min(fromHeight-20,end.Y*fromHeight/Math.Max(1,targetHeight))):end.Y):previous.Y;
                tile.Y=y+(end.Y-y)*ease;
                                tile.Fill=fill+(WidgetArt.Fill(tile.Reading)-fill)*ease;
            }
            foreach(var tile in leaving) {
                var previous=fromTiles[tile.Device.Id];
                tile.X=animationPageDirection==0?previous.X/fromWidth*width:previous.X-animationPageDirection*fromWidth*.35f*ease;
                tile.Y=previous.Y/fromHeight*height;
                tile.Fill=previous.Fill;
                tile.Size=animationPageDirection==0?previous.Size*(1-.30f*ease):previous.Size;
                tile.Alpha=previous.Alpha*(1-DockV2.Smooth(t/.72f));
            }

        }
        internal static float EnterAlpha(float previous,float ease) {
            return Clamp(previous+(1-previous)*Clamp(ease));
        }
        internal static float LeaveAlpha(float previous,float ease){return Clamp(previous*(1-Clamp(ease)));}
    }

    // The previous hover can decay while the next device grows, preserving
    // both current values if the pointer reverses rapidly.
    internal sealed class WidgetHoverMotion {
        sealed class Track {
            internal float Origin,Target;
            internal double Start,Duration;
            internal float At(double now) {
                if(Duration<=0)return Target;
                float e=WidgetVisualMotion.LayoutEase((float)((now-Start)/Duration));
                return Origin+(Target-Origin)*e;
            }
        }
        readonly Dictionary<string,Track> items=new Dictionary<string,Track>(StringComparer.Ordinal);
        string target;
        internal void SetTarget(string next,double now,bool animate) {
            if(!animate) {
                Close();
                target=next;
                if(next!=null)items[next]=new Track{Origin=1,Target=1,Start=now};
                return;
            }
            if(target==next)return;
            if(target!=null)SetTrack(target,0,now,.180);
            target=next;
            if(next!=null)SetTrack(next,1,now,.140);
            Prune(now);
        }
        void SetTrack(string id,float goal,double now,double duration) {
            Track from;
            float current=items.TryGetValue(id,out from)?from.At(now):0;
            if(goal==0 && current<=.0001){items.Remove(id);return;}
            // Shorten close reversals, never snap. Retain current opacity.
            items[id]=new Track{Origin=current,Target=goal,Start=now,Duration=Math.Max(.05,duration*Math.Sqrt(Math.Abs(goal-current)))};
        }
        void Prune(double now) {
            foreach(var id in items.Where(x=>x.Value.Target==0 && x.Value.At(now)<=.0001f).Select(x=>x.Key).ToArray())items.Remove(id);
        }
        internal float Amount(string id,double now) {
            Track track;
            if(id==null || !items.TryGetValue(id,out track))return 0;
            float value=track.At(now);
            if(track.Target==0 && value<=.0001f)items.Remove(id);
            return WidgetVisualMotion.Clamp(value);
        }
        internal bool NeedsFrame(double now) {
            Prune(now);
            return items.Values.Any(t=>Math.Abs(t.At(now)-t.Target)>.0001);
        }
        internal void Close(){target=null;items.Clear();}
    }
}

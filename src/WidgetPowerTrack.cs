using System;
using System.Collections.Generic;
using System.Linq;

namespace JiGe {
    // A visual state only: no queries, timers or synthetic battery samples.
    internal enum WidgetSupply { Unknown, Battery, Charging, FullOnPower, External }

    // Normalized filled-arc phase, not a complete-circle electrical level.
    // A lobe crossing the endpoint simultaneously enters on the other end.
    internal static class WidgetChargeWave {
        internal const double Period=2;
        internal static double Phase(double seconds) {
            double p=seconds/Period;
            return p-Math.Floor(p);
        }
        internal static float Strength(double position,double phase) {
            double d=position-phase;
            d-=Math.Floor(d+.5);
            // Compact, smooth periodic Gaussian-like lobe. Its derivative and
            // value both go to zero rather than creating a hard segment cutoff.
            double u=Math.Abs(d)/.222;
            if(u>=1)return 0;
            double v=1-u*u;
            return (float)(v*v*v*v);
        }
    }

    internal struct WidgetPowerFrame {
        internal readonly float Alpha, Pulse, FlowAlpha;
        internal readonly double PhaseSeconds;
        internal readonly bool Animating, IsKnown, Plugged, Initialized;
        internal WidgetPowerFrame(float alpha,double phase,float pulse,bool animating,bool known,bool plugged,float flowAlpha=-1) {
            Alpha=alpha; PhaseSeconds=phase; Pulse=pulse; Animating=animating;
            IsKnown=known; Plugged=plugged; Initialized=true;
            FlowAlpha=flowAlpha<0?(animating?1:0):Math.Max(0,Math.Min(1,flowAlpha));
        }
    }

    // The same four profiles are applied at the real ring/edge painter. Preview
    // supplies a mocked power frame only; it never invokes a hardware reader.
    internal static class WidgetChargeMotion {
        internal static WidgetPowerFrame Style(WidgetPowerFrame f,int mode){
            mode=Math.Max(0,Math.Min(3,mode));
            if(mode==0)return new WidgetPowerFrame(f.Plugged?1:0,0,2,false,f.IsKnown,f.Plugged,0);
            if(mode==1)return new WidgetPowerFrame(f.Alpha,f.PhaseSeconds*.58,2,f.Animating,f.IsKnown,f.Plugged,f.FlowAlpha*.48f);
            if(mode==2)return f;
            float pulse=f.Pulse<1?f.Pulse*1.28f:2;
            if(pulse>=1)pulse=2;
            return new WidgetPowerFrame(f.Alpha,f.PhaseSeconds*1.6,pulse,f.Animating,f.IsKnown,f.Plugged,f.FlowAlpha);
        }
        internal static WidgetPowerFrame PreviewFrame(double seconds,int mode){
            var t=new WidgetPowerTrack();
            if(mode==0){t.Observe(WidgetSupply.Charging,0,false);return t.Frame(seconds,false);}
            t.Observe(WidgetSupply.Battery,0,true);
            if(seconds>=.20)t.Observe(WidgetSupply.Charging,.20,true);
            return t.Frame(Math.Max(0,seconds),true);
        }
    }
    internal sealed class WidgetPowerTrack {
        internal const double PlugSeconds=.290, UnplugSeconds=.320, RippleSeconds=.580, FullSettleSeconds=.180;
        internal WidgetSupply State {get;private set;}
        double origin, changed, phaseStart, flowOrigin, flowChanged, flowDuration=PlugSeconds;
        bool entering;
        internal bool Plugged {get{return State==WidgetSupply.Charging || State==WidgetSupply.FullOnPower || State==WidgetSupply.External;}}
        bool LiveFlow {get{return State==WidgetSupply.Charging;}}
        internal static WidgetSupply Supply(Reading reading,int failures) {
            if(failures!=0 || reading==null || reading.Cached || !WidgetDevice.HasLevel(reading))return WidgetSupply.Unknown;
            if(reading.Charge=="已充满" || reading.Charge=="充电中" && (reading.Level=="100%" || reading.Level=="满档"))
                return WidgetSupply.FullOnPower;
            if(reading.Charge=="充电中")return WidgetSupply.Charging;
            if(reading.Charge=="未充电" || reading.Charge=="放电中")return WidgetSupply.Battery;
            if(reading.Charge=="外接电源")return WidgetSupply.External;
            return WidgetSupply.Unknown;
        }
        static double Clamp(double t){return Math.Max(0,Math.Min(1,t));}
        static double Ease(double t){t=Clamp(t);return t*t*(3-2*t);}
        internal float Alpha(double now){
            if(State==WidgetSupply.Unknown)return 0;
            return (float)(origin+((Plugged?1:0)-origin)*Ease(Math.Max(0,now-changed)/(Plugged?PlugSeconds:UnplugSeconds)));
        }
        internal float Flow(double now) {
            if(State==WidgetSupply.Unknown)return 0;
            return (float)(flowOrigin+((LiveFlow?1:0)-flowOrigin)*Ease(Math.Max(0,now-flowChanged)/flowDuration));
        }
        void Snap(double now) {
            origin=Plugged?1:0;changed=now;entering=false;
            flowOrigin=LiveFlow?1:0;flowChanged=now;flowDuration=PlugSeconds;
        }
        internal void Observe(WidgetSupply next,double now,bool animate) {
            if(next==State) {if(!animate)Snap(now);return;}
            bool was=Plugged,oldFlow=LiveFlow,known=State!=WidgetSupply.Unknown;
            float previous=Alpha(now),previousFlow=Flow(now);
            State=next;
            // Never animate unknown/cache into fake removal or insertion.
            if(!animate || !known || next==WidgetSupply.Unknown) {
                if(LiveFlow && !oldFlow)phaseStart=now;
                Snap(now);return;
            }
            if(was!=Plugged) {
                changed=now;origin=previous;
                entering=!was && Plugged;
            }
            if(oldFlow!=LiveFlow) {
                if(LiveFlow && previousFlow<.0001)phaseStart=now;
                // On unplug/full, retain the existing sweep phase while the
                // highlight and badge breath gently settle, then stop timers.
                flowOrigin=previousFlow;flowChanged=now;
                flowDuration=LiveFlow?PlugSeconds:(Plugged?FullSettleSeconds:UnplugSeconds);
            }
        }
        internal WidgetPowerFrame Frame(double now,bool animate) {
            bool known=State!=WidgetSupply.Unknown;
            float flow=animate?Flow(now):0;
            bool continuous=animate && (LiveFlow || flow>.0001f);
            float pulse=entering && animate && now>=changed && now-changed<RippleSeconds?(float)((now-changed)/RippleSeconds):2f;
            double phase=continuous?Math.Max(0,now-phaseStart)+.65:0;
            return new WidgetPowerFrame(animate?Alpha(now):(Plugged?1:0),phase,pulse,continuous,known,Plugged,flow);
        }
        internal bool NeedsTransition(double now,bool animate) {
            return animate && State!=WidgetSupply.Unknown &&
                ((entering && now-changed<RippleSeconds) || Math.Abs(Alpha(now)-(Plugged?1:0))>.0001 ||
                 Math.Abs(Flow(now)-(LiveFlow?1:0))>.0001);
        }
        internal bool NeedsFrame(double now,bool animate) {
            return animate && (LiveFlow || NeedsTransition(now,true));
        }
        internal static WidgetPowerFrame StaticFrame(Reading reading,int failures) {
            var status=Supply(reading,failures);
            bool plugged=status==WidgetSupply.Charging || status==WidgetSupply.FullOnPower || status==WidgetSupply.External;
            return new WidgetPowerFrame(plugged?1:0,0,2,false,status!=WidgetSupply.Unknown,plugged,0);
        }
    }

    internal sealed class WidgetPowerBook {
        readonly Dictionary<string,WidgetPowerTrack> items=new Dictionary<string,WidgetPowerTrack>(StringComparer.Ordinal);
        internal void Observe(IEnumerable<WidgetDevice> devices,double now,bool animate) {
            var alive=new HashSet<string>(StringComparer.Ordinal);
            foreach(var d in devices) {
                if(d==null || !d.Visible || String.IsNullOrEmpty(d.Id))continue;
                alive.Add(d.Id);
                WidgetPowerTrack track;
                if(!items.TryGetValue(d.Id,out track))items[d.Id]=track=new WidgetPowerTrack();
                track.Observe(WidgetPowerTrack.Supply(d.Last,d.Failures),now,animate);
            }
            foreach(var gone in items.Keys.Where(x=>!alive.Contains(x)).ToArray())items.Remove(gone);
        }
        internal WidgetPowerFrame Frame(string id,Reading reading,int failures,double now,bool animate) {
            if(WidgetPowerTrack.Supply(reading,failures)==WidgetSupply.Unknown)return WidgetPowerTrack.StaticFrame(reading,failures);
            WidgetPowerTrack track;
            return id!=null && items.TryGetValue(id,out track)?track.Frame(now,animate):WidgetPowerTrack.StaticFrame(reading,failures);
        }
        internal bool NeedsFrame(string id,double now,bool animate) {
            WidgetPowerTrack track;
            return animate && id!=null && items.TryGetValue(id,out track) && track.NeedsFrame(now,true);
        }
        internal bool NeedsTransition(string id,double now,bool animate) {
            WidgetPowerTrack track;
            return animate && id!=null && items.TryGetValue(id,out track) && track.NeedsTransition(now,true);
        }
        internal void Clear(){items.Clear();}
    }
}
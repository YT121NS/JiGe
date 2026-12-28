using System;
using System.Windows.Forms;
namespace JiGe {
    // Keep the original WinForms timer for established themes. Garden uses the
    // existing coalescing high-resolution clock only during active frames.
    internal sealed class WidgetFrameClock : IDisposable {
        readonly Timer normal=new Timer { Interval=16 };
        DockFramePump precise;
        Control owner;
        bool enabled,highResolution,disposed;
        internal event EventHandler Tick;
        internal WidgetFrameClock(){normal.Tick+=OnNormalTick;}
        internal bool Enabled { get { return enabled; } }
        internal int Interval { get{return normal.Interval;} set{normal.Interval=value;} }
        internal bool HighResolution {
            get{return highResolution;}
            set{if(highResolution==value)return;bool was=enabled;Stop();highResolution=value;if(was)Start();}
        }
        internal void Bind(Control control){owner=control;precise=new DockFramePump(control,OnPreciseTick);}
        void Dispatch(){var callback=Tick;if(enabled&&!disposed&&callback!=null)callback(this,EventArgs.Empty);}
        void OnPreciseTick(){Dispatch();}
        void OnNormalTick(object sender,EventArgs e){
            if(highResolution&&precise!=null&&owner!=null&&owner.IsHandleCreated&&!precise.Active){
                precise.Start();if(precise.Active){normal.Stop();return;}
            }
            Dispatch();
        }
        internal void Start(){
            if(disposed||enabled)return;enabled=true;
            if(highResolution&&precise!=null){precise.Start();if(precise.Active)return;}
            normal.Start();
        }
        internal void Stop(){enabled=false;normal.Stop();if(precise!=null&&precise.Active)precise.Stop();}
        public void Dispose(){if(disposed)return;Stop();disposed=true;normal.Dispose();if(precise!=null)precise.Dispose();Tick=null;owner=null;}
    }
}
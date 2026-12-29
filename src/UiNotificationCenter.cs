using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Media;
using System.Windows.Forms;

namespace JiGe {
    internal sealed class UiDeviceNotificationRule {
        internal bool Enabled=true;
        internal int Low=20, Warning=10, Critical=5;
    }
    internal sealed partial class UiNotificationOptions {
        internal bool Enabled=true, DoNotDisturb, Sound=true, UrgentPopupInGame;
        internal bool AutoGame=true, GameSound=true;
        internal string[] GameProcesses=new string[0];
        internal int Low=20, Warning=10, Critical=5, Volume=55, Seconds=4;
        internal readonly Dictionary<string,UiDeviceNotificationRule> Rules=new Dictionary<string,UiDeviceNotificationRule>(StringComparer.Ordinal);
    }
    internal sealed class UiBatteryNotice {
        internal readonly UiBatterySample Sample;
        internal readonly int Level;
        internal readonly bool Popup, Sound;
        internal UiBatteryNotice(UiBatterySample sample,int level,bool popup,bool sound) {
            Sample=sample; Level=level; Popup=popup; Sound=sound;
        }
    }
    internal sealed class UiNotificationPolicy {
        sealed class State {
            internal DateTime LastSeen, Due;
            internal int Peak, Snoozed;
            internal bool Charging, Pending;
        }
        readonly Dictionary<string,State> states=new Dictionary<string,State>(StringComparer.Ordinal);
        int missed;
        internal int TakeMissed() { int n=missed; missed=0; return n; }
        internal void DiscardMissed() {missed=0;}
        static int Clamp(int value,int low,int high) { return Math.Max(low,Math.Min(high,value)); }
        static int Severity(int percent,int low,int warning,int critical) {
            return percent<=critical?3:percent<=warning?2:percent<=low?1:0;
        }
        internal IEnumerable<UiBatteryNotice> Evaluate(IEnumerable<UiBatterySample> readings,DateTime now,UiNotificationOptions setting,bool game) {
            if(setting==null || readings==null) yield break;
            foreach(var sample in readings.Where(s=>s!=null).OrderBy(s=>s.TimeUtc).Take(64)) {
                if (String.IsNullOrEmpty(sample.DeviceKey) || sample.Percent<0 || sample.Percent>100 ||
                    sample.TimeUtc<now.AddMinutes(-3) || sample.TimeUtc>now.AddSeconds(5)) continue;
                State state;
                if(!states.TryGetValue(sample.DeviceKey,out state)) {
                    if(states.Count>=256) states.Remove(states.OrderBy(pair=>pair.Value.LastSeen).First().Key);
                    states[sample.DeviceKey]=state=new State();
                }
                if(sample.TimeUtc<=state.LastSeen) continue;
                state.LastSeen=sample.TimeUtc;
                UiDeviceNotificationRule rule;
                setting.Rules.TryGetValue(sample.DeviceKey,out rule);
                int low=Clamp(rule==null?setting.Low:rule.Low,3,100);
                int warning=Clamp(rule==null?setting.Warning:rule.Warning,2,low-1);
                int critical=Clamp(rule==null?setting.Critical:rule.Critical,0,warning-1);
                bool notify=setting.Enabled && !setting.DoNotDisturb && (rule==null || rule.Enabled);
                if(sample.Charging==true) {
                    state.Pending=false;state.Peak=state.Snoozed=0;
                    
                    state.Charging=true;

                    continue;
                }
                if(sample.Charging==false) { state.Charging=false; }
                else if(state.Charging) continue; // Unknown telemetry is not evidence that charging stopped.
                int level=Severity(sample.Percent,low,warning,critical);
                if (level==0) { state.Pending=false;state.Peak=state.Snoozed=0; continue; }
                bool escalation=level>state.Peak;
                bool resumed=state.Snoozed>0 && now>=state.Due && level>=state.Snoozed;
                if(!escalation && !resumed) {
                    // Keep an undelivered warning current without repeating its sound.
                    if(state.Pending){
                        if(notify && (!game || (level==3 && setting.UrgentPopupInGame)))
                            yield return new UiBatteryNotice(sample,level,true,false);
                        else state.Pending=false;
                    }
                    continue;
                }
                state.Pending=false;
                state.Peak=Math.Max(state.Peak,level); state.Snoozed=0;
                if(!notify) continue;
                bool popup=!game || (level==3 && setting.UrgentPopupInGame);
                if(game && !popup) missed=Math.Min(999,missed+1);
                yield return new UiBatteryNotice(sample,level,popup,setting.Sound && (!game || setting.GameSound));
            }
        }
        internal void Pending(UiBatteryNotice notice,bool value) {
            State state;
            if(notice.Level!=0 && states.TryGetValue(notice.Sample.DeviceKey,out state) && state.LastSeen==notice.Sample.TimeUtc)
                state.Pending=value;
        }
        internal void ForgetPending(){foreach(var s in states.Values)s.Pending=false;}
        internal bool Eligible(UiBatteryNotice notice,UiNotificationOptions opts,bool game) {
            if(notice.Level==0)return !game;
            State state; UiDeviceNotificationRule rule;
            return states.TryGetValue(notice.Sample.DeviceKey,out state) && state.LastSeen==notice.Sample.TimeUtc &&
                !state.Charging && (!game||(notice.Level==3&&opts.UrgentPopupInGame)) &&
                (!opts.Rules.TryGetValue(notice.Sample.DeviceKey,out rule)||rule.Enabled);
        }
        internal void Snooze(UiBatteryNotice notice,DateTime now,int minutes) {
            if(notice==null || notice.Level>3 || notice.Level<1 || !(minutes==10 || minutes==30 || minutes==60)) return;
            State state;
            if(!states.TryGetValue(notice.Sample.DeviceKey,out state) || state.Peak!=notice.Level || state.Charging) return;
            state.Snoozed=notice.Level; state.Due=now.AddMinutes(minutes);
        }
    }

    internal sealed class UiNotificationCenter : IDisposable {
        readonly UiNotificationPolicy policy=new UiNotificationPolicy();
        readonly List<UiBatteryNotice> queue=new List<UiBatteryNotice>();
        readonly Timer retry=new Timer{Interval=300};
        bool replacing, suppressRetry;
        readonly HashSet<string> detached=new HashSet<string>();
        readonly Func<Rectangle> area;
        readonly Func<UiBatteryNotice,NoticeVisualContext> visual;
        readonly Func<NoticeVisualContext> position;
        readonly Func<Rectangle,Rectangle,Size,Bitmap> capture;
        Form current;
        internal Form CurrentWindow {get{return current;}}
        UiNotificationOptions options;
        SoundPlayer audio;
        MemoryStream wave;
        bool lastGame, disposed;
        internal UiNotificationCenter(Func<Rectangle> workingArea=null,Func<UiBatteryNotice,NoticeVisualContext> visualContext=null,Func<Rectangle,Rectangle,Size,Bitmap> noticeCapture=null,Func<NoticeVisualContext> positionContext=null) { area=workingArea;visual=visualContext;capture=noticeCapture;position=positionContext;
            retry.Tick+=delegate{retry.Stop();ShowNext();};
        }
        internal void UpdateMode(DateTime nowUtc,UiNotificationOptions opts,bool gameMode) {
            if(disposed || opts==null) return;
            options=opts;
            bool muted=opts.DoNotDisturb || !opts.Enabled;
            if(muted || (gameMode && !lastGame)) {
                retry.Stop();queue.Clear();detached.Clear();policy.ForgetPending();
                suppressRetry=true;
                try{if(current!=null)current.Close();}finally{suppressRetry=false;}
            }
            if(muted || !opts.Sound || opts.Volume==0 || (gameMode && !opts.GameSound)) StopSound();
            if(muted) policy.DiscardMissed();
            if(lastGame && !gameMode) {
                int missed=policy.TakeMissed();
                if(missed>0 && !muted) {
                    var syntheticTitle=new UiBatterySample("","游戏期间",nowUtc,missed,null);
                    queue.Add(new UiBatteryNotice(syntheticTitle,0,true,false));
                }
            }
            lastGame=gameMode;
            ShowNext();
        }
        internal void Evaluate(IEnumerable<UiBatterySample> samples,DateTime nowUtc,UiNotificationOptions opts,bool gameMode) {
            if(disposed || opts==null) return;
            replacing=true;
            try{
            UpdateMode(nowUtc,opts,gameMode);
            foreach(var notice in policy.Evaluate(samples,nowUtc,opts,gameMode)) {
                if(notice.Level<1 || notice.Level>3)continue;
                if(notice.Sound) Play(opts.Volume,notice.Level);
                if(notice.Popup) {
                    QueuePopup(notice);
                }
            }
            }finally{replacing=false;}
            ShowNext();
        }
        void QueuePopup(UiBatteryNotice notice) {
            policy.Pending(notice,true);
            int index=queue.FindIndex(x=>x.Sample.DeviceKey==notice.Sample.DeviceKey);
            if(index<0)queue.Add(notice);else queue[index]=notice;
        }
        Rectangle ScreenArea() {
            try { return area!=null?area():Screen.PrimaryScreen.WorkingArea; }
            catch(InvalidOperationException) { return Screen.PrimaryScreen.WorkingArea; }
        }
        void ShowNext() {
            if(disposed||replacing||suppressRetry||current!=null||options==null||options.DoNotDisturb||!options.Enabled)return;
            retry.Stop();
            // One stale device must not prevent other devices from showing their notices.
            for(int remaining=queue.Count;remaining>0;remaining--){
                var notice=queue[0];queue.RemoveAt(0);
                var key=notice.Sample.DeviceKey;
                if(!policy.Eligible(notice,options,lastGame)){
                    policy.Pending(notice,false);detached.Remove(key);continue;
                }
                if(notice.Level==0)current=new BatteryNoticeWindow(notice,ScreenArea(),position==null?null:position(),options.Seconds);
                else {
                    // No stale popups. A new valid sample can still retry after expiry.
                    if(notice.Sample.TimeUtc<DateTime.UtcNow.AddMinutes(-3)){detached.Remove(key);continue;}
                    var ctx=visual==null?null:visual(notice);
                    if(visual!=null&&ctx==null){queue.Add(notice);continue;}
                    bool fallback=detached.Remove(key);
                    if(fallback && ctx!=null)ctx=new NoticeVisualContext{Ui=ctx.Ui,Work=ctx.Work,Scale=ctx.Scale,
                        Kind=ctx.Kind,Id=ctx.Id,Animate=false,FallbackDark=ctx.FallbackDark,Dock=ctx.Dock,Side=ctx.Side};
                    current=new LowBatteryNoticeWindow(notice,ctx,ScreenArea(),0,options.Seconds,lastGame,
                        minutes=>policy.Snooze(notice,DateTime.UtcNow,minutes),capture);
                    policy.Pending(notice,false);
                }
                var shown=current;
                shown.FormClosed+=delegate {
                    current=null;
                    if(disposed||suppressRetry)return;
                    var low=shown as LowBatteryNoticeWindow;
                    if(low!=null&&!low.Settled&&policy.Eligible(notice,options,lastGame)){
                        detached.Add(key);QueuePopup(notice);retry.Start();return;
                    }
                    ShowNext();
                };
                shown.Show();return;
            }
            if(queue.Count!=0)retry.Start();
        }
        internal void Preview(int volume) { if(!disposed) Play(volume,2); }
        void StopSound() {
            if(audio==null) return;
            audio.Stop(); audio.Dispose(); wave.Dispose(); audio=null; wave=null;
        }
        // Original frequency ratios and timing. Smooth envelopes prevent hard edges at
        // onset and tail; subtle upper partials give each note definition at low volume.
        internal static MemoryStream CreateNoticeWave(int volume,int level) { return LowBatteryNoticeSound.CreateWave(volume,level); }
        void Play(int volume,int level) {
            if(level<1 || level>3 || volume<=0 || SystemInformation.TerminalServerSession) return;
            StopSound();
            wave=CreateNoticeWave(volume,level);
            audio=new SoundPlayer(wave);
            try { audio.Play(); } catch(InvalidOperationException) {} catch(TimeoutException) {} catch(IOException) {}
        }
        public void Dispose() {
            disposed=true;retry.Stop();retry.Dispose();queue.Clear();
            if(current!=null) current.Close();
            StopSound();
        }

        internal static int SlideOffset(int start,double millis) {
            double f=Math.Max(0,Math.Min(1,millis/240));
            double p=f-1;
            const double overshoot=1.13;
            double ease=1+(overshoot+1)*p*p*p+overshoot*p*p;
            return (int)Math.Round(start*(1-ease));
        }
        sealed class BatteryNoticeWindow : Form {
            const int Duration=240;
            readonly bool motion=SystemInformation.IsMenuAnimationEnabled && !SystemInformation.HighContrast;
            readonly Timer animation=new Timer { Interval=16 };
            readonly System.Diagnostics.Stopwatch elapsed=new System.Diagnostics.Stopwatch();
            readonly int seconds;
            readonly Point target;
            readonly Color accent;
            readonly string headline, body;
            readonly Font headlineFont=new Font("Microsoft YaHei UI",12,FontStyle.Bold);
            readonly Font bodyFont=new Font("Microsoft YaHei UI",10);
            internal BatteryNoticeWindow(UiBatteryNotice notice,Rectangle screen,NoticeVisualContext pos,int timeout) {
                if(pos!=null&&!pos.Work.IsEmpty)screen=pos.Work; seconds=Math.Max(2,Math.Min(30,timeout));
                var sample=notice.Sample;
                accent=Color.FromArgb(12,130,97);
                headline="游戏模式已结束";
                body="游戏期间有 "+sample.Percent+" 条电量提醒未弹出。";
                AutoScaleMode=AutoScaleMode.None;
                SetStyle(ControlStyles.OptimizedDoubleBuffer|ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint,true);
                StartPosition=FormStartPosition.Manual;
                ShowInTaskbar=false; FormBorderStyle=FormBorderStyle.None; TopMost=true;
                BackColor=Color.FromArgb(252,253,253);
                ClientSize=new Size(330,88);
                DockSide chosen;var noticeTarget=NoticePlacement.AutoPosition(screen,pos==null?Rectangle.Empty:pos.Dock,pos==null?DockSide.None:pos.Side,Width,Height,16,out chosen);
                target=noticeTarget.Location; Location=target;
                AccessibleName=headline+" "+body;
                var close=ActionButton("关闭",274,11,43); close.Click+=delegate { Close(); }; Controls.Add(close);

                animation.Tick+=delegate {
                    double t=elapsed.ElapsedMilliseconds;
                    if(motion) {
                        // Fade in place so the summary never slides across the widget.
                        if(Location!=target)Location=target;
                        double appear=Math.Max(0,Math.Min(1,t/Duration));
                        double alpha=Math.Min(appear,Math.Max(0,Math.Min(1,(seconds*1000+2*Duration-t)/Duration)));
                        if(Math.Abs(Opacity-alpha)>.015) Opacity=alpha;
                    }
                    if(t>=seconds*1000+(motion?2*Duration:0)) Close();
                    else if(motion && t>=Duration && t<seconds*1000+Duration) animation.Interval=100;
                    else if(motion) animation.Interval=16;
                };
                Shown+=delegate { Opacity=motion?.08:1; if(!motion)animation.Interval=250; elapsed.Start(); animation.Start(); };
                using(var shape=new GraphicsPath()) {
                    int r=10,w=Width,h=Height,d=r*2;
                    shape.AddArc(0,0,d,d,180,90); shape.AddArc(w-d,0,d,d,270,90);
                    shape.AddArc(w-d,h-d,d,d,0,90); shape.AddArc(0,h-d,d,d,90,90); shape.CloseFigure();
                    Region=new Region(shape);
                }
            }
            Button ActionButton(string caption,int x,int y,int width) {
                var b=new Button { Text=caption,Bounds=new Rectangle(x,y,width,29),BackColor=Color.FromArgb(241,246,246),
                    ForeColor=Color.FromArgb(30,53,59),FlatStyle=FlatStyle.Flat,TabStop=false,Cursor=Cursors.Hand };
                b.FlatAppearance.BorderColor=Color.FromArgb(223,231,234);
                return b;
            }
            protected override bool ShowWithoutActivation { get { return true; } }
            protected override CreateParams CreateParams {
                get { var p=base.CreateParams; p.ExStyle|=0x08000000|0x00000080; return p; }
            }
            protected override void WndProc(ref Message m) {
                if(m.Msg==0x21) { m.Result=new IntPtr(3); return; }
                base.WndProc(ref m);
            }
            protected override void OnPaint(PaintEventArgs e) {
                base.OnPaint(e);
                using(var brush=new SolidBrush(accent)) e.Graphics.FillRectangle(brush,0,0,4,Height);
                TextRenderer.DrawText(e.Graphics,headline,headlineFont,new Rectangle(21,12,248,26),accent,
                    TextFormatFlags.EndEllipsis|TextFormatFlags.VerticalCenter|TextFormatFlags.NoPrefix);
                TextRenderer.DrawText(e.Graphics,body,bodyFont,new Rectangle(22,45,286,28),Color.FromArgb(28,47,52),
                    TextFormatFlags.EndEllipsis|TextFormatFlags.VerticalCenter|TextFormatFlags.NoPrefix);
            }
            protected override void Dispose(bool disposing) {
                if(disposing) { animation.Dispose(); headlineFont.Dispose(); bodyFont.Dispose(); }
                base.Dispose(disposing);
            }
        }
    }
}




using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace JiGe {
    internal sealed partial class ControlPanelWindow {
        sealed class AudioAction {
            internal AudioDirection Direction;
            internal string Default, Endpoint;
            internal int? Level;
            internal bool? Mute; internal int VolumeSerial;
        }

        OutputSnapshot overviewAudio;
        string overviewAudioSignature, overviewAudioNotice;
        bool overviewAudioBusy;

        async Task RefreshOverviewAudio(string target=null) {
            if(overviewAudioBusy || stopping || page!=0 || detailId!=null || summaryMotionActive) return;
            overviewAudioBusy=true;
            bool switched=false;
            string status=null;
            OutputSnapshot snapshot=null;
            try {
                snapshot=await Task.Run(delegate {
                    using(var audio=openAudio()) {
                        if(target!=null) switched=AudioSwitch.Select(audio,target);
                        return audio.Read();
                    }
                });
                if(target!=null) status=switched?"已切换 Windows 默认输出。":"未能切换，请确认设备仍在线。";
            } catch(COMException) {status="暂时无法读取 Windows 音频设备。";}
            catch(InvalidCastException) {status="Windows 音频接口不可用。";}
            catch(InvalidOperationException) {status="音频设备已变化，请重试。";}
            finally {overviewAudioBusy=false;}
            if(stopping || IsDisposed || (summaryMotionActive && target==null)) return;
            string signature=snapshot==null?"error":snapshot.Console+"\n"+snapshot.Multimedia+"\n"+
                String.Join("\n",snapshot.Devices.Select(d=>d.Id+"\t"+d.Name+"\t"+d.Headphones));
            bool changed=overviewAudioSignature!=signature;
            overviewAudioSignature=signature;
            overviewAudio=snapshot;
            overviewAudioNotice=status;
            if(page==0 && detailId==null && (changed || target!=null)) PaintPage(true);
        }
        // Independent synthetic desktop audio tile preference, never an endpoint
        // visibility/mute/default-device operation.
        CheckBox AddAudioDesktopDisplay(Panel parent,int y){
            var title=Label("桌面展示",bold);
            Place(parent,title,18,y,130,26);
            var desc=Label("隐藏音频组件，不影响播放、输入与切换。",small,true);
            Place(parent,desc,18,y+28,200,24);
            bool shown=prefs.AudioWidgetShown;
            var toggle=Toggle(parent,shown?"显示":"隐藏",shown,v=>{prefs.SetAudioWidgetShown(v);Save();},0,y+10,104);
            toggle.AccessibleName="音频桌面展示";
            toggle.CheckedChanged+=delegate{toggle.Text=toggle.Checked?"显示":"隐藏";};
            PlaceRight(parent,toggle,y+10,104);
            Action fit=()=>desc.Width=Math.Max(P(75),toggle.Left-desc.Left-P(10));parent.Resize+=delegate{fit();};fit();
            return toggle;
        }
        int RenderOverviewAudio(int y) {
            var s=overviewAudio;
            if(appearance==null) appearance=testMode?AudioEndpointAppearance.Empty():AudioEndpointAppearance.Load();
            var devices=s==null?new OutputDevice[0]:s.Devices.Where(d=>!appearance.IsHidden(AudioDirection.Playback,d.Id) || s.IsCurrent(d.Id))
                .OrderByDescending(d=>s.IsCurrent(d.Id)).ToArray();
            var group=Card(y,138+devices.Length*44);
            var heading=Label("音频设备",cardTitle);
            Place(group,heading,18,9,130,34);
            var more=Button("音频设置",false);
            PlaceRight(group,more,11,96);
            more.Click+=delegate { Navigate(1); };
            string note=overviewAudioNotice??(s==null?"正在读取 Windows 输出…":devices.Length==0?"没有可显示的输出设备。":"连接的耳机和扬声器可在此切换输出，不要求有电量读数。");
            var help=Label(note,small,true);
            Place(group,help,18,46,290,20);
            Action fitHelp=delegate {help.Width=Math.Max(1,group.Width-P(36));};
            group.Resize+=delegate {fitHelp();}; fitHelp();
            AddAudioDesktopDisplay(group,67);
            int row=128;
            foreach(var d in devices) {
                var device=d;
                int top=row;
                row+=44;
                bool active=s.IsCurrent(d.Id);
                string display=appearance.Name(AudioDirection.Playback,d);
                var glyph=new SmoothPanel {BackColor=group.BackColor};
                Place(group,glyph,18,top+5,29,29);
                glyph.Paint+=delegate(object sender,PaintEventArgs e) {
                    PaintAudioChip(e.Graphics,glyph,group.BackColor,mint,P(8));
                    IconLine(e.Graphics,device.Headphones?"headset":"speaker",P(5),P(5),P(19),green);
                };
                var name=Label(display,bold);
                Place(group,name,56,top+2,160,34);
                tips.SetToolTip(name,display);
                Control action;
                if(active) {
                    var tag=Label("✓ 当前输出",bold);
                    tag.ForeColor=green; tag.TextAlign=ContentAlignment.MiddleCenter; action=tag;
                } else {
                    var change=Button("切换输出",false);
                    change.AccessibleName="切换输出到 "+display;
                    change.Click+=async delegate {
                        if(overviewAudioBusy) return;
                        change.Enabled=false;
                        try {await RefreshOverviewAudio(device.Id);}
                        finally {if(!change.IsDisposed) change.Enabled=true;}
                    };
                    action=change;
                }
                PlaceRight(group,action,top+2,92);
                Action fit=delegate {name.Width=Math.Max(1,action.Left-name.Left-P(10));};
                group.Resize+=delegate {fit();}; fit();
            }
            return y+148+devices.Length*44;
        }


        AudioDirection audioDirection=AudioDirection.Playback;
        EndpointLevel endpointLevel;
        PanelVolumeSlider endpointVolume;
        Label endpointValue;
        Button endpointMute;
        AudioSignalMeter audioMeter;
        Timer meterTimer;
        bool meterBusy, audioDragging, showHiddenAudio;
        AudioAction queuedAudioAction;
        int audioVersion;
        AudioEndpointAppearance appearance;

        Timer audioVolumeTimer; AudioAction pendingVolume; int volumeSerial; int? localVolume; string localVolumeId; AudioDirection localVolumeDirection; bool volumeWriteActive;
        void CancelVolumeInput(){if(audioVolumeTimer!=null)audioVolumeTimer.Stop();pendingVolume=null;localVolume=null;localVolumeId=null;volumeSerial++;audioDragging=false;}
        void QueueVolume(AudioDirection flow,string id,PanelVolumeSlider slider,int value,bool finish){
            if(stopping||page!=1||flow!=audioDirection||slider!=endpointVolume||!slider.Enabled||output==null||!output.IsCurrent(id))return;
            audioDragging=!finish;localVolume=value;localVolumeId=id;localVolumeDirection=flow;
            endpointValue.Text=value+"%";pendingVolume=new AudioAction{Direction=flow,Endpoint=id,Level=value,VolumeSerial=++volumeSerial};
            if(audioVolumeTimer==null){audioVolumeTimer=new Timer{Interval=55};audioVolumeTimer.Tick+=async delegate{
                if(pendingVolume==null||stopping||page!=1){audioVolumeTimer.Stop();return;}
                if(busy||volumeWriteActive)return;
                var action=pendingVolume;pendingVolume=null;volumeWriteActive=true;
                try{await UpdateAudio(action,false);}finally{
                    volumeWriteActive=false;
                    if(action.VolumeSerial==volumeSerial&&pendingVolume==null&&!audioDragging){localVolume=null;DisplayAudioLevel();}
                    if(pendingVolume==null)audioVolumeTimer.Stop();
                }
            };Disposed+=delegate{audioVolumeTimer.Dispose();};}
            audioVolumeTimer.Start();
        }
        void ResetAudioLevel() {
            CancelVolumeInput();
            endpointVolume=null; endpointValue=null; endpointMute=null; audioMeter=null; audioDragging=false;
        }
        void EnsureAudioMeter() {
            if(testMode || meterTimer!=null) return;
            meterTimer=new Timer {Interval=150};
            meterTimer.Tick+=async delegate {await UpdateAudioPeak();};
            meterTimer.Start();
            Disposed+=delegate {meterTimer.Dispose();};
        }
        async Task UpdateAudioPeak() {
            if(meterBusy || busy || stopping || page!=1 || !Visible || WindowState==FormWindowState.Minimized ||
                audioMeter==null || endpointLevel==null || endpointLevel.Muted) return;
            var s=output; var direction=audioDirection; int version=audioVersion;
            string id=s==null?null:s.Multimedia??s.Console;
            if(String.IsNullOrEmpty(id)) return;
            int peak=-1;
            meterBusy=true;
            try {
                peak=await Task.Run(delegate {
                    using(var audio=openAudio()) {
                        var c=audio as IAudioEndpointControls;
                        var level=c==null?null:c.ReadCurrentLevel(direction,id,true);
                        return level==null?-1:level.Peak;
                    }
                });
            } catch(COMException) {} catch(InvalidCastException) {} catch(InvalidOperationException) {}
            finally {meterBusy=false;}
            if(stopping || IsDisposed || !Visible || page!=1 || version!=audioVersion || audioMeter==null || audioMeter.IsDisposed) return;
            var active=output;
            if(active==null || !AudioSwitch.Equal(id,active.Multimedia??active.Console)) return;
            audioMeter.Add(peak);
            if(endpointLevel!=null && endpointLevel.Volume>=0 && endpointVolume!=null && !endpointVolume.IsDisposed &&
                    !audioDragging && !localVolume.HasValue && !endpointVolume.Focused) {
                int gap=endpointLevel.Volume-endpointVolume.Value;
                if(gap!=0) endpointVolume.Value+=Math.Abs(gap)<=2?gap:(int)Math.Round(gap*0.45);
            }
        }
        Task UpdateOutputs(string target,bool manual) {
            return UpdateAudio(target==null?null:new AudioAction {Direction=audioDirection,Default=target},manual);
        }
        async Task UpdateAudio(AudioAction action,bool manual) {
            if(stopping || page!=1 || action!=null && action.Direction!=audioDirection) return;
            if(busy) { if(action!=null) queuedAudioAction=action; return; }
            var direction=audioDirection;
            var previous=output;
            var currentId=previous==null?null:previous.Multimedia??previous.Console;
            bool scalar=action!=null && (action.Level.HasValue || action.Mute.HasValue);
            if(scalar && (String.IsNullOrEmpty(action.Endpoint) || !AudioSwitch.Equal(currentId,action.Endpoint))) {
                notice="默认音频设备已变更，未调整旧设备。"; message.Text=notice; return;
            }
            busy=true; switching=action!=null;
            if(manual) notice=null;
            if(switching) {if(action.VolumeSerial==0){notice="正在核对音频设备…"; message.Text=notice;}}
            EndpointLevel level=null;
            bool success=false;
            string failure=null;
            int version=audioVersion;
            try {
                var next=await Task.Run(delegate {
                    using(var audio=openAudio()) {
                        var controls=audio as IAudioEndpointControls;
                        if(controls==null && direction==AudioDirection.Recording) return null;
                        try {
                            if(scalar) success=AudioEndpointSwitch.ApplyCurrentLevel(controls,direction,action.Endpoint,action.Level,action.Mute);
                            else if(action!=null) success=controls!=null?AudioEndpointSwitch.Select(controls,direction,action.Default):AudioSwitch.Select(audio,action.Default);
                        } catch(COMException) {failure="Windows 未确认更改，请检查设备是否在线。";}
                        catch(InvalidCastException) {failure="Windows 不支持此接口，请打开系统声音设置。";}
                        catch(InvalidOperationException) {failure="设备已变更，未执行原操作。";}
                        var snapshot=direction==AudioDirection.Playback?audio.Read():controls.ReadEndpoints(direction);
                        if(snapshot!=null && controls!=null) {
                            try {level=controls.ReadCurrentLevel(direction,snapshot.Multimedia??snapshot.Console,false);}
                            catch(COMException) {} catch(InvalidCastException) {}
                        }
                        return snapshot;
                    }
                });
                if(stopping || IsDisposed || page!=1 || version!=audioVersion) return;
                output=next; endpointLevel=level;
                if(action!=null && (action.VolumeSerial==0||!success&&action.VolumeSerial==volumeSerial)) notice=failure??(success?(scalar?"已确认音频设置。":"已确认切换 Windows 默认设备。"):"未确认更改，请刷新重试。");
            } catch(COMException) {
                if(!stopping && !IsDisposed && page==1 && version==audioVersion) {
                    output=null; endpointLevel=null; notice="无法读取 Windows 音频设备，请刷新。";
                }
            } catch(InvalidCastException) {
                if(!stopping && !IsDisposed && page==1 && version==audioVersion) {
                    output=null; endpointLevel=null; notice="系统音频接口不可用，请在 Windows 声音设置中管理。";
                }
            } catch(InvalidOperationException) {
                if(!stopping && !IsDisposed && page==1 && version==audioVersion) {
                    output=null; endpointLevel=null; notice="音频设备状态已变更，请刷新。";
                }
            } finally {
                busy=false; switching=false;
                if(!stopping && !IsDisposed && page==1) RenderOutputs();
            }
            if(!stopping && !IsDisposed && page==1 && queuedAudioAction!=null) {
                var queued=queuedAudioAction; queuedAudioAction=null;
                await UpdateAudio(queued,true);
            }
        }
        async Task SetAudioDirection(AudioDirection direction) {
            if(direction==audioDirection || busy || page!=1) return;
            CancelVolumeInput();audioDirection=direction; output=null; endpointLevel=null; audioSignature=null; queuedAudioAction=null; audioVersion++;
            RenderOutputs(); await UpdateOutputs(null,true);
        }
        void DisplayAudioLevel() {
            if(endpointVolume==null || endpointVolume.IsDisposed) return;
            bool ready=endpointLevel!=null && endpointLevel.Volume>=0;
            endpointVolume.Enabled=ready;endpointVolume.UnknownLevel=!ready;endpointMute.Enabled=ready;
            bool local=ready&&localVolume.HasValue&&localVolumeDirection==audioDirection&&output!=null&&output.IsCurrent(localVolumeId); if(!local&&ready&&!audioDragging)endpointVolume.Value=endpointLevel.Volume;
            endpointValue.Text=local?localVolume.Value+"%":ready?endpointLevel.Volume+"%"+(endpointLevel.Muted?"  ·  已静音":""):"等待端点读数";
            endpointMute.Text=ready && endpointLevel.Muted?"取消静音":"静音";
            if(!ready || endpointLevel.Muted) audioMeter.ClearSignal();
        }
        static void PaintAudioChip(Graphics g,Control chip,Color paper,Color fill,int radius) {
            g.Clear(paper);g.SmoothingMode=SmoothingMode.AntiAlias;
            using(var shape=Round(new Rectangle(1,1,Math.Max(1,chip.Width-3),Math.Max(1,chip.Height-3)),radius))
            using(var brush=new SolidBrush(fill))g.FillPath(brush,shape);
        }
        // Keep native TrackBar keyboard, focus and pointer semantics;
        // its visual layer alone adopts the same calm rounded control style.
        sealed class PanelVolumeSlider : TrackBar {
            readonly ControlPanelWindow owner;
            internal Action<int,bool> VolumeInput;
            internal bool UnknownLevel {get;set;}
            internal bool Dragging {get;private set;}
            readonly Timer lensTimer=new Timer{Interval=15};
            readonly System.Diagnostics.Stopwatch lensClock=new System.Diagnostics.Stopwatch();
            float lensPress,lensFrom,lensTarget;
            Color accent {get{return owner.green;}}
            internal PanelVolumeSlider(ControlPanelWindow owner){
                this.owner=owner;
                SetStyle(ControlStyles.UserPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.AllPaintingInWmPaint|ControlStyles.ResizeRedraw,true);
                lensTimer.Tick+=delegate{TickLens();};
            }
            void AnimateLens(bool down){
                lensTarget=down?1:0;if(!owner.AppleMotionAllowed){lensPress=lensTarget;Invalidate();return;}
                lensFrom=lensPress;lensClock.Restart();lensTimer.Start();
            }
            void TickLens(){
                float t=Math.Min(1,(float)lensClock.Elapsed.TotalMilliseconds/(lensTarget>0?145:230));
                float e=t>=1?1:(float)(1-Math.Exp(-6.5*t)*Math.Cos(8*t));
                lensPress=Math.Max(0,Math.Min(1.08f,lensFrom+(lensTarget-lensFrom)*e));Invalidate();
                if(t>=1){lensPress=lensTarget;lensTimer.Stop();}
            }
            protected override void Dispose(bool disposing){if(disposing)lensTimer.Dispose();base.Dispose(disposing);}
            protected override void OnValueChanged(EventArgs e){base.OnValueChanged(e);Invalidate();}
            protected override void OnEnabledChanged(EventArgs e){base.OnEnabledChanged(e);Invalidate();}
            protected override void OnGotFocus(EventArgs e){base.OnGotFocus(e);Invalidate();}
            protected override void OnLostFocus(EventArgs e){base.OnLostFocus(e);Invalidate();}
            static GraphicsPath RoundOutline(RectangleF r,float d) {
              d=Math.Max(1,Math.Min(d,Math.Min(r.Width,r.Height)));
              var p=new GraphicsPath();p.AddArc(r.Left,r.Top,d,d,180,90);p.AddArc(r.Right-d,r.Top,d,d,270,90);
              p.AddArc(r.Right-d,r.Bottom-d,d,d,0,90);p.AddArc(r.Left,r.Bottom-d,d,d,90,90);p.CloseFigure();return p;
            }
            // Fixture and native gesture path share the position/elastic response.
            internal void PreviewDrag(float q,bool finish){if(Dragging==finish)AnimateLens(!finish);Dragging=!finish;DragAt((int)(GlassStart+(GlassEnd-GlassStart)*q),finish);}            RectangleF GlassRail {get{float m=Math.Max(2,Height*.09f);return new RectangleF(m,m,Math.Max(1,Width-2*m),Math.Max(1,Height-2*m));}}
            float KnobRadius {get{return GlassRail.Height*.38f;}}
            float GlassStart {get{return GlassRail.Left+KnobRadius+2;}}
            float GlassEnd {get{return Math.Max(GlassStart+1,GlassRail.Right-KnobRadius-2);}}
            void UserInput(int value,bool finish){
                value=Math.Max(Minimum,Math.Min(Maximum,value));
                bool changed=value!=Value;
                if(changed)Value=value;
                if((changed||finish)&&VolumeInput!=null)VolumeInput(value,finish);
            }
            void DragAt(int x,bool finish){
                float t=Math.Max(0,Math.Min(1,(x-GlassStart)/(GlassEnd-GlassStart)));
                UserInput(Minimum+(int)Math.Round(t*(Maximum-Minimum)),finish);
            }
            void EndDrag(){
                if(!Dragging)return;
                Dragging=false;AnimateLens(false);Invalidate();
                if(VolumeInput!=null)VolumeInput(Value,true);
            }
            // Native TrackBar's thumb region differs from the painted capsule.
            // Handle native pointer messages on precisely the same scale as our paint.
            protected override void WndProc(ref Message m){
                {
                    int x=(short)(m.LParam.ToInt64()&65535);
                    if(m.Msg==0x0201&&Enabled){if(!owner.testMode)Focus();Dragging=true;AnimateLens(true);Capture=true;DragAt(x,false);Invalidate();m.Result=IntPtr.Zero;return;}
                    if(m.Msg==0x020a&&Enabled){int delta=(short)((m.WParam.ToInt64()>>16)&65535);if(delta!=0)UserInput(Value+Math.Sign(delta)*Math.Max(1,Math.Abs(delta)/120)*Math.Max(1,SmallChange),true);m.Result=IntPtr.Zero;return;}
                    if(m.Msg==0x0200&&Dragging){DragAt(x,false);m.Result=IntPtr.Zero;return;}
                    if(m.Msg==0x0202&&Dragging){Dragging=false;AnimateLens(false);Capture=false;DragAt(x,true);Invalidate();m.Result=IntPtr.Zero;return;}
                    if(m.Msg==0x0215||m.Msg==0x001f)EndDrag();
                }
                base.WndProc(ref m);
            }
            protected override void OnMouseWheel(MouseEventArgs e){
                {if(Enabled)UserInput(Value+(e.Delta/120)*Math.Max(1,SmallChange),true);}

            }
            protected override void OnKeyDown(KeyEventArgs e){
                if(Enabled){
                    int v=Value;
                    switch(e.KeyCode){
                    case Keys.Left:case Keys.Down:v-=SmallChange;break;
                    case Keys.Right:case Keys.Up:v+=SmallChange;break;
                    case Keys.PageDown:v-=LargeChange;break;case Keys.PageUp:v+=LargeChange;break;
                    case Keys.Home:v=Minimum;break;case Keys.End:v=Maximum;break;
                    default:base.OnKeyDown(e);return;
                    }
                    UserInput(v,true);e.Handled=true;e.SuppressKeyPress=true;return;
                }
                base.OnKeyDown(e);
            }
            static Color Tint(Color a,Color b,float blend,int alpha){
                return Color.FromArgb(alpha,(int)Math.Round(a.R+(b.R-a.R)*blend),(int)Math.Round(a.G+(b.G-a.G)*blend),(int)Math.Round(a.B+(b.B-a.B)*blend));
            }
            void PaintGlass(Graphics g){
                if(Width<3||Height<3)return;
                bool gold=false;float t=(Value-Minimum)/(float)Math.Max(1,Maximum-Minimum);
                float cy=Height/2f,x=GlassStart+(GlassEnd-GlassStart)*t;
                float h=Math.Max(5,Height*.42f);var rail=new RectangleF(2.5f,cy-h/2,Math.Max(1,Width-5),h);
                float lineWidth=Math.Max(.65f,Height/40f);
                Color a=gold?Color.FromArgb(239,207,147):Tint(accent,Color.Black,accent.GetBrightness()>.57f?.18f:0f,255);
                // Capture the actual child backdrop and rail in one local bitmap. The moving
                // lens magnifies and refracts these pixels rather than painting an opaque thumb.
                using(var scene=new Bitmap(Width,Height,System.Drawing.Imaging.PixelFormat.Format32bppPArgb)){
                    using(var sg=Graphics.FromImage(scene)){
                        sg.Clear(Parent==null?SystemColors.Control:Parent.BackColor);
                        
                        sg.SmoothingMode=SmoothingMode.AntiAlias;
                        using(var railPath=RoundOutline(rail,rail.Height))
                        using(var baseFill=new LinearGradientBrush(rail,gold?Color.FromArgb(24,255,245,216):Color.FromArgb(26,105,126,142),gold?Color.FromArgb(8,255,230,193):Color.FromArgb(14,165,182,192),90f))
                        using(var outline=new Pen(gold?Color.FromArgb(100,219,185,126):Color.FromArgb(92,105,130,142),lineWidth))
                        using(var fill=new LinearGradientBrush(rail,Color.FromArgb(Enabled?gold?120:210:45,a),Color.FromArgb(Enabled?gold?64:160:24,a),90f)){
                            sg.FillPath(baseFill,railPath);
                            if(t>0&&!UnknownLevel){
                                var saved=sg.Save();sg.SetClip(railPath);
                                sg.FillRectangle(fill,rail.Left,rail.Top,Math.Max(0,x-rail.Left),rail.Height);
                                sg.Restore(saved);
                            }
                            sg.DrawPath(outline,railPath);
                            using(var gleam=new Pen(Color.FromArgb(gold?106:150,Color.White),lineWidth)){
                                gleam.StartCap=gleam.EndCap=LineCap.Round;
                                sg.DrawLine(gleam,rail.Left+h*.5f,rail.Top+.8f,rail.Right-h*.5f,rail.Top+.8f);
                            }
                        }
                    }
                    g.DrawImageUnscaled(scene,0,0);g.SmoothingMode=SmoothingMode.AntiAlias;if(UnknownLevel)return;
                    float r=KnobRadius,halfW=r*(1.23f+.20f*lensPress),halfH=r*(1-.055f*lensPress);
                    var lens=new RectangleF(x-halfW,cy-halfH,halfW*2,halfH*2);
                    float inset=Math.Max(.4f,Height/65f);
                    using(var shadowPath=RoundOutline(new RectangleF(lens.X+.15f,lens.Y+1.2f,lens.Width,lens.Height),lens.Height))
                    using(var shadow=new SolidBrush(Color.FromArgb(gold?43:27,Color.Black)))g.FillPath(shadow,shadowPath);
                    using(var shape=RoundOutline(lens,lens.Height)){
                        var save=g.Save();g.SetClip(shape,CombineMode.Intersect);
                        // Convex optical magnification: the center samples a tighter region; upper
                        // and lower bands shift slightly in opposite directions, revealing the rail
                        // crossing behind the transparent capsule with continuous native pixels.
                        float zoom=1.24f+.10f*lensPress;
                        g.InterpolationMode=InterpolationMode.HighQualityBilinear;
                        var src=new RectangleF(x-halfW/zoom+.45f,cy-halfH/zoom-.45f,2*halfW/zoom,2*halfH/zoom);
                        g.DrawImage(scene,lens,src,GraphicsUnit.Pixel);
                        // Thin reflective glass wash, never an opaque paint fill.
                        using(var sheen=new LinearGradientBrush(lens,Color.White,Color.White,90f)){
                            var shade=new ColorBlend(4){Positions=new[]{0f,.26f,.72f,1f},
                                Colors=new[]{Color.FromArgb(gold?105:154,Color.White),Color.FromArgb(gold?24:52,Color.White),Color.FromArgb(9,Color.White),Color.FromArgb(gold?69:116,Color.White)}};
                            sheen.InterpolationColors=shade;g.FillPath(sheen,shape);
                        }
                        if(gold)using(var tone=new SolidBrush(Color.FromArgb(22,255,218,160)))g.FillPath(tone,shape);
                        g.Restore(save);
                        using(var rim=new Pen(gold?Color.FromArgb(168,238,205,147):Color.FromArgb(135,77,108,123),lineWidth))g.DrawPath(rim,shape);
                        var inner=RectangleF.Inflate(lens,-inset,-inset);
                        using(var edge=RoundOutline(inner,inner.Height))
                        using(var highlight=new LinearGradientBrush(inner,Color.FromArgb(240,Color.White),Color.FromArgb(36,Color.White),90f))
                        using(var gloss=new Pen(highlight,Math.Max(.75f,lineWidth)))g.DrawPath(gloss,edge);
                        using(var sparkle=new Pen(Color.FromArgb(222,Color.White),Math.Max(.8f,Height/28f))){
                            sparkle.StartCap=sparkle.EndCap=LineCap.Round;
                            g.DrawLine(sparkle,lens.Left+halfH,lens.Top+1.3f,lens.Right-halfH,lens.Top+1.3f);
                        }
                    }
                }
            }
            protected override void OnPaint(PaintEventArgs e){PaintGlass(e.Graphics);}
        }        void AudioLevelCard(int y,OutputSnapshot s) {
            var card=Card(y,116);
            var direction=audioDirection;
            string id=s.Multimedia??s.Console;
            string name=appearance.Name(direction,s.Devices.FirstOrDefault(d=>s.IsCurrent(d.Id)));
            endpointValue=Label("等待读数",small,true);
            endpointMute=Button("静音",false);
            endpointVolume=new PanelVolumeSlider(this) {Minimum=0,Maximum=100,TickStyle=TickStyle.None,
                SmallChange=2,LargeChange=10,BackColor=surface,AccessibleName=direction==AudioDirection.Playback?"系统输出音量":"麦克风输入增益"};
            if(endpointLevel!=null && endpointLevel.Volume>=0) endpointVolume.Value=endpointLevel.Volume;
            var levelTitle=Label((direction==AudioDirection.Playback?"当前输出":"当前输入")+"  ·  "+name,bold);
            Place(card,levelTitle,20,10,310,26);
            endpointValue.Font=panelNumber;endpointValue.TextAlign=ContentAlignment.MiddleRight;Place(card,endpointValue,360,42,90,32); Place(card,endpointVolume,20,36,330,40);
            PlaceRight(card,endpointMute,36,98);
            audioMeter=new AudioSignalMeter(green,muted) {AccessibleName="端点有效音频峰值"};
            Place(card,audioMeter,20,80,268,24);
            Action resize=delegate {
                levelTitle.Width=Math.Max(1,card.Width-P(40));
                endpointVolume.Width=Math.Max(1,card.Width-P(240));endpointValue.Left=endpointVolume.Right+P(8);endpointValue.Width=P(86);
                audioMeter.Width=Math.Max(1,card.Width-P(40));
            };
            card.Resize+=delegate {resize();}; resize();
            var slider=endpointVolume;
            slider.VolumeInput+=(v,finish)=>QueueVolume(direction,id,slider,v,finish);
            endpointMute.Click+=async delegate {
                if(endpointLevel!=null) await UpdateAudio(new AudioAction {Direction=direction,Endpoint=id,Mute=!endpointLevel.Muted},true);
            };
            DisplayAudioLevel();
        }
        void RefreshAudioAppearance() {audioSignature=null; RenderOutputs();}
        void RenameEndpoint(AudioDirection flow,OutputDevice device) {
            using(var editor=new Form {Text="音频设备自定义名称",StartPosition=FormStartPosition.CenterParent,FormBorderStyle=FormBorderStyle.FixedDialog,
                MaximizeBox=false,MinimizeBox=false,ShowInTaskbar=false,BackColor=surface,ForeColor=ink,ClientSize=new Size(P(384),P(119))}) {
                var field=new TextBox {MaxLength=60,Text=appearance.Name(flow,device),Font=normal,BackColor=paper,ForeColor=ink};
                field.SetBounds(P(16),P(18),P(350),P(30)); editor.Controls.Add(field);
                var save=Button("保存",true); var reset=Button("恢复设备名",false);
                save.SetBounds(P(268),P(66),P(98),P(32)); reset.SetBounds(P(16),P(66),P(136),P(32));
                save.DialogResult=DialogResult.OK; reset.Click+=delegate {field.Text="";};
                editor.Controls.AddRange(new Control[]{save,reset}); editor.AcceptButton=save;
                if(editor.ShowDialog(this)==DialogResult.OK) {
                    if(!appearance.Set(flow,device.Id,field.Text)) notice="本地音频设置无法保存。";
                    RefreshAudioAppearance();
                }
            }
        }
        void ImportAudioPhoto(AudioDirection flow,OutputDevice item) {
            using(var pick=new OpenFileDialog {Filter="音频设备照片 (*.png;*.jpg;*.jpeg)|*.png;*.jpg;*.jpeg",CheckFileExists=true,Multiselect=false}) {
                if(pick.ShowDialog(this)==DialogResult.OK) {
                    if(!appearance.SetPhoto(flow,item.Id,pick.FileName)) notice="图片未导入，请选择 4 MiB 内的 PNG 或 JPG。";
                    RefreshAudioAppearance();
                }
            }
        }
        void AttachAudioContext(Panel card,AudioDirection flow,OutputDevice device,bool isDefault,bool hidden,params Control[] controls) {
            if(testMode) return;
            var menu=PanelMenu();
            var swap=menu.Items.Add("设为 Windows 默认"+(flow==AudioDirection.Playback?"输出":"输入"));
            swap.Enabled=!isDefault;
            swap.Click+=async delegate { await UpdateAudio(new AudioAction {Direction=flow,Default=device.Id},true); };
            menu.Items.Add("自定义名称",null,delegate {RenameEndpoint(flow,device);});
            menu.Items.Add("导入图片…",null,delegate {ImportAudioPhoto(flow,device);});
            menu.Items.Add("移除图片",null,delegate {appearance.SetPhoto(flow,device.Id,null); RefreshAudioAppearance();});
            menu.Items.Add(hidden?"恢复设备":"隐藏设备",null,delegate {
                if(!appearance.Set(flow,device.Id,hidden:!hidden)) notice="本地音频设置无法保存。";
                RefreshAudioAppearance();
            });
            card.ContextMenuStrip=menu;
            foreach(var child in controls) child.ContextMenuStrip=menu;
            card.Disposed+=delegate {if(menu.Visible)menu.Close(); DisposePanelMenuLater(menu);};
        }
        Panel audioModes;
        Button playMode,recordMode,audioHiddenToggle;
        void RenderOutputs() { PanelBatch(RenderOutputCards); }
        void RenderOutputCards() {
            message.Text=notice??"";
            var s=output;
            if(appearance==null) appearance=testMode?AudioEndpointAppearance.Empty():AudioEndpointAppearance.Load();
            string signature=((int)audioDirection)+":"+showHiddenAudio+":"+(s==null?"empty":s.Console+"\n"+s.Multimedia+"\n"+
                String.Join("\n",s.Devices.Select(d=>d.Id+"\t"+d.Name+"\t"+d.Headphones)));
            if(signature==audioSignature) {DisplayAudioLevel(); return;}
            audioSignature=signature;
            int scroll=Math.Max(0,-list.AutoScrollPosition.Y);
            list.AutoScrollPosition=Point.Empty;
            RemovePanelCardsExcept(audioModes);
            ResetAudioLevel(); EnsureAudioMeter();
            if(audioModes==null || audioModes.IsDisposed) {
                audioModes=Card(0,156);
                playMode=Button("播放输出",false);
                recordMode=Button("麦克风输入",false);
                Place(audioModes,playMode,12,8,124,36); Place(audioModes,recordMode,145,8,124,36);
                playMode.AccessibleName="播放输出"; recordMode.AccessibleName="麦克风输入";
                playMode.Click+=async delegate {await SetAudioDirection(AudioDirection.Playback);};
                recordMode.Click+=async delegate {await SetAudioDirection(AudioDirection.Recording);};
                audioHiddenToggle=Button("",false);
                PlaceRight(audioModes,audioHiddenToggle,51,128);
                var windowsSettings=Button("系统音频设置",false); Place(audioModes,windowsSettings,12,51,124,34);
                windowsSettings.Click+=delegate {Launch("ms-settings:sound",null);};
                audioHiddenToggle.Click+=delegate {showHiddenAudio=!showHiddenAudio; RefreshAudioAppearance();};
                AddAudioDesktopDisplay(audioModes,95);
            }
            bool playing=audioDirection==AudioDirection.Playback;
            playMode.Text=(playing?"✓  ":"")+"播放输出";
            recordMode.Text=(!playing?"✓  ":"")+"麦克风输入";
            StyleButton(playMode,playing,false); StyleButton(recordMode,!playing,false);
            int hiddenCount=s==null?0:s.Devices.Count(d=>appearance.IsHidden(audioDirection,d.Id) && !s.IsCurrent(d.Id));
            audioHiddenToggle.Visible=hiddenCount>0;
            audioHiddenToggle.Text=showHiddenAudio?"收起隐藏设备":"显示隐藏设备";            int y=169;
            if(s==null || s.Devices.Length==0) {
                CardText(Card(y,80),audioDirection==AudioDirection.Playback?"没有已连接的输出":"没有已连接的麦克风",
                    "连接设备后点右上角刷新。"); return;
            }

            foreach(var d in s.Devices.Where(d=>showHiddenAudio || !appearance.IsHidden(audioDirection,d.Id) || s.IsCurrent(d.Id))
                     .OrderByDescending(d=>s.IsCurrent(d.Id))) {
                var device=d;
                var flow=audioDirection;
                var card=Card(y,78); y+=88;
                var photo=testMode?null:appearance.Photo(flow,d.Id);
                var icon=new SmoothPanel {BackColor=card.BackColor};
                Place(card,icon,15,19,39,39);
                icon.Paint+=delegate(object sender,PaintEventArgs e) {
                    PaintAudioChip(e.Graphics,icon,card.BackColor,mint,P(10));
                    if(photo!=null) {
                        var state=e.Graphics.Save();
                        using(var shape=Round(new Rectangle(2,2,Math.Max(1,icon.Width-4),Math.Max(1,icon.Height-4)),P(9)))e.Graphics.SetClip(shape);
                        e.Graphics.DrawImage(photo,2,2,icon.Width-4,icon.Height-4);
                        e.Graphics.Restore(state);return;
                    }
                    if(flow!=AudioDirection.Recording) {IconLine(e.Graphics,d.Headphones?"headset":"speaker",P(8),P(8),P(23),green);return;}
                    e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;
                    using(var pen=new Pen(green,Math.Max(1,P(2)))) {
                        e.Graphics.DrawEllipse(pen,P(15),P(6),P(9),P(17));
                        e.Graphics.DrawArc(pen,P(12),P(13),P(15),P(14),0,180);
                        e.Graphics.DrawLine(pen,P(19),P(27),P(19),P(33));
                        e.Graphics.DrawLine(pen,P(15),P(33),P(23),P(33));
                    }
                };
                if(photo!=null) icon.Disposed+=delegate {photo.Dispose();};
                bool hidden=appearance.IsHidden(flow,d.Id);
                string label=appearance.Name(flow,d);
                Label name=Label(label,cardTitle), sub=Label(hidden?"已隐藏 · 可通过右键恢复":label!=d.Name?d.Name:
                    flow==AudioDirection.Recording?"Windows 输入设备":"Windows 输出设备",small,true);
                Place(card,name,66,10,260,33); Place(card,sub,67,42,190,23);
                bool active=s.IsCurrent(d.Id) && s.IsDefault(d.Id);
                if(active) card.BackColor=mint;
                Control action;
                if(active) {
                    var tag=Label(flow==AudioDirection.Recording?"✓  当前输入":"✓  当前输出",bold);
                    tag.ForeColor=green; tag.BackColor=mint; tag.TextAlign=ContentAlignment.MiddleCenter;
                    action=tag;
                } else {
                    var b=Button("切换",true);
                    b.AccessibleName=(flow==AudioDirection.Recording?"切换输入到 ":"切换输出到 ")+label;
                    b.Click+=async delegate {await UpdateAudio(new AudioAction {Direction=flow,Default=device.Id},true);};
                    action=b;
                }
                PlaceRight(card,action,22,105);
                Action fit=delegate {name.Width=sub.Width=Math.Max(P(92),action.Left-P(82));};
                card.Resize+=delegate {fit();}; fit();
                AttachAudioContext(card,flow,device,active,hidden,name,sub,icon);
            }
            if(s.Devices.Any(d=>s.IsCurrent(d.Id))) AudioLevelCard(y,s);
            list.AutoScrollPosition=new Point(0,scroll);
        }
    }

    internal sealed class AudioSignalMeter : Control {
        readonly int[] samples=new int[36];
        Color fg, muted;
        int silence;
        internal AudioSignalMeter(Color color,Color subdued) {
            fg=color; muted=subdued;
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                ControlStyles.SupportsTransparentBackColor,true);
            BackColor=Color.Transparent;
        }
        internal void UpdatePalette(Color color,Color subdued) { fg=color; muted=subdued; Invalidate(); }
        internal void Add(int measured) {
            if(measured<0) {ClearSignal();return;}
            Array.Copy(samples,1,samples,0,samples.Length-1);
            samples[samples.Length-1]=Math.Max(0,Math.Min(100,measured));
            if(measured>0) silence=0; else silence++;
            Invalidate();
        }
        internal void ClearSignal() {
            if(silence>=4) return;
            Array.Clear(samples,0,samples.Length); silence=4; Invalidate();
        }
        protected override void OnPaint(PaintEventArgs e) {
            base.OnPaint(e);
            if(silence>=4 || !samples.Any(v=>v>0)) {
                TextRenderer.DrawText(e.Graphics,"有有效音频时才显示峰值",Font,ClientRectangle,muted,
                    TextFormatFlags.Left|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis);
                return;
            }
            e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;
            float span=(float)Width/samples.Length;
            using(var stroke=new Pen(fg,Math.Max(1f,span*0.45f)) {StartCap=LineCap.Round,EndCap=LineCap.Round}) {
                for(int i=0;i<samples.Length;i++) {
                    if(samples[i]<=0) continue;
                    float bend=Math.Max(1,(Height-3)*samples[i]/200f);
                    float x=span*(i+0.5f);
                    e.Graphics.DrawLine(stroke,x,Height/2f-bend,x,Height/2f+bend);
                }
            }
        }
    }
}






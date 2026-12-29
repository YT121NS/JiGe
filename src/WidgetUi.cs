using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Timer=System.Windows.Forms.Timer;

namespace JiGe {
    internal sealed partial class Widget {
        WidgetUiPreferences ui;
        ControlPreferences controlPreferences;
        ControlPanelWindow controlPanel;
        readonly DesktopGlass desktopGlass=new DesktopGlass();
        readonly Timer uiTimer=new Timer { Interval=850 };
        readonly Timer gameWatch=new Timer { Interval=230 };
        readonly Timer glassWatch=new Timer { Interval=75 };
        readonly WidgetFrameClock uiFrames=new WidgetFrameClock();
        readonly Stopwatch tapMotion=new Stopwatch(), powerClock=Stopwatch.StartNew();
        readonly WidgetPowerBook powerTracks=new WidgetPowerBook();
        readonly WidgetTilt luxuryTilt=new WidgetTilt();
        readonly WidgetHoverMotion visualHover=new WidgetHoverMotion();
        WidgetTiltFrame sampledLuxuryFrame;
        WidgetTiltProjection presentedProjection;
        DateTime resumeReadFloor=DateTime.MinValue;
        readonly Dictionary<string,Image> uiIcons=new Dictionary<string,Image>();
        readonly HashSet<int> uiHotKeys=new HashSet<int>();
        UiNotificationCenter uiNotifications;
        UiNotificationOptions notificationOptions;
        DateTime notificationOptionsTime;
        WidgetUiLayout activeLayout;
        DateTime uiSettingsTime,controlSettingsTime,feedbackUntil,lastSnapshotAt;
        int uiPage,uiPages=1;
        int requestedPageDirection,animationPageDirection;
        DateTime hotkeysRevision;
        bool gameActive,forceGame,dragMoved,gameConcealed,gameLayoutPending;
        bool GameVisualSuspended {get{return ui!=null && WidgetInteraction.HideForGame(gameActive,ui.AutoHideGame);}}

        string feedback,tappedTile;
        float tapProgress;
        ToolStripMenuItem uiCardInfo,uiFocusItem,mouseThroughItem;
        float tapScale=1,tapAngle;
        [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr hwnd,int id,uint modifiers,uint key);
        [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr hwnd,int id);
        [DllImport("user32.dll",EntryPoint="GetWindowLongW")] static extern int UiWindowStyle(IntPtr hwnd,int index);
        [DllImport("user32.dll",EntryPoint="SetWindowLongW")] static extern int UiSetWindowStyle(IntPtr hwnd,int index,int value);

        void WireWidgetUi() {
            uiTimer.Tick+=delegate { TickWidgetUi(); };
            uiFrames.Bind(this);uiFrames.Tick+=delegate { PaintUiEffects(); };
            glassWatch.Tick+=delegate {if(!WantsGlassCapture){glassWatch.Stop();return;}if(initialized)RefreshDesktopGlassFrame(DateTime.UtcNow);};
            uiCardInfo=Add("",null);
            menu.Items.Remove(uiCardInfo); menu.Items.Insert(1,uiCardInfo);
            uiFocusItem=Add("游戏模式",delegate { ForceGameMode(); });
            mouseThroughItem=Add(WidgetInteraction.CursorAction(ui.WindowClickThrough),delegate {
                var live=WidgetUiPreferences.Load();
                live.WindowClickThrough=!live.WindowClickThrough;
                if(!live.Save()){SetUiFeedback("设置未能保存");return;}
                LoadWidgetUi(true);
            });
            MouseWheel+=delegate(object sender,MouseEventArgs e) {
                if(ui.WindowClickThrough || !ClientRectangle.Contains(PointToClient(Cursor.Position)) || e.Delta==0)return;
                if((ModifierKeys&Keys.Control)!=0){if(WidgetInteraction.HasFocus(Handle))SetWidgetScale(Math.Max(50,Math.Min(200,ui.Scale+Math.Sign(e.Delta)*5)));return;}
                else PageBy(e.Delta>0?-1:1);
            };
            WireWidgetOrder();
            MouseDown+=delegate(object sender,MouseEventArgs e) {
                dragMoved=false;
                if(e.Button==MouseButtons.Left || e.Button==MouseButtons.Right)RaiseWidgetFromUser(true);
                if(!ui.WindowClickThrough && uiPages>1 && e.Button==MouseButtons.Left)
                    WidgetInteraction.FocusFromClick(Handle);
            };
            MouseMove+=delegate { if(dragging && (Math.Abs(Cursor.Position.X-dragStart.X)>4 || Math.Abs(Cursor.Position.Y-dragStart.Y)>4)) dragMoved=true; };
            // One click entry: capture the displayed device on down. Widget.MouseUp
            // dispatches after releasing drag/dock capture; never re-hit-test after a morph.
            MouseDown+=delegate(object sender,MouseEventArgs e) {CaptureMiniPress(e);};
        }
        void StartWidgetUi() {
            ReloadNotificationOptions();
            uiNotifications=new UiNotificationCenter(()=>UiWorkingArea(),NoticeVisual,null,NoticePosition);
            SetUiStyles();
            RegisterWidgetHotkeys();
            ReadSystemMotion();
            WidgetUiPreferences.Changed+=OnLocalAppearanceChanged;
            gameWatch.Tick+=delegate {if(!closing && initialized){CheckGameMode();}};
            gameWatch.Start();uiTimer.Start();
        }
        void RegisterWidgetHotkeys() {
            foreach(int id in uiHotKeys)UnregisterHotKey(Handle,id);
            uiHotKeys.Clear();
            hotkeysRevision=WidgetHotkeyPreferences.Revision();
            var values=WidgetHotkeyPreferences.Load();
            bool failed=false;
            for(int i=0;i<values.KeysForAction.Length;i++) {
                Keys key=values.KeysForAction[i];
                if(key==Keys.None)continue;
                if(RegisterHotKey(Handle,81+i,WidgetHotkeyPreferences.Modifiers(key),(uint)(key&Keys.KeyCode)))uiHotKeys.Add(81+i);
                else failed=true;
            }
            if(failed)SetUiFeedback("有快捷键被系统或其他程序占用");
        }
        void HandleUiHotKey(int id) {
            if(gameActive && (id==82 || id==83 || id==85 || id==86))return;
            if(id==81) ToggleVisibility();
            if(id==82) OpenControlPanel();
            if(id==83) ShowQuickCenter();
            if(id==84) QueueRefresh();
            if(id==85 && !gameActive) {OpenControlPanel(); if(controlPanel!=null)controlPanel.ShowAudioPage();}
            if(id==86 && !gameActive) OpenDpi();
            if(id==87) {
                var note=UiNotificationOptions.Load(); note.DoNotDisturb=!note.DoNotDisturb;
                if(note.Save())SetUiFeedback(note.DoNotDisturb?"已开启勿扰":"已关闭勿扰");
            }
            if(id==88) ForceGameMode();
        }
        void StopWidgetUi() {
            WidgetUiPreferences.Changed-=OnLocalAppearanceChanged;
            gameWatch.Dispose(); glassWatch.Dispose(); StopDockV2(); uiTimer.Dispose(); uiFrames.Dispose(); gardenPresentBuffer.Dispose(); desktopGlass.Dispose(); CloseQuickCenter();
            powerTracks.Clear();luxuryTilt.Reset();visualHover.Close();glassTracker.Reset();ClearVisualProjection();
            if(IsHandleCreated) foreach(int id in uiHotKeys) UnregisterHotKey(Handle,id);
            if(controlPanel!=null && !controlPanel.IsDisposed) controlPanel.Dispose();
            if(uiNotifications!=null) uiNotifications.Dispose();
            DisposeUiIcons();
            if(lastSnapshotAt!=DateTime.MinValue) WidgetUiSnapshot.Write(new WidgetUiDevice[0]);
        }
        void OnLocalAppearanceChanged() {
            if(closing || IsDisposed || !IsHandleCreated) return;
            BeginInvoke(new Action(delegate {
                if(!closing && WidgetUiPreferences.Updated()!=uiSettingsTime) LoadWidgetUi(true);
            }));
        }
        void LoadWidgetUi(bool refreshLayout) {
#if JIGE_VISUAL_PREVIEW
            if(VisualPreviewFlag){LoadVisualPreviewPreferences();return;}
#endif
            var previous=ui;
            int oldMonitor=ui==null?0:ui.Monitor,oldAnchor=ui==null?0:ui.Anchor;
            var priorControlTime=controlSettingsTime;
            ui=WidgetUiPreferences.Load();uiFrames.HighResolution=ui.LayoutTheme==14;uiFrames.Interval=ui.WidgetTheme==13?33:16;
            uiSettingsTime=WidgetUiPreferences.Updated();
            if(uiSettingsTime==DateTime.MinValue) { ui.Scale=settings.Scale; ui.Opacity=settings.Opacity; }
            controlPreferences=ControlPreferences.Load();
            controlSettingsTime=ControlPreferences.LastWriteUtc;
            // Hover styling remains, but all details now use the click-open mini panel.
            bool themeChanged=previous==null || previous.WidgetTheme!=ui.WidgetTheme || previous.SkinToken!=ui.SkinToken;
            if(themeChanged){GardenStop();GardenDockNative.Release();gardenPresentBuffer.Dispose();}
            if(themeChanged || !LuxuryTiltEnabled){luxuryTilt.Reset();ClearVisualProjection();}
            if(themeChanged || !GlassMotionEnabled){glassTracker.Reset();gemSparkTracker.Reset();}
            if(themeChanged || ui.WindowClickThrough){hovered=null;visualHover.Close();}
            else if(!MotionAllowed)visualHover.SetTarget(hovered,powerClock.Elapsed.TotalSeconds,false);
            SyncPowerFrames();
            if(refreshLayout) {
                bool controlChanged=priorControlTime!=controlSettingsTime;
                if(controlChanged) {
                    foreach(var tile in tiles.Concat(leaving).Concat(fromTiles.Values)) tile.Picture=null;
                    DisposeUiIcons();
                }
                SetUiStyles();
                if(ui.Monitor!=oldMonitor || ui.Anchor!=oldAnchor) { ResetPosition(); SaveSettings(); }
                if(controlChanged || themeChanged || previous.Scale!=ui.Scale || previous.PageSize!=ui.PageSize ||
                    previous.Layout!=ui.Layout || previous.Dense!=ui.Dense || previous.ItemGap!=ui.ItemGap ||
                    previous.ShowPercent!=ui.ShowPercent || previous.SortMode!=ui.SortMode ||
                    previous.Monitor!=ui.Monitor || previous.Anchor!=ui.Anchor) ChangeLayout();
                else {
                    // No hover tooltip.
                    UpdateWidgetVisibility();
                    Render();
                }
            }
        }
        void SetUiStyles() {
            if(!IsHandleCreated) return;
            int style=UiWindowStyle(Handle,-20), desired=ui.WindowClickThrough?style|0x20:style&~0x20;
            if(desired!=style) UiSetWindowStyle(Handle,-20,desired);
            ApplyWidgetLayer();
        }
        bool RaiseWidgetFromUser(bool fromPointer) {
            if(ui==null || gameActive || (fromPointer&&ui.WindowClickThrough) || (menu!=null&&menu.Visible))return false;
            ApplyWidgetLayer();
            return WidgetInteraction.RaiseForUser(this,gameActive,ui.WindowClickThrough,fromPointer);
        }
        void ApplyWidgetLayer() {
            if(!IsHandleCreated || ui==null)return;
            bool pocket=ui.EdgeAutoHide && dockSide!=DockSide.None && (dockLift || dockCollapsed || dockMotion.Q>0);
            bool top=WidgetInteraction.ShouldTop(ui.AlwaysOnTop,pocket,gameActive,ui.AutoHideGame);
            var foreground=IntPtr.Zero;
            // Never raise above our own menu or a window on another display.
            if(top && Visible && !(menu!=null && menu.Visible)) foreground=ForegroundCoveringWidget();
            WidgetInteraction.EnsureTopLayer(this,top,foreground);
        }
        IntPtr ForegroundCoveringWidget() {
            var h=WidgetInteraction.ForegroundWindow();
            Rectangle target=dockFrame.IsEmpty?Bounds:dockFrame;
            return GameModeDetector.WindowOverlaps(h,target)?h:IntPtr.Zero;
        }
        bool WantsGlassCapture { get { return ui!=null&&ui.LayoutTheme!=14&&Visible&&!closing&&!gameActive&&!SystemInformation.HighContrast&&
            (ThemeCatalog.Adaptive(ui.WidgetTheme)||(ui.WidgetTheme==0&&ui.BlurStrength>0)); }}
        Func<string,Color> DeviceGlassInk {get{return ThemeCatalog.Adaptive(ui.WidgetTheme)&&!SystemInformation.HighContrast?(Func<string,Color>)desktopGlass.DeviceForeground:null;}}
        void SyncGlassWatch(){
            if(WantsGlassCapture){if(!glassWatch.Enabled)glassWatch.Start();}
            else if(glassWatch.Enabled)glassWatch.Stop();
        }
        GlassInkZone[] BackgroundZones(){
            if(!ThemeCatalog.Adaptive(ui.WidgetTheme))return new GlassInkZone[0];
            if(dockCollapsed&&!dockHitFrame.IsEmpty&&dockHitTargets.Length>0){
                float w=dockHitFrame.Width/dockHitZoom,h=dockHitFrame.Height/dockHitZoom;
                return dockHitTargets.Select(t=>GlassInkZone.Around(t.Id,t.Center.X,t.Center.Y,ui.EffectiveDockStyle==3?38:17,17,17,w,h)).ToArray();
            }
            return tiles.Where(t=>t.Alpha>.25f).Select(t=>GlassInkZone.Around(t.Device.Id,t.X,t.Y+66,27*Math.Max(.8f,t.Size),
                32,ui.ShowPercent?46:26,width,height)).ToArray();
        }
        bool RefreshDesktopGlass(DateTime now) {
            // Keep the last valid glass sample through a morph, never clear it mid-frame.
            if(gameActive || dockMotion.Running || DedicatedPanelActive || motion.IsRunning)return false;
            var rect=dockCollapsed && !dockFrame.IsEmpty?dockFrame:Bounds;
            bool enabled=WantsGlassCapture;
            desktopGlass.SetZones(BackgroundZones(),enabled&&ThemeCatalog.Adaptive(ui.WidgetTheme));
            
            return desktopGlass.Refresh(rect,enabled,now,ui.BlurStrength,ui.WidgetTheme==3 || ui.WidgetTheme==WidgetUiPreferences.ClearGlassTheme,ThemeCatalog.Adaptive(ui.WidgetTheme)||(!dragging && !tapMotion.IsRunning),MotionAllowed);
        }
        void RefreshSettledGlass() {
            // Never schedule any extra game-mode, hidden or minimized capture.
            if(!WantsGlassCapture||!(ui.WidgetTheme==3||ui.WidgetTheme==5)||dockMotion.Running||motion.IsRunning)return;
            desktopGlass.RequestFreshSample();
            RefreshDesktopGlassFrame(DateTime.UtcNow);
        }
        void RefreshDesktopGlassFrame(DateTime now) {
            if(RefreshDesktopGlass(now) && Visible) {
                if(desktopGlass.ContrastAnimating && MotionAllowed)uiFrames.Start();
                else if(!motion.IsRunning && !uiFrames.Enabled)Render();
            }
        }
        void SetWidgetScale(int value) { ui.Scale=value; CommitWidgetUi(); }
        void CommitWidgetUi() {
#if JIGE_VISUAL_PREVIEW
            if(VisualPreviewFlag){ChangeLayout();Render();return;}
#endif
            if(!ui.Save()) { SetUiFeedback("设置未能保存"); return; }
            LoadWidgetUi(true);
        }
        void ReloadNotificationOptions() {
            DateTime stamp=UiNotificationOptions.Updated();
            if(notificationOptions!=null && stamp==notificationOptionsTime) return;
            notificationOptions=UiNotificationOptions.Load();
            notificationOptionsTime=stamp;
        }
        void TickWidgetUi() {
#if JIGE_VISUAL_PREVIEW
            if(VisualPreviewFlag){TickVisualPreview();return;}
#endif
            if(closing) return;
            if(WidgetHotkeyPreferences.Revision()!=hotkeysRevision)RegisterWidgetHotkeys();
            if(WidgetUiPreferences.Updated()!=uiSettingsTime || ControlPreferences.LastWriteUtc!=controlSettingsTime)
                LoadWidgetUi(true);
            var now=DateTime.UtcNow;
            RefreshRainyWiredDisplay(lastScan,now);
            TickRainyWireless(now);
            if(GameVisualSuspended) { if(feedback!=null && now>=feedbackUntil)feedback=null; PublishUiSnapshot(now,false); return; }
            if(!dockTimer.Enabled)TickDock();
            RefreshDesktopGlassFrame(now);
            if(feedback!=null && now>=feedbackUntil) { feedback=null; Render(); }
            if(Visible && (PowerNeedsFrame() || luxuryTilt.NeedsFrame || HoverNeedsFrame() || glassTracker.NeedsFrame || gemSparkTracker.NeedsFrame))uiFrames.Start();
            UpdateTraySummary();
            PublishUiSnapshot(now,false);
        }
        void ForceGameMode() { forceGame=!forceGame; CheckGameMode(); }
        void CheckGameMode() {
            ReloadNotificationOptions();
            bool next=forceGame || GameModeDetector.IsGameForeground(Handle,notificationOptions.GameProcesses,notificationOptions.AutoGame);
            if(uiNotifications!=null) uiNotifications.UpdateMode(DateTime.UtcNow,notificationOptions,next);
            ApplyGameModeState(next);
        }
        void ApplyGameModeState(bool next) {
            if(controlPanel!=null&&!controlPanel.IsDisposed)controlPanel.SetGameBackgroundPause(next && (!controlPanel.Visible || controlPanel.WindowState==FormWindowState.Minimized || (!controlPanel.ContainsFocus && GameModeDetector.WindowFullyCovers(WidgetInteraction.ForegroundWindow(),controlPanel.Bounds))));
            if(gameActive==next) {if(Visible)ApplyWidgetLayer();return;}
            gameActive=next;
            if(gameActive) { CloseQuickCenter(); menu.Close(); tapMotion.Reset(); luxuryTilt.Reset(); visualHover.Close(); hovered=null; glassTracker.Reset(); ClearVisualProjection();tapScale=1; tapAngle=0; uiFrames.Stop(); glassWatch.Stop(); desktopGlass.Attach(Handle,false);  }
            SyncPowerFrames();
            UpdateWidgetVisibility(); Render();
        }
        [DllImport("user32.dll")] static extern bool SystemParametersInfo(uint action,uint u,out int value,uint options);
        bool systemMotion=true;
        void ReadSystemMotion() {
            int enabled;
            systemMotion=!SystemParametersInfo(0x1042,0,out enabled,0) || enabled!=0;
        }
        bool MotionAllowed { get { return ui.Motion>0 && !gameActive && systemMotion && SystemInformation.IsMenuAnimationEnabled && !SystemInformation.HighContrast; } }
        void UpdateWidgetVisibility() {
            if(closing || !initialized) return;
            bool hideForGame=WidgetInteraction.HideForGame(gameActive,ui.AutoHideGame);
            if(hideForGame && !gameConcealed) {
                gameConcealed=true;
                SuspendConcealedGameVisuals();
                dragMoved=dragging=dockPressed=false;
                sortDragging=null;
                if(Capture)Capture=false;
                if(Visible)Hide();
                ResetDockDraw();
            } else if(!hideForGame && gameConcealed) {gameConcealed=false;if(gameLayoutPending){gameLayoutPending=false;ChangeLayout();return;}}
            ApplyWidgetLayer();
            if(userHidden || hideForGame || (tiles.Count==0 && receivedSample && !motion.IsRunning)) {
                if(Visible) {
                    hovered=null;visualHover.Close();glassTracker.Reset();luxuryTilt.Reset();ClearVisualProjection();
                    Hide();
                }
            } else if(!Visible) {Show();SyncPowerFrames();}
        }
        void SuspendConcealedGameVisuals() {
            // Settle from current telemetry once on return; do not recreate
            // thumbnails or animate a layout that cannot be seen.
            if(motion.IsRunning||animation.Enabled||(layoutPump!=null&&layoutPump.Active))gameLayoutPending=true;
            motion.Stop();animation.Stop();if(layoutPump!=null)layoutPump.Stop();uiFrames.Stop();glassWatch.Stop();
            desktopGlass.Attach(Handle,false);
        }
        void PaintUiEffects() {
            if(!MotionAllowed || closing || !Visible) {
                GardenStop();
                tapMotion.Reset(); luxuryTilt.Reset();glassTracker.Reset();gemSparkTracker.Reset();ClearVisualProjection();tapScale=1;tapAngle=0;tapProgress=0;tappedTile=null;
                visualHover.SetTarget(!closing && Visible && !gameActive && !ui.WindowClickThrough?hovered:null,powerClock.Elapsed.TotalSeconds,false);
                uiFrames.Stop();SyncPowerFrames();
                if(Visible && !closing && !motion.IsRunning && !dockMotion.Running)Render();
                return;
            }
            float t=(float)(tapMotion.Elapsed.TotalMilliseconds/440);
            tapScale=1; tapAngle=0; tapProgress=0;
            if(tapMotion.IsRunning && t<1) {
                tapProgress=t;
                double wave=Math.Sin(t*Math.PI*2)*(1-t);
                tapScale=1f+(float)wave*0.010f;
            } else {tapMotion.Reset(); tappedTile=null;}
            if(!LuxuryTiltEnabled){luxuryTilt.Reset();ClearVisualProjection();}
            else luxuryTilt.Advance(powerClock.Elapsed.TotalSeconds);
            if(!GlassMotionEnabled){glassTracker.Reset();gemSparkTracker.Reset();}
            // The dedicated panel may suppress the main renderer. Expire the
            // short one-shot even then so the UI timer never spins on a hidden glint.
            if(DedicatedPanelActive)gemSparkTracker.Reset();
            else gemSparkTracker.Frame(powerClock.Elapsed.TotalSeconds);
            // Layout and dock pump already present animation frames, never submit the same frame twice.
            if(!motion.IsRunning && !dockMotion.Running) {RefreshDesktopGlass(DateTime.UtcNow);Render();}
            if(!tapMotion.IsRunning && !PowerNeedsFrame() && !luxuryTilt.NeedsFrame &&
                !GardenNeedsFrame && !HoverNeedsFrame() && !glassTracker.NeedsFrame && !gemSparkTracker.NeedsFrame && !desktopGlass.ContrastAnimating && !(ui.WidgetTheme==13&&Visible&&!DedicatedPanelActive&&dockMotion.Q<.01f))uiFrames.Stop();
        }
        bool ChargeMotionEnabled {get{return ui!=null && ui.ChargeEffect && ui.Motion>=1 && MotionAllowed;}}
        bool LuxuryTiltEnabled {get{return ui!=null && ui.Motion>=2 && MotionAllowed &&
            WidgetTilt.Supports(ui.WidgetTheme) && !ui.WindowClickThrough && !settings.Locked;}}
        bool PowerNeedsFrame() {
            if(!ChargeMotionEnabled || !Visible)return false;
            double now=powerClock.Elapsed.TotalSeconds;
            // A dock morph has its own render pump. In the settled capsule,
            // only rings actually on display require repeating charge animation.
            if(dockMotion.Running)return false;
            if(dockMotion.Q>.99f) {
                if(ui.EffectiveDockStyle==0||DockV2.Special(ui.EffectiveDockStyle,ui.LayoutTheme))return false;
                var chosen=DockV2.Select(DockPool(),ui.EffectiveDockStyle,ui.DockCount,
                    ui.EffectiveDockStyle==3?new[]{ui.DockFocus}:ui.DockPins,dockDCurrent==null?null:dockDCurrent.Id);
                return ui.EffectiveDockStyle==2?
                    chosen.Any(d=>powerTracks.NeedsTransition(d.Id,now,true)):
                    chosen.Any(d=>powerTracks.NeedsFrame(d.Id,now,true));
            }
            return tiles.Any(t=>powerTracks.NeedsFrame(t.Device.Id,now,true));
        }
        void SyncPowerFrames() {
            powerTracks.Observe(devices.Where(d=>d.LastRead>=resumeReadFloor),powerClock.Elapsed.TotalSeconds,ChargeMotionEnabled && Visible);
            if(Visible && (PowerNeedsFrame()||(ui.WidgetTheme==13&&MotionAllowed&&!DedicatedPanelActive&&dockMotion.Q<.01f)))uiFrames.Start();
        }
        internal WidgetPowerFrame DevicePowerFrame(WidgetDevice device) {
            return DevicePowerFrame(device,powerClock.Elapsed.TotalSeconds);
        }
        WidgetPowerFrame DevicePowerFrame(WidgetDevice device,double now) {
            if(device==null || !device.Visible || device.LastRead<resumeReadFloor)return WidgetPowerTrack.StaticFrame(null,0);
            return powerTracks.Frame(device.Id,device.Last,device.Failures,now,ChargeMotionEnabled && Visible);
        }
        void ApplyPowerFrames() {
            double now=powerClock.Elapsed.TotalSeconds;
            foreach(var tile in tiles.Concat(leaving)) {
                tile.PowerFrame=DevicePowerFrame(tile.Device,now);
                tile.HoverAmount=visualHover.Amount(tile.Device.Id,now);
            }
            if((PowerNeedsFrame() || HoverNeedsFrame()) && !uiFrames.Enabled)uiFrames.Start();
        }
        void UpdateHoverTarget(string id) {
            bool allowed=Visible && MotionAllowed && !ui.WindowClickThrough && dockMotion.Q==0 && !dockMotion.Running;
            visualHover.SetTarget(id,powerClock.Elapsed.TotalSeconds,allowed);
            if(allowed && HoverNeedsFrame())uiFrames.Start();
        }
        bool HoverNeedsFrame() {
            return Visible && MotionAllowed && dockMotion.Q==0 && !dockMotion.Running &&
                visualHover.NeedsFrame(powerClock.Elapsed.TotalSeconds);
        }
        void ResetVisualMotionAfterResume() {
            // The normal resume refresh remains the only hardware action.
            // Do not replay pre-sleep charge/hover/transitions as fresh events.
            resumeReadFloor=DateTime.UtcNow;
            powerTracks.Clear();luxuryTilt.Reset();visualHover.Close();glassTracker.Reset();ClearVisualProjection();
            hovered=null;tapMotion.Reset();tapScale=1;tapAngle=0;tapProgress=0;tappedTile=null;uiFrames.Stop();
            if(Visible && !closing && !motion.IsRunning && !dockMotion.Running)Render();
        }
        void CaptureVisualProjection() {
            presentedProjection=sampledLuxuryFrame.Active?WidgetTilt.LastProjection:default(WidgetTiltProjection);
        }
        void ClearVisualProjection(){presentedProjection=default(WidgetTiltProjection);sampledLuxuryFrame=default(WidgetTiltFrame);}
        PointF VisualClientPoint(Point client) {
            PointF p=new PointF(client.X,client.Y);
            if(presentedProjection.Active && presentedProjection.Width==ClientSize.Width && presentedProjection.Height==ClientSize.Height &&
                !presentedProjection.TryInverse(client.X,client.Y,out p))return new PointF(-100000,-100000);
            return new PointF(p.X/Zoom,p.Y/Zoom);
        }
        WidgetTile VisualTileHit(Point client) {
            var point=VisualClientPoint(client);
            return tiles.FirstOrDefault(t=>t.Alpha>.15f && t.Hit(point.X,point.Y));
        }
        void BeginLuxuryTilt(MouseEventArgs e) {
            if(LuxuryTiltEnabled && e.Button==MouseButtons.Left && dockMotion.Q<.1f && !dockMotion.Running)
                luxuryTilt.Begin(powerClock.Elapsed.TotalSeconds);
        }
        void UpdateLuxuryTilt(Point pointer) {
            if(!LuxuryTiltEnabled || !luxuryTilt.IsInteracting)return;
            luxuryTilt.Drag(pointer.X-dragStart.X,pointer.Y-dragStart.Y,dpi,powerClock.Elapsed.TotalSeconds);
            uiFrames.Start();
        }
        void ReleaseLuxuryTilt() {
            if(!luxuryTilt.IsInteracting)return;
            if(!LuxuryTiltEnabled || !Visible)luxuryTilt.Reset();
            else {
                luxuryTilt.Release(powerClock.Elapsed.TotalSeconds);
                if(luxuryTilt.NeedsFrame)uiFrames.Start();
            }
        }
        WidgetTiltFrame LuxuryTiltFrame() {
            if(!LuxuryTiltEnabled || dockMotion.Q>0 || dockMotion.Running) {
                luxuryTilt.Reset();ClearVisualProjection();return default(WidgetTiltFrame);
            }
            sampledLuxuryFrame=luxuryTilt.Advance(powerClock.Elapsed.TotalSeconds);
            return sampledLuxuryFrame;
        }
        void SetUiFeedback(string value) {
            if(gameActive) return;
            feedback=value; feedbackUntil=DateTime.UtcNow.AddMilliseconds(1500); Render();
        }
        Rectangle UiWorkingArea() {
            var screens=Screen.AllScreens;
            if(ui!=null && ui.Monitor>0 && ui.Monitor<=screens.Length) return screens[ui.Monitor-1].WorkingArea;
            return ui!=null && ui.Monitor==0 && initialized && (anchorX!=0 || anchorY!=0)?
                Screen.FromPoint(new Point(anchorX,anchorY)).WorkingArea:Screen.PrimaryScreen.WorkingArea;
        }
        Point SnapUiPoint(Point pos,Rectangle work) {
            int x=pos.X,y=pos.Y;
            int right=work.Right-Pixels(width)-12,bottom=work.Bottom-Pixels(height)-12;
            int middle=work.Left+(work.Width-Pixels(width))/2;
            int centerY=work.Top+(work.Height-Pixels(height))/2;
            if(Math.Abs(x-(work.Left+12))<22) x=work.Left+12;
            else if(Math.Abs(x-right)<22) x=right;
            else if(Math.Abs(x-middle)<18) x=middle;
            if(Math.Abs(y-(work.Top+12))<22) y=work.Top+12;
            else if(Math.Abs(y-bottom)<22) y=bottom;
            else if(Math.Abs(y-centerY)<18) y=centerY;
            return new Point(x,y);
        }
        void PageBy(int delta) {
            if(uiPages<2) return;
            requestedPageDirection=Math.Sign(delta);
            uiPage=(uiPage+delta+uiPages)%uiPages;
            ChangeLayout();
        }
        internal static List<WidgetDevice> DesktopManagedSelection(IEnumerable<WidgetDevice> ordered) {return ordered.Take(WidgetUiLayout.MaxManagedDevices).ToList();}
        List<WidgetDevice> OrderedTiles(){return DesktopManagedSelection(OrderedTileCandidates());}
        List<WidgetDevice> OrderedTileCandidates() {
            var found=devices.Concat(AudioWidgetDevices()).Where(d=>d.Visible && (d.IsAudio?controlPreferences.AudioWidgetShown:!controlPreferences.Hidden(d.Id)));
            return SortTileCandidates(found,Order,settings.KeyboardFirst,ui.SortMode,UiName);
        }
        // Explicit sort modes order the entire visible list, not each device type
        // independently. Legacy pin/type/manual priorities apply only to default.
        internal static List<WidgetDevice> SortTileCandidates(IEnumerable<WidgetDevice> found,WidgetOrder order,bool keyboardFirst,int mode,Func<WidgetDevice,string> name) {
            Func<WidgetDevice,bool> reliable=d=>!d.IsAudio&&!d.Pending&&!d.Cached&&d.Failures==0&&WidgetDevice.HasLevel(d.Last)&&WidgetDevice.HasReliableDisplayLevel(d,d.Last);
            if(mode==1)return found.OrderBy(name,StringComparer.CurrentCultureIgnoreCase).ThenBy(d=>d.Id,StringComparer.Ordinal).ToList();
            if(mode==2)return found.OrderBy(d=>!reliable(d)).ThenBy(d=>reliable(d)?WidgetArt.Fill(d.Last):Single.MaxValue)
                .ThenBy(name,StringComparer.CurrentCultureIgnoreCase).ThenBy(d=>d.Id,StringComparer.Ordinal).ToList();
            return found.OrderBy(d=>!order.IsPinned(DeviceKey(d))).ThenBy(d=>WidgetOrder.KindRank(d.Kind,keyboardFirst))
                .ThenBy(d=>order.Rank(DeviceKey(d))).ThenBy(d=>d.Id,StringComparer.Ordinal).ToList();
        }
        Image UiThumbnail(string id) {
#if JIGE_VISUAL_PREVIEW
            if(VisualPreviewFlag)return null;
#endif
            Image image;
            if(!uiIcons.TryGetValue(id,out image)) { image=ControlPreferences.Thumbnail(id); uiIcons[id]=image; }
            return image;
        }
        void DisposeUiIcons() {
            foreach(var image in uiIcons.Values) if(image!=null) image.Dispose();
            uiIcons.Clear();
        }
        string UiName(WidgetDevice d) { return controlPreferences.NameFor(d.Id,d.Name); }
        string UiDetail(WidgetDevice d) {
            string result=d.Detail;
            if(result.StartsWith(d.Name,StringComparison.Ordinal)) result=UiName(d)+result.Substring(d.Name.Length);
            if(!String.IsNullOrWhiteSpace(d.Transport)) result+="\n连接："+d.Transport;
            var target=DpiCoordinator.ForCard(quickDpiTargets,d.Id,d.VidPid);
            if(dpiSession.Active && target!=null && target.ActiveIndex>=0 && target.ActiveIndex<target.Stages.Length) result+="\n"+target.Stages[target.ActiveIndex]+" DPI";
            return result;
        }
        void FillContextCard() {
            uiFocusItem.Checked=gameActive;
            mouseThroughItem.Text=WidgetInteraction.CursorAction(ui.WindowClickThrough);
            var tile=menu.SourceControl==this?VisualTileHit(PointToClient(Cursor.Position)):null;
            FillOrderMenu(tile);
            uiCardInfo.Visible=tile!=null;
            if(tile!=null) {
                uiCardInfo.Text=UiName(tile.Device)+" · "+(tile.Device.Pending?"读取中":WidgetDevice.HasReliableDisplayLevel(tile.Device,tile.Reading)?tile.Reading.Level+(tile.Reading.Cached||tile.Device.Failures>0?"*":""):WidgetDevice.DisplayKind(tile.Device.Kind))+
                    (String.IsNullOrWhiteSpace(tile.Device.Transport)?"":" · "+tile.Device.Transport);
                uiCardInfo.Enabled=false;
            }
        }
        List<WidgetUiDevice> MakeUiSnapshot(bool presentation=false) {
            return devices.Where(d=>d.Visible).Select(d=>new WidgetUiDevice {
                Id=d.Id,Name=UiName(d),Kind=d.Kind,Level=presentation&&!WidgetDevice.HasReliableDisplayLevel(d,d.Last)?"未知":d.Last.Level,Charge=d.Last.Charge,
                Transport=d.Transport,Source=d.Last.Source,Stale=d.Cached||d.Failures>0||!WidgetDevice.HasLevel(d.Last),
                Charging=d.Charging,MeasuredUtc=d.Pending?DateTime.MinValue:d.Last.MeasuredAtUtc??d.LastRead
            }).ToList();
        }
        void PublishUiSnapshot(DateTime now,bool force) {
            if(!receivedSample || (!force && now-lastSnapshotAt<TimeSpan.FromSeconds(45))) return;
            lastSnapshotAt=now;
            WidgetUiSnapshot.Write(MakeUiSnapshot(true));
        }
        void ObserveUiData() {
            var now=DateTime.UtcNow;
            PublishUiSnapshot(now,true);
            SyncPowerFrames();
            var samples=devices.Select(d=>UiBatterySample.From(d,now)).Where(x=>x!=null).ToArray();
            BatteryHistory.Record(samples);
            if(uiNotifications!=null) {
                ReloadNotificationOptions();
                uiNotifications.Evaluate(samples,now,notificationOptions,gameActive);
            }
        }
        ControlDevice[] PanelDevices() {
            var overflow=new HashSet<string>(OrderedTileCandidates().Skip(WidgetUiLayout.MaxManagedDevices).Select(d=>d.Id),StringComparer.Ordinal);
            return MakeUiSnapshot(true).Select(d=>new ControlDevice {
                Id=d.Id,Name=d.Name,Kind=d.Kind,State=d.Level=="未知"?"电量未知":d.Source==Rainy0102.PendingSource?d.Charge:d.Stale?"上次读数":d.Charge,Transport=d.Transport,
                Level=d.Level,Measurement=d.Source==Rainy0102.PendingSource?"":d.MeasuredUtc.ToLocalTime().ToString("HH:mm:ss"),Provider=d.Source,
                Stale=d.Stale,Charging=d.Charging,MeasuredUtc=d.MeasuredUtc,
                CanDpi=d.Kind=="mouse" && !d.Stale,DesktopOverflow=overflow.Contains(d.Id)
            }).ToArray();
        }
        void OpenControlPanel() {
            if(controlPanel!=null && !controlPanel.IsDisposed) { if(controlPanel.WindowState==FormWindowState.Minimized) controlPanel.WindowState=FormWindowState.Normal; if(!controlPanel.Visible)controlPanel.Show();controlPanel.BringToFront();controlPanel.Activate();WidgetInteraction.FocusFromClick(controlPanel.Handle); return; }
            controlPanel=new ControlPanelWindow(PanelDevices,QueueRefresh,()=>new AdaptationCenter(()=>MakeUiSnapshot().ToArray(),QueueRefresh).Show(),OpenCompatibilityReport,id=>OpenDpi(id));
            controlPanel.SetManualGameMode(()=>forceGame,b=>{if(forceGame!=b)ForceGameMode();});
            var openedPanel=controlPanel;openedPanel.FormClosed+=delegate {if(ReferenceEquals(controlPanel,openedPanel))controlPanel=null;};
            controlPanel.Show();controlPanel.BringToFront();controlPanel.Activate();WidgetInteraction.FocusFromClick(controlPanel.Handle);
        }
    }
}

using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Win32;

namespace JiGe {
    internal sealed partial class Widget {
        QuickCenter quickCenter;
        readonly QuickCenterClickGate quickClicks=new QuickCenterClickGate();
        readonly MiniPressRoute miniPress=new MiniPressRoute();
        QuickCenterSide miniSide=QuickCenterSide.None;
        string lastMiniDeviceId;
        DateTime lastQuickOutside=DateTime.MinValue; Point lastQuickOutsidePoint;
        readonly Timer audioWidgetTimer=new Timer {Interval=5000};
        WidgetDevice audioWidget;
        bool audioWidgetLoading;
        QuickAudioWarmCache audioWarm;
        string pendingAudioMini;
        int pendingAudioSerial;
        QuickAudioWarmCache AudioWarm {
            get {
                if(audioWarm==null){
#if JIGE_VISUAL_PREVIEW
                    var actions=VisualPreviewAudioActions();
                    audioWarm=new QuickAudioWarmCache(VisualPreviewReadOutputs,actions.ReadInputs,actions.ReadLevel,actions.ReadInputLevel);
#else
                    audioWarm=new QuickAudioWarmCache(AudioShortcuts.ReadOutputs,AudioShortcuts.ReadInputs,AudioShortcuts.ReadOutputLevel,AudioShortcuts.ReadInputLevel);
#endif
                }return audioWarm;
            }
        }
        const string AudioPrepareFeedback="正在准备音频…";
        void ClearAudioPrepareFeedback(){if(feedback==AudioPrepareFeedback){feedback="";feedbackUntil=DateTime.MinValue;}}
        void CancelPendingAudio(){pendingAudioSerial++;pendingAudioMini=null;ClearAudioPrepareFeedback();}
        async void WarmAudioOnPress(){try{await AudioWarm.ForOpen();}catch(InvalidOperationException){}}
        [System.Runtime.InteropServices.DllImport("user32.dll",EntryPoint="GetAsyncKeyState")] static extern short AudioPointerKey(int key);
        async Task<QuickAudioPrepared> WaitPreparedAudio(string id,bool allowGame){
            int token=++pendingAudioSerial;pendingAudioMini=id;
            var read=AudioWarm.ForOpen();var timeout=System.Diagnostics.Stopwatch.StartNew();
            bool down=(AudioPointerKey(1)&0x8000)!=0||(AudioPointerKey(2)&0x8000)!=0;bool informed=false;
            // Keep the source widget visible and responsive while the cold read runs.
            while(!read.IsCompleted&&timeout.ElapsedMilliseconds<1800){
                await Task.Delay(16);
                if(token!=pendingAudioSerial||closing||IsDisposed||(gameActive&&!allowGame))return null;
                if(!informed&&timeout.ElapsedMilliseconds>=350&&Visible){informed=true;SetUiFeedback(AudioPrepareFeedback);}bool now=(AudioPointerKey(1)&0x8000)!=0||(AudioPointerKey(2)&0x8000)!=0;
                if(now&&!down&&!Bounds.Contains(Cursor.Position)){CancelPendingAudio();return null;}
                down=now;
            }
            if(token!=pendingAudioSerial||closing||IsDisposed||(gameActive&&!allowGame))return null;
            pendingAudioMini=null;ClearAudioPrepareFeedback();
            return read.IsCompleted&&read.Status==TaskStatus.RanToCompletion?read.Result:QuickAudioPrepared.Unavailable();
        }
        IEnumerable<WidgetDevice> AudioWidgetDevices() {
            if(audioWidget!=null)yield return audioWidget;
        }
        async void StartAudioWidget() {
            audioWidgetTimer.Tick+=async delegate {await RefreshAudioWidget();};
            audioWidgetTimer.Start();
            await RefreshAudioWidget();
        }
        void StopAudioWidget(){audioWidgetTimer.Dispose();}
        async Task RefreshAudioWidget() {
            if(closing || audioWidgetLoading)return;
            audioWidgetLoading=true;
            try {
                var prepared=await AudioWarm.Warm();var snapshot=prepared.Output.Devices;if(snapshot==null)return;
                if(closing || IsDisposed)return;
                var next=WidgetDevice.AudioTile(snapshot);
                if((audioWidget==null)!=(next==null) || (next!=null && (audioWidget.Last.Note!=next.Last.Note))) {
                    audioWidget=next;SyncOpenMiniDevice();
                    ChangeLayout();
                }
            } catch(System.Runtime.InteropServices.COMException) {} catch(InvalidOperationException) {}
            finally{audioWidgetLoading=false;}
        }
        async Task<QuickDpiState> GetMiniDpi(WidgetDevice device) {
            if(closing || !device.Visible)return QuickDpiState.Empty("设备已断开");
            if(DpiCoordinator.SkipKnownUnsupportedF1(device))return QuickDpiState.Empty("本设备暂不支持读取 DPI");
            if(!quickDpiLoading && !quickDpiSwitching && quickDpiSnapshot!=null &&
                (!dpiSession.Active||(DateTime.UtcNow-quickDpiReadAt).TotalSeconds>45))InvalidateQuickDpi();
            if(quickDpiSnapshot==null && !quickDpiLoading && !quickDpiSwitching)await WarmQuickDpi();
            var wait=System.Diagnostics.Stopwatch.StartNew();
            while(!closing && (quickDpiLoading || quickDpiSwitching) && wait.ElapsedMilliseconds<8000)
                await Task.Delay(50);
            if(closing || !device.Visible)return QuickDpiState.Empty("设备已断开");
            if(quickDpiLoading || quickDpiSwitching || quickDpiSnapshot==null)
                return QuickDpiState.Empty("暂未读到 DPI，请重新打开试试");
            return QuickDpiState.For(DpiCoordinator.ForCard(quickDpiTargets,device.Id,device.VidPid));
        }
        async Task<QuickDpiState> ApplyMiniDpi(WidgetDevice device,int index) {
            var mouse=DpiCoordinator.ForCard(quickDpiTargets,device.Id,device.VidPid);
            if(mouse==null || !mouse.CanSet || index<0 || index>=mouse.Stages.Length)
                return QuickDpiState.Empty("档位已变化，请重新打开试试");
            if(!await SwitchQuickDpi(device,mouse,index))
                return QuickDpiState.Empty("未确认切换，重新打开可读取实际档位");
            // A BatteryHub write consumes the token. Display confirmed DPI immediately,
            // disable its options until the same normal read path returns a new token.
            if(quickDpiSnapshot==null)
                return new QuickDpiState(mouse.Stages[index],mouse.Stages,index,false,"已确认 · 正在同步档位",true);
            return QuickDpiState.For(DpiCoordinator.ForCard(quickDpiTargets,device.Id,device.VidPid));
        }
        QuickDeviceContext MiniContext(WidgetDevice device) {
            if(device==null || device.Last==null)return null;
            var context=new QuickDeviceContext {
                Id=device.Id,Name=UiName(device),FullName=device.Name,Kind=device.Kind,
                Level=WidgetDevice.HasReliableDisplayLevel(device,device.Last)?device.Last.Level:"未知",Charge=device.Last.Charge,Transport=device.Transport,
                Cached=device.Cached || device.Failures>0, F1=device.Id==F1Activity.DisplayId,IconStyle=ui.IconStyle,WarningColors=ui.UseWarningColors,
                RingAccent=WidgetDevice.HasReliableDisplayLevel(device,device.Last)?ThemeCatalog.Ring(device.Last,device.Failures,ui,false,device.Kind,DevicePowerFrame(device).Alpha,OrderedTiles().FindIndex(d=>d.Id==device.Id)):
                    ThemeCatalog.DeviceAccent(ui,OrderedTiles().FindIndex(d=>d.Id==device.Id),device.Kind)
            };
            if(context.Controller&&context.Cached)context.Level="未知";
            if(device.Kind=="mouse") {
                if(DpiCoordinator.SkipKnownUnsupportedF1(device)) context.InitialDpi=QuickDpiState.Empty("本设备暂不支持读取 DPI");
                else if(dpiSession.Active&&quickDpiSnapshot!=null&&!quickDpiLoading&&!quickDpiSwitching&&
                        (DateTime.UtcNow-quickDpiReadAt).TotalSeconds<=45)
                    context.InitialDpi=QuickDpiState.For(DpiCoordinator.ForCard(quickDpiTargets,device.Id,device.VidPid));
                context.ReadDpi=()=>GetMiniDpi(device);
                context.ApplyDpi=index=>ApplyMiniDpi(device,index);
            }
            return context;
        }
        // Capture the actual device on mouse down in the frame the user saw.
        // A later mouse-up after the dock/layout animates must not hit another tile.
        WidgetDevice DefaultMiniDevice() {
            var visible=OrderedTiles();
            return visible.FirstOrDefault(d=>d.Id==lastMiniDeviceId) ??
                tiles.Select(t=>t.Device).FirstOrDefault(d=>visible.Any(v=>v.Id==d.Id)) ?? visible.FirstOrDefault();
        }
        internal static bool IsModernMini(WidgetDevice device){return device!=null&&(device.Kind=="mouse"||device.Kind=="keyboard"||device.Kind=="audio"||WidgetDevice.IsControllerKind(device.Kind));}
        async void BeginMouseDpi(WidgetDevice device) {
#if JIGE_VISUAL_PREVIEW
            if(VisualPreviewFlag)return;
#endif
            if(closing || ApplicationPaths.Smoke || device==null || !device.Visible ||
               device.Kind!="mouse" || DpiCoordinator.SkipKnownUnsupportedF1(device) ||
               quickDpiLoading || quickDpiSwitching)return;
            if(quickDpiSnapshot!=null&&(!dpiSession.Active||(DateTime.UtcNow-quickDpiReadAt).TotalSeconds>45))
                InvalidateQuickDpi();
            await WarmQuickDpi();
        }
        void CaptureMiniPress(MouseEventArgs e) {
            if(e.Button!=MouseButtons.Left || closing || gameActive || ui.WindowClickThrough){miniPress.Cancel();return;}
            var pointer=PointToScreen(e.Location);
            bool docked=!dockFrame.IsEmpty && (dockMotion.Q>.001f || dockMotion.Running);
            var logical=VisualClientPoint(e.Location);
            if(!docked && logical.X<-10000){miniPress.Cancel();return;}
            bool page=!docked && uiPages>1 && logical.Y>=height-21;
            string id=null;bool dedicated=false;
            if(!page) {
                if(docked){
                    id=DockMiniHit(pointer);
                    if(id==null && DockV2.Special(ui.EffectiveDockStyle,ui.WidgetTheme)){miniPress.Cancel();return;}
                    if(id!=null && (ui.EffectiveDockStyle==1 || ui.EffectiveDockStyle==3)){
                        var d=OrderedTiles().FirstOrDefault(v=>v.Id==id);
                        dedicated=IsModernMini(d);
                    }
                }
                else {
                    var tile=ui.WidgetTheme==13&&ui.Layout==3&&activeLayout!=null&&activeLayout.Columns==1&&!motion.IsRunning?
                        MiniHitRouting.StarVerticalPress(tiles,logical,width,height,ui.ShowPercent,uiPages>1):VisualTileHit(e.Location);
                    if(tile!=null){id=tile.Device.Id;dedicated=IsModernMini(tile.Device);}
                    else if(ui.WidgetTheme!=13&&logical.X>-10000)id=MiniHitRouting.Nearest(tiles.Where(t=>t.Alpha>.01f).Select(t=>
                        new MiniHitTarget(t.Device.Id,new PointF(t.X,t.Y+60))),logical);
                }
                if(id==null&&ui.WidgetTheme==13){miniPress.Cancel();return;}if(id==null) {var fallback=DefaultMiniDevice();if(fallback!=null)id=fallback.Id;}
            }
            if(!page&&id!=null){
                var pressed=OrderedTiles().FirstOrDefault(d=>d.Id==id);
                dedicated=IsModernMini(pressed);
                if(pressed!=null && pressed.IsAudio)WarmAudioOnPress();
                if(pressed!=null && pressed.Kind=="mouse" && quickCenter==null && !DedicatedPanelActive)BeginMouseDpi(pressed);
            }
            miniPress.Begin(id,pointer,e.Clicks,page,dedicated);
        }
        MiniPressResult TakeMiniPress(MouseEventArgs e) {
            if(e.Button!=MouseButtons.Left){miniPress.Cancel();return null;}
            return miniPress.Release(PointToScreen(e.Location),Math.Max(4,Pixels(4)),dragMoved);
        }
        void CompleteMiniPress(MiniPressResult pressed) {
            if(pressed==null || closing || ui.WindowClickThrough || gameActive)return;
            if(pressed.Page){if(pressed.Clicks<=1)PageBy(1);return;}
            var device=pressed.Id==null?DefaultMiniDevice():OrderedTiles().FirstOrDefault(d=>d.Id==pressed.Id);
            if(device==null && pressed.Id!=null){SetUiFeedback("设备已断开");return;}
            if((!pressed.Dedicated || (device!=null&&device.IsAudio)) && MotionAllowed && ui.Motion>=1) {
                tappedTile=device==null?null:device.Id;
                tapMotion.Restart();uiFrames.Start();
            }
            ToggleQuickCenterFromClick("widget",pressed.Clicks,device,pressed.Dedicated);
        }
        void WireQuickCenter() {
            menu.Opening+=delegate {CloseQuickCenter();};
            tray.MouseClick+=delegate(object sender,MouseEventArgs args) {
                if(args.Button==MouseButtons.Left) ToggleQuickCenterFromClick("tray",args.Clicks);
            };
            tray.MouseDoubleClick+=delegate(object sender,MouseEventArgs args) {
                if(args.Button==MouseButtons.Left) ToggleQuickCenterFromClick("tray",2);
            };
        }
        void ToggleQuickCenterFromClick(string source,int clicks,WidgetDevice device=null,bool dedicated=false) {
            if(closing || (gameActive && source!="tray"))return;
            device=device??DefaultMiniDevice();
            var now=DateTime.UtcNow;
            if(!quickClicks.Accept(source+(device==null?"":":"+device.Id),clicks,now,SystemInformation.DoubleClickTime))return;
            if(source=="tray" && quickCenter==null && (now-lastQuickOutside).TotalMilliseconds<250 &&
                Math.Abs(Cursor.Position.X-lastQuickOutsidePoint.X)<=4 && Math.Abs(Cursor.Position.Y-lastQuickOutsidePoint.Y)<=4)
                return; // The tray click just dismissed the active panel.
            if(source=="tray" && quickCenter==null && !DedicatedPanelActive)BeginMouseDpi(device);
            ShowQuickCenter(device,source=="tray",dedicated);
        }
        void CloseQuickCenter() {CancelPendingAudio();
            if(DedicatedPanelActive || PendingDedicatedDock){AbortDedicatedPanel();return;}
            if(quickCenter!=null && !quickCenter.IsDisposed) quickCenter.CloseWhenReady();
            quickCenter=null;
        }
        async void ShowQuickCenter(WidgetDevice device=null,bool allowGame=false,bool dedicated=false,bool skipDockWait=false) {
            if(closing || (gameActive&&!allowGame)) return;
            device=device??DefaultMiniDevice();
            if(pendingAudioMini!=null){bool samePending=device!=null&&device.Id==pendingAudioMini;CancelPendingAudio();if(samePending)return;}
            var context=MiniContext(device);
#if JIGE_VISUAL_PREVIEW
            VisualPreviewMockContext(context);
#endif
            // The device determines the panel skin, not whether the original hit was exact.
            dedicated=IsModernMini(device)&&context!=null;
            if(dedicated && Visible && !gameActive && !allowGame && !skipDockWait && (dockMotion.Running || dockMotion.Q>.001f)){AwaitDedicatedDock(device.Id);return;}

            if(quickCenter!=null && !quickCenter.IsDisposed) {
                bool same=quickCenter.ContextId==(context==null?null:context.Id);
                CloseQuickCenter();if(same)return;
            }
            QuickAudioPrepared preparedAudio=null;
            Task<QuickAudioPrepared> delayedStarAudio=null;
            if(dedicated&&context.Audio&&ui.WidgetTheme==13){
                // Begin the existing morph at once. A cold endpoint read must not
                // delay the first frame. Unavailable values stay disabled/unknown
                // until the coherent snapshot has completed.
                preparedAudio=QuickCenter.M7NonBlockingAudioStart(AudioWarm.ForOpen(),out delayedStarAudio);
            }else if(dedicated&&context.Audio){
                preparedAudio=await WaitPreparedAudio(context.Id,allowGame);
                if(preparedAudio==null||closing||IsDisposed)return;
                // Re-check the audio tile after any asynchronous attach/detach and keep
                // the requested target; never accidentally reopen a different device.
                if(!allowGame&&!OrderedTiles().Any(d=>d.Id==context.Id))return;
            }
            if(context!=null)lastMiniDeviceId=context.Id;
            var note=notificationOptions??new UiNotificationOptions();
            // No second, legacy all-devices mini entry. Tray/keyboard shortcuts use
            // the last device (or first current one). Only genuinely empty state has a summary.
            var rows=new string[0];
             #if JIGE_VISUAL_PREVIEW
            Action previewNoOp=delegate {};
            var panel=new QuickCenter(rows,userHidden,forceGame,note.DoNotDisturb,previewNoOp,previewNoOp,
                previewNoOp,previewNoOp,previewNoOp,name=>Task.FromResult(0),previewNoOp,
                point=>!dedicated && Visible && Bounds.Contains(point),MotionAllowed && ui.Motion>=1,loadOutputs:VisualPreviewReadOutputs,context:context,audioActions:VisualPreviewAudioActions(),dedicated:dedicated,luxury:ui.WidgetTheme);
#else
            var panel=new QuickCenter(rows,userHidden,forceGame,note.DoNotDisturb,ToggleVisibility,ForceGameMode,
                delegate {var value=UiNotificationOptions.Load(); value.DoNotDisturb=!value.DoNotDisturb; if(value.Save()){notificationOptions=value;notificationOptionsTime=UiNotificationOptions.Updated();}else{SetUiFeedback("设置未能保存");ReloadNotificationOptions();}if(quickCenter!=null&&!quickCenter.IsDisposed)quickCenter.SyncDndState(notificationOptions.DoNotDisturb);},
                QueueRefresh,OpenControlPanel,async name=>{SetUiFeedback("音频 · "+name); await RefreshAudioWidget();},
                delegate {ui.WindowClickThrough=false; CommitWidgetUi();}, point=>!dedicated && Visible && (Bounds.Contains(point) || NormalDock().Contains(point)),MotionAllowed && ui.Motion>=1,context:context,observeOutside:!candidateLiveCheck,dedicated:dedicated,luxury:ui.WidgetTheme);
#endif
            if(preparedAudio!=null){panel.ApplyPreparedAudio(preparedAudio);panel.AudioWarmInvalidate=()=>AudioWarm.Invalidate();}quickCenter=panel;
            if(delayedStarAudio!=null)CompleteStarAudioAsync(panel,device.Id,delayedStarAudio);
            panel.FormClosed+=delegate {if(panel.OutsideDismissed){lastQuickOutside=DateTime.UtcNow;lastQuickOutsidePoint=Cursor.Position;} if(ReferenceEquals(quickCenter,panel))quickCenter=null;};
            if(dedicated) {
                if(!(allowGame&&gameActive) && StartDedicatedPanel(panel,device,context))return;
                if(allowGame)panel.PrepareTrayStandalone();
                // Hidden widget, off-page tile, tray, or constrained monitor: retain the
                // exact same modern native controls instead of falling back to the legacy mini.
                ShowStandaloneMini(panel);return;
            }
            if(allowGame)panel.PrepareTrayStandalone();
            var pointer=Cursor.Position;
            var entry=Visible?NormalDock():Rectangle.Empty;
            var work=entry.IsEmpty?Screen.FromPoint(pointer).WorkingArea:Screen.FromRectangle(entry).WorkingArea;
            panel.PerformAutoScale();
            panel.FitContents(work,false);
            float panelScale=Math.Max(.75f,panel.Width/356f);
            var preferredSize=new Size(panel.Width,Math.Max(panel.Height,(int)Math.Round(500*panelScale)));
            int gap=Math.Max(3,(int)Math.Round(5*panelScale));
            miniSide=QuickCenterPlacement.SelectSide(preferredSize,work,entry,miniSide,gap);
            panel.ConfigurePlacement(work,entry,miniSide,pointer,gap);
            panel.Show();
            if(panel.IsDisposed||panel.Disposing)return;
            panel.BringToFront();
            if(!panel.IsDisposed&&!panel.Disposing)panel.Activate();
        }
        async void CompleteStarAudioAsync(QuickCenter pane,string id,Task<QuickAudioPrepared> read){
            try{
                var prepared=await read;
                if(closing||IsDisposed||pane.IsDisposed||pane.Disposing||!ReferenceEquals(quickCenter,pane)||pane.ContextId!=id)return;
                pane.ApplyPreparedAudio(prepared);
            }catch(InvalidOperationException){}catch(System.Runtime.InteropServices.COMException){}catch(System.OperationCanceledException){}
        }
        void ShowStandaloneMini(QuickCenter panel){
            Point pointer=Cursor.Position;
            Rectangle entry=Visible?NormalDock():Rectangle.Empty;
            Rectangle work=entry.IsEmpty?Screen.FromPoint(pointer).WorkingArea:Screen.FromRectangle(entry).WorkingArea;
            panel.ApplyDedicatedScale(panel.FitMiniScale(dpi,work.Size));
            int gap=Math.Max(3,(int)Math.Round(5*dpi));
            miniSide=QuickCenterPlacement.SelectSide(panel.Size,work,entry,miniSide,gap);
            panel.ConfigurePlacement(work,entry,miniSide,pointer,gap);
            panel.ShowStandaloneDedicated();
        }
        void SyncOpenMiniDevice(){
            if(quickCenter==null||quickCenter.IsDisposed||quickCenter.ContextId==null)return;
            var current=OrderedTiles().FirstOrDefault(d=>d.Id==quickCenter.ContextId);
            if(current!=null)quickCenter.SyncDevice(MiniContext(current));else quickCenter.SyncStarDisconnected();
        }
        void UpdateTraySummary() {
            string summary=GameVisualSuspended?String.Join(" · ",OrderedTiles().Where(d=>!d.IsAudio && d.Last!=null).Take(3).Select(d=>UiName(d)+" "+d.Last.Level+(d.Last.Cached?"*":"")).ToArray()):String.Join(" · ",tiles.Where(t=>t.Reading!=null && !t.Device.IsAudio).Take(3)
                .Select(t=>UiName(t.Device)+" "+t.Reading.Level+(t.Reading.Cached?"*":"")).ToArray());
            if(String.IsNullOrWhiteSpace(summary))summary="几格 · 桌面电量";
            if(ui!=null&&ui.ThemeWarning.Length>0)summary=ui.ThemeWarning+" · "+summary;
            else if(ui!=null&&ui.LocalSkin!=null)summary=ui.SkinName+" · "+summary;
            if(summary.Length>61)summary=summary.Substring(0,Char.IsHighSurrogate(summary[59])?59:60)+'…';
            if(tray.Text!=summary) tray.Text=summary;
        }
    }

    internal enum QuickCenterSide { None,Left,Right,Above,Below }
    internal static class QuickCenterPlacement {
        static int Space(Rectangle work,Rectangle entry,QuickCenterSide side) {
            switch(side) {
                case QuickCenterSide.Left:return entry.Left-work.Left;
                case QuickCenterSide.Right:return work.Right-entry.Right;
                case QuickCenterSide.Above:return entry.Top-work.Top;
                case QuickCenterSide.Below:return work.Bottom-entry.Bottom;
                default:return 0;
            }
        }
        static bool horizontal(QuickCenterSide side){return side==QuickCenterSide.Left || side==QuickCenterSide.Right;}
        static double Score(Size size,Rectangle work,Rectangle entry,QuickCenterSide side) {
            return (double)Space(work,entry,side)/Math.Max(1,horizontal(side)?size.Width:size.Height);
        }
        internal static QuickCenterSide SelectSide(Size intended,Rectangle work,Rectangle entry,QuickCenterSide previous=QuickCenterSide.None,int gap=5) {
            if(entry.IsEmpty)return QuickCenterSide.None;
            var choices=new[]{QuickCenterSide.Left,QuickCenterSide.Right,QuickCenterSide.Above,QuickCenterSide.Below};
            Func<QuickCenterSide,bool> fits=side=>Space(work,entry,side)>=gap+(horizontal(side)?intended.Width:intended.Height);
            if(previous!=QuickCenterSide.None && fits(previous))return previous;
            var eligible=choices.Where(fits).ToArray();
            if(eligible.Length==0)eligible=choices;
            return eligible.OrderByDescending(side=>Score(intended,work,entry,side)).First();
        }
        static Point Clamp(Point p,Size size,Rectangle work) {
            return new Point(Math.Max(work.Left,Math.Min(p.X,work.Right-size.Width)),
                Math.Max(work.Top,Math.Min(p.Y,work.Bottom-size.Height)));
        }
        internal static Point Place(Size size,Rectangle work,Point pointer,Rectangle entry) {
            return Place(size,work,pointer,entry,SelectSide(size,work,entry),5);
        }
        internal static Point Place(Size size,Rectangle work,Point pointer,Rectangle entry,QuickCenterSide side,int gap) {
            if(entry.IsEmpty || side==QuickCenterSide.None)
                return Clamp(new Point(pointer.X-size.Width/2,pointer.Y-size.Height-gap),size,work);
            // Stable side and shared top/centre alignment: the clicked ring does not
            // participate. Current dimensions only determine room needed along that side.
            Func<QuickCenterSide,Point> raw=dir=>{
                switch(dir) {
                    case QuickCenterSide.Left:return new Point(entry.Left-size.Width-gap,entry.Top);
                    case QuickCenterSide.Right:return new Point(entry.Right+gap,entry.Top);
                    case QuickCenterSide.Above:return new Point(entry.Left+(entry.Width-size.Width)/2,entry.Top-size.Height-gap);
                    default:return new Point(entry.Left+(entry.Width-size.Width)/2,entry.Bottom+gap);
                }
            };
            var preferred=Clamp(raw(side),size,work);
            if(!entry.IntersectsWith(new Rectangle(preferred,size)))return preferred;
            // If the chosen side can't fit this specific pane, avoid covering the
            // component whenever another side can; keep side stable otherwise.
            var candidates=new[]{side,QuickCenterSide.Left,QuickCenterSide.Right,QuickCenterSide.Above,QuickCenterSide.Below}.Distinct()
                .Select(dir=>Clamp(raw(dir),size,work)).ToArray();
            return candidates.OrderBy(p=>{var x=Rectangle.Intersect(entry,new Rectangle(p,size));return (long)x.Width*x.Height;}).First();
        }
        internal static Point OpeningPoint(Point target,Size size,Rectangle work,QuickCenterSide side,double progress,int displacement=10) {
            double t=Math.Max(0,Math.Min(1,progress));
            // Short eased slide begins toward the originating component, without a blink
            // or moving across another ring. Position and alpha share the same clock.
            double remaining=Math.Pow(1-t,3);int d=(int)Math.Round(displacement*remaining);
            int dx=side==QuickCenterSide.Left?d:side==QuickCenterSide.Right?-d:0;
            int dy=side==QuickCenterSide.Below?-d:(side==QuickCenterSide.Above||side==QuickCenterSide.None)?d:0;
            return Clamp(new Point(target.X+dx,target.Y+dy),size,work);
        }
    }

    internal sealed class QuickCenterClickGate {
        string source;
        DateTime at=DateTime.MinValue;
        internal bool Accept(string next,int clicks,DateTime now,int interval) {
            bool same=next==source;
            bool nativeDouble=clicks>=2 && source!=null &&
                ((source.StartsWith("widget",StringComparison.Ordinal)&&next.StartsWith("widget",StringComparison.Ordinal)) ||
                 (source.StartsWith("tray",StringComparison.Ordinal)&&next.StartsWith("tray",StringComparison.Ordinal)));
            if((same||nativeDouble) && now>=at && (now-at).TotalMilliseconds<=interval)return false;
            source=next;at=now;return true;
        }
    }
    internal sealed class QuickDeviceContext {
        internal bool WarningColors=true;
        internal string Id,Name,FullName,Kind,Level,Charge,Transport; internal int IconStyle;
        internal Color RingAccent;
        internal bool Cached,F1;
        internal bool Audio {get{return Kind=="audio";}}
        internal bool Mouse {get{return Kind=="mouse";}}
        internal bool Controller {get{return WidgetDevice.IsControllerKind(Kind);}}
        internal QuickDpiState InitialDpi;
        internal Func<Task<QuickDpiState>> ReadDpi;
        internal Func<int,Task<QuickDpiState>> ApplyDpi;
        internal bool HasDisplayPercent {
            get{int n;return !F1&&!Audio&&(!Controller||!Cached)&&!String.IsNullOrEmpty(Level)&&Level.EndsWith("%")&&Int32.TryParse(Level.TrimEnd('%'),out n)&&n>=0&&n<=100;}
        }
        internal bool HasDisplayLevel {get{return !F1&&!Audio&&(!Controller||!Cached)&&(HasDisplayPercent||Level=="极低"||Level=="低"||Level=="良好"||Level=="满档");}}
        internal string LevelText {
            get{return Audio?"音频":HasDisplayLevel?(Cached?Level+"*":Level):"";}
        }
        internal string StateText {
            get {
                if(Audio)return String.IsNullOrWhiteSpace(Charge)?"Windows 音频":Charge;
                if(F1)return "电量未知 · 充电未知";
                if(!HasDisplayLevel)return "电量未知";
                if(Cached)return "上次读数 · 当前状态未知";
                return String.IsNullOrWhiteSpace(Charge)?"充电状态未知":Charge;
            }
        }
    }
    internal sealed class QuickDpiState {
        internal readonly int Current,ActiveIndex;
        internal readonly int[] Stages;
        internal readonly bool Writable,Refresh;
        internal readonly string Message;
        internal QuickDpiState(int current,int[] stages,int active,bool writable,string message,bool refresh=false) {
            Current=current;ActiveIndex=active;Stages=stages??new int[0];Writable=writable;Message=message;Refresh=refresh;
        }
        internal static QuickDpiState Empty(string message){return new QuickDpiState(-1,null,-1,false,message);}
        internal static QuickDpiState For(DpiMouse mouse) {
            if(mouse==null || mouse.Current<0)return Empty("本设备暂不支持 DPI");
            return new QuickDpiState(mouse.Current,mouse.Stages,mouse.ActiveIndex,mouse.CanSet,
                mouse.CanSet?"点击档位立即切换":"本设备仅支持查看 DPI");
        }
    }
    internal sealed class QuickAudioActions {
        internal Func<string,EndpointLevel> ReadLevel=AudioShortcuts.ReadOutputLevel;
        internal Func<string,bool> Select=AudioShortcuts.SelectOutput;
        internal Func<string,int?,bool?,bool> SetLevel=AudioShortcuts.SetOutputLevel;
        internal Func<OutputSnapshot> ReadInputs=()=>new OutputSnapshot(new OutputDevice[0],null,null);
        internal Func<string,EndpointLevel> ReadInputLevel=id=>null;
        internal Func<string,bool> SelectInput=id=>false;
        internal Func<string,int?,bool?,bool> SetInputLevel=(id,v,m)=>false;
        internal Func<string,int,bool> DragOutputLevel,DragInputLevel;
        internal QuickAudioActions(bool production=false){
#if !JIGE_VISUAL_PREVIEW
            if(production){
                ReadInputs=AudioShortcuts.ReadInputs;ReadInputLevel=AudioShortcuts.ReadInputLevel;
                SelectInput=AudioShortcuts.SelectInput;SetInputLevel=AudioShortcuts.SetInputLevel;
                DragOutputLevel=AudioShortcuts.DragOutputLevel;DragInputLevel=AudioShortcuts.DragInputLevel;
            }
#endif
        }
    }
    internal sealed partial class QuickCenter : Form, IMessageFilter {
        const int PanelWidth=356;
        readonly Timer monitor=new Timer {Interval=16},appear=new Timer {Interval=16};
        readonly System.Diagnostics.Stopwatch opening=new System.Diagnostics.Stopwatch();
        readonly Func<Point,bool> entryContains;
        readonly Func<OutputSnapshot> readOutputs;
        bool wasDown, filtering, cleaned,closeRequested;
        int controlUpdates;
        readonly bool observeOutside,motionEnabled,dedicated;
        bool dedicatedReady,dedicatedForced,hostedDedicated,standaloneDedicated,audioContentStarted,audioContentStarting;
        bool trayStandalone,presentingDedicated;
        internal void PrepareTrayStandalone(){trayStandalone=true;}
        int audioUiEpoch;
        QuickDeviceContext pendingAudioContext;
        bool AudioUiCurrent(int epoch){
            if(IsDisposed||Disposing)return false;
            if(hostedDedicated&&(!dedicatedReady||epoch!=audioUiEpoch)){audioContentStarted=false;if(dedicatedReady)StartHostedAudio();return false;}
            return true;
        }
        internal void PrepareHostedDedicated(){hostedDedicated=true;}
        internal void ShowStandaloneDedicated(){
            standaloneDedicated=true;hostedDedicated=true;Show();
            if(IsDisposed||Disposing)return;
            EnforceDedicatedSize();
            if(IsDisposed||Disposing)return;
            if(luxuryTheme==0)CaptureOpeningBackdrop();
            if(IsDisposed||Disposing)return;
            if(!motionEnabled)ReadyDedicated();
        }
        internal bool IsDedicated {get{return dedicated;}}
        internal int DedicatedVisualRevision {get;private set;}
        bool dedicatedScaled;int dedicatedBaseHeight;Size dedicatedExpected;
        const int CompactDpiTop=192,FullDpiTop=250;
        float dedicatedUiScale=1, dedicatedDpiTop=CompactDpiTop, requestedDpiTop=CompactDpiTop, resizeDpiFrom;
        readonly Timer dedicatedDpiResize=new Timer{Interval=16};
        readonly System.Diagnostics.Stopwatch dedicatedDpiClock=new System.Diagnostics.Stopwatch();
        bool dedicatedDpiHasRows;
        // Only run a secondary geometry transition once the ordinary opening morph
        // has handed off. This avoids recapturing a changed-size target mid-flight.
        internal Action DedicatedLayoutChanged;
        internal void StopDedicatedDpiResize(){dedicatedDpiResize.Stop();dedicatedDpiClock.Stop();}
        void StartDedicatedDpiResize(){
            if(StarLive||!dedicated||context==null||!context.Mouse||!dedicatedReady||IsDisposed)return;
            if(Math.Abs(requestedDpiTop-dedicatedDpiTop)<.01f){ApplyDedicatedDpiTop(requestedDpiTop);return;}
            if(!motionEnabled){ApplyDedicatedDpiTop(requestedDpiTop);return;}
            resizeDpiFrom=dedicatedDpiTop;dedicatedDpiClock.Restart();dedicatedDpiResize.Start();
        }
        void RequestedDedicatedDpiRows(bool hasRows){
            if(StarLive)return;dedicatedDpiHasRows=hasRows;requestedDpiTop=hasRows?FullDpiTop:CompactDpiTop;
            if(dedicatedReady)StartDedicatedDpiResize();
            else if(!hasRows) dpiButtons.Visible=false;
        }
        void ApplyDedicatedDpiTop(float logicalTop){
            dedicatedDpiTop=logicalTop;float s=dedicatedUiScale;
            int top=(int)Math.Round(logicalTop*s);
            SuspendLayout();
            try{
                commonControls[0].Top=top;
                PlaceCommonControls(logicalTop,s);
                int reveal=Math.Max(0,Math.Min((int)Math.Round(54*s),top-dpiButtons.Top-(int)Math.Round(2*s)));
                dpiButtons.Height=Math.Max(1,reveal);
                dpiButtons.Visible=dedicatedDpiHasRows&&reveal>5;
                dedicatedExpected=new Size((int)Math.Round(380*s),(int)Math.Round((logicalTop+CommonHeight)*s));
                if(ClientSize!=dedicatedExpected)ClientSize=dedicatedExpected;
            }finally{ResumeLayout(true);}
            DedicatedVisualRevision++;
            if(DedicatedLayoutChanged!=null)DedicatedLayoutChanged();
            Invalidate();
        }
        int CommonHeight {get{return 142;}}
        void PlaceCommonControls(float top,float s){
            for(int i=2;i<=3;i++)commonControls[i].SetBounds((int)Math.Round((20+(i-2)*174)*s),(int)Math.Round((top+4)*s),(int)Math.Round(166*s),(int)Math.Round(52*s));
            int[] utility={1,4,5,6};
            for(int j=0;j<utility.Length;j++)commonControls[utility[j]].SetBounds((int)Math.Round((20+j*87)*s),(int)Math.Round((top+64)*s),(int)Math.Round(79*s),(int)Math.Round(64*s));
        }
        internal void EnforceDedicatedSize(){if(dedicated && !dedicatedExpected.IsEmpty && ClientSize!=dedicatedExpected)ClientSize=dedicatedExpected;}
        // All mini windows use the liquid-glass 100% reference, independent of widget zoom.
        internal float FitMiniScale(float displayDpi,Size available){
            return Math.Min(displayDpi,Math.Min(available.Width/(380*.90f),available.Height/(dedicatedBaseHeight*.90f)));
        }
        internal void ApplyDedicatedScale(float scale){
            if(!dedicated||dedicatedScaled)return;dedicatedScaled=true;
            scale=Math.Max(.35f,Math.Min(2.5f,scale));

            scale*=.90f; dedicatedUiScale=scale;
            dedicatedExpected=new Size((int)Math.Round(380*scale),(int)Math.Round(dedicatedBaseHeight*scale));
            if(StarLive){StarMiniScale.Apply(starView,dedicatedExpected);ClientSize=dedicatedExpected;return;}
            if(Math.Abs(scale-1)<.001f)return;
            // Explicit DIP conversion avoids WinForms offscreen/monitor autoscale changing geometry twice.
            foreach(Control c in Controls) {
                var b=c.Bounds;c.SetBounds((int)Math.Round(b.X*scale),(int)Math.Round(b.Y*scale),
                    (int)Math.Round(b.Width*scale),(int)Math.Round(b.Height*scale));
                if(c.Font!=null && !(c is QuickDeviceHeader))c.Font=new Font(c.Font.FontFamily,Math.Max(8f,c.Font.Size*scale),c.Font.Style);
            }
            ClientSize=dedicatedExpected;LayoutDedicatedDpiRow();
        }
        internal Action DedicatedClose;
        QuickDeviceHeader dedicatedHeader;
        internal PointF DedicatedRingCenter {get{return new PointF(dedicatedHeader.Left+62*dedicatedHeader.Width/340f,dedicatedHeader.Top+dedicatedHeader.Height/2f);}}
        internal float DedicatedRingRadius {get{return 38*dedicatedHeader.Width/340f;}}
        internal Color DedicatedBackground {get{return bg;}}
        internal int DedicatedLuxuryTheme {get{return luxuryTheme;}}
        bool dedicatedSnapshotSuppressRing;
        internal Bitmap DedicatedBackdropSnapshot(){if(StarLive)return SnapshotDedicated();if(luxuryTheme==0){EnsureAppleMaterial();return appleMaterial==null?null:(Bitmap)appleMaterial.Clone();}EnsureLuxuryBackdrop();return (Bitmap)(luxuryMotionBackdrop??luxuryBackdrop).Clone();}
        internal Bitmap DedicatedRingSnapshot(){
            int r=(int)Math.Ceiling(DedicatedRingRadius+7);var b=new Bitmap(r*2,r*2,System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
            using(var g=Graphics.FromImage(b)){g.SmoothingMode=SmoothingMode.AntiAlias;var p=new PointF(r,r);
                if(luxuryTheme!=0)LuxuryMiniSkin.Ring(g,context,p,DedicatedRingRadius,luxuryTheme);
                else DedicatedPanelArt.Ring(g,context,p,DedicatedRingRadius,1,DedicatedPanelArt.Ink,context.RingAccent.IsEmpty?DedicatedPanelArt.Teal:context.RingAccent);}
            return b;
        }
        internal RectangleF[] DedicatedSections {
            get {
                int split=commonControls[0].Top;
                return new[]{new RectangleF(0,0,Width,dedicatedHeader.Bottom+4),
                    new RectangleF(0,dedicatedHeader.Bottom+4,Width,Math.Max(0,split-dedicatedHeader.Bottom-4)),
                    new RectangleF(0,split,Width,commonControls[4].Top-split),
                    new RectangleF(0,commonControls[4].Top,Width,Height-commonControls[4].Top)};
            }
        }
        Point dedicatedHandoffPointer;
        bool dedicatedActionHoverArmed;
        // WinForms can synthesize MouseEnter when the native panel appears beneath a
        // stationary cursor. Do not let that event darken a common action at handoff.
        internal bool CommonActionHoverAllowed(Point screenPointer){
            if(!dedicated)return true;
            if(!dedicatedReady)return false;
            if(screenPointer!=dedicatedHandoffPointer)dedicatedActionHoverArmed=true;
            return dedicatedActionHoverArmed;
        }
        void ResetDedicatedActionHover(){
            dedicatedHandoffPointer=Cursor.Position;dedicatedActionHoverArmed=false;
            foreach(var control in commonControls){var action=control as QuickActionButton;if(action!=null)action.ResetHandoffHover();}
        }
        internal void ReadyDedicated(){
            if(IsDisposed||Disposing||presentingDedicated)return;
            presentingDedicated=true;
            try{
                ResetDedicatedActionHover();dedicatedReady=true;
                if(!StarLive)ActivateMiniPerimeter(true);
                if(IsDisposed||Disposing)return;
                if(!StarLive)Opacity=1;
                if(IsDisposed||Disposing)return;
                
                if(observeOutside){
                    BringToFront();
                    if(IsDisposed||Disposing)return;
                    Activate();
                    if(IsDisposed||Disposing)return;
                }
                wasDown=(GetAsyncKeyState(1)&0x8000)!=0||(GetAsyncKeyState(2)&0x8000)!=0;
                StartDedicatedDpiResize();
                if(pendingAudioContext!=null){var next=pendingAudioContext;pendingAudioContext=null;SyncDevice(next);}
                StartHostedAudio();
                SyncStarAudio();if(StarLive)PresentStarLive();
            }finally{presentingDedicated=false;}
        }
        // Supply a coherent, complete endpoint/volume snapshot before the first native
        // handle paint and before DedicatedPanelHost captures its initial animation image.
        internal Action AudioWarmInvalidate;
        void InvalidateWarmAudio(){if(AudioWarmInvalidate!=null)AudioWarmInvalidate();}
        internal static QuickAudioPrepared M7NonBlockingAudioStart(Task<QuickAudioPrepared> read,out Task<QuickAudioPrepared> delayed){
            if(read.Status==TaskStatus.RanToCompletion){delayed=null;return read.Result;}
            delayed=read;return QuickAudioPrepared.Unavailable();
        }
        internal void ApplyPreparedAudio(QuickAudioPrepared data){
            if(data==null||outputs==null||IsDisposed)return;
            BeginControlUpdate();
            try{
                var output=data.Output;var input=data.Input;
                snapshot=output.Devices;outputs.Items.Clear();
                if(snapshot!=null)foreach(var d in snapshot.Devices)outputs.Items.Add(d.Name);
                int o=snapshot==null?-1:Array.FindIndex(snapshot.Devices,d=>snapshot.IsCurrent(d.Id));
                outputs.SelectedIndex=o;outputs.Enabled=snapshot!=null&&snapshot.Devices.Length>0;
                status.Text=snapshot==null?"暂未读到播放设备":o<0?outputs.Enabled?"请选择输出设备":"没有可用的播放设备":"当前："+snapshot.Devices[o].Name;
                outputLevelAvailable=o>=0&&output.Level!=null;
                ((QuickVolumeSlider)level).UnknownLevel=!outputLevelAvailable;level.Enabled=mute.Enabled=outputLevelAvailable;
                if(outputLevelAvailable){level.Value=output.Level.Volume;mutedLevel=output.Level.Muted;mute.Text=mutedLevel?"解除静音":"静音";UpdateVolumeStatus();}
                else if(volumeStatus!=null)volumeStatus.Text=dedicated?"—":"输出音量 · 不可读取";
                if(inputs!=null){
                    inputSnapshot=input.Devices;inputs.Items.Clear();
                    if(inputSnapshot!=null)foreach(var d in inputSnapshot.Devices)inputs.Items.Add(d.Name);
                    int i=inputSnapshot==null?-1:Array.FindIndex(inputSnapshot.Devices,d=>inputSnapshot.IsCurrent(d.Id));
                    inputs.SelectedIndex=i;inputs.Enabled=inputSnapshot!=null&&inputSnapshot.Devices.Length>0;
                    inputStatus.Text=inputSnapshot==null?"暂未读到麦克风":i<0?inputs.Enabled?"请选择输入设备":"没有可用的麦克风":"当前："+inputSnapshot.Devices[i].Name;
                    inputLevelAvailable=i>=0&&input.Level!=null;
                    ((QuickVolumeSlider)inputLevel).UnknownLevel=!inputLevelAvailable;inputLevel.Enabled=inputMute.Enabled=inputLevelAvailable;
                    if(inputLevelAvailable){inputLevel.Value=input.Level.Volume;inputMuted=input.Level.Muted;inputMute.Text=inputMuted?"解除静音":"静音";UpdateInputVolumeStatus();}
                    else inputVolumeStatus.Text=dedicated?"—":"输入音量 · 不可读取";
                }
                audioContentStarted=true;DedicatedVisualRevision++;
            }finally{EndControlUpdate();}
        }
        void StartHostedAudio(){
            if(!hostedDedicated||!dedicatedReady||outputs==null||audioContentStarted||audioContentStarting||IsDisposed)return;
            audioContentStarting=true;int epoch=audioUiEpoch;
            PostNative(async delegate{
                try{
                    if(!AudioUiCurrent(epoch))return;
                    await Task.WhenAll(ReloadAudio(),inputs==null?Task.FromResult(0):ReloadInputs());
                    audioContentStarted=AudioUiCurrent(epoch);
                }finally{audioContentStarting=false;if(!audioContentStarted&&dedicatedReady&&!IsDisposed)StartHostedAudio();}
            });
        }
        internal void ConcealDedicated(){ConcealStarLive();ConcealMiniPerimeter();if(dedicatedReady)audioUiEpoch++;dedicatedReady=false;StopDedicatedDpiResize();if(!IsDisposed){ResetDedicatedActionHover();Opacity=0;}}
        internal void DisposeDedicated(){dedicatedForced=true;DedicatedClose=null;CloseWhenReady();}
        internal Bitmap SnapshotDedicated(bool suppressRing=false){
            if(StarLive){var m=starView as V7Mini;var a=starView as V74AudioPanel;if(m!=null)m.SuppressTransitionRocket=suppressRing;if(a!=null)a.SuppressTransitionRocket=suppressRing;try{return StarLiveSnapshot();}finally{if(m!=null)m.SuppressTransitionRocket=false;if(a!=null)a.SuppressTransitionRocket=false;}}dedicatedSnapshotSuppressRing=suppressRing;try{
            using(var raw=new Bitmap(Width,Height)){
                DrawToBitmap(raw,new Rectangle(Point.Empty,raw.Size));var b=new Bitmap(Width,Height,System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
                // Snapshot uses the same antialiased perimeter as the final
                // native pane; never reintroduce the binary native Region.
                using(var hull=BuildMiniSurfaceFrame())
                using(var g=Graphics.FromImage(b)){
                    g.DrawImageUnscaled(hull,0,0);g.SmoothingMode=SmoothingMode.AntiAlias;
                    using(var path=MiniOutline(MiniNativeInset+2))
                    using(var brush=new TextureBrush(raw,WrapMode.TileFlipXY))g.FillPath(brush,path);
                }return b;
            }
            }finally{dedicatedSnapshotSuppressRing=false;}
        }
        internal Bitmap SnapshotAudioWithoutRing(Bitmap full){
            // Only the header changes; the full native panel, particularly its two
            // audio selectors and sliders, need not be drawn a second time.
            if(StarLive)return SnapshotDedicated(true);if(full==null||dedicatedHeader==null)return SnapshotDedicated(true);
            var b=(Bitmap)full.Clone();dedicatedSnapshotSuppressRing=true;
            try{using(var header=new Bitmap(dedicatedHeader.Width,dedicatedHeader.Height)){
                    dedicatedHeader.DrawToBitmap(header,new Rectangle(Point.Empty,header.Size));
                    using(var g=Graphics.FromImage(b)){g.CompositingMode=CompositingMode.SourceCopy;g.DrawImageUnscaled(header,dedicatedHeader.Location);}
                }return b;
            }catch{b.Dispose();throw;}finally{dedicatedSnapshotSuppressRing=false;}
        }
        bool placementSet,openingFinished;
        Rectangle placementWork,placementEntry;
        QuickCenterSide placementSide;
        Point placementPointer;
        int placementGap;
        internal bool OutsideDismissed {get;private set;}
        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern short GetAsyncKeyState(int key);
        readonly Color ink,bg,card,dim; readonly int luxuryTheme; Bitmap luxuryBackdrop,luxuryMotionBackdrop;readonly Timer luxuryMotionTimer=new Timer{Interval=16};readonly GlassMotionTracker luxuryMotion=new GlassMotionTracker();GlassMotionFrame currentLuxuryFrame;readonly System.Diagnostics.Stopwatch luxuryClock=System.Diagnostics.Stopwatch.StartNew();readonly HashSet<Control> luxuryWired=new HashSet<Control>(); Color LuxuryAccent {get{return luxuryTheme==13?StarSkin.Cyan:luxuryTheme==0?DedicatedPanelArt.Teal:LuxuryMiniSkin.Gold(luxuryTheme);}}
        readonly ComboBox outputs;
        readonly Button apply;
        readonly Label status;
        readonly TrackBar level;
        readonly Button mute;
        ComboBox inputs;TrackBar inputLevel;Button inputMute;Label inputStatus,inputVolumeStatus;
        OutputSnapshot inputSnapshot;bool inputMuted,inputApplying,inputLevelAvailable;
        bool AudioDropdownOpen {get{return (starAudio!=null&&(starAudio.Outputs.ChoiceOpen||starAudio.Inputs.ChoiceOpen))||(outputs!=null&&outputs.IsHandleCreated&&outputs.DroppedDown)||(inputs!=null&&inputs.IsHandleCreated&&inputs.DroppedDown);}}
        bool mutedLevel,outputLevelAvailable;
        QuickVolumeDispatch outputDrag,inputDrag;
        bool VolumeDragging {get{return (level is QuickVolumeSlider && ((QuickVolumeSlider)level).Dragging)||(inputLevel is QuickVolumeSlider && ((QuickVolumeSlider)inputLevel).Dragging);}}
        readonly Func<string,Task> audioApplied;
        readonly QuickDeviceContext context;
        readonly QuickAudioActions audioActions;
        readonly Label dpiLabel,volumeStatus;
        readonly FlowLayoutPanel dpiButtons;
        readonly Control[] commonControls;
        bool audioApplying,dpiBusy;
        OutputSnapshot snapshot;
        internal string ContextId {get{return context==null?null:context.Id;}}
        internal void SyncDndState(bool on){if(starDevice!=null){starDevice.DndOn=on;starDevice.Dnd.Active=on;}if(starAudio!=null)starAudio.Dnd.Active=on;foreach(var b in Controls.OfType<QuickActionButton>())if(b.Text.Contains("勿扰"))b.SetToggleState(on);}
        internal void SyncDevice(QuickDeviceContext next){
            if(next==null||context==null||next.Id!=context.Id||IsDisposed)return;
            if(context.Audio&&hostedDedicated&&!dedicatedReady){pendingAudioContext=next;return;}
            if(context.Level==next.Level&&context.Charge==next.Charge&&context.Cached==next.Cached&&context.Name==next.Name&&context.FullName==next.FullName&&context.Transport==next.Transport&&context.RingAccent==next.RingAccent)return;
            context.Level=next.Level;context.Charge=next.Charge;context.Cached=next.Cached;context.Name=next.Name;context.FullName=next.FullName;context.RingAccent=next.RingAccent;context.Transport=next.Transport;
            foreach(var h in Controls.OfType<QuickDeviceHeader>())h.Invalidate();SyncStarDevice();
            DedicatedVisualRevision++;
        }
        internal QuickCenter(string[] rows,bool hidden,bool game,bool dnd,Action visibility,Action gameToggle,
                Action dndToggle,Action refresh,Action open,Func<string,Task> audioNotice,Action restoreInput,Func<Point,bool> entry=null,bool motion=true,Func<OutputSnapshot> loadOutputs=null,QuickDeviceContext context=null,QuickAudioActions audioActions=null,bool observeOutside=true,bool dedicated=false,int luxury=0) {
            bool dark=false;
            try { dark=Equals(Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize",
                "AppsUseLightTheme",1),0); } catch(UnauthorizedAccessException) {} catch(System.Security.SecurityException) {}
            this.dedicated=dedicated; luxuryTheme=dedicated&&(luxury==10||luxury==12||luxury==13)?luxury:0; if(dedicated)dark=false;
            ink=dedicated?DedicatedPanelArt.Ink:dark?Color.WhiteSmoke:Color.FromArgb(27,39,49);
            dim=dark?Color.FromArgb(178,192,196):Color.FromArgb(78,98,104);
            bg=dedicated?DedicatedPanelArt.Light:dark?Color.FromArgb(28,29,33):Color.FromArgb(245,248,251);
            card=dark?Color.FromArgb(46,53,58):Color.White; if(luxuryTheme==13){ink=StarSkin.Pale;dim=StarSkin.Dim;bg=StarSkin.Bg;card=StarSkin.Card;}else if(luxuryTheme!=0){ink=LuxuryMiniSkin.Ink(luxuryTheme);dim=LuxuryMiniSkin.Muted(luxuryTheme);bg=LuxuryMiniSkin.Background(luxuryTheme);card=LuxuryMiniSkin.Card(luxuryTheme);}
            this.context=context; this.observeOutside=observeOutside; this.motionEnabled=motion; this.audioActions=audioActions??new QuickAudioActions(true); audioApplied=audioNotice; entryContains=entry; readOutputs=loadOutputs??new Func<OutputSnapshot>(AudioShortcuts.ReadOutputs);
            Text="几格 · 迷你面板"; StartPosition=FormStartPosition.Manual; ShowInTaskbar=false;
            FormBorderStyle=FormBorderStyle.None; TopMost=true; BackColor=bg; ForeColor=ink; KeyPreview=true;
            AutoScaleMode=dedicated?AutoScaleMode.None:AutoScaleMode.Dpi; Font=new Font("Microsoft YaHei UI",dedicated?9:9);
            DoubleBuffered=true; AutoScroll=!dedicated; int rowCount=Math.Min(5,rows.Length);
            int y=58;
            string heading=context==null?"几格  ·  迷你面板":context.Audio?"音频控制":context.Mouse?"鼠标控制":context.Kind=="keyboard"?"键盘信息":context.Controller?"手柄信息":"设备信息";
            var headingLabel=AddLabel(heading,20,14,316,32,true);
            if(context!=null) {
                var summary=new QuickDeviceHeader(context,ink,dim,card,dedicated);if(dedicated)dedicatedHeader=summary;
                summary.SetBounds(20,54,316,110); Controls.Add(summary);
                y=174;
                if(context.Mouse) {
                    AddLabel("鼠标 DPI",20,y,316,24,true); y+=26;
                    dpiLabel=AddLabel("正在读取 DPI…",20,y,316,27,false); y+=31;
                    dpiButtons=new StableDpiFlow {FlowDirection=FlowDirection.LeftToRight,WrapContents=!dedicated,AutoScroll=true,BackColor=bg};
                    dpiButtons.SetBounds(20,y,316,112); Controls.Add(dpiButtons); y+=118;
                }
            }
            if(context==null || context.Audio) {
            if(context==null) {
            if(rowCount==0) {AddLabel("暂时没有可显示的电量",20,y,316,26,false);y+=26;}
            else {
                foreach(string row in rows.Take(rowCount)) {AddLabel(row,20,y,316,25,false);y+=25;}
                if(rows.Length>rowCount) {AddLabel("还有 "+(rows.Length-rowCount)+" 台，打开控制面板查看",20,y,316,24,false);y+=24;}
            }
            y+=7;
            }
            AddLabel("音频输出",20,y,316,24,true); y+=25;
            outputs=new QuickAudioSelector(dim) {DropDownStyle=ComboBoxStyle.DropDownList,Enabled=false,BackColor=card,ForeColor=ink,AccessibleName="播放设备"};
            outputs.SetBounds(20,y,246,30); Controls.Add(outputs);
            apply=MakeButton("切换",274,y,62,30,null); apply.Enabled=false; apply.Click+=ApplyAudio;
            outputs.SelectedIndexChanged+=delegate {apply.Enabled=snapshot!=null && outputs.SelectedIndex>=0 &&
                !snapshot.IsDefault(snapshot.Devices[outputs.SelectedIndex].Id);};
            // Committed list selections (not programmatic reads) apply immediately.
            if(context!=null && context.Audio) {
                outputs.SelectionChangeCommitted+=ApplyAudio;
                outputs.Width=316;apply.Visible=false;
                outputs.AccessibleName="播放设备 · 选择即切换";
            }
            y+=34;
            status=AddLabel("正在读取 Windows 音频设备…",20,y,316,27,false);
            y+=27;
            if(context!=null && context.Audio) {
                volumeStatus=AddLabel(dedicated?"—":"输出音量",dedicated?216:20,y,dedicated?48:316,dedicated?30:24,true); if(dedicated)volumeStatus.TextAlign=ContentAlignment.MiddleRight;else y+=25;
            }
            level=new QuickVolumeSlider(dim) {Minimum=0,Maximum=100,AutoSize=false,TickStyle=TickStyle.None,Enabled=false,AccessibleName="输出音量"};
            level.SetBounds(20,y,dedicated&&context!=null&&context.Audio?198:246,30);Controls.Add(level);
            level.ValueChanged+=delegate {UpdateVolumeStatus();};
            if(dedicated)((QuickVolumeSlider)level).VolumeInput+=(v,finish)=>SubmitVolume(false,v,finish);
            else{
                level.MouseUp+=async delegate {await CommitLevel(level.Value,null);};
                level.MouseWheel+=async delegate {await CommitLevel(level.Value,null);};
                level.KeyUp+=async delegate(object sender,KeyEventArgs e) {
                    if(e.KeyCode==Keys.Left || e.KeyCode==Keys.Right || e.KeyCode==Keys.Up ||
                        e.KeyCode==Keys.Down || e.KeyCode==Keys.Home || e.KeyCode==Keys.End)
                        await CommitLevel(level.Value,null);
                };
            }
            mute=MakeButton("静音",274,y,62,30,null);mute.Enabled=false;
            mute.Click+=async delegate {await CommitLevel(null,!mutedLevel);};
            y+=38;
            if(context!=null && context.Audio)CreateInputSection(ref y);
            }
            // Every specific device retains all previous common shortcuts. They are
            // not hidden in the discarded legacy mini entry or duplicated above.
            var actions=new List<Control>();
            actions.Add(AddLabel("常用操作",20,y,316,24,true));y+=26;
            actions.Add(MakeButton(hidden?"显示组件":"隐藏组件",20,y,100,34,visibility));
            actions.Add(MakeButton(game?"关闭游戏模式":"开启游戏模式",128,y,100,34,gameToggle));
            actions.Add(MakeButton(dnd?"关闭勿扰":"开启勿扰",236,y,100,34,dndToggle));
            y+=42;
            actions.Add(MakeButton("刷新电量",20,y,100,34,refresh));
            actions.Add(MakeButton("恢复鼠标",128,y,100,34,restoreInput));
            actions.Add(MakeButton("控制面板",236,y,100,34,open));
            y+=42;commonControls=actions.ToArray();
            ClientSize=new Size(PanelWidth,y+12);
            if(dedicated && dedicatedHeader!=null) {
                headingLabel.SetBounds(24,8,luxuryTheme==0?260:205,36);headingLabel.Font=new Font("Microsoft YaHei UI",luxuryTheme==0?15:12,FontStyle.Bold);
                if(luxuryTheme==0){headingLabel.Text=context.Audio?"音频":context.Mouse?"鼠标":context.Kind=="keyboard"?"键盘":context.Controller?"手柄":"设备";var brandLabel=AddLabel("迷你面板",266,14,94,30,false);brandLabel.ForeColor=ink;brandLabel.TextAlign=ContentAlignment.MiddleRight;}
                dedicatedHeader.SetBounds(20,48,340,100);
                if(context.Mouse){
                    var initial=context.InitialDpi;
                    dedicatedDpiHasRows=initial!=null&&initial.Stages.Any(n=>n>0);
                    dedicatedDpiTop=requestedDpiTop=dedicatedDpiHasRows?FullDpiTop:CompactDpiTop;
                    if(initial!=null)dpiLabel.Text=initial.Current<0?initial.Message:(luxuryTheme==0?initial.Current+" DPI":initial.Current+" DPI  ·  "+initial.Message);
                    else if(context.ReadDpi==null)dpiLabel.Text="本设备暂不支持 DPI";
                }
                if(context.Audio){foreach(Control control in Controls)if(control.Top>=174&&control!=dedicatedHeader&&!commonControls.Contains(control))control.Top-=16;}
                int top=context.Mouse?(int)dedicatedDpiTop:context.Audio?commonControls[0].Top-16:158;
                if(context.Mouse){
                    var dpiTitle=Controls.OfType<Label>().First(l=>l.Text=="鼠标 DPI");
                    dpiTitle.SetBounds(28,158,98,31);dpiLabel.SetBounds(130,158,230,31);dpiLabel.TextAlign=ContentAlignment.MiddleRight;
                    dpiButtons.SetBounds(20,194,340,dedicatedDpiHasRows?54:1);dpiButtons.AutoScroll=true;dpiButtons.Visible=dedicatedDpiHasRows;
                    dedicatedDpiResize.Tick+=delegate {
                        float t=Math.Min(1,(float)dedicatedDpiClock.Elapsed.TotalMilliseconds/180f);
                        float eased=t*t*(3-2*t);ApplyDedicatedDpiTop(resizeDpiFrom+(requestedDpiTop-resizeDpiFrom)*eased);
                        if(t>=1){dedicatedDpiResize.Stop();dedicatedDpiClock.Stop();}
                    };
                }
                commonControls[0].SetBounds(23,top,335,1);commonControls[0].Visible=false;commonControls[0].Text="";
                for(int i=1;i<7;i++){
                    var button=commonControls[i];int index=i-1;
                    button.SetBounds(20+(index%3)*116,top+6+(index/3)*46,108,38);button.Font=new Font("Microsoft YaHei UI",9f);
                    
                }
                PlaceCommonControls(top,1);dedicatedBaseHeight=top+CommonHeight;dedicatedExpected=new Size(380,dedicatedBaseHeight);ClientSize=dedicatedExpected;
                Opacity=0;
            }

            if(luxuryTheme==13&&context!=null&&(context.Mouse||context.Kind=="keyboard"||context.Audio))AttachStarLive(hidden,game,dnd,visibility,gameToggle,dndToggle,refresh,open,restoreInput);if(motion && !dedicated)Opacity=.78;
            appear.Tick+=delegate {
                double t=OpeningProgress;
                Opacity=standaloneDedicated?1-Math.Pow(1-t,3):.78+.22*(1-Math.Pow(1-t,3));PlaceAt(t);
                if(t>=1){openingFinished=true;appear.Stop();opening.Stop();PlaceAt(1);if(standaloneDedicated)ReadyDedicated();else if(!dedicated)ActivateMiniPerimeter();}
            };
            monitor.Tick+=delegate {
                bool down=(GetAsyncKeyState(1)&0x8000)!=0 || (GetAsyncKeyState(2)&0x8000)!=0;
                if(down && !wasDown && (!dedicated || dedicatedReady))DismissOutside(Cursor.Position);
                wasDown=down;
            };
            Shown+=delegate {
                FitContents(Screen.FromControl(this).WorkingArea,true);
                if(observeOutside) {
                    if(!filtering){Application.AddMessageFilter(this);filtering=true;}
                    wasDown=(GetAsyncKeyState(1)&0x8000)!=0 || (GetAsyncKeyState(2)&0x8000)!=0;
                    monitor.Start();
                }
                if(motion && (!dedicated||standaloneDedicated)){opening.Restart();PlaceAt(0);appear.Start();}
                else {openingFinished=true;PlaceAt(1);if(!dedicated)ActivateMiniPerimeter();}
                // Native handle ownership remains authoritative even if a previous
                // popup disposed the last WinForms synchronization context.
                PostNative(async delegate {
                    if(context!=null && context.Mouse)await LoadDpi();
                    else if(outputs!=null&&!audioContentStarted){if(hostedDedicated)StartHostedAudio();else{await ReloadAudio();if(inputs!=null&&!IsDisposed)await ReloadInputs();}}
                });
            };
            // Explicit tray opens survive shell focus changes. Outside mouse
            // presses are handled by the monitor and message filter, so this
            // does not leave the tray mini panel permanently pinned.
            Deactivate+=delegate {if(observeOutside && !trayStandalone && !presentingDedicated && (!dedicated || dedicatedReady) && !AudioDropdownOpen && !IsDisposed && !Disposing && !EntryContains(Cursor.Position)){OutsideDismissed=true;CloseWhenReady();}};
            KeyDown+=delegate(object sender,KeyEventArgs e) {if(e.KeyCode==Keys.Escape)CloseWhenReady();};
            Resize+=delegate {ApplyCorners();if(!StarLive)QueueMiniPerimeter();}; LocationChanged+=delegate{if(!StarLive)QueueMiniPerimeter();}; VisibleChanged+=delegate{if(!Visible)ConcealMiniPerimeter();}; ApplyCorners();if(dedicated&&luxuryTheme==0&&motionEnabled){WireAppleHover(this);appleHoverTimer.Tick+=delegate{TickAppleHover();};}if(luxuryTheme!=0&&motionEnabled&&!StarLive){WireLuxuryMove(this);luxuryMotionTimer.Tick+=delegate{RefreshLuxuryMotion();};}
        }
        protected override bool ShowWithoutActivation {get{return !observeOutside || (dedicated&&!dedicatedReady);}}
        static void EnsureNativeContext(){
            if(!(System.Threading.SynchronizationContext.Current is WindowsFormsSynchronizationContext))
                System.Threading.SynchronizationContext.SetSynchronizationContext(new WindowsFormsSynchronizationContext());
        }
        void PostNative(Action action){
            if(IsDisposed||Disposing||!IsHandleCreated)return;
            try{BeginInvoke(new Action(delegate{if(!IsDisposed&&!Disposing){EnsureNativeContext();action();}}));}catch(InvalidOperationException){}
        }
        void BeginControlUpdate(){controlUpdates++;}
        void EndControlUpdate() {
            if(--controlUpdates==0&&StarLive)SyncStarAudio();if(controlUpdates==0 && closeRequested && !IsDisposed) {
                closeRequested=false;
                // Never call Close inside WinForms control handle creation/layout.
                if(IsHandleCreated)try {BeginInvoke(new Action(CloseWhenReady));} catch(InvalidOperationException) {}
            }
        }
        protected override void OnFormClosing(FormClosingEventArgs e) {
            if(controlUpdates>0){e.Cancel=true;closeRequested=true;return;}
            base.OnFormClosing(e);
        }
        internal void CloseWhenReady() {
            if(IsDisposed || Disposing)return;
            if(controlUpdates>0){closeRequested=true;return;}
            if(dedicated&&!dedicatedForced && DedicatedClose!=null){DedicatedClose();return;}
            Close();
        }
        internal double OpeningProgress {get{return !motionEnabled || openingFinished?1:opening.IsRunning?
            Math.Min(1,opening.Elapsed.TotalMilliseconds/190):0;}}
        internal void ConfigurePlacement(Rectangle work,Rectangle entry,QuickCenterSide side,Point pointer,int gap) {
            placementWork=work;placementEntry=entry;placementSide=side;placementPointer=pointer;
            placementGap=Math.Max(3,gap);placementSet=true;PlaceAt(OpeningProgress);
        }
        void PlaceAt(double progress) {
            if(!placementSet || IsDisposed)return;
            var final=QuickCenterPlacement.Place(Size,placementWork,placementPointer,placementEntry,placementSide,placementGap);
            var point=QuickCenterPlacement.OpeningPoint(final,Size,placementWork,placementSide,progress,Math.Max(6,2*placementGap));
            if(Location!=point)Location=point;
        }
        internal void FitContents(Rectangle work,bool visibleOnly) {
            if(dedicated)return; // dedicated DPI has its own deferred, geometry-aware resize path
            var controls=Controls.Cast<Control>().Where(c=>!visibleOnly || c.Visible).ToArray();
            if(controls.Length==0)return;
            int margin=Math.Max(12,controls.Min(c=>Math.Max(0,c.Left)));
            int w=Math.Min(work.Width,controls.Max(c=>c.Right)+margin);
            int h=Math.Min(work.Height,controls.Max(c=>c.Bottom)+margin);
            if(w>0 && h>0 && (ClientSize.Width!=w || ClientSize.Height!=h)) {
                BeginControlUpdate();
                try {ClientSize=new Size(w,h);PlaceAt(OpeningProgress);} finally {EndControlUpdate();}
            }
        }
        bool EntryContains(Point p) {return entryContains!=null && entryContains(p);}
        internal bool DismissOutside(Point p) {
            if(IsDisposed || Disposing || presentingDedicated || !Visible || (dedicated&&!dedicatedReady) || AudioDropdownOpen || Bounds.Contains(p) || EntryContains(p))return false;
            OutsideDismissed=true;CloseWhenReady();return true;
        }
        public bool PreFilterMessage(ref Message m) {
            if(m.Msg==0x0201 || m.Msg==0x00a1 || m.Msg==0x0204 || m.Msg==0x00a4)
                DismissOutside(Cursor.Position);
            return false;
        }
        protected override void Dispose(bool disposing) {
            if(disposing && !cleaned) {
                cleaned=true;DisposeStarLive();DisposeMiniPerimeter();monitor.Stop();appear.Stop();if(outputDrag!=null)outputDrag.Detach();if(inputDrag!=null)inputDrag.Detach();
                if(filtering){Application.RemoveMessageFilter(this);filtering=false;}
                appleHoverTimer.Stop();appleHoverTimer.Dispose();if(appleScene!=null)appleScene.Dispose();if(appleMaterial!=null)appleMaterial.Dispose();appleScene=appleMaterial=null;luxuryMotionTimer.Stop();luxuryMotionTimer.Dispose();if(luxuryMotionBackdrop!=null){luxuryMotionBackdrop.Dispose();luxuryMotionBackdrop=null;}if(luxuryBackdrop!=null){luxuryBackdrop.Dispose();luxuryBackdrop=null;}
                dedicatedDpiResize.Dispose();DedicatedLayoutChanged=null;
                monitor.Dispose();appear.Dispose();
            }
            base.Dispose(disposing);
        }
        Bitmap appleScene,appleMaterial;
        internal void CaptureOpeningBackdrop(IntPtr owner=default(IntPtr)){
            if(luxuryTheme!=0||!dedicated||SystemInformation.HighContrast||IsDisposed||!IsHandleCreated||Opacity>0)return;
            Rectangle bounds;
            using(var sample=MiniBackdropCapture.Capture(Handle,owner,out bounds)){
                if(sample!=null){SetAppleDesignScene(sample);DedicatedVisualRevision++;}
            }
        }
        readonly Timer appleHoverTimer=new Timer{Interval=16};
        readonly GlassMotionTracker appleTracker=new GlassMotionTracker();
        readonly System.Diagnostics.Stopwatch appleClock=System.Diagnostics.Stopwatch.StartNew();
        readonly HashSet<Control> appleWired=new HashSet<Control>();
        internal void ApplePointerMove(PointF p){
            if(appleScene==null||!motionEnabled||!dedicatedReady||IsDisposed||VolumeDragging)return;
            appleTracker.Move(p,ClientSize,appleClock.Elapsed.TotalSeconds);appleHoverTimer.Start();
        }
        internal void ApplePointerLeave(){appleTracker.Leave(appleClock.Elapsed.TotalSeconds);if(appleScene!=null&&motionEnabled)appleHoverTimer.Start();}
        void WireAppleHover(Control c){
            if(!appleWired.Add(c))return;
            c.MouseMove+=delegate(object sender,MouseEventArgs e){ApplePointerMove(PointToClient(c.PointToScreen(e.Location)));};
            c.MouseLeave+=delegate{if(!ClientRectangle.Contains(PointToClient(Cursor.Position)))ApplePointerLeave();};
            c.ControlAdded+=delegate(object sender,ControlEventArgs e){WireAppleHover(e.Control);};
            foreach(Control child in c.Controls)WireAppleHover(child);
        }
        void TickAppleHover(){
            if(IsDisposed||appleScene==null||!dedicatedReady||VolumeDragging){appleHoverTimer.Stop();return;}
            var f=appleTracker.Frame(appleClock.Elapsed.TotalSeconds);SetAppleDesignMotion(f.Pointer,f.Direction,f.Energy);
            if(!appleTracker.NeedsFrame){appleHoverTimer.Stop();SetAppleDesignMotion(PointF.Empty,PointF.Empty,0);}
        }
        PointF applePointer,appleMotion;float appleEnergy;
        internal void SetAppleDesignScene(Bitmap scene){if(appleScene!=null)appleScene.Dispose();appleScene=scene==null?null:(Bitmap)scene.Clone();RefreshAppleMaterial();}
        internal void SetAppleDesignMotion(PointF pointer,PointF motion,float energy){if(luxuryTheme!=0||appleScene==null||!motionEnabled)return;applePointer=pointer;appleMotion=motion;appleEnergy=energy;RefreshAppleMaterial();}
        void EnsureAppleMaterial(){if(dedicated&&luxuryTheme==0&&appleScene!=null&&(appleMaterial==null||appleMaterial.Size!=ClientSize)){RefreshAppleMaterial();}}
        void RefreshAppleMaterial(){if(appleMaterial!=null){appleMaterial.Dispose();appleMaterial=null;}if(dedicated&&luxuryTheme==0&&appleScene!=null&&Width>2&&Height>2)appleMaterial=AppleMiniDesign.Material(appleScene,ClientSize,applePointer,appleMotion,appleEnergy);Invalidate(true);QueueMiniPerimeter();}
        void PaintAppleChild(Graphics g,Control c){EnsureAppleMaterial();if(appleMaterial==null)return;Point offset=PointToClient(c.PointToScreen(Point.Empty));g.DrawImageUnscaled(appleMaterial,-offset.X,-offset.Y);}
        protected override void OnPaintBackground(PaintEventArgs e){
            base.OnPaintBackground(e);if(luxuryTheme==13){StarSkin.Frame(e.Graphics,ClientRectangle,true);}else if(luxuryTheme!=0){EnsureLuxuryBackdrop();if(luxuryBackdrop!=null)e.Graphics.DrawImageUnscaled(luxuryMotionBackdrop??luxuryBackdrop,0,0);}else{EnsureAppleMaterial();if(appleMaterial!=null)e.Graphics.DrawImageUnscaled(appleMaterial,0,0);}
        }
        void EnsureLuxuryBackdrop(){if(luxuryTheme==0||Width<10||Height<10)return;if(luxuryBackdrop==null||luxuryBackdrop.Size!=ClientSize){if(luxuryBackdrop!=null)luxuryBackdrop.Dispose();luxuryBackdrop=LuxuryMiniSkin.Backdrop(ClientSize,luxuryTheme);}}
        void WireLuxuryMove(Control c){
            if(!luxuryWired.Add(c))return;
            c.MouseMove+=delegate(object sender,MouseEventArgs e){if(IsDisposed||!motionEnabled||VolumeDragging)return;var p=PointToClient(c.PointToScreen(e.Location));luxuryMotion.Move(p,ClientSize,luxuryClock.Elapsed.TotalSeconds);luxuryMotionTimer.Start();};
            c.ControlAdded+=delegate(object sender,ControlEventArgs e){WireLuxuryMove(e.Control);};
            foreach(Control child in c.Controls)WireLuxuryMove(child);
        }
        void RefreshLuxuryMotion(){
            if(IsDisposed||!motionEnabled||VolumeDragging){luxuryMotionTimer.Stop();return;}
            var frame=luxuryMotion.Frame(luxuryClock.Elapsed.TotalSeconds);currentLuxuryFrame=frame;
            if(luxuryMotionBackdrop!=null){luxuryMotionBackdrop.Dispose();luxuryMotionBackdrop=null;}
            if(luxuryMotion.NeedsFrame&&frame.Energy>.003f){
                EnsureLuxuryBackdrop();if(luxuryBackdrop!=null){luxuryMotionBackdrop=(Bitmap)luxuryBackdrop.Clone();using(var g=Graphics.FromImage(luxuryMotionBackdrop)){g.SmoothingMode=SmoothingMode.AntiAlias;WidgetArt.MiniLuxuryShimmer(g,new RectangleF(2.4f,2.4f,Width-4.8f,Height-4.8f),24*Width/342f,frame,luxuryTheme);}}
            }else if(!luxuryMotion.NeedsFrame)luxuryMotionTimer.Stop();
            Invalidate(true);QueueMiniPerimeter();
        }
        void PaintCardReflection(Graphics g,Control c,GraphicsPath shape){
            if(luxuryTheme==0||currentLuxuryFrame.Energy<.005f)return;
            var save=g.Save();if(shape!=null)g.SetClip(shape,CombineMode.Intersect);else g.SetClip(c.ClientRectangle,CombineMode.Intersect);
            var offset=PointToClient(c.PointToScreen(Point.Empty));g.TranslateTransform(-offset.X,-offset.Y);
            WidgetArt.MiniLuxuryShimmer(g,new RectangleF(2.4f,2.4f,Width-4.8f,Height-4.8f),24*Width/342f,currentLuxuryFrame,luxuryTheme);g.Restore(save);
        }
        void PaintLuxuryChild(Graphics g,Control c){EnsureLuxuryBackdrop();if(luxuryBackdrop==null)return;Point offset=PointToClient(c.PointToScreen(Point.Empty));g.DrawImage(luxuryMotionBackdrop??luxuryBackdrop,c.ClientRectangle,new Rectangle(offset,c.ClientSize),GraphicsUnit.Pixel);}
        protected override void OnPaint(PaintEventArgs e) {
            base.OnPaint(e);if(StarLive)return;e.Graphics.SmoothingMode=SmoothingMode.AntiAlias; if(luxuryTheme==13){LuxuryMiniSkin.Frame(e.Graphics,ClientRectangle,luxuryTheme);return;}if(luxuryTheme!=0){LuxuryMiniSkin.Frame(e.Graphics,ClientRectangle,luxuryTheme);return;}
            using(var p=MiniOutline(dedicated?1.65f:1.45f))
            using(var pen=new Pen(dedicated?Color.FromArgb(235,Color.White):Color.FromArgb(110,dim),1.1f))e.Graphics.DrawPath(pen,p);
        }
        static GraphicsPath RoundOutline(RectangleF r,float d) {
            d=Math.Max(1,Math.Min(d,Math.Min(r.Width,r.Height)));
            var p=new GraphicsPath();
            p.AddArc(r.Left,r.Top,d,d,180,90);p.AddArc(r.Right-d,r.Top,d,d,270,90);
            p.AddArc(r.Right-d,r.Bottom-d,d,d,0,90);p.AddArc(r.Left,r.Bottom-d,d,d,90,90);
            p.CloseFigure();return p;
        }
        void ApplyCorners() {
            if(Width<2||Height<2)return; if(StarLive){var old=Region;Region=null;if(old!=null)old.Dispose();return;}
            using(var p=MiniOutline(miniPerimeterActive?MiniNativeInset:0)){
                var old=Region;Region=new Region(p);if(old!=null)old.Dispose();
            }
        }
        Label AddLabel(string text,int x,int y,int w,int h,bool title) {
            var l=new Label {Text=text,AutoEllipsis=true,BackColor=dedicated?Color.Transparent:bg,ForeColor=title?ink:dim,TextAlign=ContentAlignment.MiddleLeft,
                Font=title?new Font(Font,FontStyle.Bold):Font};
            l.SetBounds(x,y,w,h);Controls.Add(l);return l;
        }
        Button MakeButton(string text,int x,int y,int w,int h,Action run) {
            var b=new QuickActionButton(dim) {Text=text,FlatStyle=FlatStyle.Flat,ForeColor=ink,BackColor=card};
            b.SetBounds(x,y,w,h);Controls.Add(b);
            if(run!=null){
                if(AppleMiniDesign.IsToggle(text)){
                    b.SetToggleState(AppleMiniDesign.IsOn(text));
                    b.Click+=delegate {b.AnimateToggle(delegate{run();if(text.Contains("游戏模式")&&!IsDisposed)CloseWhenReady();});};
                }else if(text=="刷新电量"||text=="恢复鼠标"){
                    b.Click+=delegate{if(b.StartInPlaceUtility())run();};
                }else if(dedicated&&AppleMiniDesign.HasActionGlyph(text))b.Click+=delegate{b.AnimateUtility(delegate{CloseWhenReady();run();});};else b.Click+=delegate {CloseWhenReady();run();};
            }return b;
        }
        sealed class QuickAudioSelector : ComboBox {
            readonly Color border;
            bool hot;
            internal QuickAudioSelector(Color dim) {
                border=dim;FlatStyle=FlatStyle.Flat;DrawMode=DrawMode.OwnerDrawFixed;
                ItemHeight=24;DropDownHeight=180;IntegralHeight=false;
                SetStyle(ControlStyles.UserPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.AllPaintingInWmPaint,true);
            }
            protected override void OnSelectedIndexChanged(EventArgs e){base.OnSelectedIndexChanged(e);Invalidate();}
            protected override void OnEnabledChanged(EventArgs e){base.OnEnabledChanged(e);Invalidate();}
            protected override void OnGotFocus(EventArgs e){base.OnGotFocus(e);Invalidate();}
            protected override void OnLostFocus(EventArgs e){base.OnLostFocus(e);Invalidate();}
            protected override void OnMouseEnter(EventArgs e){base.OnMouseEnter(e);hot=true;Invalidate();}
            protected override void OnMouseLeave(EventArgs e){base.OnMouseLeave(e);hot=false;Invalidate();}
            protected override void OnPaint(PaintEventArgs e) {
                var g=e.Graphics;g.Clear(Parent==null?SystemColors.Control:Parent.BackColor);var host=FindForm() as QuickCenter;if(host!=null&&host.luxuryTheme==13){host.PaintLuxuryChild(g,this);StarSkin.Box(g,Rectangle.Inflate(ClientRectangle,-2,-2),StarSkin.Card,Enabled?StarSkin.Border:StarSkin.Dark,3);TextRenderer.DrawText(g,Text,Font,ClientRectangle,Enabled?StarSkin.Pale:StarSkin.Dim,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis);return;}if(host!=null){if(host.luxuryTheme!=0)host.PaintLuxuryChild(g,this);else host.PaintAppleChild(g,this);}
                g.SmoothingMode=SmoothingMode.AntiAlias;
                using(var p=RoundOutline(new RectangleF(1,1,Width-2,Height-2),14))
                using(var fill=new SolidBrush(BackColor))
                using(var tone=new SolidBrush(Color.FromArgb(Enabled?(hot?12:0):10,border)))
                using(var outline=new Pen(Color.FromArgb(Focused?150:75,border),1)){
                    g.FillPath(fill,p);g.FillPath(tone,p);g.DrawPath(outline,p);
                }
                var label=SelectedIndex>=0?GetItemText(SelectedItem):Enabled?(AccessibleName!=null&&AccessibleName.Contains("录音")?"选择麦克风":"选择播放设备"):"等待音频设备";
                TextRenderer.DrawText(g,label,Font,new Rectangle(10,0,Math.Max(1,Width-38),Height),
                    Enabled?ForeColor:border,TextFormatFlags.Left|TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|TextFormatFlags.EndEllipsis);
                using(var arrow=new Pen(Enabled?ForeColor:border,1.5f)){
                    arrow.StartCap=arrow.EndCap=LineCap.Round;arrow.LineJoin=LineJoin.Round;
                    float cx=Width-16,cy=Height/2f;
                    g.DrawLines(arrow,new[]{new PointF(cx-4,cy-2),new PointF(cx,cy+2),new PointF(cx+4,cy-2)});
                }
            }
            protected override void OnDrawItem(DrawItemEventArgs e) {
                bool selected=(e.State&DrawItemState.Selected)!=0;
                using(var fill=new SolidBrush(BackColor))e.Graphics.FillRectangle(fill,e.Bounds);
                if(selected)using(var focus=new SolidBrush(Color.FromArgb(35,border)))e.Graphics.FillRectangle(focus,e.Bounds);
                if(e.Index>=0 && e.Index<Items.Count) {
                    var label=GetItemText(Items[e.Index]);
                    Rectangle r=Rectangle.Inflate(e.Bounds,-8,0);
                    TextRenderer.DrawText(e.Graphics,label,Font,r,ForeColor,TextFormatFlags.Left|TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|TextFormatFlags.EndEllipsis);
                }
                if((e.State&DrawItemState.Focus)!=0)e.DrawFocusRectangle();
            }
        }
        sealed class QuickVolumeSlider : TrackBar {
            readonly Color dim;
            internal Action<int,bool> VolumeInput;
            bool unknownLevel;
            internal bool UnknownLevel {get{return unknownLevel;}set{if(unknownLevel!=value){unknownLevel=value;Invalidate();}}}
            internal bool Dragging {get;private set;}
            readonly Timer lensTimer=new Timer{Interval=15};
            readonly System.Diagnostics.Stopwatch lensClock=new System.Diagnostics.Stopwatch();
            float lensPress,lensFrom,lensTarget;
            void AnimateLens(bool down){
                lensTarget=down?1:0;var host=Host;
                if(host==null||!host.motionEnabled){lensPress=lensTarget;Invalidate();return;}
                lensFrom=lensPress;lensClock.Restart();lensTimer.Start();
            }
            void TickLens(){
                float t=Math.Min(1,(float)lensClock.Elapsed.TotalMilliseconds/(lensTarget>0?145:230));
                // Rapid material response then a small elastic release. Pointer position itself stays exact.
                float e=t>=1?1:(float)(1-Math.Exp(-6.5*t)*Math.Cos(8*t));
                lensPress=Math.Max(0,Math.Min(1.08f,lensFrom+(lensTarget-lensFrom)*e));
                Invalidate();if(t>=1){lensPress=lensTarget;lensTimer.Stop();lensClock.Stop();}
            }
            protected override void Dispose(bool disposing){if(disposing){lensTimer.Stop();lensTimer.Dispose();}base.Dispose(disposing);}
            QuickCenter Host {get{return FindForm() as QuickCenter;}}
            bool UseGlass {get{return Host!=null&&Host.dedicated;}}
            Color accent {get{var q=Host;return q!=null&&q.luxuryTheme!=0?q.LuxuryAccent:q!=null&&q.context!=null&&!q.context.RingAccent.IsEmpty?q.context.RingAccent:Color.FromArgb(23,130,110);}}
            internal QuickVolumeSlider(Color border){
                dim=border;
                SetStyle(ControlStyles.UserPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.AllPaintingInWmPaint|ControlStyles.ResizeRedraw,true);
                lensTimer.Tick+=delegate{TickLens();};
            }
            protected override void OnValueChanged(EventArgs e){base.OnValueChanged(e);Invalidate();}
            protected override void OnEnabledChanged(EventArgs e){base.OnEnabledChanged(e);Invalidate();}
            protected override void OnGotFocus(EventArgs e){base.OnGotFocus(e);Invalidate();}
            protected override void OnLostFocus(EventArgs e){base.OnLostFocus(e);Invalidate();}
            RectangleF GlassRail {get{float m=Math.Max(2,Height*.09f);return new RectangleF(m,m,Math.Max(1,Width-2*m),Math.Max(1,Height-2*m));}}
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
                if(UseGlass){
                    int x=(short)(m.LParam.ToInt64()&65535);
                    if(m.Msg==0x0201&&Enabled){if(Host.observeOutside)Focus();Dragging=true;AnimateLens(true);Capture=true;DragAt(x,false);Invalidate();m.Result=IntPtr.Zero;return;}
                    if(m.Msg==0x020a&&Enabled){int delta=(short)((m.WParam.ToInt64()>>16)&65535);if(delta!=0)UserInput(Value+Math.Sign(delta)*Math.Max(1,Math.Abs(delta)/120)*Math.Max(1,SmallChange),true);m.Result=IntPtr.Zero;return;}
                    if(m.Msg==0x0200&&Dragging){DragAt(x,false);m.Result=IntPtr.Zero;return;}
                    if(m.Msg==0x0202&&Dragging){Dragging=false;AnimateLens(false);Capture=false;DragAt(x,true);Invalidate();m.Result=IntPtr.Zero;return;}
                    if(m.Msg==0x0215||m.Msg==0x001f)EndDrag();
                }
                base.WndProc(ref m);
            }
            protected override void OnMouseWheel(MouseEventArgs e){
                if(UseGlass){if(Enabled)UserInput(Value+(e.Delta/120)*Math.Max(1,SmallChange),true);return;}
                base.OnMouseWheel(e);
            }
            protected override void OnKeyDown(KeyEventArgs e){
                if(UseGlass&&Enabled){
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
            void PaintGlass(Graphics g,QuickCenter host){
                if(Width<3||Height<3)return;
                bool gold=host.luxuryTheme!=0;float t=(Value-Minimum)/(float)Math.Max(1,Maximum-Minimum);
                float cy=Height/2f,x=GlassStart+(GlassEnd-GlassStart)*t;
                float h=Math.Max(5,Height*.42f);var rail=new RectangleF(2.5f,cy-h/2,Math.Max(1,Width-5),h);
                float lineWidth=Math.Max(.65f,Height/40f);
                Color a=gold?Color.FromArgb(239,207,147):Tint(accent,Color.Black,accent.GetBrightness()>.57f?.18f:0f,255);
                // Capture the actual child backdrop and rail in one local bitmap. The moving
                // lens magnifies and refracts these pixels rather than painting an opaque thumb.
                using(var scene=new Bitmap(Width,Height,System.Drawing.Imaging.PixelFormat.Format32bppPArgb)){
                    using(var sg=Graphics.FromImage(scene)){
                        sg.Clear(Parent==null?SystemColors.Control:Parent.BackColor);
                        if(gold)host.PaintLuxuryChild(sg,this);else host.PaintAppleChild(sg,this);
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
            protected override void OnPaint(PaintEventArgs e) {
                var g=e.Graphics;var host=Host;
                if(UseGlass){PaintGlass(g,host);return;}
                g.Clear(Parent==null?SystemColors.Control:Parent.BackColor);
                if(host!=null){if(host.luxuryTheme!=0)host.PaintLuxuryChild(g,this);else host.PaintAppleChild(g,this);}
                g.SmoothingMode=SmoothingMode.AntiAlias;
                float left=10,right=Math.Max(left+1,Width-10),legacyY=Height/2f;
                float legacyX=left+(right-left)*(Value-Minimum)/(float)Math.Max(1,Maximum-Minimum);
                using(var rail=new Pen(Color.FromArgb(Enabled?65:40,dim),4)) {rail.StartCap=rail.EndCap=LineCap.Round;g.DrawLine(rail,left,legacyY,right,legacyY);}
                using(var progress=new Pen(Enabled?accent:Color.FromArgb(80,dim),4)){progress.StartCap=progress.EndCap=LineCap.Round;if(legacyX>left)g.DrawLine(progress,left,legacyY,legacyX,legacyY);}
                using(var shadow=new SolidBrush(Color.FromArgb(20,dim)))g.FillEllipse(shadow,legacyX-7,legacyY-6,14,14);
                using(var fill=new SolidBrush(Enabled?Color.White:Color.FromArgb(210,dim)))g.FillEllipse(fill,legacyX-6,legacyY-7,12,12);
                using(var outline=new Pen(Focused?accent:Color.FromArgb(110,dim),Focused?1.5f:1))g.DrawEllipse(outline,legacyX-6,legacyY-7,12,12);
            }
        }
        // The DPI row has native children. Painting a transparent unbuffered parent while they
        // animate can erase the outer edge between child frames. Draw its exact host backdrop
        // in a single buffered paint; do not ask WinForms to replay the parent's paint.
        sealed class StableDpiFlow : FlowLayoutPanel {
            internal StableDpiFlow(){SetStyle(ControlStyles.UserPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.AllPaintingInWmPaint|ControlStyles.ResizeRedraw,true);DoubleBuffered=true;}
            protected override void OnMouseWheel(MouseEventArgs e){
                if(!WrapContents&&HorizontalScroll.Visible){
                    int max=Math.Max(0,HorizontalScroll.Maximum-HorizontalScroll.LargeChange+1);
                    int x=Math.Max(0,Math.Min(max,-AutoScrollPosition.X-(e.Delta/120)*Math.Max(60,ClientSize.Width/2)));
                    AutoScrollPosition=new Point(x,0);return;
                }
                base.OnMouseWheel(e);
            }
                    protected override void OnPaintBackground(PaintEventArgs e){
                var host=FindForm() as QuickCenter;
                e.Graphics.Clear(BackColor);
                if(host!=null){if(host.luxuryTheme!=0)host.PaintLuxuryChild(e.Graphics,this);else host.PaintAppleChild(e.Graphics,this);}
            }
        }
        sealed class QuickActionButton : Button {
            readonly Color border;
            bool hot,down; float hoverAlpha; readonly Timer hoverTimer=new Timer{Interval=16};
            readonly bool stableDpiSlot;
            readonly Timer utilityTimer=new Timer{Interval=16};
            readonly System.Diagnostics.Stopwatch utilityClock=new System.Diagnostics.Stopwatch();
            float utilityPulse,utilityTime;PointF utilityContact=new PointF(.5f,.5f);Action utilityCommit;bool utilityBusy;
            internal bool StartInPlaceUtility(){
                if(utilityBusy)return false;
                AnimateUtility(delegate{});return true;
            }
            internal void AnimateUtility(Action commit){
                if(utilityBusy)return;
                var host=FindForm() as QuickCenter;
                if(host==null||!host.motionEnabled){commit();return;}
                utilityCommit=commit;utilityBusy=true;utilityClock.Restart();utilityTimer.Start();utilityPulse=1;utilityTime=0;Invalidate();
            }
            void TickUtility(){
                float t=Math.Min(1f,(float)utilityClock.Elapsed.TotalMilliseconds/280f);utilityTime=t;
                // Critically damped return with a tiny rebound, never beyond the reserved button bounds.
                utilityPulse=(float)Math.Max(0,Math.Exp(-5.3*t)*Math.Cos(6.5*t));
                Invalidate();
                if(t>=1){utilityTimer.Stop();utilityClock.Stop();utilityBusy=false;utilityPulse=utilityTime=0;Invalidate();var run=utilityCommit;utilityCommit=null;if(run!=null)run();}
            }
            readonly Timer switchTimer=new Timer{Interval=15};
            readonly System.Diagnostics.Stopwatch switchClock=new System.Diagnostics.Stopwatch();
            float switchProgress,switchFrom,switchTo,switchLift,switchStartLift;bool toggleState,toggleBusy;
            Action toggleCommit;
            internal float SwitchProgress {get{return switchProgress;}}
            internal void SetToggleState(bool state){
                toggleState=state;switchProgress=state?1:0;switchLift=0;
                if(AppleMiniDesign.IsToggle(Text)){
                    bool game=Text.Contains("游戏模式");Text=game?(state?"关闭游戏模式":"开启游戏模式"):(state?"关闭勿扰":"开启勿扰");
                    AccessibleName=(game?"游戏模式":"免打扰")+(state?"，已开启":"，已关闭");
                }Invalidate();
            }
            internal void AnimateToggle(Action commit){
                if(toggleBusy)return;
                var host=FindForm() as QuickCenter;
                toggleBusy=true;toggleCommit=commit;switchFrom=switchProgress;switchTo=toggleState?0:1;switchStartLift=switchLift;
                if(host==null||!host.motionEnabled){FinishToggle();return;}
                switchClock.Restart();switchTimer.Start();Invalidate();
            }
            void FinishToggle(){
                switchTimer.Stop();switchClock.Stop();switchProgress=switchTo;switchLift=0;toggleState=switchTo>.5f;toggleBusy=false;
                bool game=Text.Contains("游戏模式");Text=game?(toggleState?"关闭游戏模式":"开启游戏模式"):(toggleState?"关闭勿扰":"开启勿扰");
                AccessibleName=(game?"游戏模式":"免打扰")+(toggleState?"，已开启":"，已关闭");Invalidate();
                var commit=toggleCommit;toggleCommit=null;if(commit!=null)commit();
            }
            internal QuickActionButton(Color dim,bool stableDpiSlot=false) {
                border=dim;this.stableDpiSlot=stableDpiSlot;
                SetStyle(ControlStyles.UserPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.AllPaintingInWmPaint,true);
                if(stableDpiSlot){FlatStyle=FlatStyle.Flat;UseVisualStyleBackColor=false;DoubleBuffered=true;}
                utilityTimer.Tick+=delegate{TickUtility();};switchTimer.Tick+=delegate{
                    float t=Math.Min(1f,(float)switchClock.Elapsed.TotalMilliseconds/380f);
                    // Materialize first, then travel, then settle the optical lens.
                    float p=Math.Max(0,Math.Min(1,(t-.085f)/.69f));float q=p*p*(3-2*p);
                    switchProgress=switchFrom+(switchTo-switchFrom)*q;
                    float rise=Math.Max(0,Math.Min(1,t/.14f));rise=rise*rise*(3-2*rise);
                    float fall=Math.Max(0,Math.Min(1,(t-.63f)/.37f));fall=fall*fall*(3-2*fall);
                    // Separate material and position curves give a soft final rebound without moving the outer card.
                    float reboundPhase=Math.Max(0,Math.Min(1,(t-.86f)/.14f));switchLift=Math.Min(1,(switchStartLift+(1-switchStartLift)*rise)*(1-fall)+.035f*(float)Math.Sin(reboundPhase*Math.PI));
                    Invalidate();if(t>=1)FinishToggle();
                };FlatAppearance.BorderSize=0;hoverTimer.Tick+=delegate{float target=Enabled&&hot?1:0;hoverAlpha+=(target-hoverAlpha)*.23f;if(Math.Abs(hoverAlpha-target)<.012f){hoverAlpha=target;hoverTimer.Stop();}Invalidate();};
            }
            void StartHover(){var h=FindForm() as QuickCenter;if(h!=null&&!h.motionEnabled){hoverAlpha=hot?1:0;Invalidate();return;}hoverTimer.Start();Invalidate();}
            internal void ResetHandoffHover(){hoverTimer.Stop();hot=down=false;hoverAlpha=0;Invalidate();}
            // Explicit pointer coordinates also let the offscreen fixture verify both
            // cases without moving the real mouse or accidentally hovering a control.
            internal void UpdateCommonHover(Point screenPointer){
                if(hot)return;var h=FindForm() as QuickCenter;
                if(!stableDpiSlot&&h!=null&&h.dedicated&&(!RectangleToScreen(ClientRectangle).Contains(screenPointer)||!h.CommonActionHoverAllowed(screenPointer)))return;
                hot=true;StartHover();
            }
            protected override void OnMouseEnter(EventArgs e){base.OnMouseEnter(e);UpdateCommonHover(Cursor.Position);}
            protected override void OnMouseMove(MouseEventArgs e){base.OnMouseMove(e);if(!stableDpiSlot){utilityContact=new PointF(e.X/(float)Math.Max(1,Width),e.Y/(float)Math.Max(1,Height));UpdateCommonHover(PointToScreen(e.Location));Invalidate();}}
            protected override void OnMouseLeave(EventArgs e){base.OnMouseLeave(e);if(!hot&&!down)return;hot=false;down=false;if(!toggleBusy)switchLift=0;StartHover();}
            protected override void Dispose(bool disposing){if(disposing){hoverTimer.Dispose();switchTimer.Dispose();toggleCommit=null;utilityTimer.Dispose();utilityCommit=null;}base.Dispose(disposing);}
            protected override void OnMouseDown(MouseEventArgs e){base.OnMouseDown(e);down=true;if(AppleMiniDesign.IsToggle(Text)&&!toggleBusy)switchLift=1;utilityContact=new PointF(e.X/(float)Math.Max(1,Width),e.Y/(float)Math.Max(1,Height));Invalidate();}
            protected override void OnMouseUp(MouseEventArgs e){base.OnMouseUp(e);down=false;Invalidate();if(AppleMiniDesign.IsToggle(Text)&&IsHandleCreated)BeginInvoke(new Action(delegate{if(!IsDisposed&&!toggleBusy){switchLift=0;Invalidate();}}));}
                    protected override void OnPaintBackground(PaintEventArgs e){if(!stableDpiSlot)base.OnPaintBackground(e);}
            protected override void OnPaint(PaintEventArgs e) {
                e.Graphics.Clear(Parent==null?SystemColors.Control:Parent.BackColor);var host=FindForm() as QuickCenter;if(host!=null){if(host.luxuryTheme!=0)host.PaintLuxuryChild(e.Graphics,this);else host.PaintAppleChild(e.Graphics,this);}
                e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;
                if(host!=null&&host.dedicated&&AppleMiniDesign.HasActionGlyph(Text)){
                    if(AppleMiniDesign.HasActionGlyph(Text)){
                        using(var layer=new Bitmap(Width,Height,System.Drawing.Imaging.PixelFormat.Format32bppPArgb))
                        using(var lg=Graphics.FromImage(layer)){
                            lg.Clear(Parent==null?SystemColors.Control:Parent.BackColor);if(host.luxuryTheme!=0)host.PaintLuxuryChild(lg,this);else host.PaintAppleChild(lg,this);lg.SmoothingMode=SmoothingMode.AntiAlias;
                            AppleMiniDesign.Tile(lg,ClientRectangle,Text,Font,ForeColor,host.luxuryTheme!=0?host.LuxuryAccent:host.context==null?Color.Empty:host.context.RingAccent,hoverAlpha,down,Focused,Enabled,switchProgress,layer,toggleBusy?(switchTo>=switchFrom?1f:-1f):0,utilityPulse,utilityContact,utilityTime,switchLift,host.luxuryTheme);
                            e.Graphics.DrawImageUnscaled(layer,0,0);
                        }
                    }else AppleMiniDesign.Tile(e.Graphics,ClientRectangle,Text,Font,ForeColor,host.context==null?Color.Empty:host.context.RingAccent,hoverAlpha,down,Focused,Enabled,switchProgress);
                    return;
                }
                using(var p=RoundOutline(new RectangleF(1,1,Width-2,Height-2),stableDpiSlot?Height-2:14))
                using(var fill=new SolidBrush(host!=null&&host.dedicated&&AppleMiniDesign.HasActionGlyph(Text)?Color.FromArgb(225,BackColor):BackColor))
                using(var tint=new SolidBrush(Color.FromArgb(Enabled?(down?56:(int)(32*hoverAlpha)):12,host!=null&&host.luxuryTheme!=0?host.LuxuryAccent:border)))
                using(var outline=new Pen(Color.FromArgb(Focused?180:38+(int)(145*hoverAlpha),host!=null&&host.luxuryTheme!=0?host.LuxuryAccent:border),1)) {
                    e.Graphics.FillPath(fill,p);e.Graphics.FillPath(tint,p);if(host!=null&&host.luxuryTheme!=0)host.PaintCardReflection(e.Graphics,this,p);
                    if(stableDpiSlot||!(FindForm() is QuickCenter) || !((QuickCenter)FindForm()).dedicated || ((QuickCenter)FindForm()).luxuryTheme!=0)e.Graphics.DrawPath(outline,p);
                }
                string shownText=host!=null&&host.dedicated?Text=="开启游戏模式"?"游戏模式":Text=="关闭游戏模式"?"关闭游戏":Text:Text;Rectangle textBounds=ClientRectangle;if(host!=null&&host.dedicated&&AppleMiniDesign.HasActionGlyph(Text)){int glyph=Math.Max(13,Math.Min(19,Height/2));int tw=TextRenderer.MeasureText(shownText,Font,Size.Empty,TextFormatFlags.NoPadding|TextFormatFlags.SingleLine).Width;int left=Math.Max(5,(Width-glyph-5-tw)/2);AppleMiniDesign.ActionGlyph(e.Graphics,Text,new RectangleF(left,(Height-glyph)/2f,glyph,glyph),host.luxuryTheme!=0?host.LuxuryAccent:ForeColor);textBounds=new Rectangle(left+glyph+5,0,Math.Max(1,Width-left-glyph-7),Height);}TextRenderer.DrawText(e.Graphics,shownText,Font,textBounds,Enabled || (FindForm() is QuickCenter && ((QuickCenter)FindForm()).dedicated && BackColor==((QuickCenter)FindForm()).LuxuryAccent)?ForeColor:border,
                    TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|TextFormatFlags.EndEllipsis);
            }
        }
        sealed class QuickDeviceHeader : Control {
            readonly QuickDeviceContext c;readonly Color ink,dim,body;readonly bool dedicated;
            readonly ToolTip titleTip=new ToolTip {ShowAlways=true,AutoPopDelay=6500};
            readonly Timer titleHoverDelay=new Timer {Interval=450};
            bool titleHovered;internal bool TitleHoverActive {get{return titleHovered;}}
            static readonly Color Accent=Color.FromArgb(33,145,117);
            string TitleText {get{return c.Audio?"音频":String.IsNullOrWhiteSpace(c.Name)?"未命名设备":c.Name;}}
            string FullTitle {get{return c.Audio?"音频":String.IsNullOrWhiteSpace(c.FullName)?TitleText:c.FullName;}}
            Rectangle TitleBounds(){
                if(dedicated){float k=Width/340f;return new Rectangle((int)(118*k),(int)(17*k),Math.Max(1,(int)((c.HasDisplayLevel?128:210)*k)),Math.Max(1,(int)(32*k)));}
                float sc=Math.Max(.75f,Width/316f);int x=(int)((14+58+14)*sc);return new Rectangle(x,(int)(16*sc),Math.Max(1,Width-x-(int)(12*sc)),(int)(28*sc));
            }
            Font TitleFont(){return new Font("Microsoft YaHei UI",dedicated?Math.Max(9,11*Width/340f):12,FontStyle.Bold);}
            bool ShowNameOnHover(){
                if(FullTitle!=TitleText)return true;
                using(var f=TitleFont())return TextRenderer.MeasureText(TitleText,f,Size.Empty,TextFormatFlags.SingleLine|TextFormatFlags.NoPrefix).Width>TitleBounds().Width;
            }
            void SetTitleHover(bool hot){
                if(hot==titleHovered)return;titleHovered=hot;
                titleHoverDelay.Stop();
                if(hot)titleHoverDelay.Start();else titleTip.Hide(this);
            }
            protected override void OnMouseMove(MouseEventArgs e){
                base.OnMouseMove(e);var host=FindForm() as QuickCenter;
                SetTitleHover((host==null||!dedicated||host.dedicatedReady)&&TitleBounds().Contains(e.Location)&&ShowNameOnHover());
            }
            protected override void OnMouseLeave(EventArgs e){SetTitleHover(false);base.OnMouseLeave(e);}
            protected override void OnMouseDown(MouseEventArgs e){SetTitleHover(false);base.OnMouseDown(e);}
            protected override void Dispose(bool disposing){if(disposing){titleHoverDelay.Dispose();titleTip.Dispose();}base.Dispose(disposing);}
            internal QuickDeviceHeader(QuickDeviceContext context,Color text,Color muted,Color card,bool dedicated=false) {
                this.dedicated=dedicated;c=context;ink=text;dim=muted;body=card;SetStyle(ControlStyles.UserPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.AllPaintingInWmPaint,true);
                AccessibleName=TitleText+" "+c.LevelText+" "+c.StateText;
                AccessibleDescription=FullTitle;
                titleHoverDelay.Tick+=delegate {
                    titleHoverDelay.Stop();
                    if(!titleHovered||IsDisposed||!Visible)return;
                    var r=TitleBounds();titleTip.Show(FullTitle,this,new Point(r.Left,r.Bottom+2),6500);
                };
            }
            protected override void OnPaint(PaintEventArgs e) {
                var g=e.Graphics;g.Clear(Parent==null?body:Parent.BackColor);var host=FindForm() as QuickCenter;if(host!=null){if(host.luxuryTheme!=0)host.PaintLuxuryChild(g,this);else host.PaintAppleChild(g,this);}g.SmoothingMode=SmoothingMode.AntiAlias;
                using(var p=RoundOutline(new RectangleF(1,1,Width-2,Height-2),22))
                using(var fill=new SolidBrush(host!=null&&host.dedicated&&host.luxuryTheme==0?Color.FromArgb(229,body):body)){g.FillPath(fill,p);if(host!=null&&host.dedicated&&host.luxuryTheme==0)using(var pen=new Pen(Color.FromArgb(43,109,131,143),.8f))g.DrawPath(pen,p);} var q=FindForm() as QuickCenter;int luxury=q==null?0:q.luxuryTheme;if(luxury!=0){LuxuryMiniSkin.Header(g,ClientRectangle,luxury);using(var clip=RoundOutline(new RectangleF(1,1,Width-2,Height-2),22))q.PaintCardReflection(g,this,clip);}
                if(dedicated){
                    float k=Width/340f;
                    if(q==null||!q.dedicatedSnapshotSuppressRing){if(luxury!=0)LuxuryMiniSkin.Ring(g,c,new PointF(62*k,Height/2f),38*k,luxury);else DedicatedPanelArt.Ring(g,c,new PointF(62*k,Height/2f),38*k,1,DedicatedPanelArt.Ink,c.RingAccent.IsEmpty?DedicatedPanelArt.Teal:c.RingAccent);}
                    int x0=(int)(118*k);
                    using(var titleFont=TitleFont())
                    using(var valueFont=new Font(luxury!=0?"Georgia":"Microsoft YaHei UI",Math.Max(13,18*k),FontStyle.Bold))
                    using(var detailFont=new Font("Microsoft YaHei UI",Math.Max(8,8.5f*k))){
                        TextRenderer.DrawText(g,TitleText,titleFont,TitleBounds(),ink,TextFormatFlags.SingleLine|TextFormatFlags.EndEllipsis|TextFormatFlags.VerticalCenter|TextFormatFlags.NoPrefix);
                        string state=c.Audio?c.StateText:c.F1?"鼠标活动确认在线 · 电量未知":c.Controller&&c.Cached?"连接状态未知 · 电量未知":c.Cached&&c.HasDisplayLevel?"上次读数 · 当前状态未知":(String.IsNullOrEmpty(c.Transport)?"已连接":c.Transport+" · 已连接")+"\n"+c.StateText;
                        TextRenderer.DrawText(g,state,detailFont,new Rectangle(x0,(int)(51*k),(int)(210*k),(int)(44*k)),luxury!=0?LuxuryMiniSkin.Muted(luxury):Color.FromArgb(63,76,84),TextFormatFlags.WordBreak|TextFormatFlags.EndEllipsis|TextFormatFlags.VerticalCenter);
                        if(c.HasDisplayLevel)TextRenderer.DrawText(g,c.LevelText,valueFont,new Rectangle((int)(247*k),(int)(17*k),(int)(82*k),(int)(32*k)),ink,TextFormatFlags.SingleLine|TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.NoPadding);
                    }return;
                }
                float sc=Math.Max(.75f,Width/316f);
                float size=58*sc, top=Math.Max(10*sc,(Height-size)/2f),left=14*sc;
                using(var rail=new Pen(Color.FromArgb(38,dim),4*sc))g.DrawEllipse(rail,left,top,size,size);
                int percent;
                if(c.HasDisplayPercent &&
                    Int32.TryParse(c.Level.TrimEnd('%'),out percent) && percent>=0 && percent<=100) {
                    using(var ring=new Pen(c.Cached?Color.FromArgb(146,146,146):!c.RingAccent.IsEmpty?c.RingAccent:c.Charge=="充电中"?Accent:percent<=10?Color.FromArgb(213,90,92):Accent,4*sc)){
                        ring.StartCap=ring.EndCap=LineCap.Round;
                        if(percent>0)g.DrawArc(ring,left,top,size,size,-90,Math.Min(359.9f,percent*3.6f));
                    }
                }
                var labelColor=c.F1 || c.Cached?dim:ink;
                using(var font=new Font("Microsoft YaHei UI",11,FontStyle.Bold))
                    TextRenderer.DrawText(g,c.LevelText,font,new Rectangle((int)left+2,(int)top+2,(int)size-4,(int)size-4),labelColor,
                        TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|TextFormatFlags.NoPadding);
                int x=(int)(left+size+14*sc), w=Math.Max(1,Width-x-(int)(12*sc));
                using(var title=new Font("Microsoft YaHei UI",12,FontStyle.Bold))
                    TextRenderer.DrawText(g,TitleText,title,TitleBounds(),ink,TextFormatFlags.SingleLine|TextFormatFlags.EndEllipsis|TextFormatFlags.VerticalCenter|TextFormatFlags.NoPrefix);
                using(var detail=new Font("Microsoft YaHei UI",8.8f)) {
                    TextRenderer.DrawText(g,c.StateText,detail,new Rectangle(x,(int)(44*sc),w,(int)(36*sc)),dim,TextFormatFlags.WordBreak|TextFormatFlags.EndEllipsis);
                    TextRenderer.DrawText(g,c.F1?"鼠标活动确认在线":String.IsNullOrWhiteSpace(c.Transport)?"连接信息未知":c.Transport,
                        detail,new Rectangle(x,(int)(82*sc),w,(int)(20*sc)),dim,TextFormatFlags.SingleLine|TextFormatFlags.EndEllipsis|TextFormatFlags.VerticalCenter);
                }
            }
        }
        async Task LoadDpi() {
            if(IsDisposed||Disposing||context==null || context.ReadDpi==null || dpiLabel==null || dpiBusy)return;
            if(InvokeRequired){PostNative(async delegate{await LoadDpi();});return;}
            EnsureNativeContext();dpiBusy=true;
            QuickDpiState state;
            try {state=await context.ReadDpi();}
            catch(InvalidOperationException){state=QuickDpiState.Empty("暂未读到 DPI");}
            if(IsDisposed||Disposing)return;
            if(InvokeRequired){PostNative(delegate{dpiBusy=false;ShowDpiState(state);});return;}
            dpiBusy=false;ShowDpiState(state);
        }
        void LayoutDedicatedDpiRow(){
            if(!dedicated||dpiButtons==null)return;
            int count=dpiButtons.Controls.Count;bool overflow=count>4;
            float scale=Math.Max(.6f,dedicatedUiScale);
            int gap=Math.Max(3,(int)Math.Round(6*scale));
            int width=Math.Max(26,(dpiButtons.Width-4*gap-4)/4);
            int fullHeight=(int)Math.Round(54*scale);
            int buttonHeight=Math.Max(16,Math.Min((int)Math.Round(42*scale),fullHeight-(overflow?SystemInformation.HorizontalScrollBarHeight:0)-3));
            dpiButtons.WrapContents=false;
            dpiButtons.AutoScroll=overflow;
            foreach(Control button in dpiButtons.Controls){
                button.Margin=new Padding(0,0,gap,0);
                button.Size=new Size(width,buttonHeight);
            }
            dpiButtons.AccessibleDescription=overflow?"所有DPI档位同一行，可横向滚动查看更多":"DPI档位横向排列";
        }
        void ShowDpiState(QuickDpiState data) {
            if(IsDisposed || Disposing || dpiLabel==null)return;
            if(InvokeRequired){PostNative(delegate{ShowDpiState(data);});return;}
            if(data==null)data=QuickDpiState.Empty("暂未读到 DPI");if(starDevice!=null){starDevice.SetLiveDpi(data);DedicatedVisualRevision++;return;}
            string caption=data.Current<0?data.Message:(dedicated&&luxuryTheme==0?data.Current+" DPI":data.Current+" DPI  ·  "+data.Message);
            BeginControlUpdate();
            try {
            float scale=Math.Max(.75f,dpiButtons.Width/(dedicated?340f:316f));
            dpiButtons.SuspendLayout();
            foreach(Control prior in dpiButtons.Controls.Cast<Control>().ToArray()) prior.Dispose();
            for(int i=0;i<data.Stages.Length;i++) {
                int index=i;if(data.Stages[i]<1)continue;
                bool selected=data.ActiveIndex>=0?data.ActiveIndex==i:data.Stages[i]==data.Current;
                var button=new QuickActionButton(dim,true) {Text=data.Stages[i]+" DPI",Width=(int)(146*scale),Height=(int)(30*scale),
                    Margin=new Padding((int)scale,(int)scale,(int)(6*scale),(int)(6*scale)),BackColor=selected?Color.FromArgb(218,240,232):card,ForeColor=ink,
                    Enabled=data.Writable && !selected,AccessibleName=data.Stages[i]+" DPI"};
                if(dedicated) {
                    button.Text=data.Stages[i].ToString();button.Font=new Font("Microsoft YaHei UI",10.5f,FontStyle.Bold);button.Width=Math.Max(36,(dpiButtons.ClientSize.Width-(data.Stages.Length>4?SystemInformation.VerticalScrollBarWidth:0)-4*((int)(1*scale)+(int)(5*scale))-4)/4);button.Height=(int)(42*scale);
                    button.Margin=new Padding((int)(1*scale),0,(int)(5*scale),(int)(4*scale));
                    button.BackColor=selected?LuxuryAccent:card;button.ForeColor=selected?(luxuryTheme!=0?bg:Color.White):ink;
                } else if(selected)button.Text=data.Stages[i]+" DPI  ✓";
                button.Click+=async delegate {await CommitDpi(index);};
                dpiButtons.Controls.Add(button);
            }
            int count=dpiButtons.Controls.Count;
            if(dedicated)LayoutDedicatedDpiRow();
            int h=(int)(Math.Min(112,((count+1)/2)*37)*scale);
            if(!dedicated){dpiButtons.Height=Math.Max(1,h);dpiButtons.Visible=count>0;}
            else dpiButtons.Visible=count>0&&dedicatedDpiTop>CompactDpiTop+.1f;
            if(!dedicated && commonControls!=null && commonControls.Length!=0) {
                int top=dpiButtons.Top+h+(int)((h==0?3:8)*scale);
                int dy=top-commonControls[0].Top;
                foreach(Control action in commonControls)action.Top+=dy;
            }
            dpiButtons.ResumeLayout();
            FitContents(Screen.FromControl(this).WorkingArea,true);
            dpiLabel.Text=caption;
            if(dedicated){DedicatedVisualRevision++;RequestedDedicatedDpiRows(count>0);}
            } finally{EndControlUpdate();}
        }
        void UpdateVolumeStatus() {
            if(volumeStatus!=null && level!=null)
                volumeStatus.Text=dedicated?level.Value+"%":"输出音量  "+level.Value+"%"+(mutedLevel?" · 静音":"");
        }
        async Task CommitDpi(int index) {
            if(dpiBusy || context==null || context.ApplyDpi==null)return;
            EnsureNativeContext();dpiBusy=true;dpiButtons.Enabled=false;
            QuickDpiState result;
            try {result=await context.ApplyDpi(index);}
            catch(InvalidOperationException){result=QuickDpiState.Empty("未确认切换");}
            finally {dpiBusy=false;}
            if(IsDisposed||Disposing)return;
            if(InvokeRequired){PostNative(async delegate{dpiButtons.Enabled=true;ShowDpiState(result);if(result!=null && result.Refresh)await LoadDpi();});return;}
            dpiButtons.Enabled=true;ShowDpiState(result);
            if(result!=null && result.Refresh)await LoadDpi();
        }
        // Capture endpoint settings only. No meter, audio stream, microphone samples or polling.
        void CreateInputSection(ref int y) {
            AddLabel("麦克风输入",20,y,316,24,true);y+=25;
            inputs=new QuickAudioSelector(dim){DropDownStyle=ComboBoxStyle.DropDownList,Enabled=false,BackColor=card,ForeColor=ink,AccessibleName="录音设备 · 选择即切换"};
            inputs.SetBounds(20,y,316,30);Controls.Add(inputs);inputs.SelectionChangeCommitted+=ApplyInput;y+=34;
            inputStatus=AddLabel("正在读取 Windows 输入设备…",20,y,316,27,false);y+=27;
            inputVolumeStatus=AddLabel(dedicated?"—":"输入音量",dedicated?216:20,y,dedicated?48:316,dedicated?30:22,true);if(dedicated)inputVolumeStatus.TextAlign=ContentAlignment.MiddleRight;else y+=23;
            inputLevel=new QuickVolumeSlider(dim){Minimum=0,Maximum=100,AutoSize=false,TickStyle=TickStyle.None,Enabled=false,AccessibleName="输入音量"};
            inputLevel.SetBounds(20,y,dedicated?198:246,30);Controls.Add(inputLevel);
            inputLevel.ValueChanged+=delegate {UpdateInputVolumeStatus();};
            if(dedicated)((QuickVolumeSlider)inputLevel).VolumeInput+=(v,finish)=>SubmitVolume(true,v,finish);
            else{
                inputLevel.MouseUp+=async delegate {await CommitInputLevel(inputLevel.Value,null);};
                inputLevel.MouseWheel+=async delegate {await CommitInputLevel(inputLevel.Value,null);};
                inputLevel.KeyUp+=async delegate(object sender,KeyEventArgs e){
                    if(e.KeyCode==Keys.Left||e.KeyCode==Keys.Right||e.KeyCode==Keys.Up||e.KeyCode==Keys.Down||e.KeyCode==Keys.Home||e.KeyCode==Keys.End)
                        await CommitInputLevel(inputLevel.Value,null);
                };
            }
            inputMute=MakeButton("静音",274,y,62,30,null);inputMute.AccessibleName="麦克风静音";inputMute.Enabled=false;
            inputMute.Click+=async delegate {await CommitInputLevel(null,!inputMuted);};y+=38;
        }
        void UpdateInputVolumeStatus(){
            if(inputVolumeStatus!=null&&inputLevel!=null)
                inputVolumeStatus.Text=dedicated?inputLevel.Value+"%":"输入音量  "+inputLevel.Value+"%"+(inputMuted?" · 静音":"");
        }
        async Task ReloadInputs(){
            int epoch=audioUiEpoch;OutputSnapshot read=null;
            try{read=await Task.Run(audioActions.ReadInputs);}
            catch(System.Runtime.InteropServices.COMException){}catch(InvalidOperationException){}
            if(!AudioUiCurrent(epoch)||inputs==null)return;
            int index=-1;
            BeginControlUpdate();
            try{
                inputs.Items.Clear();inputSnapshot=read;inputLevelAvailable=false;inputLevel.Enabled=inputMute.Enabled=false;
                if(read==null||read.Devices.Length==0){inputStatus.Text="没有可用的麦克风";inputs.Enabled=false;inputLevel.Enabled=inputMute.Enabled=false;}
                else{
                    foreach(var d in read.Devices)inputs.Items.Add(d.Name);
                    inputs.Enabled=!inputApplying;index=Array.FindIndex(read.Devices,d=>read.IsCurrent(d.Id));inputs.SelectedIndex=index;
                    inputStatus.Text=index<0?"请选择输入设备":"当前："+read.Devices[index].Name;
                    if(index<0)inputLevel.Enabled=inputMute.Enabled=false;
                }
            }finally{EndControlUpdate();if(dedicated)DedicatedVisualRevision++;}
            if(!IsDisposed&&!closeRequested&&index>=0)await ReadInputLevel(read.Devices[index].Id);
        }
        async Task ReadInputLevel(string id){
            int epoch=audioUiEpoch;EndpointLevel value=null;
            try{value=await Task.Run(()=>audioActions.ReadInputLevel(id));}
            catch(System.Runtime.InteropServices.COMException){}catch(InvalidOperationException){}
            if(!AudioUiCurrent(epoch))return;
            BeginControlUpdate();
            try{
                if(value!=null&&inputSnapshot!=null&&inputSnapshot.IsCurrent(id)){
                    ((QuickVolumeSlider)inputLevel).UnknownLevel=false;inputLevel.Value=Math.Max(0,Math.Min(100,value.Volume));inputMuted=value.Muted;
                    inputMute.Text=inputMuted?"解除静音":"静音";UpdateInputVolumeStatus();inputLevelAvailable=true;inputLevel.Enabled=inputMute.Enabled=!inputApplying;
                }else{inputLevelAvailable=false;((QuickVolumeSlider)inputLevel).UnknownLevel=true;inputLevel.Enabled=inputMute.Enabled=false;inputVolumeStatus.Text=dedicated?"—":"输入音量 · 不可读取";}
            }finally{EndControlUpdate();if(dedicated)DedicatedVisualRevision++;}
        }
        void SubmitVolume(bool recording,int value,bool finish){
            if(IsDisposed||Disposing)return;
            var state=recording?inputSnapshot:snapshot;
            var slider=recording?inputLevel:level;
            if(state==null||slider==null||!slider.Enabled||(recording?inputApplying:audioApplying))return;
            var current=state.Devices.FirstOrDefault(d=>state.IsCurrent(d.Id));if(current==null)return;
            EnsureNativeContext();
            var queue=recording?inputDrag:outputDrag;
            if(queue==null){
                Func<string,int,bool> write=recording?audioActions.DragInputLevel:audioActions.DragOutputLevel;
                if(write==null)write=recording?(Func<string,int,bool>)((id,v)=>audioActions.SetInputLevel(id,v,null)):((id,v)=>audioActions.SetLevel(id,v,null));
                queue=new QuickVolumeDispatch(write,recording?audioActions.ReadInputLevel:audioActions.ReadLevel,
                    busy=>{
                        if(!AudioUiCurrent(audioUiEpoch))return;
                        if(recording){inputs.Enabled=!busy&&inputSnapshot!=null&&inputSnapshot.Devices.Length>0;inputMute.Enabled=!busy&&inputLevelAvailable;}
                        else{outputs.Enabled=!busy&&snapshot!=null&&snapshot.Devices.Length>0;mute.Enabled=!busy&&outputLevelAvailable;}
                    },
                    (id,actual,ok)=>{
                        InvalidateWarmAudio();if(!AudioUiCurrent(audioUiEpoch))return;
                        var currentState=recording?inputSnapshot:snapshot;
                        if(currentState==null||!currentState.IsCurrent(id))return;
                        if(actual==null||actual.Volume<0){
                            ((QuickVolumeSlider)slider).UnknownLevel=true;slider.Enabled=false;
                            if(recording){inputLevelAvailable=false;inputVolumeStatus.Text="—";inputStatus.Text="未确认输入音量变化";}
                            else{outputLevelAvailable=false;if(volumeStatus!=null)volumeStatus.Text="—";status.Text="未确认音量变化";}
                        }else{
                            ((QuickVolumeSlider)slider).UnknownLevel=false;slider.Value=Math.Max(0,Math.Min(100,actual.Volume));
                            var currentName=currentState.Devices.First(d=>currentState.IsCurrent(d.Id)).Name;
                            if(recording){inputMuted=actual.Muted;inputMute.Text=inputMuted?"解除静音":"静音";UpdateInputVolumeStatus();inputStatus.Text=ok?"当前："+currentName:"未确认输入音量变化";}
                            else{mutedLevel=actual.Muted;mute.Text=mutedLevel?"解除静音":"静音";UpdateVolumeStatus();status.Text=ok?"当前："+currentName:"未确认音量变化";}
                        }
                    });
                if(recording)inputDrag=queue;else outputDrag=queue;
            }
            InvalidateWarmAudio();queue.Submit(current.Id,value,finish);
        }
        async Task CommitInputLevel(int? volume,bool? muted){
            if(inputApplying||(inputDrag!=null&&inputDrag.Busy)||inputSnapshot==null||!inputLevel.Enabled||!inputMute.Enabled)return;
            var current=inputSnapshot.Devices.FirstOrDefault(d=>inputSnapshot.IsCurrent(d.Id));if(current==null)return;
            InvalidateWarmAudio();inputApplying=true;inputs.Enabled=inputLevel.Enabled=inputMute.Enabled=false;
            bool ok=false;
            try{
                try{ok=await Task.Run(()=>audioActions.SetInputLevel(current.Id,volume,muted));}
                catch(System.Runtime.InteropServices.COMException){}catch(InvalidOperationException){}
                InvalidateWarmAudio();if(!AudioUiCurrent(audioUiEpoch))return;await ReloadInputs();
                if(AudioUiCurrent(audioUiEpoch)&&!ok)inputStatus.Text="未确认输入音量变化";
            }finally{inputApplying=false;if(AudioUiCurrent(audioUiEpoch)){inputs.Enabled=inputSnapshot!=null&&inputSnapshot.Devices.Length>0;inputLevel.Enabled=inputMute.Enabled=inputLevelAvailable;if(dedicated)DedicatedVisualRevision++;}}
        }
        async void ApplyInput(object sender,EventArgs e){
            if(inputApplying||(inputDrag!=null&&inputDrag.Busy)||inputSnapshot==null||inputs.SelectedIndex<0||inputs.SelectedIndex>=inputSnapshot.Devices.Length)return;
            var selected=inputSnapshot.Devices[inputs.SelectedIndex];if(inputSnapshot.IsDefault(selected.Id))return;
            InvalidateWarmAudio();inputApplying=true;inputs.Enabled=inputLevel.Enabled=inputMute.Enabled=false;inputStatus.Text="正在切换麦克风…";
            try{
                bool ok=false;
                try{ok=await Task.Run(()=>audioActions.SelectInput(selected.Id));}
                catch(System.Runtime.InteropServices.COMException){}catch(InvalidOperationException){}
                InvalidateWarmAudio();if(!AudioUiCurrent(audioUiEpoch))return;await ReloadInputs();if(AudioUiCurrent(audioUiEpoch)&&!ok)inputStatus.Text="切换未确认，保留实际输入";
            }finally{inputApplying=false;if(AudioUiCurrent(audioUiEpoch)){inputs.Enabled=inputSnapshot!=null&&inputSnapshot.Devices.Length>0;inputLevel.Enabled=inputMute.Enabled=inputLevelAvailable;if(dedicated)DedicatedVisualRevision++;}}
        }
        async Task ReloadAudio() {
            int epoch=audioUiEpoch;OutputSnapshot read=null;
            try {read=await Task.Run(readOutputs);}
            catch(System.Runtime.InteropServices.COMException) {} catch(InvalidOperationException) {}
            if(!AudioUiCurrent(epoch))return;
            int index=-1;
            BeginControlUpdate();
            try {
                outputs.Items.Clear(); snapshot=read;outputLevelAvailable=false;level.Enabled=mute.Enabled=false;
                if(read==null || read.Devices.Length==0) {status.Text="没有可用的播放设备";outputs.Enabled=false;level.Enabled=mute.Enabled=false;return;}
                for(int i=0;i<read.Devices.Length;i++) outputs.Items.Add(read.Devices[i].Name);
                outputs.Enabled=true;
                index=Array.FindIndex(read.Devices,d=>read.IsCurrent(d.Id));
                outputs.SelectedIndex=index;
                status.Text=index<0?"选择输出设备后点切换":"当前："+read.Devices[index].Name;
                if(index<0) {level.Enabled=false;mute.Enabled=false;return;}
            } finally{EndControlUpdate();}
            if(!IsDisposed && !closeRequested && index>=0)await ReadLevel(read.Devices[index].Id);
            if(dedicated && !IsDisposed)DedicatedVisualRevision++;
        }
        async Task ReadLevel(string id) {
            int epoch=audioUiEpoch;EndpointLevel value=null;
            try {value=await Task.Run(()=>audioActions.ReadLevel(id));}
            catch(System.Runtime.InteropServices.COMException) {} catch(InvalidOperationException) {}
            if(!AudioUiCurrent(epoch))return;
            BeginControlUpdate();
            try {
                if(value!=null&&value.Volume>=0&&snapshot!=null&&snapshot.IsCurrent(id)) {
                    outputLevelAvailable=true;((QuickVolumeSlider)level).UnknownLevel=false;level.Value=Math.Max(level.Minimum,Math.Min(level.Maximum,value.Volume));mutedLevel=value.Muted;
                    mute.Text=mutedLevel?"解除静音":"静音";
                    UpdateVolumeStatus();
                    level.Enabled=mute.Enabled=true;
                } else {outputLevelAvailable=false;((QuickVolumeSlider)level).UnknownLevel=true;level.Enabled=mute.Enabled=false;if(volumeStatus!=null)volumeStatus.Text=dedicated?"—":"输出音量 · 不可读取";}
            } finally{EndControlUpdate();}
        }
        async Task CommitLevel(int? volume,bool? muteValue) {
            if((outputDrag!=null&&outputDrag.Busy)||snapshot==null || !level.Enabled || !mute.Enabled)return;
            var current=snapshot.Devices.FirstOrDefault(d=>snapshot.IsCurrent(d.Id));
            if(current==null)return;
            InvalidateWarmAudio();level.Enabled=mute.Enabled=false;
            bool ok=false;
            try {ok=await Task.Run(()=>audioActions.SetLevel(current.Id,volume,muteValue));}
            catch(System.Runtime.InteropServices.COMException) {} catch(InvalidOperationException) {}
            InvalidateWarmAudio();if(!AudioUiCurrent(audioUiEpoch))return;
            await ReadLevel(current.Id);
            if(AudioUiCurrent(audioUiEpoch) && !ok)status.Text="未确认音量变化";
        }
        async void ApplyAudio(object sender,EventArgs e) {
            if(audioApplying || (outputDrag!=null&&outputDrag.Busy) || snapshot==null || outputs.SelectedIndex<0 || outputs.SelectedIndex>=snapshot.Devices.Length) return;
            var selected=snapshot.Devices[outputs.SelectedIndex];
            if(snapshot.IsDefault(selected.Id))return;
            InvalidateWarmAudio();audioApplying=true;
            apply.Enabled=false; outputs.Enabled=false;level.Enabled=mute.Enabled=false;status.Text="正在切换…";
            bool ok=false;
            try {ok=await Task.Run(()=>audioActions.Select(selected.Id));}
            catch(System.Runtime.InteropServices.COMException) {} catch(InvalidOperationException) {}
            try {
                InvalidateWarmAudio();if(ok && audioApplied!=null)await audioApplied(selected.Name);
                if(!AudioUiCurrent(audioUiEpoch))return;
                await ReloadAudio();
                if(!ok && AudioUiCurrent(audioUiEpoch))status.Text="未确认切换，保留实际播放设备";
            } finally{audioApplying=false;}
        }
    }
}

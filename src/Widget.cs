using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Timer=System.Windows.Forms.Timer;

namespace JiGe {
    internal sealed partial class Widget : Form {
#if JIGE_VISUAL_PREVIEW
        internal int VisualPreviewRenderCount;
#endif

        readonly WidgetSettings settings;
        readonly List<WidgetDevice> devices=new List<WidgetDevice>();
        readonly BackendReader backend=new BackendReader();
        readonly BackendReader quickDpiBackend=new BackendReader();
        readonly BackendReader dialogDpiBackend=new BackendReader();
        int dpiOperationsWaiting;
        readonly Timer dpiHoverTimer=new Timer { Interval=300 };
        readonly ToolStripMenuItem quickDpiItem=new ToolStripMenuItem("切换 DPI");

        WidgetDevice quickDpiCard;
        Dictionary<string,object> quickDpiSnapshot;
        DateTime quickDpiReadAt;
        DpiMouse[] quickDpiTargets=new DpiMouse[0];
        bool quickDpiLoading,quickDpiSwitching;
        int quickDpiGeneration;
        readonly BatteryHubReader batteryHub;
        readonly BatteryHubReader f1Reader;
        readonly BatteryHubReader dpiBatteryHub;
        readonly BatteryHubReader quickDpiBatteryHub;
        readonly F1Activity f1Activity=new F1Activity();
        bool f1Ready;
        string f1ReceiverId=Battery.F1;
        DateTime f1RequestAt;
        Dictionary<string,object> f1Current;
        bool batteryHubRunning,batteryHubPending,batteryHubFullPending;
        int batteryHubGeneration;
        readonly HashSet<string> batteryHubTracked=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        readonly Dictionary<string,string> provenBatteryHubPhysical=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
        readonly Timer batteryHubWatch=new Timer { Interval=2000 };
        Dictionary<string,object> primaryLatest=new Dictionary<string,object>();
        Dictionary<string,object> latest=new Dictionary<string,object>();
        Snapshot lastScan;
        CompatibilityReport report;
        DpiDialog dpiDialog;
        string backendError="尚未读取";
        bool topologyPending, checkingCablePresence;
        bool a7Pending;
        int pairFollowups;
        int libraryFollowups;
        readonly Timer refresh=new Timer();
        readonly Timer cableWatch=new Timer { Interval=800 };
        readonly Timer animation=new Timer { Interval=16 };
        DockFramePump layoutPump;
        LayoutOrnamentTween layoutOrnamentTween;
        LayoutOrnament[] layoutOrnamentFrame;
#if JIGE_VISUAL_PREVIEW
        bool layoutPreviewManual;
#endif
        readonly Stopwatch motion=new Stopwatch();
        readonly Dictionary<string,WidgetTile> fromTiles=new Dictionary<string,WidgetTile>();
        readonly List<WidgetTile> tiles=new List<WidgetTile>();
        readonly List<WidgetTile> leaving=new List<WidgetTile>();
        readonly Icon icon;
        readonly NotifyIcon tray;
        readonly ContextMenuStrip menu;
        readonly ToolStripMenuItem refreshItem,visibilityItem,lockItem,orderItem,scaleItem,opacityItem;
        readonly float dpi;
        DeviceEvents deviceEvents;
        HidNotifications hidNotifications;
        NotificationReader notificationReader;
        readonly Dictionary<string,Port> eventPorts=new Dictionary<string,Port>(StringComparer.OrdinalIgnoreCase);
        readonly Dictionary<string,int> eventVersions=new Dictionary<string,int>();
        bool updating, initialized, forcePending, dragging, closing, receivedSample, userHidden;
        string displayState;
        float width=WidgetArt.Width(0), fromWidth, targetWidth, anchorFraction=1;
        float height=WidgetArt.Height,fromHeight,targetHeight;
        float emptyAlpha=1, fromEmpty, panelAlpha=1, fromPanel=1;
        const float CollapsedWidth=64;
        int anchorX, anchorY;
        string hovered;

        static bool candidateLiveCheck,candidateEdgeOnly,candidatePreviewOnly;bool candidateEdgeOpening;int candidateRenderedTiles;double candidateLastCapture;[STAThread] internal static void Main(string[] args) {candidatePreviewOnly=ApplicationPaths.Isolated&&args.Contains("--candidate-preview-check");candidateEdgeOnly=ApplicationPaths.Isolated&&(args.Contains("--candidate-edge-check")||candidatePreviewOnly);candidateLiveCheck=ApplicationPaths.Isolated&&(args.Contains("--candidate-live-check")||candidateEdgeOnly);
            ApplicationPaths.Smoke=ApplicationPaths.Isolated&&args.Length>=1&&args[0]=="--candidate-smoke";
            ApplicationPaths.PreserveExistingWelcome();
            using(var guard=new Mutex(false,ApplicationPaths.Smoke?@"Local\JiGe.CandidateSmoke."+Process.GetCurrentProcess().Id:@"Local\JiGe.DesktopWidget")) {
                bool acquired;
                try { acquired=guard.WaitOne(0); }
                catch (AbandonedMutexException) { acquired=true; }
                if (!acquired){
                    if(ApplicationPaths.Isolated)MessageBox.Show("请先从托盘正常退出当前几格，再打开独立候选测试版。","几格 · 已有组件运行");
                    return;
                }
                try {
                    Program.SetProcessDPIAware();
                    Application.EnableVisualStyles();
                    Application.SetCompatibleTextRenderingDefault(false);
                    ThemeStore.Recover();
                    Application.Run(new Widget());
                } finally { guard.ReleaseMutex(); }
            }
        }

        internal Widget() {
#if JIGE_VISUAL_PREVIEW
            settings=new WidgetSettings();
#else
            settings=WidgetSettings.Load();
#endif
            LoadWidgetUi(false);
            string batteryHubPath=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"backend","batteryhub","jige-json.exe");
#if JIGE_VISUAL_PREVIEW
            if (!VisualPreviewFlag && File.Exists(batteryHubPath)) {
#else
            if (!ApplicationPaths.Smoke && File.Exists(batteryHubPath)) {
#endif
                batteryHub=new BatteryHubReader(batteryHubPath);
                f1Reader=new BatteryHubReader(batteryHubPath);
                dpiBatteryHub=new BatteryHubReader(batteryHubPath);
                quickDpiBatteryHub=new BatteryHubReader(batteryHubPath);
            }
            batteryHubWatch.Tick+=delegate {
                if (!closing && !updating && dpiOperationsWaiting==0 && !topologyPending && !batteryHubRunning && batteryHubTracked.Count>0)
                    QueueBatteryHub(false);
            };
            if (batteryHub!=null) batteryHubWatch.Start();
            Text="几格 · 桌面组件";
            ShowInTaskbar=false;
            FormBorderStyle=FormBorderStyle.None;
            StartPosition=FormStartPosition.Manual;
            AutoScaleMode=AutoScaleMode.None;
            using(var g=Graphics.FromHwnd(IntPtr.Zero)) dpi=g.DpiX/96f;
            icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            Icon=icon;

            menu=new WidgetPopupMenu();
            refreshItem=Add("刷新电量",delegate { QueueRefresh(); });
            visibilityItem=Add("隐藏组件",delegate { ToggleVisibility(); });
            Add("找回桌面组件",delegate {
                // A tray/context action is explicit. Wait until its own menu closes.
                BeginInvoke(new Action(RestoreWidget));
            });
            lockItem=Add("锁定位置",delegate { settings.Locked=!settings.Locked; SaveSettings(); });
            orderItem=Add("键盘排在鼠标前",delegate { settings.KeyboardFirst=!settings.KeyboardFirst; ChangeLayout(); SaveSettings(); });
            scaleItem=Add("组件大小",null);
            foreach(int value in new[]{60,80,100,120,150}) AddOption(scaleItem,value+"%",value,SetWidgetScale);
            opacityItem=Add("面板不透明度",null);
            foreach(int value in new[]{70,86,100}) AddOption(opacityItem,value+"%",value,delegate(int selected) {
                ui.Opacity=selected; CommitWidgetUi();
            });

            menu.Items.Add(new ToolStripSeparator());
            Add("打开控制面板",OpenProbe);
            menu.Items.Insert(0,quickDpiItem);


            Add("添加设备",delegate { Process.Start(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"几格电量探测.exe"),"--add-device"); });

            menu.Opening+=delegate {
                if(quickDpiSnapshot!=null && (DateTime.UtcNow-quickDpiReadAt).TotalSeconds>45) InvalidateQuickDpi();
                quickDpiCard=menu.SourceControl==this ? DpiCardAt(PointToClient(Cursor.Position)) : null;
                quickDpiItem.Visible=quickDpiCard!=null;

                if(quickDpiCard!=null) {
                    FillQuickDpiMenu();
                    if(quickDpiSnapshot==null && !DpiCoordinator.SkipKnownUnsupportedF1(quickDpiCard)) dpiHoverTimer.Start();
                }
                refreshItem.Enabled=!updating;
                visibilityItem.Text=userHidden?"恢复自动显示":Visible?"隐藏组件":"暂停自动显示";
                lockItem.Checked=settings.Locked;
                orderItem.Checked=settings.KeyboardFirst;
                FillContextCard();
                if(!SystemInformation.HighContrast) new WidgetMenuStyle(ui.WidgetTheme).Apply(menu);
                else menu.RenderMode=ToolStripRenderMode.System;
                CheckOptions(scaleItem,ui.Scale);
                CheckOptions(opacityItem,ui.Opacity);
            };
            ContextMenuStrip=menu;
#if JIGE_VISUAL_PREVIEW
            tray=new NotifyIcon { Icon=icon,Text="几格 · 独立实测预览",Visible=false };
            ContextMenuStrip=null;
#else
            tray=new NotifyIcon { Icon=icon,Text="几格 · 桌面电量",Visible=true,ContextMenuStrip=menu };
#endif
            WireQuickCenter();
            WireWidgetUi();
            WireDockV2();
            Add("退出几格",delegate { Close(); });
#if !JIGE_VISUAL_PREVIEW
            InitRainyWireless();
#endif
            refresh.Tick+=delegate { refresh.Stop(); Poll(); };
            cableWatch.Tick+=delegate { CheckF1Timeout(); CheckCablePresence(); };
            animation.Tick+=delegate { Animate(); }; layoutPump=new DockFramePump(this,Animate);
            dpiHoverTimer.Tick+=async delegate { dpiHoverTimer.Stop(); await WarmQuickDpi(); };
            MouseMove+=Hover;
            MouseEnter+=delegate {OpenDock();};
            MouseLeave+=delegate {
                SetHover(null);
                gemSparkTracker.Leave(); if(GlassMotionEnabled){glassTracker.Leave(powerClock.Elapsed.TotalSeconds);if(glassTracker.NeedsFrame)uiFrames.Start();}
                else glassTracker.Reset();
            };
            MouseDown+=BeginDrag;
            MouseCaptureChanged+=delegate { ReleaseLuxuryTilt(); if (dragging) { dragging=false; if(dragMoved)SaveSettings(); } };
            MouseUp+=delegate(object sender,MouseEventArgs e) {
                var click=TakeMiniPress(e);
                DockRelease(e);
                ReleaseLuxuryTilt();
                if(dragging){dragging=false;Capture=false;if(dragMoved){SyncDock(true);SaveSettings();Render();RaiseWidgetFromUser(true);RefreshSettledGlass();}}
                CompleteMiniPress(click);
            };
            Shown+=delegate {
                if (initialized) return;
                initialized=true;
                if(ApplicationPaths.Smoke){
                    // Real executable/constructor and its UI message loop, but
                    // deliberately no device enumeration or hardware sessions.
                    BeginStartupUpdate();ApplicationPaths.RecordSmoke("widget");
                    var timer=new System.Windows.Forms.Timer{Interval=350};timer.Tick+=delegate{timer.Stop();timer.Dispose();Close();};timer.Start();return;
                }
#if JIGE_VISUAL_PREVIEW
                if(VisualPreviewFlag){StartVisualPreview();return;}
#endif
                deviceEvents=new DeviceEvents(OnTopologyChanged);
                cableWatch.Start();
                hidNotifications=new HidNotifications(OnHidNotification,OnF1Activity);
                notificationReader=new NotificationReader((path,report)=>{
                    if (closing || IsDisposed || !IsHandleCreated) return;
                    try { BeginInvoke(new Action(()=>OnHidNotification(path,report))); }
                    catch (InvalidOperationException) { }
                });
                if (settings.Position.HasValue && Screen.AllScreens.Any(s=>s.WorkingArea.Contains(settings.Position.Value))) {
                    anchorX=settings.Position.Value.X;
                    anchorY=settings.Position.Value.Y;
                    anchorFraction=settings.Anchor/2f;
                }
                else ResetPosition();
                StartWidgetUi();
                StartAudioWidget();
                Render();
                QueueRefresh();
                if(!candidateLiveCheck)BeginInvoke(new Action(MaybeFirstRun)); BeginStartupUpdate();if(candidateLiveCheck){if(candidateEdgeOnly)RunActualEdgeCheck();else RunActualAcceptance();}
            };
        }

        protected override bool ShowWithoutActivation { get { return true; } }
        protected override CreateParams CreateParams {
            get {
                var cp=base.CreateParams;
                cp.ExStyle|=0x80000|0x08000000|0x80; // layered, no activate, tool window
                return cp;
            }
        }
        protected override bool ProcessCmdKey(ref Message msg,Keys keyData) {
            if(keyData==Keys.Escape && luxuryTilt.IsInteracting) {
                bool moved=dragMoved; dragging=false; dragMoved=true;
                ReleaseLuxuryTilt(); if(Capture)Capture=false;
                if(moved){SyncDock(true);SaveSettings();Render();}
                return true;
            }
            int step=WidgetInteraction.PageKey(keyData,IsHandleCreated && WidgetInteraction.HasFocus(Handle),ui.WindowClickThrough,uiPages);
            if(step!=0){PageBy(step);return true;}
            return base.ProcessCmdKey(ref msg,keyData);
        }
        protected override void OnVisibleChanged(EventArgs e) {
            base.OnVisibleChanged(e);
            if(initialized && !Visible){AbortDedicatedPanel();ReleaseLuxuryTilt();glassTracker.Reset();}
            if(initialized && Visible && ui!=null)SetUiStyles();
        }
        readonly StarRocketInput starRocketInput=new StarRocketInput();
        bool RouteStarRocketInput(ref Message m){
            if(starRocketInput==null)return false;
            if(m.Msg==0x0215||m.Msg==0x001F){starRocketInput.Cancel();return false;}
            if(!initialized||closing||ui==null||ui.WidgetTheme!=13||ui.WindowClickThrough||gameActive||dockMotion.Running||dockMotion.Q>.001f){starRocketInput.Cancel();return false;}
            if(m.Msg!=0x0201&&m.Msg!=0x0203&&m.Msg!=0x0200&&m.Msg!=0x0202)return false;
            long lp=m.LParam.ToInt64();var point=new Point(unchecked((short)(lp&0xffff)),unchecked((short)((lp>>16)&0xffff)));var screen=PointToScreen(point);int threshold=Math.Max(4,Pixels(4));
            bool hit=RealStarArt.RocketHit(point.X/Zoom,point.Y/Zoom,width);
            if(m.Msg==0x0201||m.Msg==0x0203){if(!starRocketInput.Down(hit,RealStarArt.LiveRocketBusy,m.Msg==0x0203,screen))return false;miniPress.Cancel();Capture=true;return true;}
            if(m.Msg==0x0200)return starRocketInput.Move(screen,threshold);
            bool launch;if(!starRocketInput.Up(hit,RealStarArt.LiveRocketBusy,screen,threshold,out launch))return false;
            if(Capture)Capture=false;
            // Blocked press does not enter MouseDown/MouseUp, drag, device mini routing or Render.
            if(launch&&RealStarArt.ClickRocket(point.X/Zoom,point.Y/Zoom,width)){Render();uiFrames.Start();}
            return true;
        }
        protected override void WndProc(ref Message m) {
            if(RouteStarRocketInput(ref m)){m.Result=IntPtr.Zero;return;}
            base.WndProc(ref m);
            if (!initialized || closing) return;
#if JIGE_VISUAL_PREVIEW
            if(VisualPreviewFlag && (m.Msg==0x0312 || m.Msg==0x0219 || m.Msg==0x0218))return;
#endif
            if (m.Msg==0x0312) HandleUiHotKey(m.WParam.ToInt32());
            if (m.Msg==0x0219 && (int)m.WParam==7) OnTopologyChanged(); // device tree change
            if (m.Msg==0x0218 && (int)m.WParam==18) {ResetVisualMotionAfterResume();QueueRefresh();} // system resume
            if(m.Msg==0x001A) ReadSystemMotion();
            if (m.Msg==0x007E || m.Msg==0x001A) { // display or work area change
                var area=Screen.FromPoint(new Point(anchorX,anchorY)).WorkingArea;
                SetAnchor(Clamp(Location,area),area);
                Render();
            }
        }

        ToolStripMenuItem Add(string label,EventHandler click) {
            var item=new ToolStripMenuItem(label);
            if (click!=null) item.Click+=click;
            menu.Items.Add(item);
            return item;
        }
        static void AddOption(ToolStripMenuItem parent,string label,int value,Action<int> changed) {
            var item=new ToolStripMenuItem(label) { Tag=value };
            item.Click+=delegate { changed(value); };
            parent.DropDownItems.Add(item);
        }
        static void CheckOptions(ToolStripMenuItem parent,int value) {
            foreach(ToolStripMenuItem item in parent.DropDownItems) item.Checked=(int)item.Tag==value;
        }
        void OpenProbe(object sender,EventArgs e) {
            OpenControlPanel();
        }

        void ToggleVisibility() {
            userHidden=!userHidden;
            if(userHidden)Hide();
            else RestoreWidget();
        }
        void RestoreWidget() {
            if(closing)return;
            userHidden=false;
            UpdateWidgetVisibility(); Render();
            RaiseWidgetFromUser(false);
            QueueRefresh();
        }

        float Zoom { get { return dpi*ui.Scale/100; } }
        int Pixels(float value) { return (int)Math.Ceiling(Zoom*value); }
        Point Clamp(Point position,Rectangle area) {
            return new Point(Math.Max(area.Left,Math.Min(position.X,area.Right-Pixels(width))),
                Math.Max(area.Top,Math.Min(position.Y,area.Bottom-Pixels(height))));
        }
        Point Position() {
            var area=Screen.FromPoint(new Point(anchorX,anchorY)).WorkingArea;
            return Clamp(new Point(anchorX-(int)(Pixels(width)*anchorFraction),anchorY),area);
        }
        void SetAnchor(Point point,Rectangle area) {
            float center=point.X+Pixels(width)/2f;
            float ratio=(center-area.Left)/area.Width;
            anchorFraction=ratio<0.37?0:ratio>0.63?1:0.5f;
            anchorX=point.X+(int)(Pixels(width)*anchorFraction);
            anchorY=point.Y;
        }
        void ResetPosition() {
            var area=UiWorkingArea();
            int x=ui.Anchor==2?area.Left+20:ui.Anchor==3?area.Left+(area.Width-Pixels(width))/2:area.Right-Pixels(width)-20;
            int y=ui.Anchor==0 || ui.Anchor==3?area.Bottom-Pixels(height)-20:area.Top+(area.Height-Pixels(height))/2;
            SetAnchor(Clamp(new Point(x,y),area),area);
        }
        void SaveSettings() {
#if JIGE_VISUAL_PREVIEW
            if(VisualPreviewFlag)return;
#endif
            var pos=Position();
            settings.Position=new Point(pos.X+(int)(Pixels(width)*anchorFraction),pos.Y);
            settings.Anchor=(int)(anchorFraction*2);
            settings.Save();
        }

        Point dragStart,windowStart;
        bool luxuryDragFocused;
        readonly GlassMotionTracker glassTracker=new GlassMotionTracker();
        readonly GemSparkTracker gemSparkTracker=new GemSparkTracker();
        bool GlassMotionEnabled {get{return ui!=null && (ui.WidgetTheme==3 || ui.WidgetTheme==5 || ui.WidgetTheme==10) &&
            Visible && MotionAllowed && !dragging && !ui.WindowClickThrough && !dockCollapsed && !dockMotion.Running;}}
        void BeginDrag(object sender,MouseEventArgs e) {
            if(DockPress(e) || TryBeginSort(e))return;
            if (settings.Locked || e.Button!=MouseButtons.Left) return;
            dragging=true;luxuryDragFocused=false;
            dragStart=Cursor.Position;
            windowStart=Location;
            Capture=true;
            SetHover(null);
            BeginLuxuryTilt(e);
        }
        void Hover(object sender,MouseEventArgs e) {
            if(DockDrag(e))return;
            if (dragging) {
                Point offset=Cursor.Position;
                if(Math.Abs(offset.X-dragStart.X)<=4 && Math.Abs(offset.Y-dragStart.Y)<=4 && !dragMoved) return;
                dragMoved=true;
                if(luxuryTilt.IsInteracting && !luxuryDragFocused) {
                    luxuryDragFocused=true; WidgetInteraction.FocusFromClick(Handle);
                }
                UpdateLuxuryTilt(offset);
                var proposed=new Point(windowStart.X+offset.X-dragStart.X,windowStart.Y+offset.Y-dragStart.Y);
                var work=Screen.FromPoint(offset).WorkingArea;
                if (ui.SnapEnabled && (ModifierKeys&Keys.Shift)==0) proposed=SnapUiPoint(proposed,work);
                SetAnchor(Clamp(proposed,work),work);
                Location=Position();
                return;
            }
            var hit=VisualTileHit(e.Location);
            SetHover(hit==null?null:hit.Device);
            if(GlassMotionEnabled) {
                glassTracker.Move(new PointF(e.X/Zoom,e.Y/Zoom),new SizeF(width,height),powerClock.Elapsed.TotalSeconds);
                if(ui.WidgetTheme==10)gemSparkTracker.Move(new PointF(e.X/Zoom,e.Y/Zoom),WidgetArt.GemSpots(new RectangleF(6,4,width-12,height-16),ui,leaving.Concat(tiles).Select(z=>new PointF(z.X,z.Y))),powerClock.Elapsed.TotalSeconds);
                uiFrames.Start();
            } else glassTracker.Reset();
        }
        void SetHover(WidgetDevice device) {
            string next=device==null?null:device.Id;
            if (hovered==next) return;
            hovered=next;
            UpdateHoverTarget(next);
            dpiHoverTimer.Stop();
            if(device!=null && device.Kind=="mouse" && quickDpiSnapshot==null && !DpiCoordinator.SkipKnownUnsupportedF1(device)) dpiHoverTimer.Start();
            Render();
        }

        void QueueRefresh() {
#if JIGE_VISUAL_PREVIEW
            if(VisualPreviewFlag)return;
#endif
            if (closing) return;
            if (forcePending && refresh.Enabled) return;
            forcePending=true;
            ScheduleEventPoll();
        }

        WidgetDevice DpiCardAt(Point point) {
            var tile=VisualTileHit(point);
            return tile==null || tile.Device.Kind!="mouse" ? null : tile.Device;
        }
        void FillQuickDpiMenu() {
            foreach(ToolStripItem item in quickDpiItem.DropDownItems.Cast<ToolStripItem>().ToArray()) item.Dispose();
            var device=quickDpiCard;
            if (device==null) return;
            if(DpiCoordinator.SkipKnownUnsupportedF1(device)) {
                var unavailable=new ToolStripMenuItem("这只鼠标暂不支持切换 DPI"){Enabled=false};
                quickDpiItem.DropDownItems.Add(unavailable);
                return;
            }
            var mouse=DpiCoordinator.ForCard(quickDpiTargets,device.Id,device.VidPid);
            if (mouse==null || !mouse.CanSet) {
                var label=new ToolStripMenuItem(quickDpiSnapshot==null || quickDpiLoading?"正在读取档位…":"这只鼠标暂不支持切换 DPI");
                label.Enabled=false;
                quickDpiItem.DropDownItems.Add(label);
                return;
            }
            for(int i=0;i<mouse.Stages.Length;i++) {
                int index=i;
                var item=new ToolStripMenuItem(mouse.Stages[i]+" DPI");
                item.Checked=mouse.ActiveIndex>=0 ? i==mouse.ActiveIndex : mouse.Stages[i]==mouse.Current;
                item.Enabled=!item.Checked && !quickDpiSwitching;
                item.Click+=async delegate { await SwitchQuickDpi(device,mouse,index); };
                quickDpiItem.DropDownItems.Add(item);
            }
        }
        async Task WarmQuickDpi() {
            if (closing || quickDpiLoading || quickDpiSwitching || quickDpiSnapshot!=null) return;
            int generation=quickDpiGeneration;
            quickDpiLoading=true;
            try {
                var result=await RunDpiOperation(()=>ReadDpiAcrossEngines(quickDpiBackend.Poll(false,true),quickDpiBatteryHub));
                if(generation==quickDpiGeneration && !closing) {
                    quickDpiReadAt=DateTime.UtcNow;
                    quickDpiSnapshot=result;
                    quickDpiTargets=DpiMouse.FromSnapshot(result).ToArray();
                }
            } catch {
                if(generation==quickDpiGeneration && !closing) {
                    quickDpiReadAt=DateTime.UtcNow.AddSeconds(-40);
                    quickDpiSnapshot=new Dictionary<string,object>();
                    quickDpiTargets=new DpiMouse[0];
                }
            } finally {
                quickDpiLoading=false;
                if(!closing && menu.Visible && quickDpiItem.Visible) FillQuickDpiMenu();
            }
        }
        void InvalidateQuickDpi() {
            quickDpiGeneration++;
            quickDpiSnapshot=null;
            quickDpiTargets=new DpiMouse[0];
        }
        async Task<bool> SwitchQuickDpi(WidgetDevice device,DpiMouse mouse,int index) {
            if (closing || quickDpiSwitching || !device.Visible ||
                !Object.ReferenceEquals(DpiCoordinator.ForCard(quickDpiTargets,device.Id,device.VidPid),mouse) || index<0 || index>=mouse.Stages.Length) return false;
            quickDpiSwitching=true;
            int generation=quickDpiGeneration;
            var elapsed=Stopwatch.StartNew();
            try {
                var reply=await RunDpiOperation(()=>{
                    if(mouse.Engine!="BatteryHub") return quickDpiBackend.SetDpiStage(mouse,index,true);
                    var scan=WindowsProbe.Scan();
                    if(quickDpiBatteryHub==null || scan.Skipped!=0 || scan.Get(mouse.VidPid).UsbCount!=1)
                        throw new InvalidOperationException("设备连接已变化");
                    return quickDpiBatteryHub.SetDpiStage(mouse,index);
                });
                if(closing) return false;
                var result=DpiMouse.ObjectField(reply,"dpiResult");
                if (result==null || !BackendReader.Flag(result,"success") || BackendReader.Flag(result,"outcomeUnknown") ||
                    BackendReader.Str(result,"confirmedDpi")!=mouse.Stages[index].ToString())
                    throw new InvalidOperationException("未确认切换结果");
                // Update only the confirmed target; do not poll every mouse after writing.
                if(mouse.Engine=="BatteryHub") InvalidateQuickDpi(); // Its write consumes every cached token.
                else if(generation==quickDpiGeneration) {
                    mouse.Current=mouse.Stages[index];
                    mouse.ActiveIndex=index;
                    var refreshed=DpiMouse.FromSnapshot(reply).FirstOrDefault(x=>x.Engine==mouse.Engine && x.Id==mouse.Id && x.CanSet);
                    if(refreshed!=null) {
                        int pos=Array.IndexOf(quickDpiTargets,mouse);
                        if(pos>=0) quickDpiTargets[pos]=refreshed;
                    }
                }
                Record("DPI "+CompatibilityReport.Safe(device.Name)+" "+mouse.Stages[index]+" / "+elapsed.ElapsedMilliseconds+" ms");
                SetUiFeedback(mouse.Stages[index]+" DPI");
                return true;
            } catch {
                if(!closing) {
                    InvalidateQuickDpi();
                    SetUiFeedback("未确认 DPI 切换");
                }
                return false;
            } finally { quickDpiSwitching=false; }
        }
        string openDpiId;
        void OpenDpi() { OpenDpi(null); }
        void OpenDpi(string deviceId) {
            if(closing) return;
            var selected=devices.FirstOrDefault(d=>d.Id==deviceId);
            if(deviceId!=null && (selected==null || !selected.Visible)) return;
            if (dpiDialog!=null && !dpiDialog.IsDisposed) {
                if(openDpiId==deviceId) { dpiDialog.Activate(); return; }
                dpiDialog.Close();
            }
            openDpiId=deviceId;
            dpiDialog=new DpiDialog(
                ()=>RunDpiOperation(()=>ReadDpiAcrossEngines(dialogDpiBackend.Poll(false,true))),
                async (mouse,index)=>{
                    InvalidateQuickDpi();
                    return await RunDpiOperation(()=>SetDpiAcrossEngines(mouse,index));
                },
                ids=>RunDpiOperation(()=>ReadFallbackDpi(ids)),
                selected==null?(Func<DpiMouse[],DpiMouse>)null:targets=>DpiCoordinator.ForCard(targets,selected.Id,selected.VidPid));
            dpiDialog.Show();
        }
        Dictionary<string,object> ReadDpiAcrossEngines(Dictionary<string,object> primary,BatteryHubReader suppliedDpiReader=null) {
            var dpiReader=suppliedDpiReader??dpiBatteryHub;
            var scan=WindowsProbe.Scan();
            Dictionary<string,object> fallback=new Dictionary<string,object>();
            bool failed=false;
            if (dpiReader!=null) {
                var candidates=DpiCoordinator.BatteryHubCandidates(primary,scan);
                try { fallback=dpiReader.ReadDpi(candidates,12000); }
                catch { failed=true; }
            }
            var merged=DpiCoordinator.Merge(primary,fallback,scan);
            if(failed) merged["batteryHubDpiUnavailable"]=true;
            return merged;
        }
        Dictionary<string,object> SetDpiAcrossEngines(DpiMouse mouse,int index) {
            if(mouse.Engine!="BatteryHub") return dialogDpiBackend.SetDpiStage(mouse,index,true);
            var scan=WindowsProbe.Scan();
            if(dpiBatteryHub==null || scan.Skipped!=0 || scan.Get(mouse.VidPid).UsbCount!=1)
                throw new InvalidOperationException("设备身份已变化，请重新读取 DPI。");
            // The bridge performs its own fresh identity and stage checks before writing.
            return dpiBatteryHub.SetDpiStage(mouse,index);
        }
        Dictionary<string,object> ReadFallbackDpi(string[] ids) {
            var scan=WindowsProbe.Scan();
            if(dpiBatteryHub==null || scan.Skipped!=0)
                throw new InvalidOperationException("设备连接已变化，请重新读取。");
            return dpiBatteryHub.ReadDpi(ids.Where(id=>scan.Get(id).UsbCount==1),12000);
        }
        async Task<T> RunDpiOperation<T>(Func<T> action) {
            var wait=Stopwatch.StartNew();
            dpiOperationsWaiting++;
            refresh.Stop();
            try {
                while (!closing && updating && wait.ElapsedMilliseconds<5000) await Task.Delay(25);
                if (closing || updating) throw new InvalidOperationException("当前正在刷新设备，请稍后点击重新读取。");
                updating=true;
            } finally { dpiOperationsWaiting--; }
            try {
                if (notificationReader!=null) notificationReader.Pause();
                return await Task.Run(action);
            } finally {
                updating=false;
                if (!closing && !IsDisposed) {
                    var ports=NotificationPorts(lastScan);
                    if (ports!=null && notificationReader!=null) {
                        eventPorts.Clear();
                        foreach(var port in ports) eventPorts[port.Path]=port;
                        notificationReader.Update(ports);
                    }
                    if (forcePending || topologyPending || a7Pending) ScheduleEventPoll();
                    else ScheduleNextPoll();
                }
            }
        }
        void OnF1Activity() {
            if (closing || !f1Ready || f1Reader==null) return;
            var now=DateTime.UtcNow;
            bool woke=f1Activity.Observe(now);
            if (woke || (!devices.Any(d=>d.Id==F1Activity.DisplayId && d.Visible) &&
                now-f1RequestAt>=F1Activity.MissingRetryPeriod(f1ReceiverId))) {
                f1RequestAt=now;
                QueueRefresh();
            }
        }
        void ConfigureF1(Snapshot scan) {
            if (f1Reader==null || scan==null || scan.Skipped!=0) return;
            string receiver=F1Activity.ReceiverFor(scan);
            bool ready=receiver!=null;
            if (hidNotifications!=null) {
                bool registered=hidNotifications.SetF1Activity(receiver);
                if (ready && !registered) Record("F1 活动通知注册失败，无法确认在线");
                ready=ready && registered;
            }
            if (f1Ready && (!ready || receiver!=f1ReceiverId)) {
                f1Activity.Clear();
                HideF1();
            }
            if(receiver!=null) {
                f1ReceiverId=receiver;
                foreach(var device in devices.Where(d=>d.Id!=F1Activity.DisplayId && d.VidPid==receiver && d.Visible))
                    device.Apply(false,null,DateTime.UtcNow);
            }
            f1Ready=ready;
        }
        void HideF1() {
            f1Current=null;
            foreach(var device in devices.Where(d=>d.Id==F1Activity.DisplayId && d.Visible))
                device.Apply(false,null,DateTime.UtcNow);
            latest=F1Activity.Merge(latest,null,false,f1ReceiverId);
            primaryLatest=F1Activity.Merge(primaryLatest,null,false,f1ReceiverId);
            batteryHubGeneration++;
            UpdateBatteryDisplay();
        }
        void CheckF1Timeout() {
            if (f1Reader!=null && (f1Current!=null || devices.Any(d=>d.Id==F1Activity.DisplayId && d.Visible)) &&
                !f1Activity.Active(DateTime.UtcNow)) {
                f1Activity.Clear();
                HideF1();
            }
        }
        async Task ReadActiveF1(Snapshot scan) {
            if (f1Reader==null || !f1Ready || !f1Activity.Active(DateTime.UtcNow)) return;
            string receiver=f1ReceiverId;
            if(!F1Activity.ShouldRequestBatteryHub(receiver)){f1Current=null;return;}
            Dictionary<string,object> response=null;
            try {
                response=await Task.Run(()=>f1Reader.Poll(new[]{receiver},1800));
            } catch (Exception ex) {
                if (!closing) Record("F1 BatteryHub 查询失败："+ex.GetType().Name);
            }
            if (closing || IsDisposed || topologyPending || !f1Activity.Active(DateTime.UtcNow)) return;
            var now=DateTime.UtcNow;
            f1Current=f1Activity.Confirm(response,scan,now,receiver);
            latest=F1Activity.Merge(latest,f1Current,true,receiver);
            primaryLatest=F1Activity.Merge(primaryLatest,f1Current,true,receiver);
            var displayed=BackendReader.Rows(latest,"devices").FirstOrDefault(r=>BackendReader.Str(r,"id")==F1Activity.DisplayId);
            var device=devices.FirstOrDefault(d=>d.Id==F1Activity.DisplayId);
            if (displayed!=null) {
                if (device==null) {
                    device=new WidgetDevice(F1Activity.DisplayId,BackendReader.Str(displayed,"name"));
                    devices.Add(device);
                }
                device.Kind="mouse"; device.VidPid=receiver;
                device.Transport=BackendReader.Str(displayed,"transport");
                device.Reader="BatteryHub";
                device.Apply(true,BackendReader.Read(displayed),now);
            } else if (device!=null) device.Apply(true,null,now);
            batteryHubGeneration++;
            UpdateBatteryDisplay();
            Record("F1 / "+BackendReader.Str(latest,"f1Status"));
        }
        void ScheduleEventPoll() {
            if (updating) return;
            refresh.Stop();
            refresh.Interval=150;
            refresh.Start();
        }
        int EventVersion(string id) {
            int version;
            eventVersions.TryGetValue(id,out version);
            return version;
        }
        void Record(string message) {
            if (report!=null && !report.IsDisposed) report.Record(message);
        }
        void OpenCompatibilityReport() {
            if (report!=null && !report.IsDisposed) { report.Activate(); return; }
            var choices=devices.Select(d=>CompatibilityReport.Safe(d.Name)+" "+d.VidPid).Concat(
                BackendReader.Rows(latest,"unadapted").Select(d=>CompatibilityReport.Safe(BackendReader.Str(d,"product"))+" "+BackendReader.VidPid(d)));
            if (lastScan!=null) choices=choices.Concat(lastScan.Devices.Values.Where(d=>d.Present && d.Ports.Count>0)
                .Select(d=>CompatibilityReport.Safe(d.Product)+" "+d.Id));
            report=new CompatibilityReport(choices,ReportSnapshot);
            report.Show();
        }
        string ReportSnapshot() {
            return FormatReport(latest,devices,lastScan,backendError)+
                (String.IsNullOrEmpty(rainyProfile)?"":"\r\nRainy75 0102 自动读取 / "+(rainyWirelessStatus??"等待匹配已核对接收器"));
        }
        internal static string FormatReport(Dictionary<string,object> latest,IEnumerable<WidgetDevice> devices,Snapshot lastScan,string backendError) {
            var lines=new List<string> { "读取状态："+backendError,
                "兼容引擎：MyFinder / BatteryHub  /  日常 60 秒  /  充电 30 秒",
                "说明：品牌未有可靠来源时标为未知；USB / 2.4G 无法进一步区分时保留原值。" };
            if (latest.ContainsKey("batteryHubStatus"))
                lines.Add("BatteryHub 状态："+CompatibilityReport.Safe(BackendReader.Str(latest,"batteryHubStatus")));
            foreach(var row in BackendReader.Rows(latest,"devices")) {
                var id=BackendReader.Str(row,"id");
                var device=devices.FirstOrDefault(d=>d.Id==id);
                string name=CompatibilityReport.Safe(BackendReader.Str(row,"name"));
                string vid=BackendReader.VidPid(row);
                string brand=vid.StartsWith("046D:")?"Logitech":vid.StartsWith("41E4:")||vid.StartsWith("5253:")?"MCHOSE":
                    vid=="1EA7:0064"||vid=="32C2:0064"?"Inphic":"未知";
                lines.Add("品牌 "+brand+" / 型号 "+name+" / USB "+(vid==""?"未知":vid)+
                    " / 连接 "+CompatibilityReport.Safe(BackendReader.Str(row,"transport"))+
                    " / 识别 "+CompatibilityReport.Safe(BackendReader.Str(row,"connectionState"))+
                    " / 电量 "+CompatibilityReport.Safe(BackendReader.Str(row,"percent"))+
                    " / 充电 "+(BackendReader.Flag(row,"chargingKnown")?(BackendReader.Flag(row,"charging")?"是":"否"):"未知")+
                    " / 读数 "+CompatibilityReport.Safe(BackendReader.Str(row,"measurementState"))+
                    " / 来源 "+(BackendReader.Str(row,"engine")=="BatteryHub"?"BatteryHub":"MyFinder")+" "+CompatibilityReport.Safe(BackendReader.Str(row,"provider"))+
                    " / 界面 "+(device!=null && device.Visible?device.Last.Level+" "+device.Last.Charge+" "+(device.Cached?"缓存":
                        id==F1Activity.DisplayId?"接收器读数，活动确认在线":"实时")+" "+CompatibilityReport.Safe(device.Last.Source):"已收起"));
            }
            if (latest.ContainsKey("f1Status")) lines.Add("F1 状态："+CompatibilityReport.Safe(BackendReader.Str(latest,"f1Status")));
            foreach(var row in BackendReader.Rows(latest,"f1ReceiverDiagnostics"))
                lines.Add("F1 MyFinder 对照 / USB "+BackendReader.VidPid(row)+" / 电量 "+
                    CompatibilityReport.Safe(BackendReader.Str(row,"percent"))+" / "+CompatibilityReport.Safe(BackendReader.Str(row,"measurementState")));
            foreach(var row in BackendReader.Rows(latest,"unadapted")) {
                lines.Add("未适配 / 型号 "+CompatibilityReport.Safe(BackendReader.Str(row,"product"))+" / USB "+BackendReader.VidPid(row)+
                    " / 原因：MyFinder 尚无有效读数");
                foreach(var collection in BackendReader.Rows(row,"collections"))
                    lines.Add("  HID 用途页 "+CompatibilityReport.Safe(BackendReader.Str(collection,"usagePage"))+" / 用途 "+CompatibilityReport.Safe(BackendReader.Str(collection,"usage")));
            }
            foreach(var row in BackendReader.Rows(latest,"batteryHubCandidates").Where(r=>BackendReader.Str(r,"profile")!="legacy")) {
                lines.Add("备用协议已匹配 / USB "+BackendReader.VidPid(row)+" / 配置 "+
                    CompatibilityReport.Safe(BackendReader.Str(row,"profile"))+
                    " / 候选不代表已经读到电量");
            }
            foreach(var row in BackendReader.Rows(latest,"batteryHubDiagnostics")) {
                lines.Add("BatteryHub 诊断 / 型号 "+CompatibilityReport.Safe(BackendReader.Str(row,"name"))+
                    " / USB "+BackendReader.VidPid(row)+" / 电量 "+CompatibilityReport.Safe(BackendReader.Str(row,"percent"))+
                    " / 结果 "+CompatibilityReport.Safe(BackendReader.Str(row,"reason")));
            }
            foreach(var row in BackendReader.Rows(latest,"a7Interfaces").Concat(BackendReader.Rows(latest,"logitechInterfaces")))
                lines.Add("原始连接读数 / USB "+BackendReader.VidPid(row)+
                    " / 电量 "+CompatibilityReport.Safe(BackendReader.Str(row,"percent"))+
                    " / 充电 "+(BackendReader.Flag(row,"chargingKnown")?(BackendReader.Flag(row,"charging")?"是":"否"):"未知")+
                    " / 读数 "+CompatibilityReport.Safe(BackendReader.Str(row,"measurementState"))+
                    " / 来源 "+CompatibilityReport.Safe(BackendReader.Str(row,"provider")));
            foreach(var row in BackendReader.Rows(latest,"health").Where(r=>BackendReader.Str(r,"state")!="no_devices")) {
                lines.Add("读取器 "+CompatibilityReport.Safe(BackendReader.Str(row,"provider"))+
                    " / 状态 "+CompatibilityReport.Safe(BackendReader.Str(row,"state"))+
                    " / 原因 "+CompatibilityReport.Safe(BackendReader.Str(row,"reason"))+
                    " / 错误 "+CompatibilityReport.Safe(BackendReader.Str(row,"errorCode")));
            }
            if (lastScan!=null) foreach(var d in lastScan.Devices.Values.Where(d=>d.Present && d.Ports.Count>0)) {
                lines.Add("系统接口 "+d.Id+" / "+CompatibilityReport.Safe(d.Product)+
                    (d.Id==Battery.Keyboard?" / 仅查询本机已核对的 0102 专用路线":d.Id==Battery.RainyWired?" / 只允许手动单次读取":""));
                foreach(var port in d.Ports) lines.Add(String.Format("  {0} {1:X4}:{2:X4} 输入 {3} 输出 {4} 特征 {5}",port.Mi,port.Page,port.Usage,port.Input,port.Output,port.Feature));
            }

            return String.Join("\r\n",lines);
        }
        void OnTopologyChanged() {
            InvalidateQuickDpi();
            if (closing) return;
            batteryHubGeneration++;
            topologyPending=true;
            QueueRainyTopology();
            QueueRefresh();
        }
        async void CheckCablePresence() {
            if (closing || updating || checkingCablePresence || lastScan==null || !receivedSample) return;
            checkingCablePresence=true;
            try {
                var scan=await Task.Run(()=>WindowsProbe.ScanUsbPresence());
                if (!closing && !updating && scan.Skipped==0 && lastScan!=null &&
                    UsbTopologyChanged(lastScan,scan)) OnTopologyChanged();
            } catch(System.ComponentModel.Win32Exception) {} finally { checkingCablePresence=false; }
        }
        internal static bool CableChanged(Snapshot before,Snapshot after) {
            return before!=null && after!=null && before.Skipped==0 && after.Skipped==0 &&
                (before.Get(Battery.A7Wired).UsbCount!=after.Get(Battery.A7Wired).UsbCount ||
                 before.Get(Battery.LogitechWired).UsbCount!=after.Get(Battery.LogitechWired).UsbCount);
        }
        internal static bool UsbTopologyChanged(Snapshot before,Snapshot after) {
            if (before==null || after==null || before.Skipped!=0 || after.Skipped!=0) return false;
            return before.Devices.Keys.Union(after.Devices.Keys).ToArray().Any(id=>
                before.Get(id).UsbCount!=after.Get(id).UsbCount);
        }
        static bool OnlyCableChanged(Snapshot before,Snapshot after) {
            if (!CableChanged(before,after)) return false;
            return before.Devices.Keys.Union(after.Devices.Keys).ToArray().Where(id=>
                id!=Battery.A7Wired && id!=Battery.LogitechWired).All(id=>
                before.Get(id).UsbCount==after.Get(id).UsbCount &&
                before.Get(id).Ports.Count==after.Get(id).Ports.Count);
        }
        bool Absent(WidgetDevice d,Snapshot scan) {
            // A cable removal is a connection change while the other
            // verified A7 interface is still present; keep its ring in place
            // until the new acquisition establishes the live reading.
            if (d.Id==BackendReader.A7DisplayId && scan!=null && scan.Skipped==0 &&
                (scan.Get(Battery.A7).Present || scan.Get(Battery.A7Wired).Present)) return false;
            if (d.Id==BackendReader.LogitechDisplayId && scan!=null && scan.Skipped==0 &&
                (scan.Get(Battery.Logitech).Present || scan.Get(Battery.LogitechWired).Present)) return false;
            if (d.Id.StartsWith("jige-pair-") && scan!=null && scan.Skipped==0 &&
                !String.IsNullOrEmpty(d.PairCable) && !String.IsNullOrEmpty(d.PairReceiver) &&
                (scan.Get(d.PairCable).Present || scan.Get(d.PairReceiver).Present)) return false;
            return scan!=null && scan.Skipped==0 && !String.IsNullOrEmpty(d.VidPid) &&
                !String.IsNullOrEmpty(d.Transport) && d.Transport.IndexOf("USB",StringComparison.OrdinalIgnoreCase)>=0 &&
                !scan.Get(d.VidPid).Present;
        }
        void RemoveAbsent(Snapshot scan) {
            foreach(var d in devices.Where(d=>d.Visible && Absent(d,scan))) {
                eventVersions[d.Id]=EventVersion(d.Id)+1;
                d.Apply(false,null,DateTime.UtcNow);
                Record("USB 已移除，图标收起："+CompatibilityReport.Safe(d.Name)+" "+d.VidPid);
            }
            UpdateBatteryDisplay();
        }
        void OnHidNotification(string path,byte[] packet) {
            Port port;
            if (closing || !eventPorts.TryGetValue(path,out port) || packet.Length!=port.Input) return;
            var matches=devices.Where(d=>d.VidPid==port.Id ||
                (d.Id==BackendReader.LogitechDisplayId && (port.Id==Battery.Logitech || port.Id==Battery.LogitechWired))).ToArray();
            if (matches.Length!=1) return;
            var device=matches[0];
            Reading reading=null;
            bool link=false, disconnected=false;
            if (port.Id==Battery.A7 && device.Name.IndexOf("A7 Pro",StringComparison.OrdinalIgnoreCase)>=0) {
                var key=Battery.A7NotificationKey(packet);
                if (key==null) return;
                // Every distinct status/link message gets a verified query.
                // Repeated copies of the same stale notification do not keep
                // the full library polling every few seconds.
                if (device.Visible && device.LastA7Notice==key && key!="link") return;
                device.LastA7Notice=key;
                a7Pending=true;
                Record("A7 Pro 设备通知（仅触发查询，不作为充电读数） "+key);
                ScheduleEventPoll();
                return;
            } else if (port.Id==Battery.Mchose && device.Name.IndexOf("G98",StringComparison.OrdinalIgnoreCase)>=0) {
                link=packet.Length==20 && packet[0]==0x13 && packet[1]==0x0A && packet[2]==1 && packet[3]==0 &&
                    packet[4]==4 && packet[5]==2 && packet[6]<=1 && packet[7]==0;
                disconnected=link && packet[6]==0;
                reading=Battery.ParseG98Notification(packet);
            } else if (port.Id==Battery.Logitech) {
                link=packet.Length==7 && packet[0]==0x10 && packet[1]==1 && packet[2]==0x41 && packet[3]>2;
                disconnected=link && (packet[4]&0x40)!=0;
                if (disconnected && device.Id==BackendReader.LogitechDisplayId) {
                    // Verify whether this is the expected radio drop on USB
                    // handover. A current topology/query decides link loss.
                    QueueRefresh();
                    return;
                }
            }
            if (!link && reading==null) return;
            eventVersions[device.Id]=EventVersion(device.Id)+1;
            var now=DateTime.UtcNow;
            if (disconnected) device.ConfirmLinkLost(now);
            else if (reading!=null) {
                reading.Source="设备主动上报（几格监听）";
                reading.MeasuredAtUtc=now;
                device.Apply(true,reading,now);
            }
            UpdateBatteryDisplay();
            Record("设备通知 "+CompatibilityReport.Safe(device.Name)+" "+device.VidPid+" / "+
                (link?(disconnected?"断链，图标收起":"重连/唤醒，触发刷新"):reading.Level+" "+reading.Charge)+
                "\r\n"+ReportSnapshot());
            if (!disconnected) QueueRefresh();
        }
        Port[] NotificationPorts(Snapshot scan) {
            var ports=new List<Port>();
            if (scan==null || scan.Skipped!=0) return null;
            string logitech=scan.Get(Battery.LogitechWired).Present?Battery.LogitechWired:Battery.Logitech;
            foreach(string id in new[]{logitech,Battery.A7,Battery.Mchose}) {
                var device=scan.Get(id);
                var main=Battery.SelectPort(device);
                if (main==null) continue;
                ports.Add(main);
                if (id==Battery.Logitech)
                    ports.AddRange(device.Ports.Where(p=>p.Mi=="MI_02" && p.Matches(0xFF00,1,7,"10")));
            }
            return ports.ToArray();
        }
        async void Poll() {
            if (updating || closing || dpiOperationsWaiting>0) return;
            if (a7Pending && !forcePending && !topologyPending && receivedSample && pairFollowups==0 && libraryFollowups==0) {
                await VerifyA7();
                return;
            }
            updating=true;
            bool hotplug=topologyPending && receivedSample;
            bool followup=pairFollowups>0 && !forcePending && !topologyPending && receivedSample;
            if (followup) pairFollowups--;
            bool libraryFollowup=libraryFollowups>0 && !forcePending && !topologyPending && receivedSample;
            if (libraryFollowup) libraryFollowups--;
            var previousScan=lastScan;
            bool knownLogitech=devices.Any(device=>device.Id==BackendReader.LogitechDisplayId);
            var knownPairs=devices.Where(d=>d.Visible && d.Id.StartsWith("jige-pair-") &&
                !String.IsNullOrEmpty(d.PairCable) && !String.IsNullOrEmpty(d.PairReceiver))
                .Select(d=>Tuple.Create(d.Id,d.PairCable,d.PairReceiver)).ToArray();
            topologyPending=false; forcePending=false;
            var versions=devices.ToDictionary(d=>d.Id,d=>EventVersion(d.Id));
            try {
                if (notificationReader!=null) notificationReader.Pause();
                // Get the real connection first, and publish the direct reply
                // before waiting for the whole compatibility library.
                var quick=await Task.Run(()=>{
                    var scan=WindowsProbe.Scan();
                    var verified=BackendReader.ReadVerifiedPairs(scan,knownLogitech);
                    return Tuple.Create(scan,verified);
                });
                if (closing || IsDisposed) return;
                lastScan=quick.Item1;
                ConfigureF1(lastScan);
                ObserveRainyWireless(lastScan,DateTime.UtcNow);
                RefreshRainyWiredDisplay(lastScan,DateTime.UtcNow);
                if (hotplug) {
                    foreach(var extra in devices.Where(d=>d.Id.StartsWith("batteryhub-") && d.Visible && Absent(d,lastScan)))
                        extra.Apply(false,null,DateTime.UtcNow);
                    UpdateBatteryDisplay();
                }
                if (quick.Item2.Count>0) {
                    if (quick.Item2.Any(row=>BackendReader.Str(row,"id")==BackendReader.A7DisplayId))
                        a7Pending=false;
                    latest=BackendReader.MergeVerifiedPairs(latest,quick.Item2);
                    primaryLatest=BackendReader.MergeVerifiedPairs(primaryLatest,quick.Item2);
                    batteryHubGeneration++;
                    foreach(var row in quick.Item2) {
                        string id=BackendReader.Str(row,"id");
                        var device=devices.FirstOrDefault(d=>d.Id==id);
                        if (device==null) { device=new WidgetDevice(id,BackendReader.Str(row,"name")); devices.Add(device); }
                        if (receivedSample && device.Visible && device.VidPid!=BackendReader.VidPid(row))
                            pairFollowups=4;
                        device.VidPid=BackendReader.VidPid(row);
                        device.Kind="mouse"; device.Transport=BackendReader.Str(row,"transport");
                        device.Reader=BackendReader.Str(row,"provider");
                        device.Apply(true,BackendReader.Read(row),DateTime.UtcNow);
                        Record("充电状态实时复核 "+device.Name+" "+device.Last.Charge+" "+device.Last.Level);
                    }
                    UpdateBatteryDisplay();
                }
                bool a7Changed=hotplug && previousScan!=null &&
                    previousScan.Get(Battery.A7Wired).UsbCount!=quick.Item1.Get(Battery.A7Wired).UsbCount;
                bool logiChanged=hotplug && previousScan!=null &&
                    previousScan.Get(Battery.LogitechWired).UsbCount!=quick.Item1.Get(Battery.LogitechWired).UsbCount;
                // A freshly switched HID++ device can report its preceding
                // full-charge percentage even with the correct power state.
                // Keep the immediate charging indication and re-read the
                // battery after the handover has had time to settle.
                if (a7Changed || logiChanged) pairFollowups=4;
                bool onlyFastCables=hotplug && OnlyCableChanged(previousScan,quick.Item1);
                bool usbChanged=hotplug && UsbTopologyChanged(previousScan,quick.Item1);
                // A receiver may remain present when its cable disappears.
                // Subsequent full reads query that unchanged route again.
                if (usbChanged && !onlyFastCables) libraryFollowups=4;
                if (followup && !libraryFollowup && quick.Item2.Count>0 && (pairFollowups>0 || !knownLogitech ||
                    quick.Item2.Any(row=>BackendReader.Str(row,"id")==BackendReader.LogitechDisplayId))) {
                    backendError="充电连接复核";
                    return;
                }
                if (onlyFastCables &&
                    (!a7Changed || quick.Item2.Any(row=>BackendReader.Str(row,"id")==BackendReader.A7DisplayId)) &&
                    (!logiChanged || quick.Item2.Any(row=>BackendReader.Str(row,"id")==BackendReader.LogitechDisplayId))) {
                    backendError="充电连接实时更新";
                    return;
                }
                await ReadActiveF1(quick.Item1);
                if (closing || IsDisposed) return;
                var result=await Task.Run(()=>{
                    var data=backend.Poll(usbChanged);
                    Snapshot scan=null;
                    try { scan=WindowsProbe.Scan(); } catch(System.ComponentModel.Win32Exception) {}
                    data=BackendReader.NormalizeConnections(data,scan);
                    // Incremental inventory may leave the unchanged receiver
                    // unqueried. Re-read it before removing the old display.
                    if (usbChanged && scan!=null && scan.Skipped==0 &&
                        knownPairs.Any(pair=>(scan.Get(pair.Item2).Present || scan.Get(pair.Item3).Present) &&
                            !BackendReader.Rows(data,"devices").Any(row=>BackendReader.Str(row,"id")==pair.Item1 &&
                                scan.Get(BackendReader.VidPid(row)).Present &&
                                WidgetDevice.HasLevel(BackendReader.Read(row))))) {
                        data=backend.Poll(false);
                        try { scan=WindowsProbe.Scan(); } catch(System.ComponentModel.Win32Exception) { scan=null; }
                        data=BackendReader.NormalizeConnections(data,scan);
                    }
                    return Tuple.Create(BackendReader.MergeVerifiedPairs(data,quick.Item2,scan),scan);
                });
                if (closing || IsDisposed) return;
                lastScan=result.Item2;
                ConfigureF1(lastScan);
                ObserveRainyWireless(lastScan,DateTime.UtcNow);
                RefreshRainyWiredDisplay(lastScan,DateTime.UtcNow);
                primaryLatest=f1Reader==null?result.Item1:
                    F1Activity.Merge(result.Item1,f1Current,f1Ready && f1Activity.Active(DateTime.UtcNow),f1ReceiverId);
                latest=primaryLatest;
                backendError="读取完成";
                var rows=BackendReader.Rows(latest,"devices").ToArray();
                var ids=new HashSet<string>();
                var now=DateTime.UtcNow;
                bool scanComplete=lastScan!=null && lastScan.Skipped==0;
                var eligible=BatteryHubReader.Candidates(primaryLatest,lastScan);
                var proven=ProvenBatteryHubRoutes(primaryLatest);
                foreach(var row in rows) {
                    string id=BackendReader.Str(row,"id"), vid=BackendReader.VidPid(row);
                    if (id=="" || vid==Battery.Keyboard || vid==Battery.RainyWired) continue;
                    ids.Add(id);
                    var d=devices.FirstOrDefault(x=>x.Id==id);
                    string physical=BackendReader.Str(row,"physicalId");
                    if (physical!="" && devices.Any(device=>device.Visible && device.Id.StartsWith("batteryhub-") &&
                        KeepProvenBatteryTile(device,eligible,proven,now,physical))) {
                        // A fresh scoped result owns this physical device until a valid primary reading wins back.
                        if (d!=null) d.Apply(false,null,now);
                        continue;
                    }
                    if (d==null) { d=new WidgetDevice(id,BackendReader.Str(row,"name")); devices.Add(d); }
                    if (vid!="") d.VidPid=vid;
                    d.Transport=BackendReader.Str(row,"transport");
                    d.Kind=BackendReader.Str(row,"kind"); d.Reader=BackendReader.Str(row,"provider");
                    d.PairCable=BackendReader.Str(row,"pairCable");
                    d.PairReceiver=BackendReader.Str(row,"pairReceiver");
                    int version;
                    if (versions.TryGetValue(id,out version) && version!=EventVersion(id)) continue;
                    if (d.Id.StartsWith("jige-pair-") && lastScan!=null && lastScan.Skipped==0 &&
                        !lastScan.Get(d.VidPid).Present) d.Apply(false,null,now);
                    else if (Absent(d,lastScan)) d.Apply(false,null,now);
                    else if (BackendReader.Str(row,"connectionState")=="disconnected") d.ConfirmLinkLost(now);
                    else if (d.Id!=F1Activity.DisplayId && WidgetDevice.KnownBatteryFailure(d) && BackendReader.Str(row,"connectionState")=="connected") d.ShowKnownBatteryUnavailable(now);
                    else if (d.IsA7Pro) d.ApplyA7Reading(BackendReader.Read(row),now);
                    else d.Apply(true,BackendReader.Read(row),now);
                }
                // A confirmed active office F1 remains addressable, without inventing a battery reading.
                // Clear stale receiver-link values if the defensible B5 01 sample is missing.
                if (f1ReceiverId==Battery.Mouse && f1Ready && f1Activity.Active(now) && scanComplete &&
                    lastScan.Get(Battery.Mouse).Present && !ids.Contains(F1Activity.DisplayId)) {
                    var neutral=devices.FirstOrDefault(d=>d.Id==F1Activity.DisplayId);
                    if(neutral==null) {neutral=new WidgetDevice(F1Activity.DisplayId,"2.4G 鼠标（F1 接收器）");devices.Add(neutral);}
                    neutral.Kind="mouse"; neutral.VidPid=Battery.Mouse; neutral.Transport="USB / 2.4G";
                    neutral.Reader="F1 鼠标活动确认在线；未取得电量字段";
                    neutral.ShowF1Waiting(now);
                    ids.Add(neutral.Id);
                }
                foreach(var d in devices.Where(d=>!ids.Contains(d.Id) && d.Id!=RainyDisplayId && !d.Id.StartsWith("batteryhub-") &&
                    !(d.Id==F1Activity.DisplayId && f1Ready && f1Activity.Active(now)))) d.Apply(false,null,now);
                if (scanComplete) {
                    foreach(var d in devices.Where(d=>d.Id.StartsWith("batteryhub-"))) {
                        string previousPhysical;
                        bool hasProof=provenBatteryHubPhysical.TryGetValue(d.Id,out previousPhysical);
                        if (!eligible.Contains(d.VidPid) || (hasProof
                            ? !KeepProvenBatteryTile(d,eligible,proven,now,previousPhysical)
                            : rows.Any(r=>String.Equals(BackendReader.Str(r,"name"),d.Name,StringComparison.OrdinalIgnoreCase))))
                            d.Apply(false,null,now);
                    }
                } else {
                    // Failed enumeration is not proof of removal. It is also not fresh fallback evidence.
                    foreach(var d in devices.Where(d=>d.Visible && provenBatteryHubPhysical.ContainsKey(d.Id)))
                        if (!d.Last.MeasuredAtUtc.HasValue || now-d.Last.MeasuredAtUtc.Value>TimeSpan.FromSeconds(15))
                            d.Apply(false,null,now);
                }
                RemoveAbsent(lastScan);
                receivedSample=true;
                UpdateBatteryDisplay();
                Record("引擎查询结束 / "+(hotplug?"USB 事件":"电量读取")+"\r\n"+ReportSnapshot());
                QueueBatteryHub();
            } catch(Exception ex) {
                backendError="引擎读取失败："+ex.GetType().Name;
                Record(backendError);
            } finally {
                updating=false;
                if (!closing && !IsDisposed) {
                    var ports=NotificationPorts(lastScan);
                    if (ports!=null) {
                        eventPorts.Clear();
                        foreach(var port in ports) eventPorts[port.Path]=port;
                        notificationReader.Update(ports);
                    }
                    if (forcePending || topologyPending || a7Pending) ScheduleEventPoll();
                    else ScheduleNextPoll();
                }
            }
        }
        // Rendering keeps a proved fallback tile only while the current inventory still names the exact same physical receiver.
        static Dictionary<string,string> ProvenBatteryHubRoutes(Dictionary<string,object> snapshot) {
            var result=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
            foreach(var group in BackendReader.Rows(snapshot,"batteryHubCandidates").GroupBy(BackendReader.VidPid)) {
                if(group.Count()!=1 || group.Key=="") continue;
                var route=group.First();
                var profile=BackendReader.Str(route,"profile");
                var physical=BackendReader.Str(route,"physicalId");
                if(profile!="" && profile!="legacy" && physical!="") result[group.Key]=physical;
            }
            return result;
        }
        bool KeepProvenBatteryTile(WidgetDevice device,HashSet<string> eligible,Dictionary<string,string> routes,
            DateTime now,string physical) {
            string oldPhysical,newPhysical;
            if(!eligible.Contains(device.VidPid) || !routes.TryGetValue(device.VidPid,out newPhysical) ||
                !provenBatteryHubPhysical.TryGetValue(device.Id,out oldPhysical) || oldPhysical!=physical ||
                newPhysical!=physical || !WidgetDevice.HasLevel(device.Last) || device.Cached ||
                !device.Last.MeasuredAtUtc.HasValue) return false;
            var age=now-device.Last.MeasuredAtUtc.Value;
            return age>=TimeSpan.FromSeconds(-5) && age<=TimeSpan.FromSeconds(15);
        }
        // The fallback has its own bounded reader and publishes after the native/MyFinder
        // display. A newer topology or primary snapshot invalidates an in-flight reply.
        async void QueueBatteryHub(bool full=true) {
            if (batteryHub==null || closing || IsDisposed) return;
            batteryHubGeneration++;
            batteryHubPending=true;
            batteryHubFullPending|=full;
            if (batteryHubRunning) return;
            batteryHubRunning=true;
            try {
                while (batteryHubPending && !closing && !IsDisposed) {
                    batteryHubPending=false;
                    bool fullRead=batteryHubFullPending;
                    batteryHubFullPending=false;
                    int generation=batteryHubGeneration;
                    var primary=primaryLatest;
                    var scan=lastScan;
                    if (scan==null || scan.Skipped!=0) continue;
                    var eligible=BatteryHubReader.Candidates(primary,scan);
                    batteryHubTracked.IntersectWith(eligible);
                    if (!fullRead) {
                        eligible.IntersectWith(batteryHubTracked);
                        if (eligible.Count==0) continue;
                    }
                    Dictionary<string,object> response;
                    try {
                        response=await Task.Run(()=>batteryHub.Poll(eligible,8000));
                    } catch(Exception error) {
                        if (closing || IsDisposed) return;
                        if (generation==batteryHubGeneration) {
                            latest["batteryHubStatus"]="读取失败 / "+error.GetType().Name;
                            foreach(var device in devices.Where(d=>d.Id.StartsWith("batteryhub-")))
                                device.Apply(false,null,DateTime.UtcNow);
                            UpdateBatteryDisplay();
                            Record("BatteryHub "+BackendReader.Str(latest,"batteryHubStatus"));
                        }
                        continue;
                    }
                    if (closing || IsDisposed) return;
                    if (generation!=batteryHubGeneration || topologyPending) continue;
                    latest=BatteryHubReader.Merge(primary,response,scan,DateTime.UtcNow,eligible);
                    latest["batteryHubStatus"]=eligible.Count==0?"没有待补充的 USB 设备":
                        "读取完成 / "+BackendReader.Str(response,"elapsedMs")+" ms";
                    var rows=BackendReader.Rows(latest,"devices").Where(r=>BackendReader.Str(r,"engine")=="BatteryHub" &&
                        BackendReader.Str(r,"id").StartsWith("batteryhub-")).ToArray();
                    var ids=new HashSet<string>();
                    foreach(var row in rows) {
                        string id=BackendReader.Str(row,"id");
                        ids.Add(id);
                        string physical=BackendReader.Str(row,"physicalId");
                        if(physical!="") provenBatteryHubPhysical[id]=physical;
                        else provenBatteryHubPhysical.Remove(id);
                        string replaced=BackendReader.Str(row,"replacedPrimaryId");
                        if(replaced!="" && replaced!=id) {
                            var previous=devices.FirstOrDefault(d=>d.Id==replaced);
                            if(previous!=null) previous.Apply(false,null,DateTime.UtcNow);
                        }
                        var device=devices.FirstOrDefault(d=>d.Id==id);
                        if (device==null) {
                            device=new WidgetDevice(id,BackendReader.Str(row,"name"));
                            devices.Add(device);
                        }
                        device.VidPid=BackendReader.VidPid(row);
                        device.Kind=BackendReader.Str(row,"kind");
                        device.Transport=BackendReader.Str(row,"transport");
                        device.Reader="BatteryHub";
                        device.Apply(true,BackendReader.Read(row),DateTime.UtcNow);
                        batteryHubTracked.Add(device.VidPid);
                    }
                    foreach(var device in devices.Where(d=>d.Id.StartsWith("batteryhub-") && !ids.Contains(d.Id))) {
                        provenBatteryHubPhysical.Remove(device.Id);
                        device.Apply(false,null,DateTime.UtcNow);
                    }
                    UpdateBatteryDisplay();
                    Record("BatteryHub "+BackendReader.Str(latest,"batteryHubStatus")+"\r\n"+ReportSnapshot());
                }
            } finally { batteryHubRunning=false; }
        }
        async Task VerifyA7() {
            a7Pending=false;
            var matched=devices.Where(d=>d.IsA7Pro && d.VidPid==Battery.A7).ToArray();
            var device=matched.Length==1?matched[0]:null;
            if (device==null) { ScheduleNextPoll(); return; }
            updating=true;
            try {
                notificationReader.Pause();
                var scan=await Task.Run(()=>WindowsProbe.Scan());
                if (closing) return;
                lastScan=scan;
                if (scan.Skipped==0) {
                    if (device.Id==BackendReader.A7DisplayId && scan.Get(Battery.A7Wired).Present) {
                        QueueRefresh();
                        return;
                    }
                    var reading=await Task.Run(()=>Battery.Query(scan,Battery.A7));
                    if (closing) return;
                    var now=DateTime.UtcNow;
                    if (reading!=null) {
                        reading.Source="几格 A7 Pro 实时查询（通知触发）";
                        reading.MeasuredAtUtc=now;
                    }
                    eventVersions[device.Id]=EventVersion(device.Id)+1;
                    device.ApplyA7Reading(reading,now);
                    UpdateBatteryDisplay();
                    Record("A7 Pro 实时复核："+(WidgetDevice.HasLevel(reading)?reading.Summary:"未获得有效实时回复，收起图标")+"\r\n"+ReportSnapshot());
                    // Wake may repeat the same info message as before sleeping.
                    if (!device.Visible) device.LastA7Notice=null;
                }
            } catch(System.ComponentModel.Win32Exception) {}
            finally {
                updating=false;
                if (!closing && !IsDisposed) {
                    var ports=NotificationPorts(lastScan);
                    if (ports!=null) {
                        eventPorts.Clear();
                        foreach(var port in ports) eventPorts[port.Path]=port;
                        notificationReader.Update(ports);
                    }
                    if (forcePending || topologyPending || a7Pending) ScheduleEventPoll();
                    else ScheduleNextPoll();
                }
            }
        }
        void ScheduleNextPoll() {
            refresh.Stop();
            int followups=Math.Max(pairFollowups,libraryFollowups);
            refresh.Interval=followups>0?(followups>=3?800:2000):
                devices.Any(d=>d.Charging)?30000:60000;
            refresh.Start();
        }

        void UpdateBatteryDisplay() { SyncOpenMiniDevice();
            ObserveUiData();
            var nextState=String.Join("\n",devices.Select(d=>d.Visible?
                d.Id+" "+d.Last.Level+" "+d.Last.Charge+" "+d.Cached+" "+Math.Min(d.Failures,3)+(d.Pending?d.Last.Note:""):""));
            if (displayState!=nextState) {
                displayState=nextState;
                ChangeLayout();
                if(GameVisualSuspended)UpdateTraySummary();
            }
        }

        void ChangeLayout() {
            if(GameVisualSuspended){gameLayoutPending=true;return;}
            gameLayoutPending=false;
            var startOrnaments=layoutOrnamentTween!=null&&layoutOrnamentTween.Theme==ui.WidgetTheme&&layoutOrnamentFrame!=null?layoutOrnamentFrame.Select(n=>n.Clone()).ToArray():WidgetArt.LayoutOrnaments(new RectangleF(6,4,Math.Max(1,width-12),Math.Max(1,height-16)),ui,tiles.Where(t=>t.Alpha>.0001f).Select(t=>new PointF(t.X,t.Y)));
            animationPageDirection=requestedPageDirection;
            requestedPageDirection=0;
            fromWidth=width;
            fromHeight=height;
            fromEmpty=emptyAlpha;
            fromPanel=panelAlpha;
            fromTiles.Clear();
            foreach(var tile in leaving.Concat(tiles)) fromTiles[tile.Device.Id]=tile;
            var visible=OrderedTiles();
            int cap=WidgetUiLayout.PageCapacity(ui.PageSize,ui.Layout,ui.Dense,Zoom,UiWorkingArea().Size,ui.ShowPercent,ui.ItemGap,ui.WidgetTheme);
            uiPages=Math.Max(1,(visible.Count+cap-1)/cap);
            uiPage=Math.Min(uiPage,uiPages-1);
            tiles.Clear();
            tiles.AddRange(visible.Skip(uiPage*cap).Take(cap).Select((d,i)=>new WidgetTile { GlobalIndex=uiPage*cap+i,
                Device=d,Reading=d.Last,Failures=d.Failures,Picture=UiThumbnail(d.Id),HitBottom=ui.ShowPercent?140:103
            }));
            activeLayout=new WidgetUiLayout(tiles.Count,ui.Layout,ui.Dense,ui.ShowPercent,ui.ItemGap,ui.WidgetTheme);
            foreach(var tile in tiles) {
                tile.HitHalfWidth=Math.Min(51,activeLayout.Pitch/2f);
                if(activeLayout.Rows>1) tile.HitBottom=Math.Min(tile.HitBottom,activeLayout.RowSpacing+9);
            }
            leaving.Clear();
            foreach(var tile in fromTiles.Values.Where(t=>!tiles.Any(next=>next.Device.Id==t.Device.Id)))
                leaving.Add(new WidgetTile { Device=tile.Device,Reading=tile.Reading,Failures=tile.Failures,Picture=tile.Picture,GlobalIndex=tile.GlobalIndex });
            targetWidth=tiles.Count==0?CollapsedWidth:activeLayout.Width;
            targetHeight=tiles.Count==0?64:activeLayout.PanelHeight;
            var endOrnaments=WidgetArt.LayoutOrnaments(new RectangleF(6,4,Math.Max(1,targetWidth-12),Math.Max(1,targetHeight-16)),ui,Enumerable.Range(0,tiles.Count).Select(i=>activeLayout.At(i)));
            layoutOrnamentTween=new LayoutOrnamentTween(ui.WidgetTheme,startOrnaments,endOrnaments);layoutOrnamentFrame=startOrnaments;gemSparkTracker.Reset();
            motion.Restart();
            if(tiles.Count>0) UpdateWidgetVisibility();
            if(!visible.Any(d=>d.Id==hovered)){hovered=null;UpdateHoverTarget(null);}
            
#if JIGE_VISUAL_PREVIEW
            if(layoutPreviewManual){ApplyLayoutFrame(0);return;}
#endif
            Animate();
            if (motion.IsRunning && layoutPump!=null) layoutPump.Start();
        }
        void Animate() {
            float duration=ui.Motion==1?155:ui.Motion==3?460:360;
            float t=MotionAllowed?Math.Min(1,(float)motion.Elapsed.TotalMilliseconds/duration):1;
            ApplyLayoutFrame(t);
            if(t>=1)FinishLayoutFrame();
            Render();
        }
        void FinishLayoutFrame() {
            animation.Stop();if(layoutPump!=null)layoutPump.Stop();motion.Stop();leaving.Clear();layoutOrnamentFrame=null;layoutOrnamentTween=null;animationPageDirection=0;UpdateWidgetVisibility();
        }
        // Shared exact geometry path for live layout and offscreen acceptance.
        void ApplyLayoutFrame(float t) {
            float ease=WidgetVisualMotion.LayoutEase(t);
            if(layoutOrnamentTween!=null)layoutOrnamentFrame=layoutOrnamentTween.Frame(ease);
            width=fromWidth+(targetWidth-fromWidth)*ease;
            height=fromHeight+(targetHeight-fromHeight)*ease;
            emptyAlpha=fromEmpty*(1-ease);
            float targetPanel=tiles.Count==0?0:1;
            panelAlpha=fromPanel+(targetPanel-fromPanel)*ease;
            WidgetVisualMotion.ApplyLayoutTiles(t,ease,tiles,leaving,fromTiles,activeLayout,fromWidth,fromHeight,targetWidth,targetHeight,width,height,animationPageDirection);
        }
        void Render() {
            if (closing || !initialized || !Visible || GameVisualSuspended || DedicatedPanelActive) return;
            #if JIGE_VISUAL_PREVIEW
            VisualPreviewRenderCount++;
#endif
            SyncGlassWatch();desktopGlass.Attach(Handle,WantsGlassCapture);
            ApplyPowerFrames();
            if(RenderDock()){gemSparkTracker.Reset();glassTracker.Reset();ClearVisualProjection();return;}
            if(!GlassMotionEnabled)glassTracker.Reset();
            if(!GlassMotionEnabled || ui.WidgetTheme!=10)gemSparkTracker.Reset();
            using(var image=RenderLayoutSurface((ui.BlurStrength==0 && ui.WidgetTheme!=3 && ui.WidgetTheme!=5)?null:desktopGlass.Frame,SystemInformation.HighContrast?Color.Empty:desktopGlass.Foreground,DeviceGlassInk)) {
                CaptureVisualProjection();
                var bounds=new Rectangle(Position(),image.Size);
                if (Bounds!=bounds) Bounds=bounds;
                WidgetArt.Present(Handle,image,bounds.Location,(byte)(255*panelAlpha));
                // Candidate-only evidence: capture the exact real-device bitmap passed to the layered window.
                if(candidateLiveCheck&&ui.WidgetTheme==13&&tiles.Count>0&&!motion.IsRunning&&(tiles.Count>candidateRenderedTiles||RealStarArt.Phase-candidateLastCapture>=2000)){
                    try{image.Save(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"actual-main-render.png"),System.Drawing.Imaging.ImageFormat.Png);candidateRenderedTiles=tiles.Count;candidateLastCapture=RealStarArt.Phase;}catch{}
                }
            }
        }
        Bitmap RenderLayoutSurface(Image backdrop,Color ink,Func<string,Color> deviceInk) {
            var glass=glassTracker.Frame(powerClock.Elapsed.TotalSeconds);
return WidgetArt.Render(width,height,Zoom,ui.Opacity,leaving.Concat(tiles),emptyAlpha,
                receivedSample?"暂未检测到可用设备":"正在读取外设电量…",hovered,ui,uiPage,uiPages,feedback,
                tapScale,tapAngle,0,tiles.Count==0 && emptyAlpha<0.15f,
                backdrop,tappedTile,tapProgress,
                foreground:ink,tiltFrame:LuxuryTiltFrame(),
                glassMotion:glass.Direction,glassEnergy:glass.Energy,glassPointer:glass.Pointer,gemSpark:gemSparkTracker.Frame(powerClock.Elapsed.TotalSeconds),deviceForeground:deviceInk,cacheLuxuryShell:!motion.IsRunning,motionOrnaments:layoutOrnamentFrame);
        }
        [System.Runtime.InteropServices.DllImport("user32.dll",EntryPoint="GetDC")] static extern IntPtr CaptureScreenDC(IntPtr h);
        [System.Runtime.InteropServices.DllImport("user32.dll",EntryPoint="ReleaseDC")] static extern int ReleaseScreenDC(IntPtr h,IntPtr dc);
        [System.Runtime.InteropServices.DllImport("gdi32.dll",EntryPoint="BitBlt",SetLastError=true)] static extern bool CaptureScreenBits(IntPtr dst,int x,int y,int w,int h,IntPtr src,int sx,int sy,uint rop);
        [System.Runtime.InteropServices.DllImport("dwmapi.dll")] static extern int DwmFlush();
        [System.Runtime.InteropServices.DllImport("user32.dll",SetLastError=true)] static extern bool PrintWindow(IntPtr window,IntPtr dc,uint flags);
        static void CaptureCandidateControlPanel(ControlPanelWindow panel,string path){
          Application.DoEvents();
          using(var b=new Bitmap(panel.Width,panel.Height,System.Drawing.Imaging.PixelFormat.Format32bppArgb)){
           bool ok=false;using(var g=Graphics.FromImage(b)){IntPtr dc=g.GetHdc();try{ok=PrintWindow(panel.Handle,dc,2);}finally{g.ReleaseHdc(dc);}}
           if(ok)b.Save(path,System.Drawing.Imaging.ImageFormat.Png);
           else File.WriteAllText(path+".error.txt","Actual HWND PrintWindow failed: "+System.Runtime.InteropServices.Marshal.GetLastWin32Error());
          }
        }
        internal static void CaptureCandidateDesktop(Rectangle rect,string path){
            if(rect.Width<=0||rect.Height<=0)return;
            try {using(var b=new Bitmap(rect.Width,rect.Height, System.Drawing.Imaging.PixelFormat.Format32bppArgb)){
                using(var g=Graphics.FromImage(b)){
                 DwmFlush();IntPtr screen=CaptureScreenDC(IntPtr.Zero),dest=g.GetHdc();
                 try{if(screen==IntPtr.Zero||!CaptureScreenBits(dest,0,0,rect.Width,rect.Height,screen,rect.Left,rect.Top,0x40CC0020u))throw new System.ComponentModel.Win32Exception();}finally{g.ReleaseHdc(dest);if(screen!=IntPtr.Zero)ReleaseScreenDC(IntPtr.Zero,screen);}
                }
                b.Save(path,System.Drawing.Imaging.ImageFormat.Png);
            }}catch(Exception e){File.AppendAllText(path+".error.txt",e.Message);}
        }
        [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)] struct CandidateNativeRect {public int Left,Top,Right,Bottom;}
        [System.Runtime.InteropServices.DllImport("user32.dll",EntryPoint="GetWindowRect")] static extern bool CandidateGetWindowRect(IntPtr hwnd,out CandidateNativeRect rect);
        Rectangle CandidateWindowBounds(){CandidateNativeRect r;if(!CandidateGetWindowRect(Handle,out r))throw new InvalidOperationException("GetWindowRect");return Rectangle.FromLTRB(r.Left,r.Top,r.Right,r.Bottom);}
        readonly List<string> candidatePortalTrace=new List<string>();
        readonly List<Tuple<string,Bitmap>> candidatePortalFrames=new List<Tuple<string,Bitmap>>();
        void CandidateRecordPortal(Rectangle expected){if(!candidateEdgeOnly)return;Rectangle native=CandidateWindowBounds();
            candidatePortalTrace.Add(String.Format(System.Globalization.CultureInfo.InvariantCulture,"{0},{1},{2},{3:F6},{4},{5},{6},{7},{8},{9},{10},{11},{12}",ui.Layout,dockSide,dockMotion.Open?"open":"close",dockMotion.Q,dockClock.ElapsedMilliseconds,native.Left,native.Top,native.Right,native.Bottom,expected.Left,expected.Top,expected.Right,expected.Bottom));}
        void RunActualEdgeCheck(){
            string dir=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"实际程序回归");Directory.CreateDirectory(dir);
            candidateEdgeOpening=true;var log=new List<string>();var sides=new[]{DockSide.Right,DockSide.Left,DockSide.Top,DockSide.Bottom};var modes=candidatePreviewOnly?new int[0]:new[]{1,3,2};
            candidatePortalTrace.Add("layout,side,direction,q,timeMs,left,top,right,bottom,expectedLeft,expectedTop,expectedRight,expectedBottom");
            Action finish=delegate{File.WriteAllLines(Path.Combine(dir,"edge-real-results.txt"),log);File.WriteAllLines(Path.Combine(dir,"edge-native-geometry.csv"),candidatePortalTrace);foreach(var frame in candidatePortalFrames){try{frame.Item2.Save(Path.Combine(dir,frame.Item1),System.Drawing.Imaging.ImageFormat.Png);}finally{frame.Item2.Dispose();}}candidatePortalFrames.Clear();Close();};
            Action<int,Action> after=delegate(int ms,Action body){var t=new System.Windows.Forms.Timer{Interval=ms};t.Tick+=delegate{t.Stop();t.Dispose();try{body();}catch(Exception ex){log.Add("FAIL "+ex);finish();}};t.Start();};
            Action<int,int> next=null;
            next=delegate(int m,int i){
             if(m>=modes.Length){OpenControlPanel();controlPanel.ReviewM1Nav(7);after(500,delegate{
                 var t=controlPanel.ReviewM1Current();t.Tap("detail-star");t.Tap("special");log.Add("preview click once stage="+t.CandidateLaunchStage);CaptureCandidateControlPanel(controlPanel,Path.Combine(dir,"点火阶段1-实机.png"));
                 after(1450,delegate{log.Add("preview automatically stage="+t.CandidateLaunchStage);CaptureCandidateControlPanel(controlPanel,Path.Combine(dir,"点火阶段2-实机.png"));
                   after(1450,delegate{log.Add("preview automatically stage="+t.CandidateLaunchStage);CaptureCandidateControlPanel(controlPanel,Path.Combine(dir,"点火阶段3-实机.png"));
                     after(2600,delegate{log.Add("preview explosion stage="+t.CandidateLaunchStage);CaptureCandidateControlPanel(controlPanel,Path.Combine(dir,"点火爆炸-实机.png"));
                       after(4100,delegate{log.Add("preview returned static="+(!t.CandidateLaunchRunning));CaptureCandidateControlPanel(controlPanel,Path.Combine(dir,"点火复原-实机.png"));finish();});
                     });
                   });
                 });
               });return;}
             if(i>=sides.Length){next(m+1,0);return;}
             candidateEdgeOpening=true;ui.EdgeAutoHide=true;ui.AutoHideGame=false;ui.DockDelay=300;ui.SetEffectiveDockStyle(5);
             if(i==0){ResetDockDraw();ui.Layout=modes[m];ui.Scale=80;ChangeLayout();}
             after(i==0?750:100,delegate{
               var a=UiWorkingArea();var side=sides[i];int x=a.Left+(a.Width-Pixels(width))/2,y=a.Top+(a.Height-Pixels(height))/2;
               if(side==DockSide.Left)x=a.Left+4;else if(side==DockSide.Right)x=a.Right-Pixels(width)-4;else if(side==DockSide.Top)y=a.Top+4;else y=a.Bottom-Pixels(height)-4;
               SetAnchor(new Point(x,y),a);SyncDock(true);Render();bool eligible=DockEligible()&&dockSide==side;
               Rectangle prior=CandidateWindowBounds();log.Add("layout="+ui.Layout+" zoom="+Zoom+" "+side+" eligible="+eligible+" actualSide="+dockSide+" nativeBefore="+prior);
               if(eligible)DockMoveTo(false);Rectangle first=CandidateWindowBounds();log.Add("first close exact="+(first==prior)+" actual="+first);
               after(850,delegate{bool collapsed=dockCollapsed;Rectangle hidden=CandidateWindowBounds();log.Add(side+" collapsed="+collapsed+" q="+dockMotion.Q+" native="+hidden+" targetMatch="+(hidden==dockFrame));if(collapsed)DockMoveTo(true);Rectangle reopen=CandidateWindowBounds();log.Add("first open exact="+(reopen==hidden)+" actual="+reopen);
                 after(850,delegate{Rectangle endRect=CandidateWindowBounds();log.Add(side+" reopened="+(collapsed&&dockMotion.Q<.01f)+" q="+dockMotion.Q+" finalExact="+(endRect==prior)+" native="+endRect);next(m,i+1);});});
             });
            };
            after(candidatePreviewOnly?650:7000,delegate{next(0,0);});
        }
        void RunActualAcceptance(){
            string dir=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"实际程序回归");Directory.CreateDirectory(dir);
            var results=new List<string>();bool edgeClosed=false,edgeReopened=false;string activeKind=null;
            Action<int,Action> after=delegate(int ms,Action body){var t=new System.Windows.Forms.Timer{Interval=ms};t.Tick+=delegate{t.Stop();t.Dispose();try{body();}catch(Exception ex){results.Add("FAIL "+ex);File.WriteAllLines(Path.Combine(dir,"results.txt"),results);}};t.Start();};
            Action<string> open=delegate(string kind){activeKind=kind;var d=OrderedTiles().FirstOrDefault(x=>kind=="audio"?x.IsAudio:x.Kind==kind);if(d==null){results.Add("MISSING real "+kind);return;}ShowQuickCenter(d,true,true);};
            Action<string> snap=delegate(string kind){if(quickCenter==null||quickCenter.IsDisposed){results.Add("FAIL real "+kind+" mini not visible");return;}using(var x=quickCenter.SnapshotDedicated()){x.Save(Path.Combine(dir,"真实-"+kind+"-mini.png"),System.Drawing.Imaging.ImageFormat.Png);}results.Add("PASS real "+kind+" mini size "+quickCenter.ClientSize+" dedicated="+DedicatedPanelActive);if(DedicatedPanelActive)dedicatedPanel.Reverse(false);else CloseQuickCenter();};
            after(1000,delegate{var a=UiWorkingArea();SetAnchor(new Point(a.Left+(a.Width-Pixels(width))/2,a.Top+(a.Height-Pixels(height))/2),a);SyncDock(true);Render();});after(7000,delegate{results.Add("transition context: visible="+Visible+" motion="+MotionAllowed+" game="+gameActive+" dock="+dockMotion.Q);using(var x=RenderLayoutSurface(null,Color.Empty,DeviceGlassInk))x.Save(Path.Combine(dir,"真实-星旅组件.png"),System.Drawing.Imaging.ImageFormat.Png);results.Add("PASS actual main theme="+ui.WidgetTheme+" tiles="+tiles.Count);open("mouse");});
            after(10500,delegate{snap("mouse");});
            after(11800,delegate{open("keyboard");});
            after(15300,delegate{snap("keyboard");});
            after(16600,delegate{open("audio");});
            after(20500,delegate{snap("audio");});
            after(22000,delegate{CloseQuickCenter();var a=UiWorkingArea();SetAnchor(new Point(a.Right-Pixels(width)-6,a.Top+(a.Height-Pixels(height))/2),a);SyncDock(true);if(DockEligible()&&dockSide!=DockSide.None)DockMoveTo(false);});
            after(23700,delegate{edgeClosed=dockCollapsed;results.Add("actual edge collapsed="+edgeClosed);if(edgeClosed){using(var img=dockBuffer.Ensure(Math.Max(2,dockFrame.Width),Math.Max(2,dockFrame.Height)).Clone(new Rectangle(0,0,dockFrame.Width,dockFrame.Height),System.Drawing.Imaging.PixelFormat.Format32bppPArgb)){img.Save(Path.Combine(dir,"真实-火箭隐藏边缘.png"),System.Drawing.Imaging.ImageFormat.Png);}candidateEdgeOpening=true;DockMoveTo(true);after(720,delegate{edgeReopened=dockMotion.Q<.01f;candidateEdgeOpening=false;results.Add("actual edge reopened="+edgeReopened);});}});
            after(25500,delegate{results.Add("actual backend device count="+devices.Count);results.AddRange(devices.Select(d=>d.Kind+" "+(d.Last==null?"未读取":d.Last.Level)));File.WriteAllLines(Path.Combine(dir,"results.txt"),results);File.WriteAllLines(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"real-device-check.txt"),results);
                OpenControlPanel();controlPanel.ReviewM1Nav(7);
                after(350,delegate{
                  CaptureCandidateControlPanel(controlPanel,Path.Combine(dir,"桌面实机-主题广场.png"));var t=controlPanel.ReviewM1Current();
                  t.Tap("detail-star");CaptureCandidateControlPanel(controlPanel,Path.Combine(dir,"桌面实机-主题详情.png"));
                  t.Tap("charge");
                  after(220,delegate{CaptureCandidateControlPanel(controlPanel,Path.Combine(dir,"桌面实机-充电预览.png"));
                    t.Tap("special");after(220,delegate{CaptureCandidateControlPanel(controlPanel,Path.Combine(dir,"桌面实机-点火预览.png"));
                      t.Tap("static");t.Tap("mine");CaptureCandidateControlPanel(controlPanel,Path.Combine(dir,"桌面实机-我的主题.png"));
                      controlPanel.ReviewM1Nav(2);controlPanel.ReviewM1Scroll(430);
                      after(200,delegate{CaptureCandidateControlPanel(controlPanel,Path.Combine(dir,"桌面实机-主题库收起.png"));
                        Func<Control,string,Button> find=null;find=(c,name)=>{var btn=c as Button;if(btn!=null&&btn.AccessibleName==name)return btn;foreach(Control x in c.Controls){var z=find(x,name);if(z!=null)return z;}return null;};
                        var cat=new[]{"官方简约","个性化","老钱风"};bool all=true;
                        foreach(string name in cat){var toggle=find(controlPanel,name+"展开");if(toggle==null){all=false;break;}toggle.PerformClick();if(find(controlPanel,name+"收起")==null){all=false;break;}}
                        after(90,delegate{
                          CaptureCandidateControlPanel(controlPanel,Path.Combine(dir,"桌面实机-主题库展开中.png"));
                          after(300,delegate{
                            controlPanel.ReviewM1Scroll(430);CaptureCandidateControlPanel(controlPanel,Path.Combine(dir,"桌面实机-主题库展开.png"));
                            var fold=find(controlPanel,"个性化收起");if(fold!=null)fold.PerformClick();
                            bool independent=all&&find(controlPanel,"官方简约收起")!=null&&find(controlPanel,"个性化展开")!=null&&find(controlPanel,"老钱风收起")!=null;
                            after(320,delegate{
                              CaptureCandidateControlPanel(controlPanel,Path.Combine(dir,"桌面实机-个性化单独收起.png"));
                              results.Add(independent?"PASS actual categories expand and fold independently":"FAIL independent category expansion");
                              foreach(string name in cat){var toggle=find(controlPanel,name+"收起");if(toggle!=null)toggle.PerformClick();}
                              after(320,delegate{
                                controlPanel.ReviewM1Scroll(430);CaptureCandidateControlPanel(controlPanel,Path.Combine(dir,"桌面实机-主题库全部收起.png"));
                                controlPanel.ReviewM1Nav(3);controlPanel.ReviewM1Scroll(220);
                                after(650,delegate{
                                  CaptureCandidateControlPanel(controlPanel,Path.Combine(dir,"桌面实机-通知提醒.png"));
                                  controlPanel.ReviewM1Nav(6);
                                  after(650,delegate{
                                    CaptureCandidateControlPanel(controlPanel,Path.Combine(dir,"桌面实机-关于.png"));
                                    results.Add("actual control panel centered bounds "+controlPanel.Bounds);File.WriteAllLines(Path.Combine(dir,"results.txt"),results);File.WriteAllLines(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"real-device-check.txt"),results);Close();
                                  });
                                });
                              });
                            });
                          });
                        });
                      });
                    });
                  });
                });
            });
        }
        protected override void OnFormClosing(FormClosingEventArgs e) {
            closing=true;
            AbortDedicatedPanel();
            StopRainyWireless();
            refresh.Stop();
            animation.Stop();if(layoutPump!=null)layoutPump.Stop();
            SaveSettings();
            base.OnFormClosing(e);
        }
        protected override void Dispose(bool disposing) {
            if (disposing) {
                if(rainyCancellation!=null)rainyCancellation.Cancel();
                StopAudioWidget();
                StopWidgetUi();
                tray.Dispose();
                if (deviceEvents!=null) deviceEvents.Dispose();
                if (hidNotifications!=null) hidNotifications.Dispose();
                if (notificationReader!=null) notificationReader.Dispose();
                backend.Dispose();
                dpiHoverTimer.Dispose();
                ThreadPool.QueueUserWorkItem(delegate { quickDpiBackend.Dispose(); });
                ThreadPool.QueueUserWorkItem(delegate { dialogDpiBackend.Dispose(); });
                if(quickDpiBatteryHub!=null) ThreadPool.QueueUserWorkItem(delegate { quickDpiBatteryHub.Dispose(); });
                if (batteryHub!=null) ThreadPool.QueueUserWorkItem(delegate { batteryHub.Dispose(); });
                if (f1Reader!=null) ThreadPool.QueueUserWorkItem(delegate { f1Reader.Dispose(); });
                if (dpiBatteryHub!=null) ThreadPool.QueueUserWorkItem(delegate { dpiBatteryHub.Dispose(); });
                batteryHubWatch.Dispose();
                if (report!=null && !report.IsDisposed) report.Close();
                if (dpiDialog!=null && !dpiDialog.IsDisposed) dpiDialog.Close();
                refresh.Dispose();
                cableWatch.Dispose();
                animation.Dispose();if(layoutPump!=null)layoutPump.Dispose();
                menu.Dispose();
                icon.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}



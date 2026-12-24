#if JIGE_VISUAL_PREVIEW
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace JiGe {
    // Compiled only into the separately named visual test executable. No hardware clients, app data writes or ordinary program startup.
    internal sealed partial class Widget {
        internal static readonly bool VisualPreviewFlag=true;
        int mockDpi=2,mockVolume=46,mockInputVolume=68; bool mockMuted,mockInputMuted; string mockOutput="preview-speakers",mockInput="preview-mic";
        internal void LoadVisualPreviewPreferences() {
            if(ui==null) {
                ui=new WidgetUiPreferences {AlwaysOnTop=true,Layout=0,PageSize=4,WidgetTheme=3,Opacity=100,Motion=2};
                controlPreferences=new ControlPreferences();notificationOptions=new UiNotificationOptions();
                ordering=new WidgetOrder();
            }
        }
        void StartVisualPreview() {
            Text="几格 0.8.6 · 模拟设备实测预览";
            receivedSample=true; SetUiStyles(); ReadSystemMotion();
            gameWatch.Tick+=delegate {if(!closing && initialized && (ui.WidgetTheme==3 || ui.WidgetTheme==5))RefreshDesktopGlassFrame(DateTime.UtcNow);};
            gameWatch.Start();uiTimer.Start();
            ConfigureVisualPreview(3,0,3,false,1,false);
        }
        void TickVisualPreview() {
            if(closing || !initialized)return;
            var now=DateTime.UtcNow;
            if(!dockTimer.Enabled)TickDock();
            RefreshDesktopGlassFrame(now);
            if(Visible && (PowerNeedsFrame() || luxuryTilt.NeedsFrame || HoverNeedsFrame() || glassTracker.NeedsFrame))uiFrames.Start();
        }
        void VisualPreviewMockContext(QuickDeviceContext context) {
            if(context==null || !context.Mouse)return;
            int[] stages={400,800,1600,3200};
            context.ReadDpi=()=>Task.FromResult(new QuickDpiState(stages[mockDpi],stages,mockDpi,true,"模拟档位，仅供视觉验收"));
            context.ApplyDpi=i=>{
                if(i>=0&&i<stages.Length)mockDpi=i;
                return Task.FromResult(new QuickDpiState(stages[mockDpi],stages,mockDpi,true,"模拟档位，未写入硬件"));
            };
        }
        OutputSnapshot VisualPreviewReadOutputs() {
            return new OutputSnapshot(new[]{new OutputDevice("preview-speakers","模拟扬声器",false),
                new OutputDevice("preview-headphones","模拟耳机",true)},mockOutput,mockOutput);
        }
        QuickAudioActions VisualPreviewAudioActions() {
            return new QuickAudioActions{DragOutputLevel=(id,v)=>{mockVolume=v;return true;},DragInputLevel=(id,v)=>{mockInputVolume=v;return true;},
                ReadLevel=id=>new EndpointLevel(mockVolume,mockMuted,0),
                Select=id=>{if(id!="preview-speakers"&&id!="preview-headphones")return false;mockOutput=id;return true;},
                SetLevel=(id,v,m)=>{if(v.HasValue)mockVolume=Math.Max(0,Math.Min(100,v.Value));if(m.HasValue)mockMuted=m.Value;return true;},
                ReadInputs=()=>new OutputSnapshot(new[]{new OutputDevice("preview-mic","模拟麦克风",false),new OutputDevice("preview-headset-mic","模拟耳机麦克风",true)},mockInput,mockInput),
                ReadInputLevel=id=>new EndpointLevel(mockInputVolume,mockInputMuted,0),
                SelectInput=id=>{if(id!="preview-mic"&&id!="preview-headset-mic")return false;mockInput=id;return true;},
                SetInputLevel=(id,v,m)=>{if(v.HasValue)mockInputVolume=Math.Max(0,Math.Min(100,v.Value));if(m.HasValue)mockInputMuted=m.Value;return true;}
            };
        }
        internal void ConfigureVisualPreview(int theme,int layout,int count,bool edge,int style,bool dense) {
            if(!initialized || closing)return;
            AbortDedicatedPanel();CloseQuickCenter();ResetDockDraw();
            ui.WidgetTheme=theme;ui.Accent=ThemeCatalog.Accent(theme);ui.Layout=layout;ui.Dense=dense;
            ui.PageSize=4;ui.AlwaysOnTop=true;ui.EdgeAutoHide=edge;ui.DockCount=3;
            ui.SetEffectiveDockStyle(Math.Min(style,WidgetUiPreferences.HasSpecialDockStyles(theme)?5:3));
            ui.DockDelay=600;ui.DockApproach=100;ui.Motion=2;uiPage=0;
            devices.Clear();audioWidget=null;
            var names=new[]{"模拟鼠标","模拟键盘","备用鼠标","备用键盘","控制器","耳机电量","第二鼠标","第二键盘","备用控制器"};
            int[] values={92,67,71,32,93,24,78,65,45};
            for(int i=0;i<count;i++){
                if(i==2){ audioWidget=WidgetDevice.AudioTile(VisualPreviewReadOutputs());continue; }
                int n=Math.Min(i,names.Length-1);
                string kind=i%2==0?"mouse":"keyboard";if(i>=4)kind="mouse";
                var d=new WidgetDevice("visual-fixture-"+i,names[n]){Kind=kind,VidPid="",Transport="模拟2.4G"};
                d.Apply(true,new Reading("模拟测试"){Level=values[n]+"%",Online="已响应",Charge="未充电",Source="模拟测试"},DateTime.UtcNow);
                devices.Add(d);
            }
            glassTracker.Reset();luxuryTilt.Reset();visualHover.Close();hovered=null;
            receivedSample=true; userHidden=false;
            ChangeLayout();SetUiStyles();
            PlaceVisualPreview(edge);
            Render();SyncDock(true);
        }
        internal void PlaceVisualPreview(bool edge) {
            if(!initialized || closing)return;
            var screen=Screen.PrimaryScreen;
            var area=screen.WorkingArea;
            if(edge){
                anchorFraction=1;anchorX=area.Right-5;anchorY=area.Top+Math.Max(110,(area.Height-Pixels(targetHeight))/2);
            }else{
                anchorFraction=.5f;anchorX=area.Left+area.Width/2;
                anchorY=area.Top+Math.Max(150,(area.Height-Pixels(targetHeight))/2);
            }
            if(!motion.IsRunning)Render();
            SyncDock(true);
        }
                internal Rectangle VisualBounds {get{return Bounds;}}
        internal FlowLayoutPanel VisualDpiFlow {get{return quickCenter==null?null:quickCenter.Controls.OfType<FlowLayoutPanel>().FirstOrDefault();}}
        internal void VisualDpiPointer(int index,int oldIndex,int x){
            var flow=VisualDpiFlow;if(flow==null)return;var buttons=flow.Controls.OfType<Button>().ToArray();
            if(oldIndex!=index&&oldIndex>=0&&oldIndex<buttons.Length)buttons[oldIndex].GetType().GetMethod("OnMouseLeave",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).Invoke(buttons[oldIndex],new object[]{EventArgs.Empty});
            if(index<0||index>=buttons.Length)return;var b=buttons[index];if(index!=oldIndex)b.GetType().GetMethod("OnMouseEnter",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).Invoke(b,new object[]{EventArgs.Empty});
            b.GetType().GetMethod("OnMouseMove",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).Invoke(b,new object[]{new MouseEventArgs(MouseButtons.None,0,x,10,0)});
        }
        internal bool VisualDedicatedReady {get{return dedicatedPanel!=null&&dedicatedPanel.Ready;}}
        internal Point VisualTilePoint(int index){
            if(index<0||index>=tiles.Count)return Point.Empty;
            return new Point((int)(tiles[index].X*Zoom),(int)((tiles[index].Y+60)*Zoom));
        }
        internal void VisualClosePanel(){if(dedicatedPanel!=null)dedicatedPanel.Reverse(false);}
        internal void VisualOpenTile(int i){if(i>=0&&i<tiles.Count)ShowQuickCenter(tiles[i].Device,false,true);}
        internal Rectangle VisualPanelCanvas{get{return dedicatedPanel!=null?dedicatedPanel.Canvas:Bounds;}}
        internal Color VisualInk {get{return desktopGlass.Foreground;}}
        internal double VisualSampleLuma {get{return desktopGlass.SampleLuminance;}}
        internal void VisualSetOpacity(int value){ui.Opacity=value;Render();}
        internal void VisualSetBlur(int value){ui.BlurStrength=Math.Max(0,Math.Min(100,value));RefreshDesktopGlassFrame(DateTime.UtcNow);Render();SyncDock(true);}
        internal void VisualSetIconStyle(int value){ui.IconStyle=Math.Max(0,Math.Min(2,value));Render();SyncDock(true);}
    }

    internal sealed class VisualPreview086Window:Form {
        readonly ComboBox themes=new ComboBox(),layouts=new ComboBox(),styles=new ComboBox();
        readonly NumericUpDown count=new NumericUpDown(); readonly NumericUpDown blur=new NumericUpDown(); readonly ComboBox iconStyle=new ComboBox(); int grayTone=-1; Bitmap woodSample; bool showWood;
        readonly CheckBox edge=new CheckBox{Text="边缘隐藏",AutoSize=true},dense=new CheckBox{Text="紧凑",AutoSize=true};
        readonly Button backdrop=new Button{Text="切换浅/深背景",AutoSize=true};
        readonly Label status=new Label{AutoSize=true,Text="模拟设备；未读写真实外设"};
        Widget widget; bool dark=true,initializing=true; string recording;
        readonly FlowLayoutPanel strip=new FlowLayoutPanel();
        internal VisualPreview086Window(string recordPath=null){
            recording=recordPath; if(recording!=null)TopMost=true;
            Text="几格 0.8.6 实地视觉预览（不替换现用版，不读取硬件）";
            StartPosition=FormStartPosition.CenterScreen;Size=new Size(980,680);MinimumSize=new Size(760,480);
            WindowState=FormWindowState.Maximized;DoubleBuffered=true;
            strip.Dock=DockStyle.Top;strip.AutoSize=true;strip.Padding=new Padding(12,10,10,10);strip.BackColor=Color.FromArgb(242,246,250);
            strip.WrapContents=true;
            themes.DropDownStyle=ComboBoxStyle.DropDownList;themes.Width=126;for(int i=0;i<ThemeCatalog.Count;i++)themes.Items.Add(ThemeCatalog.Name(i));themes.SelectedIndex=3;
            layouts.DropDownStyle=ComboBoxStyle.DropDownList;layouts.Width=90;layouts.Items.AddRange(new object[]{"智能排列","横向","网格","纵向"});layouts.SelectedIndex=0;
            count.Minimum=1;count.Maximum=9;count.Value=3;count.Width=50;
            styles.DropDownStyle=ComboBoxStyle.DropDownList;styles.Width=112;styles.Items.AddRange(new object[]{"光痕","双环","微点","低电优先","完整贴边","黑框收纳"});styles.SelectedIndex=1;
            strip.Controls.Add(new Label{Text="主题",AutoSize=true,Margin=new Padding(0,7,0,0)});strip.Controls.Add(themes);
            strip.Controls.Add(layouts);strip.Controls.Add(new Label{Text="设备数",AutoSize=true,Margin=new Padding(0,7,0,0)});strip.Controls.Add(count);
            blur.Minimum=0;blur.Maximum=100;blur.Value=0;blur.Width=54;iconStyle.DropDownStyle=ComboBoxStyle.DropDownList;iconStyle.Width=96;iconStyle.Items.AddRange(new object[]{"实心图标","线性图标","轮廓图标"});iconStyle.SelectedIndex=0;strip.Controls.Add(new Label{Text="模糊",AutoSize=true,Margin=new Padding(0,7,0,0)});strip.Controls.Add(blur);strip.Controls.Add(iconStyle);strip.Controls.Add(dense);strip.Controls.Add(edge);strip.Controls.Add(styles);strip.Controls.Add(backdrop);
            var center=new Button{Text="重新定位",AutoSize=true};strip.Controls.Add(center);strip.Controls.Add(status);
            Controls.Add(strip);status.Margin=new Padding(5,7,5,0);
            themes.SelectedIndexChanged+=Change;layouts.SelectedIndexChanged+=Change;styles.SelectedIndexChanged+=Change;count.ValueChanged+=Change;edge.CheckedChanged+=Change;dense.CheckedChanged+=Change;
            backdrop.Click+=delegate{dark=!dark;Invalidate();Update();};
            center.Click+=delegate{if(widget!=null)widget.PlaceVisualPreview(edge.Checked);};blur.ValueChanged+=delegate{if(widget!=null)widget.VisualSetBlur((int)blur.Value);};iconStyle.SelectedIndexChanged+=delegate{if(widget!=null)widget.VisualSetIconStyle(iconStyle.SelectedIndex);};
            Shown+=async delegate{widget=new Widget();widget.Show(this);initializing=false;Change(this,EventArgs.Empty);if(recording!=null)await RecordControlled();};
            FormClosing+=delegate{if(widget!=null&&!widget.IsDisposed)widget.Close();};
        }
        void Change(object sender,EventArgs e){
            if(initializing||widget==null||widget.IsDisposed)return;
            if(themes.SelectedIndex!=10&&themes.SelectedIndex!=12&&styles.SelectedIndex>3){styles.SelectedIndex=1;return;}
            widget.ConfigureVisualPreview(themes.SelectedIndex,layouts.SelectedIndex,(int)count.Value,edge.Checked,styles.SelectedIndex,dense.Checked);widget.VisualSetBlur((int)blur.Value);widget.VisualSetIconStyle(iconStyle.SelectedIndex);
        }
        protected override void OnPaintBackground(PaintEventArgs e) {
            var g=e.Graphics;if(showWood&&woodSample!=null){using(var br=new TextureBrush(woodSample,WrapMode.Tile))g.FillRectangle(br,ClientRectangle);return;}if(grayTone>=0){g.Clear(Color.FromArgb(grayTone,grayTone,grayTone));using(var pen=new Pen(Color.FromArgb(Math.Min(255,grayTone+12),Math.Min(255,grayTone+12),Math.Min(255,grayTone+12)),3))for(int y=strip.Height+15;y<Height;y+=25)g.DrawLine(pen,0,y,Width,y);return;}g.Clear(dark?Color.FromArgb(32,44,66):Color.FromArgb(231,238,246));g.SmoothingMode=SmoothingMode.AntiAlias;
            // real native backing window, not the widget texture input; desktop capture sees this pattern through the actual glass.
            using(var p=new Pen(dark?Color.FromArgb(104,142,198):Color.FromArgb(136,167,194),4)){
                for(int i=-Height;i<Width+Height;i+=88)g.DrawLine(p,i,0,i+Height,Height);
            }
            using(var b=new SolidBrush(dark?Color.FromArgb(47,66,94):Color.FromArgb(250,253,255)))
                g.FillRectangle(b,Width/2,strip.Height,Width/2,Height-strip.Height);
            using(var p=new Pen(dark?Color.FromArgb(100,139,187):Color.FromArgb(145,169,189),3))
                for(int y=strip.Height+30;y<Height;y+=38)g.DrawLine(p,Width/2+12,y,Width-12,y);
            using(var font=new Font("Microsoft YaHei UI",16,FontStyle.Bold))
            using(var text=new SolidBrush(dark?Color.White:Color.FromArgb(40,53,70))){
                g.DrawString("测试背景 A · 斜线",font,text,20,strip.Height+20);
                g.DrawString("测试背景 B · 横线",font,text,Width/2+20,strip.Height+20);
            }
        }
        [DllImport("user32.dll")] static extern IntPtr GetTopWindow(IntPtr h);
        [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr h,uint cmd);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h,out uint pid);
        [StructLayout(LayoutKind.Sequential)] struct NativeRect {public int L,T,R,B;}
        [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h,out NativeRect r);
        [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h,int attribute,out int value,int size);
        [DllImport("dwmapi.dll")] static extern int DwmFlush();
        [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr hwnd);
        [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr hwnd,IntPtr dc);
        [DllImport("gdi32.dll")] static extern bool BitBlt(IntPtr dest,int x,int y,int w,int h,IntPtr src,int sx,int sy,uint op);
        [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr h,int msg,IntPtr w,IntPtr l);
        bool OwnCaptureRegion(Rectangle b) {
            if(!RectangleToScreen(ClientRectangle).Contains(b))return false;
            uint own=(uint)Process.GetCurrentProcess().Id;
            for(IntPtr h=GetTopWindow(IntPtr.Zero);h!=IntPtr.Zero;h=GetWindow(h,2)){
                if(h==Handle)return true;
                uint pid;GetWindowThreadProcessId(h,out pid);if(pid==own||!IsWindowVisible(h))continue;
                int cloaked;if(DwmGetWindowAttribute(h,14,out cloaked,4)==0&&cloaked!=0)continue;
                NativeRect r;if(GetWindowRect(h,out r)&&Rectangle.FromLTRB(r.L,r.T,r.R,r.B).IntersectsWith(b))return false;
            }
            return false;
        }
        void CaptureStage(Rectangle r,string file){
            if(!OwnCaptureRegion(r))throw new InvalidOperationException("Capture refused: another application intersects the controlled preview window.");
            DwmFlush();
            using(var bmp=new Bitmap(r.Width,r.Height,PixelFormat.Format24bppRgb)){
                using(var g=Graphics.FromImage(bmp)){var src=GetDC(IntPtr.Zero);var dst=g.GetHdc();try{if(!BitBlt(dst,0,0,r.Width,r.Height,src,r.X,r.Y,0x40CC0020))throw new InvalidOperationException("Screen BitBlt failed");}finally{g.ReleaseHdc(dst);ReleaseDC(IntPtr.Zero,src);}}
                if(!OwnCaptureRegion(r))throw new InvalidOperationException("Capture refused: preview no longer unobstructed.");
                bmp.Save(file,ImageFormat.Png);
            }
        }
        void MoveWidget(int x,int y) {
            SendMessage(widget.Handle,0x0200,IntPtr.Zero,(IntPtr)((y<<16)|(x&65535)));
        }
        void StageTone(int value,bool isDark){showWood=false;grayTone=value;dark=isDark;Invalidate();Update();}
        async Task RecordGlassReturn(string log){
            // The only background texture is cropped from the exposed lower margin of the user's screenshot.
            // It deliberately excludes their widget. The synthetic native backing window repeats the crop.
            using(var input=new Bitmap(Path.Combine(Path.GetDirectoryName(Path.GetDirectoryName(recording)),"用户反馈","image(20261222-170912).png"))){
                woodSample=input.Clone(new Rectangle(0,input.Height-8,input.Width,8),PixelFormat.Format24bppRgb);
            }
            foreach(int theme in new[]{3,5}){
                themes.SelectedIndex=theme;count.Value=3;blur.Value=0;iconStyle.SelectedIndex=0;widget.VisualSetOpacity(86);
                showWood=true;Invalidate();Update();await Task.Delay(1800);
                var box=widget.VisualBounds;var crop=box;crop.Inflate(25,25);
                var dir=Path.Combine(recording,"return-"+theme);Directory.CreateDirectory(dir);
                var sw=Stopwatch.StartNew();
                for(int i=0;i<180;i++){
                    if(i==25)StageTone(-1,false);
                    if(i==82){showWood=true;Invalidate();Update();}
                    if(i>=125&&i<145)MoveWidget(10+(box.Width-20)*(i-125)/19,box.Height/2);
                    if(i==145)SendMessage(widget.Handle,0x02A3,IntPtr.Zero,IntPtr.Zero);
                    CaptureStage(crop,Path.Combine(dir,i.ToString("D3")+"-"+sw.ElapsedMilliseconds+".png"));
                    if(i%5==0)File.AppendAllText(log,"theme="+theme+" i="+i+" wood="+showWood+" luma="+widget.VisualSampleLuma+" ink="+widget.VisualInk+Environment.NewLine);
                    await Task.Delay(30);
                }
                if(widget.VisualInk.R<250)throw new InvalidOperationException("White recovery failed in actual DWM capture "+theme);
                File.AppendAllText(log,"PASS actual DWM recovery white "+theme+Environment.NewLine);
            }
            woodSample.Dispose();woodSample=null;File.AppendAllText(log,"DONE GlassReturn "+DateTime.Now+Environment.NewLine);
        }
        async Task RecordGlass086(string log){
            foreach(int theme in new[]{3,5}){
                themes.SelectedIndex=theme;count.Value=3;blur.Value=0;iconStyle.SelectedIndex=0;StageTone(-1,true);await Task.Delay(1700);
                var box=widget.VisualBounds;var crop=box;crop.Inflate(42,42);
                var dir=Path.Combine(recording,"contrast-"+theme);Directory.CreateDirectory(dir);var sw=Stopwatch.StartNew();
                for(int i=0;i<130;i++){
                    if(i>=10&&i<45&&i%5==0)StageTone((i/5)%2==0?147:160,true);
                    if(i==45)StageTone(-1,false);
                    if(i==88)StageTone(-1,true);
                    if(i>=102&&i<117)MoveWidget(10+(box.Width-20)*(i-102)/14,box.Height/2);
                    if(i==117)SendMessage(widget.Handle,0x02A3,IntPtr.Zero,IntPtr.Zero);
                    CaptureStage(crop,Path.Combine(dir,i.ToString("D3")+"-"+sw.ElapsedMilliseconds+".png"));
                    if(i%5==0)File.AppendAllText(log,"theme="+theme+" i="+i+" tone="+grayTone+" dark="+dark+" sampleLuma="+widget.VisualSampleLuma+" ink="+widget.VisualInk+Environment.NewLine);
                    await Task.Delay(17);
                }
                File.AppendAllText(log,"theme "+theme+" final ink "+widget.VisualInk+Environment.NewLine);
            }
            foreach(int theme in new[]{0,3,5}){
                themes.SelectedIndex=theme;StageTone(-1,false);await Task.Delay(1200);var crop=widget.VisualBounds;crop.Inflate(35,35);
                foreach(int v in new[]{0,25,50,75,100}){
                    blur.Value=v;widget.VisualSetBlur(v);await Task.Delay(900);
                    CaptureStage(crop,Path.Combine(recording,"blur-"+theme+"-"+v.ToString("D3")+".png"));
                }
            }
            themes.SelectedIndex=10;StageTone(-1,true);await Task.Delay(800);var c=widget.VisualBounds;c.Inflate(18,18);
            for(int style=0;style<3;style++){iconStyle.SelectedIndex=style;await Task.Delay(250);CaptureStage(c,Path.Combine(recording,"audio-style-"+style+".png"));}
            File.AppendAllText(log,"DONE Glass086 "+DateTime.Now+Environment.NewLine);
        }
        async Task RecordDpiHover(string log){
            foreach(int theme in recording.EndsWith("DPI实测重试")?new[]{10}:new[]{0,10,12}){
                themes.SelectedIndex=theme;count.Value=3;StageTone(-1,true);await Task.Delay(600);
                widget.VisualOpenTile(0);for(int i=0;i<100&&!widget.VisualDedicatedReady;i++)await Task.Delay(20);
                await Task.Delay(350);var flow=widget.VisualDpiFlow;if(flow==null||flow.Controls.Count<4)throw new InvalidOperationException("DPI pane not ready");
                var crop=flow.RectangleToScreen(flow.ClientRectangle);crop.Inflate(8,8);crop=Rectangle.Intersect(crop,RectangleToScreen(ClientRectangle));
                var dir=Path.Combine(recording,"dpi-"+theme);Directory.CreateDirectory(dir);var sw=Stopwatch.StartNew();int previous=-1;
                for(int i=0;i<90;i++){
                    if(!widget.VisualDedicatedReady||flow.IsDisposed||flow.Controls.Count<4)throw new InvalidOperationException("DPI hover capture interrupted by closing panel");int index=i<8||i>=76?-1:Math.Min(3,(i-8)/17);
                    widget.VisualDpiPointer(index,previous,10+i%12);previous=index;
                    CaptureStage(crop,Path.Combine(dir,i.ToString("D3")+"-"+sw.ElapsedMilliseconds+".png"));
                    await Task.Delay(30);
                }
                File.AppendAllText(log,"PASS actual DPI hover native DWM frames "+theme+" "+flow.Controls.Count+Environment.NewLine);
                widget.VisualClosePanel();await Task.Delay(750);
            }
            File.AppendAllText(log,"DONE DPI "+DateTime.Now+Environment.NewLine);
        }
        async Task RecordControlled(){
            Directory.CreateDirectory(recording);
            string log=Path.Combine(recording,"recording.txt");
            try{
                await Task.Delay(850);if(recording.EndsWith("DPI实测")||recording.EndsWith("DPI实测重试")){await RecordDpiHover(log);return;}if(recording.EndsWith("回色实测")){await RecordGlassReturn(log);return;}if(recording.EndsWith("玻璃与图标")){await RecordGlass086(log);return;}
                if(!recording.EndsWith("专属收展"))foreach(int theme in new[]{3,5}){
                    themes.SelectedIndex=theme;count.Value=3;dark=true;Invalidate();Update();
                    await Task.Delay(1200);
                    var box=widget.VisualBounds; var crop=box;crop.Inflate(48,48);
                    var dir=Path.Combine(recording,"glass-"+theme);Directory.CreateDirectory(dir);
                    File.AppendAllText(log,"theme "+theme+" dark ink "+widget.VisualInk+" bounds "+box+Environment.NewLine);
                    var sw=Stopwatch.StartNew();
                    for(int i=0;i<62;i++){
                        if(i<25)MoveWidget(10+(box.Width-20)*i/24,box.Height/2);
                        if(i==25)SendMessage(widget.Handle,0x02A3,IntPtr.Zero,IntPtr.Zero);
                        if(i==32){dark=false;Invalidate();Update();}
                        if(i>=40&&i<58)MoveWidget(box.Width-10-(box.Width-20)*(i-40)/17,box.Height/2);
                        if(i==58)SendMessage(widget.Handle,0x02A3,IntPtr.Zero,IntPtr.Zero);
                        CaptureStage(crop,Path.Combine(dir,i.ToString("D3")+"-"+sw.ElapsedMilliseconds+".png"));await Task.Delay(16);
                    }
                    File.AppendAllText(log,"theme "+theme+" light ink "+widget.VisualInk+Environment.NewLine);
                }
                themes.SelectedIndex=0;dark=true;Invalidate();Update();await Task.Delay(700);
                if(!recording.EndsWith("专属收展"))for(int tile=0;tile<3;tile++){
                    var dir=Path.Combine(recording,"mini-"+tile);Directory.CreateDirectory(dir);
                    widget.VisualOpenTile(tile);await Task.Delay(12);
                    var crop=widget.VisualPanelCanvas;crop.Inflate(8,8);crop=Rectangle.Intersect(crop,RectangleToScreen(ClientRectangle));
                    var sw=Stopwatch.StartNew();
                    for(int i=0;i<56;i++){
                        if(i==30)widget.VisualClosePanel();
                        CaptureStage(crop,Path.Combine(dir,i.ToString("D3")+"-"+sw.ElapsedMilliseconds+".png"));
                        await Task.Delay(16);
                    }
                    await Task.Delay(300);
                    File.AppendAllText(log,"mini "+tile+" recorded"+Environment.NewLine);
                }
                if(recording.EndsWith("专属收展"))foreach(int theme in new[]{3,5,10,12}){
                    themes.SelectedIndex=theme; dark=true;Invalidate();Update();await Task.Delay(800);
                    var dir=Path.Combine(recording,"theme-panel-"+theme);Directory.CreateDirectory(dir);
                    widget.VisualOpenTile(0);await Task.Delay(12);
                    var crop=widget.VisualPanelCanvas;crop.Inflate(8,8);crop=Rectangle.Intersect(crop,RectangleToScreen(ClientRectangle));
                    var sw=Stopwatch.StartNew();
                    for(int i=0;i<56;i++){
                        if(i==30)widget.VisualClosePanel();
                        CaptureStage(crop,Path.Combine(dir,i.ToString("D3")+"-"+sw.ElapsedMilliseconds+".png"));
                        await Task.Delay(16);
                    }
                    await Task.Delay(300);File.AppendAllText(log,"theme panel "+theme+" recorded"+Environment.NewLine);
                }
                File.AppendAllText(log,"DONE "+DateTime.Now+Environment.NewLine);
            }catch(Exception ex){File.AppendAllText(log,"STOP "+ex+Environment.NewLine);}
            finally{Close();}
        }
        [STAThread] internal static void Main(string[] args){
            Program.SetProcessDPIAware();Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new VisualPreview086Window(args.Length==2&&args[0]=="--record"?args[1]:null));
        }
    }
}
#endif
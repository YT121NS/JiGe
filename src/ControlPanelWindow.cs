using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Win32;

namespace JiGe {
    internal sealed class ControlDevice {
        internal string Id, Name, Kind, State, Transport, Level, Measurement, Provider;
        internal bool Stale, Charging, CanDpi,DesktopOverflow;
        internal DateTime MeasuredUtc;
    }
    internal sealed partial class ControlPanelWindow : Form {
        static readonly string[] Names={"设备概览","音频切换","组件外观","通知提醒","电量历史","通用设置","关于几格","主题中心"};
        static readonly string[] Icons={"devices","headset","layers","bell","chart","settings","info","layers"};
        readonly Func<ControlDevice[]> readDevices;
        readonly Action refreshDevices, addDevice, diagnostics;
        readonly Action<string> openDpi;
        readonly Func<IAudioOutput> openAudio;
        readonly Panel rail, body, header, list;
        readonly Label brand, title, hint, message;
        readonly PictureBox brandMark;
        readonly Button railToggle, primary, secondary; ThemeCenterM1Page themeCenterPage;
        readonly Button[] navigation=new Button[Names.Length];
        readonly Timer watcher=new Timer { Interval=1500 };
        readonly ToolTip tips=new ToolTip();
        readonly ControlPreferences prefs;
        readonly bool testMode;
        readonly float scale;
        readonly Font normal, small, bold, cardTitle, heading, panelNumber;
        readonly Color accent=Color.FromArgb(222,244,236);
        Color paper, surface, ink, muted, border, mint, green;
        bool dark, stopping, former;
        int page;
        int audioReturnPage;
        string historyReturnId, audioReturnId;
        string detailId, deviceSignature, audioSignature, notice;
        ControlDevice[] currentDevices=new ControlDevice[0];
        OutputSnapshot output;
        bool busy, switching;


        internal ControlPanelWindow() : this(null,null,null,null,null,()=>new WindowsAudioOutput()) {}
        internal ControlPanelWindow(Func<IAudioOutput> openAudio,OutputSnapshot initial=null) :
            this(null,null,null,null,null,openAudio,initial) {}
        internal ControlPanelWindow(Func<ControlDevice[]> readDevices,Action refresh,Action addDevice,
                Action diagnostics,Action<string> openDpi) :
            this(readDevices,refresh,addDevice,diagnostics,openDpi,()=>new WindowsAudioOutput()) {}
        ControlPanelWindow(Func<ControlDevice[]> readDevices,Action refresh,Action addDevice,Action diagnostics,
                Action<string> openDpi,Func<IAudioOutput> openAudio,OutputSnapshot initial=null) :
            this(readDevices,refresh,addDevice,diagnostics,openDpi,openAudio,initial,0) {}
        // Isolated UI fixtures can exercise the exact scaled WinForms layout
        // without changing the system-wide display DPI or user settings.
        internal ControlPanelWindow(Func<ControlDevice[]> readDevices,Func<IAudioOutput> openAudio,
                OutputSnapshot initial,float fixtureScale) :
            this(readDevices,null,null,null,null,openAudio,initial,fixtureScale) {}
        ControlPanelWindow(Func<ControlDevice[]> readDevices,Action refresh,Action addDevice,Action diagnostics,
                Action<string> openDpi,Func<IAudioOutput> openAudio,OutputSnapshot initial,float fixtureScale) {
            this.readDevices=readDevices; this.refreshDevices=refresh; this.addDevice=addDevice;
            this.diagnostics=diagnostics; this.openDpi=openDpi; this.openAudio=openAudio;
            output=initial; testMode=initial!=null;
            prefs=testMode?new ControlPreferences():ControlPreferences.Load();
            Text="几格控制面板"; Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            FormBorderStyle=FormBorderStyle.None; AutoScaleMode=AutoScaleMode.None; DoubleBuffered=true;
            using(var g=CreateGraphics()) scale=testMode && fixtureScale>=1 && fixtureScale<=2?fixtureScale:g.DpiX/96f;
            normal=Face(15.5f,false); small=Face(14,false); bold=Face(15.5f,true);
            cardTitle=Face(18,true); heading=Face(30,true); panelNumber=PanelNumberFace(); Font=normal;
            var work=Screen.FromControl(this).WorkingArea;
            ClientSize=new Size(Math.Min(P(1040),work.Width-24),Math.Min(P(700),work.Height-54));
            MinimumSize=new Size(Math.Min(P(720),work.Width),Math.Min(P(520),work.Height));
            if(testMode && fixtureScale>=1 && fixtureScale<=2) {
                ClientSize=new Size(P(1040),P(700));MinimumSize=new Size(P(720),P(520));
            }
            StartPosition=FormStartPosition.CenterScreen;
            if(prefs.Remember && prefs.W>=500 && prefs.H>=350) {
                var old=new Rectangle(prefs.X,prefs.Y,prefs.W,prefs.H);
                var bounds=Screen.FromRectangle(old).WorkingArea;
                if (bounds.IntersectsWith(old)) {
                    Size=new Size(Math.Min(Math.Max(prefs.W,MinimumSize.Width),bounds.Width),Math.Min(Math.Max(prefs.H,MinimumSize.Height),bounds.Height));
                    if(!ApplicationPaths.Isolated){StartPosition=FormStartPosition.Manual;
                    Location=new Point(Math.Max(bounds.Left,Math.Min(prefs.X,bounds.Right-Width)),Math.Max(bounds.Top,Math.Min(prefs.Y,bounds.Bottom-Height)));}
                }
            }
            rail=new SmoothPanel(); body=new SmoothPanel(); header=new SmoothPanel();
            brand=Label("几格",heading);
            brandMark=new PictureBox { Image=CreateBrandImage(Icon,P(36)),SizeMode=PictureBoxSizeMode.Zoom,AccessibleName="几格标志"};
            railToggle=Button("≡",false);
            title=Label("",heading); hint=Label("",normal); message=Label("",small);
            primary=Button("",true); secondary=Button("",false);
            list=new ContentScrollPanel { AutoScroll=true };
            body.Controls.Add(header); BuildContentScroll();
            header.Controls.AddRange(new Control[] { title,hint,message,primary,secondary });
            rail.Controls.AddRange(new Control[] { brandMark,brand,railToggle });
            Controls.AddRange(new Control[] {body,rail}); BuildCaption();
            railToggle.AccessibleName="折叠或展开侧栏";
            tips.SetToolTip(railToggle,"折叠或展开侧栏");
            railToggle.Click+=delegate { prefs.Compact=!prefs.Compact; Save(); Arrange(); };
            primary.Click+=async delegate {
                if (page==0) AddDevice();
                else if(page==1) await UpdateOutputs(null,true);
            };
            secondary.Click+=delegate {
                if (page==0 && detailId==null) {
                    if (refreshDevices!=null) refreshDevices(); else RunDiagnostics();
                    message.Text=refreshDevices!=null?"已请求刷新":"已打开设备诊断";
                } else if(page==0) { ReturnFromDeviceDetail(); }
                else if(page==1) {var id=audioReturnId;Navigate(audioReturnPage);if(page==0 && id!=null){detailId=id;PaintPage(false);}}
                else if(page==4 && historyReturnId!=null) {var id=historyReturnId;Navigate(0);detailId=id;PaintPage(false);}
            };
            for(int i=0;i<navigation.Length;i++) {
                int index=i;
                var button=Button(Names[i],false);
                navigation[i]=button;
                button.TextAlign=ContentAlignment.MiddleLeft;
                button.Padding=new Padding(P(43),0,0,0);
                button.AccessibleName=Names[i];
                ((PanelButton)button).ExtraPaint=g=>PaintRailIcon(g,button.Width,Icons[index],(page==1?0:page)==index);
                button.Click+=delegate { Navigate(index); };
                tips.SetToolTip(button,Names[i]);
                if(index!=1) rail.Controls.Add(button);
            }
            BuildApplePanel();
            Resize+=delegate { EndPageMotion(); Arrange(); };
            watcher.Tick+=async delegate {
                if(stopping || !Visible || WindowState==FormWindowState.Minimized) return;
                if(dark!=IsDark()) { ApplyTheme(); PaintPage(true); }
                if(page==5)UpdateManualGameControl();
                if(page==0) { UpdateDevices(false); await RefreshOverviewAudio(); }
                else if(page==1) await UpdateOutputs(null,false);
            };
            Shown+=async delegate {
                Arrange(); watcher.Start();
                if(!testMode&&!ApplicationPaths.Smoke&&!ApplicationPaths.Isolated)
                    UpdatePrompts.PanelOpened(this);
                if(page==0) await RefreshOverviewAudio();
                if(page==0) UpdateDevices(true);
                else if(page==1) await UpdateOutputs(null,true);
            };
            ApplyTheme();
            Navigate(testMode?1:0);
        }
        internal void Navigate(int index) {
            if(index<0 || index>=Names.Length) return;
            int previous=page;RectangleF previousPill=navPill;
            if(index==previous && detailId==null && Visible) return;
            if(index==1 && previous!=1){audioReturnPage=previous;audioReturnId=previous==0?detailId:null;}
            if(index==4 && previous!=4)historyReturnId=previous==0?detailId:null;
            var old=previous!=index?SnapshotPage():null;EndPageMotion();
            CancelVolumeInput();page=index; detailId=null; queuedAudioAction=null; audioVersion++; notice=null;
            if(page==0) UpdateDevices(true);
            else PaintPage(false);
            if(previous!=index&&!previousPill.IsEmpty)navPill=previousPill;MoveNavPill(previous!=index);BeginPageMotion(old);
            if(page==1 && Visible && IsHandleCreated) {
                BeginInvoke(new Action(async delegate { await UpdateOutputs(null,false); }));
            }
        }
        int P(int n) { return (int)Math.Round(n*scale); }
        Font Face(float size,bool strong) {
            return new Font("Microsoft YaHei UI",size*scale,strong?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel);
        }
        Label Label(string text,Font font,bool subdued=false) {
            var item=new Label { Text=text,Font=font,ForeColor=subdued?muted:ink,AutoEllipsis=true,UseMnemonic=false,
                TextAlign=ContentAlignment.MiddleLeft };
            // Keep a complete accessible name even when one unusually long device name must ellipsize.
            item.AccessibleName=text;
            item.TextChanged+=delegate {item.AccessibleName=item.Text;};
            return item;
        }
        Button Button(string text,bool main) {
            var b=new PanelButton(this) {Text=text,UseMnemonic=false,FlatStyle=FlatStyle.Flat,Font=small,Cursor=Cursors.Hand,Tag=main};
            StyleButton(b,main,false);
            b.Resize+=delegate { RoundedControl(b,P(12)); };
            return b;
        }
        void StyleButton(Button b,bool main,bool nav) {
            bool prominent=b==primary;
            b.ForeColor=prominent?Color.White:main?green:ink;
            b.BackColor=prominent?Color.FromArgb(0,126,103):main?(dark?Color.FromArgb(41,74,67):accent):surface;
            b.FlatAppearance.MouseOverBackColor=mint;
            b.FlatAppearance.MouseDownBackColor=dark?Color.FromArgb(53,81,72):Color.FromArgb(218,237,228);
            b.FlatAppearance.BorderSize=nav?0:1;
            b.FlatAppearance.BorderColor=main?Color.FromArgb(169,211,196):border;
        }
        void Place(Control parent,Control c,int x,int y,int w,int h) {
            if(c.Parent!=parent) parent.Controls.Add(c);
            c.SetBounds(P(x),P(y),Math.Max(1,P(w)),Math.Max(1,P(h)));
        }
        void Save() { if(!testMode) prefs.Save(); }
        internal static bool UpdateDark(){return ResolveDark(ControlPreferences.Load(),false);}
        bool IsDark(){return ResolveDark(prefs,testMode);}
        static bool ResolveDark(ControlPreferences prefs,bool testMode) {
            if(prefs.Theme==2) return true;
            if(prefs.Theme!=0 || testMode) return false;
            try { return Object.Equals(Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize","AppsUseLightTheme",1),0); }
            catch(System.Security.SecurityException) { return false; }
        }
        void ApplyTheme() {
            EndSummaryMotion();
            dark=IsDark();
            paper=dark?Color.FromArgb(25,29,34):Color.FromArgb(241,246,251);
            surface=dark?Color.FromArgb(36,41,46):Color.FromArgb(254,253,251);
            ink=dark?Color.FromArgb(241,245,246):Color.FromArgb(25,39,48);
            muted=dark?Color.FromArgb(192,204,212):Color.FromArgb(63,81,95);
            border=dark?Color.FromArgb(77,92,95):Color.FromArgb(215,224,234);
            mint=dark?Color.FromArgb(41,69,65):Color.FromArgb(233,241,248);
            green=dark?Color.FromArgb(147,227,205):Color.FromArgb(0,113,91);
            if(audioMeter!=null&&!audioMeter.IsDisposed)audioMeter.UpdatePalette(green,muted);
            BackColor=paper; // no white fixture-only gutter in dark or light appearance
            rail.BackColor=dark?Color.FromArgb(35,45,49):Color.FromArgb(231,241,239); body.BackColor=paper; header.BackColor=paper; list.BackColor=paper; contentClip.BackColor=paper; RefreshContentScroll();
            brand.ForeColor=title.ForeColor=ink; hint.ForeColor=message.ForeColor=muted;
            StyleButton(railToggle,false,true); StyleButton(primary,true,false); StyleButton(secondary,false,false);
            foreach(Button b in navigation) if(b!=null) {StyleButton(b,false,true);b.BackColor=rail.BackColor;}
            if(railSection!=null)foreach(var l in new[]{railSection,railSettingsSection})l.ForeColor=muted;
            SyncRailTheme();StyleCaption(); RebuildControlMaterial(); if(IsHandleCreated) TryDarkCaption();
        }
        void RestyleCurrentPanel() {
            var old=new[]{paper,surface,ink,muted,border,mint,green,FieldFace};
            PanelBatch(delegate {
                ApplyTheme();
                var colors=new[]{paper,surface,ink,muted,border,mint,green,FieldFace};
                Action<Control> update=null;
                update=c=>{
                    var optical=c as OpticalEdit;
                    if(optical!=null){optical.SyncPalette();}
                    else{
                        int bg=Array.FindIndex(old,k=>k.ToArgb()==c.BackColor.ToArgb());
                        int fg=Array.FindIndex(old,k=>k.ToArgb()==c.ForeColor.ToArgb());
                        if(bg>=0)c.BackColor=colors[bg];
                        if(fg>=0)c.ForeColor=colors[fg];
                    }
                    var number=c as PanelNumber;if(number!=null)number.RestyleNumberPopup();
                    var button=c as Button;
                    if(button!=null)StyleButton(button,button.Tag is bool && (bool)button.Tag,false);
                    foreach(Control child in c.Controls)update(child);
                };
                foreach(Control card in list.Controls)update(card);
                RefreshSummaryGlyphTheme();
                navigation[page].BackColor=surface;navigation[page].ForeColor=green;
            });
        }
        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr window,int attribute,ref int value,int size);
        void TryDarkCaption() {
            try {
                int value=dark?1:0; DwmSetWindowAttribute(Handle,20,ref value,4);
                value=1; DwmSetWindowAttribute(Handle,33,ref value,4);
                value=unchecked((int)0xFFFFFFFE); DwmSetWindowAttribute(Handle,34,ref value,4);
            }
            catch(DllNotFoundException) {} catch(EntryPointNotFoundException) {}
        }
        void Arrange() { ArrangeForWindowState(WindowState==FormWindowState.Maximized); }
        void ArrangeForWindowState(bool maximized) {
            if(navigation.Any(b=>b==null) || ClientSize.Width<300) return;
            int contentScroll=ContentPosition();
            int edge=maximized?0:P(4);
            ArrangeCaption(edge,P(36),maximized);
            // Applying the native caption region can clamp a maximized or very
            // large high-DPI form; measure its final client area afterwards.
            bool narrow=prefs.Compact || ClientSize.Width<P(815);
            int w=P(narrow?56:204);
            int top=P(36)+edge;
            int contentH=Math.Max(1,ClientSize.Height-top-edge);
            // Keep the entire glass shell at its original height, equally spaced from both client edges.
            int railTop=Math.Max(0,(ClientSize.Height-contentH)/2);
            rail.SetBounds(edge+P(4),railTop,w,Math.Max(1,contentH));
            // The custom caption spans the form; the glass must paint in front of its unused left portion.
            if(Controls.GetChildIndex(rail)!=0)rail.BringToFront();
            body.SetBounds(edge+w+P(8),top,Math.Max(1,ClientSize.Width-w-edge*2-P(8)),contentH);
            header.SetBounds(P(12),0,Math.Max(1,body.Width-P(24)),P(108));
            int scrollWidth=Math.Max(1,body.Width-P(44)),scrollHeight=Math.Max(1,body.Height-P(128));
            contentClip.SetBounds(P(24),P(112),Math.Max(1,scrollWidth-ContentGutter()),scrollHeight);
            list.SetBounds(0,0,scrollWidth,scrollHeight);
            Place(rail,brandMark,narrow?12:16,16,36,36); brandMark.Visible=!narrow;
            Place(rail,brand,60,12,84,44); brand.Visible=!narrow;
            Place(rail,railToggle,narrow?12:160,20,28,28);
            if(railSection!=null){Place(rail,railSection,18,68,156,20);Place(rail,railSettingsSection,18,142,156,20);railSection.Visible=railSettingsSection.Visible=false;ArrangeRailTheme(narrow);}
            for(int i=0;i<navigation.Length;i++) {
                if(i==1) continue;
                var button=navigation[i];
                button.Text=narrow?"":Names[i];
                int slot=i==7?2:i>=3?i:i>1?i-1:i; int pos=64+slot*48;
                Place(rail,button,8,pos,narrow?40:188,40);
                RoundedControl(button,P(12));
            }
            MoveNavPill(false);int bodyLogical=(int)(header.Width/scale);
            Place(header,title,16,16,Math.Max(110,bodyLogical-(page==1 || page==0 && detailId==null?285:secondary.Visible?158:56)),44);
            Place(header,hint,16,60,Math.Max(210,bodyLogical-40),24);
            Place(header,message,16,84,Math.Max(210,bodyLogical-40),24);
            Place(header,primary,bodyLogical-132,20,112,36);
            bool primaryAction=page==1 || page==0 && detailId==null;
            Place(header,secondary,bodyLogical-(primaryAction?248:144),20,104,36);
            RoundedControl(primary,P(12)); RoundedControl(secondary,P(12));
            ArrangeContentScroll();
            SetContentScroll(contentScroll);
        }
        static GraphicsPath Round(Rectangle bounds,int radius) {
            var p=new GraphicsPath();
            int d=Math.Max(1,Math.Min(radius*2,Math.Min(bounds.Width,bounds.Height)));
            p.AddArc(bounds.Left,bounds.Top,d,d,180,90);
            p.AddArc(bounds.Right-d,bounds.Top,d,d,270,90);
            p.AddArc(bounds.Right-d,bounds.Bottom-d,d,d,0,90);
            p.AddArc(bounds.Left,bounds.Bottom-d,d,d,90,90);
            p.CloseFigure();
            return p;
        }
        static void RoundedControl(Control control,int radius) {
            if(control.Width<2 || control.Height<2) return;
            if(control is PanelButton || control is PanelNumber || control is PanelSwitch || control.AccessibleName=="桌面组件实时预览" || control.AccessibleName=="真实充电动画预览" || control.AccessibleName=="颜色预览") { if(control.Region!=null){var old=control.Region;control.Region=null;old.Dispose();} return; }
            var previous=control.Region;
            using(var path=Round(control.ClientRectangle,radius)) control.Region=new Region(path);
            if(previous!=null) previous.Dispose();
        }
        sealed class SmoothPanel : Panel { internal SmoothPanel() { DoubleBuffered=true; } }
        // WinForms ordinarily scrolls a Panel to whichever child receives focus.
        // Closing a dropdown can restore focus to an earlier, hidden control and jerk the
        // entire page upwards. Only deliberate keyboard navigation should auto-scroll.
        sealed class ContentScrollPanel : Panel {
            internal bool KeyboardNavigation;
            internal ContentScrollPanel(){DoubleBuffered=true;}
            protected override Point ScrollToControl(Control activeControl){
                return KeyboardNavigation?base.ScrollToControl(activeControl):DisplayRectangle.Location;
            }
        }
        protected override bool ProcessDialogKey(Keys keyData){
            var content=list as ContentScrollPanel;
            bool keyboardMove=(keyData&Keys.KeyCode)==Keys.Tab;
            if(content==null||!keyboardMove)return base.ProcessDialogKey(keyData);
            content.KeyboardNavigation=true;
            try{return base.ProcessDialogKey(keyData);}
            finally{content.KeyboardNavigation=false;}
        }
        Panel Card(int y,int h) {
            var p=new SmoothPanel { BackColor=surface,Tag=y };
            list.Controls.Add(p);
            p.SetBounds(0,P(y)+list.AutoScrollPosition.Y,ContentCardWidth(),P(h));
            Action corner=delegate { p.Invalidate(); };
            p.Resize+=delegate { corner(); };
            corner();
            p.Paint+=delegate(object sender,PaintEventArgs e) {
                e.Graphics.Clear(p.Parent==null?paper:p.Parent.BackColor);
                e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;
                using(var shadow=Round(new Rectangle(2,3,Math.Max(1,p.Width-5),Math.Max(1,p.Height-4)),P(20)))using(var shade=new SolidBrush(Color.FromArgb(dark?22:7,17,50,47)))e.Graphics.FillPath(shade,shadow);
                using(var pen=new Pen(dark?Color.FromArgb(68,82,85):Color.FromArgb(223,233,231),Math.Max(.85f,scale))) using(var path=Round(new Rectangle(2,1,Math.Max(1,p.Width-5),Math.Max(1,p.Height-5)),P(20)))
                using(var fill=new SolidBrush(p.BackColor)) {
                    e.Graphics.FillPath(fill,path);
                    e.Graphics.DrawPath(pen,path);
                }
            };
            return p;
        }
        void CardText(Panel panel,string headingText,string help,int ox=18) {
            Label h=Label(headingText,cardTitle), d=Label(help,small,true);
            Place(panel,h,ox,8,420,32); Place(panel,d,ox,40,420,22);
            Action resize=delegate { h.Width=d.Width=Math.Max(1,panel.Width-P(ox+20)); };
            panel.Resize+=delegate { resize(); }; resize();
        }
        void PlaceRight(Panel panel,Control control,int y,int width) {
            Place(panel,control,0,y,width,33);
            Action resize=delegate { control.Left=Math.Max(0,panel.Width-P(width+16)); };
            panel.Resize+=delegate { resize(); }; resize();
            if(control is Button) RoundedControl(control,P(12));
        }
        void PaintPage(bool preserveScroll=true) {
            var scroll=preserveScroll?new Point(-list.AutoScrollPosition.X,-list.AutoScrollPosition.Y):Point.Empty;
            PanelBatch(delegate {
                list.AutoScrollPosition=Point.Empty; list.AutoScrollMinSize=Size.Empty;
                foreach(Control child in list.Controls.Cast<Control>().ToArray()) { if(child==themeCenterPage){ themeCenterPage.SuspendPreview();list.Controls.Remove(child); } else child.Dispose(); }
                for(int i=0;i<navigation.Length;i++) {
                    navigation[i].BackColor=rail.BackColor; navigation[i].ForeColor=i==(page==1?0:page)?green:ink; navigation[i].Font=i==(page==1?0:page)?bold:normal; navigation[i].FlatAppearance.BorderSize=i==(page==1?0:page)?1:0; navigation[i].FlatAppearance.BorderColor=border; navigation[i].Invalidate();
                }
                title.Text=Names[page]; hint.Text=""; message.Text="";
                primary.Visible=page==0 && detailId==null || page==1;
                secondary.Visible=page==0 || page==1 || page==4 && historyReturnId!=null;
                primary.Enabled=true;
                if(page==0) {
                    title.Text=detailId==null?"设备概览":"设备详情";
                    primary.Text="＋ 添加设备"; secondary.Text=detailId==null?"刷新":"返回概览";
                    hint.Text="只展示实际读数；未核实的电量显示为未知。";
                    RenderDevices();
                } else if(page==1) {
                    primary.Text="刷新"; secondary.Text="返回";
                    hint.Text="分别管理 Windows 的输入和输出，不录制或上传原始音频。";
                    message.Text=notice??"";
                    audioSignature=null; RenderOutputs();
                } else if(page==2) RenderAppearance();
                else if(page==3) RenderNotifications();
                else if(page==4) {secondary.Text="返回";RenderHistory();}
                else if(page==5) RenderSettings();
                else if(page==7) RenderThemeCenter();
                else RenderAbout();
                Arrange();
                list.PerformLayout();
                if(preserveScroll) SetContentScroll(scroll.Y);
            });
            if(preserveScroll) SetContentScroll(scroll.Y);
            RefreshContentScroll();
        }
        void AddDevice() { if(addDevice!=null) addDevice(); else Launch(Application.ExecutablePath,"--add-device"); }
        void RunDiagnostics() { if(diagnostics!=null) diagnostics(); else Launch(Application.ExecutablePath,"--diagnostics"); }
        void Launch(string path,string args) {
            try { Process.Start(new ProcessStartInfo(path,args??""){UseShellExecute=true}); }
            catch(Exception ex) {
                if(!(ex is System.ComponentModel.Win32Exception || ex is InvalidOperationException || ex is IOException)) throw;
                MessageBox.Show(this,"暂时无法打开，请稍后再试。",Text);
            }
        }
        protected override void OnFormClosing(FormClosingEventArgs e) {
            stopping=true; watcher.Stop();
            if(prefs.Remember) {
                var b=WindowState==FormWindowState.Normal?Bounds:RestoreBounds;
                prefs.X=b.X; prefs.Y=b.Y; prefs.W=b.Width; prefs.H=b.Height;
            }
            Save(); base.OnFormClosing(e);
        }
        protected override void Dispose(bool disposing) {
            if(disposing) { if(themeCenterPage!=null)themeCenterPage.Dispose(); DisposeApplePanel(); stopping=true; watcher.Dispose(); tips.Dispose(); if(navigation[1]!=null && navigation[1].Parent==null) navigation[1].Dispose(); }
            base.Dispose(disposing);
            if(disposing) { if(brandMark!=null && brandMark.Image!=null)brandMark.Image.Dispose(); panelNumber.Dispose(); normal.Dispose(); small.Dispose(); bold.Dispose(); cardTitle.Dispose(); heading.Dispose(); }
        }


    }
}








using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using Microsoft.Win32;

namespace JiGe {
    internal static class FirstRunState {
        internal static readonly string PathName=Path.Combine(WidgetUiPreferences.DataDirectory,"welcome-v1.txt");
        internal static bool Finished(string path) {
            try {return File.Exists(path) && File.ReadAllText(path).Trim()=="welcome=1";}
            catch(IOException) {return false;} catch(UnauthorizedAccessException) {return false;}
        }
        internal static bool Complete(string path) { return WidgetUiPreferences.Write(path,"welcome=1\r\n"); }
        internal static bool Apply(WidgetUiPreferences current,int theme,bool showPercent) {
            if(current==null || !ThemeCatalog.IsValid(theme))return false;
            if(current.LocalSkin!=null||current.WidgetTheme!=theme)current.UseNative(theme);
            current.ShowPercent=showPercent;
            return true;
        }
        internal static bool Apply(WidgetUiPreferences current,int theme,bool showPercent,int layout) {
            if(layout!=1&&layout!=2&&layout!=3)return false;
            if(!Apply(current,theme,showPercent))return false;
            current.Layout=layout;return true;
        }
        internal static bool Apply(WidgetUiPreferences current,int theme,bool showPercent,int layout,bool edgeHide,int edgeMode){
            if(edgeMode<0||edgeMode>(WidgetUiPreferences.HasSpecialDockStyles(theme)?5:3))return false;
            if(!Apply(current,theme,showPercent,layout))return false;
            current.EdgeAutoHide=edgeHide;current.SetEffectiveDockStyle(edgeMode);return true;
        }
        internal const string StartupValue="JiGeDesktopWidget";
        internal const string StartupKey=@"Software\Microsoft\Windows\CurrentVersion\Run";
        internal const string StartupBlocked="Windows 已禁用此启动项。请在 Windows 设置 → 应用 → 启动中启用几格。";
        // StartupApproved is owned by Windows. Both entry points only read it.
        internal static bool StartupAllowed(string name) {
            using(var approved=Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run",false)){
                var raw=approved==null?null:approved.GetValue(name);
                if(raw==null)return true;
                var state=raw as byte[];
                return state!=null && state.Length>0 && (state[0]==2||state[0]==6);
            }
        }
        internal static bool EnableStartup(string path) {
            string reason;return EnableStartup(path,out reason);
        }
        internal static bool EnableStartup(string path,out string reason) {
            reason="没有启用开机启动。请在几格控制面板中检查设置和程序路径。";
            if(ApplicationPaths.Isolated)return false;
            try {
                if(String.IsNullOrWhiteSpace(path) || !File.Exists(path))return false;
                if(!StartupAllowed(StartupValue)){reason=StartupBlocked;return false;}
                using(var key=Registry.CurrentUser.CreateSubKey(StartupKey)) {
                    if(key==null)return false;
                    string requested="\""+Path.GetFullPath(path)+"\"";
                    object old=key.GetValue(StartupValue);
                    // First launch must not silently redirect an existing stable version.
                    if(old!=null && !String.Equals(old as string,requested,StringComparison.OrdinalIgnoreCase))return false;
                    key.SetValue(StartupValue,requested,RegistryValueKind.String);
                    return String.Equals(key.GetValue(StartupValue) as string,requested,StringComparison.OrdinalIgnoreCase);
                }
            } catch(IOException) {return false;} catch(UnauthorizedAccessException) {return false;}
              catch(System.Security.SecurityException) {return false;} catch(ArgumentException) {return false;}
        }
    }

    internal sealed class FirstRunDialog : UtilityPanelForm, IMessageFilter {
        internal const int PageCount=7;
        readonly Func<WidgetUiDevice[]> read;
        readonly bool reviewOnly;
        readonly float scale;readonly Font tutHeading,tutCard,tutNormal,tutSmall,tutNumber,tutBold;
        readonly Label title,subtitle,progress,footnote; bool filtered; readonly ToolTip demoTip=new ToolTip{InitialDelay=350,ReshowDelay=100,AutoPopDelay=3500,ShowAlways=true};
        readonly Panel progressRail,body;
        readonly Button skip,back,next;
        readonly Timer discovery=new Timer{Interval=900}, transition=new Timer{Interval=16};
        readonly System.Diagnostics.Stopwatch transitionClock=new System.Diagnostics.Stopwatch();
        readonly Timer noticeTimer=new Timer{Interval=33},noticeHold=new Timer();
        readonly System.Diagnostics.Stopwatch noticeClock=new System.Diagnostics.Stopwatch();
        ControlPanelWindow.NoticeReviewScene noticeScene;
        Bitmap noticeFrame;
        Panel noticeCanvas;Button noticePlay;bool noticeActive;
        System.Media.SoundPlayer noticeSound;MemoryStream noticeWave;
        internal Action<byte[]> NoticeAudioFixture=null;
        internal bool NoticeDemoActive{get{return noticeActive;}}
        readonly Timer sampleTimer=new Timer{Interval=16};readonly System.Diagnostics.Stopwatch sampleClock=new System.Diagnostics.Stopwatch();TutorialSampleReflow sampleReflow;
        Panel stage,discovered;Label statusLabel;Button showSample,themeButton;TutorialSegmented layoutSelector;
        ContextMenuStrip themeMenu;
        int page,demoPage=0,layout;bool sampleHidden,gameDemo;
        string observed="";
        internal int Theme{get;private set;}
        internal bool ShowPercent{get;private set;}
        internal bool EnableOnLogin{get;private set;}
        internal int LayoutMode{get{return layout;}}
        internal int Page{get{return page;}}
        static readonly string[] Headings={"欢迎使用几格","连接设备，决定显示什么","滚动浏览更多设备","选一种你喜欢的样式","靠边收起，不占桌面","游戏与低电量提醒","全部准备好了"};
        static readonly string[] Subtitles={"在桌面快速查看键盘、鼠标、耳机等设备的电量。","几格自动读取已兼容设备，未确认的电量不会猜测。","设备多时可以分页浏览；无需让所有设备挤满桌面。","换主题、调整排列，右侧立即预览，之后可随时改回。","选择贴边隐藏样式，按需要展开，保留当前主题和排列。","少一点干扰，需要时也不会错过低电量提醒。","现在就开始使用，后续仍可随时修改。"};
        internal FirstRunDialog(WidgetUiPreferences preferences,Func<WidgetUiDevice[]> read,bool? dark=null,bool reviewOnly=false,float fixtureScale=0):base("新手指引",704,480,dark) {
            this.read=read;this.reviewOnly=reviewOnly;
            Theme=ThemeCatalog.Normalize(preferences.WidgetTheme);ShowPercent=preferences.ShowPercent;EdgeHide=preferences.EdgeAutoHide;EdgeMode=preferences.DockStyleForTheme(Theme);layout=preferences.Layout==1?1:preferences.Layout==3?3:2;
            AutoScaleMode=AutoScaleMode.None;using(var g=CreateGraphics())scale=fixtureScale>0?fixtureScale:g.DpiX/96f;
            tutHeading=new Font("Microsoft YaHei UI",30*scale,FontStyle.Bold,GraphicsUnit.Pixel);tutCard=new Font("Microsoft YaHei UI",18*scale,FontStyle.Bold,GraphicsUnit.Pixel);tutNormal=new Font("Microsoft YaHei UI",15.5f*scale,FontStyle.Regular,GraphicsUnit.Pixel);tutSmall=new Font("Microsoft YaHei UI",14*scale,FontStyle.Regular,GraphicsUnit.Pixel);tutBold=new Font("Microsoft YaHei UI",15.5f*scale,FontStyle.Bold,GraphicsUnit.Pixel);tutNumber=new Font("Segoe UI",21*scale,FontStyle.Bold,GraphicsUnit.Pixel);Font=tutNormal;ClientSize=new Size(P(704),P(480));StartPosition=FormStartPosition.CenterScreen;ShowInTaskbar=!reviewOnly;
            Text=reviewOnly?"几格 · 新手指引（回看）":"欢迎使用几格";
            T(this,reviewOnly?"新手指引 · 回看":"新手指引",24,8,240,24,-1);
            progress=T(this,"",544,8,136,24,-1);progress.TextAlign=ContentAlignment.MiddleRight;
            progressRail=new Panel{Bounds=Box(520,36,160,8),BackColor=Paper};
            progressRail.Paint+=delegate(object sender,PaintEventArgs e){
                var g=e.Graphics;g.Clear(Paper);g.SmoothingMode=SmoothingMode.AntiAlias;
                for(int i=0;i<PageCount;i++){var r=new RectangleF(P(2+i*22),P(2),P(18),P(4));using(var brush=new SolidBrush(i<=page?Green:Border))using(var p=Rounded(r,P(4)))g.FillPath(brush,p);}
            };Controls.Add(progressRail);
            title=T(this,"",24,36,480,40,2);subtitle=T(this,"",24,80,656,28,-1);
            body=new Panel{Bounds=Box(24,116,656,304),BackColor=Paper};Controls.Add(body);
            footnote=T(this,"",24,424,400,24,-1);
            skip=B(this,reviewOnly?"关闭指引":"跳过指引",24,440,112,34,false,EndSkip);back=B(this,"上一步",464,440,96,34,false,()=>Navigate(-1));next=B(this,"开始",568,440,112,34,true,Continue);
            foreach(var footer in new[]{skip,back,next}){footer.Font=tutSmall;UtilityPanelForm.SoftenFooterButton(footer);}
            CancelButton=skip;AcceptButton=next;skip.DialogResult=DialogResult.None;
            sampleTimer.Tick+=delegate{if(sampleReflow==null||stage==null||stage.IsDisposed){sampleTimer.Stop();return;}if(sampleClock.ElapsedMilliseconds>=360){sampleReflow.Seek(1);sampleClock.Stop();sampleTimer.Stop();}else sampleReflow.Seek(sampleClock.ElapsedMilliseconds/360f);stage.Invalidate();};discovery.Tick+=delegate{if(page==1)RefreshDiscovery();};transition.Tick+=delegate{AnimatePage();};noticeTimer.Tick+=delegate{NoticeTick();};noticeHold.Tick+=delegate{EndNoticeDemo();};edgeTimer.Tick+=delegate{TickEdge();};
            Shown+=delegate {if(page==1&&!PreviewMode)discovery.Start();}; Application.AddMessageFilter(this);filtered=true;
            Render(false);
        }
        int P(float value){return (int)Math.Round(value*scale);}
        Rectangle Box(int x,int y,int w,int h){return new Rectangle(P(x),P(y),P(w),P(h));}
        Label T(Control host,string value,int x,int y,int w,int h,int emphasis=0){var l=Caption(host,value,P(x),P(y),P(w),P(h),emphasis);l.Font=emphasis==2?tutHeading:emphasis==1?tutCard:emphasis==3?tutNumber:emphasis==-1?tutSmall:tutNormal;l.AutoEllipsis=false;return l;}
        Panel C(Control host,int x,int y,int w,int h,bool soft=false){return Card(host,P(x),P(y),P(w),P(h),soft);}
        Button B(Control host,string value,int x,int y,int w,int h,bool primary,Action click){var b=Action(host,value,P(x),P(y),P(w),P(h),primary,click);b.Font=tutSmall;return b;}
        static string LayoutName(int n){return n==1?"横向":n==3?"纵向":"网格";}
        void Continue(){if(page<PageCount-1)Navigate(1);else DialogResult=DialogResult.OK;}
        void EndSkip(){DialogResult=DialogResult.Cancel;}
        internal void Navigate(int delta){
            int target=Math.Max(0,Math.Min(PageCount-1,page+delta));if(target==page)return;page=target;Render(true);
        }
        void AnimatePage(){
            float t=Math.Min(1f,(float)transitionClock.Elapsed.TotalMilliseconds/180f);
            float eased=1f-(1f-t)*(1f-t)*(1f-t);
            if(body.IsDisposed){transition.Stop();return;}
            body.Left=P(24)+P(8*(1-eased));if(t>=1){transition.Stop();transitionClock.Stop();body.Left=P(24);}
        }
        void Render(bool motion){
            if(themeMenu!=null&&themeMenu.Visible)themeMenu.Close();
            discovery.Stop();transition.Stop();sampleTimer.Stop();sampleClock.Stop();sampleReflow=null;StopNotice();StopEdge();discovered=null;statusLabel=null;stage=null;showSample=null;themeButton=null;layoutSelector=null;
            while(body.Controls.Count>0)body.Controls[0].Dispose();
            title.Text=Headings[page];subtitle.Text=Subtitles[page];progress.Text=(page+1)+" / "+PageCount;progressRail.Invalidate();
            back.Visible=page>0;next.Text=page==0?"开始":page==PageCount-1?(reviewOnly?"关闭":"开始使用"):"继续";
            footnote.Text=reviewOnly?"回看不会修改已保存的设置。":page==PageCount-1?"完成后应用此处的选择。":"随时可以跳过，稍后在关于几格重看。";
            if(page==0)Welcome();else if(page==1)Discover();else if(page==2)Paging();else if(page==3)Choose();else if(page==4)Edge();else if(page==5)Game();else Finish();
            body.Left=P(24);
            if(motion&&Visible&&SystemInformation.IsMenuAnimationEnabled&&!SystemInformation.HighContrast){body.Left=P(32);transitionClock.Restart();transition.Start();}
        }
        void Welcome(){
            var left=C(body,0,0,340,304,false);
            var brand=new PictureBox{Bounds=Box(138,16,64,64),SizeMode=PictureBoxSizeMode.Zoom,BackColor=Surface,AccessibleName="几格正式标志"};
            using(var icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath))brand.Image=ControlPanelWindow.CreateBrandImage(icon,P(64));
            brand.Disposed+=delegate{if(brand.Image!=null)brand.Image.Dispose();};left.Controls.Add(brand);ControlPanelWindow.AttachBrandLogoMotion(brand);brand.Cursor=Cursors.Hand;demoTip.SetToolTip(brand,"点一下试试几格标志的动效");var logoHint=T(left,"点一下标志试试",88,83,164,18,-1);logoHint.TextAlign=ContentAlignment.MiddleCenter;
            var center=T(left,"随时知道，还剩几格。",12,100,316,36,1);center.TextAlign=ContentAlignment.MiddleCenter;
            Preview(left,16,148,308,112,()=>3,()=>2,()=>0,()=>true,()=>false,true);
            var legend=T(left,"示例电量 · 非实际读数",16,264,308,24,-1);legend.TextAlign=ContentAlignment.MiddleCenter;
            var right=C(body,352,0,304,304);
            Info(right,"桌面速览","不用反复开设备驱动软件。",16);
            Info(right,"按喜好显示","把常用设备留在桌面，其他仍可查看。",104);
            Info(right,"本机保存","无需账号；电量历史保留在本机。",192);
        }
        void Info(Control host,string heading,string desc,int y){
            var dot=new TutorialStage{Bounds=Box(22,y+9,25,25),BackColor=Surface,TabStop=false};host.Controls.Add(dot);dot.Paint+=delegate(object sender,PaintEventArgs e){var g=e.Graphics;g.Clear(host.BackColor);g.SmoothingMode=SmoothingMode.AntiAlias;var r=new RectangleF(P(2),P(2),P(21),P(21));using(var fill=new SolidBrush(Soft))g.FillEllipse(fill,r);using(var line=new Pen(Mix(Green,Soft,.5f),Math.Max(1,scale)))g.DrawEllipse(line,r);using(var mark=new Pen(Green,Math.Max(1.5f,scale*1.5f))){mark.StartCap=mark.EndCap=LineCap.Round;mark.LineJoin=LineJoin.Round;g.DrawLines(mark,new[]{new PointF(P(7),P(13)),new PointF(P(11),P(17)),new PointF(P(18),P(9))});}};
            T(host,heading,68,y,220,28,1);T(host,desc,68,y+28,218,44,-1);
        }
        void Discover(){
            var left=C(body,0,0,304,304);
            T(left,"电量一览",16,8,272,32,1);
            discovered=new Panel{Bounds=Box(16,40,272,132),BackColor=Surface};left.Controls.Add(discovered);observed=null;RefreshDiscovery();
            var note=C(left,16,176,272,108,true);
            T(note,"怎样控制桌面显示？",12,8,248,28,1);
            T(note,"设备概览 → 更多 ⋯ → 查看详情\r\n通过「桌面展示」开启或关闭。",12,40,248,56,-1);
            var right=C(body,316,0,340,304);
            T(right,"试一试 · 桌面展示",16,8,308,32,1);
            Preview(right,16,48,308,152,()=>sampleHidden?2:3,()=>2,()=>Theme,()=>ShowPercent,()=>false);
            sampleReflow=new TutorialSampleReflow(Theme,ShowPercent,sampleHidden);
            showSample=B(right,sampleHidden?"恢复示例键盘":"隐藏示例键盘",16,216,176,36,true,delegate{sampleHidden=!sampleHidden;showSample.Text=sampleHidden?"恢复示例键盘":"隐藏示例键盘";sampleReflow.Begin(sampleHidden);sampleClock.Restart();if(SystemInformation.IsMenuAnimationEnabled&&!SystemInformation.HighContrast)sampleTimer.Start();else{sampleReflow.Seek(1);sampleClock.Stop();}stage.Invalidate();});
            HintDemo(showSample);T(right,"点一下试试，仅演示，不修改实际设备。",16,260,308,24,-1);
            if(Visible&&!PreviewMode)discovery.Start();
        }
        void Paging(){
            var left=C(body,0,0,432,304);T(left,"示例 · 第 "+(demoPage+1)+" / 2 页",16,8,400,32,1);
            statusLabel=left.Controls.OfType<Label>().First();
            Preview(left,16,48,400,184,()=>6,()=>2,()=>Theme,()=>true,()=>false);
            
            
            var marker=T(left,"使用鼠标滚轮翻页",16,248,400,36,-1);marker.TextAlign=ContentAlignment.MiddleCenter;
            var right=C(body,444,0,212,304,true);
            T(right,"每页最多 6 台",16,12,180,44,1);
            T(right,"最多同时显示 12 台设备。",16,64,180,48);
            T(right,"鼠标悬停在组件上，滚动鼠标滚轮即可翻页。",16,116,180,76);
            T(right,"其余设备仍可在设备概览查看和管理。",16,204,180,76,-1);
            stage.AccessibleName="滚轮分页示例";demoTip.SetToolTip(stage,"鼠标悬停在这里，滚动滚轮翻页");stage.MouseWheel+=delegate(object sender,MouseEventArgs e){if(e.Delta!=0)PageDemo(e.Delta>0?-1:1);};
        }
        public bool PreFilterMessage(ref Message m){if(m.Msg!=0x20A||page!=2||stage==null||stage.IsDisposed||!Visible)return false;long lp=m.LParam.ToInt64();var at=new Point(unchecked((short)(lp&0xffff)),unchecked((short)((lp>>16)&0xffff)));if(!ContainsFocus&&!PreviewMode)return false;if(!stage.RectangleToScreen(stage.ClientRectangle).Contains(at))return false;short delta=unchecked((short)((m.WParam.ToInt64()>>16)&0xffff));if(delta!=0)PageDemo(delta>0?-1:1);return true;} void HintDemo(Button b){UtilityPanelForm.HintTutorialButton(b);} void PageDemo(int delta){demoPage=(demoPage+delta+2)%2;statusLabel.Text="示例 · 第 "+(demoPage+1)+" / 2 页";stage.Invalidate();}
        void Choose(){
            var left=C(body,0,0,328,304);
            T(left,"主题与排列",16,8,296,32,1);
            themeButton=B(left,"主题："+ThemeCatalog.Names[Theme]+"  ▾",16,48,296,36,false,OpenThemeMenu);
            T(left,"排列方式",16,96,296,28,-1);
            layoutSelector=new TutorialSegmented(this,scale,layout,mode=>{layout=mode;if(stage!=null&&!stage.IsDisposed)stage.Invalidate();}){Bounds=Box(16,124,296,44),Font=tutBold,Name="教程排列选择器"};
            left.Controls.Add(layoutSelector);demoTip.SetToolTip(themeButton,"点击选择主题");demoTip.SetToolTip(layoutSelector,"点击切换网格、横向、纵向");
            T(left,"显示电量百分比",16,184,224,32);
            var percent=new TutorialCapsule(this,scale,ShowPercent){Bounds=Box(248,184,64,32),AccessibleName="显示电量百分比"};left.Controls.Add(percent);demoTip.SetToolTip(percent,"点击切换电量百分比");
            percent.CheckedChanged+=delegate{ShowPercent=percent.Checked;if(stage!=null&&!stage.IsDisposed)stage.Invalidate();};
            T(left,"点选主题、排列或百分比，右侧马上预览。",16,232,296,44,-1);
            var right=C(body,340,0,316,304);
            T(right,"实时样式预览",16,8,284,32,1);
            Preview(right,16,48,284,200,()=>4,()=>layout,()=>Theme,()=>ShowPercent,()=>false);
            var legend=T(right,"鼠标 · 键盘 · 耳机 · 手柄",16,260,284,28,-1);legend.TextAlign=ContentAlignment.MiddleCenter;
        }
        void RefreshChoose(){Render(true);}
        void OpenThemeMenu(){
            if(themeButton==null||themeButton.IsDisposed)return;
            if(themeMenu!=null&&themeMenu.Visible){themeMenu.Close();return;}
            if(themeMenu==null)themeMenu=ControlPanelWindow.CreateUtilityPopup(Surface,Border,Soft,scale);
            foreach(ToolStripItem old in themeMenu.Items.Cast<ToolStripItem>().ToArray()){themeMenu.Items.Remove(old);old.Dispose();}
            foreach(int i in ThemeCatalog.GalleryGroups.SelectMany(group=>group)){int which=i;var menuItem=new ToolStripMenuItem((i==Theme?"✓ ":"")+ThemeCatalog.Names[i]){BackColor=Surface,ForeColor=Ink,Font=tutNormal,AutoSize=false,Size=new Size(P(276),P(30))};
                menuItem.Click+=delegate{if(IsDisposed||page!=3||themeButton==null||themeButton.IsDisposed)return;Theme=which;if(EdgeMode>3&&!WidgetUiPreferences.HasSpecialDockStyles(Theme))EdgeMode=1;themeButton.Text="主题："+ThemeCatalog.Names[Theme]+"  ▾";stage.Invalidate();};themeMenu.Items.Add(menuItem);}
            themeMenu.Show(themeButton,new Point(0,themeButton.Height));
        }
        static readonly string[] EdgeNames={"光痕","双环","微点","低电优先","完整贴边","黑框收纳"};
        readonly Timer edgeTimer=new Timer{Interval=16};
        readonly System.Diagnostics.Stopwatch edgeClock=new System.Diagnostics.Stopwatch();
        ControlDockPreview edgeRenderer;
        Panel edgeCanvas;Button edgeAction,edgeToggle; readonly List<Button> edgeChoices=new List<Button>();bool edgeCollapsed,edgeOpening,edgeAnimating;
        internal bool EdgeHide{get;private set;}
        internal int EdgeMode{get;private set;}
        internal bool EdgeDemoCollapsed{get{return edgeCollapsed;}}
        void Edge(){
            var left=C(body,0,0,304,304);T(left,"靠边收起设置",16,8,272,32,1);
            edgeChoices.Clear();edgeToggle=B(left,EdgeHide?"靠边收起：开启":"靠边收起：关闭",16,48,272,36,EdgeHide,delegate{EdgeHide=!EdgeHide;RefreshEdgeSelection();});
            int count=WidgetUiPreferences.HasSpecialDockStyles(Theme)?6:4;
            if(EdgeMode>=count)EdgeMode=1;
            for(int i=0;i<count;i++){
                int mode=i;edgeChoices.Add(B(left,(EdgeMode==i?"✓ ":"")+EdgeNames[i],16+(i%2)*140,96+(i/2)*44,132,36,EdgeMode==i,delegate{EdgeMode=mode;RefreshEdgeSelection();}));
            }
            T(left,"贴到屏幕边缘会收起；将鼠标悬停或点击组件即可展开。",16,count==6?228:192,272,count==6?64:80,-1);
            var right=C(body,316,0,340,304);T(right,"边缘隐藏动效预览",16,8,308,32,1);
            edgeCanvas=new TutorialStage{Bounds=Box(16,48,308,176),TabStop=false,BackColor=Surface};right.Controls.Add(edgeCanvas);
            ResetEdgeRenderer();
            edgeCanvas.Paint+=delegate(object sender,PaintEventArgs e){DrawEdgeDemo(e.Graphics,edgeCanvas.ClientRectangle);};
            edgeCanvas.Click+=delegate{StartEdgeMotion();};edgeCanvas.Cursor=EdgeHide?Cursors.Hand:Cursors.Default;edgeCanvas.AccessibleName="边缘隐藏展开收起示例";demoTip.SetToolTip(edgeCanvas,"开启靠边收起后，点击画布可以展开或收起");
            edgeAction=B(right,EdgeHide?"点击展开示例":"先开启靠边收起",16,236,176,36,true,StartEdgeMotion);
            edgeAction.Enabled=EdgeHide;HintDemo(edgeAction);T(right,"点一下试试",196,236,112,36,-1);
            T(right,"当前主题："+ThemeCatalog.Names[Theme]+" · "+LayoutName(layout)+"排列",16,276,308,20,-1);
        }
        void ResetEdgeRenderer(){edgeTimer.Stop();edgeClock.Stop();edgeCollapsed=EdgeHide;edgeOpening=false;edgeAnimating=false;            var opts=new WidgetUiPreferences{WidgetTheme=Theme,Accent=ThemeCatalog.Accent(Theme),Layout=layout,ShowPercent=ShowPercent,Dense=true,EdgeAutoHide=EdgeHide};opts.SetEffectiveDockStyle(EdgeMode);
            var samples=new[]{new DockV2Device{Id="tutorial-mouse",Kind="mouse",Percent=68,GlobalIndex=0},new DockV2Device{Id="tutorial-keyboard",Kind="keyboard",Percent=86,GlobalIndex=1},new DockV2Device{Id="tutorial-headset",Kind="headset",Percent=52,GlobalIndex=2},new DockV2Device{Id="tutorial-controller",Kind="gamepad",Percent=94,GlobalIndex=3}};
            edgeRenderer=new ControlDockPreview(opts,samples,DockSide.Right,true,4);
} void RefreshEdgeSelection(){edgeToggle.Text=EdgeHide?"靠边收起：开启":"靠边收起：关闭";UtilityPanelForm.TutorialPrimary(edgeToggle,EdgeHide);for(int i=0;i<edgeChoices.Count;i++){edgeChoices[i].Text=(EdgeMode==i?"✓ ":"")+EdgeNames[i];UtilityPanelForm.TutorialPrimary(edgeChoices[i],i==EdgeMode);}ResetEdgeRenderer();edgeAction.Text=EdgeHide?"点击展开示例":"先开启靠边收起";edgeAction.Enabled=EdgeHide;edgeCanvas.Cursor=EdgeHide?Cursors.Hand:Cursors.Default;edgeCanvas.Invalidate();} void StartEdgeMotion(){
            if(page!=4||!EdgeHide||edgeCanvas==null||edgeCanvas.IsDisposed||edgeAnimating)return;
            edgeOpening=edgeCollapsed;edgeAnimating=true;edgeClock.Restart();edgeTimer.Start();edgeAction.Enabled=false;edgeCanvas.Invalidate();
        }
        void TickEdge(){
            if(!edgeAnimating||page!=4||edgeCanvas==null||edgeCanvas.IsDisposed){StopEdge();return;}
            if(edgeClock.ElapsedMilliseconds>=DockV2.Duration(edgeOpening)){
                edgeCollapsed=!edgeOpening;edgeAnimating=false;edgeClock.Stop();edgeTimer.Stop();
                if(edgeAction!=null&&!edgeAction.IsDisposed){edgeAction.Enabled=true;edgeAction.Text=edgeCollapsed?"点击展开示例":"点击收起示例";}
            }
            edgeCanvas.Invalidate();
        }
        void DrawEdgeDemo(Graphics g,Rectangle r){
            g.Clear(edgeCanvas.Parent.BackColor);if(edgeRenderer==null||r.Width<4||r.Height<4)return;g.SmoothingMode=SmoothingMode.AntiAlias;
            using(var shape=Rounded(new RectangleF(1,1,r.Width-2,r.Height-2),P(20))){
                
                using(var bg=new LinearGradientBrush(r,Color.FromArgb(44,69,85),Color.FromArgb(81,112,120),38))g.FillPath(bg,shape);
                using(var edge=new Pen(Color.FromArgb(130,220,238,242),Math.Max(1,P(1))))g.DrawLine(edge,r.Width-P(4),P(8),r.Width-P(4),r.Height-P(8));
                var viewport=new Rectangle(P(12),P(8),Math.Max(1,r.Width-P(19)),Math.Max(1,r.Height-P(16)));
                float phase=edgeAnimating?Math.Min(1f,(float)edgeClock.ElapsedMilliseconds/DockV2.Duration(edgeOpening)):1f;
                float q=edgeAnimating?(edgeOpening?1-DockV2.EaseLive(phase,true):DockV2.EaseLive(phase,false)):(edgeCollapsed?1:0);
                float z=edgeRenderer.ViewScale(viewport,Math.Max(.5f,scale*.88f)),supersample=Math.Max(2,z*2);
                using(var frame=edgeRenderer.Render(q,phase,edgeAnimating&&edgeOpening,supersample)){
                    var bounds=ControlDockPreview.InkBounds(frame);float w=bounds.Width*z/supersample,h=bounds.Height*z/supersample;
                    ControlDockPreview.Composite(g,frame,bounds,new RectangleF(viewport.Right-w,viewport.Top+(viewport.Height-h)/2,w,h));
                }
                
            }
        }
        void StopEdge(){
            edgeTimer.Stop();edgeClock.Stop();edgeAnimating=false;edgeRenderer=null;edgeCanvas=null;edgeAction=null;
        }

        void Game(){
            var left=C(body,0,0,340,304);
            T(left,"游戏模式",16,8,308,32,1);
            Preview(left,16,48,308,144,()=>3,()=>2,()=>Theme,()=>ShowPercent,()=>gameDemo);
            showSample=B(left,gameDemo?"关闭游戏模式示例":"开启游戏模式示例",16,204,208,36,true,delegate{gameDemo=!gameDemo;showSample.Text=gameDemo?"关闭游戏模式示例":"开启游戏模式示例";stage.Invalidate();});
            HintDemo(showSample);T(left,"点一下试试",228,204,96,36,-1);T(left,"自动识别游戏，也可手动开启。这里只做示例，不改变实际游戏模式。",16,248,308,44,-1);
            var right=C(body,352,0,304,304);
            T(right,"低电量提醒",16,8,272,32,1);
            CreateNoticeDemo(right);
        }
        void CreateNoticeDemo(Control host){
            noticeCanvas=new TutorialStage{Bounds=Box(16,48,272,112),BackColor=Surface,TabStop=false};
            noticeCanvas.Paint+=delegate(object sender,PaintEventArgs e){
                var r=noticeCanvas.ClientRectangle;var g=e.Graphics;g.Clear(host.BackColor);g.SmoothingMode=SmoothingMode.AntiAlias;
                if(noticeFrame!=null){float z=Math.Min(r.Width/(float)noticeFrame.Width,r.Height/(float)noticeFrame.Height);int w=Math.Max(1,(int)Math.Round(noticeFrame.Width*z)),h=Math.Max(1,(int)Math.Round(noticeFrame.Height*z));
                    var dest=new Rectangle((r.Width-w)/2,(r.Height-h)/2,w,h);using(var mask=Rounded(dest,P(18))){FillRoundedImage(g,noticeFrame,dest,mask);}
                }
                if(!noticeActive)TextRenderer.DrawText(g,"点击下方按钮体验通知",Font,new Rectangle(0,0,Math.Max(1,r.Width-P(20)),r.Height),Color.White,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter);
            };
            host.Controls.Add(noticeCanvas);noticePlay=B(host,"开启通知演示",16,172,272,36,true,PlayNoticeDemo);HintDemo(noticePlay);
            T(host,"低电量时会发出提示音。游戏中默认保留声音，弹窗遵循设置。",16,216,272,60,-1);
            T(host,"仅模拟提醒，未改变真实设置。",16,276,272,20,-1);
            BuildNoticeScene();RenderNotice(0);
        }
        void BuildNoticeScene(){
            if(noticeScene!=null)noticeScene.Dispose();
            var sample=new WidgetUiPreferences{WidgetTheme=Theme,Accent=ThemeCatalog.Accent(Theme),ShowPercent=ShowPercent,Layout=layout};
            noticeScene=new ControlPanelWindow.NoticeReviewScene(sample,0,20,1);
        }
        void PlayNoticeDemo(){
            if(page!=5||noticeCanvas==null||noticeCanvas.IsDisposed)return;
            noticeTimer.Stop();noticeHold.Stop();StopNoticeSound();BuildNoticeScene();
            noticeActive=true;noticePlay.Text="重新播放通知演示";RenderNotice(0);
            noticeClock.Restart();noticeTimer.Start();
            var options=PreviewMode?new UiNotificationOptions():UiNotificationOptions.Load();
            // Use the existing approved D waveform. Clicking here is the only sound entry;
            // no notice scheduler, popup window, focus action or configuration write.
            if(options.Sound&&options.Volume>0)using(var sample=LowBatteryNoticeSound.CreateWave(options.Volume,1)){
                if(PreviewMode){if(NoticeAudioFixture!=null)NoticeAudioFixture(sample.ToArray());}
                else if(!SystemInformation.TerminalServerSession){
                    noticeWave=new MemoryStream(sample.ToArray(),false);noticeSound=new System.Media.SoundPlayer(noticeWave);
                    try{noticeSound.Play();}catch(InvalidOperationException){StopNoticeSound();}catch(IOException){StopNoticeSound();}catch(TimeoutException){StopNoticeSound();}
                }
            }
            noticeHold.Interval=Math.Max(2,Math.Min(15,options.Seconds))*1000;
        }
        void NoticeTick(){
            if(page!=5||noticeCanvas==null||noticeCanvas.IsDisposed){StopNotice();return;}
            float t=Math.Min(1f,noticeClock.ElapsedMilliseconds/950f);RenderNotice(t);
            if(t>=1){noticeTimer.Stop();noticeClock.Stop();noticeHold.Start();}
        }
        void RenderNotice(float progress){
            if(noticeFrame!=null)noticeFrame.Dispose();noticeFrame=noticeScene==null?null:noticeScene.Frame(progress);
            if(noticeCanvas!=null&&!noticeCanvas.IsDisposed)noticeCanvas.Invalidate();
        }
        void EndNoticeDemo(){
            noticeHold.Stop();noticeActive=false;StopNoticeSound();RenderNotice(0);
            if(noticePlay!=null&&!noticePlay.IsDisposed)noticePlay.Text="开启通知演示";
        }
        void StopNoticeSound(){
            if(noticeSound!=null){noticeSound.Stop();noticeSound.Dispose();noticeSound=null;}if(noticeWave!=null){noticeWave.Dispose();noticeWave=null;}
        }
        void StopNotice(){
            noticeTimer.Stop();noticeHold.Stop();noticeClock.Stop();StopNoticeSound();noticeActive=false;
            if(noticeFrame!=null){noticeFrame.Dispose();noticeFrame=null;}if(noticeScene!=null){noticeScene.Dispose();noticeScene=null;}noticeCanvas=null;noticePlay=null;
        }

        void Finish(){
            var left=C(body,0,0,340,304);
            var headline=T(left,"可以开始使用几格了",16,12,308,32,1);headline.TextAlign=ContentAlignment.MiddleCenter;
            Preview(left,16,48,308,134,()=>4,()=>layout,()=>Theme,()=>ShowPercent,()=>false);
            var summary=T(left,"主题："+ThemeCatalog.Names[Theme]+"\r\n排列："+LayoutName(layout)+"排列 · "+(ShowPercent?"显示百分比":"隐藏百分比")+"\r\n靠边收起："+(EdgeHide?EdgeNames[EdgeMode]:"关闭"),16,188,308,88);summary.TextAlign=ContentAlignment.MiddleCenter;
            var right=C(body,352,0,304,304);
            T(right,"以后想调整？",16,12,272,36,1);
            T(right,"左键点击桌面组件里的任意设备，打开迷你面板，再从迷你面板打开控制面板。",16,52,272,68);
            T(right,"关于几格 → 重新查看新手教程，可随时重看。",16,128,272,68,-1);
            if(!reviewOnly){
                T(right,"开机时启动几格",16,216,190,32);
                var capsule=new TutorialCapsule(this,scale,EnableOnLogin){Bounds=Box(224,216,64,32)};
                right.Controls.Add(capsule);if(ApplicationPaths.Isolated)capsule.Enabled=false;demoTip.SetToolTip(capsule,ApplicationPaths.Isolated?"候选测试版不会更改系统开机启动设置。":"点击切换开机时启动几格");capsule.CheckedChanged+=delegate{EnableOnLogin=capsule.Checked;};
                T(right,"点击胶囊开启或关闭，完成后才应用。",16,252,272,32,-1);
            }else T(right,"回看不会更改开机启动设置。",16,216,272,44,-1);
        }
        sealed class TutorialSegmented : Control {
            readonly UtilityPanelForm owner;readonly float scale;readonly Action<int> changed;readonly Timer timer=new Timer{Interval=16};readonly System.Diagnostics.Stopwatch clock=new System.Diagnostics.Stopwatch();readonly int[] modes={2,1,3};readonly string[] names={"网格","横向","纵向"};
            int target;float position,from,energy;
            internal TutorialSegmented(UtilityPanelForm owner,float scale,int mode,Action<int> changed){
                this.owner=owner;this.scale=scale;this.changed=changed;target=Math.Max(0,Array.IndexOf(modes,mode));position=target;
                AccessibleName="排列方式";AccessibleDescription="网格、横向、纵向，可用左右方向键选择。";Cursor=Cursors.Hand;TabStop=true;
                SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.Selectable,true);
                timer.Tick+=delegate{float t=Math.Min(1,(float)clock.Elapsed.TotalMilliseconds/280f),q=1-(1-t)*(1-t)*(1-t);position=from+(target-from)*q;energy=(float)Math.Sin(Math.PI*t);if(t>=1){position=target;energy=0;timer.Stop();clock.Stop();}Invalidate();};
            }
            internal void Choose(int mode){
                int next=Array.IndexOf(modes,mode);if(next<0||next==target)return;
                from=position;target=next;changed(mode);
                if(SystemInformation.IsMenuAnimationEnabled&&!SystemInformation.HighContrast){clock.Restart();timer.Start();}else{position=target;energy=0;timer.Stop();}Invalidate();
            }
            protected override void OnMouseDown(MouseEventArgs e){base.OnMouseDown(e);if(e.Button==MouseButtons.Left){Focus();int index=Math.Max(0,Math.Min(2,(int)(e.X*3f/Math.Max(1,Width))));Choose(modes[index]);}}
            protected override bool IsInputKey(Keys key){return key==Keys.Left||key==Keys.Right||base.IsInputKey(key);}
            protected override void OnKeyDown(KeyEventArgs e){base.OnKeyDown(e);if(e.KeyCode==Keys.Left||e.KeyCode==Keys.Right){int i=Math.Max(0,Math.Min(2,target+(e.KeyCode==Keys.Right?1:-1)));Choose(modes[i]);e.Handled=true;}}
            protected override void OnPaint(PaintEventArgs e){
                var g=e.Graphics;g.Clear(Parent==null?owner.Surface:Parent.BackColor);g.SmoothingMode=SmoothingMode.AntiAlias;if(Width<8||Height<8)return;
                var track=new RectangleF(1,1,Width-3,Height-3);float cell=track.Width/3,margin=3*scale;
                using(var source=new Bitmap(Width,Height,PixelFormat.Format32bppPArgb)){
                    using(var sg=Graphics.FromImage(source)){sg.Clear(Parent==null?owner.Surface:Parent.BackColor);sg.SmoothingMode=SmoothingMode.AntiAlias;using(var p=Rounded(track,Height-3))using(var brush=new LinearGradientBrush(track,Mix(owner.Surface,owner.Soft,.12f),owner.Soft,90f))sg.FillPath(brush,p);}
                    g.DrawImageUnscaled(source,0,0);using(var outer=Rounded(track,Height-3))using(var border=new Pen(owner.Border,Math.Max(.8f,scale)))g.DrawPath(border,outer);
                    var thumb=new RectangleF(track.X+cell*position+margin,track.Top+margin,cell-2*margin,track.Height-2*margin);
                    using(var shape=Rounded(thumb,thumb.Height)){
                        using(var fill=new LinearGradientBrush(thumb,Mix(owner.Soft,owner.Green,owner.Dark?.38f:.17f),Mix(owner.Soft,owner.Green,owner.Dark?.45f:.24f),100))g.FillPath(fill,shape);
                        if(energy>.01f){
                            var uv=new RectangleF(thumb.X/source.Width,thumb.Y/source.Height,thumb.Width/source.Width,thumb.Height/source.Height);
                            using(var lens=GlassLens.Render(source,thumb.Width,thumb.Height,thumb.Height/2,1,true,new PointF(Math.Sign(target-from)*.55f,-.08f),.6f*energy,new PointF(Math.Sign(target-from)*.55f,-.12f),uv,0)){if(lens!=null)FillRoundedImage(g,lens,thumb,shape);}
                            using(var tint=new SolidBrush(Color.FromArgb((int)(75+25*energy),owner.Green)))g.FillPath(tint,shape);
                        }
                        using(var rim=new LinearGradientBrush(thumb,Color.FromArgb((int)(172+70*energy),Color.White),Color.FromArgb(100,owner.Green),115f))using(var pen=new Pen(rim,Math.Max(.7f,scale*.8f)))g.DrawPath(pen,shape);
                    }
                }
                for(int i=0;i<3;i++)TextRenderer.DrawText(g,names[i],Font,new Rectangle((int)(track.Left+i*cell),0,(int)cell,Height),i==target?owner.Green:owner.Ink,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.NoPrefix);
                if(Focused&&ShowFocusCues)ControlPaint.DrawFocusRectangle(g,Rectangle.Inflate(ClientRectangle,-1,-1),owner.Ink,owner.Surface);
            }
            protected override void Dispose(bool disposing){if(disposing)timer.Dispose();base.Dispose(disposing);}
        }
        internal void DemoSelectLayout(int mode){if(layoutSelector!=null&&!layoutSelector.IsDisposed)layoutSelector.Choose(mode);}

        sealed class TutorialCapsule : CheckBox {
            readonly UtilityPanelForm owner;readonly float scale;readonly Timer clockTimer=new Timer{Interval=15};readonly System.Diagnostics.Stopwatch clock=new System.Diagnostics.Stopwatch();
            float travel,from,lift;bool initialized;
            internal TutorialCapsule(UtilityPanelForm owner,float scale,bool value){
                this.owner=owner;this.scale=scale;Text="";AccessibleName="开机时启动几格";Cursor=Cursors.Hand;SetStyle(ControlStyles.UserPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.AllPaintingInWmPaint,true);
                Checked=value;travel=value?1:0;initialized=true;
                clockTimer.Tick+=delegate{
                    float t=Math.Min(1f,(float)clock.Elapsed.TotalMilliseconds/380f);float p=Math.Max(0,Math.Min(1,(t-.085f)/.69f));float q=p*p*(3-2*p);travel=from+((Checked?1f:0f)-from)*q;
                    float rise=Math.Max(0,Math.Min(1,t/.14f));rise=rise*rise*(3-2*rise);float fall=Math.Max(0,Math.Min(1,(t-.63f)/.37f));fall=fall*fall*(3-2*fall);
                    float rebound=Math.Max(0,Math.Min(1,(t-.86f)/.14f));lift=Math.Min(1,rise*(1-fall)+.035f*(float)Math.Sin(rebound*Math.PI));
                    if(t>=1){travel=Checked?1:0;lift=0;clockTimer.Stop();clock.Stop();}Invalidate();
                };
            }
            protected override void OnCheckedChanged(EventArgs e){base.OnCheckedChanged(e);if(!initialized)return;from=travel;if(!SystemInformation.IsMenuAnimationEnabled||SystemInformation.HighContrast){travel=Checked?1:0;lift=0;}else{clock.Restart();clockTimer.Start();}Invalidate();}
            protected override void OnPaint(PaintEventArgs e){
                var g=e.Graphics;g.Clear(Parent==null?owner.Surface:Parent.BackColor);g.SmoothingMode=SmoothingMode.AntiAlias;
                float s=scale,w=42*s,h=22*s;var track=new RectangleF((Width-w)/2,(Height-h)/2,w,h);
                Color baseColor=Mix(owner.Dark?Color.FromArgb(63,80,92):Color.FromArgb(202,215,220),owner.Green,travel);
                using(var sample=new Bitmap(Math.Max(1,Width),Math.Max(1,Height),System.Drawing.Imaging.PixelFormat.Format32bppPArgb)){
                    using(var sg=Graphics.FromImage(sample)){sg.Clear(Parent==null?owner.Surface:Parent.BackColor);sg.SmoothingMode=SmoothingMode.AntiAlias;using(var shape=Rounded(track,h))using(var gradient=new LinearGradientBrush(track,Mix(baseColor,Color.White,.16f),Mix(baseColor,Color.Black,.07f),90))sg.FillPath(gradient,shape);}
                    g.DrawImageUnscaled(sample,0,0);
                    using(var shape=Rounded(track,h))using(var edge=new Pen(Mix(owner.Border,Color.White,.42f),Math.Max(.7f,s*.7f)))g.DrawPath(edge,shape);
                    float center=track.Left+12*s+(w-24*s)*travel,kw=(20+6*lift)*s,kh=(18+6*lift)*s;var knob=new RectangleF(center-kw/2,track.Top+h/2-kh/2-.65f*lift*s,kw,kh);
                    using(var shadow=Rounded(new RectangleF(knob.X,knob.Y+s,kw,kh),kh))using(var brush=new SolidBrush(Color.FromArgb((int)(25+19*lift),Color.Black)))g.FillPath(brush,shadow);
                    using(var shape=Rounded(knob,kh)){
                        if(lift>.015f){var uv=new RectangleF(knob.X/sample.Width,knob.Y/sample.Height,knob.Width/sample.Width,knob.Height/sample.Height);using(var lens=GlassLens.Render(sample,knob.Width,knob.Height,knob.Height/2,1,true,new PointF(Checked?.55f:-.55f,0),lift,new PointF(Checked?.5f:-.5f,-.12f),uv,0)){if(lens!=null)FillRoundedImage(g,lens,knob,shape);}}
                        using(var fill=new SolidBrush(Color.FromArgb((int)(238-210*lift),Color.White)))g.FillPath(fill,shape);
                        using(var sheen=new LinearGradientBrush(knob,Color.FromArgb((int)(170+50*lift),Color.White),Color.FromArgb((int)(65+80*lift),Color.White),130f))using(var rim=new Pen(sheen,Math.Max(.7f,s*.8f)))g.DrawPath(rim,shape);
                    }
                }
            }
            protected override void Dispose(bool disposing){if(disposing)clockTimer.Dispose();base.Dispose(disposing);}
        }

        static void FillRoundedImage(Graphics g,Bitmap image,RectangleF dest,GraphicsPath shape){using(var texture=new TextureBrush(image,WrapMode.Clamp)){texture.ScaleTransform(dest.Width/image.Width,dest.Height/image.Height,MatrixOrder.Append);texture.TranslateTransform(dest.X,dest.Y,MatrixOrder.Append);g.FillPath(texture,shape);}} sealed class TutorialStage : Panel {internal TutorialStage(){DoubleBuffered=true;SetStyle(ControlStyles.Selectable,true);}protected override void OnMouseDown(MouseEventArgs e){if(TabStop)Focus();base.OnMouseDown(e);}}
        void Preview(Control host,int x,int y,int w,int h,Func<int> count,Func<int> mode,Func<int> style,Func<bool> percent,Func<bool> hidden,bool clean=false){
            stage=new TutorialStage{Bounds=Box(x,y,w,h),BackColor=clean?host.BackColor:Soft,TabStop=page==2};
            stage.Paint+=delegate(object sender,PaintEventArgs e){
                var panel=(Panel)sender;var g=e.Graphics;var r=panel.ClientRectangle;if(r.Width<2||r.Height<2)return;
                g.Clear(panel.Parent.BackColor);g.SmoothingMode=SmoothingMode.AntiAlias;
                using(var shape=Rounded(new RectangleF(1,1,r.Width-2,r.Height-2),P(24))){
                    
                    if(!clean)using(var bg=new LinearGradientBrush(r,Dark?Color.FromArgb(38,56,64):Color.FromArgb(217,237,232),Dark?Color.FromArgb(69,91,104):Color.FromArgb(170,202,199),38))g.FillPath(bg,shape);
                    if(hidden()){
                        TextRenderer.DrawText(g,"游戏模式 · 组件已隐藏",Font,r,Dark?Color.White:Ink,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter);
                        return;
                    }
                    var settings=new WidgetUiPreferences{WidgetTheme=style(),Accent=ThemeCatalog.Accent(style()),ShowPercent=percent(),Layout=mode(),Dense=true};
                    if(page==1&&sampleReflow!=null){using(var image=sampleReflow.Render(panel.Width-P(16),panel.Height-P(16)))g.DrawImageUnscaled(image,(panel.Width-image.Width)/2,(panel.Height-image.Height)/2);return;}
                    var nativeLayout=new WidgetUiLayout(count(),settings.Layout,true,settings.ShowPercent,settings.ItemGap,settings.WidgetTheme);
                    var tiles=new WidgetTile[nativeLayout.Count];
                    string[] kinds=page==1&&sampleHidden?new[]{"mouse","headset"}:new[]{"mouse","keyboard","headset","gamepad","mouse","keyboard"};
                    string[] levels=page==1&&sampleHidden?new[]{"68%","52%"}:demoPage==0||page!=2?new[]{"68%","86%","52%","94%","75%","42%"}:new[]{"56%","88%","29%","62%","91%","73%"};
                    for(int i=0;i<tiles.Length;i++){var d=new WidgetDevice("tutorial-sample-"+i,"示例设备"){Kind=kinds[i%kinds.Length]};var v=new Reading("示例电量"){Level=levels[i%levels.Length],Online="已响应",Charge="未充电"};var at=nativeLayout.At(i);tiles[i]=new WidgetTile{Device=d,Reading=v,X=at.X,Y=at.Y,Alpha=1,Fill=WidgetArt.Fill(v)};}
                    float factor=Math.Min((panel.Width-P(16))/nativeLayout.Width,(panel.Height-P(16))/nativeLayout.PanelHeight);
                    if(factor>0)using(var backdrop=new Bitmap(28,20)){
                        using(var bg=Graphics.FromImage(backdrop)){if(clean)bg.Clear(panel.Parent.BackColor);else using(var brush=new LinearGradientBrush(new Rectangle(0,0,28,20),Color.FromArgb(211,233,222),Color.FromArgb(117,157,139),38))bg.FillRectangle(brush,0,0,28,20);}
                        using(var image=WidgetArt.Render(nativeLayout.Width,nativeLayout.PanelHeight,factor,86,tiles,0,"","",settings,backdrop:(ThemeCatalog.SamplesBackdrop(settings.WidgetTheme)||settings.BlurStrength>0)?backdrop:null))g.DrawImageUnscaled(image,(panel.Width-image.Width)/2,(panel.Height-image.Height)/2);
                    }
                    
                }
            };host.Controls.Add(stage);
        }
        internal static string Describe(WidgetUiDevice[] list) {
            var rows=(list??new WidgetUiDevice[0]).Where(x=>x!=null&&x.Kind!="audio").Take(4).Select(x=>{
                string name=String.IsNullOrWhiteSpace(x.Name)?"未命名设备":x.Name;
                name=name.Replace("\r"," ").Replace("\n"," ");if(name.Length>26)name=name.Substring(0,26)+"…";
                string display=x.Stale?"电量未知":String.IsNullOrWhiteSpace(x.Level)?"电量未知":x.Level;
                return name+"  ·  "+display;
            }).ToArray();
            return rows.Length==0?"暂未发现可显示的电量。\r\n连接设备后会自动刷新，仍可继续。":String.Join("\r\n",rows);
        }
        void RefreshDiscovery(){
            if(discovered==null||IsDisposed)return;
            var items=(read==null?null:read())??new WidgetUiDevice[0];
            var shown=items.Where(x=>x!=null&&x.Kind!="audio").Take(4).ToArray();
            string value=String.Join("|",shown.Select(x=>x.Name+"|"+x.Kind+"|"+x.Level+"|"+x.Stale+"|"+x.Charging));
            if(value==observed)return;observed=value;
            while(discovered.Controls.Count>0)discovered.Controls[0].Dispose();
            if(shown.Length==0){var empty=C(discovered,0,0,272,132,true);T(empty,"暂未发现可显示的电量。",12,16,248,40,1);T(empty,"连接外设会自动刷新，仍可继续。",12,64,248,40,-1);return;}
            for(int i=0;i<shown.Length;i++){
                var d=shown[i];var tile=new TutorialStage{BackColor=Surface,Bounds=Box((i%2)*140,(i/2)*66,132,62),TabStop=false,
                    AccessibleName=(String.IsNullOrWhiteSpace(d.Name)?"未命名设备":d.Name)+" · "+(d.Stale?"电量未知":d.Level)};
                tile.Paint+=delegate(object sender,PaintEventArgs e){
                    var g=e.Graphics;g.Clear(Surface);g.SmoothingMode=SmoothingMode.AntiAlias;
                    var box=new RectangleF(1,1,tile.Width-3,tile.Height-3);
                    using(var shape=Rounded(box,P(20)))using(var fill=new SolidBrush(Dark?Color.FromArgb(44,57,56):Color.FromArgb(242,249,247)))g.FillPath(fill,shape);
                    int n;bool valid=!d.Stale&&!String.IsNullOrWhiteSpace(d.Level)&&d.Level.EndsWith("%")&&IntegerPercent(d.Level,out n);
                    n=valid?Int32.Parse(d.Level.TrimEnd('%')):0;
                    float cx=P(20),cy=tile.Height*.5f,radius=P(13);
                    var circle=new RectangleF(cx-radius,cy-radius,radius*2,radius*2);
                    using(var rail=new Pen(Color.FromArgb(85,Border),Math.Max(2,P(3))))g.DrawEllipse(rail,circle);
                    if(valid&&n>0)using(var pen=new Pen(ControlPanelWindow.BatteryColor(n,d.Charging),Math.Max(2,P(3)))){pen.StartCap=pen.EndCap=LineCap.Round;g.DrawArc(pen,circle,-90,Math.Min(359.9f,n*3.6f));}
                    int icon=P(13);ControlPanelWindow.IconLine(g,d.Kind,(int)(cx-icon/2),(int)(cy-icon/2),icon,Ink);
                    int tx=P(40),width=Math.Max(1,tile.Width-tx-P(4));
                    using(var numFont=new Font("Segoe UI Variable Text",P(18),FontStyle.Bold,GraphicsUnit.Pixel))
                    using(var nameFont=new Font("Microsoft YaHei UI",P(13),FontStyle.Regular,GraphicsUnit.Pixel))
                    using(var stateFont=new Font("Microsoft YaHei UI",P(11),FontStyle.Regular,GraphicsUnit.Pixel)){
                        TextRenderer.DrawText(g,valid?d.Level:"—",numFont,new Rectangle(tx,P(3),width,P(24)),valid?Ink:Muted,TextFormatFlags.NoPadding|TextFormatFlags.SingleLine|TextFormatFlags.EndEllipsis);
                        TextRenderer.DrawText(g,String.IsNullOrWhiteSpace(d.Name)?"未命名设备":d.Name,nameFont,new Rectangle(tx,P(27),width,P(17)),Ink,TextFormatFlags.NoPadding|TextFormatFlags.SingleLine|TextFormatFlags.EndEllipsis);
                        TextRenderer.DrawText(g,d.Charging&&!d.Stale?"正在充电":d.Stale?"上次读数":valid?"已连接":"电量未知",stateFont,new Rectangle(tx,P(44),width,P(14)),d.Charging?Green:Muted,TextFormatFlags.NoPadding|TextFormatFlags.SingleLine|TextFormatFlags.EndEllipsis);
                    }
                };
                discovered.Controls.Add(tile);
            }
        }
        static bool IntegerPercent(string value,out int n){return Int32.TryParse(value.TrimEnd('%'),out n)&&n>=0&&n<=100;}

        protected override void Dispose(bool disposing){
            if(disposing){demoTip.Dispose();if(filtered){Application.RemoveMessageFilter(this);filtered=false;}sampleTimer.Dispose();sampleClock.Stop();StopNotice();StopEdge();edgeTimer.Dispose();noticeTimer.Dispose();noticeHold.Dispose();discovery.Dispose();transition.Dispose();var menu=themeMenu;themeMenu=null;if(menu!=null&&!menu.IsDisposed){if(menu.Visible)menu.Close();new WindowsFormsSynchronizationContext().Post(delegate(object unused){if(!menu.IsDisposed)menu.Dispose();},null);}}
            base.Dispose(disposing);if(disposing){tutHeading.Dispose();tutCard.Dispose();tutNormal.Dispose();tutSmall.Dispose();tutNumber.Dispose();tutBold.Dispose();}
        }
    }

    internal sealed partial class Widget {
        void MaybeFirstRun() {
            if(closing || IsDisposed || FirstRunState.Finished(FirstRunState.PathName))return;
            using(var dialog=new FirstRunDialog(ui,()=>MakeUiSnapshot().ToArray())) {
                bool completed=dialog.ShowDialog()==DialogResult.OK;
                if(completed) {
                    FirstRunState.Apply(ui,dialog.Theme,dialog.ShowPercent,dialog.LayoutMode,dialog.EdgeHide,dialog.EdgeMode); CommitWidgetUi();
                    string reason;
                    if(dialog.EnableOnLogin && !FirstRunState.EnableStartup(Application.ExecutablePath,out reason))
                        MessageBox.Show(reason,"几格");
                }
                FirstRunState.Complete(FirstRunState.PathName);
            }
        }
    }
}


using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace JiGe {
    internal sealed partial class ControlPanelWindow {
        readonly Dictionary<string,Control> deviceListIcons=new Dictionary<string,Control>(StringComparer.Ordinal);
        Control detailGlyph;
        readonly Dictionary<string,Control> deviceSummaryGlyphs=new Dictionary<string,Control>(StringComparer.Ordinal);
        string summaryDetailId;
        int summaryDetailScroll;
        bool summaryMotionActive;
        Action endSummaryMotion;
        void EndSummaryMotion(){var done=endSummaryMotion;if(done!=null)done();}
        internal bool DetailMotionFixtureEnabled {get;set;}
        internal Action<Rectangle,double> DetailMotionFixtureFrame {get;set;}
        protected override bool ShowWithoutActivation {get {return testMode || base.ShowWithoutActivation;}}
        Color DeviceGlyphBackground() {
            return dark?Color.FromArgb(47,61,61):Color.FromArgb(232,244,240);
        }
        Font PanelNumberFace() {
            using(var family=new Font("Segoe UI Variable Text Semibold",17f,FontStyle.Regular,GraphicsUnit.Pixel)) {
                if(family.Name.IndexOf("Segoe UI Variable",StringComparison.OrdinalIgnoreCase)>=0)
                    return new Font(family.FontFamily,21f*scale,FontStyle.Regular,GraphicsUnit.Pixel);
            }
            return new Font("Segoe UI",21f*scale,FontStyle.Bold,GraphicsUnit.Pixel);
        }
        void PaintRailIcon(Graphics g,int width,string kind,bool selected) {
            int x=width<P(56)?(width-P(20))/2:P(13),y=P(10);
            g.SmoothingMode=SmoothingMode.AntiAlias;
            IconLine(g,kind,x,y,P(20),selected?green:ink);
        }
        void EmptyDeviceIllustration(Panel panel) {
            var stage=new SmoothPanel {BackColor=surface};
            Place(panel,stage,0,16,172,72);
            stage.Paint+=delegate(object sender,PaintEventArgs e) {
                var g=e.Graphics; g.SmoothingMode=SmoothingMode.AntiAlias;
                using(var fill=new SolidBrush(DeviceGlyphBackground()))
                    g.FillEllipse(fill,P(52),P(1),P(67),P(67));
                IconLine(g,"keyboard",P(51),P(20),P(46),green);
                IconLine(g,"mouse",P(101),P(32),P(29),muted);
                IconLine(g,"headset",P(25),P(29),P(28),muted);
            };
            var headline=Label("暂未发现可显示的设备",cardTitle);
            var help=Label(readDevices==null?"先启动桌面组件，即可在这里查看已支持的设备。":"连接无线设备后重新检测，或前往设备适配。",small,true);
            headline.TextAlign=help.TextAlign=ContentAlignment.MiddleCenter;
            Place(panel,headline,12,93,240,32);
            Place(panel,help,12,130,300,24);
            var retry=Button("重新检测",false); var add=Button("添加设备",true);
            Place(panel,retry,0,174,98,33);Place(panel,add,0,174,98,33);
            RoundedControl(retry,P(12));RoundedControl(add,P(12));
            retry.Click+=delegate {if(refreshDevices!=null)refreshDevices();else RunDiagnostics();};
            add.Click+=delegate {AddDevice();};
            Action align=delegate {
                stage.Left=(panel.Width-stage.Width)/2;
                headline.Width=help.Width=Math.Max(1,panel.Width-P(24));
                retry.Left=panel.Width/2-P(104); add.Left=panel.Width/2+P(6);
            };
            panel.Resize+=delegate {align();}; align();
        }
        void EnterDeviceDetail(string id,Control glyph) {
            if(detailId==id)return;
            var start=glyph==null || glyph.IsDisposed?Rectangle.Empty:glyph.RectangleToScreen(glyph.ClientRectangle);
            Control original;
            bool summary=deviceSummaryGlyphs.TryGetValue(id,out original) && ReferenceEquals(original,glyph);
            summaryDetailId=summary?id:null; summaryDetailScroll=summary?ContentPosition():0;
            detailId=id; detailGlyph=null; PaintPage(false);
            if(summary)MoveSummaryGlyph(detailGlyph,start);else MoveDetailGlyph(detailGlyph,start);
        }
        void ReturnFromDeviceDetail() {
            var id=detailId;
            var start=detailGlyph==null || detailGlyph.IsDisposed?Rectangle.Empty:detailGlyph.RectangleToScreen(detailGlyph.ClientRectangle);
            bool summary=id!=null && summaryDetailId==id;
            int scroll=summaryDetailScroll;
            summaryDetailId=null;summaryDetailScroll=0;
            detailGlyph=null; detailId=null; PaintPage(false);
            Control glyph;
            if(summary) {
                SetContentScroll(scroll);
                if(deviceSummaryGlyphs.TryGetValue(id,out glyph))MoveSummaryGlyph(glyph,start);
            } else if(id!=null && deviceListIcons.TryGetValue(id,out glyph))MoveDetailGlyph(glyph,start);
        }
        void MoveSummaryGlyph(Control target,Rectangle screenOrigin) {
            if((testMode && !DetailMotionFixtureEnabled) || !Visible || target==null || target.IsDisposed || screenOrigin.IsEmpty ||
                (!DetailMotionFixtureEnabled && !SystemInformation.IsMenuAnimationEnabled) || SystemInformation.HighContrast) return;
            Rectangle destination=target.RectangleToScreen(target.ClientRectangle);
            Rectangle viewport=list.RectangleToScreen(list.ClientRectangle);
            if(!viewport.IntersectsWith(screenOrigin)||!viewport.IntersectsWith(destination))return;
            var host=target.Parent;
            var from=new Rectangle(body.PointToClient(screenOrigin.Location),screenOrigin.Size);
            var to=new Rectangle(body.PointToClient(destination.Location),destination.Size);
            var image=new Bitmap(target.Width,target.Height);
            target.DrawToBitmap(image,new Rectangle(Point.Empty,image.Size));
            var overlay=new SmoothPanel {BackColor=host.BackColor,TabStop=false,Enabled=false,AccessibleName="电量一览过渡图标"};
            // Move a constant-size, already-rendered glyph. No repeated size/layout/region reconstruction.
            int w=target.Width,h=target.Height;
            var a=new Point(from.X+(from.Width-w)/2,from.Y+(from.Height-h)/2);
            var b=to.Location;
            overlay.Size=new Size(w,h);overlay.Location=a;
            overlay.Paint+=delegate(object sender,PaintEventArgs e){e.Graphics.DrawImageUnscaled(image,0,0);};
            body.Controls.Add(overlay);overlay.BringToFront();target.Hide();
            RoundedControl(overlay,P(12));
            DockFramePump timer=null;
            var watch=Stopwatch.StartNew();bool finished=false;
            summaryMotionActive=true;
            EventHandler disposed=null;
            Action done=delegate {
                if(finished)return;finished=true;if(timer!=null)timer.Dispose();
                target.Disposed-=disposed;
                if(!target.IsDisposed && target.Parent==host) target.Show();
                overlay.Dispose();image.Dispose();summaryMotionActive=false;endSummaryMotion=null;
            };
            endSummaryMotion=done;disposed=delegate{done();};target.Disposed+=disposed;
            timer=new DockFramePump(this,delegate {
                if(target.IsDisposed || overlay.IsDisposed || !Visible || WindowState==FormWindowState.Minimized){done();return;}
                double t=Math.Min(1,watch.Elapsed.TotalMilliseconds/450);
                double ease=1-Math.Pow(1-t,3);
                overlay.Location=new Point(BlendInt(a.X,b.X,ease),BlendInt(a.Y,b.Y,ease));
                if(testMode && DetailMotionFixtureFrame!=null) DetailMotionFixtureFrame(overlay.Bounds,watch.Elapsed.TotalMilliseconds);
                if(t>=1)done();
            });
            if(testMode && DetailMotionFixtureFrame!=null) DetailMotionFixtureFrame(overlay.Bounds,0);
            timer.Start();
        }
        void MoveDetailGlyph(Control target,Rectangle screenOrigin) {
            if(testMode || !Visible || target==null || target.IsDisposed || screenOrigin.IsEmpty ||
                !SystemInformation.IsMenuAnimationEnabled || SystemInformation.HighContrast) return;
            var host=target.Parent;
            var landing=target.Bounds;
            var destination=target.RectangleToScreen(target.ClientRectangle);
            if(!list.RectangleToScreen(list.ClientRectangle).IntersectsWith(screenOrigin))return;
            // Float only the shared glyph above list cards, without reparenting the live card.
            Bitmap glyph=new Bitmap(Math.Max(1,target.Width),Math.Max(1,target.Height));
            target.DrawToBitmap(glyph,new Rectangle(0,0,glyph.Width,glyph.Height));
            var overlay=new SmoothPanel { BackColor=paper,TabStop=false,Enabled=false };
            overlay.Paint+=delegate(object sender,PaintEventArgs e) {
                e.Graphics.InterpolationMode=InterpolationMode.HighQualityBicubic;
                e.Graphics.DrawImage(glyph,overlay.ClientRectangle);
            };
            body.Controls.Add(overlay); overlay.BringToFront();target.Hide();
            var from=new Rectangle(body.PointToClient(screenOrigin.Location),screenOrigin.Size);
            var to=new Rectangle(body.PointToClient(destination.Location),destination.Size);
            var timer=new Timer {Interval=16};
            var watch=Stopwatch.StartNew();
            bool finished=false;
            Action done=delegate {
                if(finished)return;finished=true;
                timer.Stop();timer.Dispose();
                if(!target.IsDisposed && target.Parent==host) {target.Bounds=landing;target.Show();}
                overlay.Dispose();glyph.Dispose();
            };
            target.Disposed+=delegate {done();};
            timer.Tick+=delegate {
                if(target.IsDisposed || overlay.IsDisposed || !Visible || WindowState==FormWindowState.Minimized)
                    {done();return;}
                double t=Math.Min(1,watch.Elapsed.TotalMilliseconds/450);
                double ease=1-Math.Pow(1-t,3);
                overlay.SetBounds(BlendInt(from.X,to.X,ease),BlendInt(from.Y,to.Y,ease),
                    BlendInt(from.Width,to.Width,ease),BlendInt(from.Height,to.Height,ease));
                RoundedControl(overlay,P(12));
                if(t>=1)done();
            };
            overlay.Bounds=from;RoundedControl(overlay,P(12));timer.Start();
        }
        static int BlendInt(int a,int b,double t) {return a+(int)Math.Round((b-a)*t);}
    }
}
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;

namespace JiGe {
    internal sealed partial class ControlPanelWindow {
        ContentScrollRail contentRail;
        SmoothPanel contentClip;
        int ContentGutter() { return Math.Max(P(20),SystemInformation.VerticalScrollBarWidth+P(3)); }
        int ContentCardWidth() {return Math.Max(1,list.Width-ContentGutter());}
        int ContentExtent() {
            return list.Controls.Cast<Control>().Where(c=>c.Tag is int)
                .Select(c=>P((int)c.Tag)+c.Height).DefaultIfEmpty(0).Max();
        }
        int ContentMaximum(){return Math.Max(0,ContentExtent()-list.ClientSize.Height);}
        int ContentPosition(){return Math.Max(0,-list.AutoScrollPosition.Y);}
        void SetContentScroll(int value) {
            int target=Math.Max(0,Math.Min(ContentMaximum(),value));
            if(ContentPosition()!=target || list.AutoScrollPosition.X!=0)
                list.AutoScrollPosition=new Point(0,target);
            RefreshContentScroll();
        }
        void BuildContentScroll() {
            // Clip the OS scrollbar entirely outside the visible page; its native
            // scrolling engine remains active, but there is no overlapping HWND.
            contentClip=new SmoothPanel { AccessibleName="页面内容视口",TabStop=false };
            body.Controls.Add(contentClip);contentClip.Controls.Add(list);
            contentRail=new ContentScrollRail(this) {AccessibleName="页面滚动条",AccessibleRole=AccessibleRole.ScrollBar,TabStop=true};
            body.Controls.Add(contentRail);
            contentRail.BringToFront();
            list.Scroll+=delegate {RefreshContentScroll();};
            list.MouseWheel+=delegate {RefreshContentScroll();};
            list.Layout+=delegate {RefreshContentScroll();};
        }
        void ArrangeContentScroll() {
            // Width is always based on the fixed page boundary, never the
            // variable client width after a native scrollbar appears/disappears.
            int position=ContentPosition();
            foreach(Control card in list.Controls)
                if(card.Tag is int && card.Width!=ContentCardWidth())card.Width=ContentCardWidth();
            var extent=new Size(0,ContentExtent());
            if(list.AutoScrollMinSize!=extent)list.AutoScrollMinSize=extent;
            if(contentRail!=null) {
                int gutter=ContentGutter();
                contentRail.SetBounds(contentClip.Right,contentClip.Top,gutter,contentClip.Height);
                contentRail.BringToFront();
            }
            SetContentScroll(position);
        }
        void RefreshContentScroll() {
            if(contentRail==null||contentRail.IsDisposed)return;
            if(page==7&&themeCenterPage!=null&&themeCenterPage.Parent==list)
                themeCenterPage.SyncGallery(ContentPosition(),list.ClientSize.Height);
            contentRail.BackColor=paper;
            contentRail.Invalidate();
        }
        sealed class ContentScrollRail:Control {
            readonly ControlPanelWindow owner;
            bool dragging,hover;
            int grab;
            internal ContentScrollRail(ControlPanelWindow owner) {
                this.owner=owner;
                SetStyle(ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|
                    ControlStyles.UserPaint|ControlStyles.Selectable|ControlStyles.ResizeRedraw,true);
            }
            Rectangle Track() {
                return new Rectangle(Math.Max(0,(Width-owner.P(10))/2),owner.P(4),owner.P(10),Math.Max(1,Height-owner.P(8)));
            }
            internal Rectangle Thumb {
                get {
                    Rectangle track=Track();int max=owner.ContentMaximum();
                    if(max<=0)return Rectangle.Empty;
                    int height=Math.Max(owner.P(40),(int)Math.Round(track.Height*owner.list.ClientSize.Height/(double)Math.Max(1,owner.ContentExtent())));
                    height=Math.Min(track.Height,height);
                    int y=track.Top+(int)Math.Round((track.Height-height)*Math.Min(1,owner.ContentPosition()/(double)max));
                    return new Rectangle(track.Left,y,track.Width,height);
                }
            }
            protected override void OnPaint(PaintEventArgs e) {
                e.Graphics.Clear(owner.paper);e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;
                var thumb=Thumb;if(thumb.IsEmpty)return;
                Rectangle track=Track();
                using(var shape=Round(track,owner.P(5)))using(var fill=new SolidBrush(owner.dark?Color.FromArgb(33,40,48):Color.FromArgb(230,237,244)))e.Graphics.FillPath(fill,shape);
                Color edge=owner.dark?(hover||dragging?Color.FromArgb(141,166,184):Color.FromArgb(111,137,154)):(hover||dragging?Color.FromArgb(99,136,164):Color.FromArgb(134,163,188));
                using(var shape=Round(thumb,owner.P(5)))using(var fill=new LinearGradientBrush(thumb,Color.FromArgb(hover||dragging?230:170,edge),Color.FromArgb(hover||dragging?150:125,edge),0f)){
                    e.Graphics.FillPath(fill,shape);
                    if(hover||dragging)using(var gleam=new Pen(Color.FromArgb(owner.dark?80:135,Color.White),Math.Max(.65f,owner.scale*.7f)))e.Graphics.DrawPath(gleam,shape);
                }
                if(Focused)using(var pen=new Pen(owner.green,Math.Max(1,owner.scale)))using(var shape=Round(new Rectangle(thumb.X-1,thumb.Y,thumb.Width+2,thumb.Height),owner.P(6)))e.Graphics.DrawPath(pen,shape);
            }
            protected override void OnMouseEnter(EventArgs e){base.OnMouseEnter(e);hover=true;Invalidate();}
            protected override void OnMouseLeave(EventArgs e){base.OnMouseLeave(e);hover=false;Invalidate();}
            protected override void OnMouseDown(MouseEventArgs e) {
                base.OnMouseDown(e);if(e.Button!=MouseButtons.Left || Thumb.IsEmpty)return;
                Focus();
                Rectangle t=Thumb;
                if(!t.Contains(e.Location)) {
                    owner.SetContentScroll(owner.ContentPosition()+(e.Y<t.Top?-1:1)*Math.Max(1,owner.list.ClientSize.Height-owner.P(32)));
                    Invalidate();return;
                }
                grab=e.Y-t.Top;dragging=true;Capture=true;Invalidate();
            }
            protected override void OnMouseMove(MouseEventArgs e) {
                base.OnMouseMove(e);
                if(!dragging)return;
                var track=Track();var t=Thumb;int travel=track.Height-t.Height;
                if(travel<=0){owner.SetContentScroll(0);return;}
                int y=Math.Max(0,Math.Min(travel,e.Y-grab-track.Top));
                owner.SetContentScroll((int)Math.Round(y*owner.ContentMaximum()/(double)travel));
            }
            protected override void OnMouseUp(MouseEventArgs e){base.OnMouseUp(e);dragging=false;Capture=false;Invalidate();}
            protected override void OnMouseCaptureChanged(EventArgs e){base.OnMouseCaptureChanged(e);if(!Capture)dragging=false;Invalidate();}
            protected override void OnMouseWheel(MouseEventArgs e) {
                int lines=SystemInformation.MouseWheelScrollLines;
                int step=lines<0?owner.list.ClientSize.Height:owner.P(16)*Math.Max(1,lines);
                if(lines!=0)owner.SetContentScroll(owner.ContentPosition()-(int)Math.Round(e.Delta*step/120.0));
                Invalidate();
                var h=e as HandledMouseEventArgs;if(h!=null)h.Handled=true;
            }
            protected override bool IsInputKey(Keys keyData) {
                var key=keyData&Keys.KeyCode;
                return key==Keys.Up||key==Keys.Down||key==Keys.PageUp||key==Keys.PageDown||key==Keys.Home||key==Keys.End||base.IsInputKey(keyData);
            }
            protected override void OnKeyDown(KeyEventArgs e) {
                int pos=owner.ContentPosition(),page=Math.Max(1,owner.list.ClientSize.Height-owner.P(32));
                switch(e.KeyCode) {
                    case Keys.Up:pos-=owner.P(32);break;case Keys.Down:pos+=owner.P(32);break;
                    case Keys.PageUp:pos-=page;break;case Keys.PageDown:pos+=page;break;
                    case Keys.Home:pos=0;break;case Keys.End:pos=owner.ContentMaximum();break;
                    default:base.OnKeyDown(e);return;
                }
                owner.SetContentScroll(pos);e.Handled=true; e.SuppressKeyPress=true;
            }
            protected override void OnGotFocus(EventArgs e){base.OnGotFocus(e);Invalidate();}
            protected override void OnLostFocus(EventArgs e){base.OnLostFocus(e);Invalidate();}
        }
    }
}
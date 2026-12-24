using System;
using System.Collections.Generic;
using System.Linq;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace JiGe {
    internal sealed partial class ControlPanelWindow {
        static void DrawCheck(Graphics g, Color color, Point at, int size) {
            g.SmoothingMode=SmoothingMode.AntiAlias;
            using(var pen=new Pen(color,Math.Max(1.5f,size/8f))) {
                pen.StartCap=pen.EndCap=LineCap.Round; pen.LineJoin=LineJoin.Round;
                g.DrawLines(pen,new[]{new PointF(at.X,at.Y+size*.51f),new PointF(at.X+size*.34f,at.Y+size*.82f),
                    new PointF(at.X+size,at.Y+size*.14f)});
            }
        }

        ContextMenuStrip PanelMenu() {
            var menu=new ContextMenuStrip {
                BackColor=surface,ForeColor=ink,ShowImageMargin=false,ShowCheckMargin=false,Padding=new Padding(P(4)),
                Renderer=new PanelMenuRenderer(surface,border,mint)
            };
            menu.SizeChanged+=delegate { RoundedControl(menu,P(12)); };
            menu.Opened+=delegate { RoundedControl(menu,P(14)); };
            if(AppleMotionAllowed)AttachPopupMotion(menu);
            return menu;
        }

        internal static ContextMenuStrip CreateUtilityPopup(Color fill,Color border,Color selected,float dpiScale){
            int corner=Math.Max(6,(int)Math.Round(14*dpiScale));
            var menu=new ContextMenuStrip{BackColor=fill,ForeColor=SystemColors.ControlText,ShowImageMargin=false,ShowCheckMargin=false,Padding=new Padding(Math.Max(2,(int)Math.Round(4*dpiScale))),Renderer=new PanelMenuRenderer(fill,border,selected)};
            menu.SizeChanged+=delegate{if(!menu.IsDisposed)RoundedControl(menu,corner);};
            menu.Opened+=delegate{if(!menu.IsDisposed)RoundedControl(menu,corner);};
            if(SystemInformation.IsMenuAnimationEnabled&&!SystemInformation.HighContrast)AttachPopupMotion(menu,dpiScale);
            return menu;
        }
        // Short native popup reveal: visible and interactive immediately. Move only a
        // few physical-scaled pixels; settle at once before input, never delay close.
        void AttachPopupMotion(ContextMenuStrip menu) { AttachPopupMotion(menu,scale); }
        internal static void AttachPopupMotion(ContextMenuStrip menu,float dpiScale) {
            var frames=new Timer{Interval=15};
            var clock=System.Diagnostics.Stopwatch.StartNew();
            Point target=Point.Empty;int rise=0;bool moving=false;
            Action settle=delegate{
                frames.Stop();
                if(moving&&!menu.IsDisposed&&menu.Visible){menu.Location=target;menu.Opacity=1;}
                moving=false;
            };
            menu.Opening+=delegate{menu.Opacity=.70;clock.Restart();frames.Start();};
            menu.Opened+=delegate{
                target=menu.Location;var source=menu.SourceControl;
                bool above=source!=null&&target.Y<source.PointToScreen(Point.Empty).Y;
                int shifted=Math.Max(1,(int)Math.Round(4*dpiScale));rise=above?shifted:-shifted;moving=true;
                menu.Location=new Point(target.X,target.Y+rise);
                clock.Restart();frames.Start();
            };
            frames.Tick+=delegate{
                if(menu.IsDisposed){frames.Stop();moving=false;return;}
                double t=Math.Min(1,clock.Elapsed.TotalMilliseconds/125.0),q=1-Math.Pow(1-t,3);
                if(moving&&menu.Visible)menu.Location=new Point(target.X,target.Y+(int)Math.Round(rise*(1-q)));
                menu.Opacity=.70+.30*q;
                if(t>=1)settle();
            };
            menu.MouseDown+=delegate{settle();};menu.MouseWheel+=delegate{settle();};
            menu.KeyDown+=delegate{settle();};menu.ItemClicked+=delegate{settle();};
            
            menu.Closed+=delegate{frames.Stop();moving=false;if(!menu.IsDisposed)menu.Opacity=1;};
            menu.Disposed+=delegate{frames.Dispose();};
        }
        // Closed is raised inside the WinForms item-click and visibility callbacks.
        // Release native menu handles only on a later UI message, even if the page is removed.
        static void DisposePanelMenuLater(ContextMenuStrip menu) {
            new WindowsFormsSynchronizationContext().Post(delegate {
                if(!menu.IsDisposed) menu.Dispose();
            },null);
        }

        sealed class PanelMenuRenderer : ToolStripProfessionalRenderer {
            readonly Color fill,stroke,selected;
            internal PanelMenuRenderer(Color fill,Color stroke,Color selected) {
                this.fill=fill;this.stroke=stroke;this.selected=selected;
                RoundedEdges=false;
            }
            protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e) {
                var r=e.ToolStrip.ClientRectangle;if(r.Width<2||r.Height<2)return;using(var source=new Bitmap(r.Width,r.Height)){using(var sg=Graphics.FromImage(source))using(var tint=new LinearGradientBrush(r,Blend(fill,Color.White,.13f),Blend(fill,stroke,.16f),112f))sg.FillRectangle(tint,r);bool hasNative=e.ToolStrip.Items.OfType<ToolStripControlHost>().Any();if(!hasNative){e.Graphics.DrawImage(source,r);using(var lens=GlassLens.Render(source,r.Width,r.Height,14,1,true,new PointF(.3f,-.5f),.38f,PointF.Empty,blurStrength:0))if(lens!=null)e.Graphics.DrawImage(lens,r);using(var wash=new SolidBrush(Color.FromArgb(115,fill)))e.Graphics.FillRectangle(wash,r);}else using(var wash=new SolidBrush(fill))e.Graphics.FillRectangle(wash,r); }
            }
            protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e) {
                e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;
                var r=new Rectangle(1,1,Math.Max(1,e.ToolStrip.Width-3),Math.Max(1,e.ToolStrip.Height-3));using(var rim=new LinearGradientBrush(r,Color.FromArgb(245,Color.White),Color.FromArgb(220,stroke),115f))using(var p=new Pen(rim,1.5f))using(var shape=Round(r,14))e.Graphics.DrawPath(p,shape);r.Inflate(-2,-2);if(r.Width>4&&r.Height>4)using(var lip=Round(r,12))using(var p=new Pen(Color.FromArgb(110,Color.White),.7f))e.Graphics.DrawPath(p,lip);
            }
            protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e) {
                var option=e.Item as ToolStripMenuItem;
                if(!e.Item.Selected && (option==null || !option.Checked)) return;
                var b=new Rectangle(1,1,Math.Max(1,e.Item.Width-2),Math.Max(1,e.Item.Height-2));
                e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;
                using(var color=new SolidBrush(selected)) using(var shape=Round(b,8)) e.Graphics.FillPath(color,shape);
            }
            protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e) {}
        }

        // Rounded field borders must be fully inside the native client rect at
        // all DPI scales. 1px-at-100% outlines and a native child covering the
        // anti-aliased perimeter were especially faint/clipped at fractional DPI.
        Rectangle FieldBounds(int width,int height) {
            int inset=Math.Max(2,P(2));
            return new Rectangle(inset,inset,Math.Max(1,width-2*inset-1),Math.Max(1,height-2*inset-1));
        }
        float FieldStroke { get {return Math.Max(1.45f,scale*1.25f);} }
        Color FieldBorder {get{return dark?Color.FromArgb(105,133,130):Color.FromArgb(173,194,190);}}
        internal class PanelButton : Button {
            protected readonly ControlPanelWindow PanelOwner;
            internal Action<Graphics> ExtraPaint;
            bool hover, pressed; float hoverAmount, pressAmount, pressVelocity; PointF contact;
            readonly Timer response=new Timer{Interval=16};
            internal PanelButton(ControlPanelWindow owner) {
                PanelOwner=owner; SetStyle(ControlStyles.OptimizedDoubleBuffer|ControlStyles.AllPaintingInWmPaint,true);
                response.Tick+=delegate {float to=hover&&Enabled?1:0,p=pressed&&Enabled?1:0;hoverAmount+=(to-hoverAmount)*.24f;pressVelocity=(pressVelocity+(p-pressAmount)*.27f)*.68f;pressAmount=Math.Max(0,Math.Min(1.12f,pressAmount+pressVelocity));if(Math.Abs(to-hoverAmount)<.014f&&Math.Abs(p-pressAmount)<.014f&&Math.Abs(pressVelocity)<.008f){hoverAmount=to;pressAmount=p;pressVelocity=0;response.Stop();}Invalidate();};
            }
            void Wake(){if(!PanelOwner.AppleMotionAllowed){hoverAmount=hover?1:0;pressAmount=pressed?1:0;Invalidate();return;}response.Start();Invalidate();}
            internal void PreviewPointer(bool over,bool down,PointF at){hover=over;pressed=down;contact=at;Wake();} protected override void OnMouseEnter(EventArgs e) { hover=true; Wake(); base.OnMouseEnter(e); }
            protected override void OnMouseMove(MouseEventArgs e) { contact=new PointF(e.X*2f/Math.Max(1,Width)-1,e.Y*2f/Math.Max(1,Height)-1);if(hover)Invalidate();base.OnMouseMove(e); }
            protected override void OnMouseLeave(EventArgs e) { hover=pressed=false; Wake(); base.OnMouseLeave(e); }
            protected override void OnMouseDown(MouseEventArgs e) { pressed=true;Wake();base.OnMouseDown(e); }
            protected override void OnMouseUp(MouseEventArgs e) { pressed=false;Wake();base.OnMouseUp(e); }
            protected override void Dispose(bool disposing){if(disposing)response.Dispose();base.Dispose(disposing);}
            protected override void OnPaint(PaintEventArgs e) {
                var g=e.Graphics;
                g.Clear(Parent==null?BackColor:Parent.BackColor);
                PanelOwner.PaintGlassChildBase(g,this);
                g.SmoothingMode=SmoothingMode.AntiAlias;
                bool field=this is PanelChoice;
                var bounds=field?PanelOwner.FieldBounds(Width,Height):new Rectangle(2,2,Math.Max(1,Width-5),Math.Max(1,Height-5));
                int nav=Array.IndexOf(PanelOwner.navigation,this);bool onRail=Parent==PanelOwner.rail;bool functional=onRail||Parent==PanelOwner.header;
                bool selected=nav>=0?nav==(PanelOwner.page==1?0:PanelOwner.page):onRail&&Tag is bool&&(bool)Tag;
                if(functional&&!SystemInformation.HighContrast){if(!onRail||nav<0||(!selected&&((hoverAmount>.015f&&!PanelOwner.NavigationPointerActive)||Focused||pressAmount>.015f)))PanelOwner.PaintFunctionalPill(g,this,bounds,selected,this==PanelOwner.primary&&Enabled,hoverAmount,pressAmount,contact);}
                else if(!SystemInformation.HighContrast&&ExtraPaint==null&&FlatAppearance.BorderSize>0)PanelOwner.PaintFunctionalPill(g,this,bounds,field?false:Tag is bool&&(bool)Tag,false,hoverAmount,pressAmount,contact);
                else {
                var fill=Enabled && pressed?FlatAppearance.MouseDownBackColor:Blend(BackColor,Enabled?FlatAppearance.MouseOverBackColor:BackColor,hoverAmount*.8f);
                using(var shape=Round(bounds,PanelOwner.P(field?13:14))) {
                    using(var brush=new SolidBrush(fill))g.FillPath(brush,shape);
                    // Reading cards remain matte. Interactive controls alone
                    // receive a quiet, single rim highlight with no thick glare.
                    bool rim=FlatAppearance.BorderSize>0 || Focused && ShowFocusCues;
                    if(rim) {
                        Color sheen=PanelOwner.dark?Color.FromArgb(17,202,222,238):Color.FromArgb(68,255,255,255);
                        using(var brush=new LinearGradientBrush(bounds,sheen,Color.FromArgb(0,fill),LinearGradientMode.Vertical))g.FillPath(brush,shape);
                        using(var pen=new Pen(Focused && ShowFocusCues?PanelOwner.green:field?PanelOwner.FieldBorder:FlatAppearance.BorderColor,field?PanelOwner.FieldStroke:Math.Max(1,PanelOwner.scale)))
                            g.DrawPath(pen,shape);
                    }
                }
                }
                var rect=new Rectangle(Padding.Left,Padding.Top,Math.Max(1,Width-Padding.Horizontal),Math.Max(1,Height-Padding.Vertical));
                TextFormatFlags alignment=TextAlign==ContentAlignment.MiddleLeft?TextFormatFlags.Left:TextFormatFlags.HorizontalCenter;
                TextRenderer.DrawText(g,Text,Font,rect,Enabled?ForeColor:PanelOwner.muted,
                    alignment|TextFormatFlags.VerticalCenter|TextFormatFlags.NoPrefix|TextFormatFlags.EndEllipsis);
                if(ExtraPaint!=null)ExtraPaint(g);
            }
        }
        internal sealed class PanelChoice : PanelButton {
            readonly ControlPanelWindow owner;
            ContextMenuStrip popup;
            DateTime skipAnchorClickUntil;
            readonly Action<int> onChange;
            int selected=-1;
            internal readonly List<string> Items=new List<string>();
            internal string FieldName;
            internal int SelectedIndex {
                get { return selected; }
                set { Select(value,true); }
            }
            internal PanelChoice(ControlPanelWindow owner,string[] labels,int index,Action<int> change) : base(owner) {
                this.owner=owner; onChange=change;
                FlatStyle=FlatStyle.Flat; Cursor=Cursors.Hand; Font=owner.small; UseMnemonic=false;
                TextAlign=ContentAlignment.MiddleLeft;
                Padding=new Padding(owner.P(9),0,owner.P(27),0);
                owner.StyleButton(this,false,false);
                
                ReplaceChoices(labels,index);
            }
            internal void ReplaceChoices(string[] labels,int index) {
                Items.Clear(); Items.AddRange(labels); Select(index,false);
            }
            void Select(int value,bool notify) {
                if(value<0||value>=Items.Count) value=Items.Count==0?-1:0;
                bool changed=selected!=value;
                selected=value;
                Text=value<0?"":Items[value];
                AccessibleName=String.IsNullOrEmpty(FieldName)?Text:FieldName;
                AccessibleDescription="下拉选项。按 Enter 打开，或用方向键选择。";
                Invalidate();
                if(notify && changed && value>=0) onChange(value);
            }
            internal ContextMenuStrip BuildMenu() {
                var menu=owner.PanelMenu();
                int width=Math.Max(Width-owner.P(10),owner.P(151));
                foreach(var label in Items) width=Math.Max(width,TextRenderer.MeasureText(label,Font).Width+owner.P(42));
                for(int i=0;i<Items.Count;i++) {
                    int index=i;
                    var entry=new ToolStripMenuItem(Items[i]) {
                        Checked=i==selected,AutoSize=false,Size=new Size(width,owner.P(31)),Font=Font,
                        ForeColor=i==selected?owner.green:owner.ink,Padding=new Padding(owner.P(6),0,owner.P(26),0)
                    };
                    entry.Paint+=delegate(object sender,PaintEventArgs e) {
                        if(entry.Checked) DrawCheck(e.Graphics,owner.green,new Point(entry.Width-owner.P(22),(entry.Height-owner.P(13))/2),owner.P(13));
                    };
                    entry.Click+=delegate { SelectedIndex=index; };
                    menu.Items.Add(entry);
                }
                return menu;
            }
            protected override void OnClick(EventArgs e) {
                base.OnClick(e);
                if(popup!=null && popup.Visible) {
                    popup.Close(ToolStripDropDownCloseReason.CloseCalled);
                    return;
                }
                // WinForms can close the dropdown on mouse-down and still
                // deliver a button Click on mouse-up for the same gesture.
                bool skip=DateTime.UtcNow<=skipAnchorClickUntil;
                skipAnchorClickUntil=DateTime.MinValue;
                if(!Enabled || skip || Items.Count==0) return;
                var menu=BuildMenu(); popup=menu;
                menu.Closed+=delegate(object sender,ToolStripDropDownClosedEventArgs args) {
                    if(args.CloseReason==ToolStripDropDownCloseReason.AppClicked && !IsDisposed &&
                        RectangleToScreen(ClientRectangle).Contains(Cursor.Position))
                        skipAnchorClickUntil=DateTime.UtcNow.AddMilliseconds(SystemInformation.DoubleClickTime);
                    if(popup==menu) popup=null;
                    DisposePanelMenuLater(menu);
                    if(!IsDisposed && !Disposing) Invalidate();
                };
                menu.Show(this,new Point(0,Height+owner.P(3)));
                Invalidate();
            }
            protected override bool IsInputKey(Keys keyData) {
                return (keyData&Keys.KeyCode)==Keys.Up || (keyData&Keys.KeyCode)==Keys.Down || base.IsInputKey(keyData);
            }
            protected override void OnKeyDown(KeyEventArgs e) {
                if(!Enabled)return;
                if(e.KeyCode==Keys.Up || e.KeyCode==Keys.Down) {
                    if(e.Alt) OnClick(EventArgs.Empty);
                    else SelectedIndex=Math.Max(0,Math.Min(Items.Count-1,selected+(e.KeyCode==Keys.Up?-1:1)));
                    e.Handled=e.SuppressKeyPress=true;
                }
                base.OnKeyDown(e);
            }
            protected override void OnPaint(PaintEventArgs e) {
                base.OnPaint(e);
                e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;
                int y=Height/2, x=Width-owner.P(15), sz=owner.P(4);
                using(var pen=new Pen(owner.muted,1.2f)) {
                    pen.StartCap=pen.EndCap=LineCap.Round;
                    int sign=popup==null?1:-1;
                    e.Graphics.DrawLines(pen,new[]{new Point(x-sz,y-sign*2),new Point(x,y+sign*2),new Point(x+sz,y-sign*2)});
                }
            }
            protected override void Dispose(bool disposing) {
                if(disposing && popup!=null) {
                    var old=popup; popup=null;
                    if(old.Visible) old.Close();
                    else DisposePanelMenuLater(old);
                }
                base.Dispose(disposing);
            }
        }

        // Commit the native hit row at button-down, before dropdown focus
        // or dismissal callbacks can race a managed ListBox mouse-up.
        internal sealed class NumericValueList : ListBox {
            internal Action<int> CommitRow;internal Action ScrollChanged;
            protected override void WndProc(ref Message msg) {
                if(msg.Msg==0x0201 && CommitRow!=null) {
                    long xy=msg.LParam.ToInt64();
                    var pt=new Point(unchecked((short)(xy&0xFFFF)),unchecked((short)((xy>>16)&0xFFFF)));
                    int row=IndexFromPoint(pt);
                    if(row>=0 && row<Items.Count && ClientRectangle.Contains(pt) && GetItemRectangle(row).Contains(pt)) {
                        int chosen=(int)Items[row];
                        CommitRow(chosen);return;
                    }
                }
                base.WndProc(ref msg);if(ScrollChanged!=null&&(msg.Msg==0x115||msg.Msg==0x20a||msg.Msg==0x100))ScrollChanged();
            }
        }
        // A native EDIT has an opaque client background. Its semantic palette
        // must be synchronized by role, not guessed from RGB equality: light
        // glass face and ordinary surface can be exactly the same RGB value.
        internal sealed class OpticalEdit : TextBox {
            readonly ControlPanelWindow owner;
            internal OpticalEdit(ControlPanelWindow owner){this.owner=owner;SyncPalette();}
            internal void SyncPalette(){
                if(IsDisposed||Disposing||owner==null)return;
                Color face=owner.FieldFace,foreground=owner.ink;
                if(BackColor.ToArgb()!=face.ToArgb())BackColor=face;
                if(ForeColor.ToArgb()!=foreground.ToArgb())ForeColor=foreground;
                Invalidate();
                if(Parent!=null&&!Parent.IsDisposed)Parent.Invalidate();
            }
            protected override void OnHandleCreated(EventArgs e){base.OnHandleCreated(e);SyncPalette();}
        }
        internal sealed class PanelNumber : Panel, IMessageFilter {
            readonly ControlPanelWindow owner;
            readonly OpticalEdit input;
            readonly int min,max;
            readonly Action<int> changed;
            int value,increment=1;
            bool committing, selecting;
            ContextMenuStrip popup;
            DateTime skipAnchorClickUntil;
            internal int Increment {get{return increment;}set{increment=Math.Max(1,value);}}
            internal int Value {get{return value;}set{SetValue(value,false);}}
            internal PanelNumber(ControlPanelWindow owner,int initial,int min,int max,Action<int> changed) {
                this.owner=owner;this.min=min;this.max=max;this.changed=changed;
                BackColor=owner.surface;ForeColor=owner.ink;Font=owner.small;TabStop=false;
                SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer,true);
                input=new OpticalEdit(owner) {AutoSize=false,BorderStyle=BorderStyle.None,Font=owner.small,
                    AccessibleName="数值输入",AccessibleDescription="输入数值，回车或点击空白处保存；右侧箭头展开可选数值。"};
                Controls.Add(input);SetValue(initial,false);
                input.Enter+=delegate{Invalidate();};
                input.Leave+=delegate{CommitInput();Invalidate();};
                input.KeyDown+=delegate(object sender,KeyEventArgs args) {
                    if(args.KeyCode==Keys.Enter){CommitInput();args.Handled=args.SuppressKeyPress=true;}
                    if(args.KeyCode==Keys.Down && args.Alt){ShowValues();args.Handled=args.SuppressKeyPress=true;}
                    if(args.KeyCode==Keys.Escape){input.Text=value.ToString();args.Handled=args.SuppressKeyPress=true;}
                };
                Application.AddMessageFilter(this);
            }
            void SetValue(int next,bool notify) {
                next=Math.Min(max,Math.Max(min,next));bool different=next!=value;
                value=next;input.Text=value.ToString();
                if(notify && different && changed!=null)changed(value);
            }
            internal void CommitInput() {
                if(committing||selecting||IsDisposed||Disposing)return;
                committing=true;
                try {
                    int n;if(Int32.TryParse(input.Text.Trim(),out n)){
                        n=Math.Min(max,Math.Max(min,n));
                        if(increment>1 && n!=max)n=min+(n-min)/increment*increment;
                        SetValue(n,true);
                    } else input.Text=value.ToString();
                } finally {committing=false;}
            }
            public bool PreFilterMessage(ref Message msg) {
                if((msg.Msg==0x201 || msg.Msg==0x204 || msg.Msg==0x207 || msg.Msg==0xA1) &&
                    !IsDisposed && !Disposing && input.Text!=value.ToString() && !selecting) {
                    var target=Control.FromChildHandle(msg.HWnd);
                    // Use the real native recipient, not a Cursor.Position sample.
                    if(target!=this && (target==null || !Contains(target)))CommitInput();
                }
                return false;
            }
            protected override void OnResize(EventArgs e) {
                base.OnResize(e);
                if(input!=null) {
                    // Keep opaque native edit completely inside the straight
                    // portion of the rounded field, with breathing room for
                    // both the top/bottom stroke and the right-hand chevron.
                    int h=Math.Max(1,Math.Min(input.PreferredHeight,Height-owner.P(11)));
                    input.SetBounds(owner.P(14),(Height-h)/2,Math.Max(1,Width-owner.P(39)),h);
                }
                Invalidate();
            }
            protected override void OnLeave(EventArgs e){CommitInput();base.OnLeave(e);}
            protected override void OnMouseDown(MouseEventArgs e) {
                base.OnMouseDown(e);
                if(e.Button==MouseButtons.Left){
                    if(e.X>=Width-owner.P(22))ShowValues();
                    else input.Focus();
                }
            }
            protected override void OnPaint(PaintEventArgs e) {
                var g=e.Graphics;g.Clear(Parent==null?BackColor:Parent.BackColor);g.SmoothingMode=SmoothingMode.AntiAlias;
                var bounds=owner.FieldBounds(Width,Height);
                if(!SystemInformation.HighContrast) owner.PaintFunctionalPill(g,this,bounds,false,false,ContainsFocus?.70f:0,0,PointF.Empty);else using(var path=Round(bounds,owner.P(9))) {
                    using(var b=new SolidBrush(BackColor))g.FillPath(b,path);
                    using(var p=new Pen(ContainsFocus?owner.green:owner.FieldBorder,owner.FieldStroke))g.DrawPath(p,path);
                }
                int x=Width-owner.P(13),y=Height/2,sz=owner.P(4);
                using(var pen=new Pen(owner.muted,1.4f)) {
                    pen.StartCap=pen.EndCap=LineCap.Round;
                    int sign=popup==null?1:-1;
                    g.DrawLines(pen,new[]{new Point(x-sz,y-sign*2),new Point(x,y+sign*2),new Point(x+sz,y-sign*2)});
                }
            }
            internal void RestyleNumberPopup(){
                if(popup!=null&&!popup.IsDisposed&&popup.Visible)popup.Close(ToolStripDropDownCloseReason.CloseCalled);
            }
            void ShowValues() {
                if(popup!=null && popup.Visible){popup.Close();return;}
                if(DateTime.UtcNow<=skipAnchorClickUntil){skipAnchorClickUntil=DateTime.MinValue;return;}
                CommitInput();if(IsDisposed)return;var menu=PrepareNumberMenu();var list=menu.Items.OfType<ToolStripControlHost>().SelectMany(h=>NumericChildren(h.Control)).OfType<NumericValueList>().First();menu.Show(this,new Point(0,Height+owner.P(3)));if(!owner.testMode)list.Focus();Invalidate();
            }
            static IEnumerable<Control> NumericChildren(Control root){yield return root;foreach(Control c in root.Controls)foreach(var n in NumericChildren(c))yield return n;}
            internal ContextMenuStrip PrepareNumberMenu(){
                var list=new NumericValueList {BorderStyle=BorderStyle.None,BackColor=owner.FieldFace,ForeColor=owner.ink,
                    Font=owner.small,DrawMode=DrawMode.OwnerDrawFixed,ItemHeight=owner.P(29),IntegralHeight=false,AccessibleName="可选数值"};
                int selected=0;
                for(int n=min;n<=max;n+=increment){if(n<=value)selected=list.Items.Count;list.Items.Add(n);}
                if((max-min)%increment!=0)list.Items.Add(max);
                if(value==max)selected=list.Items.Count-1;
                list.SelectedIndex=selected;
                list.Size=new Size(Math.Max(Width,owner.P(102)),Math.Min(list.Items.Count,8)*list.ItemHeight);
                list.TopIndex=Math.Max(0,selected-3);
                list.DrawItem+=delegate(object sender,DrawItemEventArgs args) {
                    if(args.Index<0)return;
                    var g=args.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;
                    using(var b=new SolidBrush(owner.FieldFace))g.FillRectangle(b,args.Bounds);
                    bool active=(args.State&DrawItemState.Selected)!=0;
                    if(active)owner.PaintInputMaterial(g,new Rectangle(args.Bounds.X+2,args.Bounds.Y+1,Math.Max(1,args.Bounds.Width-4),Math.Max(1,args.Bounds.Height-2)),owner.mint,.30f,false);
                    TextRenderer.DrawText(g,list.Items[args.Index].ToString(),Font,new Rectangle(args.Bounds.X+owner.P(14),args.Bounds.Y,args.Bounds.Width-owner.P(29),args.Bounds.Height),
                        active?owner.green:owner.ink,TextFormatFlags.VerticalCenter|TextFormatFlags.Left);
                    if((int)list.Items[args.Index]==value)DrawCheck(g,owner.green,new Point(args.Bounds.Right-owner.P(20),args.Bounds.Y+owner.P(8)),owner.P(12));
                };
                var menu=owner.PanelMenu();menu.Renderer=new PanelMenuRenderer(owner.FieldFace,owner.border,owner.mint);menu.BackColor=owner.FieldFace;popup=menu;
                Control hostContent=list; if(list.Items.Count>8){var size=list.Size;var wrap=new SmoothPanel{Size=size,BackColor=owner.FieldFace};int gutter=Math.Max(owner.P(16),SystemInformation.VerticalScrollBarWidth);var clip=new SmoothPanel{BackColor=owner.FieldFace,Bounds=new Rectangle(0,0,Math.Max(1,size.Width-gutter),size.Height)};wrap.Controls.Add(clip);clip.Controls.Add(list);list.Bounds=new Rectangle(0,0,clip.Width+SystemInformation.VerticalScrollBarWidth,size.Height);var scrollbar=new DirectoryRail(owner,list){Bounds=new Rectangle(clip.Right,0,gutter,size.Height),AccessibleName="数值列表圆角滚动条"};wrap.Controls.Add(scrollbar);list.ScrollChanged=()=>scrollbar.Invalidate();hostContent=wrap;}var host=new ToolStripControlHost(hostContent){AutoSize=false,Size=hostContent.Size,Margin=Padding.Empty,Padding=Padding.Empty};
                menu.Items.Add(host);
                Action<int> pick=chosen=>{
                    if(IsDisposed||Disposing||selecting)return;
                    selecting=true;
                    try {
                        SetValue(chosen,true);
                        if(!menu.IsDisposed && menu.Visible)menu.Close(ToolStripDropDownCloseReason.ItemClicked);
                    } finally {selecting=false;}
                };
                list.CommitRow=pick;
                list.KeyDown+=delegate(object sender,KeyEventArgs e){
                    if(e.KeyCode==Keys.Enter){e.Handled=e.SuppressKeyPress=true;if(list.SelectedIndex>=0)pick((int)list.SelectedItem);}
                    else if(e.KeyCode==Keys.Escape){e.Handled=true;menu.Close();}
                };
                menu.Closed+=delegate(object sender,ToolStripDropDownClosedEventArgs e){
                    if(e.CloseReason==ToolStripDropDownCloseReason.AppClicked&&!IsDisposed&&RectangleToScreen(ClientRectangle).Contains(Cursor.Position))
                        skipAnchorClickUntil=DateTime.UtcNow.AddMilliseconds(SystemInformation.DoubleClickTime);
                    if(popup==menu)popup=null;DisposePanelMenuLater(menu);if(!IsDisposed)Invalidate();
                };
                return menu;
            }
            internal void EndPreparedNumberMenu(ContextMenuStrip menu){if(popup==menu)popup=null;if(menu!=null&&!menu.IsDisposed){if(menu.Visible)menu.Close();else menu.Dispose();}Invalidate();}
            protected override void Dispose(bool disposing) {
                if(disposing){Application.RemoveMessageFilter(this);if(popup!=null){var old=popup;popup=null;old.Close();}}
                base.Dispose(disposing);
            }
        }
        sealed class PanelSwitch : CheckBox {
            readonly ControlPanelWindow owner;
            readonly Timer travelTimer=new Timer{Interval=16};float travel;bool initialized;float velocity,pressure,travelSpeed,pressSpeed;bool pressing;
            internal PanelSwitch(ControlPanelWindow owner) {
                this.owner=owner;Cursor=Cursors.Hand;UseMnemonic=false;AutoEllipsis=true;
                SetStyle(ControlStyles.OptimizedDoubleBuffer|ControlStyles.AllPaintingInWmPaint|ControlStyles.UserPaint,true);
                travelTimer.Tick+=delegate{float target=Checked?1:0,pt=pressing?1:0;travelSpeed=(travelSpeed+(target-travel)*.24f)*.68f;travel=Math.Max(-.035f,Math.Min(1.035f,travel+travelSpeed));velocity=Math.Min(1,Math.Abs(travelSpeed)*5);pressSpeed=(pressSpeed+(pt-pressure)*.27f)*.65f;pressure=Math.Max(0,Math.Min(1.05f,pressure+pressSpeed));if(Math.Abs(target-travel)<.01f&&Math.Abs(travelSpeed)<.012f){travel=target;travelSpeed=velocity=0;}if(Math.Abs(pt-pressure)<.015f&&Math.Abs(pressSpeed)<.012f){pressure=pt;pressSpeed=0;}if(travel==target&&pressure==pt)travelTimer.Stop();Invalidate();};
            }
            protected override void OnPaint(PaintEventArgs e) {
                var g=e.Graphics; g.Clear(Parent==null?BackColor:Parent.BackColor); g.SmoothingMode=SmoothingMode.AntiAlias;
                int captionWidth=TextRenderer.MeasureText(Text,Font,Size.Empty,TextFormatFlags.NoPadding|TextFormatFlags.SingleLine).Width;int available=Width-captionWidth-owner.P(9);int w=available>=owner.P(42)?owner.P(42):owner.P(40),h=Math.Min(owner.P(22),Math.Max(1,Height-owner.P(3))),margin=owner.P(4);
                if(!initialized){travel=Checked?1:0;initialized=true;}
                var track=new Rectangle(Math.Max(0,Width-w-margin),(Height-h)/2,w,h);
                bool compact=available<owner.P(40);
                if(compact) track=new Rectangle(1,(Height-owner.P(16))/2,owner.P(16),owner.P(16));
                var caption=compact?new Rectangle(track.Right+owner.P(5),0,Math.Max(1,Width-track.Right-owner.P(5)),Height):
                    new Rectangle(0,0,Math.Max(1,track.Left-owner.P(6)),Height);
                Color disabled=owner.muted;
                TextRenderer.DrawText(g,Text,Font,caption,Enabled?ForeColor:disabled,
                    TextFormatFlags.Left|TextFormatFlags.VerticalCenter|TextFormatFlags.NoPrefix|TextFormatFlags.EndEllipsis);
                if(compact){
                    float q=Math.Max(0,Math.Min(1,travel)),lift=Math.Min(1,Math.Max(pressure,velocity));
                    var optical=new RectangleF(track.X+.6f*lift,track.Y+.6f*lift,Math.Max(1,track.Width-1.2f*lift),Math.Max(1,track.Height-1.2f*lift));
                    using(var shape=Round(Rectangle.Round(optical),owner.P(4)))
                    using(var fill=new LinearGradientBrush(optical,Blend(Blend(owner.border,owner.green,q),Color.White,.12f),Blend(Blend(owner.border,owner.green,q),Color.Black,.04f),90f)){
                        g.FillPath(fill,shape);using(var rim=new Pen(Color.FromArgb(90,Color.White),Math.Max(.6f,owner.scale*.7f)))g.DrawPath(rim,shape);
                    }
                    // The compact tick reveals along its path as the selection settles.
                    if(q>.01f){
                        float x=track.X+owner.P(3),y=track.Y+owner.P(4);
                        PointF a=new PointF(x,y+owner.P(3)),b=new PointF(x+owner.P(3),y+owner.P(6)),c=new PointF(x+owner.P(9),y);
                        float t=q*1.0f;using(var pen=new Pen(Color.FromArgb((int)Math.Min(255,255*q),Color.White),Math.Max(1.3f,owner.scale*1.65f))){
                            pen.StartCap=pen.EndCap=LineCap.Round;pen.LineJoin=LineJoin.Round;
                            if(t<=.4f)g.DrawLine(pen,a,new PointF(a.X+(b.X-a.X)*t/.4f,a.Y+(b.Y-a.Y)*t/.4f));
                            else {float v=(t-.4f)/.6f;g.DrawLines(pen,new[]{a,b,new PointF(b.X+(c.X-b.X)*v,b.Y+(c.Y-b.Y)*v)});}
                        }
                    }
                }else{
                    // Same regular transparent knob as the accepted mini controls:
                    // on press/travel, magnify and refract the actual track pixels.
                    float q=Math.Max(0,Math.Min(1,travel)),lift=Math.Min(1,Math.Max(pressure,velocity));
                    Color railColor=owner.dark?Color.FromArgb(83,100,108):Color.FromArgb(197,210,216);
                    Color active=owner.dark?Color.FromArgb(34,167,138):Color.FromArgb(0,149,117);
                    var sampleRect=Rectangle.Inflate(track,owner.P(8),owner.P(6));
                    using(var sample=new Bitmap(sampleRect.Width,sampleRect.Height,System.Drawing.Imaging.PixelFormat.Format32bppPArgb)){
                        using(var sg=Graphics.FromImage(sample)){
                            sg.Clear(Parent==null?BackColor:Parent.BackColor);sg.SmoothingMode=SmoothingMode.AntiAlias;
                            Rectangle local=new Rectangle(track.X-sampleRect.X,track.Y-sampleRect.Y,track.Width,track.Height);
                            using(var trackGlass=new Bitmap(local.Width,local.Height,System.Drawing.Imaging.PixelFormat.Format32bppPArgb)){
                                var full=new Rectangle(Point.Empty,trackGlass.Size);
                                // Continuous fill and one mask. The active color transitions
                                // below the knob rather than cutting the rounded geometry.
                                using(var tg=Graphics.FromImage(trackGlass)){
                                    using(var baseColor=new LinearGradientBrush(full,Blend(railColor,Color.White,.1f),Blend(railColor,Color.Black,.08f),90f))tg.FillRectangle(baseColor,full);
                                    if(q>0)using(var ac=new LinearGradientBrush(full,Color.FromArgb(230,Blend(active,Color.White,.12f)),active,90f))tg.FillRectangle(ac,new RectangleF(0,0,full.Width*q,full.Height));
                                }
                                CompositeSmoothPill(sg,trackGlass,local,new RectangleF(0,0,local.Width,local.Height),h*.5f,Color.FromArgb(46,Color.White),Color.FromArgb(24,Color.White),90f,Math.Max(.8f,owner.scale));
                            }
                        }
                        var trackClip=g.Save();g.SetClip(Rectangle.FromLTRB(Math.Max(0,track.Left-owner.P(4)),0,Width,Height));g.DrawImageUnscaled(sample,sampleRect.X,sampleRect.Y);g.Restore(trackClip);
                        float baseW=Math.Min(w-owner.P(8),owner.P(20)),baseH=Math.Min(h-owner.P(5),owner.P(17));float centers=baseW*.5f+owner.P(3)+owner.P(3)*lift;float cx=track.Left+centers+(track.Width-2*centers)*q;
                        // Enlarged capsule remains inside its control's hit region.
                        float wknob=baseW+Math.Min(owner.P(19),w-baseW-owner.P(2))*lift,hknob=Math.Min(Height-owner.P(3),baseH+owner.P(10)*lift);
                        var knob=new RectangleF(cx-wknob/2,track.Top+h/2f-hknob/2-.65f*lift,wknob,hknob);
                        Rectangle r=Rectangle.FromLTRB((int)Math.Floor(knob.Left),(int)Math.Floor(knob.Top),(int)Math.Ceiling(knob.Right),(int)Math.Ceiling(knob.Bottom));
                        if(r.Width>1&&r.Height>1)using(var knobGlass=new Bitmap(r.Width,r.Height,System.Drawing.Imaging.PixelFormat.Format32bppPArgb)){
                            var full=new Rectangle(Point.Empty,knobGlass.Size);
                            using(var kg=Graphics.FromImage(knobGlass)){
                                kg.Clear(Parent==null?BackColor:Parent.BackColor);
                                kg.DrawImage(sample,full,new Rectangle(r.X-sampleRect.X,r.Y-sampleRect.Y,r.Width,r.Height),GraphicsUnit.Pixel);
                            }
                            if(lift>.015f){
                                var uv=new RectangleF((knob.X-sampleRect.X)/sample.Width,(knob.Y-sampleRect.Y)/sample.Height,knob.Width/sample.Width,knob.Height/sample.Height);
                                using(var lens=GlassLens.Render(sample,knob.Width,knob.Height,knob.Height/2,1,true,new PointF(Checked?.55f:-.55f,0),lift,new PointF(Checked?.5f:-.5f,-.12f),uv,0)){
                                    if(lens!=null)using(var kg=Graphics.FromImage(knobGlass))kg.DrawImage(lens,full);
                                }
                            }
                            using(var kg=Graphics.FromImage(knobGlass))using(var veil=new SolidBrush(Color.FromArgb((int)(238-220*lift),Color.White)))kg.FillRectangle(veil,full);
                            var localKnob=new RectangleF(knob.X-r.X,knob.Y-r.Y,knob.Width,knob.Height);
                            CompositeSmoothPill(g,knobGlass,r,localKnob,knob.Height*.5f,Color.FromArgb((int)(95+65*lift),Color.White),Color.FromArgb((int)(50+70*lift),Color.White),130f,Math.Max(.8f,owner.scale));
                        }
                    }
                }
                if(Focused && ShowFocusCues) ControlPaint.DrawFocusRectangle(g,CaptionFocus(caption),ForeColor,BackColor);
            }
            internal void PreviewPress(bool down){pressing=down;if(owner.AppleMotionAllowed)travelTimer.Start();else pressure=down?1:0;Invalidate();}
            protected override void OnMouseDown(MouseEventArgs e){if(e.Button==MouseButtons.Left)PreviewPress(true);base.OnMouseDown(e);}
            protected override void OnMouseUp(MouseEventArgs e){PreviewPress(false);base.OnMouseUp(e);}
            protected override void OnMouseLeave(EventArgs e){if(!Capture)PreviewPress(false);base.OnMouseLeave(e);}
            Rectangle CaptionFocus(Rectangle rect) {
                rect.Inflate(-1,-2); return rect;
            }
            protected override void OnCheckedChanged(EventArgs e) {base.OnCheckedChanged(e);if(initialized&&owner.AppleMotionAllowed)travelTimer.Start();else travel=Checked?1:0;Invalidate();}
            protected override void Dispose(bool disposing){if(disposing)travelTimer.Dispose();base.Dispose(disposing);}
        }

        [System.Runtime.InteropServices.DllImport("user32.dll",EntryPoint="SendMessageW")]
        static extern IntPtr SetPanelRedraw(IntPtr handle,int message,IntPtr value,IntPtr data);
        int panelBatchCount;
        void PanelBatch(Action action) {
            bool gate=panelBatchCount++==0 && list.Visible && list.IsHandleCreated && IsHandleCreated;
            var h=gate?list.Handle:IntPtr.Zero;
            if(gate) SetPanelRedraw(h,0x000B,IntPtr.Zero,IntPtr.Zero);
            list.SuspendLayout();
            try { action(); }
            finally {
                list.ResumeLayout(true); panelBatchCount--;
                if(gate && !list.IsDisposed) {
                    SetPanelRedraw(h,0x000B,new IntPtr(1),IntPtr.Zero);
                    list.Invalidate(true);
                }
            }
        }
        void RemovePanelCardsExcept(Control keep) {
            foreach(Control card in System.Linq.Enumerable.ToArray(System.Linq.Enumerable.Cast<Control>(list.Controls))) if(card!=keep)card.Dispose();
        }
    }
}

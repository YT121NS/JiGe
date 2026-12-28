using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace JiGe {
    // Keep the standard keyboard navigation and submenu behaviour while painting
    // the menu in the same palette and corner treatment as the desktop widget.
    internal sealed class WidgetMenuStyle : ToolStripProfessionalRenderer {
        readonly Color background, foreground, highlight, edge, disabled;
        internal WidgetMenuStyle(int theme) : base(new MenuColors(theme)) {
            var colors=(MenuColors)ColorTable;
            background=colors.Background; foreground=colors.Foreground;
            highlight=colors.Highlight; edge=colors.Edge; disabled=colors.Disabled;
            RoundedEdges=false;
        }

        internal void Apply(ToolStrip strip) {
            strip.BackColor=background;
            strip.ForeColor=foreground;
            strip.Renderer=this;
            foreach(ToolStripItem item in strip.Items) {
                item.ForeColor=item.Enabled?foreground:disabled;
                item.BackColor=background;
                var branch=item as ToolStripDropDownItem;
                if(branch==null||!branch.HasDropDownItems) continue;
                Apply(branch.DropDown);
            }
        }

        protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e) {
            e.Graphics.Clear(background);
        }
        static GraphicsPath Rounded(Rectangle r,int radius) {
            var path=new GraphicsPath();
            int d=Math.Max(1,Math.Min(radius*2,Math.Min(r.Width,r.Height)));
            path.AddArc(r.Left,r.Top,d,d,180,90);
            path.AddArc(r.Right-d,r.Top,d,d,270,90);
            path.AddArc(r.Right-d,r.Bottom-d,d,d,0,90);
            path.AddArc(r.Left,r.Bottom-d,d,d,90,90);
            path.CloseFigure();return path;
        }
        protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e) {
            if(!e.Item.Enabled || (!e.Item.Selected && !e.Item.Pressed)) return;
            var bounds=new Rectangle(3,1,e.Item.Width-6,e.Item.Height-2);
            if(bounds.Width<=0 || bounds.Height<=0)return;
            e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;
            using(var path=Rounded(bounds,7))
            using(var brush=new SolidBrush(highlight)) e.Graphics.FillPath(brush,path);
        }
        protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e) {
            if(e.ToolStrip.Width<2 || e.ToolStrip.Height<2)return;
            using(var pen=new Pen(edge)) e.Graphics.DrawRectangle(pen,0,0,e.ToolStrip.Width-1,e.ToolStrip.Height-1);
        }
        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e) {
            e.TextColor=e.Item.Enabled?foreground:disabled;
            // WinForms base renderer uses the system gray for disabled text on some themes.
            // Paint the real menu item using its measured rectangle and explicit contrast-safe ink.
            TextRenderer.DrawText(e.Graphics,e.Text,e.TextFont,e.TextRectangle,e.TextColor,e.TextFormat);
        }
        protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e) {
            e.ArrowColor=e.Item.Enabled?foreground:disabled; base.OnRenderArrow(e);
        }
        protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e) {
            var r=e.ImageRectangle;if(r.Width<6||r.Height<6)return;
            var state=e.Graphics.Save();
            try{
                e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;
                var ink=e.Item.Enabled?foreground:disabled;
                float a=Math.Min(r.Width,r.Height),x=r.Left+r.Width*.5f,y=r.Top+r.Height*.5f;
                using(var pen=new Pen(ink,Math.Max(1.35f,a*.13f))){
                    pen.StartCap=pen.EndCap=LineCap.Round;pen.LineJoin=LineJoin.Round;
                    var item=e.Item as ToolStripMenuItem;
                    if(item!=null&&item.CheckState==CheckState.Indeterminate)e.Graphics.DrawLine(pen,x-a*.25f,y,x+a*.25f,y);
                    else e.Graphics.DrawLines(pen,new[]{new PointF(x-a*.27f,y),new PointF(x-a*.075f,y+a*.21f),new PointF(x+a*.29f,y-a*.23f)});
                }
            }finally{e.Graphics.Restore(state);}
        }
        // WCAG relative luminance, applied to the actual opaque popup colors.
        // Theme card glyph colors are not necessarily suitable for the menu.
        static double Channel(int channel){double c=channel/255d;return c<=.04045?c/12.92:Math.Pow((c+.055)/1.055,2.4);}
        static double Luminance(Color c){return .2126*Channel(c.R)+.7152*Channel(c.G)+.0722*Channel(c.B);}
        internal static double Contrast(Color a,Color b){double x=Luminance(a),y=Luminance(b);return (Math.Max(x,y)+.05)/(Math.Min(x,y)+.05);}
        static Color Blend(Color a,Color b,float t){return Color.FromArgb((int)Math.Round(a.R+(b.R-a.R)*t),(int)Math.Round(a.G+(b.G-a.G)*t),(int)Math.Round(a.B+(b.B-a.B)*t));}
        static Color Opaque(Color c){return Color.FromArgb(c.R,c.G,c.B);}
        internal Color MenuBackground{get{return background;}}
        internal Color MenuForeground{get{return foreground;}}
        internal Color MenuDisabled{get{return disabled;}}
        internal Color MenuHighlight{get{return highlight;}}
        internal Color MenuEdge{get{return edge;}}
        sealed class MenuColors : ProfessionalColorTable {
            internal readonly Color Background,Foreground,Highlight,Edge,Disabled;
            internal MenuColors(int theme) {
                UseSystemColors=false;
                if(theme==14){Background=Color.FromArgb(242,249,254);Foreground=Color.FromArgb(91,44,72);
                    Highlight=Color.FromArgb(248,218,233);Edge=Color.FromArgb(163,200,228);Disabled=Color.FromArgb(115,99,120);return;}
                var palette=WidgetPalette.For(theme);
                Background=theme==1?Color.FromArgb(245,249,250):Opaque(palette.Bottom);
                Color dark=Color.FromArgb(18,31,43),light=Color.FromArgb(246,249,251);
                Color candidate=theme==1?Color.FromArgb(26,46,55):Opaque(palette.Text);
                Color strongest=Contrast(dark,Background)>=Contrast(light,Background)?dark:light;
                if(Contrast(strongest,Background)<4.5)strongest=Contrast(Color.Black,Background)>=Contrast(Color.White,Background)?Color.Black:Color.White;
                Foreground=Contrast(candidate,Background)>=7?candidate:strongest;
                // Tint selected row toward the accent, then guarantee the same
                // readable foreground against it. Light menus remain light.
                var accent=ThemeCatalog.C(ThemeCatalog.Accent(theme));
                var toward=Blend(accent,Foreground,.35f);
                Color selected=Background;
                for(int i=24;i>=5;i--){var c=Blend(Background,toward,i/100f);
                    if(Contrast(Foreground,c)>=4.5){selected=c;break;}}
                if(selected==Background)selected=Blend(Background,Foreground,.03f);
                if(Contrast(Foreground,selected)<4.5)selected=Background;
                Highlight=selected;
                // Gray disabled states remain distinguishable without becoming
                // illegible, even on pale blue and semi-transparent glass themes.
                Disabled=Foreground;
                for(int i=65;i>=0;i--){var c=Blend(Foreground,Background,i/100f);
                    if(Contrast(c,Background)>=4.5){Disabled=c;break;}}
                Edge=Opaque(palette.Edge);
                if(Contrast(Edge,Background)<3)
                    for(int i=10;i<=100;i+=5){var c=Blend(Opaque(palette.Edge),Foreground,i/100f);if(Contrast(c,Background)>=3){Edge=c;break;}}
            }
            public override Color ToolStripDropDownBackground {get {return Background;}}
            public override Color ImageMarginGradientBegin {get {return Background;}}
            public override Color ImageMarginGradientMiddle {get {return Background;}}
            public override Color ImageMarginGradientEnd {get {return Background;}}
            public override Color SeparatorDark {get {return Edge;}}
            public override Color SeparatorLight {get {return Background;}}
            public override Color MenuBorder {get {return Edge;}}
        }
    }
}

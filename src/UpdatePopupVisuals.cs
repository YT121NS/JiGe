using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Collections.Generic;
using System.Windows.Forms;
namespace JiGe {
 internal static class UpdatePopupLook {
    internal static readonly Color Green=Color.FromArgb(22,128,111);
    internal static GraphicsPath Round(RectangleF r,float radius){var path=new GraphicsPath();float d=Math.Max(1,Math.Min(r.Width,r.Height));d=Math.Min(d,radius*2);path.AddArc(r.Left,r.Top,d,d,180,90);path.AddArc(r.Right-d,r.Top,d,d,270,90);path.AddArc(r.Right-d,r.Bottom-d,d,d,0,90);path.AddArc(r.Left,r.Bottom-d,d,d,90,90);path.CloseFigure();return path;}
    internal static Font Font(float px,bool bold=false){return new Font("Microsoft YaHei UI",px,bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel);}
    internal static void RoundWindow(Form f,int radius){using(var p=Round(new RectangleF(0,0,f.ClientSize.Width,f.ClientSize.Height),radius))f.Region=new Region(p);}
    internal static void CenterOn(Form popup,Form owner){popup.StartPosition=FormStartPosition.Manual;popup.Location=new Point(owner.Left+(owner.Width-popup.Width)/2,owner.Top+(owner.Height-popup.Height)/2);}
 }
 internal sealed class UpdatePillButton:Button {
    readonly Color fill,text,border;readonly bool primary;bool hot,down;
    internal UpdatePillButton(string caption,Color fill,Color text,Color border,bool primary){Text=caption;this.fill=fill;this.text=text;this.border=border;this.primary=primary;FlatStyle=FlatStyle.Flat;FlatAppearance.BorderSize=0;Font=UpdatePopupLook.Font(primary?14:12,primary);Cursor=Cursors.Hand;SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw,true);}
    protected override void OnMouseEnter(EventArgs e){hot=true;Invalidate();base.OnMouseEnter(e);}protected override void OnMouseLeave(EventArgs e){hot=down=false;Invalidate();base.OnMouseLeave(e);}protected override void OnMouseDown(MouseEventArgs e){down=true;Invalidate();base.OnMouseDown(e);}protected override void OnMouseUp(MouseEventArgs e){down=false;Invalidate();base.OnMouseUp(e);}protected override void OnEnabledChanged(EventArgs e){base.OnEnabledChanged(e);Invalidate();}
    protected override void OnPaint(PaintEventArgs e){var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;g.Clear(Parent==null?BackColor:Parent.BackColor);var r=new RectangleF(1,1,Width-3,Height-3);using(var p=UpdatePopupLook.Round(r,Height*.48f)){Color c=!Enabled?Mix(fill,Parent==null?BackColor:Parent.BackColor,.48f):down?Mix(fill,Color.Black,.12f):hot?Mix(fill,primary?Color.White:Color.Black,.06f):fill;using(var b=new SolidBrush(c))g.FillPath(b,p);using(var pen=new Pen(border,1))g.DrawPath(pen,p);}
    var color=Enabled?text:Mix(text,fill,.47f);TextRenderer.DrawText(g,Text,Font,new Rectangle(3,1,Width-6,Height-2),color,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|TextFormatFlags.NoPrefix|TextFormatFlags.NoPadding);}
    static Color Mix(Color a,Color b,float t){return Color.FromArgb((int)(a.R+(b.R-a.R)*t),(int)(a.G+(b.G-a.G)*t),(int)(a.B+(b.B-a.B)*t));}
 }
 internal sealed class UpdateRoundCard:Panel {
    readonly Color fill,line;
    internal UpdateRoundCard(Color fill,Color line){this.fill=fill;this.line=line;BackColor=fill;SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw,true);}
    protected override void OnPaintBackground(PaintEventArgs e){var g=e.Graphics;g.Clear(Parent==null?BackColor:Parent.BackColor);g.SmoothingMode=SmoothingMode.AntiAlias;using(var p=UpdatePopupLook.Round(new RectangleF(1,1,Width-3,Height-3),14)){using(var brush=new SolidBrush(fill))g.FillPath(brush,p);using(var pen=new Pen(line,1))g.DrawPath(pen,p);}}
 }
 internal sealed class UpdateProgressGauge:Control {
    readonly Color track;int value;internal int Value{get{return value;}set{this.value=Math.Min(100,Math.Max(0,value));Invalidate();}}
    internal UpdateProgressGauge(Color track){this.track=track;SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer,true);}
    protected override void OnPaint(PaintEventArgs e){var g=e.Graphics;g.Clear(Parent==null?BackColor:Parent.BackColor);g.SmoothingMode=SmoothingMode.AntiAlias;using(var p=UpdatePopupLook.Round(new RectangleF(0,0,Width-1,Height-1),Height/2f))using(var b=new SolidBrush(track))g.FillPath(b,p);if(value>0){var w=Math.Max((float)Height,Width*value/100f);using(var p=UpdatePopupLook.Round(new RectangleF(0,0,w-1,Height-1),Height/2f))using(var b=new SolidBrush(UpdatePopupLook.Green))g.FillPath(b,p);}}
 }
 internal sealed class UpdateNotesView:UserControl {
    readonly VScrollBar scroll=new VScrollBar{Dock=DockStyle.Right,Width=13};readonly List<string> lines=new List<string>();string value="";int rowHeight=18,rows=1;
    public override string Text{get{return value;}set{value=value??"";this.value=value;Reflow();}}
    internal bool HasOverflow{get{return lines.Count>rows;}}internal int Lines{get{return lines.Count;}}internal int LastVisibleLine{get{return Math.Min(lines.Count-1,scroll.Value+rows-1);}}
    internal int VisibleRows{get{return rows;}}internal void ScrollToEnd(){scroll.Value=Math.Max(0,scroll.Maximum-scroll.LargeChange+1);Invalidate();}
    internal UpdateNotesView(){SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw,true);TabStop=true;Controls.Add(scroll);scroll.ValueChanged+=delegate{Invalidate();};}
    protected override void OnResize(EventArgs e){base.OnResize(e);Reflow();}protected override void OnFontChanged(EventArgs e){base.OnFontChanged(e);Reflow();}
    static readonly TextFormatFlags Flags=TextFormatFlags.SingleLine|TextFormatFlags.NoPrefix|TextFormatFlags.NoPadding;
    void Reflow(){if(scroll==null||lines==null)return;int available=Math.Max(30,Width-scroll.Width-6);rowHeight=Math.Max(18,Font.Height+3);rows=Math.Max(1,Height/rowHeight);lines.Clear();foreach(string paragraph in value.Replace("\r\n","\n").Split('\n')){string line="";var enumerator=StringInfo.GetTextElementEnumerator(paragraph);while(enumerator.MoveNext()){string item=enumerator.GetTextElement();if(line.Length>0&&TextRenderer.MeasureText(line+item,Font,new Size(int.MaxValue,rowHeight),Flags).Width>available){lines.Add(line);line="";}line+=item;}lines.Add(line);}int before=scroll.Value;scroll.Value=0;scroll.Minimum=0;scroll.Maximum=Math.Max(0,lines.Count-1);scroll.LargeChange=Math.Max(1,rows);scroll.SmallChange=1;scroll.Enabled=HasOverflow;scroll.Visible=true;scroll.Value=Math.Min(before,Math.Max(0,scroll.Maximum-scroll.LargeChange+1));Invalidate();}
    protected override void OnMouseWheel(MouseEventArgs e){int max=Math.Max(0,scroll.Maximum-scroll.LargeChange+1);scroll.Value=Math.Max(0,Math.Min(max,scroll.Value-Math.Sign(e.Delta)*3));base.OnMouseWheel(e);}
    protected override void OnPaint(PaintEventArgs e){base.OnPaint(e);e.Graphics.Clear(BackColor);for(int j=0;j<rows&&scroll.Value+j<lines.Count;j++){string text=lines[scroll.Value+j];TextRenderer.DrawText(e.Graphics,text,Font,new Rectangle(0,j*rowHeight,Width-scroll.Width-4,rowHeight),ForeColor,Flags|TextFormatFlags.VerticalCenter|TextFormatFlags.PreserveGraphicsClipping);}}
 }
}
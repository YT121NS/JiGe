using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace JiGe {
    internal sealed partial class ControlPanelWindow {
        [DllImport("user32.dll",CharSet=CharSet.Unicode,EntryPoint="SendMessageW")]
        static extern IntPtr SetDirectoryCue(IntPtr hwnd,int message,IntPtr wparam,string lparam);
        const string DirectoryDescription="实际电量读取取决于设备型号及连接方式。";
        // User-facing lookup is intentionally restricted to the first parsed column.
        // Original imported rows, protocol/verification state and CSV are untouched.
        internal static string[] DirectoryNames(IEnumerable<string[]> source,string query) {
            string term=(query??"").Trim();
            return (source??Enumerable.Empty<string[]>()).Where(r=>r!=null&&r.Length>0&&!String.IsNullOrWhiteSpace(r[0]))
                .Select(r=>r[0].Trim()).Distinct(StringComparer.OrdinalIgnoreCase)
                .Where(n=>term.Length==0||n.IndexOf(term,StringComparison.OrdinalIgnoreCase)>=0||DirectoryChineseName(n).IndexOf(term,StringComparison.OrdinalIgnoreCase)>=0).ToArray();
        }
        static string DirectoryChineseName(string name){if(name.StartsWith("Inphic",StringComparison.OrdinalIgnoreCase))return "英菲克"+name.Substring(6);if(name.StartsWith("XIBERIA",StringComparison.OrdinalIgnoreCase))return "西伯利亚"+name.Substring(7);if(name.StartsWith("Logitech",StringComparison.OrdinalIgnoreCase))return "罗技"+name.Substring(8);return name;}
        int RenderCompatibilityDirectory(int y){
            var compat=Card(y,328);
            if(directory==null)directory=ReadDirectory();
            var title=Label("兼容目录已收录 "+DirectoryNames(directory,"").Length+" 个设备名称",cardTitle);
            Place(compat,title,20,8,420,36);
            var disclaimer=Label(DirectoryDescription,small,true);disclaimer.AutoEllipsis=false;
            Place(compat,disclaimer,20,44,420,40);
            var shell=new SmoothPanel{BackColor=surface,AccessibleName="设备名称搜索框"};
            Place(compat,shell,20,88,420,40);
            var search=new OpticalEdit(this){MaxLength=80,Font=normal,BorderStyle=BorderStyle.None,AccessibleName="搜索设备名称"};
            shell.Controls.Add(search);search.HandleCreated+=delegate{SetDirectoryCue(search.Handle,0x1501,IntPtr.Zero,"搜索设备名称");};
            if(search.IsHandleCreated)SetDirectoryCue(search.Handle,0x1501,IntPtr.Zero,"搜索设备名称");
            bool hot=false;
            shell.MouseEnter+=delegate{hot=true;shell.Invalidate();};shell.MouseLeave+=delegate{hot=false;shell.Invalidate();};
            search.MouseEnter+=delegate{hot=true;shell.Invalidate();};search.MouseLeave+=delegate{hot=false;shell.Invalidate();};
            search.GotFocus+=delegate{shell.Invalidate();};search.LostFocus+=delegate{shell.Invalidate();};
            shell.Click+=delegate{search.Focus();};tips.SetToolTip(search,"只搜索目录中的设备名称或型号");
            shell.Paint+=delegate(object sender,PaintEventArgs e){
                var g=e.Graphics;g.Clear(surface);g.SmoothingMode=SmoothingMode.AntiAlias;
                PaintFunctionalPill(g,shell,new Rectangle(1,1,Math.Max(1,shell.Width-3),Math.Max(1,shell.Height-3)),false,false,search.Focused?.80f:hot?.48f:0,0,new PointF(-.72f,-.2f));
                using(var p=new Pen(search.Focused?green:muted,Math.Max(1.2f,scale*1.4f))){p.StartCap=p.EndCap=LineCap.Round;int d=P(12),x=P(12),yy=(shell.Height-d)/2;g.DrawEllipse(p,x,yy,d,d);g.DrawLine(p,x+d-1,yy+d-1,x+d+P(4),yy+d+P(4));}
            };
            var listFrame=new SmoothPanel{BackColor=surface,AccessibleName="兼容目录列表边框"};Place(compat,listFrame,20,136,420,156);listFrame.Paint+=delegate(object sender,PaintEventArgs e){var g=e.Graphics;g.Clear(surface);g.SmoothingMode=SmoothingMode.AntiAlias;var r=new Rectangle(1,1,Math.Max(1,listFrame.Width-3),Math.Max(1,listFrame.Height-3));using(var shape=Round(r,P(12)))using(var stroke=new Pen(dark?Color.FromArgb(92,117,133):Color.FromArgb(167,189,207),Math.Max(1f,scale)))g.DrawPath(stroke,shape);};var rowClip=new SmoothPanel{BackColor=surface};var rows=new DirectoryList{IntegralHeight=false,Font=normal,ForeColor=ink,BackColor=surface,BorderStyle=BorderStyle.None,DrawMode=DrawMode.OwnerDrawFixed,ItemHeight=P(28),HorizontalScrollbar=false,AccessibleName="兼容目录搜索结果"};
            Place(listFrame,rowClip,8,8,392,140);rowClip.Controls.Add(rows);rows.Bounds=new Rectangle(0,0,P(408),P(140));var bar=new DirectoryRail(this,rows){AccessibleName="兼容目录圆角滚动条"};Place(listFrame,bar,400,8,16,140);rows.ScrollChanged=()=>bar.Invalidate();
            rows.DrawItem+=delegate(object sender,DrawItemEventArgs e){
                if(e.Index<0||e.Index>=rows.Items.Count)return;bool selected=(e.State&DrawItemState.Selected)!=0;
                using(var b=new SolidBrush(surface))e.Graphics.FillRectangle(b,e.Bounds);
                if(selected){e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;var r=Rectangle.Inflate(e.Bounds,-P(2),-1);using(var sh=Round(r,P(8)))using(var b=new SolidBrush(mint))e.Graphics.FillPath(b,sh);}
                TextRenderer.DrawText(e.Graphics,Convert.ToString(rows.Items[e.Index]),normal,Rectangle.Inflate(e.Bounds,-P(8),0),selected?green:ink,TextFormatFlags.VerticalCenter|TextFormatFlags.NoPrefix|TextFormatFlags.SingleLine|TextFormatFlags.EndEllipsis);
            };
            int hoverRow=-1;rows.MouseMove+=delegate(object sender,MouseEventArgs e){int i=rows.IndexFromPoint(e.Location);if(i==hoverRow)return;hoverRow=i;tips.SetToolTip(rows,i>=0&&i<rows.Items.Count?Convert.ToString(rows.Items[i]):"");};rows.MouseLeave+=delegate{hoverRow=-1;tips.SetToolTip(rows,"");};var note=Label("",small,true);Place(compat,note,20,296,420,24);
            Action fit=delegate{
                int width=Math.Max(P(168),compat.Width-P(40));shell.Width=note.Width=disclaimer.Width=title.Width=width;listFrame.Width=width;bar.Width=Math.Max(P(16),SystemInformation.VerticalScrollBarWidth);rowClip.Width=Math.Max(P(100),width-P(16)-bar.Width);rows.Width=rowClip.Width+SystemInformation.VerticalScrollBarWidth;bar.Left=rowClip.Right;bar.Height=rowClip.Height=Math.Max(1,listFrame.Height-P(16));rows.Height=rowClip.Height;listFrame.Invalidate();
                search.SetBounds(P(36),(shell.Height-search.PreferredHeight)/2,Math.Max(1,width-P(48)),search.PreferredHeight);
            };
            compat.Resize+=delegate{fit();};shell.Resize+=delegate{if(!search.IsDisposed)search.SetBounds(P(36),(shell.Height-search.PreferredHeight)/2,Math.Max(1,shell.Width-P(48)),search.PreferredHeight);};fit();
            if(directory==null)directory=ReadDirectory();
            Action filter=delegate{
                var matches=DirectoryNames(directory,search.Text);
                rows.BeginUpdate();rows.Items.Clear();
                foreach(string name in matches.Take(80))rows.Items.Add(name);
                if(matches.Length==0)rows.Items.Add(directory.Count==0?"便携包未找到兼容目录。":"没有匹配的设备名称。");
                rows.EndUpdate();if(rows.Items.Count>0)rows.TopIndex=0;bar.Invalidate();note.Text=String.IsNullOrWhiteSpace(search.Text)?"显示前 "+Math.Min(80,matches.Length)+" 个名称 · 可搜索设备":matches.Length>80?"匹配 "+matches.Length+" 个名称 · 显示前 80 个。":matches.Length>0?"匹配 "+matches.Length+" 个设备名称。":"未找到匹配设备。";
            };
            search.TextChanged+=delegate{filter();};filter();
            return y+340;
        }
        sealed class DirectoryList:ListBox {
            internal Action ScrollChanged;
            protected override void WndProc(ref Message m){
                base.WndProc(ref m);if(ScrollChanged!=null&&(m.Msg==0x115||m.Msg==0x20a||m.Msg==0x100||m.Msg==0x201))ScrollChanged();
            }
        }
        sealed class DirectoryRail:Control {
            readonly ControlPanelWindow owner;readonly ListBox rows;bool dragging,hot;int grab;
            internal DirectoryRail(ControlPanelWindow panel,ListBox list){owner=panel;rows=list;SetStyle(ControlStyles.OptimizedDoubleBuffer|ControlStyles.AllPaintingInWmPaint|ControlStyles.UserPaint|ControlStyles.ResizeRedraw,true);}
            int Max {get{return Math.Max(0,rows.Items.Count-Math.Max(1,rows.ClientSize.Height/rows.ItemHeight));}}
            Rectangle Track {get{return new Rectangle(Math.Max(0,(Width-owner.P(8))/2),owner.P(2),owner.P(8),Math.Max(1,Height-owner.P(4)));}}
            Rectangle Thumb {get{var t=Track;if(Max<=0)return Rectangle.Empty;int h=Math.Min(t.Height,Math.Max(owner.P(24),t.Height*Math.Max(1,rows.ClientSize.Height/rows.ItemHeight)/Math.Max(1,rows.Items.Count)));return new Rectangle(t.X,t.Y+(t.Height-h)*Math.Min(Max,rows.TopIndex)/Max,t.Width,h);}}
            void MoveTo(int pos){if(rows.Items.Count>0)rows.TopIndex=Math.Max(0,Math.Min(Max,pos));Invalidate();}
            protected override void OnPaint(PaintEventArgs e){var g=e.Graphics;g.Clear(rows.BackColor);g.SmoothingMode=SmoothingMode.AntiAlias;var thumb=Thumb;if(thumb.IsEmpty)return;using(var t=Round(Track,owner.P(4)))using(var b=new SolidBrush(owner.dark?Blend(rows.BackColor,owner.ink,.055f):Color.FromArgb(232,239,245)))g.FillPath(b,t);using(var p=Round(thumb,owner.P(4)))using(var b=new SolidBrush(owner.dark?Color.FromArgb(hot||dragging?156:116,143,167,183):Color.FromArgb(hot||dragging?230:175,123,154,182)))g.FillPath(b,p);}
            protected override void OnMouseEnter(EventArgs e){hot=true;Invalidate();base.OnMouseEnter(e);}
            protected override void OnMouseLeave(EventArgs e){hot=false;Invalidate();base.OnMouseLeave(e);}
            protected override void OnMouseDown(MouseEventArgs e){base.OnMouseDown(e);if(e.Button!=MouseButtons.Left||Max<=0)return;var t=Thumb;if(!t.Contains(e.Location)){MoveTo(rows.TopIndex+(e.Y<t.Top?-1:1)*Math.Max(1,rows.ClientSize.Height/rows.ItemHeight));return;}grab=e.Y-t.Y;dragging=true;Capture=true;Invalidate();}
            protected override void OnMouseMove(MouseEventArgs e){base.OnMouseMove(e);if(!dragging)return;var tr=Track;int travel=tr.Height-Thumb.Height;if(travel>0)MoveTo((int)Math.Round((e.Y-grab-tr.Y)*Max/(double)travel));}
            protected override void OnMouseUp(MouseEventArgs e){dragging=false;Capture=false;Invalidate();base.OnMouseUp(e);}
            protected override void OnMouseCaptureChanged(EventArgs e){if(!Capture)dragging=false;Invalidate();base.OnMouseCaptureChanged(e);}
            protected override void OnMouseWheel(MouseEventArgs e){MoveTo(rows.TopIndex-(e.Delta/120)*3);base.OnMouseWheel(e);}
        }
    }
}
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace JiGe {
    internal sealed partial class ControlPanelWindow {
        SmoothPanel caption;
        Button captionMin,captionMax,captionClose;
        int chromeCorner=25;
        [DllImport("user32.dll")] static extern bool ReleaseCapture();
        void BuildCaption() {
            caption=new SmoothPanel {AccessibleName="几格窗口标题栏"};
            Controls.Add(caption); caption.BringToFront();
            captionMin=CaptionButton("−","最小化",delegate {WindowState=FormWindowState.Minimized;});
            captionMax=CaptionButton("□","最大化或还原",ToggleMaximize);
            captionClose=CaptionButton("×","关闭",Close);
            caption.Paint+=delegate(object sender,PaintEventArgs e) {
                using(var p=new Pen(border)) {
                    // Keep the browser-style window frame visually quiet; glass layers below provide separation.
                }
            };
            caption.MouseDown+=delegate(object sender,MouseEventArgs e) {
                if(e.Button!=MouseButtons.Left)return;
                if(e.Clicks>1) {ToggleMaximize();return;}
                ReleaseCapture();
                SetPanelRedraw(Handle,0x00A1,new IntPtr(2),IntPtr.Zero);
            };
        }
        Button CaptionButton(string text,string name,Action action) {
            var b=Button(text,false);
            b.Font=normal; b.AccessibleName=name;
            b.FlatAppearance.BorderSize=0; tips.SetToolTip(b,name);
            caption.Controls.Add(b);
            b.Click+=delegate {action();};
            return b;
        }
        void StyleCaption() {
            if(caption==null)return;
            caption.BackColor=paper;
            foreach(var b in new[]{captionMin,captionMax,captionClose}) {StyleButton(b,false,true);b.BackColor=caption.BackColor;}
            captionClose.FlatAppearance.MouseOverBackColor=dark?Color.FromArgb(85,44,51):Color.FromArgb(251,231,233);
        }
        void ArrangeCaption(int pad,int height,bool maximized) {
            if(caption==null)return;
            captionMax.Text=maximized?"❐":"□";
            if(maximized) {
                if(Region!=null){var old=Region;Region=null;old.Dispose();}
            } else RoundedControl(this,P(chromeCorner));
            // The left glass shell now reaches into the former full-width
            // caption. Give the caption only the content column, so it cannot
            // cover the glass in native rendering or off-screen composition.
            int railWidth=P(prefs.Compact || ClientSize.Width<P(815)?56:204);
            int left=pad+railWidth+P(8);
            int width=Math.Max(1,ClientSize.Width-pad-left);
            caption.SetBounds(left,pad,width,height);
            int x=(int)(width/scale)-114;
            Place(caption,captionMin,x,4,33,27); Place(caption,captionMax,x+35,4,33,27);
            Place(caption,captionClose,x+70,4,33,27);
        }
        void ToggleMaximize() {
            if(WindowState==FormWindowState.Maximized) WindowState=FormWindowState.Normal;
            else {
                MaximizedBounds=Screen.FromControl(this).WorkingArea;
                WindowState=FormWindowState.Maximized;
            }
        }
        protected override void WndProc(ref Message m) {
            base.WndProc(ref m);
            if(m.Msg!=0x0084 || (int)m.Result!=1 || WindowState!=FormWindowState.Normal || scale<.5f)return;
            long xy=m.LParam.ToInt64();
            var p=PointToClient(new Point(unchecked((short)(xy&0xFFFF)),unchecked((short)((xy>>16)&0xFFFF))));
            int pad=P(5);
            bool l=p.X<pad,r=p.X>=ClientSize.Width-pad,t=p.Y<pad,b=p.Y>=ClientSize.Height-pad;
            int edge=t?(l?13:r?14:12):b?(l?16:r?17:15):l?10:r?11:1;
            m.Result=new IntPtr(edge);
        }
    }
}

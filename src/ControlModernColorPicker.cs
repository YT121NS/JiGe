using System;
using System.Drawing;
using System.Globalization;
using System.Windows.Forms;

namespace JiGe {
    internal sealed partial class ControlPanelWindow {
        sealed class ModernColorPicker : Form {
            const int Side=176;
            readonly PictureBox wheel;
            readonly Panel preview;
            readonly TextBox hex;
            readonly TrackBar brightness;
            readonly Bitmap spectrum;
            double hue,saturation,value;
            bool syncing;
            internal Color Color {get;private set;}
            internal ModernColorPicker(ControlPanelWindow owner,Color initial) {
                Text="自定义颜色";StartPosition=FormStartPosition.CenterParent;FormBorderStyle=FormBorderStyle.FixedDialog;
                MaximizeBox=false;MinimizeBox=false;ShowInTaskbar=false;AutoScaleMode=AutoScaleMode.None;ClientSize=new Size(owner.P(340),owner.P(281));
                BackColor=owner.surface;ForeColor=owner.ink;Font=owner.normal;
                spectrum=new Bitmap(Side,Side);
                for(int y=0;y<Side;y++) for(int x=0;x<Side;x++) {
                    double dx=x-Side/2.0,dy=y-Side/2.0,s=Math.Sqrt(dx*dx+dy*dy)/(Side/2-2);
                    if(s<=1)spectrum.SetPixel(x,y,Hsv(Math.Atan2(dy,dx),s,1));
                }
                wheel=new PictureBox{Image=spectrum,SizeMode=PictureBoxSizeMode.StretchImage,Location=new Point(18,18),Size=spectrum.Size,AccessibleName="色相与饱和度"};
                wheel.Paint+=delegate(object sender,PaintEventArgs e) {
                    e.Graphics.ScaleTransform(wheel.Width/(float)Side,wheel.Height/(float)Side);
                    e.Graphics.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                    float x=(float)(Side/2+Math.Cos(hue)*saturation*(Side/2-2)),y=(float)(Side/2+Math.Sin(hue)*saturation*(Side/2-2));
                    e.Graphics.DrawEllipse(Pens.Black,x-5,y-5,10,10);e.Graphics.DrawEllipse(Pens.White,x-4,y-4,8,8);
                };
                MouseEventHandler pick=delegate(object sender,MouseEventArgs e) {
                    if(e.Button!=MouseButtons.Left)return;
                    double dx=e.X*Side/(double)wheel.Width-Side/2.0,dy=e.Y*Side/(double)wheel.Height-Side/2.0;hue=Math.Atan2(dy,dx);
                    saturation=Math.Min(1,Math.Sqrt(dx*dx+dy*dy)/(Side/2-2));UpdatePreview(Hsv(hue,saturation,value));
                };
                wheel.MouseDown+=pick;wheel.MouseMove+=pick;
                preview=new SmoothPanel{Location=new Point(208,20),Size=new Size(112,66),AccessibleName="颜色预览"};
                preview.Paint+=delegate(object sender,PaintEventArgs e){ e.Graphics.Clear(owner.surface);e.Graphics.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias; using(var outline=Round(new Rectangle(1,1,Math.Max(1,preview.Width-3),Math.Max(1,preview.Height-3)),owner.P(12)))using(var stroke=new Pen(owner.border,1.25f))using(var fill=new SolidBrush(Color)){e.Graphics.FillPath(fill,outline);e.Graphics.DrawPath(stroke,outline);} };
                var hexFrame=new SmoothPanel{Location=new Point(208,101),Size=new Size(112,31),BackColor=owner.surface};
                hex=new TextBox{BorderStyle=BorderStyle.None,MaxLength=7,AccessibleName="十六进制颜色",BackColor=owner.surface,ForeColor=owner.ink};
                hexFrame.Controls.Add(hex);
                Action alignHex=delegate{hex.SetBounds(owner.P(8),(hexFrame.Height-hex.PreferredHeight)/2,Math.Max(1,hexFrame.Width-owner.P(16)),hex.PreferredHeight);};
                hexFrame.Resize+=delegate{alignHex();};
                hexFrame.Paint+=delegate(object sender,PaintEventArgs e){
                    e.Graphics.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                    using(var outline=Round(new Rectangle(1,1,Math.Max(1,hexFrame.Width-3),Math.Max(1,hexFrame.Height-3)),owner.P(9)))
                    using(var stroke=new Pen(hex.Focused?owner.green:owner.border,1.25f))e.Graphics.DrawPath(stroke,outline);
                };
                hex.Enter+=delegate{hexFrame.Invalidate();};hex.Leave+=delegate{hexFrame.Invalidate();};
                brightness=new TrackBar{Location=new Point(18,214),Width=140,Height=28,Minimum=0,Maximum=100,TickStyle=TickStyle.None,AccessibleName="明度"};
                var brightnessLabel=new Label{Location=new Point(19,195),AutoSize=true,Text="明度"};
                var ok=owner.Button("确定",true);ok.SetBounds(246,235,74,34);
                var cancel=owner.Button("取消",false);cancel.SetBounds(166,235,72,34);cancel.DialogResult=DialogResult.Cancel;
                Controls.AddRange(new Control[]{wheel,preview,hexFrame,brightness,brightnessLabel,ok,cancel});AcceptButton=ok;CancelButton=cancel;
                foreach(Control control in Controls)control.SetBounds(owner.P(control.Left),owner.P(control.Top),owner.P(control.Width),owner.P(control.Height));
                RoundedControl(preview,owner.P(12));alignHex();
                brightness.ValueChanged+=delegate {if(!syncing){value=brightness.Value/100.0;UpdatePreview(Hsv(hue,saturation,value));}};
                hex.Validated+=delegate {ReadHex();};
                ok.Click+=delegate {if(ReadHex()){DialogResult=DialogResult.OK;Close();}else hex.Focus();};
                SetColor(initial);
            }
            bool ReadHex() {
                string input=hex.Text.Trim().TrimStart('#');int rgb;
                if(input.Length!=6||!Int32.TryParse(input,NumberStyles.HexNumber,CultureInfo.InvariantCulture,out rgb))return false;
                var color=FromRgb(rgb);if(color.ToArgb()!=Color.ToArgb())SetColor(color);return true;
            }
            void SetColor(Color c) {
                hue=c.GetHue()*Math.PI/180.0;value=Math.Max(c.R,Math.Max(c.G,c.B))/255.0;
                saturation=value==0?0:1-Math.Min(c.R,Math.Min(c.G,c.B))/(value*255);
                syncing=true;brightness.Value=(int)Math.Round(value*100);syncing=false;UpdatePreview(c);
            }
            void UpdatePreview(Color c) {
                Color=c;preview.Invalidate();hex.Text="#"+(c.ToArgb()&0xFFFFFF).ToString("X6");wheel.Invalidate();
            }
            static Color Hsv(double angle,double s,double v) {
                double h=((angle/Math.PI*180)%360+360)%360/60;
                double c=v*s,x=c*(1-Math.Abs(h%2-1)),m=v-c;
                double r=h<1||h>=5?c:h<2||h>=4?x:0,g=h<1||h>=3&&h<4?x:h<3?c:0,b=h<2?0:h<3||h>=5?x:c;
                return System.Drawing.Color.FromArgb((int)Math.Round((r+m)*255),(int)Math.Round((g+m)*255),(int)Math.Round((b+m)*255));
            }
            protected override void Dispose(bool disposing) {
                if(disposing&&spectrum!=null){wheel.Image=null;spectrum.Dispose();}base.Dispose(disposing);
            }
        }
    }
}
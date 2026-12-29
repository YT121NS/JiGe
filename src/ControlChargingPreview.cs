using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Windows.Forms;

namespace JiGe {
    internal sealed partial class ControlPanelWindow {
        // Same renderer and power frame policy used by the real desktop widget.
        // Only an in-memory simulated tile is created; the preview never queries devices.
        internal static Bitmap ChargingDemoBitmap(WidgetUiPreferences appearance,Size canvas,double elapsed) {
            int w=Math.Max(1,canvas.Width),h=Math.Max(1,canvas.Height);
            var img=new Bitmap(w,h,PixelFormat.Format32bppPArgb);
            var ui=WidgetUiPreferences.Decode(appearance.Encode());
            int motion=ui.ChargeEffect?ui.Motion:0;
            ui.Motion=motion;ui.ShowPercent=true;
            ui.ChargeEffect=true;
            var layout=new WidgetUiLayout(1,1,false,true,ui.ItemGap,ui.LayoutTheme);
            var d=new WidgetDevice("charge-style-preview","示例设备"){Kind="mouse"};
            var reading=new Reading("视觉演示"){Level="72%",Online="已响应",Charge="充电中"};
            var at=layout.At(0);
            var tile=new WidgetTile{Device=d,Reading=reading,Alpha=1,Fill=WidgetArt.Fill(reading),X=at.X,Y=at.Y,
                PowerFrame=WidgetChargeMotion.PreviewFrame(elapsed,motion)};
            using(var g=Graphics.FromImage(img)) {
                g.SmoothingMode=SmoothingMode.AntiAlias;
                using(var b=new LinearGradientBrush(new Rectangle(0,0,w,h),Color.FromArgb(50,74,97),Color.FromArgb(137,169,180),35))g.FillRectangle(b,0,0,w,h);
                float factor=Math.Max(.08f,Math.Min((w-12f)/layout.Width,(h-8f)/layout.PanelHeight));
                using(var rendered=WidgetArt.Render(layout.Width,layout.PanelHeight,factor,ui.Opacity,new[]{tile},0,"","",ui,backdrop:img,cacheLuxuryShell:false))
                    g.DrawImageUnscaled(rendered,(w-rendered.Width)/2,(h-rendered.Height)/2);
            }
            return img;
        }
        Action RenderChargingDemo(Panel parent,WidgetUiPreferences appearance,int y) {
            const double duration=5;
            var preview=new SmoothPanel {BackColor=surface,AccessibleName="真实充电动画预览"};
            Place(parent,preview,18,y,182,116);RoundedControl(preview,P(10));
            preview.Resize+=delegate{RoundedControl(preview,P(10));preview.Invalidate();};
            var title=Label("充电动效预览",bold);Place(parent,title,218,y,220,28);
            var caption=Label("",small,true);Place(parent,caption,218,y+32,265,28);
            caption.AutoEllipsis=false;
            var play=Button("播放预览",false);Place(parent,play,218,y+72,104,32); Action fit=delegate{int pad=P(24),gap=P(16);int half=Math.Max(P(124),(parent.ClientSize.Width-2*pad-gap)/2);int x=pad+half+gap;int right=Math.Max(P(104),parent.ClientSize.Width-x-pad);preview.SetBounds(pad,P(y),half,P(116));title.SetBounds(x,P(y),right,P(28));caption.SetBounds(x,P(y+32),right,P(36));play.SetBounds(x,P(y+72),Math.Min(right,P(136)),P(32));};parent.Resize+=delegate{fit();};fit();
            var clock=new System.Diagnostics.Stopwatch();
            var timer=new Timer {Interval=16};
            double elapsed=duration;
            var descriptions=new[]{"静态充电标记，不播放动画。","轻缓流光，无扩散脉冲。","标准流光与插电脉冲。","更快流光与更灵动呼吸。"};
            Action sync=delegate {
                if(preview.IsDisposed)return;
                timer.Stop();clock.Stop();elapsed=duration;play.Text="播放预览";
                int mode=appearance.ChargeEffect?appearance.Motion:0;
                caption.Text=appearance.LayoutTheme==14?new[]{"静态充电标记","轻柔 · 花朵轻呼吸","标准 · 一路花开","活泼 · 花开与花瓣飞舞"}[mode]:descriptions[mode];
                preview.Invalidate();
            };
            preview.Paint+=delegate(object sender,PaintEventArgs e) {
                e.Graphics.Clear(surface); e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;
                using(var clip=Round(new Rectangle(0,0,Math.Max(1,preview.Width-1),Math.Max(1,preview.Height-1)),P(10)))
                {
                    if(timer.Enabled){using(var bmp=ChargingDemoBitmap(appearance,preview.ClientSize,elapsed))FillMaskedBitmap(e.Graphics,bmp,new Rectangle(Point.Empty,bmp.Size),clip);}
                    else PaintCachedPreview(e.Graphics,preview.ClientSize,"charging|"+String.Join("|",appearance.Encode()),gg=>{using(var bmp=ChargingDemoBitmap(appearance,preview.ClientSize,elapsed))FillMaskedBitmap(gg,bmp,new Rectangle(Point.Empty,bmp.Size),clip);});
                }
            };
            timer.Tick+=delegate {
                if(preview.IsDisposed){timer.Stop();return;}
                elapsed=Math.Min(duration,clock.Elapsed.TotalSeconds);preview.Invalidate();
                if(elapsed>=duration){timer.Stop();clock.Stop();play.Text="重新播放";}
            };
            play.Click+=delegate {
                play.Text="重新播放";
                if(!appearance.ChargeEffect||appearance.Motion==0){timer.Stop();clock.Stop();elapsed=duration;preview.Invalidate();return;}
                elapsed=0;clock.Restart();timer.Start();preview.Invalidate();
            };
            preview.Disposed+=delegate{timer.Stop();timer.Dispose();clock.Stop();};
            sync();return sync;
        }
    }
}
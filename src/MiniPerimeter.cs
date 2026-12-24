using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Windows.Forms;
namespace JiGe{
    // Keep real native controls and input in the original HWND. A transparent
    // no-activate companion draws only its real material perimeter as a
    // premultiplied layered DIB. The native Region is inset so its one-bit
    // mask can never leak through the smoothly antialiased visible outline.
    internal sealed class MiniPerimeterWindow:Form {
        readonly DockDib dib=new DockDib();Bitmap last;
        internal MiniPerimeterWindow(QuickCenter owner){
            FormBorderStyle=FormBorderStyle.None;StartPosition=FormStartPosition.Manual;
            ShowInTaskbar=false;TopMost=owner.TopMost;Owner=owner;
        }
        protected override bool ShowWithoutActivation{get{return true;}}
        protected override CreateParams CreateParams{get{var cp=base.CreateParams;cp.ExStyle|=0x80000|0x20|0x08000000|0x80;return cp;}}
        // HTTRANSPARENT plus WS_EX_TRANSPARENT keeps the entire overlay
        // click-through even in another input thread's hit testing.
        protected override void WndProc(ref Message m){if(m.Msg==0x84){m.Result=new IntPtr(-1);return;}base.WndProc(ref m);}
        internal void DrawEdge(Bitmap frame,Rectangle bounds){
            var pixels=dib.Ensure(bounds.Width,bounds.Height);
            using(var g=Graphics.FromImage(pixels)){g.CompositingMode=CompositingMode.SourceCopy;g.Clear(Color.Transparent);g.DrawImageUnscaled(frame,0,0);}
            if(!dib.Present(Handle,bounds))throw new System.ComponentModel.Win32Exception();
            if(!Visible)Show();
            if(last!=null)last.Dispose();last=(Bitmap)frame.Clone();
        }
        internal Bitmap LastPresented(){return last==null?null:(Bitmap)last.Clone();}
        internal int Dibs{get{return dib.Allocations;}}
        protected override void Dispose(bool disposing){if(disposing){if(last!=null){last.Dispose();last=null;}dib.Dispose();}base.Dispose(disposing);}
    }
    internal sealed partial class QuickCenter{
        MiniPerimeterWindow miniPerimeter;
        bool miniPerimeterActive,miniPerimeterQueued,miniPerimeterPainting;
        internal float MiniNativeInset {get{return Math.Max(2.2f,Width*2.5f/342f);}}
        GraphicsPath MiniOutline(float inset){
            float d=dedicated?56*Width/380f:32;
            var r=new RectangleF(inset,inset,Math.Max(1,Width-inset*2),Math.Max(1,Height-inset*2));
            return RoundOutline(r,Math.Max(1,d-inset*2));
        }
        Bitmap BuildMiniSurfaceFrame(){
            // The same native paint material and rim; none of the controls or
            // labels are redrawn. Match the existing exact silhouette radius.
            var result=new Bitmap(Math.Max(1,Width),Math.Max(1,Height),PixelFormat.Format32bppPArgb);
            using(var material=new Bitmap(result.Width,result.Height,PixelFormat.Format32bppPArgb))
            using(var gm=Graphics.FromImage(material)){
                gm.Clear(bg);gm.SmoothingMode=SmoothingMode.AntiAlias;
                if(luxuryTheme!=0){
                    EnsureLuxuryBackdrop();
                    if(luxuryBackdrop!=null)gm.DrawImageUnscaled(luxuryMotionBackdrop??luxuryBackdrop,0,0);
                    LuxuryMiniSkin.Frame(gm,new Rectangle(Point.Empty,material.Size),luxuryTheme);
                }else{
                    EnsureAppleMaterial();if(appleMaterial!=null)gm.DrawImageUnscaled(appleMaterial,0,0);
                    using(var path=MiniOutline(dedicated?1.65f:1.45f))
                    using(var pen=new Pen(dedicated?Color.FromArgb(235,Color.White):Color.FromArgb(110,dim),1.1f))gm.DrawPath(pen,path);
                }
                using(var g=Graphics.FromImage(result))using(var brush=new TextureBrush(material,WrapMode.TileFlipXY))
                using(var shape=MiniOutline(luxuryTheme==0?1f:0f)){
                    g.SmoothingMode=SmoothingMode.AntiAlias;g.FillPath(brush,shape);
                }
            }
            return result;
        }
        Bitmap BuildMiniPerimeterFrame(){
            var frame=BuildMiniSurfaceFrame();
            using(var g=Graphics.FromImage(frame))using(var interior=MiniOutline(MiniNativeInset+2f)){
                // A narrow overlap lies entirely over opaque native pixels and
                // cannot create a gap. No controls are covered by the rim.
                g.SmoothingMode=SmoothingMode.AntiAlias;g.CompositingMode=CompositingMode.SourceCopy;
                g.FillPath(Brushes.Transparent,interior);
            }
            return frame;
        }
        void ActivateMiniPerimeter(bool handoff=false){
            if(IsDisposed||Disposing||!Visible||Width<15||Height<15||SystemInformation.HighContrast||
                (!handoff&&(Opacity<.999||dedicated&&!dedicatedReady))||miniPerimeterPainting)return;
            miniPerimeterPainting=true;
            try{
                if(miniPerimeter==null)miniPerimeter=new MiniPerimeterWindow(this);
                using(var frame=BuildMiniPerimeterFrame())miniPerimeter.DrawEdge(frame,new Rectangle(PointToScreen(Point.Empty),ClientSize));
                if(!miniPerimeterActive){miniPerimeterActive=true;ApplyCorners();}
            }catch(System.ComponentModel.Win32Exception){DisposeMiniPerimeter();ApplyCorners();}
             catch(ArgumentException){DisposeMiniPerimeter();ApplyCorners();}
             catch(System.Runtime.InteropServices.ExternalException){DisposeMiniPerimeter();ApplyCorners();}
            finally{miniPerimeterPainting=false;}
        }
        void QueueMiniPerimeter(){
            if(!IsHandleCreated||IsDisposed||Disposing||!Visible||miniPerimeterQueued||miniPerimeterPainting||!miniPerimeterActive)return;
            miniPerimeterQueued=true;
            try{BeginInvoke(new Action(delegate{miniPerimeterQueued=false;if(!IsDisposed)ActivateMiniPerimeter();}));}
            catch(InvalidOperationException){miniPerimeterQueued=false;}
        }
        void ConcealMiniPerimeter(){
            if(miniPerimeter!=null&&!miniPerimeter.IsDisposed)miniPerimeter.Hide();
            if(miniPerimeterActive){miniPerimeterActive=false;if(!IsDisposed&&!Disposing)ApplyCorners();}
        }
        void DisposeMiniPerimeter(){
            miniPerimeterActive=false;miniPerimeterQueued=false;
            if(miniPerimeter!=null){miniPerimeter.Dispose();miniPerimeter=null;}
        }
        // Test evidence reads actual presented AA pixels and the native region
        // without modifying input, hardware or compositor state.
        internal Bitmap MiniPerimeterPresentedForTest(){return miniPerimeter==null?null:miniPerimeter.LastPresented();}
        internal IntPtr MiniPerimeterHandleForTest{get{return miniPerimeter==null?IntPtr.Zero:miniPerimeter.Handle;}}
        internal int MiniPerimeterDibsForTest{get{return miniPerimeter==null?0:miniPerimeter.Dibs;}}
        internal bool MiniPerimeterActiveForTest{get{return miniPerimeterActive&&miniPerimeter!=null&&miniPerimeter.Visible;}}
    }
}

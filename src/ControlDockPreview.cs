using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Linq;
using System.Runtime.InteropServices;

namespace JiGe {
    // Settings-only compositor. Geometry, materials, device art and movement are
    // the production ones; the viewport may center and slow the demonstration.
    internal sealed class ControlDockPreview {
        readonly WidgetUiPreferences ui;
        readonly DockV2Device[] page,chosen;
        readonly PointF[] offsets;
        readonly WidgetTile[] tiles;
        readonly SizeF open,closed;
        readonly DockSide side;
        readonly bool special;
        readonly SizeF envelope;
        internal ControlDockPreview(WidgetUiPreferences options,DockV2Device[] samples,DockSide side,bool animate=true,int previewPageCount=0) {
            ui=options;this.side=side;
            chosen=DockV2.Select(samples,ui.EffectiveDockStyle,ui.DockCount,ui.EffectiveDockStyle==3?new[]{ui.DockFocus}:ui.DockPins,null);
            page=samples.Take(previewPageCount>0?Math.Min(ui.LayoutTheme==14?4:12,previewPageCount):Math.Max(3,Math.Min(4,ui.DockCount))).ToArray();
            var l=new WidgetUiLayout(Math.Max(1,page.Length),ui.Layout,ui.Dense,ui.ShowPercent,ui.ItemGap,ui.LayoutTheme);
            open=new SizeF(l.Width,l.PanelHeight);
            offsets=page.Select((d,i)=>{var p=l.At(i);return new PointF(p.X-open.Width/2,p.Y+60-open.Height/2);}).ToArray();
            tiles=page.Select((d,i)=>{
                var point=l.At(i);var device=new WidgetDevice(d.Id,d.Id){Kind=d.Kind};
                var read=new Reading("dock-preview"){Level=d.Audio?"音频":d.Percent<0?"未知":d.Percent+"%",Online="已响应",Charge=d.Power?"充电中":"未充电",Cached=d.Cached};
                return new WidgetTile{Device=device,Reading=read,Alpha=1,Fill=WidgetArt.Fill(read),X=point.X,Y=point.Y,Picture=d.Picture,PowerFrame=d.PowerFrame};
            }).ToArray();
            for(int i=0;i<page.Length;i++){page[i].SourceTile=tiles[i];page[i].GlobalIndex=i;tiles[i].GlobalIndex=i;}
            closed=DockV2.ClosedSize(ui.EffectiveDockStyle,chosen.Length,side,ui.LayoutTheme);special=DockV2.Special(ui.EffectiveDockStyle,ui.LayoutTheme);
            // The entire trajectory is fitted once, never rescaled from frame to
            // frame. Overshoot and multi-device orbit bounds are included.
            float w=Math.Max(open.Width,closed.Width),h=Math.Max(open.Height,closed.Height);
            if(animate)for(int n=0;n<=40;n++)foreach(bool opening in new[]{true,false}){
                float t=n/40f,q=opening?1-DockV2.EaseLive(t,true):DockV2.EaseLive(t,false);
                var size=Size(q,t,opening);w=Math.Max(w,size.Width);h=Math.Max(h,size.Height);
            }
            envelope=new SizeF(w+4,h+4);
        }
        internal SizeF Size(float q,float t,bool opening) {
            return DockV2.TransitSize(open,closed,q,t,opening,ui.Motion,ui.EffectiveDockStyle,ui.LayoutTheme,side,page,chosen,offsets);
        }
        internal float ViewScale(Rectangle viewport,float maxScale) {
            return Math.Max(.01f,Math.Min(maxScale,Math.Min(viewport.Width/envelope.Width,viewport.Height/envelope.Height)));
        }
        internal Bitmap Render(float q,float t,bool opening,float renderScale) {
            var size=Size(q,t,opening);
            if(q<=.00001f&&!opening)return WidgetArt.Render(open.Width,open.Height,renderScale,ui.Opacity,tiles,0,"",null,ui);
            if(q<=.00001f&&Math.Abs(size.Width-open.Width)<.01f&&Math.Abs(size.Height-open.Height)<.01f)
                return WidgetArt.Render(open.Width,open.Height,renderScale,ui.Opacity,tiles,0,"",null,ui);
            int w=Math.Max(2,(int)Math.Ceiling(size.Width*renderScale)),h=Math.Max(2,(int)Math.Ceiling(size.Height*renderScale));
            var bitmap=new Bitmap(w,h,PixelFormat.Format32bppPArgb);
            float finish=DockV2.EndpointBlend(q);
            Bitmap original=null;
            try {
                if(ui.WidgetTheme==13||DockV2.VisualProgress(q)<=.000001f)original=WidgetArt.Render(open.Width,open.Height,renderScale,ui.Opacity,tiles,0,"",null,ui,0,1,null,1,0,0,false,null,null,0,true,Color.Empty);
                using(var g=Graphics.FromImage(bitmap)){
                    var normal=new Rectangle(original==null?0:(w-original.Width)/2,original==null?0:(h-original.Height)/2,original==null?0:original.Width,original==null?0:original.Height);if(ui.WidgetTheme==13&&original!=null){normal.X=side==DockSide.Left?0:side==DockSide.Right?w-original.Width:normal.X;normal.Y=side==DockSide.Top?0:side==DockSide.Bottom?h-original.Height:normal.Y;}
                    Widget.DrawDockComposition(g,new Rectangle(0,0,w,h),new SizeF(w/renderScale,h/renderScale),renderScale,ui,side,q,page,chosen,null,1,offsets,finish,normal,original,null,Color.Empty,0,open,opening:opening);
                }
                return bitmap;
            }catch{bitmap.Dispose();throw;}finally{if(original!=null)original.Dispose();}
        }
        // Preserve the actual (premultiplied) transparent render. Only remove
        // truly empty pixels outside the silhouette; never cut device art.
        internal static Rectangle InkBounds(Bitmap image) {
            int left=image.Width,top=image.Height,right=-1,bottom=-1;
            var info=image.LockBits(new Rectangle(0,0,image.Width,image.Height),ImageLockMode.ReadOnly,PixelFormat.Format32bppPArgb);
            try{var row=new byte[image.Width*4];for(int y=0;y<image.Height;y++){
                Marshal.Copy(IntPtr.Add(info.Scan0,y*info.Stride),row,0,row.Length);
                for(int x=0;x<image.Width;x++)if(row[x*4+3]!=0){left=Math.Min(left,x);right=Math.Max(right,x);top=Math.Min(top,y);bottom=Math.Max(bottom,y);}
            }}finally{image.UnlockBits(info);}
            return right<left?new Rectangle(0,0,image.Width,image.Height):Rectangle.FromLTRB(left,top,right+1,bottom+1);
        }
        internal static RectangleF FitCentered(Rectangle viewport,SizeF content,float maxScale=float.MaxValue) {
            float z=Math.Min(maxScale,Math.Min(viewport.Width/Math.Max(1,content.Width),viewport.Height/Math.Max(1,content.Height)));
            float w=content.Width*z,h=content.Height*z;
            return new RectangleF(viewport.Left+(viewport.Width-w)/2f,viewport.Top+(viewport.Height-h)/2f,w,h);
        }
        internal static void Composite(Graphics g,Bitmap image,Rectangle source,RectangleF dest) {
            var state=g.Save();
            try{
                g.CompositingMode=CompositingMode.SourceOver;
                g.CompositingQuality=CompositingQuality.HighQuality;
                g.InterpolationMode=InterpolationMode.HighQualityBicubic;g.PixelOffsetMode=PixelOffsetMode.HighQuality;
                using(var attr=new ImageAttributes()){
                    attr.SetWrapMode(WrapMode.TileFlipXY);
                    g.DrawImage(image,new[]{new PointF(dest.Left,dest.Top),new PointF(dest.Right,dest.Top),new PointF(dest.Left,dest.Bottom)},source,GraphicsUnit.Pixel,attr);
                }
            }finally{g.Restore(state);}
        }
        static void PixelComposite(Graphics g,Bitmap image,Rectangle source,RectangleF dest){var state=g.Save();try{g.CompositingMode=CompositingMode.SourceOver;g.InterpolationMode=InterpolationMode.NearestNeighbor;g.PixelOffsetMode=PixelOffsetMode.Half;g.DrawImage(image,dest,source,GraphicsUnit.Pixel);}finally{g.Restore(state);}}
        internal RectangleF DrawFrame(Graphics g,Rectangle viewport,float q,float t,bool opening,float maxScale) {
            float z=ViewScale(viewport,maxScale);
            // Supersampled true transparent layer; a single downsampling pass
            // keeps the outline/material sharp on white or dark UI surfaces.
            float sample=ui.WidgetTheme==13?1:Math.Max(2,z*2);
            using(var image=Render(q,t,opening,sample)){
                var bounds=InkBounds(image);
                var destination=FitCentered(viewport,bounds.Size,z/sample);
                if(ui.WidgetTheme==13){if(side==DockSide.Left)destination.X=viewport.Left+(viewport.Width-envelope.Width*z)/2;else if(side==DockSide.Right)destination.X=viewport.Right-(viewport.Width-envelope.Width*z)/2-destination.Width;else if(side==DockSide.Top)destination.Y=viewport.Top+(viewport.Height-envelope.Height*z)/2;else if(side==DockSide.Bottom)destination.Y=viewport.Bottom-(viewport.Height-envelope.Height*z)/2-destination.Height;PixelComposite(g,image,bounds,destination);}else Composite(g,image,bounds,destination);return destination;
            }
        }
        internal RectangleF DrawThumbnail(Graphics g,Rectangle viewport) {
            using(var image=Render(1,1,false,ui.WidgetTheme==13?1:3)){
                Rectangle bounds=InkBounds(image);
                // Leave a small transparent gutter so interpolation never samples
                // clipped shadows or a hard edge from a neighboring card.
                bounds.Inflate(2,2);bounds.Intersect(new Rectangle(0,0,image.Width,image.Height));
                var dest=FitCentered(viewport,bounds.Size,1f);
                if(ui.WidgetTheme==13)PixelComposite(g,image,bounds,dest);else Composite(g,image,bounds,dest);return dest;
            }
        }
    }
}
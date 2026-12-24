using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows.Forms;
namespace JiGe {
 internal sealed partial class ControlPanelWindow {
    // Extract the original HD frame embedded by /win32icon. ExtractAssociatedIcon
    // only supplies the standard shell size and new Icon(small,large) cannot
    // restore pixels already discarded by that extraction.
    [DllImport("user32.dll",CharSet=CharSet.Unicode,EntryPoint="PrivateExtractIconsW")]
    static extern uint ExtractBrandIcons(string path,int index,int cx,int cy,[Out]IntPtr[] icons,[Out]uint[] iconIds,uint count,uint flags);
    [DllImport("user32.dll")]static extern bool DestroyIcon(IntPtr icon);
    internal static Bitmap OriginalBrandFrame(Icon fallback) {
        var icons=new IntPtr[1];var ids=new uint[1];
        try {
            uint count=ExtractBrandIcons(Application.ExecutablePath,0,256,256,icons,ids,1,0);
            if(count==1&&icons[0]!=IntPtr.Zero) {
                using(var native=Icon.FromHandle(icons[0]))return native.ToBitmap();
            }
        } catch(EntryPointNotFoundException){}catch(DllNotFoundException){}catch(ArgumentException){}catch(System.ComponentModel.Win32Exception){}
        finally{if(icons[0]!=IntPtr.Zero)DestroyIcon(icons[0]);}
        return fallback==null?null:fallback.ToBitmap();
    }
    internal static Bitmap CreateBrandImage(Icon fallback,int pixels) {
        using(var source=OriginalBrandFrame(fallback)){
            if(source==null)return null;
            var image=new Bitmap(Math.Max(1,pixels),Math.Max(1,pixels),PixelFormat.Format32bppPArgb);
            using(var g=Graphics.FromImage(image))using(var attrs=new ImageAttributes()){
                g.CompositingMode=CompositingMode.SourceCopy;g.InterpolationMode=InterpolationMode.HighQualityBicubic;g.PixelOffsetMode=PixelOffsetMode.HighQuality;
                attrs.SetWrapMode(WrapMode.TileFlipXY);
                g.DrawImage(source,new Rectangle(Point.Empty,image.Size),0,0,source.Width,source.Height,GraphicsUnit.Pixel,attrs);
            }
            return image;
        }
    }
 }
}
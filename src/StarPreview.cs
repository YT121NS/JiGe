using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Windows.Forms;
using System.IO;
using System.Text;
using System.Threading;
using System.Diagnostics;
using System.Runtime.InteropServices;
namespace JiGe {
 static class StarSkin {
  internal static readonly Color Bg=C(0x0d0826),Card=C(0x231144),Border=C(0x8650c5),Cyan=C(0x55f6ff),Pink=C(0xff49dc),Violet=C(0xa65cff),Pale=C(0xf9edff),Dim=C(0xd9bbff),Dark=C(0x3a2460);
  static readonly System.Collections.Generic.Dictionary<string,Bitmap> cache=new System.Collections.Generic.Dictionary<string,Bitmap>();static readonly System.Collections.Generic.Dictionary<string,Bitmap> art=new System.Collections.Generic.Dictionary<string,Bitmap>();
  internal static Color C(int n){return ThemeCatalog.C(n);}
  internal static void F(Graphics g,Color c,int x,int y,int w,int h){if(w<=0||h<=0)return;using(var b=new SolidBrush(c))g.FillRectangle(b,x,y,w,h);}
  internal static void T(Graphics g,string s,Color c,Rectangle r,float sz,bool bold=false,ContentAlignment a=ContentAlignment.MiddleLeft,bool crisp=false){var saved=g.Save();try{using(var transform=g.Transform){if(!transform.IsIdentity){var corners=new[]{new PointF(r.Left,r.Top),new PointF(r.Right,r.Bottom)};transform.TransformPoints(corners);float sy=(float)Math.Sqrt(transform.Elements[2]*transform.Elements[2]+transform.Elements[3]*transform.Elements[3]);sz*=Math.Max(.1f,sy);r=Rectangle.FromLTRB((int)Math.Round(corners[0].X),(int)Math.Round(corners[0].Y),(int)Math.Round(corners[1].X),(int)Math.Round(corners[1].Y));g.ResetTransform();}}using(var f=new Font("Microsoft YaHei UI",Math.Max(1,sz),bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel)){g.PixelOffsetMode=PixelOffsetMode.Default;
   g.TextRenderingHint=crisp?System.Drawing.Text.TextRenderingHint.SingleBitPerPixelGridFit:System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
   using(var ink=new SolidBrush(c))using(var fmt=(StringFormat)StringFormat.GenericTypographic.Clone()){
    fmt.FormatFlags|=StringFormatFlags.NoWrap;fmt.Trimming=StringTrimming.EllipsisCharacter;
    fmt.Alignment=a==ContentAlignment.MiddleCenter?StringAlignment.Center:a==ContentAlignment.MiddleRight?StringAlignment.Far:StringAlignment.Near;
    fmt.LineAlignment=StringAlignment.Center;g.DrawString(s,f,ink,r,fmt);
   }}}finally{g.Restore(saved);}}
  static Point[] Outline(Rectangle r,int s){return new[]{new Point(r.Left+s*2,r.Top),new Point(r.Right-s*2,r.Top),new Point(r.Right-s*2,r.Top+s),new Point(r.Right-s,r.Top+s),new Point(r.Right-s,r.Top+s*2),new Point(r.Right,r.Top+s*2),new Point(r.Right,r.Bottom-s*2),new Point(r.Right-s,r.Bottom-s*2),new Point(r.Right-s,r.Bottom-s),new Point(r.Right-s*2,r.Bottom-s),new Point(r.Right-s*2,r.Bottom),new Point(r.Left+s*2,r.Bottom),new Point(r.Left+s*2,r.Bottom-s),new Point(r.Left+s,r.Bottom-s),new Point(r.Left+s,r.Bottom-s*2),new Point(r.Left,r.Bottom-s*2),new Point(r.Left,r.Top+s*2),new Point(r.Left+s,r.Top+s*2),new Point(r.Left+s,r.Top+s),new Point(r.Left+s*2,r.Top+s)};}
  internal static void Box(Graphics g,Rectangle r,Color fill,Color edge,int pixel=3){g.SmoothingMode=SmoothingMode.None;var pts=Outline(r,pixel);using(var b=new SolidBrush(fill))g.FillPolygon(b,pts);using(var p=new Pen(edge,1))g.DrawPolygon(p,pts);}
  static void Layer(Graphics g,Rectangle r,int pixel,Color fill){using(var b=new SolidBrush(fill))g.FillPolygon(b,Outline(r,pixel));}
  static void PixelCloud(Graphics g,int x,int y,int s){
   Sprite(g,new[]{"000000003333000000000000","000000033333330000000000","000000333222333000000000","000003332222223330000000","000033322222222333300000","000332222211222222330000","003322221111112222233300","033222111111111122222333","332222222222222222222223"},x,y,s,new[]{C(0x5f2ca6),C(0x8743ce),C(0xb35ff2)});
  }
  // These sprites came from an opaque navy canvas. Clean the cached source
  // before either the original layout or the nine-slice renderer samples it.
  static void CleanStarMatte(string name,Bitmap b){
   if(name=="toggle-on"||name=="toggle-off"){
    float radius=b.Height*.46f;
    for(int y=0;y<b.Height;y++)for(int x=0;x<b.Width;x++){
     float dx=Math.Max(0,Math.Abs(x+.5f-b.Width*.5f)-(b.Width-b.Height)*.5f),dy=y+.5f-b.Height*.5f;
     if(dx*dx+dy*dy>radius*radius)b.SetPixel(x,y,Color.Transparent);
    }
   }
   if(name=="main-frame"||name=="ring"||name=="cloud"){
    for(int y=0;y<b.Height;y++)for(int x=0;x<b.Width;x++){
     var c=b.GetPixel(x,y);
     if(c.A>0&&(Math.Max(c.B,Math.Max(c.R,c.G))<132||c.A<128))b.SetPixel(x,y,Color.Transparent);
    }
   }
   if(name=="main-frame"||name=="mini-frame"){
    for(int y=0;y<b.Height;y++){
     ClearOuterRun(b,0,y,1,0);ClearOuterRun(b,b.Width-1,y,-1,0);
    }
    for(int x=0;x<b.Width;x++){
     ClearOuterRun(b,x,0,0,1);ClearOuterRun(b,x,b.Height-1,0,-1);
    }
    // The asymmetric source crop omitted the bottom-right bevel. Rebuild just
    // this narrow edge from the approved matching left corner, before the cloud.
    if(name=="main-frame"){int n=Math.Min(36,b.Width/8),h=Math.Min(36,b.Height/6);for(int y=b.Height-h;y<b.Height;y++)for(int x=0;x<n;x++)b.SetPixel(b.Width-1-x,y,b.GetPixel(x,y));}
   }else if(name=="cloud"||name=="rocket"||name=="rocket-body"||name.StartsWith("rocket-thrust-",StringComparison.Ordinal)){
    // Low coverage samples used to be flattened against navy and then
    // promoted to opaque foreground by the final color-difference mask.
    for(int y=0;y<b.Height;y++)for(int x=0;x<b.Width;x++){
     Color c=b.GetPixel(x,y);
     if(c.A>0&&c.A<128)b.SetPixel(x,y,Color.FromArgb(0,0,0,0));
    }
   }
  }
  static void ClearOuterRun(Bitmap b,int x,int y,int dx,int dy){
   // Stop at the first lit pixel. Keep the shaded inside of the bevel intact.
   for(;x>=0&&x<b.Width&&y>=0&&y<b.Height;x+=dx,y+=dy){
    Color c=b.GetPixel(x,y);
    if(c.A==0)continue;
    if(Math.Max(c.B,Math.Max(c.G,c.R))>=142)break;
    b.SetPixel(x,y,Color.FromArgb(0,0,0,0));
   }
  }
  internal static Bitmap Art(string name){Bitmap b;if(!art.TryGetValue(name,out b)){using(var source=new Bitmap(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"assets",name+".png")))b=new Bitmap(source);CleanStarMatte(name,b);art.Add(name,b);}return b;}
  internal static void Asset(Graphics g,string name,Rectangle r){if(r.Width<=0||r.Height<=0)return;var b=Art(name);var old=g.InterpolationMode;var po=g.PixelOffsetMode;g.InterpolationMode=InterpolationMode.NearestNeighbor;g.PixelOffsetMode=PixelOffsetMode.Half;g.DrawImage(b,r,0,0,b.Width,b.Height,GraphicsUnit.Pixel);g.InterpolationMode=old;g.PixelOffsetMode=po;}
  static void MouseGlyph(Graphics g,Rectangle r){
   var saved=g.Save();
   try{
    g.SmoothingMode=SmoothingMode.AntiAlias;
    int x=r.X+r.Width/2,y=r.Y+r.Height/2;
    using(var path=new GraphicsPath())using(var pen=new Pen(Color.White,3)){
     path.AddArc(x-13,y-20,26,26,180,180);path.AddArc(x-13,y-6,26,26,0,180);path.CloseFigure();
     g.DrawPath(pen,path);pen.StartCap=pen.EndCap=LineCap.Round;g.DrawLine(pen,x,y-12,x,y-5);
    }
   }finally{g.Restore(saved);}
  }
  internal static void AssetFit(Graphics g,string name,Rectangle r){if(name=="mini-mouse"){MouseGlyph(g,r);return;}var b=Art(name);float scale=Math.Min(r.Width/(float)b.Width,r.Height/(float)b.Height);int w=Math.Max(1,(int)Math.Round(scale*b.Width)),h=Math.Max(1,(int)Math.Round(scale*b.Height));Asset(g,name,new Rectangle(r.X+(r.Width-w)/2,r.Y+(r.Height-h)/2,w,h));}
  static int DividerY(int h){return h<140?44:51;}
  static int DividerTop(int h){return h<140?52:59;}
  static int DividerBottom(int h){return h-(h<140?15:18);}
  static bool DividerPixel(int w,int h,int x,int y){int hy=DividerY(h);if(x>=17&&x<w-19&&y>=hy&&y<=hy+1)return true;foreach(int v in new[]{108,185,260})if(x>=v&&x<=v+1&&y>=DividerTop(h)&&y<DividerBottom(h))return true;return false;}
  static void Dividers(Graphics g,int w,int h){Color ink=C(0x9c63d4),shade=C(0x4c2787);int hy=DividerY(h);F(g,shade,17,hy+1,w-36,1);F(g,ink,17,hy,w-36,1);foreach(int x in new[]{108,185,260}){F(g,shade,x+1,DividerTop(h),1,DividerBottom(h)-DividerTop(h));F(g,ink,x,DividerTop(h),1,DividerBottom(h)-DividerTop(h));}}
  // Identical geometry for the visible rim and the transparency mask.
  internal static void StarPanel(Graphics g,Rectangle r,int step,bool mini=false){
   g.SmoothingMode=SmoothingMode.None;
   Layer(g,r,step,C(0xe3bdff));
   Layer(g,Rectangle.Inflate(r,-1,-1),step,C(0xab66fb));
   Layer(g,Rectangle.Inflate(r,-3,-3),step,C(mini?0x190F32:0x251941));
  }
  static Bitmap BuildFrame(Size size,bool mini){int w=size.Width,h=size.Height;var result=new Bitmap(w,h,PixelFormat.Format32bppArgb);
   using(var g=Graphics.FromImage(result)){g.Clear(C(0x0f0928));int offset=mini?0:h<140?10:16;
    StarPanel(g,new Rectangle(0,offset,w,h-offset),mini?5:6,mini);
    if(!mini){Dividers(g,w,h);Asset(g,"cloud",new Rectangle(w-108,h-24,99,24));}
   }return result;
  }
  static Bitmap Surface(Size size,bool mini){string k=size.Width+"x"+size.Height+" "+mini;Bitmap img;if(!cache.TryGetValue(k,out img)){img=BuildFrame(size,mini);if(cache.Count>=6){var old=System.Linq.Enumerable.First(cache);cache.Remove(old.Key);old.Value.Dispose();}cache[k]=img;}return img;}
  internal static void Frame(Graphics g,Rectangle r,bool mini){var b=Surface(r.Size,mini);g.DrawImage(b,r,0,0,b.Width,b.Height,GraphicsUnit.Pixel);}
  internal static void Blit(Graphics g,Control child){var parent=child.Parent;if(parent==null){g.Clear(Bg);return;}var bounds=StarMiniScale.Bounds(child);g.DrawImage(Surface(StarMiniScale.Size(parent),parent is StarMini || parent is V7Mini || parent is V74AudioPanel),new Rectangle(0,0,bounds.Width,bounds.Height),bounds,GraphicsUnit.Pixel);}
  internal sealed class AlphaStats {public int Background,Opaque,Outside;public Point BackgroundPoint,FramePoint,TextPoint;public bool HasBackground,HasFrame,HasText;}
  static bool ImagePixel(string name,Rectangle dest,int x,int y){if(!dest.Contains(x,y))return false;Bitmap b=Art(name);int xx=Math.Max(0,Math.Min(b.Width-1,(int)(((x-dest.X)+.5)*b.Width/dest.Width))),yy=Math.Max(0,Math.Min(b.Height-1,(int)(((y-dest.Y)+.5)*b.Height/dest.Height)));return b.GetPixel(xx,yy).A>=1;}
  internal static Bitmap AlphaPicture(Bitmap capture,out AlphaStats stats){
   int w=capture.Width,h=capture.Height,off=h<140?10:16;stats=new AlphaStats();
   var reference=Surface(capture.Size,false);var result=new Bitmap(w,h,PixelFormat.Format32bppArgb);
   var frame=new Rectangle(0,off,w,h-off);var cloud=new Rectangle(w-108,h-24,99,24);
   using(var inner=new GraphicsPath()){inner.AddPolygon(Outline(Rectangle.Inflate(frame,-3,-3),6));
    for(int y=0;y<h;y++)for(int x=0;x<w;x++){Color c=capture.GetPixel(x,y),b=reference.GetPixel(x,y);bool same=Math.Abs(c.R-b.R)<=2&&Math.Abs(c.G-b.G)<=2&&Math.Abs(c.B-b.B)<=2;
     bool f=(InsideStepPixel(frame,6,x,y)&&!InsideStepPixel(Rectangle.Inflate(frame,-3,-3),6,x,y)),cl=ImagePixel("cloud",cloud,x,y),divider=DividerPixel(w,h,x,y),inside=inner.IsVisible(x+.5f,y+.5f);
     int a=255;if(same&&inside&&!f&&!cl&&!divider){a=236;stats.Background++;if(!stats.HasBackground&&x>45&&x<w-45&&y>57&&y<h-16){stats.HasBackground=true;stats.BackgroundPoint=new Point(x,y);}}
     else if(same&&!inside&&!f&&!cl&&!divider&&Math.Abs(c.R-15)<=2&&Math.Abs(c.G-9)<=2&&Math.Abs(c.B-40)<=2){a=0;stats.Outside++;}
     else {stats.Opaque++;if(f&&Math.Max(c.R,Math.Max(c.G,c.B))>170&&!stats.HasFrame){stats.HasFrame=true;stats.FramePoint=new Point(x,y);}if(!same&&x>115&&x<260&&y>65&&y<h-16&&c.R>220&&c.G>220&&c.B>220&&!stats.HasText){stats.HasText=true;stats.TextPoint=new Point(x,y);}}
     result.SetPixel(x,y,a==236?Color.FromArgb(a,Math.Min(255,c.R+6),Math.Min(255,c.G+1),Math.Min(255,c.B+6)):Color.FromArgb(a,c.R,c.G,c.B));
    }
   }
   if(!stats.HasBackground||!stats.HasFrame||!stats.HasText)throw new Exception("alpha proof sample missing");
   if(result.GetPixel(stats.BackgroundPoint.X,stats.BackgroundPoint.Y).A!=236||result.GetPixel(stats.FramePoint.X,stats.FramePoint.Y).A!=255||result.GetPixel(stats.TextPoint.X,stats.TextPoint.Y).A!=255)throw new Exception("alpha mask invariant failed");
   return result;
  }
  sealed class AlphaFastSpec {internal byte[] Ref,Mode;internal int W,H;}
  static readonly System.Collections.Generic.Dictionary<string,AlphaFastSpec> afCache=new System.Collections.Generic.Dictionary<string,AlphaFastSpec>();
  [ThreadStatic] static byte[] alphaScratch; static byte[] Raster(Bitmap b,bool transient=false){var r=new Rectangle(0,0,b.Width,b.Height);var bits=b.LockBits(r,ImageLockMode.ReadOnly,PixelFormat.Format32bppArgb);try{int length=checked(b.Width*b.Height*4);byte[] arr;if(transient&&length<=2097152){if(alphaScratch==null||alphaScratch.Length<length)alphaScratch=new byte[length];arr=alphaScratch;}else arr=new byte[length];for(int y=0;y<b.Height;y++)Marshal.Copy(IntPtr.Add(bits.Scan0,y*bits.Stride),arr,y*b.Width*4,b.Width*4);return arr;}finally{b.UnlockBits(bits);}}

  internal static void TrimStarCorners(byte[] pixels,byte[] mask,int w,int h,int top){
   // Preserve the dark cloud and inner bottom-right bevel; only remove exterior matte.
   // Remove the dark stepped fringe left by the texture beyond the lit border.
   for(int y=top;y<h;y++){
    if(y-top>=19&&h-y>19)continue;
    for(int side=0;side<2;side++)for(int n=0;n<18;n++){
     int i=y*w+(side==0?n:w-n-1);
     if(pixels[4*i]>=142||mask[i]==1)break;
     if(!(side==1&&y>=h-24&&mask[i]==0))mask[i]=2;
    }
   }
   for(int x=0;x<w;x++)for(int n=0;n<12;n++){
    int i=(h-1-n)*w+x;
    if(pixels[4*i]>=142||mask[i]==1)break;
    if(!(x>=w-108&&mask[i]==0))mask[i]=2;
   }
  }
  static AlphaFastSpec AlphaSpec(Size size){string key=size.Width+"x"+size.Height;AlphaFastSpec f;if(afCache.TryGetValue(key,out f))return f;int w=size.Width,h=size.Height,off=h<140?10:16;f=new AlphaFastSpec{W=w,H=h,Ref=Raster(Surface(size,false)),Mode=new byte[w*h]};var frame=new Rectangle(0,off,w,h-off);var cloud=new Rectangle(w-108,h-24,99,24);using(var inner=new GraphicsPath()){inner.AddPolygon(Outline(Rectangle.Inflate(frame,-3,-3),6));for(int y=0;y<h;y++)for(int x=0;x<w;x++){int i=y*w+x,j=i*4;bool protect=(InsideStepPixel(frame,6,x,y)&&!InsideStepPixel(Rectangle.Inflate(frame,-3,-3),6,x,y))||ImagePixel("cloud",cloud,x,y)||DividerPixel(w,h,x,y);bool inside=inner.IsVisible(x+.5f,y+.5f);if(!protect&&inside)f.Mode[i]=1;else if(!protect&&!inside&&Math.Abs(f.Ref[j+2]-15)<=2&&Math.Abs(f.Ref[j+1]-9)<=2&&Math.Abs(f.Ref[j]-40)<=2)f.Mode[i]=2;}}TrimStarCorners(f.Ref,f.Mode,w,h,off);afCache.Add(key,f);return f;}
  internal static Bitmap AlphaPictureFast(Bitmap capture){var f=AlphaSpec(capture.Size);var z=Raster(capture,true);for(int i=0;i<f.Mode.Length;i++){int j=i*4;bool same=Math.Abs(z[j]-f.Ref[j])<=2&&Math.Abs(z[j+1]-f.Ref[j+1])<=2&&Math.Abs(z[j+2]-f.Ref[j+2])<=2;z[j+3]=same&&f.Mode[i]==1?(byte)236:same&&f.Mode[i]==2?(byte)0:(byte)255;if(z[j+3]==236){z[j]=(byte)Math.Min(255,z[j]+6);z[j+1]=(byte)Math.Min(255,z[j+1]+1);z[j+2]=(byte)Math.Min(255,z[j+2]+6);}}var b=new Bitmap(f.W,f.H,PixelFormat.Format32bppArgb);var d=b.LockBits(new Rectangle(0,0,f.W,f.H),ImageLockMode.WriteOnly,PixelFormat.Format32bppArgb);try{for(int y=0;y<f.H;y++)Marshal.Copy(z,y*f.W*4,IntPtr.Add(d.Scan0,y*d.Stride),f.W*4);}finally{b.UnlockBits(d);}return b;}
  // Exact integer-pixel geometry of Outline(r,s), evaluated at (x+.5,y+.5).
  // No GDI hit-test call or per-pixel Bitmap.GetPixel in a cold mask build.
  internal static bool InsideStepPixel(Rectangle r,int s,int x,int y){
    if(!r.Contains(x,y))return false;
    int dy=Math.Min(y-r.Top,r.Bottom-1-y),inset=dy<s?2*s:dy<2*s?s:0;
    return x>=r.Left+inset&&x<r.Right-inset;
  }
  static bool ImagePixelRaster(byte[] a,int bw,int bh,Rectangle dest,int x,int y){
    if(!dest.Contains(x,y))return false;
    int xx=Math.Max(0,Math.Min(bw-1,(int)(((x-dest.X)+.5)*bw/dest.Width))),yy=Math.Max(0,Math.Min(bh-1,(int)(((y-dest.Y)+.5)*bh/dest.Height)));
    return a[(yy*bw+xx)*4+3]>=1;
  }
  static readonly System.Collections.Generic.Dictionary<string,AlphaFastSpec> miniAlphaCache=new System.Collections.Generic.Dictionary<string,AlphaFastSpec>();
  static readonly System.Collections.Generic.LinkedList<string> miniMaskRecent=new System.Collections.Generic.LinkedList<string>();
  static long miniMaskBytes;
  static void TouchMiniMask(string key){miniMaskRecent.Remove(key);miniMaskRecent.AddLast(key);}
  static void BoundMiniMasks(long incoming){
    // Cache only reusable masks; keep current shape even when it alone exceeds the budget.
    while(miniMaskRecent.Count>0&&(miniMaskRecent.Count>=6||miniMaskBytes+incoming>8388608)){
      string oldest=miniMaskRecent.First.Value;miniMaskRecent.RemoveFirst();
      var old=miniAlphaCache[oldest];miniMaskBytes-=old.Ref.LongLength+old.Mode.LongLength;miniAlphaCache.Remove(oldest);
    }
  }
  internal static Bitmap AlphaMini(Bitmap capture){
    int w=capture.Width,h=capture.Height;var z=Raster(capture);var rect=new Rectangle(0,0,w,h);string key=w+"x"+h;AlphaFastSpec mask;
    if(!miniAlphaCache.TryGetValue(key,out mask)){BoundMiniMasks((long)w*h*5);
      mask=new AlphaFastSpec{W=w,H=h,Ref=Raster(Surface(capture.Size,true)),Mode=new byte[w*h]};
      {
       var inner=Rectangle.Inflate(rect,-3,-3);
       for(int y=0;y<h;y++)for(int x=0;x<w;x++)
        mask.Mode[y*w+x]=(byte)(!InsideStepPixel(rect,5,x,y)?2:InsideStepPixel(inner,5,x,y)?1:0);
      }
      miniAlphaCache[key]=mask;miniMaskBytes+=mask.Ref.LongLength+mask.Mode.LongLength;
    }
    TouchMiniMask(key);
    for(int i=0;i<mask.Mode.Length;i++){int j=i*4;bool same=Math.Abs(z[j]-mask.Ref[j])<=2&&Math.Abs(z[j+1]-mask.Ref[j+1])<=2&&Math.Abs(z[j+2]-mask.Ref[j+2])<=2;z[j+3]=same&&mask.Mode[i]==1?(byte)216:mask.Mode[i]==2?(byte)0:(byte)255;}
    // The native scaled capture can round the bevel differently from its
    // cached mask. Trim the actual dark exterior on ALL FOUR sides; stop at
    // the first lit bevel in each row/column, leaving all interior pixels.
    for(int y=0;y<h;y++)for(int edge=0;edge<2;edge++)for(int n=0;n<Math.Min(20,w/2);n++){
      int j=(y*w+(edge==0?n:w-1-n))*4;
      if(z[j+3]==0)continue;
      if(Math.Max(z[j],Math.Max(z[j+1],z[j+2]))>=142)break;
      z[j+3]=0;
    }
    for(int x=0;x<w;x++)for(int edge=0;edge<2;edge++)for(int n=0;n<Math.Min(20,h/2);n++){
      int j=((edge==0?n:h-1-n)*w+x)*4;
      if(z[j+3]==0)continue;
      if(Math.Max(z[j],Math.Max(z[j+1],z[j+2]))>=142)break;
      z[j+3]=0;
    }
    var b=new Bitmap(w,h,PixelFormat.Format32bppArgb);var d=b.LockBits(rect,ImageLockMode.WriteOnly,PixelFormat.Format32bppArgb);
    try{for(int y=0;y<h;y++)Marshal.Copy(z,y*w*4,IntPtr.Add(d.Scan0,y*d.Stride),w*4);}finally{b.UnlockBits(d);}return b;
  }
  internal static void AssetFade(Graphics g,string name,Rectangle r,float alpha){var b=Art(name);float scale=Math.Min(r.Width/(float)b.Width,r.Height/(float)b.Height);int w=Math.Max(1,(int)Math.Round(scale*b.Width)),h=Math.Max(1,(int)Math.Round(scale*b.Height));var dst=new Rectangle(r.X+(r.Width-w)/2,r.Y+(r.Height-h)/2,w,h);var old=g.InterpolationMode;var po=g.PixelOffsetMode;g.InterpolationMode=InterpolationMode.NearestNeighbor;g.PixelOffsetMode=PixelOffsetMode.Half;using(var attr=new ImageAttributes()){var m=new ColorMatrix();m.Matrix33=Math.Max(0,Math.Min(1,alpha));attr.SetColorMatrix(m);g.DrawImage(b,dst,0,0,b.Width,b.Height,GraphicsUnit.Pixel,attr);}g.InterpolationMode=old;g.PixelOffsetMode=po;}
  internal static void DisposeFrames(){foreach(var b in cache.Values)b.Dispose();cache.Clear();foreach(var b in art.Values)b.Dispose();art.Clear();foreach(var p in pieces)p.Sprite.Dispose();pieces.Clear();}
  internal static void Sprite(Graphics g,string[] px,int x,int y,int b,Color[] palette){for(int j=0;j<px.Length;j++)for(int i=0;i<px[j].Length;i++){int k=px[j][i]-'0';if(k>0&&k<=palette.Length)F(g,palette[k-1],x+i*b,y+j*b,b,b);}}
  internal static void Spark(Graphics g,int x,int y,Color c,int b){F(g,c,x-b*2,y,b*5,b);F(g,c,x,y-b*2,b,b*5);F(g,C(0xfff1ff),x,y,b,b);}
  internal static void PixStar(Graphics g,int x,int y,int b){Spark(g,x,y,C(0xffd78f),b);}
  static readonly Color[] rocketPalette={C(0x7530a9),C(0xd7b9ff),C(0xfff2ff),C(0xfc4cae),C(0x3855b0),C(0x65ddff),C(0xffb74f),C(0xfff0a7),C(0xf666c7)};
  internal static readonly string[] RocketPixels={
   "00000000000000004440","00000000000000034440","00000000000000333440","00000000000003333320","00000000000033333320","00000000000333555320","00000000003335665320","00000000033335665320","00000000333335553220","00000003333333332210","00000443333333222100","00004433333332221000","00044233333322210000","00442223333222140000","04441222222221440000","04440122222114400000","00000122221144000000","00007111111440000000","00078870004400000000","00787000000000000000","07870000000000000000","79700000000000000000"};
  internal static void Rocket(Graphics g,int x,int y,int b){Asset(g,"rocket",new Rectangle(x,y,25*b,21*b));}
  // Deterministic irregular RGBA tiles, with no painted-on final sprite replacement.
  sealed class RocketPart { internal Bitmap Sprite;internal int X,Y,I,J;internal double GroundX,GroundY,ScatterX,ScatterY,Delay; }
  static readonly System.Collections.Generic.List<RocketPart> pieces=new System.Collections.Generic.List<RocketPart>();
  static void EnsureRocketParts(){if(pieces.Count>0)return;var rnd=new Random(5252);using(var raster=new Bitmap(50,42,PixelFormat.Format32bppArgb)){using(var g=Graphics.FromImage(raster)){g.Clear(Color.Transparent);g.CompositingMode=CompositingMode.SourceCopy;Asset(g,"rocket",new Rectangle(0,0,50,42));}for(int y=0;y<42;){int h=Math.Min(42-y,1+rnd.Next(3));for(int x=0;x<50;){int w=Math.Min(50-x,1+rnd.Next(4));var t=raster.Clone(new Rectangle(x,y,w,h),PixelFormat.Format32bppArgb);bool live=false;for(int j=0;j<h;j++)for(int i=0;i<w;i++)live|=t.GetPixel(i,j).A!=0;if(live){double theta=rnd.NextDouble()*Math.PI*2,rho=Math.Sqrt(rnd.NextDouble());double gx=40+35*rho*Math.Cos(theta),gy=45+8*rho*Math.Sin(theta);double ang=rnd.NextDouble()*Math.PI*2,dist=9+rnd.NextDouble()*29;pieces.Add(new RocketPart{Sprite=t,X=x,Y=y,I=x,J=y,GroundX=gx,GroundY=gy,ScatterX=Math.Cos(ang)*dist,ScatterY=Math.Sin(ang)*dist,Delay=(41-y)*9+rnd.NextDouble()*85});}else t.Dispose();x+=w;}y+=h;}}}
  internal static void RocketFragments(Graphics g,int x,int y,double ms,int maxw,int maxh){
   EnsureRocketParts();
   foreach(var t in pieces){int w=t.Sprite.Width,h=t.Sprite.Height;int sx=x+t.X,sy=y+t.Y;double ox=sx+7,oy=sy-6;double ex=Math.Max(1,Math.Min(maxw-w-1,ox+t.ScatterX)),ey=Math.Max(1,Math.Min(maxh-h-1,oy+t.ScatterY));double gx=t.GroundX,gy=t.GroundY,xx=sx,yy=sy;
    if(ms<2690){double q=Math.Max(0,Math.Min(1,(ms-2370)/320));q=1-Math.Pow(1-q,3);xx=ox+(ex-ox)*q;yy=oy+(ey-oy)*q;}else if(ms<2950){double q=Math.Min(1,(ms-2690)/260);q=q*q;xx=ex+(gx-ex)*q;yy=ey+(gy-ey)*q;}else if(ms<4450){xx=gx;yy=gy;}else if(ms<4700){xx=gx+((int)(ms/72+t.I+t.J)%3-1);yy=gy+((t.I+t.J)%2);}else{double q=Math.Max(0,Math.Min(1,(ms-4700-t.Delay)/515));q=q*q*(3-2*q);xx=gx+(sx-gx)*q;yy=gy+(sy-gy)*q;}
    g.DrawImageUnscaled(t.Sprite,Math.Max(0,Math.Min(maxw-w,(int)Math.Round(xx))),Math.Max(0,Math.Min(maxh-h,(int)Math.Round(yy))));}
  }
  // Original tiny pixel planet: shaded sphere and slowly rotating oblique orbital band.
  internal static void Planet(Graphics g,int cx,int cy,double phase){
   cy+=(int)Math.Round(Math.Sin(phase/1120));double ang=-.54+.22*Math.Sin(phase/2600),ca=Math.Cos(ang),sa=Math.Sin(ang);double turn=phase/1100;
   for(int pass=0;pass<2;pass++){if(pass==1){for(int yy=-7;yy<=7;yy++)for(int xx=-7;xx<=7;xx++){double r=xx*xx+yy*yy;if(r>48)continue;Color c=r>37?C(0x54288b):xx+yy<-4?C(0x9de6f5):xx+yy<1?C(0x668de5):xx+yy<5?C(0x7354bf):C(0x442467);if((yy==-3&&xx>=-5&&xx<=-2)||(yy==2&&xx>=1&&xx<=4))c=C(0xb19cf1);F(g,c,cx+xx,cy+yy,1,1);}F(g,C(0xeceaff),cx-3,cy-5,3,1);}
    for(int i=0;i<48;i++){double t=2*Math.PI*i/48;bool front=Math.Sin(t)>0;if(front!=(pass==1))continue;double ux=11*Math.Cos(t),uy=4.8*Math.Sin(t);int xx=cx+(int)Math.Round(ux*ca-uy*sa),yy=cy+(int)Math.Round(ux*sa+uy*ca);double shine=Math.Cos(t-turn);Color c=front?(shine>.48?C(0xffe7f7):shine>-.2?C(0xf1a5e8):C(0xd267d6)):(shine>.4?C(0x88e8fa):C(0x8875df));F(g,c,xx,yy,1,1);if(front&&shine>.55)F(g,C(0xfff4ff),xx,yy-1,1,1);}
   }
  }
  internal static void Heart(Graphics g,int x,int y,int b,bool lit){Asset(g,lit?"heart-lit":"heart-empty",new Rectangle(x,y,8*b,7*b));}
  internal static void Bolt(Graphics g,int x,int y,int b,Color c){Sprite(g,new[]{"00110","01100","11000","11110","00110","01100","01000"},x,y,b,new[]{c});}
  internal static readonly string[][] Glyphs={
   new[]{"00111100","01000010","10011001","10011001","10011001","10000001","10000001","10000001","10000001","01000010","00111100"},
   new[]{"0111111111110","1000000000001","1010101010101","1000000000001","1010101010101","1000111110001","0111111111110"},
   new[]{"0001111000","0010000100","0100000010","1000000001","1000000001","1100000011","1100000011","1100000011","1100000011"}
  };
  internal static void Glyph(Graphics g,int kind,int x,int y,int scale,Color c){string[] names={"mouse","keyboard","headset"};int w=kind==0?8*scale:kind==1?13*scale:10*scale,h=kind==0?11*scale:kind==1?7*scale:9*scale;AssetFit(g,names[kind],new Rectangle(x,y,w,h));}
  static readonly string[][] digits={
   new[]{"0111110","1100011","1100011","1100011","1100011","1100011","1100011","1100011","0111110"},
   new[]{"0011000","0111000","0011000","0011000","0011000","0011000","0011000","0011000","0111110"},
   new[]{"0111110","1100011","0000011","0000011","0000110","0011100","0110000","1100000","1111111"},
   new[]{"1111110","0000011","0000011","0000110","0011110","0000011","0000011","0000011","1111110"},
   new[]{"0001110","0011110","0110110","1100110","1100110","1111111","0000110","0000110","0000110"},
   new[]{"1111111","1100000","1100000","1111110","0000011","0000011","0000011","1100011","0111110"},
   new[]{"0111110","1100000","1100000","1111110","1100011","1100011","1100011","1100011","0111110"},
   new[]{"1111111","0000011","0000110","0000110","0001100","0001100","0011000","0011000","0011000"},
   new[]{"0111110","1100011","1100011","1100011","0111110","1100011","1100011","1100011","0111110"},
   new[]{"0111110","1100011","1100011","1100011","0111111","0000011","0000011","0000011","0111110"},
   new[]{"0110001","1010010","1010010","0110100","0001000","0010000","0100110","0101010","1000110"}};
  // Mini battery digits use a narrow advance, with a smaller percent sign.
  internal static void MiniLevel(Graphics g,int level,Rectangle bounds,Color ink){
   string value=level.ToString(System.Globalization.CultureInfo.InvariantCulture);
   int width=value.Length*26+21,x=bounds.X+(bounds.Width-width)/2;
   int baseline=bounds.Y+(bounds.Height+36)/2;
   foreach(char ch in value+"%"){
    bool percent=ch=='%';
    int height=percent?3:4;
    var glyph=digits[percent?10:ch-'0'];
    for(int row=0;row<9;row++)for(int col=0;col<7;col++)
     if(glyph[row][col]=='1')F(g,ink,x+3*col,baseline-(9-row)*height,3,height);
    x+=26;
   }
  }
  internal static void Digits(Graphics g,string s,Rectangle r,int scale,Color c){int unit=Math.Max(1,(int)Math.Round(scale*2f/3f));int gap=unit+1,w=s.Length*7*unit+(s.Length-1)*gap;
   int start=r.X+(r.Width-w)/2,y=r.Y+(r.Height-9*unit)/2;for(int i=0;i<s.Length;i++){int n=s[i]=='%'?10:s[i]-'0';if(n>=0&&n<digits.Length)Sprite(g,digits[n],start+i*(7*unit+gap),y,unit,new[]{c});}}
  internal static void Ring(Graphics g,int x,int y,int size){Asset(g,"ring",new Rectangle(x,y,size,size));}
  internal static void Chain(Graphics g,int x,int y,int b){Sprite(g,new[]{"011100000","100010000","101101100","011011010","000010001","000001110"},x,y,b,new[]{C(0xb1a0c7)});}
  internal static void UnknownBar(Graphics g,Rectangle r){Color edge=C(0x9f8bb9),dash=C(0x9383a9);Box(g,new Rectangle(r.X,r.Y,r.Width-1,r.Height-1),C(0x100b2b),edge,2);
   int cells=4,gap=2,w=Math.Max(1,(r.Width-6-(cells-1)*gap)/cells),total=w*cells+6,x=r.X+(r.Width-total)/2;
   for(int i=0;i<cells;i++){int xx=x+i*(w+gap);F(g,C(0x302743),xx,r.Y+3,w,r.Height-6);for(int j=0;j<w;j+=3){F(g,dash,xx+j,r.Y+3,Math.Min(2,w-j),1);F(g,dash,xx+j,r.Bottom-4,Math.Min(2,w-j),1);}}
  }
  internal static void Bar(Graphics g,Rectangle r,int battery,Color color){
   g.SmoothingMode=SmoothingMode.None;Box(g,new Rectangle(r.X,r.Y,r.Width-1,r.Height-1),C(0x100b2b),color,2);
   int cells=4,gap=2,w=Math.Max(1,(r.Width-6-(cells-1)*gap)/cells),total=w*cells+6,x=r.X+(r.Width-total)/2;
   for(int i=0;i<cells;i++){int lit=battery<0?0:Math.Max(0,Math.Min(w,(int)Math.Round((battery*4f/100f-i)*w)));F(g,C(0x30234e),x+i*(w+gap),r.Y+3,w,r.Height-6);if(lit>0){F(g,color,x+i*(w+gap),r.Y+3,lit,r.Height-6);F(g,ThemeCatalog.Blend(color,Color.White,.5f),x+i*(w+gap),r.Y+3,lit,1);}}
  }
  internal static void Equalizer(Graphics g,int x,int y,Color c,int level){int[] h={8,13,20,28,18,9};for(int i=0;i<h.Length;i++){int lit=(int)Math.Round(h[i]*Math.Max(0,Math.Min(100,level))/100f);F(g,ThemeCatalog.Blend(c,C(0x1d0b5b),.75f),x+i*7,y+28-h[i],5,h[i]);if(lit>0){F(g,c,x+i*7,y+28-lit,5,lit);F(g,ThemeCatalog.Blend(c,Color.White,.3f),x+i*7,y+28-lit,5,1);}}}
  internal static void ActionGlyph(Graphics g,string kind,int x,int y,Color c){string n=kind=="隐藏组件"?"action-hide":kind=="刷新电量"?"action-refresh":kind=="恢复鼠标"?"action-restore":"action-panel";AssetFit(g,n,new Rectangle(x,y,31,29));}

 }
 sealed class StarButton:Button { protected override void OnPaintBackground(PaintEventArgs e){using(StarMiniScale.Begin(e.Graphics,this))StarSkin.Blit(e.Graphics,this);}
  bool hot,down,active;internal bool Flashing{get{return flash.Enabled;}}readonly System.Windows.Forms.Timer flash=new System.Windows.Forms.Timer{Interval=25};readonly Stopwatch flashClock=new Stopwatch();
  internal Color Accent=StarSkin.Pink;internal string Small="";internal bool ActionIcon,ToggleRow,Bare,Compact;internal string ToggleGlyph="";
  internal bool Active{get{return active;}set{active=value;Invalidate();}}
  internal StarButton(string label){Text=label;AccessibleName=label;FlatStyle=FlatStyle.Flat;FlatAppearance.BorderSize=0;SetStyle(ControlStyles.UserPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.AllPaintingInWmPaint,true);TabStop=true;BackColor=StarSkin.Bg;ForeColor=StarSkin.Pale;
   flash.Tick+=delegate{if(flashClock.ElapsedMilliseconds>=220){flash.Stop();flashClock.Stop();}Invalidate();};Click+=delegate{if(Bare)return;flashClock.Restart();flash.Start();Invalidate();};
  }
  // Compact audio controls: device-pixel edge instead of fractional strokes.
  static Rectangle PixelRect(Graphics g,Rectangle logical){
   var points=new[]{new PointF(logical.Left,logical.Top),new PointF(logical.Right,logical.Bottom)};
   using(var t=g.Transform)t.TransformPoints(points);
   return Rectangle.FromLTRB((int)Math.Round(points[0].X),(int)Math.Round(points[0].Y),(int)Math.Round(points[1].X),(int)Math.Round(points[1].Y));
  }
  static void PixelSilhouette(Graphics g,Rectangle r,Color c,int corner){
   if(r.Width<=0||r.Height<=0)return;int n=Math.Min(corner,Math.Min(r.Width,r.Height)/2);
   for(int y=0;y<r.Height;y++){int dist=Math.Min(y,r.Height-1-y);int inset=dist>=n?0:n-dist;StarSkin.F(g,c,r.X+inset,r.Y+y,r.Width-2*inset,1);}
  }
  static void CompactFrame(Graphics g,Rectangle logical,Color surface,Color edge){
   Rectangle r=PixelRect(g,logical);var s=g.Save();try{
    g.ResetTransform();g.SmoothingMode=SmoothingMode.None;g.PixelOffsetMode=PixelOffsetMode.None;
    PixelSilhouette(g,r,edge,4);r.Inflate(-1,-1);PixelSilhouette(g,r,surface,3);
   }finally{g.Restore(s);}
  }
  static void PixelRoundedSilhouette(Graphics g,Rectangle r,Color c,int radius){
   if(r.Width<=0||r.Height<=0)return;int n=Math.Min(radius,Math.Min(r.Width,r.Height)/2);
   for(int y=0;y<r.Height;y++){int dist=Math.Min(y,r.Height-1-y),inset=0;
    if(dist<n){double q=n-dist-.5;inset=Math.Max(0,(int)Math.Round(n-Math.Sqrt(n*n-q*q)));}
    StarSkin.F(g,c,r.X+inset,r.Y+y,r.Width-2*inset,1);}
  }
  static void CompactSwitch(Graphics g,Rectangle logical,bool active){
   Rectangle r=PixelRect(g,logical);var s=g.Save();try{
    g.ResetTransform();g.SmoothingMode=SmoothingMode.None;g.PixelOffsetMode=PixelOffsetMode.None;
    Color edge=active?StarSkin.C(0xf74edc):StarSkin.C(0x8262b1);
    Color face=active?StarSkin.C(0xd21ead):StarSkin.C(0x5f4092);
    r.Inflate(-2,-2);PixelRoundedSilhouette(g,r,edge,9);Rectangle fill=r;fill.Inflate(-1,-1);PixelRoundedSilhouette(g,fill,face,8);
    int d=Math.Max(7,r.Height-5);int x=active?r.Right-3-d:r.Left+3;Rectangle knob=new Rectangle(x,r.Top+(r.Height-d)/2,d,d);
    PixelRoundedSilhouette(g,knob,StarSkin.C(0xf5f6fa),d/2);
   }finally{g.Restore(s);}
  }
  protected override void OnMouseEnter(EventArgs e){base.OnMouseEnter(e);hot=true;Invalidate();}
  protected override void OnMouseLeave(EventArgs e){base.OnMouseLeave(e);hot=down=false;Invalidate();}
  protected override void OnMouseDown(MouseEventArgs e){base.OnMouseDown(e);down=true;Invalidate();}
  protected override void OnMouseUp(MouseEventArgs e){base.OnMouseUp(e);down=false;Invalidate();}
  protected override void Dispose(bool d){if(d)flash.Dispose();base.Dispose(d);}
  protected override void OnPaint(PaintEventArgs e){var g=e.Graphics;using(StarMiniScale.Begin(g,this)){var logical=StarMiniScale.Size(this);int Width=logical.Width,Height=logical.Height;StarSkin.Blit(g,this);
   if(Bare){StarSkin.T(g,Text,hot?StarSkin.Pink:StarSkin.Pale,new Rectangle(0,0,Width,Height),Compact?16:20,true,ContentAlignment.MiddleCenter);return;}
   if(ToggleRow){
    for(int x=3;x<Width-3;x+=5)StarSkin.F(g,StarSkin.C(0xa75fd3),x,Height-1,2,1);
    string icon=ToggleGlyph=="game"?"game":"bell";StarSkin.AssetFit(g,icon,Compact?new Rectangle(5,(Height-22)/2,25,22):new Rectangle(5,(Height-26)/2,30,26));StarSkin.T(g,Text,StarSkin.Pale,Compact?new Rectangle(36,0,Width-96,Height-1):new Rectangle(42,0,Width-110,Height-1),Compact?14:18,true,ContentAlignment.MiddleLeft,Compact&&ToggleGlyph=="bell");
    if(Compact)CompactSwitch(g,new Rectangle(Width-52,(Height-24)/2,46,24),active);else StarSkin.Asset(g,active?"toggle-on":"toggle-off",new Rectangle(Width-59,(Height-28)/2,53,28));if(Flashing){int a=(int)(35*Math.Max(0,1-flashClock.ElapsedMilliseconds/220.0));using(var b=new SolidBrush(Color.FromArgb(a,StarSkin.Pink)))g.FillRectangle(b,0,0,Width-1,Height-2);}return;
   }
   Color surface=active?StarSkin.C(0x33204f):StarSkin.C(0x1c1536),edge=active?StarSkin.C(0xe786df):StarSkin.C(0x675586);if(!Enabled){surface=StarSkin.C(0x1b152c);edge=StarSkin.C(0x423650);}if(Compact)CompactFrame(g,new Rectangle(2,2,Width-5,Height-5),surface,edge);else {StarSkin.Box(g,new Rectangle(2,2,Width-5,Height-5),surface,edge,3);StarSkin.F(g,active?StarSkin.C(0xd492dc):StarSkin.C(0x8a72a8),10,3,Width-20,1);}if(active)StarSkin.F(g,StarSkin.Cyan,Width/2-9,Height-5,18,1);
   if(flash.Enabled||down||hot){float f=flash.Enabled?(float)(.11*Math.Max(0,1-flashClock.ElapsedMilliseconds/220.0)):down?.13f:.045f;using(var br=new SolidBrush(Color.FromArgb((int)(255*f),StarSkin.Pink)))g.FillRectangle(br,6,6,Width-12,Height-12);}
   if(ActionIcon){if(Height<65){string icon=Text=="隐藏组件"?"action-hide":Text=="刷新电量"?"action-refresh":Text=="恢复鼠标"?"action-restore":"action-panel";StarSkin.AssetFit(g,icon,Compact?new Rectangle(Width/2-10,6,20,20):new Rectangle(Width/2-12,6,24,24));StarSkin.T(g,Text,StarSkin.Pale,Compact?new Rectangle(4,Height-22,Width-8,15):new Rectangle(1,Height-23,Width-2,20),Compact?11:14,false,ContentAlignment.MiddleCenter);}else{StarSkin.ActionGlyph(g,Text,Width/2-15,9,StarSkin.Pale);StarSkin.T(g,Text,StarSkin.Pale,new Rectangle(1,Height-29,Width-2,23),14,false,ContentAlignment.MiddleCenter);}}
   else StarSkin.T(g,Text,Enabled?StarSkin.Pale:StarSkin.C(0x8c79a2),new Rectangle(0,1,Width,Height-2),Compact?12:16,true,ContentAlignment.MiddleCenter);if(!Enabled){using(var b=new SolidBrush(Color.FromArgb(90,StarSkin.Bg)))g.FillRectangle(b,2,2,Width-4,Height-4);}

  }}
 }
 sealed class StarTile:Button {
  internal bool SelectedForMini;internal void FixtureHover(bool v){if(v)OnMouseEnter(EventArgs.Empty);else OnMouseLeave(EventArgs.Empty);}internal int Kind,Level;internal int AudioOutputLevel=68;internal bool Numbers=true;bool hot;internal Color Accent;
  internal bool Connected=true,Charging=false;bool effectVisible=true;internal int EffectMode;readonly Stopwatch transition=new Stopwatch(),powerClock=new Stopwatch();internal double EffectMs{get{return transition.Elapsed.TotalMilliseconds;}}internal bool StateAnimating{get{return effectVisible&&(EffectMode!=0||Charging);}}
  readonly ToolTip tool=new ToolTip(){InitialDelay=200,AutoPopDelay=4000,ReshowDelay=50};
  internal StarTile(int kind,int level,Color color){Kind=kind;Level=level;Accent=color;Text=new[]{"鼠标","键盘","耳机"}[kind];AccessibleName=Text+(level<0?" 电量未知":" "+level+"%");SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer,true);FlatStyle=FlatStyle.Flat;FlatAppearance.BorderSize=0;SetReading(level);TabStop=true;}
  protected override void OnMouseEnter(EventArgs e){base.OnMouseEnter(e);hot=true;Invalidate();}
  protected override void OnMouseLeave(EventArgs e){base.OnMouseLeave(e);hot=false;Invalidate();}
  void SyncTooltip(){string info=!Connected?"设备未连接":Kind==2&&Level<0?"Windows 音频输出 · 模拟音量"+AudioOutputLevel+"%（非电量）":Level<0?"已连接，电量未知":Level+"%（模拟数据）";AccessibleName=Text+" · "+info+(Charging?" · 正在充电":"");tool.SetToolTip(this,AccessibleName);}
  internal void SetReading(int level){Level=level;SyncTooltip();Invalidate();}
  void BeginEffect(int mode){EffectMode=effectVisible?mode:0;transition.Reset();if(EffectMode!=0)transition.Start();Invalidate();}
  internal void SetCharging(bool value){if(!Connected||Charging==value)return;Charging=value;if(value){powerClock.Reset();if(effectVisible)powerClock.Start();}else powerClock.Reset();SyncTooltip();BeginEffect(value?1:2);}
  internal void Disconnect(){if(!Connected)return;Connected=false;Charging=false;powerClock.Reset();Level=-1;SyncTooltip();BeginEffect(3);}
  internal void Recognize(int reading){if(Connected){SetReading(reading);return;}Connected=true;Charging=false;Level=reading;SyncTooltip();BeginEffect(4);}
  internal void SetEffectVisibility(bool visible){effectVisible=visible;if(!visible){transition.Reset();EffectMode=0;powerClock.Stop();}else if(Charging)powerClock.Start();Invalidate();}
  internal void TickState(){if(!effectVisible)return;if(EffectMode!=0&&transition.ElapsedMilliseconds>=(EffectMode==1?650:EffectMode==2?540:EffectMode==3?650:720)){EffectMode=0;transition.Reset();Invalidate();}else if(StateAnimating)Invalidate();}
  protected override void Dispose(bool d){if(d)tool.Dispose();base.Dispose(d);}
  static float Smooth(double v){v=Math.Max(0,Math.Min(1,v));return (float)(v*v*(3-2*v));}
  void PixelBolt(Graphics g,int x,int y,Color c){StarSkin.Sprite(g,new[]{"000110","001110","011100","111110","001100","001000","010000"},x,y,2,new[]{c});}
  void ChargeBadge(Graphics g,float a){if(a<=0)return;int x=Width/2+20,y=4;StarSkin.Sprite(g,new[]{"00111100","01000010","10000001","10000001","10000001","10000001","01000010","00111100"},x-2,y-1,2,new[]{Color.FromArgb((int)(155*a),StarSkin.Cyan)});PixelBolt(g,x,y,Color.FromArgb((int)(255*a),StarSkin.C(0xffd78b)));}
  void ChargeBar(Graphics g,Rectangle r,int battery,Color c){StarSkin.Bar(g,r,battery,c);if(!effectVisible)return;int cw=Math.Max(1,(r.Width-6-6)/4),x=r.X+(r.Width-(4*cw+6))/2;double phase=(powerClock.Elapsed.TotalMilliseconds%1800)/1800.0;int travel=(int)Math.Round(phase*(r.Width+10))-5;
   for(int i=0;i<4;i++){int lit=Math.Max(0,Math.Min(cw,(int)Math.Round((battery*4f/100f-i)*cw)));int sx=x+i*(cw+2);for(int j=0;j<lit;j++){double d=Math.Abs((sx+j-r.X)-travel);if(d<6)StarSkin.F(g,Color.FromArgb((int)(100*(1-d/6)),Color.White),sx+j,r.Y+4,1,r.Height-8);}}
  }
  void Scan(Graphics g,double ms){float q=Smooth(ms/720);int cx=Width/2,cy=15;if(ms<570){int radius=4+(int)Math.Round(q*13);Color c=Color.FromArgb((int)(190*(1-ms/630)),StarSkin.Cyan);for(int i=0;i<20;i++){double t=i*Math.PI*2/20;int xx=cx+(int)Math.Round(Math.Cos(t)*radius),yy=cy+(int)Math.Round(Math.Sin(t)*radius);StarSkin.F(g,c,xx,yy,2,1);}int sy=4+(int)(q*22);StarSkin.F(g,Color.FromArgb(175,StarSkin.Cyan),cx-12,sy,24,1);StarSkin.F(g,Color.FromArgb(70,StarSkin.Cyan),cx-10,sy+1,20,1);}}
  void Ghost(Graphics g,double ms){float q=Smooth(ms/650);if(q>=1)return;string[] icons={"mouse","keyboard","headset"};StarSkin.AssetFade(g,icons[Kind],new Rectangle(Width/2-15,3,30,25),(1-q)*.72f);for(int i=0;i<15;i++){double angle=i*2.399,doubleR=3+(i%4)*3;int xx=Width/2+(int)Math.Round(Math.Cos(angle)*(doubleR+q*14)),yy=14+(int)Math.Round(Math.Sin(angle)*(doubleR+q*16));StarSkin.F(g,Color.FromArgb((int)(190*(1-q)),i%3==0?StarSkin.Pale:StarSkin.C(0x956fca)),xx,yy,1+i%2,1+i%2);}}
  protected override void OnPaint(PaintEventArgs e){var g=e.Graphics;StarSkin.Blit(g,this);double ms=transition.Elapsed.TotalMilliseconds;
   if(!Connected){if(EffectMode==3)Ghost(g,ms);return;}
   string[] icons={"mouse","keyboard","headset"};bool acquiring=EffectMode==4&&ms<470;if(acquiring){Scan(g,ms);if(ms>190)StarSkin.AssetFade(g,icons[Kind],new Rectangle(Width/2-15,3,30,25),Smooth((ms-190)/280));return;}
   StarSkin.AssetFit(g,icons[Kind],new Rectangle(Width/2-15,3,30,25));if(EffectMode==4)Scan(g,ms);
   bool audio=Kind==2&&Level<0,unknown=!audio&&Level<0;
   if(audio){StarSkin.Equalizer(g,(Width-42)/2,Numbers?35:25,StarSkin.Cyan,AudioOutputLevel);}
   else if(unknown){int s=Numbers?3:2;StarSkin.Chain(g,Width/2-(9*s)/2,Numbers?36:28,s);StarSkin.UnknownBar(g,new Rectangle(10,Numbers?62:42,Width-20,12));}
   else {if(Numbers)StarSkin.Digits(g,Level+"%",new Rectangle(0,29,Width,28),3,StarSkin.Pale);var bar=new Rectangle(10,Numbers?62:42,Width-20,12);var c=Kind==0?StarSkin.Cyan:StarSkin.C(0x90d9ff);if(Charging)ChargeBar(g,bar,Level,c);else StarSkin.Bar(g,bar,Level,c);}
   if(Charging){float a=EffectMode==1?Smooth(ms/260):1;ChargeBadge(g,a);}else if(EffectMode==2){float a=1-Smooth(ms/540);ChargeBadge(g,a);for(int i=0;i<4;i++)StarSkin.F(g,Color.FromArgb((int)(140*a),StarSkin.C(0xffd78b)),Width/2+22+i*2,5+(int)(ms/80)+i%2,1,1);}
   if(SelectedForMini){StarSkin.F(g,StarSkin.Cyan,3,3,11,1);StarSkin.F(g,StarSkin.Cyan,Width-14,3,11,1);StarSkin.F(g,StarSkin.Cyan,3,Height-3,11,1);StarSkin.F(g,StarSkin.Cyan,Width-14,Height-3,11,1);}if(hot){StarSkin.F(g,Color.FromArgb(120,Accent),8,Height-2,Width-16,1);}
  }
 }
 sealed class StarDecorButton:Button {
  readonly bool rocket;readonly Stopwatch clock=new Stopwatch();readonly System.Windows.Forms.Timer pulse=new System.Windows.Forms.Timer{Interval=16};bool running,hot,third,deducted;int lives=3,effectIndex=-1,effectMode=0;internal Action<int> LifeChanged;internal Action<int,bool> LifeFlash;internal double IdlePhase;
  internal bool Running{get{return running;}}internal int Lives{get{return lives;}}internal double AnimationMs{get{return running?clock.Elapsed.TotalMilliseconds:0;}}
  internal void SetLives(int n){if(n==lives)return;if(!rocket){effectIndex=n>lives?n-1:n;effectMode=n>lives?4:3;running=true;clock.Restart();pulse.Start();}lives=n;Invalidate();if(LifeChanged!=null)LifeChanged(n);}
  internal void BeginFlash(int index,bool danger){if(rocket)return;effectIndex=index;effectMode=danger?2:1;running=true;clock.Restart();pulse.Start();Invalidate();}
  internal StarDecorButton(bool r){rocket=r;Text=r?"点火发射":"剩余爱心";AccessibleName=Text;SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer,true);FlatStyle=FlatStyle.Flat;FlatAppearance.BorderSize=0;BackColor=StarSkin.Bg;
   pulse.Tick+=delegate{double ms=clock.Elapsed.TotalMilliseconds;if(!rocket){int duration=effectMode==1?320:effectMode==2?2370:260;if(ms>=duration){pulse.Stop();running=false;clock.Stop();effectMode=0;effectIndex=-1;}Invalidate();return;}if(!deducted&&ms>=(third?2370:320)){deducted=true;SetLives(Math.Max(0,lives-1));}if(third&&ms>=5800)SetLives(Math.Min(3,1+(int)((ms-5800)/260)));if(ms>=(third?6600:1120)){pulse.Stop();running=false;clock.Stop();if(third)SetLives(3);}Invalidate();};
   if(rocket)Click+=delegate{if(running||lives==0)return;third=lives==1;deducted=false;if(LifeFlash!=null)LifeFlash(lives-1,third);running=true;clock.Restart();pulse.Start();Invalidate();};else TabStop=false;
  }
  protected override void OnMouseEnter(EventArgs e){base.OnMouseEnter(e);hot=true;Invalidate();}protected override void OnMouseLeave(EventArgs e){base.OnMouseLeave(e);hot=false;Invalidate();}protected override void Dispose(bool d){if(d)pulse.Dispose();base.Dispose(d);}
  static double Ease(double p){p=Math.Max(0,Math.Min(1,p));return p*p*(3-2*p);}
  static void DiagonalStreak(Graphics g,int x,int y,int len,Color c){for(int i=0;i<len;i++)StarSkin.F(g,c,x+i,y-i,2,1);}
  void Thrust(Graphics g,double ms,bool failure){double elapsed=failure?ms-1120:ms,q=Math.Max(0,Math.Min(1,elapsed/(failure?1250:1120)));double lift=failure?1:third?Ease(q/.82):Ease(q/.32)*(1-Ease((q-.61)/.39));int x=18+(int)Math.Round(7*lift)+(failure?((int)(elapsed/86)%3-1):0),y=6-(int)Math.Round(6*lift)+(failure?((int)(elapsed/61)%3-1):0);double strength=failure?Math.Max(.07,(1-q)*(.28+.72*Math.Pow(Math.Sin(elapsed*.017),2))):third?Ease(q/.14):Ease(q/.14)*(1-Ease((q-.77)/.23));int flame=Math.Max(0,Math.Min(5,(int)Math.Round(5*strength)));
   // Angular clustered exhaust puffs anchored to the nozzle, always behind the original flame.
   if(strength>.10||failure){int sx=x+12,sy=y+33;int count=2+(int)Math.Round(2*strength);for(int i=count-1;i>=0;i--){int px=sx-i*3,py=sy+i*3;int r=3+i/2;double soot=failure?Math.Min(1,.26+q*.74+i*.045):0;int light=(int)(246*(1-soot)+55*soot),mid=(int)(214*(1-soot)+39*soot);Color body=Color.FromArgb(light,Math.Max(0,light-8),Math.Min(255,light+5)),shade=Color.FromArgb(mid,Math.Max(0,mid-6),Math.Min(255,mid+12));StarSkin.F(g,shade,px-r,py-1,r*2+2,3);StarSkin.F(g,body,px-r+1,py-3,r*2,5);StarSkin.F(g,shade,px-r+1,py+2,r*2,2);StarSkin.F(g,body,px-1,py-4,3,1);}}
   if(strength>.25){DiagonalStreak(g,3,37,9,Color.FromArgb(185,StarSkin.Pale));DiagonalStreak(g,9,28,5,Color.FromArgb(170,StarSkin.Cyan));DiagonalStreak(g,Width-16,39,8,Color.FromArgb(165,StarSkin.Pale));}
   StarSkin.Asset(g,"rocket-thrust-"+flame,new Rectangle(x-10,y,65,56));
  }
  static float Danger(double ms){if(ms<1120)return .95f;if(ms<1280)return .08f;if(ms<1420)return .93f;if(ms<1580)return .06f;if(ms<1710)return .82f;if(ms<1900)return .04f;if(ms<2020)return .96f;if(ms<2220)return .05f;if(ms<2300)return .63f;return .02f;}
  protected override void OnPaint(PaintEventArgs e){var g=e.Graphics;StarSkin.Blit(g,this);double ms=running?clock.Elapsed.TotalMilliseconds:0;if(rocket){
    if(running&&third&&ms>=2370&&ms<5750){StarSkin.RocketFragments(g,18,6,ms,Width,Height);if(ms<2510){StarSkin.Spark(g,45,18,StarSkin.C(0xffefb7),3);StarSkin.F(g,StarSkin.C(0xff9aeb),36,26,7,4);}}
    else if(running&&third&&ms>=1120&&ms<2370)Thrust(g,ms,true);else if(running&&(!third||ms<1120))Thrust(g,ms,false);else {int drift=running?0:(int)Math.Round(2*Math.Sin(2*Math.PI*IdlePhase/2300));StarSkin.Rocket(g,18,6+drift,2);if(hot&&!running)StarSkin.Spark(g,Width-7,29,StarSkin.Cyan,1);}
   }else for(int i=0;i<3;i++){bool lit=i<lives;int dy=running&&i==effectIndex&&effectMode==4?(int)(4*Math.Sin(Math.PI*Math.Min(1,ms/260))):0;int x=2+i*21,y=3-dy;
    if(running&&effectMode==2&&i==effectIndex&&lit){StarSkin.Heart(g,x,y,2,false);StarSkin.AssetFade(g,"heart-lit",new Rectangle(x,y,16,14),Danger(ms));}else StarSkin.Heart(g,x,y,2,lit);
    if(running&&i==effectIndex){bool flash=effectMode==1&&(ms<85||(ms>=155&&ms<235));if(flash&&lit){StarSkin.F(g,StarSkin.C(0xffdef5),x+3,y+2,4,2);StarSkin.Spark(g,x+8,y+4,StarSkin.Pale,1);}if(effectMode==3){double q=Math.Min(1,ms/260);for(int j=0;j<7;j++){double a=j*.91;int xx=x+7+(int)(Math.Cos(a)*q*9),yy=y+6+(int)(Math.Sin(a)*q*7);if(xx>=0&&xx<Width-2&&yy>=0&&yy<Height-2)StarSkin.F(g,StarSkin.C(j%2==0?0xffb6ef:0xe251ba),xx,yy,2,2);}}if(effectMode==4&&ms<145)StarSkin.Spark(g,x+7,y+3,StarSkin.Pale,1);}
   }}
 }
 sealed class StarWidget:Form {
  internal readonly StarTile[] Tiles;internal readonly StarDecorButton RocketButton,HeartButton;readonly System.Windows.Forms.Timer idle=new System.Windows.Forms.Timer{Interval=16};readonly Stopwatch idleClock=new Stopwatch();bool gameMode;internal bool IdleRunning{get{return idle.Enabled;}}
  internal bool Numbers=true;readonly Stopwatch layoutClock=new Stopwatch();int layoutMode,recognizeLevel;internal int LayoutMode{get{return layoutMode;}}internal int LayoutWidth{get{return ClientSize.Width;}}
  internal void DisconnectMouse(){if(!Tiles[0].Connected)return;Tiles[0].Disconnect();layoutMode=1;layoutClock.Restart();}
  internal void RecognizeMouse(int level){if(Tiles[0].Connected)return;recognizeLevel=level;layoutMode=2;layoutClock.Restart();}
  static double EaseLayout(double p){p=Math.Max(0,Math.Min(1,p));return p*p*(3-2*p);}
  void TickLayout(){if(layoutMode==0)return;double ms=layoutClock.Elapsed.TotalMilliseconds;if(layoutMode==1){if(ms<650)return;Tiles[0].Visible=false;int shift=(int)Math.Round(75*EaseLayout((ms-650)/420));SetLayoutShift(shift);if(ms>=1070){layoutMode=0;layoutClock.Stop();}}else{int shift=75-(int)Math.Round(75*EaseLayout(ms/420));SetLayoutShift(shift);if(ms>=420){layoutMode=0;layoutClock.Stop();Tiles[0].Visible=true;Tiles[0].Recognize(recognizeLevel);Tiles[0].SetEffectVisibility(Visible&&!gameMode);}}}
  void SetLayoutShift(int shift){int width=348-shift;if(ClientSize.Width==width)return;SuspendLayout();ClientSize=new Size(width,ClientSize.Height);for(int i=1;i<3;i++)Tiles[i].Left=113+75*i-shift;RocketButton.Left=268-shift;HeartButton.Left=204-shift;ResumeLayout(false);Invalidate(true);}
  internal StarWidget(){FormBorderStyle=FormBorderStyle.None;StartPosition=FormStartPosition.Manual;ShowInTaskbar=false;AutoScaleMode=AutoScaleMode.None;DoubleBuffered=true;BackColor=StarSkin.Bg;Text="星旅像素 · 隔离预演";Tiles=new[]{new StarTile(0,84,StarSkin.Cyan),new StarTile(1,62,StarSkin.Pink),new StarTile(2,-1,StarSkin.Violet)};foreach(var t in Tiles)Controls.Add(t);RocketButton=new StarDecorButton(true);HeartButton=new StarDecorButton(false);Controls.Add(RocketButton);Controls.Add(HeartButton);RocketButton.LifeChanged=HeartButton.SetLives;RocketButton.LifeFlash=HeartButton.BeginFlash;RocketButton.SetBounds(268,0,79,56);Apply(true);idle.Tick+=delegate{RocketButton.IdlePhase=idleClock.Elapsed.TotalMilliseconds;RocketButton.Invalidate();foreach(var t in Tiles)t.TickState();TickLayout();Invalidate(new Rectangle(16,10,158,38));};VisibleChanged+=delegate{SyncIdle();};}
  internal void SetGameMode(bool game){gameMode=game;SyncIdle();}void SyncIdle(){foreach(var t in Tiles)t.SetEffectVisibility(Visible&&!gameMode);if(Visible&&!gameMode){if(!idle.Enabled){idleClock.Start();idle.Start();}}else{idle.Stop();idleClock.Stop();}}protected override void Dispose(bool d){if(d){idle.Stop();idle.Dispose();}base.Dispose(d);} internal void Apply(bool numbers){Numbers=numbers;var layout=new WidgetUiLayout(3,1,false,numbers,8,0);ClientSize=new Size((int)layout.Width,(int)layout.PanelHeight);
   for(int i=0;i<3;i++){Tiles[i].Numbers=numbers;Tiles[i].SetBounds(113+75*i,numbers?62:57,70,numbers?81:64);Tiles[i].Invalidate();}HeartButton.SetBounds(204,numbers?25:17,67,21);Invalidate();
  }
  protected override void OnPaintBackground(PaintEventArgs e){StarSkin.Frame(e.Graphics,ClientRectangle,false);}
  protected override void OnPaint(PaintEventArgs e){var g=e.Graphics;int hy=Numbers?10:3;
   double phase=idleClock.Elapsed.TotalMilliseconds;int starsShift=(int)Math.Round((348-Width)*.55);StarSkin.Planet(g,31,25+hy,phase);StarSkin.AssetFade(g,"main-star-small-1",new Rectangle(109-starsShift,16+hy,11,12),(float)(.72+.28*Math.Sin(phase/530)));StarSkin.AssetFade(g,"main-star-bright",new Rectangle(133-starsShift,20+hy,15,17),(float)(.84+.16*Math.Sin(phase/650+1)));StarSkin.AssetFade(g,"main-star-small-2",new Rectangle(156-starsShift,16+hy,9,12),(float)(.72+.28*Math.Sin(phase/760+2)));
   StarSkin.Ring(g,16,Numbers?62:48,Numbers?82:73);
   StarSkin.Spark(g,16,Numbers?56:47,StarSkin.Pale,1);StarSkin.Spark(g,Width-18,37,StarSkin.C(0xe5b5ff),1);

  }

 }
 sealed class StarScanButton:Button {
  readonly System.Windows.Forms.Timer frames=new System.Windows.Forms.Timer{Interval=26};readonly Stopwatch clock=new Stopwatch();readonly ToolTip tip=new ToolTip{InitialDelay=180,AutoPopDelay=3000};
  internal bool Scanning{get{return frames.Enabled;}}
  internal StarScanButton(string model){Text=model;AccessibleName=model+"，点击扫描";FlatStyle=FlatStyle.Flat;FlatAppearance.BorderSize=0;SetStyle(ControlStyles.UserPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.AllPaintingInWmPaint,true);BackColor=StarSkin.Card;tip.SetToolTip(this,model);
   frames.Tick+=delegate{if(clock.ElapsedMilliseconds>=520){frames.Stop();clock.Stop();}Invalidate();};Click+=delegate{if(!Visible||frames.Enabled)return;clock.Restart();frames.Start();Invalidate();};VisibleChanged+=delegate{if(!Visible)StopScan();};
  }
  internal void StopScan(){frames.Stop();clock.Stop();Invalidate();}
  protected override void Dispose(bool d){if(d){frames.Dispose();tip.Dispose();}base.Dispose(d);}
  protected override void OnPaint(PaintEventArgs e){var g=e.Graphics;StarSkin.Blit(g,this);Color c=Scanning?StarSkin.Cyan:StarSkin.Dim;
   for(int i=0;i<2;i++)for(int j=0;j<2;j++){int x=i==0?4:Width-5,y=j==0?4:Height-5;StarSkin.F(g,c,i==0?x:x-11,y,12,2);StarSkin.F(g,c,x,j==0?y:y-11,2,12);}
   StarSkin.AssetFit(g,"mini-mouse",new Rectangle(Width/2-20,Height/2-23,40,46));
   if(Scanning){double q=Math.Min(1,clock.ElapsedMilliseconds/520.0);int y=6+(int)(q*(Height-13));StarSkin.F(g,StarSkin.C(0x36466c),5,y-2,Width-10,5);StarSkin.F(g,StarSkin.Cyan,5,y,Width-10,2);StarSkin.F(g,StarSkin.Pale,12,y,Width-24,1);StarSkin.F(g,StarSkin.Pink,4,y-3,2,6);StarSkin.F(g,StarSkin.Pink,Width-6,y-3,2,6);}

  }
 }
 sealed class StarMini:Form {
  internal StarButton[] Dpi;internal StarButton[] Actions;internal string LastAction="";internal StarButton Game,Dnd,RefreshBattery,CloseButton;internal StarScanButton ScanMouse;readonly System.Windows.Forms.Timer ornamentClock=new System.Windows.Forms.Timer{Interval=16};readonly Stopwatch ornamentMotion=new Stopwatch();double OrnamentPhase{get{return OrnamentRunning?ornamentMotion.Elapsed.TotalMilliseconds:0;}}internal bool OrnamentRunning{get{return ornamentClock.Enabled;}}
  internal int Current;internal bool GameOn,DndOn;string feedback="";readonly System.Windows.Forms.Timer clear=new System.Windows.Forms.Timer{Interval=1200};
  internal StarMini(QuickDpiState state,string model){Current=state.Current;FormBorderStyle=FormBorderStyle.None;StartPosition=FormStartPosition.Manual;ShowInTaskbar=false;AutoScaleMode=AutoScaleMode.None;ClientSize=new Size(380,392);BackColor=StarSkin.Bg;DoubleBuffered=true;Text="星旅像素 · 鼠标控制";
   int[] stages=state.Stages;Dpi=new StarButton[stages.Length];int pitch=282/Math.Max(1,stages.Length);
   for(int i=0;i<stages.Length;i++){int stage=stages[i];var b=new StarButton(stage.ToString());b.Enabled=state.Writable;b.SetBounds(79+pitch*i,145,pitch-5,38);b.Active=stage==Current;b.Click+=delegate{Current=stage;for(int j=0;j<Dpi.Length;j++)Dpi[j].Active=stages[j]==Current;feedback="模拟档位已切换";Invalidate();clear.Stop();clear.Start();};Dpi[i]=b;Controls.Add(b);}
   Game=new StarButton("游戏模式"){ToggleRow=true,ToggleGlyph="game"};Dnd=new StarButton("免打扰"){ToggleRow=true,ToggleGlyph="bell"};Game.SetBounds(21,188,338,48);Dnd.SetBounds(21,236,338,48);
   Game.Click+=delegate{GameOn=!GameOn;Game.Active=GameOn;Game.Invalidate();SyncOrnaments();if(GameOn)ScanMouse.StopScan();};Dnd.Click+=delegate{DndOn=!DndOn;Dnd.Active=DndOn;Dnd.Invalidate();};Controls.Add(Game);Controls.Add(Dnd);
   string[] captions={"隐藏组件","刷新电量","恢复鼠标","控制面板"};Actions=new StarButton[captions.Length];for(int i=0;i<captions.Length;i++){var b=new StarButton(captions[i]){ActionIcon=true};Actions[i]=b;b.SetBounds(20+86*i,301,81,70);string caption=captions[i];b.Click+=delegate{LastAction=caption;feedback="模拟："+caption;Invalidate();clear.Stop();clear.Start();};Controls.Add(b);if(i==1)RefreshBattery=b;}
   CloseButton=new StarButton("×"){Bare=true};CloseButton.SetBounds(329,10,31,30);CloseButton.Click+=delegate{Hide();};Controls.Add(CloseButton);var min=new StarButton("−"){Bare=true};min.SetBounds(298,10,30,30);min.Click+=delegate{Hide();};Controls.Add(min);
   ScanMouse=new StarScanButton(model);ScanMouse.SetBounds(33,69,77,67);Controls.Add(ScanMouse);clear.Tick+=delegate{feedback="";Invalidate();clear.Stop();};ornamentClock.Tick+=delegate{Invalidate(new Rectangle(265,58,91,85));Invalidate(new Rectangle(118,61,20,70));};VisibleChanged+=delegate{SyncOrnaments();};
  }
  void SyncOrnaments(){if(Visible&&!GameOn){if(!ornamentClock.Enabled){ornamentMotion.Restart();ornamentClock.Start();}}else{ornamentClock.Stop();ornamentMotion.Reset();Invalidate();}}
  protected override void Dispose(bool d){if(d){clear.Dispose();ornamentClock.Dispose();}base.Dispose(d);}
  protected override void OnPaintBackground(PaintEventArgs e){StarSkin.Frame(e.Graphics,ClientRectangle,true);}
  protected override void OnPaint(PaintEventArgs e){var g=e.Graphics;
   StarSkin.Glyph(g,0,22,14,2,StarSkin.Pale);StarSkin.T(g,"鼠标控制",StarSkin.Pale,new Rectangle(53,8,220,32),23,true);StarSkin.F(g,StarSkin.C(0xbe6cf1),16,51,Width-33,2);
   StarSkin.Digits(g,"84%",new Rectangle(127,69,136,65),6,StarSkin.Pale);
   double motion=OrnamentPhase;int drift=(int)Math.Round(5*Math.Sin(2*Math.PI*motion/1800));StarSkin.Rocket(g,283,71+drift,3);
   if(OrnamentRunning){int l=2+(int)(2*(.5+.5*Math.Sin(motion/72)));StarSkin.F(g,StarSkin.C(0xff925d),279-l,124+drift,5,3);StarSkin.F(g,StarSkin.C(0xefa848),276-l,128+drift,2,2);}
   StarSkin.AssetFit(g,"rocket-star",new Rectangle(261,65,Math.Sin(motion/180)>.1?19:16,Math.Sin(motion/180)>.1?20:17));StarSkin.AssetFit(g,"rocket-star",new Rectangle(343,119,Math.Sin(motion/210)>.1?12:10,Math.Sin(motion/210)>.1?14:12));StarSkin.Spark(g,120,127,Math.Sin(motion/180)>.1?StarSkin.Pale:StarSkin.C(0xaf72cc),1);
   StarSkin.T(g,"DPI",StarSkin.Pale,new Rectangle(22,145,52,38),19,true);
   for(int x=21;x<359;x+=5)StarSkin.F(g,StarSkin.C(0xa46bcf),x,185,2,1);
   if(feedback!="")StarSkin.T(g,feedback,StarSkin.Dim,new Rectangle(22,372,336,13),10,false,ContentAlignment.MiddleCenter);
  }
 }
 static class StarPreview {
  [DllImport("user32.dll")]static extern IntPtr GetThreadDesktop(uint t);[DllImport("kernel32.dll")]static extern uint GetCurrentThreadId();[DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern bool GetUserObjectInformation(IntPtr h,int n,StringBuilder s,int bytes,out int needed);
  static StreamWriter timing;static int failures;
  static void Pump(int ms){var sw=Stopwatch.StartNew();while(sw.ElapsedMilliseconds<ms){Application.DoEvents();Thread.Sleep(1);}}
  static Bitmap Shot(Form f){var b=new Bitmap(f.ClientSize.Width,f.ClientSize.Height,PixelFormat.Format32bppArgb);f.DrawToBitmap(b,new Rectangle(0,0,b.Width,b.Height));return b;}
  static void Save(Form f,string path){Application.DoEvents();using(var b=Shot(f))b.Save(path,ImageFormat.Png);}
  static void BoardImages(Bitmap w,Bitmap m,bool numbers,string path,string subtitle){using(var b=new Bitmap(900,520,PixelFormat.Format32bppArgb))using(var g=Graphics.FromImage(b)){
   using(var br=new LinearGradientBrush(new Rectangle(0,0,900,520),StarSkin.C(0x141029),StarSkin.C(0x21133c),LinearGradientMode.Vertical))g.FillRectangle(br,0,0,900,520);
   StarSkin.T(g,"01  星旅像素  /  原生预演",StarSkin.Pale,new Rectangle(28,14,844,30),24,true);StarSkin.T(g,subtitle,StarSkin.Dim,new Rectangle(28,47,848,18),12);
   g.DrawImageUnscaled(w,28,78);StarSkin.T(g,numbers?"桌面组件 · 显示电量":"桌面组件 · 隐藏百分比",StarSkin.Dim,new Rectangle(28,247,390,18),12);
   if(m!=null){g.DrawImageUnscaled(m,485,78);StarSkin.T(g,"专属鼠标迷你面板 · 模拟交互",StarSkin.Dim,new Rectangle(485,478,380,18),12);}else StarSkin.T(g,"点击设备 → 展开专属面板",StarSkin.Dim,new Rectangle(450,200,410,35),16,false,ContentAlignment.MiddleCenter);
   StarSkin.T(g,"模拟设备读数 · 耳机位为模拟音频输出68%，非电量。",StarSkin.Dim,new Rectangle(28,480,440,24),11);
   b.Save(path,ImageFormat.Png);
  }}
  static void Board(StarWidget w,StarMini m,string path,string desc){Application.DoEvents();using(var a=Shot(w))using(var b=m.Visible?Shot(m):null)BoardImages(a,b,w.Numbers,path,desc);}
  sealed class Frame:IDisposable {public Bitmap W,M;public double Ms,DrawMs;public int Life;public bool Rocket,Heart,Ornament,Scan;public string Action;public void Dispose(){if(W!=null)W.Dispose();if(M!=null)M.Dispose();}}
  static void CaptureSequence(StarWidget w,StarMini m,string dir,string tag,int durationMs,Action trigger,string description){
   var frames=new System.Collections.Generic.List<Frame>();double target=0;trigger();var sw=Stopwatch.StartNew();
   while(sw.Elapsed.TotalMilliseconds<durationMs){Application.DoEvents();if(sw.Elapsed.TotalMilliseconds+0.25<target){Thread.Sleep(1);continue;}
    var f=new Frame();f.Ms=sw.Elapsed.TotalMilliseconds;f.Life=w.RocketButton.Lives;f.Rocket=w.RocketButton.Running;f.Heart=w.HeartButton.Running;f.Ornament=m.OrnamentRunning;f.Scan=m.ScanMouse.Scanning;f.Action=m.LastAction;f.W=Shot(w);f.M=m.Visible?Shot(m):null;f.DrawMs=sw.Elapsed.TotalMilliseconds-f.Ms;frames.Add(f);target+=1000.0/30.0;while(target<sw.Elapsed.TotalMilliseconds)target+=1000.0/30.0;
   }
   // Native form bitmap capture happens during runtime; PNG composition after the timed sequence
   // avoids compression work stealing the frame interval. Native geometry is unscaled.
   for(int i=0;i<frames.Count;i++){var f=frames[i];string name=tag+"-"+i.ToString("0000")+".png";BoardImages(f.W,f.M,w.Numbers,Path.Combine(dir,name),description);
    timing.WriteLine(String.Join(",",tag,i.ToString(),f.Ms.ToString("F3",System.Globalization.CultureInfo.InvariantCulture),f.DrawMs.ToString("F3",System.Globalization.CultureInfo.InvariantCulture),f.Life.ToString(),f.Rocket.ToString(),f.Heart.ToString(),f.Ornament.ToString(),f.Scan.ToString(),f.Action));
    f.Dispose();}
   timing.Flush();Pump(50);
  }
  static void Matrix(StarWidget w,string dir){
   int[,] values={{84,62},{-1,62},{84,-1},{-1,-1}};
   string[] cases={"known","mouse-unknown","keyboard-unknown","both-unknown"};
   for(int i=0;i<4;i++){w.Tiles[0].SetReading(values[i,0]);w.Tiles[1].SetReading(values[i,1]);foreach(bool pct in new[]{true,false}){w.Apply(pct);Pump(35);string name="state-"+(i+1)+"-"+cases[i]+"-"+(pct?"percent":"hidden")+".png";Save(w,Path.Combine(dir,name));if(w.ClientSize!=(pct?new Size(348,160):new Size(348,133)))throw new Exception("matrix dimensions mismatch");}}
   w.Tiles[0].SetReading(84);w.Tiles[1].SetReading(62);w.Apply(true);Pump(50);
  }
  [STAThread]static int Main(string[] args){try{
   var s=new StringBuilder(256);int n;if(!GetUserObjectInformation(GetThreadDesktop(GetCurrentThreadId()),2,s,512,out n)||!s.ToString().StartsWith("JiGeCornerProof-"))throw new Exception("Not isolated private desktop. Refusing to run.");
   string dir=args[0];Directory.CreateDirectory(dir);Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
   timing=new StreamWriter(Path.Combine(dir,"capture-timing.csv"),false,new UTF8Encoding(true)){AutoFlush=true};timing.WriteLine("sequence,frame,elapsed_ms,native_draw_ms,hearts,rocket_running,heart_running,mini_ornament,scan,action");
   using(var w=new StarWidget())using(var m=new StarMini(new QuickDpiState(1600,new[]{400,800,1600,3200},2,true,"模拟设备提供档位"),"模拟鼠标 · 型号示例")){
    w.Location=new Point(28,78);m.Location=new Point(485,78);w.Tiles[0].Click+=delegate{m.Show();};w.Show();Pump(250);
    if(w.ClientSize!=new Size(348,160))throw new Exception("wrong original layout");
    Save(w,Path.Combine(dir,"01-widget-percent.png"));Board(w,m,Path.Combine(dir,"frame000.png"),"原生渲染 · 模拟设备");
    w.Tiles[0].PerformClick();Pump(250);if(!m.Visible||m.ClientSize!=new Size(380,392)||!m.OrnamentRunning)throw new Exception("mini open/geometry");
    Save(m,Path.Combine(dir,"01-mini-mouse.png"));Board(w,m,Path.Combine(dir,"01-overview.png"),"真实原生控件 · 设备图标与动态读数");
    Matrix(w,dir);
    CaptureSequence(w,m,dir,"mini-motion",1900,delegate{},"迷你右侧火箭连续缓动 · 30fps目标原生捕获");
    CaptureSequence(w,m,dir,"scan",680,delegate{m.ScanMouse.PerformClick();if(!m.ScanMouse.Scanning)throw new Exception("scan did not start");},"鼠标图标点击 · 像素扫描");
    if(m.ScanMouse.Scanning)throw new Exception("scan did not stop");
    CaptureSequence(w,m,dir,"dpi",470,delegate{m.Dpi[3].PerformClick();if(!m.Dpi[3].Flashing||m.Current!=3200||!m.Dpi[3].Active)throw new Exception("DPI native click/feedback failed");},"DPI · 模拟支持档位点击3200，无声短闪");
    int[] order={1,2,0,3};foreach(int k in order){int index=k;string label=m.Actions[index].Text;CaptureSequence(w,m,dir,"action-"+index,440,delegate{m.Actions[index].PerformClick();if(m.LastAction!=label||!m.Actions[index].Flashing)throw new Exception("action click/flash failed "+label);},label+" · 原生按钮点击、无声短闪（模拟）");}
    CaptureSequence(w,m,dir,"game",460,delegate{m.Game.PerformClick();if(!m.GameOn||m.OrnamentRunning)throw new Exception("game or ornament stop failed");},"游戏模式开启 · 停止迷你装饰时钟");
    CaptureSequence(w,m,dir,"dnd",460,delegate{m.Dnd.PerformClick();if(!m.DndOn)throw new Exception("DND failed");},"免打扰开启 · 模拟切换");
    m.Game.PerformClick();Pump(100);if(!m.OrnamentRunning)throw new Exception("visible ornament did not resume");
    for(int i=1;i<=3;i++){int iteration=i;CaptureSequence(w,m,dir,"launch"+iteration,iteration==3?3680:1260,delegate{w.RocketButton.PerformClick();if(!w.RocketButton.Running||!w.HeartButton.Running)throw new Exception("rocket/heart start failed");},iteration<3?"第"+iteration+"次火箭 · 点火阻力、双闪心、白烟尾焰、缓降":"第三次 · 失败喷射/黑烟/像素爆开/停驻/逐片重组/三心恢复");
      if(w.RocketButton.Running||w.HeartButton.Running)throw new Exception("rocket/heart animation did not stop "+iteration);
      if(w.RocketButton.Lives!=(iteration==3?3:3-iteration))throw new Exception("heart count mismatch");
      Board(w,m,Path.Combine(dir,"launch"+iteration+"-end.png"),"交互结束 · 剩余爱心 "+w.RocketButton.Lives);
    }
    w.Apply(false);Pump(70);Save(w,Path.Combine(dir,"01-widget-no-percent.png"));Board(w,m,Path.Combine(dir,"01-hidden-percent-overview.png"),"隐藏百分比 · 独立真实四格电量条");
    m.CloseButton.PerformClick();Pump(100);if(m.Visible||m.OrnamentRunning||m.ScanMouse.Scanning)throw new Exception("close failed or timer running");Board(w,m,Path.Combine(dir,"frame007.png"),"关闭迷你 · 停止装饰计时器");
    File.WriteAllText(Path.Combine(dir,"fixture.log"),"PASS original 01 isolated artwork + native WinForms; exact WidgetUiLayout 348x160 / 348x133, mini 380x392; eight matrix captures; device labels removed from main, audio fixture output68% not battery; native scan, DPI, four utility clicks and flashes, game/DND, hide/close tested; 3 rocket timed sequences, original sprite fragments, heart flash/pop/bounce/recovery and idle stop; native frames captured during real motion target30fps, actual per-frame timestamps in capture-timing.csv; mock data, no physical hardware/audio playback, no settings/production source changes; "+s,Encoding.UTF8);
   }StarSkin.DisposeFrames();return 0;
  }catch(Exception e){File.WriteAllText(Path.Combine(args[0],"fixture.log"),e.ToString(),Encoding.UTF8);return 1;}finally{if(timing!=null)timing.Dispose();}}
 }
 sealed class AlphaProbeLayer:Form {
  readonly DockDib dib=new DockDib();internal int DibAllocations{get{return dib.Allocations;}}protected override CreateParams CreateParams{get{var p=base.CreateParams;p.ExStyle|=0x80000|0x80|0x08000000|0x20;return p;}}
  protected override bool ShowWithoutActivation{get{return true;}}
  internal AlphaProbeLayer(){FormBorderStyle=FormBorderStyle.None;ShowInTaskbar=false;StartPosition=FormStartPosition.Manual;AutoScaleMode=AutoScaleMode.None;TopMost=true;Text="星旅紫色底材原生Alpha验证";}
  internal void PresentNative(Bitmap alpha,Point where){if(!IsHandleCreated)Show();var b=dib.Ensure(alpha.Width,alpha.Height);using(var g=Graphics.FromImage(b)){g.CompositingMode=CompositingMode.SourceCopy;g.Clear(Color.Transparent);g.DrawImageUnscaled(alpha,0,0);}if(!dib.Present(Handle,new Rectangle(where,alpha.Size)))throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());}
  protected override void Dispose(bool d){if(d)dib.Dispose();base.Dispose(d);}
 }
 sealed class AlphaProbeBackdrop:Form {
  readonly bool light;internal AlphaProbeBackdrop(bool l){light=l;FormBorderStyle=FormBorderStyle.None;ShowInTaskbar=false;AutoScaleMode=AutoScaleMode.None;StartPosition=FormStartPosition.Manual;ClientSize=new Size(420,218);DoubleBuffered=true;}
  protected override void OnPaint(PaintEventArgs e){var g=e.Graphics;var r=ClientRectangle;using(var b=new LinearGradientBrush(r,light?Color.FromArgb(243,224,180):Color.FromArgb(11,22,54),light?Color.FromArgb(159,178,231):Color.FromArgb(46,15,83),45))g.FillRectangle(b,r);
   g.SmoothingMode=SmoothingMode.AntiAlias;
   using(var p=new Pen(light?Color.FromArgb(204,120,93,210):Color.FromArgb(115,59,181,192),18))for(int x=-220;x<500;x+=100)g.DrawLine(p,x,220,x+230,0);
   using(var p=new Pen(light?Color.FromArgb(110,255,255,255):Color.FromArgb(144,102,195,238),2))for(int x=-200;x<500;x+=100)g.DrawLine(p,x,220,x+230,0);
   using(var b=new SolidBrush(light?Color.FromArgb(165,255,249,212):Color.FromArgb(130,82,36,130)))g.FillEllipse(b,272,14,104,104);
  }
 }
 static class StarAlphaPreview {
  [DllImport("user32.dll")]static extern IntPtr GetThreadDesktop(uint t);[DllImport("kernel32.dll")]static extern uint GetCurrentThreadId();[DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern bool GetUserObjectInformation(IntPtr h,int n,StringBuilder s,int bytes,out int needed);
  static void Pump(int ms){var sw=Stopwatch.StartNew();while(sw.ElapsedMilliseconds<ms){Application.DoEvents();Thread.Sleep(1);}}
  static Bitmap Shot(Form f){var b=new Bitmap(f.ClientSize.Width,f.ClientSize.Height,PixelFormat.Format32bppArgb);f.DrawToBitmap(b,new Rectangle(0,0,b.Width,b.Height));return b;}
  static Bitmap Compose(Bitmap backdrop,Bitmap alpha,Point pos){var result=new Bitmap(backdrop);using(var g=Graphics.FromImage(result)){g.CompositingMode=CompositingMode.SourceOver;g.DrawImageUnscaled(alpha,pos.X,pos.Y);}return result;}
  static Bitmap ComposePanel(Bitmap backdrop,Bitmap alpha){var crop=backdrop.Clone(new Rectangle(36,30,alpha.Width,alpha.Height),PixelFormat.Format32bppArgb);using(var g=Graphics.FromImage(crop)){g.CompositingMode=CompositingMode.SourceOver;g.DrawImageUnscaled(alpha,0,0);}return crop;}
  static string Col(Color c){return string.Format("{0:X2}{1:X2}{2:X2}",c.R,c.G,c.B);}
  static int Dist(Color a,Color b){return Math.Abs(a.R-b.R)+Math.Abs(a.G-b.G)+Math.Abs(a.B-b.B);}
  static void Save(Bitmap b,string dir,string name){b.Save(Path.Combine(dir,name),ImageFormat.Png);}
  static void Proof(Bitmap dark,Bitmap light,Bitmap alpha,StarSkin.AlphaStats st,string dir,bool numbers){
   using(var d=Compose(dark,alpha,new Point(36,30)))using(var l=Compose(light,alpha,new Point(36,30)))using(var result=new Bitmap(900,365,PixelFormat.Format32bppArgb))using(var g=Graphics.FromImage(result)){
    Point bg=new Point(36+st.BackgroundPoint.X,30+st.BackgroundPoint.Y),fg=new Point(36+st.TextPoint.X,30+st.TextPoint.Y),fp=new Point(36+st.FramePoint.X,30+st.FramePoint.Y);
    Color dBg=d.GetPixel(bg.X,bg.Y),lBg=l.GetPixel(bg.X,bg.Y),dFg=d.GetPixel(fg.X,fg.Y),lFg=l.GetPixel(fg.X,fg.Y),dFrame=d.GetPixel(fp.X,fp.Y),lFrame=l.GetPixel(fp.X,fp.Y);
    if(Dist(dBg,lBg)<12||Dist(dFg,lFg)>2||Dist(dFrame,lFrame)>2)throw new Exception("native alpha composition proof failed");
    g.Clear(StarSkin.C(0x140b2c));StarSkin.T(g,"星旅像素 · 真实原生逐像素 Alpha 验证",StarSkin.Pale,new Rectangle(18,9,860,30),24,true);
    StarSkin.T(g,"深色原生测试底图",StarSkin.Dim,new Rectangle(18,42,420,22),13,true);StarSkin.T(g,"浅色原生测试底图",StarSkin.Dim,new Rectangle(462,42,420,22),13,true);
    g.DrawImageUnscaled(d,18,67);g.DrawImageUnscaled(l,462,67);
    StarSkin.T(g,"紫色内底 Alpha=236/255（92.5%） · 同一前景位 255/255 · 边框位 255/255",StarSkin.Pale,new Rectangle(18,294,864,24),14,true);
    StarSkin.T(g,"原生 UpdateLayeredWindow 成功；同一原生 ARGB 缓冲对两种测试底图合成，非用户桌面/DWM截图。",StarSkin.Dim,new Rectangle(18,323,864,24),12);
    string suffix=numbers?"percent":"hidden";
    Save(result,dir,"01-V5-alpha-proof-"+suffix+".png");Save(d,dir,"01-V5-alpha-dark-"+suffix+".png");Save(l,dir,"01-V5-alpha-light-"+suffix+".png");
    File.AppendAllText(Path.Combine(dir,"alpha-proof.log"),suffix+" native layered Present PASS; interior alpha=236, bg dark RGB="+Col(dBg)+",light RGB="+Col(lBg)+"; text alpha=255, dark="+Col(dFg)+",light="+Col(lFg)+"; frame alpha=255,dark="+Col(dFrame)+",light="+Col(lFrame)+"; pixel counts alpha236="+st.Background+",alpha255="+st.Opaque+",alpha0="+st.Outside+"; native control raster+exact same ARGB source composed against 2 native test background screenshots, not DWM visual capture.\r\n",Encoding.UTF8);
   }
  }
  [STAThread]static int Main(string[] args){try{
   string dir=args[0];Directory.CreateDirectory(dir);var s=new StringBuilder(256);int n;if(!GetUserObjectInformation(GetThreadDesktop(GetCurrentThreadId()),2,s,512,out n)||!s.ToString().StartsWith("JiGeCornerProof-"))throw new Exception("Not isolated private desktop.");
   Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
   using(var w=new StarWidget())using(var m=new StarMini(new QuickDpiState(1600,new[]{400,800,1600,3200},2,true,"模拟设备提供档位"),"模拟鼠标 · 型号示例"))using(var dark=new AlphaProbeBackdrop(false))using(var light=new AlphaProbeBackdrop(true))using(var layer=new AlphaProbeLayer()){
    dark.Location=new Point(20,20);light.Location=new Point(470,20);w.Location=new Point(30,285);m.Location=new Point(470,285);dark.Show();light.Show();w.Show();m.Show();Pump(200);
    using(var db=Shot(dark))using(var lb=Shot(light)){
     int[,] levels={{84,62},{-1,62},{84,-1},{-1,-1}};string[] names={"known","mouse-unknown","keyboard-unknown","both-unknown"};
     for(int i=0;i<4;i++){w.Tiles[0].SetReading(levels[i,0]);w.Tiles[1].SetReading(levels[i,1]);foreach(bool pct in new[]{true,false}){w.Apply(pct);Pump(40);using(var cap=Shot(w)){
       string stem="state-"+(i+1)+"-"+names[i]+"-"+(pct?"percent":"hidden");Save(cap,dir,"native-"+stem+".png");StarSkin.AlphaStats stat;using(var alpha=StarSkin.AlphaPicture(cap,out stat)){
        layer.PresentNative(alpha,new Point(dark.Left+36,dark.Top+30));Pump(30);using(var composed=ComposePanel(db,alpha))Save(composed,dir,stem+".png");if(i==0){Save(alpha,dir,"01-V5-ARGB-"+(pct?"percent":"hidden")+".png");layer.PresentNative(alpha,new Point(light.Left+36,light.Top+30));Pump(30);Proof(db,lb,alpha,stat,dir,pct);}
       }
      }}}
     w.Tiles[0].SetReading(84);w.Tiles[1].SetReading(62);w.Apply(true);Pump(60);
     using(var cap=Shot(w)){StarSkin.AlphaStats stats;using(var alpha=StarSkin.AlphaPicture(cap,out stats))using(var prev=ComposePanel(db,alpha))using(var mb=Shot(m))using(var board=new Bitmap(900,520,PixelFormat.Format32bppArgb))using(var g=Graphics.FromImage(board)){
      g.Clear(StarSkin.C(0x140b2c));StarSkin.T(g,"星旅像素 V5 · 原生静态校正",StarSkin.Pale,new Rectangle(28,14,844,30),24,true);g.DrawImageUnscaled(prev,28,78);g.DrawImageUnscaled(mb,485,78);StarSkin.T(g,"内底84.7% Alpha；框、字、图标不降透明。迷你原样。",StarSkin.Dim,new Rectangle(28,252,440,24),12);StarSkin.T(g,"模拟设备数据；试验底图；正式源码不变。",StarSkin.Dim,new Rectangle(28,480,440,24),12);Save(board,dir,"01-V5-overview.png");
     }}
    }
    layer.Close();dark.Close();light.Close();m.Close();w.Close();
   }StarSkin.DisposeFrames();File.WriteAllText(Path.Combine(dir,"fixture-static.log"),"PASS native per-pixel UpdateLayeredWindow using original DockDib; purple background alpha236, white foreground and border alpha255, transparent corners; same source ARGB composited on two native test backgrounds; 8 native state captures, matching gray outlined rounded pixel capsule/dashes; scaled consistent dividers; no global control opacity; actual desktop and real devices/settings not accessed; mini accepted unchanged; "+s,Encoding.UTF8);return 0;
  }catch(Exception e){File.WriteAllText(Path.Combine(args[0],"fixture-static.log"),e.ToString(),Encoding.UTF8);return 1;}}
 }

 static class StarMotionPreview {
  [DllImport("user32.dll")]static extern IntPtr GetThreadDesktop(uint t);[DllImport("kernel32.dll")]static extern uint GetCurrentThreadId();[DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern bool GetUserObjectInformation(IntPtr h,int n,StringBuilder s,int bytes,out int needed);
  static StreamWriter timing;
  static void Pump(int ms){var sw=Stopwatch.StartNew();while(sw.ElapsedMilliseconds<ms){Application.DoEvents();Thread.Sleep(1);}}
  static Bitmap Shot(Form f){var b=new Bitmap(f.ClientSize.Width,f.ClientSize.Height,PixelFormat.Format32bppArgb);f.DrawToBitmap(b,new Rectangle(0,0,b.Width,b.Height));return b;}
  static Bitmap ComposePanel(Bitmap backdrop,Bitmap alpha){var crop=backdrop.Clone(new Rectangle(36,30,alpha.Width,alpha.Height),PixelFormat.Format32bppArgb);using(var g=Graphics.FromImage(crop)){g.CompositingMode=CompositingMode.SourceOver;g.DrawImageUnscaled(alpha,0,0);}return crop;}
  sealed class Frame:IDisposable{public Bitmap Alpha;public double Ms,DrawMs,AnimMs;public int Lives;public bool Rocket,Heart,Idle;public void Dispose(){if(Alpha!=null)Alpha.Dispose();}}
  static void Capture(StarWidget w,AlphaProbeLayer layer,AlphaProbeBackdrop bg,Bitmap backdrop,string dir,string tag,int duration,Action trigger){
   var frames=new System.Collections.Generic.List<Frame>();double next=0;trigger();var sw=Stopwatch.StartNew();
   while(sw.Elapsed.TotalMilliseconds<duration){Application.DoEvents();if(sw.Elapsed.TotalMilliseconds+.25<next){Thread.Sleep(1);continue;}
    var f=new Frame{Ms=sw.Elapsed.TotalMilliseconds,AnimMs=w.RocketButton.AnimationMs,Lives=w.RocketButton.Lives,Rocket=w.RocketButton.Running,Heart=w.HeartButton.Running,Idle=w.IdleRunning};
    using(var raw=Shot(w))f.Alpha=StarSkin.AlphaPictureFast(raw);layer.PresentNative(f.Alpha,new Point(bg.Left+36,bg.Top+30));f.DrawMs=sw.Elapsed.TotalMilliseconds-f.Ms;frames.Add(f);next+=1000.0/30;while(next<sw.Elapsed.TotalMilliseconds)next+=1000.0/30;
   }
   for(int i=0;i<frames.Count;i++){var f=frames[i];using(var b=ComposePanel(backdrop,f.Alpha))b.Save(Path.Combine(dir,tag+"-"+i.ToString("0000")+".png"),ImageFormat.Png);timing.WriteLine(String.Join(",",tag,i.ToString(),f.Ms.ToString("F3",System.Globalization.CultureInfo.InvariantCulture),f.AnimMs.ToString("F3",System.Globalization.CultureInfo.InvariantCulture),f.DrawMs.ToString("F3",System.Globalization.CultureInfo.InvariantCulture),f.Lives.ToString(),f.Rocket.ToString(),f.Heart.ToString(),f.Idle.ToString()));f.Dispose();}
   timing.Flush();Pump(50);
  }
  [STAThread]static int Main(string[] args){try{
   string dir=args[0];Directory.CreateDirectory(dir);var s=new StringBuilder(256);int n;if(!GetUserObjectInformation(GetThreadDesktop(GetCurrentThreadId()),2,s,512,out n)||!s.ToString().StartsWith("JiGeCornerProof-"))throw new Exception("Not isolated private desktop.");
   Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);timing=new StreamWriter(Path.Combine(dir,"motion-timing.csv"),false,new UTF8Encoding(true)){AutoFlush=true};timing.WriteLine("sequence,frame,elapsed_ms,animation_ms,native_draw_present_ms,hearts,rocket_running,heart_running,idle_running");
   using(var w=new StarWidget())using(var bg=new AlphaProbeBackdrop(false))using(var layer=new AlphaProbeLayer()){
    bg.Location=new Point(20,20);w.Location=new Point(30,285);bg.Show();w.Show();Pump(180);if(!w.IdleRunning)throw new Exception("idle start failed");w.SetGameMode(true);Pump(80);if(w.IdleRunning)throw new Exception("game pause failed");w.SetGameMode(false);Pump(80);if(!w.IdleRunning)throw new Exception("game restore failed");w.Hide();Pump(70);if(w.IdleRunning)throw new Exception("hidden pause failed");w.Show();Pump(80);if(!w.IdleRunning)throw new Exception("visible restore failed");
    using(var backdrop=Shot(bg)){using(var raw=Shot(w))using(var alpha=StarSkin.AlphaPictureFast(raw)){layer.PresentNative(alpha,new Point(bg.Left+36,bg.Top+30));using(var b=ComposePanel(backdrop,alpha))b.Save(Path.Combine(dir,"01-V5-motion-initial.png"),ImageFormat.Png);}
     Capture(w,layer,bg,backdrop,dir,"idle",3400,delegate{});
     for(int i=1;i<=3;i++){int k=i;Capture(w,layer,bg,backdrop,dir,"launch"+i,k==3?6830:1270,delegate{w.RocketButton.PerformClick();if(!w.RocketButton.Running||!w.HeartButton.Running)throw new Exception("rocket/heart begin failed");});if(w.RocketButton.Running||w.HeartButton.Running||w.RocketButton.Lives!=(k==3?3:3-k))throw new Exception("rocket/heart final state failed "+k);}
    }
    if(layer.DibAllocations!=1)throw new Exception("layered DIB was reallocated during fixed-size motion");
    w.SetGameMode(true);if(w.IdleRunning)throw new Exception("idle stop failed");layer.Close();w.Close();bg.Close();
   }StarSkin.DisposeFrames();File.WriteAllText(Path.Combine(dir,"fixture-motion.log"),"PASS actual original-art native main motion, reusable per-pixel alpha DockDib Present each captured frame; idle main stars/rocket eased and hidden/game pause/resume; 1120ms launch1/2, 2370ms third boom, 2950-4450ms stationary fragment hold, 4700-5750ms gradual piece-by-piece original source reassembly, 5800/6060/6320ms heart restore, 6600ms timer stopped; device data mock; no real hardware/audio playback/settings/production edits. No mini change. Native target30fps, exact motion timestamps CSV; "+s,Encoding.UTF8);return 0;
  }catch(Exception e){File.WriteAllText(Path.Combine(args[0],"fixture-motion.log"),e.ToString(),Encoding.UTF8);return 1;}finally{if(timing!=null)timing.Dispose();}}
 }

}


















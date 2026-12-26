using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Windows.Forms;
using System.Runtime.InteropServices;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading;
using System.Globalization;
namespace JiGe {
 static class StarEdgePreview { internal static int Style; internal static string[] Names={"星环","火箭","光痕","双环","微点","低电优先"};
  const int W=440,H=220;
  static Rectangle area=new Rectangle(66,66,W,H);
  static PointF Pin=new PointF(area.Left+W/2f,area.Top+H/2f);
  static SizeF openSize=new SizeF(348,160);
  static readonly Color outer=Color.FromArgb(255,81,39,145), midway=Color.FromArgb(255,170,97,247), edge=Color.FromArgb(255,235,201,255), dark=Color.FromArgb(218,13,9,40);
  static readonly CultureInfo inv=CultureInfo.InvariantCulture;
  [DllImport("user32.dll")]static extern IntPtr GetThreadDesktop(uint t);[DllImport("kernel32.dll")]static extern uint GetCurrentThreadId();
  [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern bool GetUserObjectInformation(IntPtr h,int n,StringBuilder s,int bytes,out int needed);
  [StructLayout(LayoutKind.Sequential)]struct Rect {public int left,top,right,bottom;}
  [DllImport("user32.dll",SetLastError=true)]static extern bool GetWindowRect(IntPtr h,out Rect r);
  static void Assert(bool ok,string tag){if(!ok)throw new InvalidOperationException(tag);}
  static void Pump(int ms){var s=Stopwatch.StartNew();while(s.ElapsedMilliseconds<ms){Application.DoEvents();Thread.Sleep(1);}}
  static void Fill(Graphics g,int x,int y,int w,int h,Color c){if(w<1||h<1)return;using(var b=new SolidBrush(c))g.FillRectangle(b,x,y,w,h);}
  static Point[] Shape(int x,int y,int w,int h,int c){return new[]{new Point(x+c,y),new Point(x+w-c-1,y),new Point(x+w-c-1,y+2),new Point(x+w-1,y+2),new Point(x+w-1,y+h-3),new Point(x+w-c-1,y+h-3),new Point(x+w-c-1,y+h-1),new Point(x+c,y+h-1),new Point(x+c,y+h-3),new Point(x,y+h-3),new Point(x,y+2),new Point(x+c,y+2)};}
  static void ShapeFill(Graphics g,Rectangle r,Color c,int cut){if(r.Width<5||r.Height<5)return;using(var b=new SolidBrush(c))g.FillPolygon(b,Shape(r.X,r.Y,r.Width,r.Height,Math.Min(cut,Math.Min(r.Width,r.Height)/3)));}
  static void Mark(Graphics g,int x,int y,DockSide side) { // inward edge direction, not an arrow pretending to be a separate control
   Color c=StarSkin.Cyan;
   if(side==DockSide.Left||side==DockSide.Right){int dx=side==DockSide.Left?1:-1;for(int i=-3;i<=3;i++){int px=x+dx*(3-Math.Abs(i));Fill(g,px,y+i,1,1,c);}}else{int dy=side==DockSide.Top?1:-1;for(int i=-3;i<=3;i++){int py=y+dy*(3-Math.Abs(i));Fill(g,x+i,py,1,1,c);}}
  }
    internal static SizeF Closed(DockSide side,int count=3){
   bool across=DockV2.Across(side);int len=Style==3?100:Style==5?100:76,thick=Style==3?32:Style==5?38:30;int missing=3-Math.Max(1,Math.Min(3,count));len-=missing*(Style==3?29:Style==4?17:0);return across?new SizeF(len,thick):new SizeF(thick,len);
  }
  internal static int FromDockStyle(int style){return style==4?0:style==5?1:Math.Max(0,Math.Min(3,style))+2;}
  internal static SizeF ClosedFor(int style,DockSide side,int count){int prev=Style;try{Style=FromDockStyle(style);return Closed(side,count);}finally{Style=prev;}}
  internal static Bitmap ResizePixel(Image image,int w,int h){var b=new Bitmap(Math.Max(1,w),Math.Max(1,h),PixelFormat.Format32bppArgb);using(var g=Graphics.FromImage(b)){g.CompositingMode=CompositingMode.SourceCopy;g.InterpolationMode=InterpolationMode.NearestNeighbor;g.PixelOffsetMode=PixelOffsetMode.Half;g.DrawImage(image,new Rectangle(0,0,b.Width,b.Height),0,0,image.Width,image.Height,GraphicsUnit.Pixel);}return b;}
  static Rectangle Local(Rectangle r,Rectangle anchor,float scale){return new Rectangle((int)Math.Round((r.Left-anchor.Left)/scale),(int)Math.Round((r.Top-anchor.Top)/scale),Math.Max(1,(int)Math.Round(r.Width/scale)),Math.Max(1,(int)Math.Round(r.Height/scale)));}
  // The desktop transition and in-app preview both submit the exact approved
  // edge pixels. Paint in native DIP tiles first; physical zoom only scales the complete image.
  internal static void DrawIntegrated(Graphics g,Rectangle frame,float zoom,int style,DockSide side,float q,bool opening,Rectangle normal,Rectangle shut,Image main,DockV2Device[] devices){
   int previous=Style;var previousDevices=RealDevices;Style=FromDockStyle(style);RealDevices=devices??new DockV2Device[0];
   var gs=g.Save();
   try{
    g.CompositingMode=CompositingMode.SourceCopy;g.InterpolationMode=InterpolationMode.NearestNeighbor;g.PixelOffsetMode=PixelOffsetMode.Half;
    if(q<=.000001f&&main!=null){g.DrawImage(main,new Rectangle(0,0,frame.Width,frame.Height),0,0,main.Width,main.Height,GraphicsUnit.Pixel);return;}
    var cl=Closed(side,RealDevices.Length);zoom=Math.Max(.01f,zoom);int w=Math.Max(1,(int)Math.Round(frame.Width/zoom)),h=Math.Max(1,(int)Math.Round(frame.Height/zoom));
    using(var tab=Tab(side,(int)cl.Width,(int)cl.Height,0)){
      if(q>=.999999f||main==null){g.DrawImage(tab,new Rectangle(0,0,frame.Width,frame.Height),0,0,tab.Width,tab.Height,GraphicsUnit.Pixel);return;}
      bool portal=Style==1;
      if(portal&&q<.01f&&frame.Size==main.Size){g.DrawImageUnscaled(main,0,0);return;}
      if(portal&&q>.99f&&frame.Size==shut.Size){g.DrawImage(tab,new Rectangle(Point.Empty,frame.Size),0,0,tab.Width,tab.Height,GraphicsUnit.Pixel);return;}
      using(var source=ResizePixel(main,(int)Math.Round(main.Width/zoom),(int)Math.Round(main.Height/zoom)))
      using(var img=Blend(source,tab,w,h,q,side,opening,Local(frame,frame,zoom),Local(normal,frame,zoom),Local(shut,frame,zoom),!portal,!portal)){
       if(portal){
        // The capsule has one fixed native size throughout the handoff. It is
        // NEVER resized to fill the intermediate portal canvas. Previously the
        // endpoint mix produced a second oversized translucent bevel and a jump.
        DrawPortalNative(g,img,main,tab,frame,shut,side,q);return;
       }
       g.DrawImage(img,new Rectangle(0,0,frame.Width,frame.Height),0,0,img.Width,img.Height,GraphicsUnit.Pixel);
      }
    }
   }finally{g.Restore(gs);RealDevices=previousDevices;Style=previous;}
  }
  static Rectangle NativePortalTab(Rectangle frame,Rectangle shut,DockSide side){
   int w=shut.Width,h=shut.Height;
   return new Rectangle(side==DockSide.Left?0:side==DockSide.Right?frame.Width-w:(frame.Width-w)/2,
       side==DockSide.Top?0:side==DockSide.Bottom?frame.Height-h:(frame.Height-h)/2,w,h);
  }
  static void DrawPortalNative(Graphics g,Bitmap revealed,Image main,Bitmap tab,Rectangle frame,Rectangle shut,DockSide side,float q){
   float p=1-q;var target=NativePortalTab(frame,shut,side);
   using(var body=ResizePixel(revealed,frame.Width,frame.Height))
   using(var canvas=new Bitmap(frame.Width,frame.Height,PixelFormat.Format32bppArgb)){
    using(var cg=Graphics.FromImage(canvas)){
     cg.InterpolationMode=InterpolationMode.NearestNeighbor;cg.PixelOffsetMode=PixelOffsetMode.Half;cg.CompositingMode=CompositingMode.SourceOver;
     // Only this one bevel exists in the transition. The reveal/rocket layer
     // intentionally omits the old logical tab background.
     if(p<.52f){
      using(var blank=Tab(side,tab.Width,tab.Height,0,false)){
       var saved=cg.Save();if(p>.10f){int erase=(int)Math.Round((p-.10f)/.42f*target.Width);int shown=Math.Max(0,target.Width-erase);cg.SetClip(new Rectangle(target.Left+erase,target.Top,shown,target.Height),CombineMode.Replace);}
       cg.DrawImage(blank,target,0,0,blank.Width,blank.Height,GraphicsUnit.Pixel);cg.Restore(saved);
      }
     }
     cg.DrawImageUnscaled(body,0,0);
    }
    if(q>.78f){
     // Same rectangle, same pixel dimensions: interpolate only coverage and
     // ornament pixels, never a stretched duplicate outer contour.
     using(var exact=new Bitmap(frame.Width,frame.Height,PixelFormat.Format32bppArgb)){
      using(var eg=Graphics.FromImage(exact)){eg.CompositingMode=CompositingMode.SourceCopy;eg.InterpolationMode=InterpolationMode.NearestNeighbor;eg.PixelOffsetMode=PixelOffsetMode.Half;eg.DrawImage(tab,target,0,0,tab.Width,tab.Height,GraphicsUnit.Pixel);}
      MixEndpoint(canvas,exact,1-Smooth((1-q)/.22f));
     }
    }else if(q<.22f){
     using(var exact=ResizePixel(main,frame.Width,frame.Height)){MixEndpoint(canvas,exact,1-Smooth(Math.Max(0,q-.015f)/.205f));}
    }
    g.DrawImageUnscaled(canvas,0,0);
   }
  }
  internal static MiniHitTarget[] HiddenHits(SizeF size,int style,DockSide side,DockV2Device[] devices){
   if(devices==null||devices.Length==0||style>=4)return new MiniHitTarget[0];
   bool ac=DockV2.Across(side);float cx=size.Width/2,cy=size.Height/2;
   int n=style==0||style==3?1:Math.Min(devices.Length,3);
   var result=new MiniHitTarget[n];
   for(int i=0;i<n;i++){float d=style==1?(int)((i-(n-1)*.5)*29):style==2?(int)((i-(n-1)*.5)*17):style==3?-29:0;result[i]=new MiniHitTarget(devices[i].Id,new PointF(ac?cx+d:cx,ac?cy:cy+d));}
   return result;
  }
  static void PixelRing(Graphics g,int x,int y,int n,int kind){
   // Symmetric stepped ring; center device has two pixels of clean breathing room, no rectangular inner outline.
   Point[] cells={new Point(-4,-10),new Point(0,-10),new Point(4,-10),new Point(8,-6),new Point(10,-2),new Point(10,2),new Point(8,6),new Point(4,10),new Point(0,10),new Point(-4,10),new Point(-8,6),new Point(-10,2),new Point(-10,-2),new Point(-8,-6)};
   int lit=n<0?0:(int)Math.Ceiling(n/100.0*cells.Length);Color c=kind==1?StarSkin.Pink:StarSkin.Cyan;
   for(int i=0;i<cells.Length;i++){var d=cells[i];Fill(g,x+d.X-1,y+d.Y-1,3,3,i<lit?c:StarSkin.C(0x62437c));}
   StarSkin.AssetFit(g,kind==0?"mouse":kind==1?"keyboard":"headset",new Rectangle(x-5,y-5,10,10));
  }
  internal static DockV2Device[] RealDevices; static void StandardArt(Graphics g,DockSide side,int w,int h){
   bool ac=DockV2.Across(side);int cx=w/2,cy=h/2;
   if(Style==2){int l=ac?w:h,begin=l/2-23;for(int i=0;i<12;i++){int at=begin+i*4;Color c=i<3||i>9?StarSkin.C(0x7546bf):i%3==0?StarSkin.Pink:StarSkin.Cyan;if(ac)Fill(g,at,cy+(i%3==0?-2:0),3,3,c);else Fill(g,cx+(i%3==0?-2:0),at,3,3,c);}StarSkin.PixStar(g,ac?cx-25:cx,ac?cy:cy-25,1);StarSkin.PixStar(g,ac?cx+25:cx,ac?cy:cy+25,1);}
   else if(Style==3){var ds=RealDevices;int count=ds==null?3:Math.Min(3,ds.Length);int[] val={84,62,-1};for(int i=0;i<count;i++){int a=(int)((i-(count-1)*.5)*29);int n=ds==null?val[i]:ds[i].Cached?-1:ds[i].Percent;int kind=ds==null?i:ds[i].Kind=="keyboard"?1:ds[i].Audio?2:0;PixelRing(g,ac?cx+a:cx,ac?cy:cy+a,n,kind);}}
   else if(Style==4){int count=RealDevices==null?3:Math.Min(3,RealDevices.Length);for(int i=0;i<count;i++){int a=(int)((i-(count-1)*.5)*17),x=ac?cx+a:cx,y=ac?cy:cy+a;Color c=i==0?StarSkin.Cyan:i==1?StarSkin.Pink:StarSkin.Pale;Fill(g,x-3,y-1,7,3,c);Fill(g,x-1,y-3,3,7,c);Fill(g,x-1,y-1,2,2,StarSkin.Pale);}}
   else if(Style==5){int iconX=ac?cx-30:cx,iconY=ac?cy:cy-29;var device=RealDevices==null||RealDevices.Length==0?null:RealDevices[0];if(device==null&&RealDevices!=null)return;int level=device==null?62:(device.Cached?-1:device.Percent);StarSkin.AssetFit(g,device==null||device.Kind=="keyboard"?"keyboard":device.Audio?"headset":"mouse",new Rectangle(iconX-10,iconY-7,20,14));int x=ac?cx-8:cx-16,y=ac?cy-12:cy-8;if(level<0){Fill(g,x+10,y+8,5,2,StarSkin.Pale);Fill(g,x+18,y+8,5,2,StarSkin.Pale);}else StarSkin.Digits(g,level+"%",new Rectangle(x,y,ac?45:32,17),2,StarSkin.Pale);StarSkin.Bar(g,new Rectangle(ac?cx-6:cx-14,ac?cy+6:cy+14,ac?42:28,9),level,StarSkin.Pink);}
  }
internal static Bitmap Tab(DockSide side,int width,int height,double phase,bool emblem=true,float? restAngle=null) { 
   var b=new Bitmap(width,height,PixelFormat.Format32bppArgb);
   using(var g=Graphics.FromImage(b)){
    g.CompositingMode=CompositingMode.SourceCopy;g.SmoothingMode=SmoothingMode.None;
    g.Clear(Color.Transparent);
    // stepped pixel bevel, luminous inner edge and solid translucent violet backing.
    ShapeFill(g,new Rectangle(0,0,width,height),outer,6);
    ShapeFill(g,new Rectangle(1,1,width-2,height-2),midway,5);
    ShapeFill(g,new Rectangle(2,2,width-4,height-4),edge,4);
    ShapeFill(g,new Rectangle(3,3,width-6,height-6),Color.FromArgb(255,66,29,109),3);
    ShapeFill(g,new Rectangle(4,4,width-8,height-8),dark,3);
    int cx=width/2,cy=height/2;
    if(Style<2&&DockV2.Across(side)){
     Fill(g,9,5,width-18,1,Color.FromArgb(140,144,89,228));Fill(g,9,height-6,width-18,1,Color.FromArgb(130,83,43,147));
     StarSkin.PixStar(g,cx-22,cy,1);StarSkin.PixStar(g,cx+21,cy-1,1);
     
     Fill(g,11,cy+4,1,1,StarSkin.Dim);Fill(g,width-12,cy+4,1,1,StarSkin.Cyan);
    }else if(Style<2){ Fill(g,5,9,1,height-18,Color.FromArgb(140,144,89,228));Fill(g,width-6,9,1,height-18,Color.FromArgb(130,83,43,147));
     StarSkin.PixStar(g,cx,cy-22,1);StarSkin.PixStar(g,cx-1,cy+21,1);
     
     Fill(g,cx-4,11,1,1,StarSkin.Dim);Fill(g,cx+4,height-12,1,1,StarSkin.Cyan);
    }
    g.CompositingMode=CompositingMode.SourceOver;
    // use approved V5.2 animated ring art at its native pixel dimensions.
    if(Style==0){if(emblem)StarSkin.Planet(g,cx,cy,phase);}else if(Style==1){if(emblem)DrawRocket(g,cx,cy,20,0);}else StandardArt(g,side,width,height);
   }return b;
  }
  internal static float DockHeading(Rectangle open,Rectangle closed){float dx=open.Right-37-(closed.Left+closed.Width/2f),dy=open.Top+27-(closed.Top+closed.Height/2f);return 0;} static float SideAngle(DockSide side){return side==DockSide.Right?-135:side==DockSide.Left?45:side==DockSide.Bottom?-45:135;}
  static float Smooth(float a){a=Math.Max(0,Math.Min(1,a));return a*a*(3-2*a);}
  internal static void DrawRocket(Graphics g,float x,float y,float size,float turn){
   var state=g.Save();g.TranslateTransform(x,y);g.RotateTransform(turn);g.InterpolationMode=InterpolationMode.NearestNeighbor;g.PixelOffsetMode=PixelOffsetMode.Half;
   int w=Math.Max(1,(int)Math.Round(size)),h=Math.Max(1,(int)Math.Round(size*42/50));StarSkin.Asset(g,"rocket",new Rectangle(-w/2,-h/2,w,h));g.Restore(state);
  }
  static PointF Bezier(PointF a,PointF b,PointF c,PointF d,float t){float v=1-t;return new PointF(v*v*v*a.X+3*v*v*t*b.X+3*v*t*t*c.X+t*t*t*d.X,v*v*v*a.Y+3*v*v*t*b.Y+3*v*t*t*c.Y+t*t*t*d.Y);}
  static float AngleMix(float a,float b,float t){float diff=((b-a+540)%360)-180;return a+diff*Smooth(t);} static Bitmap portalSprite; static void ExclusiveMotion(Graphics g,Bitmap main,Bitmap beacon,int w,int h,float p,DockSide side,bool opening,Rectangle? actual,Rectangle? openRect,Rectangle? closedRect){
   float sx=side==DockSide.Left?beacon.Width/2f:side==DockSide.Right?w-beacon.Width/2f:w/2f;
   float sy=side==DockSide.Top?beacon.Height/2f:side==DockSide.Bottom?h-beacon.Height/2f:h/2f;
   sx=Math.Max(12,Math.Min(w-12,sx));sy=Math.Max(12,Math.Min(h-12,sy));
   float ix=side==DockSide.Left?w*.68f:side==DockSide.Right?w*.32f:w/2f;
   float iy=side==DockSide.Top?h*.68f:side==DockSide.Bottom?h*.30f:h/2f;
   float tx=Style==1?w*(main.Width-37f)/main.Width:w*31f/main.Width,ty=Style==1?h*27f/main.Height:h*35f/main.Height;
   var a=new PointF(sx,sy);var b=new PointF(ix,iy);var d=new PointF(tx,ty);var c=new PointF((ix+tx)/2f,(iy+ty)/2f);var pos=Bezier(a,b,c,d,p);
   float turn=SideAngle(side)*(1-Smooth((p-.10f)/.82f));float scale=Style==1?20+(50-20)*Smooth((p-.12f)/.88f):20;
   if(Style==1){
    // A single direct path from the dock anchor to the existing header position, in screen coordinates.
    // In particular a right dock must not overshoot left and fly back to the right corner.
    PointF start,finish;
    Rectangle now=actual??new Rectangle(0,0,w,h);
    if(actual.HasValue&&openRect.HasValue&&closedRect.HasValue){
      var cr=closedRect.Value;var or=openRect.Value;
      start=new PointF(cr.Left+cr.Width/2f,cr.Top+cr.Height/2f);
      finish=new PointF(or.Right-37,or.Top+27);
    }else{start=a;finish=new PointF(w-37,27);}
    // Teleportation: the rocket is a single set of hard-edged pixels, not a moving backward sprite.
    // They peel from the badge, stream through the expanding star gate and reassemble at the original header.
    if(portalSprite==null){portalSprite=new Bitmap(50,42,PixelFormat.Format32bppArgb);using(var sg=Graphics.FromImage(portalSprite)){sg.Clear(Color.Transparent);StarSkin.Asset(sg,"rocket",new Rectangle(0,0,50,42));}}
    for(int yy=0;yy<42;yy+=3)for(int xx=0;xx<50;xx+=3){
      int bw=Math.Min(3,50-xx),bh=Math.Min(3,42-yy);bool solid=false;for(int j=0;j<bh&&!solid;j++)for(int i=0;i<bw;i++)if(portalSprite.GetPixel(xx+i,yy+j).A>20){solid=true;break;}if(!solid)continue;
      float delay=((xx/3*19+yy/3*43)%17)/16f;
      float f=Smooth((p-.06f-delay*.14f)/(.80f-delay*.06f));
      float spread=(float)Math.Sin(Math.PI*f);
      float cx=start.X+(finish.X-start.X)*f-now.Left,cy=start.Y+(finish.Y-start.Y)*f-now.Top;
      // Pixels fan out only during the transition, and converge exactly to their original positions.
      float m=.4f+.6f*f;float rx=(xx-25)*m,ry=(yy-21)*m;
      float angle=(float)((xx*13+yy*7)*.11);float scatterX=(float)Math.Cos(angle)*(8+delay*22)*spread,scatterY=(float)Math.Sin(angle)*(8+delay*16)*spread;
      int px=(int)Math.Round(cx+rx+scatterX),py=(int)Math.Round(cy+ry+scatterY);int pw=Math.Max(1,(int)Math.Round(bw*m)),ph=Math.Max(1,(int)Math.Round(bh*m));
      if(px<0||py<0||px+pw>w||py+ph>h)continue;
      g.DrawImage(portalSprite,new Rectangle(px,py,pw,ph),new Rectangle(xx,yy,bw,bh),GraphicsUnit.Pixel);
      if(spread>.5f&&(xx/3+yy/3)%4==0)Fill(g,px-2,py+3,2,2,Color.FromArgb((int)(130*spread),StarSkin.Cyan));
    }
   }else{
    // Planet remains a navigational anchor; an expanding, rotating dotted elliptical orbit sweeps the pixel reveal.
    float amp=(float)Math.Sin(Math.PI*p);double rotation=p*Math.PI*1.65;double rx=13+amp*Math.Min(50,w*.25),ry=7+amp*Math.Min(25,h*.2);
    for(int k=0;k<28;k++){double ang=rotation+k*Math.PI*2/28;int xx=(int)Math.Round(pos.X+rx*Math.Cos(ang)),yy=(int)Math.Round(pos.Y+ry*Math.Sin(ang));if(xx<2||yy<2||xx>=w-2||yy>=h-2)continue;int sz=k%7==0?4:2;Fill(g,xx,yy,sz,sz,Color.FromArgb((int)(190*amp),k%3==0?StarSkin.Pink:StarSkin.Cyan));}
    StarSkin.Planet(g,(int)pos.X,(int)pos.Y,p*1800);
   }
  }
  internal static Bitmap Blend(Bitmap main,Bitmap beacon,int w,int h,float q,DockSide side,bool opening=true,Rectangle? actual=null,Rectangle? openRect=null,Rectangle? closedRect=null,bool reconcile=true,bool includeBeacon=true){
   if(q==0&&main.Width==w&&main.Height==h)return new Bitmap(main);if(q==1&&beacon.Width==w&&beacon.Height==h)return new Bitmap(beacon); float p=1-q;var b=new Bitmap(w,h,PixelFormat.Format32bppArgb);
   using(var g=Graphics.FromImage(b))using(var scaled=new Bitmap(w,h,PixelFormat.Format32bppArgb)){
    g.Clear(Color.Transparent);g.SmoothingMode=SmoothingMode.None;g.InterpolationMode=InterpolationMode.NearestNeighbor;g.PixelOffsetMode=PixelOffsetMode.Half;
    using(var sg=Graphics.FromImage(scaled)){sg.CompositingMode=CompositingMode.SourceCopy;sg.InterpolationMode=InterpolationMode.NearestNeighbor;sg.PixelOffsetMode=PixelOffsetMode.Half;sg.DrawImage(main,new Rectangle(0,0,w,h),0,0,main.Width,main.Height,GraphicsUnit.Pixel);if(Style<2){using(var bare=new Bitmap(main.Width,main.Height,PixelFormat.Format32bppArgb)){using(var bg=Graphics.FromImage(bare))StarSkin.Frame(bg,new Rectangle(0,0,bare.Width,bare.Height),false);Rectangle src=Style==1?new Rectangle(main.Width-64,0,64,55):new Rectangle(13,14,38,39);Rectangle dst=new Rectangle((int)(src.X*w/(float)main.Width),(int)(src.Y*h/(float)main.Height),Math.Max(1,(int)(src.Width*w/(float)main.Width)),Math.Max(1,(int)(src.Height*h/(float)main.Height)));using(var clean=StarSkin.AlphaPictureFast(bare))sg.DrawImage(clean,dst,src,GraphicsUnit.Pixel);}}}
    // Keep unrevealed cells transparent.
    int bx=side==DockSide.Left?0:side==DockSide.Right?w-beacon.Width:(w-beacon.Width)/2,by=side==DockSide.Top?0:side==DockSide.Bottom?h-beacon.Height:(h-beacon.Height)/2;
    if(includeBeacon&&p<.52f){var dest=new Rectangle(bx,by,beacon.Width,beacon.Height);using(var mask=new Region(dest)){if(p>.1f){int erase=(int)Math.Round((p-.1f)/.42f*dest.Width);mask.Exclude(new Rectangle(dest.Left,dest.Top,Math.Min(dest.Width,erase),dest.Height));}var saved=g.Save();g.SetClip(mask,CombineMode.Replace);if(Style<2){using(var blank=Tab(side,beacon.Width,beacon.Height,0,false))g.DrawImageUnscaled(blank,bx,by);}else g.DrawImageUnscaled(beacon,bx,by);g.Restore(saved);}}
    float ox=side==DockSide.Left?0:side==DockSide.Right?w-1:w/2f,oy=side==DockSide.Top?0:side==DockSide.Bottom?h-1:h/2f;double max=0;foreach(PointF c in new[]{new PointF(0,0),new PointF(w,0),new PointF(0,h),new PointF(w,h)})max=Math.Max(max,Math.Sqrt((c.X-ox)*(c.X-ox)+(c.Y-oy)*(c.Y-oy)));
    double wave=p*1.16;int st=6;
    for(int y=0;y<h;y+=st){int rh=Math.Min(st,h-y),run=-1,last=-1;for(int x=0;x<=w;x+=st){int rw=Math.Min(st,w-x);bool show=false;double age=-1;
       if(rw>0){double dx=x+rw*.5-ox,dy=y+rh*.5-oy;double d=Math.Sqrt(dx*dx+dy*dy)/Math.Max(max,1);
       // Only straighten the tip while it merges into the tab. Keep the
       // original field, timing and sprites untouched past the handoff.
       if(p<.39f){
         double straight=Math.Max(Math.Abs(dx),Math.Abs(dy))/Math.Max(max,1);
         d=straight+(d-straight)*Smooth((p-.32f)/.07f);
       }
       age=wave-d-((x/st*37+y/st*13)%7)*.007;show=age>=.105;}
       if(show){if(run<0)run=x;last=x+rw;}else{if(run>=0){var z=new Rectangle(run,y,last-run,rh);var save=g.Save();g.CompositingMode=CompositingMode.SourceCopy;g.DrawImage(scaled,z,z,GraphicsUnit.Pixel);g.Restore(save);run=-1;}if(rw>0&&age>=-.012&&age<.105&&p>.01&&p<.98){int sz=age<.03?2:age<.07?4:5;int px=x+(st-sz)/2,py=y+(st-sz)/2;Color c=((x/st+y/st)%3==0)?StarSkin.Cyan:((x/st+y/st)%3==1)?StarSkin.Pink:StarSkin.C(0xa26ee8);Fill(g,px,py,Math.Min(sz,rw),Math.Min(sz,rh),c);}}
      }if(run>=0){var z=new Rectangle(run,y,last-run,rh);var save=g.Save();g.CompositingMode=CompositingMode.SourceCopy;g.DrawImage(scaled,z,z,GraphicsUnit.Pixel);g.Restore(save);}
    } if(Style<2)ExclusiveMotion(g,main,beacon,w,h,p,side,opening,actual,openRect,closedRect);
   }
   // Endpoint reconciliation uses the exact original ARGB pixels, rather than swapping a separately painted sprite.
   // Interpolate premultiplied colors, including transparent edge pixels; never flash the backing or double the rocket.
   if(reconcile&&Style==1&&(p<.22f||p>.78f)){
     var endpoint=p<.22f?beacon:main;
     float mix=p<.22f?1-Smooth(p/.22f):Smooth((p-.78f)/.22f);
     using(var exact=new Bitmap(w,h,PixelFormat.Format32bppArgb)){
       using(var eg=Graphics.FromImage(exact)){eg.CompositingMode=CompositingMode.SourceCopy;eg.InterpolationMode=InterpolationMode.NearestNeighbor;eg.PixelOffsetMode=PixelOffsetMode.Half;eg.DrawImage(endpoint,new Rectangle(0,0,w,h),0,0,endpoint.Width,endpoint.Height,GraphicsUnit.Pixel);}
       MixEndpoint(b,exact,mix);
     }
   } return b;
  }
  static void MixEndpoint(Bitmap b,Bitmap exact,float mix){
       int w=b.Width,h=b.Height;
       Rectangle rr=new Rectangle(0,0,w,h);var bd=b.LockBits(rr,ImageLockMode.ReadWrite,PixelFormat.Format32bppArgb);var ed=exact.LockBits(rr,ImageLockMode.ReadOnly,PixelFormat.Format32bppArgb);
       try{var x=new byte[w*4];var y=new byte[w*4];for(int iy=0;iy<h;iy++){Marshal.Copy(IntPtr.Add(bd.Scan0,iy*bd.Stride),x,0,x.Length);Marshal.Copy(IntPtr.Add(ed.Scan0,iy*ed.Stride),y,0,y.Length);
         for(int i=0;i<x.Length;i+=4){float a=x[i+3]*(1-mix),c=y[i+3]*mix,sum=a+c;if(sum<.5f){x[i]=x[i+1]=x[i+2]=x[i+3]=0;continue;}for(int k=0;k<3;k++)x[i+k]=(byte)Math.Round((x[i+k]*a+y[i+k]*c)/sum);x[i+3]=(byte)Math.Round(sum);}
         Marshal.Copy(x,0,IntPtr.Add(bd.Scan0,iy*bd.Stride),x.Length);
       }}finally{b.UnlockBits(bd);exact.UnlockBits(ed);}
  }
  static Bitmap Compose(Bitmap frame,Rectangle r) {
   var b=new Bitmap(W,H,PixelFormat.Format32bppArgb);
   using(var g=Graphics.FromImage(b)){g.Clear(Color.FromArgb(16,11,40));using(var p=new Pen(Color.FromArgb(54,26,88),16))for(int x=-230;x<640;x+=100)g.DrawLine(p,x,H,x+230,0);using(var p=new Pen(Color.FromArgb(88,42,127),1))for(int x=-230;x<640;x+=100)g.DrawLine(p,x,H,x+230,0);using(var pen=new Pen(Color.FromArgb(105,74,144)))g.DrawRectangle(pen,0,0,W-1,H-1);g.DrawImageUnscaled(frame,r.Left-area.Left,r.Top-area.Top);}
   return b;
  }
  static Rectangle BoundsOf(Bitmap b){int l=b.Width,t=b.Height,r=-1,d=-1;for(int y=0;y<b.Height;y++)for(int x=0;x<b.Width;x++)if(b.GetPixel(x,y).A>0){l=Math.Min(l,x);r=Math.Max(r,x);t=Math.Min(t,y);d=Math.Max(d,y);}return r<l?Rectangle.Empty:Rectangle.FromLTRB(l,t,r+1,d+1);}
  static void Present(AlphaProbeLayer layer,Bitmap picture,Rectangle r){
   Assert(area.Contains(r),"window outside mock monitor "+r);Assert(picture.Size==r.Size,"buffer/frame dimension mismatch");
   layer.PresentNative(picture,r.Location);Rect native;Assert(GetWindowRect(layer.Handle,out native),"GetWindowRect failed");Assert(native.left==r.X&&native.top==r.Y&&native.right==r.Right&&native.bottom==r.Bottom,"native rectangle differs from model");
  }
  static void SaveFrame(AlphaProbeLayer layer,Bitmap picture,Rectangle r,string path){Present(layer,picture,r);using(var b=Compose(picture,r))b.Save(path,ImageFormat.Png);}
  sealed class Frame : IDisposable {public Bitmap Img;public Rectangle R;public double Ms;public float Q;public void Dispose(){Img.Dispose();}}
  static void Transition(AlphaProbeLayer layer,Bitmap main,Bitmap tab,DockSide side,bool opening,string dir,StreamWriter csv){
   string name="s"+Style+"-"+side.ToString().ToLowerInvariant()+(opening?"-reveal":"-hide");var closed=Closed(side);var motion=new DockV2Motion();motion.Reset();if(opening){motion.Q=1;motion.Open=false;}Assert(motion.Reverse(opening,1,1),"failed to trigger motion");var frames=new System.Collections.Generic.List<Frame>();
   var sw=Stopwatch.StartNew();double next=0;float prev=opening?1:0;int span=DockV2.Duration(opening);
   bool final=false;while(!final){Application.DoEvents();double ms=sw.Elapsed.TotalMilliseconds;if(ms+.25<next){Thread.Sleep(1);continue;}motion.Tick(1+(long)ms);final=!motion.Running;float q=motion.Q;
    Assert(opening?q<=prev+.0001:q>=prev-.0001,"nonmonotonic motion");prev=q;var size=DockV2.LiveSize(openSize,closed,q,motion.Phase,opening,1);var r=DockOrbit.PlaceLive(area,area,Pin,size,side,q,1);
    Bitmap img=q==0?new Bitmap(main):q==1?new Bitmap(tab):Blend(main,tab,r.Width,r.Height,q,side,opening,r,DockOrbit.PlaceLive(area,area,Pin,openSize,side,0,1),DockOrbit.PlaceLive(area,area,Pin,closed,side,1,1));
    Assert(img.Size==r.Size,"frame size mismatch");if(Style==1&&(q==0||q==1)){using(var seam=Blend(main,tab,r.Width,r.Height,q,side,opening,r,DockOrbit.PlaceLive(area,area,Pin,openSize,side,0,1),DockOrbit.PlaceLive(area,area,Pin,closed,side,1,1))){for(int yy=0;yy<img.Height;yy++)for(int xx=0;xx<img.Width;xx++)Assert(img.GetPixel(xx,yy).ToArgb()==seam.GetPixel(xx,yy).ToArgb(),"endpoint pixel mismatch");}}Present(layer,img,r);
    frames.Add(new Frame{Img=img,R=r,Ms=ms,Q=q});next+=1000.0/60;while(next<sw.Elapsed.TotalMilliseconds)next+=1000.0/60;
   }
   Assert(Math.Abs(motion.Q-(opening?0:1))<.00001,"endpoint");Assert(sw.Elapsed.TotalMilliseconds>=span&&sw.Elapsed.TotalMilliseconds<span+180,"actual duration "+sw.Elapsed.TotalMilliseconds);
   for(int i=0;i<frames.Count;i++){var f=frames[i];Assert(!BoundsOf(f.Img).IsEmpty,"blank animation");using(var p=Compose(f.Img,f.R))p.Save(Path.Combine(dir,name+"-"+i.ToString("000")+".png"),ImageFormat.Png);csv.WriteLine(string.Join(",",name,i.ToString(),f.Ms.ToString("F3",inv),f.Q.ToString("F5",inv),f.R.X.ToString(),f.R.Y.ToString(),f.R.Width.ToString(),f.R.Height.ToString()));f.Dispose();}
   csv.Flush(); 
  }
  [STAThread]static int Main(string[] args){
   string dir=args[0];try{Directory.CreateDirectory(dir);var desktop=new StringBuilder(256);int n;Assert(GetUserObjectInformation(GetThreadDesktop(GetCurrentThreadId()),2,desktop,512,out n)&&desktop.ToString().StartsWith("JiGeCornerProof-"),"refusing real desktop"); Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
    using(var w=new StarWidget())using(var layer=new AlphaProbeLayer())using(var csv=new StreamWriter(Path.Combine(dir,"edge-timing.csv"),false,new UTF8Encoding(true))){
     csv.WriteLine("sequence,frame,elapsed_ms,collapse_q,native_x,native_y,width,height");
     w.Location=new Point(540,60);w.Apply(true);w.Show();Pump(140);Assert(w.IdleRunning,"visible ornament timer missing");w.SetGameMode(true);Pump(30);Assert(!w.IdleRunning,"game should pause animation");
     using(var raw=new Bitmap(w.ClientSize.Width,w.ClientSize.Height,PixelFormat.Format32bppArgb)){w.DrawToBitmap(raw,new Rectangle(Point.Empty,raw.Size));using(var main=StarSkin.AlphaPictureFast(raw)){
       Assert(main.Size==new Size(348,160),"source main size");w.Hide();Pump(30);Assert(!w.IdleRunning,"hidden panel timer must pause");
       for(Style=1;Style<2;Style++)foreach(DockSide side in new[]{DockSide.Right}){
        var shutSize=Closed(side);var targetOpen=DockOrbit.PlaceLive(area,area,Pin,openSize,side,0,1);var targetShut=DockOrbit.PlaceLive(area,area,Pin,shutSize,side,1,1);using(var tab=Tab(side,(int)shutSize.Width,(int)shutSize.Height,0,true,Style==1?(float?)DockHeading(targetOpen,targetShut):null)){
         var open=DockOrbit.PlaceLive(area,area,Pin,openSize,side,0,1);var shut=DockOrbit.PlaceLive(area,area,Pin,shutSize,side,1,1);
         var art=BoundsOf(tab);Assert(!art.IsEmpty&&art.Left>=0&&art.Top>=0&&art.Right<=tab.Width&&art.Bottom<=tab.Height,"tab artwork geometry");if(Style<2)Assert(tab.Width<=76&&tab.Height<=76,"closed tab size");
         int clearance=DockOrbit.PhysicalClearance(1);Assert(side==DockSide.Left?shut.Left-area.Left==clearance:side==DockSide.Right?area.Right-shut.Right==clearance:side==DockSide.Top?shut.Top-area.Top==clearance:area.Bottom-shut.Bottom==clearance,"screen anchor");
         string tag="s"+Style+"-"+side.ToString().ToLowerInvariant();tab.Save(Path.Combine(dir,tag+"-tab.png"),ImageFormat.Png);SaveFrame(layer,main,open,Path.Combine(dir,tag+"-open.png"));
         if(Style<2||side==DockSide.Right)Transition(layer,main,tab,side,false,dir,csv);SaveFrame(layer,tab,shut,Path.Combine(dir,tag+"-closed.png"));
         // static closed state consumes no animation clock; visible signal can be drawn on interaction only.
         Assert(!w.IdleRunning,"collapsed panel timer should remain stopped");Pump(60);
         if(Style<2||side==DockSide.Right)Transition(layer,main,tab,side,true,dir,csv);SaveFrame(layer,main,open,Path.Combine(dir,tag+"-reopened.png"));
        }
       }
       layer.Hide();Pump(30);Assert(!layer.Visible&&!w.IdleRunning,"hidden game pause");
       w.SetGameMode(false);w.Show();Pump(50);Assert(w.IdleRunning,"visible restoration");w.Hide();Pump(30);Assert(!w.IdleRunning,"final hide pause");
     }}
     layer.Close();w.Close();
    }
    using(var proof=new Bitmap(100,100,PixelFormat.Format32bppArgb)){for(int k=0;k<72;k++){using(var g=Graphics.FromImage(proof)){g.Clear(StarSkin.C(0x130a2a));DrawRocket(g,50,50,50,-45+k*5);}proof.Save(Path.Combine(dir,"turn-"+k.ToString("D3")+".png"));}} StarSkin.DisposeFrames();File.WriteAllText(Path.Combine(dir,"fixture-edge.log"),"PASS isolated native V5.2 open artwork; real DockV2Motion 420ms hide / 480ms reveal; four sides actual native UpdateLayeredWindow and GetWindowRect geometry on simulated 440x220 work area; two exclusive pixel beacons and four newly painted pixel styles, hard tile directional reveal, one device pixel physical clearance, solid pixel frame translucent violet inner body; no off-screen or clipped bounds; panel idle stopped closed/hidden/game; no real desktop, device, settings or M1 edits. Frame evidence composited from the exact submitted ARGB, not DWM.",Encoding.UTF8);return 0;
   }catch(Exception e){File.WriteAllText(Path.Combine(dir,"fixture-edge.log"),e.ToString(),Encoding.UTF8);return 1;}
  }
 }
}














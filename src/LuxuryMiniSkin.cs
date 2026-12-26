using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
namespace JiGe {
 internal static partial class WidgetArt {
  internal static void MiniLuxuryShell(Graphics g,RectangleF r,float radius,int theme){var ui=new WidgetUiPreferences{WidgetTheme=theme};using(var path=ThemeOutline(r,radius,theme))DrawMaterialShell(g,path,r,radius,100,ui,0,0);}
  internal static void MiniLuxuryShimmer(Graphics g,RectangleF r,float radius,GlassMotionFrame f,int theme){
   if(f.Energy<.005f)return;
   float energy=Math.Min(1,f.Energy),x=r.Left+r.Width*(.5f+.46f*f.Pointer.X),y=r.Top+r.Height*(.5f+.42f*f.Pointer.Y);
   float span=Math.Max(r.Width,r.Height)*1.8f,w=Math.Max(24,r.Width*.14f);
   var save=g.Save();using(var outline=ThemeOutline(r,radius,theme))g.SetClip(outline,CombineMode.Intersect);
   g.TranslateTransform(x,y);g.RotateTransform(-23+f.Direction.X*4+f.Direction.Y*3);
   var band=new RectangleF(-w/2,-span/2,w,span);
   using(var brush=new LinearGradientBrush(band,Color.Transparent,Color.Transparent,LinearGradientMode.Horizontal)){
      int peak=(int)((theme==10?63:47)*energy);
      brush.InterpolationColors=new ColorBlend{Colors=new[]{Color.Transparent,Color.FromArgb((int)(peak*.18f),255,221,159),Color.FromArgb((int)(peak*.58f),255,228,173),Color.FromArgb(peak,255,245,212),Color.FromArgb((int)(peak*.28f),244,215,151),Color.Transparent},Positions=new[]{0f,.24f,.46f,.53f,.72f,1f}};
      g.FillRectangle(brush,band);
   }g.Restore(save);
}
  internal static void MiniLuxuryGem(Graphics g,float x,float y,float w,float h){DrawGem(g,x,y,w,h,0,.2,1);}
  internal static void MiniLuxuryOriginalRing(Graphics g,QuickDeviceContext c,PointF point,float radius,int theme){
   var u=new WidgetUiPreferences{WidgetTheme=theme,Accent=ThemeCatalog.Accent(theme),IconStyle=c.IconStyle};
   int n;float fraction=!c.Audio&&!c.F1&&(!c.Controller||c.HasDisplayPercent)&&Int32.TryParse((c.Level??"").TrimEnd('%'),out n)?Math.Max(0,Math.Min(1,n/100f)):0;
   var read=new Reading("专属预览"){Level=c.Level??"",Charge=c.Charge??"",Cached=c.Cached};
   var fg=ThemeCatalog.Foreground(u,Color.Empty);
   var color=ThemeCatalog.Ring(read,0,u,false,c.Kind,0);
   var state=g.Save();g.TranslateTransform(point.X,point.Y);g.ScaleTransform(radius/36f,radius/36f);
   // Invoke the literal same methods, coordinates and glyph scale as WidgetArt.DrawTile.
   DrawThemeRing(g,new RectangleF(-36,-36,72,72),fraction,1,u,fg,color,c.Cached,false,0,0,c.Audio);
   DrawDeviceGlyph(g,c.Kind,null,PointF.Empty,.94f,1,u,fg,false);
   g.Restore(state);
  }
 }
 internal static class LuxuryMiniSkin {
  static Color C(int v){return Color.FromArgb(255,(v>>16)&255,(v>>8)&255,v&255);}
  internal static Color Background(int t){return t==13?StarSkin.Bg:C(t==10?0x16181b:0x10372e);}
  internal static Color Card(int t){return t==13?StarSkin.Card:C(t==10?0x24252a:0x174a3c);}
  internal static Color Ink(int t){return t==13?StarSkin.Pale:C(t==10?0xffe9bd:0xffefd1);}
  internal static Color Muted(int t){return t==13?StarSkin.Dim:C(t==10?0xb7a992:0xbfcbaf);}
  internal static Color Gold(int t){return t==13?StarSkin.Cyan:C(t==10?0xeac987:0xf0d394);}
  static GraphicsPath Round(RectangleF r,float d){var p=new GraphicsPath();d=Math.Min(d,Math.Min(r.Width,r.Height));p.AddArc(r.X,r.Y,d,d,180,90);p.AddArc(r.Right-d,r.Y,d,d,270,90);p.AddArc(r.Right-d,r.Bottom-d,d,d,0,90);p.AddArc(r.X,r.Bottom-d,d,d,90,90);p.CloseFigure();return p;}
  internal static Bitmap Backdrop(Size size,int t){
   var b=new Bitmap(size.Width,size.Height,PixelFormat.Format32bppPArgb);
   using(var g=Graphics.FromImage(b)){if(t==13){StarSkin.Frame(g,new Rectangle(Point.Empty,size),true);return b;}
    g.Clear(Background(t));g.SmoothingMode=SmoothingMode.AntiAlias;
    var r=new RectangleF(2.4f,2.4f,size.Width-4.8f,size.Height-4.8f);float radius=24*size.Width/342f;
    WidgetArt.MiniLuxuryShell(g,r,radius,t);
    using(var clip=Round(RectangleF.Inflate(r,-6,-6),radius*2-8)){
     var save=g.Save();g.SetClip(clip);
     if(t==10){
      // Embossed satin weave: pearl-black diagonal lattice under the same widget's soft satin ribbons.
      // 錦面保持原组件的光影，不绘菱格。
      using(var shade=new LinearGradientBrush(r,Color.FromArgb(24,0,0,0),Color.FromArgb(0,0,0,0),90))g.FillRectangle(shade,r);
     }else{
      // Very low-contrast engraved card fan and chip watermark, not foreground buttons.
      int w=size.Width,h=size.Height;
      CardFan(g,w*.77f,h*.46f,Math.Min(1.13f,w/342f),36);
      Chip(g,w*.18f,h*.72f,47*w/342f,28);
      CardFan(g,w*.22f,h*.15f,.58f*w/342f,22);
      Chip(g,w*.84f,h*.88f,29*w/342f,22);
     }
     g.Restore(save);
    }
   }return b;
  }
  static void CardFan(Graphics g,float x,float y,float scale,int alpha){
   var c=Color.FromArgb(alpha,240,222,154);for(int i=0;i<3;i++){
    var save=g.Save();g.TranslateTransform(x+(i-1)*17*scale,y);g.RotateTransform(-24+i*23);g.ScaleTransform(scale,scale);
    using(var p=new Pen(c,1.4f))using(var shape=Round(new RectangleF(-24,-36,48,72),8)){
     g.DrawPath(p,shape);g.DrawLine(p,-17,-26,15,-26);g.DrawLine(p,-17,26,15,26);
     using(var font=new Font("Georgia",20,FontStyle.Regular))using(var brush=new SolidBrush(c))g.DrawString(i==0?"♣":i==1?"♦":"♠",font,brush,-12,-12);
    }g.Restore(save);
   }
  }
  static void Chip(Graphics g,float x,float y,float radius,int alpha){
   using(var p=new Pen(Color.FromArgb(alpha,239,217,149),1.3f)){
    g.DrawEllipse(p,x-radius,y-radius,2*radius,2*radius);g.DrawEllipse(p,x-radius*.8f,y-radius*.8f,1.6f*radius,1.6f*radius);g.DrawEllipse(p,x-radius*.62f,y-radius*.62f,1.24f*radius,1.24f*radius);
    for(int i=0;i<10;i++){float a=(float)(i*Math.PI/5);g.DrawLine(p,x+(float)Math.Cos(a)*radius*.82f,y+(float)Math.Sin(a)*radius*.82f,x+(float)Math.Cos(a)*radius,y+(float)Math.Sin(a)*radius);}
   }
  }
  internal static void Frame(Graphics g,Rectangle r,int t){
   if(t==13){StarSkin.Rocket(g,r.Width-66,6,2);return;}float k=r.Width/380f;Mark(g,t,new PointF(333*k,29*k),11*k);
   using(var p=new Pen(Color.FromArgb(95,Gold(t)),.7f))g.DrawLine(p,27*k,49*k,r.Width-27*k,49*k);
  }
  internal static void Header(Graphics g,Rectangle rect,int t){
   if(t==13){StarSkin.Box(g,new Rectangle(1,1,rect.Width-2,rect.Height-2),StarSkin.Card,StarSkin.Border,3);StarSkin.Rocket(g,rect.Width-64,6,2);return;}var r=new RectangleF(1,1,rect.Width-2,rect.Height-2);using(var shape=Round(r,20))using(var b=new LinearGradientBrush(r,t==10?C(0x32343a):C(0x205e48),t==10?C(0x191b1f):C(0x123e33),70f)){
    g.FillPath(b,shape);var state=g.Save();g.SetClip(shape);
    // Deterministic material: satin micro-grain or quiet baize, never random frame noise.
    var rng=new Random(t*103);for(int i=0;i<r.Width*r.Height/6;i++){
     int x=rng.Next((int)r.Width),y=rng.Next((int)r.Height);using(var dot=new SolidBrush(Color.FromArgb(rng.Next(3,13),i%2==0?Color.White:Color.Black)))g.FillRectangle(dot,x,y,1,1);
    }
    if(t==10){}else{CardFan(g,r.Right-36,r.Bottom-26,.62f,27);Chip(g,r.Left+45,r.Bottom-4,23,24);}g.Restore(state);using(var pen=new Pen(Color.FromArgb(105,Gold(t)),1))g.DrawPath(pen,shape);
   }
  }
  static void Mark(Graphics g,int t,PointF c,float r){
   float x=c.X,y=c.Y;
   if(t==10){WidgetArt.MiniLuxuryGem(g,x,y,r*.90f,r*.64f);
   }else{
    using(var p=new GraphicsPath()){
     p.AddBezier(x,y-r,x-r*.48f,y-r*.12f,x-r*1.1f,y+r*.14f,x-r*.64f,y+r*.48f);
     p.AddBezier(x-r*.64f,y+r*.48f,x-r*.4f,y+r*.67f,x-r*.12f,y+r*.39f,x,y+r*.21f);
     p.AddBezier(x,y+r*.21f,x+r*.12f,y+r*.39f,x+r*.4f,y+r*.67f,x+r*.64f,y+r*.48f);
     p.AddBezier(x+r*.64f,y+r*.48f,x+r*1.1f,y+r*.14f,x+r*.48f,y-r*.12f,x,y-r);p.CloseFigure();
     using(var brush=new LinearGradientBrush(new RectangleF(x-r,y-r,2*r,2*r),C(0xffe6a7),C(0xb68a42),90))g.FillPath(brush,p);
    }
    using(var b=new SolidBrush(Gold(t)))g.FillPolygon(b,new[]{new PointF(x,y+r*.12f),new PointF(x-r*.24f,y+r*.82f),new PointF(x+r*.24f,y+r*.82f)});
   }
  }
  internal static void Ring(Graphics g,QuickDeviceContext c,PointF center,float r,int t){if(t==13){StarSkin.AssetFit(g,c.Kind=="keyboard"?"keyboard":c.Audio?"headset":"mouse",new Rectangle((int)(center.X-r),(int)(center.Y-r),(int)(r*2),(int)(r*2)));return;}WidgetArt.MiniLuxuryOriginalRing(g,c,center,r,t);}
 }
}

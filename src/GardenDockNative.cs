using System;using System.IO;using System.Drawing;using System.Drawing.Drawing2D;using System.Drawing.Imaging;using System.Linq;
namespace JiGe {
 internal static partial class GardenDockNative {
  static Bitmap head,paws,tileScratch;static string archive;
  internal static void Release(){if(head!=null)head.Dispose();if(paws!=null)paws.Dispose();if(tileScratch!=null)tileScratch.Dispose();head=paws=tileScratch=null;archive=null;}
  static void Assets(LocalTheme skin){
    if(archive==skin.GardenArchive&&head!=null&&paws!=null)return;Release();
    {
      var data=skin.GardenData;
      using(var ms=new MemoryStream(data["garden-peek-head.png"],false))using(var im=Image.FromStream(ms,true,true))head=new Bitmap(im);
      using(var ms=new MemoryStream(data["garden-peek-paws.png"],false))using(var im=Image.FromStream(ms,true,true))paws=new Bitmap(im);
    }archive=skin.GardenArchive;
  }
  // Prepare the exact approved art before starting the transition clock.
  internal static void PrepareTransition(WidgetUiPreferences ui){
    if(ui==null||ui.LocalSkin==null)return;
    GardenInteractionArt.Frame(ui.LocalSkin,default(GardenFrame));
    if(ui.EffectiveDockStyle==6||ui.EffectiveDockStyle==7)Assets(ui.LocalSkin);
  }
  internal static void Draw(Graphics g,SizeF size,float zoom,WidgetUiPreferences ui,DockSide side,float q,DockV2Device[] page,DockV2Device[] chosen,PointF[] offsets,SizeF openLogical,Image exact){
    if((ui.EffectiveDockStyle==6&&q>.46f)||(ui.EffectiveDockStyle==7&&q>.53f))Assets(ui.LocalSkin);var state=g.Save();g.ScaleTransform(zoom,zoom);
    g.SmoothingMode=SmoothingMode.AntiAlias;g.InterpolationMode=InterpolationMode.HighQualityBicubic;
    float art=1-DockV2.Smooth((q-.06f)/.65f),mat=DockV2.Smooth((q-.09f)/.59f)*(1-DockV2.Smooth((q-.54f)/.36f));
    var center=new PointF(size.Width/2,size.Height/2);
    var bounds=new RectangleF(.8f,.8f,Math.Max(1,size.Width-1.6f),Math.Max(1,size.Height-1.6f));
    if(mat>0)using(var path=DedicatedPanelArt.Round(bounds,DockV2.Mix(40,Math.Min(size.Width,size.Height)/2,q)))using(var b=new LinearGradientBrush(bounds,Color.FromArgb((int)(255*mat),225,245,255),Color.FromArgb((int)(255*mat),184,220,247),LinearGradientMode.Vertical))g.FillPath(b,path);
    var shell=art>.001f?GardenInteractionArt.Frame(ui.LocalSkin,default(GardenFrame)):null;if(shell==null)GardenRuntime.Release(); // Keep the two small approved surfaces across edge collapse; hide/theme change releases them.
    float fit=Math.Min(size.Width/Math.Max(1,openLogical.Width),size.Height/Math.Max(1,openLogical.Height));
    float w=openLogical.Width*fit,h=openLogical.Height*fit;
    if(shell!=null){var ss=g.Save();g.TranslateTransform(center.X-w/2,center.Y-h/2);GardenRuntime.DrawShell(g,shell,w,h,art);g.Restore(ss);}
    for(int i=0;i<page.Length&&i<offsets.Length;i++){
       var tile=page[i].SourceTile;if(tile==null)continue;
       float alpha=DockV2.ItemAlpha(0,false,q);if(alpha<=.001f)continue;
       var pt=DockV2.ItemCenter(0,i,page.Length,size,side,q,offsets[i],-1,0);
       float z=DockV2.Mix(1,.06f,q)*Math.Min(1,fit+.45f);
       float extent=32*z;pt.X=Math.Max(extent,Math.Min(size.Width-extent,pt.X));pt.Y=Math.Max(extent,Math.Min(size.Height-extent,pt.Y));
       if(tileScratch==null)tileScratch=new Bitmap(108,108,PixelFormat.Format32bppPArgb);var tmp=tileScratch;
       using(var draw=Graphics.FromImage(tmp)){
          draw.Clear(Color.Transparent);draw.SmoothingMode=SmoothingMode.AntiAlias;draw.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;draw.TranslateTransform(54,40);
          GardenRuntime.DrawContent(draw,tile,ui,openLogical.Width,true,true);
          var rect=new RectangleF(pt.X-54*z,pt.Y-40*z,108*z,108*z);
          DedicatedPanelArt.ImageAlpha(g,tmp,rect,new RectangleF(0,0,tmp.Width,tmp.Height),alpha);
       }
    }
    float grip=DockV2.Smooth((q-.53f)/.47f);
    if(ui.EffectiveDockStyle==6&&q>.46f)GardenGrip.Peek(g,size,side,head,q);
    else if(ui.EffectiveDockStyle==7&&grip>.001f)GardenGrip.DrawKitty(g,size,side,paws,7,grip);
    else if(ui.EffectiveDockStyle==8)GardenGrip.DrawRainbow(g,size,side,q);
    g.Restore(state);
  }
 }
 internal static class GardenGrip{
  static Color A(float alpha,int r,int g,int b){return Color.FromArgb((int)(255*DockV2.Clamp(alpha)),r,g,b);}
  internal static SizeF Closed(int style,DockSide side){
   var b=style==6?new SizeF(56,32):style==7?new SizeF(64,48):new SizeF(54,28);
   return DockV2.Across(side)?b:new SizeF(b.Height,b.Width);
  }
  // All artwork is in canonical bottom-edge coordinates, with Y<0 inside the screen.
  static void EdgeTransform(Graphics g,SizeF size,DockSide side){
   if(side==DockSide.Bottom)g.TranslateTransform(size.Width/2,size.Height);
   else if(side==DockSide.Top){g.TranslateTransform(size.Width/2,0);g.RotateTransform(180);}
   else if(side==DockSide.Left){g.TranslateTransform(0,size.Height/2);g.RotateTransform(90);}
   else {g.TranslateTransform(size.Width,size.Height/2);g.RotateTransform(-90);}
  }
  internal static void DrawKitty(Graphics g,SizeF size,DockSide side,Bitmap kitty,int style,float alpha){
   var state=g.Save();g.SetClip(new RectangleF(PointF.Empty,size));EdgeTransform(g,size,side);g.SmoothingMode=SmoothingMode.AntiAlias;g.InterpolationMode=InterpolationMode.HighQualityBicubic;
   float along=DockV2.Across(side)?size.Width:size.Height,deep=DockV2.Across(side)?size.Height:size.Width;
   float width=Math.Min(style==6?52:60,along-2),height=Math.Min(width*kitty.Height/kitty.Width,deep);
   if(style==7){
    // Rounded shoulders, tucked chin and two soft paws share the screen edge.
    var local=g.Save();
    g.ScaleTransform(width/60f,height/44f);
    using(var shoulder=new LinearGradientBrush(new RectangleF(-24,-11,48,13),A(alpha,255,249,247),A(alpha,235,218,219),90f))
      g.FillEllipse(shoulder,-24,-10,48,20);
    DedicatedPanelArt.ImageAlpha(g,kitty,new RectangleF(-30,-43,60,46),new RectangleF(0,0,kitty.Width,kitty.Height),alpha);
    foreach(float center in new[]{-16.4f,13.5f}){
     using(var paw=new LinearGradientBrush(new RectangleF(center-7,-9,14,11),A(alpha,255,254,252),A(alpha,239,225,227),88f))
      g.FillEllipse(paw,center-6.65f,-8.8f,13.3f,10.2f);
    }
    g.Restore(local);
   }else DedicatedPanelArt.ImageAlpha(g,kitty,new RectangleF(-width/2,-height,width,height),new RectangleF(0,0,kitty.Width,kitty.Height),alpha);
   g.Restore(state);
  }
  // The soft ivory/blue material and three lobes repeat the small approved
  // white cloud silhouette. Bottom is flat exactly at the physical edge.
  static void CloudCap(Graphics g,float x,float width,float height,float alpha){
   float a=x-width*.5f,b=x+width*.5f,h=height;
   using(var path=new GraphicsPath()){
    // Low, wide cloud silhouette, two main unequal broad lobes + one tiny
    // shoulder. Continuous curves, perfectly flat physical base, no outline.
    path.AddBezier(a,0,a-width*.025f,-h*.18f,a+width*.06f,-h*.45f,a+width*.22f,-h*.48f);
    path.AddBezier(a+width*.22f,-h*.48f,a+width*.27f,-h*.48f,a+width*.27f,-h*.95f,a+width*.46f,-h*.95f);
    path.AddBezier(a+width*.46f,-h*.95f,a+width*.63f,-h*.95f,a+width*.65f,-h*.62f,a+width*.70f,-h*.60f);
    path.AddBezier(a+width*.70f,-h*.60f,a+width*.89f,-h*.65f,b+width*.015f,-h*.34f,b,0);
    path.AddLine(b,0,a,0);path.CloseFigure();
    using(var brush=new LinearGradientBrush(new RectangleF(a,-h,width,h),A(alpha,255,254,252),A(alpha,235,242,250),LinearGradientMode.Vertical))g.FillPath(brush,path);
   }
  }
  static float Ease(float x){return DockV2.Smooth(x);}
  static void Star(Graphics g,float x,float y,float r,float a){
   if(r<.35f||a<=0)return;
   using(var b=new SolidBrush(A(a,255,253,223)))
    g.FillPolygon(b,new[]{new PointF(x,y-r),new PointF(x+.21f*r,y-.21f*r),new PointF(x+.81f*r,y),new PointF(x+.21f*r,y+.21f*r),new PointF(x,y+r),new PointF(x-.21f*r,y+.21f*r),new PointF(x-.81f*r,y),new PointF(x-.21f*r,y-.21f*r)});
  }
  internal static void Peek(Graphics g,SizeF size,DockSide side,Bitmap kitty,float q){
   if(q<=.46f)return;
   if(q>=.99999f){DrawKitty(g,size,side,kitty,6,1);return;}
   var state=g.Save();g.SetClip(new RectangleF(PointF.Empty,size));EdgeTransform(g,size,side);
   g.InterpolationMode=InterpolationMode.HighQualityBicubic;
   float rise=Ease((q-.46f)/.43f),settle=Ease((q-.875f)/.125f);
   float along=DockV2.Across(side)?size.Width:size.Height,deep=DockV2.Across(side)?size.Height:size.Width;
   float w=Math.Min(along-2,52+38*(1-settle)),h=Math.Min(deep,w*kitty.Height/kitty.Width);
   float lift=rise*(1-settle);
   g.TranslateTransform(-5*lift,h*(1-rise));
   g.RotateTransform((-10+13*Ease((q-.68f)/.19f))*(1-settle));
   DedicatedPanelArt.ImageAlpha(g,kitty,new RectangleF(-w/2,-h,w,h+3*lift),new RectangleF(0,0,kitty.Width,kitty.Height),Ease((q-.46f)/.17f));
   Star(g,w*.53f,-h*.85f,6*lift,lift);
   Star(g,w*.60f,-h*.63f,3*lift,lift);
   g.Restore(state);
  }
  internal static void DrawRainbow(Graphics g,SizeF size,DockSide side,float q){
   float alpha=Ease((q-.30f)/.31f);
   if(alpha<=.001f)return;
   float along=DockV2.Across(side)?size.Width:size.Height,deep=DockV2.Across(side)?size.Height:size.Width;
   float grow=Ease((1-q)/.57f);
   float dia=Math.Max(4,Math.Min(48+220*grow,Math.Min((along-2)/1.08f,(2*deep-2)/1.08f)));
   float band=dia*.079f,step=band*1.08f;
   var state=g.Save();g.SetClip(new RectangleF(PointF.Empty,size));EdgeTransform(g,size,side);g.SmoothingMode=SmoothingMode.AntiAlias;
   Color[] colors={A(alpha,230,90,151),A(alpha,248,147,132),A(alpha,250,202,100),A(alpha,110,192,161),A(alpha,112,180,230)};
   for(int j=0;j<colors.Length;j++){
    float d=dia-j*step*2,sweep=Ease((q-.34f-j*.036f)/.46f);
    if(sweep<=0)continue;
    using(var p=new Pen(colors[j],band)){
     p.StartCap=LineCap.Flat;p.EndCap=sweep>.999f?LineCap.Flat:LineCap.Round;
     try {g.DrawArc(p,-d/2,-d/2,d,d,180,180*sweep);}
     catch(OutOfMemoryException) {
      // GDI+ falsely rejects a nearly zero sweep with a rounded cap under a
      // rotated transform. Preserve the cap at the physical edge; never
      // swallow an allocation failure for a visible, non-degenerate arc.
      if(180*sweep>=.03f || d<=0)throw;
      using(var cap=new SolidBrush(colors[j]))g.FillEllipse(cap,-d/2-band/2,-band/2,band,band);
     }
    }
   }
   float t=Ease((q-.36f)/.58f);
   for(int k=0;k<4;k++){
    double theta=Math.PI*Math.Max(0,t-k*.055);
    float r=dia*(.476f-.058f*k);
    Star(g,-r*(float)Math.Cos(theta),-r*(float)Math.Sin(theta),band*(.87f-.16f*k),alpha*(1-Ease((q-.86f)/.08f)));
   }
   CloudCap(g,-dia*.38f,dia*.32f,dia*.115f,alpha);
   CloudCap(g,dia*.38f,dia*.32f,dia*.115f,alpha*Ease((q-.62f)/.21f));
   g.Restore(state);
  }
 }

}
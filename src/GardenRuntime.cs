using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.IO;
using System.Linq;
using System.Collections.Generic;
namespace JiGe {
 internal static class GardenRuntime {
 static Bitmap main;
 static string mainPath;
 internal static void Release(){if(main!=null){main.Dispose();main=null;}mainPath=null;}
 internal static Bitmap Main(LocalTheme skin) {
   if(main==null||!String.Equals(mainPath,skin.GardenArchive,StringComparison.Ordinal)){
      Release();{
        var assets=skin.GardenData;
        using(var stream=new MemoryStream(assets["garden-main.png"],false))
        using(var img=Image.FromStream(stream,true,true))main=new Bitmap(img);
      }mainPath=skin.GardenArchive;
   }return main;
 }
 internal static float GardenScale(float width,bool showPercent=true){return (width<=276?.71f+.219f*Clamp((width-210)/66f):.929f+.071f*Clamp((width-276)/72f));}
 static float LabelScale(float width,bool showPercent=true){return (width<=276?.75f+.15f*Clamp((width-210)/66f):.9f+.1f*Clamp((width-276)/72f));}
 static void Text(Graphics g,string content,RectangleF bounds,float size,Color color){
   using(var font=new Font("Segoe UI Semibold",size,FontStyle.Regular,GraphicsUnit.Pixel))
   using(var format=new StringFormat{Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center,Trimming=StringTrimming.EllipsisCharacter,FormatFlags=StringFormatFlags.NoWrap})
   using(var b=new SolidBrush(color))g.DrawString(content,font,b,bounds,format);
 }
 internal static void DrawContent(Graphics g,WidgetTile tile,WidgetUiPreferences ui,float width,bool labels,bool glyphs){
   var rd=tile.Reading; if(rd==null||tile.Device==null)return;
   bool audio=tile.Device.Kind=="audio", valid=WidgetDevice.HasReliableDisplayLevel(tile.Device,rd);
   bool reliable=valid&&!rd.Cached&&tile.Failures==0;
   var power=tile.PowerFrame.Initialized?tile.PowerFrame:WidgetPowerTrack.StaticFrame(rd,tile.Failures);
   bool plugged=reliable&&power.Plugged;
   int level=(int)Math.Round(Math.Max(0,Math.Min(1,tile.Fill))*100);
   bool warning=reliable&&ui.UseWarningColors&&!plugged&&level<=20;
   float z=GardenScale(width,ui.ShowPercent),fs=LabelScale(width,ui.ShowPercent);
   if(glyphs){
      var st=g.Save();g.ScaleTransform(z,z);
      if(!audio&&valid){if(reliable)Ring(g,1,level,warning);else using(var rail=new SolidBrush(Color.FromArgb(215,Color.White)))using(var gray=new SolidBrush(Color.FromArgb(153,148,175))){Arc(g,rail,2.5f,100);Arc(g,gray,4.3f,level);}if(plugged&&ui.ChargeEffect&&ui.Motion>0&&power.Animating)Charge(g,level,(float)WidgetChargeWave.Phase(power.PhaseSeconds),ui.Motion);}
      else {using(var pen=new Pen(Color.FromArgb(160,Color.White),2.5f))g.DrawEllipse(pen,-28,-28,56,56);}
      // Cached levels retain the same single ring geometry; the asterisk and muted arc distinguish stale data.
      g.ScaleTransform(fs/z,fs/z);
      WidgetArt.GardenGlyph(g,tile,ui,plum);
      if(plugged)using(var bolt=new SolidBrush(Color.FromArgb(145,39,94))){
        g.TranslateTransform(10,-15);g.ScaleTransform(.8f,.8f);
        g.FillPolygon(bolt,new[]{new PointF(1,-6),new PointF(-4,1),new PointF(-.5f,1),new PointF(-1,6),new PointF(4,-1),new PointF(.5f,-1)});
      }g.Restore(st);
   }
   if(labels&&ui.ShowPercent){
      string text=audio?"音频":valid?WidgetArt.DisplayLevel(tile):WidgetDevice.DisplayKind(tile.Device.Kind);
      Text(g,text,new RectangleF(-45,31*z,90,30*fs),valid?21*fs:17*fs,warning?low:plum);
   }
 }
 // Preserve Kitty and foreground scale. Collapse only the largely empty lower sky band.
 const float CompactTop=.57f, CompactBottom=.83f;
 internal static float SceneY(float logicalY,float width,float height){
   float nominal=width*2f/3f,trim=Math.Max(0,nominal-height);
   if(trim<.01f)return Clamp(logicalY/Math.Max(1,height));
   float a=CompactTop*nominal,b=CompactBottom*nominal-trim;
   if(logicalY<=a)return Clamp(logicalY/nominal);
   if(logicalY>=b)return Clamp((logicalY+trim)/nominal);
   return Clamp(CompactTop+(CompactBottom-CompactTop)*(logicalY-a)/Math.Max(1,b-a));
 }
 internal static void DrawShell(Graphics g,Image art,float w,float h,float alpha){
   float nominal=w*2f/3f, trim=Math.Max(0,nominal-h);
   if(trim<.01f&&alpha>=.999f){g.DrawImage(art,new RectangleF(0,0,w,h));return;}
   using(var attrs=new ImageAttributes()){
    var matrix=new ColorMatrix();matrix.Matrix33=Math.Max(0,Math.Min(1,alpha));attrs.SetColorMatrix(matrix);attrs.SetWrapMode(WrapMode.TileFlipXY);
    int dw=Math.Max(1,(int)Math.Ceiling(w)),dh=Math.Max(1,(int)Math.Ceiling(h));
    if(trim<.01f){g.DrawImage(art,new Rectangle(0,0,dw,dh),0,0,art.Width,art.Height,GraphicsUnit.Pixel,attrs);return;}
    int s1=(int)Math.Round(art.Height*CompactTop),s2=(int)Math.Round(art.Height*CompactBottom);
    int d1=Math.Min(dh-2,Math.Max(1,(int)Math.Round(nominal*CompactTop)));
    int d2=Math.Max(d1+1,Math.Min(dh-1,(int)Math.Round(nominal*CompactBottom-trim)));
    g.DrawImage(art,new Rectangle(0,0,dw,d1),0,0,art.Width,s1,GraphicsUnit.Pixel,attrs);
    g.DrawImage(art,new Rectangle(0,d1,dw,d2-d1),0,s1,art.Width,s2-s1,GraphicsUnit.Pixel,attrs);
    g.DrawImage(art,new Rectangle(0,d2,dw,dh-d2),0,s2,art.Width,art.Height-s2,GraphicsUnit.Pixel,attrs);
   }
 }
 internal static Bitmap Render(float w,float h,float scale,int opacity,WidgetTile[] tiles,WidgetUiPreferences ui,bool shell,bool labels,bool glyphs,int page,int pages,string feedback,GardenFrame gardenFrame=default(GardenFrame)){
   var bmp=new Bitmap(Math.Max(1,(int)Math.Ceiling(w*scale)),Math.Max(1,(int)Math.Ceiling(h*scale)),PixelFormat.Format32bppPArgb);
   using(var g=Graphics.FromImage(bmp)){
      g.SmoothingMode=SmoothingMode.AntiAlias;g.InterpolationMode=InterpolationMode.HighQualityBicubic;g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;g.ScaleTransform(scale,scale);
      if(shell){
         var art=GardenInteractionArt.Frame(ui.LocalSkin,gardenFrame);
         DrawShell(g,art,w,h,opacity/100f);
      }
      foreach(var t in tiles){
        if(t.Alpha<=.0001f)continue;
        var st=g.Save();g.TranslateTransform(t.X,t.Y+60);g.ScaleTransform(t.Size,t.Size);
        if(t.Alpha>=.9999f)DrawContent(g,t,ui,w,labels,glyphs);
        else using(var content=new Bitmap(108,108,PixelFormat.Format32bppPArgb))using(var cg=Graphics.FromImage(content))using(var attrs=new ImageAttributes()){
          cg.SmoothingMode=SmoothingMode.AntiAlias;cg.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;cg.TranslateTransform(54,40);DrawContent(cg,t,ui,w,labels,glyphs);
          var matrix=new ColorMatrix();matrix.Matrix33=Math.Max(0,Math.Min(1,t.Alpha));attrs.SetColorMatrix(matrix);
          g.DrawImage(content,new Rectangle(-54,-40,108,108),0,0,108,108,GraphicsUnit.Pixel,attrs);
        }g.Restore(st);
      }
      if(shell&&pages>1)for(int i=0;i<pages;i++)using(var b=new SolidBrush(Color.FromArgb(i==page?230:100,plum)))g.FillEllipse(b,w/2-(pages-1)*4.5f+9*i-2,h-23,4,4);
      if(shell&&!String.IsNullOrEmpty(feedback))Text(g,feedback,new RectangleF(12,h-28,w-24,20),12,plum);
   }return bmp;
 }
 static readonly Color plum=Color.FromArgb(85,40,73);
 static readonly Color pink=Color.FromArgb(242,83,144);
 static readonly Color low=Color.FromArgb(201,55,70);
 static GraphicsPath Round(float x,float y,float w,float h,float r){
  var p=new GraphicsPath();float d=r*2;
  p.AddArc(x,y,d,d,180,90);p.AddArc(x+w-d,y,d,d,270,90);p.AddArc(x+w-d,y+h-d,d,d,0,90);p.AddArc(x,y+h-d,d,d,90,90);p.CloseFigure();return p;
 }
 static void SampleSymbol(Graphics g,int k){
  using(var p=new Pen(plum,2.25f))using(var b=new SolidBrush(plum)){
   p.StartCap=p.EndCap=LineCap.Round;p.LineJoin=LineJoin.Round;
   if(k==3){
    using(var pad=new GraphicsPath()){
     pad.AddBezier(-14,6,-12,-14,-10,-7,0,-7);
     pad.AddBezier(0,-7,10,-7,12,-14,14,6);
     pad.AddBezier(14,6,14,12,10,10,6,5);
     pad.AddLine(6,5,-6,5);pad.AddBezier(-6,5,-10,10,-14,12,-14,6);g.DrawPath(p,pad);
    }
    g.DrawLine(p,-8,-1,-4,-1);g.DrawLine(p,-6,-3,-6,1);g.FillEllipse(b,4,-1,2.6f,2.6f);g.FillEllipse(b,7,-4,2.6f,2.6f);
   }else if(k==0){
    using(var m=Round(-8,-12,16,24,8))g.DrawPath(p,m);
    g.DrawLine(p,0,-7,0,-3);
   }else if(k==1){
    using(var h=Round(-13,-8,26,16,3))g.DrawPath(p,h);
    for(int i=0;i<5;i++)g.FillEllipse(b,-10+i*4.5f,-4,2,2);
    g.DrawLine(p,-6,3,6,3);
   }else{
    g.DrawArc(p,-11,-11,22,22,180,180);g.DrawLine(p,-11,0,-11,4);g.DrawLine(p,11,0,11,4);
    foreach(int x in new[]{-12,6})using(var c=Round(x,-1,6,11,2.7f))g.FillPath(b,c);
   }
  }
 }
 static Color C(int hex){return Color.FromArgb(255,(hex>>16)&255,(hex>>8)&255,hex&255);}
 static void Arc(Graphics g,Brush brush,float width,int level,float radius=28){
  if(level<=0)return;
  using(var pen=new Pen(brush,width)){
   pen.StartCap=pen.EndCap=LineCap.Round;
   if(level>=100)g.DrawEllipse(pen,-radius,-radius,radius*2,radius*2);
   else g.DrawArc(pen,-radius,-radius,radius*2,radius*2,-90,level*3.6f);
  }
 }
 static void Dot(Graphics g,float x,float y,float r,Color c){
  using(var brush=new SolidBrush(c))g.FillEllipse(brush,x-r,y-r,2*r,2*r);
 }
 static void Ring(Graphics g,int style,int v,bool warning){
  float width=new[]{5.8f,4.3f,5.2f,5.6f}[style];
  Color light=warning?C(0xff9075):C(0xff9fc5),deep=warning?C(0xe33849):C(0xe83a82);
  using(var white=new SolidBrush(Color.FromArgb(215,255,255,255)))
  using(var fill=new LinearGradientBrush(new PointF(-19,-25),new PointF(20,26),light,deep)){
   if(style==3&&!warning){
    fill.InterpolationColors=new ColorBlend(5){Positions=new float[]{0,.25f,.5f,.72f,1},Colors=new[]{C(0x9287ec),C(0x43c6d2),C(0xffcf63),C(0xff8e81),C(0xf15498)}};
   }
   Arc(g,white,style==0?7.2f:style==1?2.5f:style==3?7.1f:4,100);
   Arc(g,fill,width,v);
   if(style==0){
    using(var gleam=new SolidBrush(Color.FromArgb(116,255,255,255)))Arc(g,gleam,1.2f,v,29.25f);
   }
   if(v<=0||v>=100)return;
   double t=(3.6*v-90)*Math.PI/180;
   float x=(float)Math.Cos(t)*28,y=(float)Math.Sin(t)*28;
   var save=g.Save();g.TranslateTransform(x,y);
   if(style==0){
    Dot(g,0,0,4.2f,Color.White);Dot(g,0,0,3.3f,deep);Dot(g,-.8f,-.9f,1.35f,Color.White);
   }else if(style==1){
    for(int k=0;k<5;k++){
     double a=k*Math.PI*.4-Math.PI/2;
     float dx=(float)Math.Cos(a)*3.35f,dy=(float)Math.Sin(a)*3.35f;
     Dot(g,dx,dy+.5f,2.95f,Color.FromArgb(40,94,59,98));Dot(g,dx,dy,2.8f,Color.White);
    }
    Dot(g,0,0,2.6f,C(0xffb632));Dot(g,-.6f,-.65f,1,C(0xffea8f));
   }else if(style==2){
    using(var h=new GraphicsPath())using(var pen=new Pen(Color.White,1.35f)){pen.LineJoin=LineJoin.Round;
     h.AddBezier(0,5.5f,-12,-2,-4,-9,0,-4);h.AddBezier(0,-4,4,-9,12,-2,0,5.5f);h.CloseFigure();
     using(var b=new SolidBrush(deep))g.FillPath(b,h);g.DrawPath(pen,h);Dot(g,-2.9f,-2.8f,1,Color.FromArgb(210,255,255,255));
    }
   }else{
    using(var path=new GraphicsPath())using(var pen=new Pen(Color.White,1.4f)){
     path.AddBezier(0,-6,1.4f,-1.5f,1.5f,-1.4f,6,0);path.AddBezier(6,0,1.5f,1.4f,1.4f,1.5f,0,6);
     path.AddBezier(0,6,-1.4f,1.5f,-1.5f,1.4f,-6,0);path.AddBezier(-6,0,-1.5f,-1.4f,-1.4f,-1.5f,0,-6);
     using(var b=new SolidBrush(warning?deep:C(0xffba36)))g.FillPath(b,path);g.DrawPath(pen,path);
    }
   }
   g.Restore(save);
  }
 }

 static float Sin(double k){return (float)Math.Sin(k);}
 static float Wave(float t){return .5f-.5f*(float)Math.Cos(t*2*Math.PI);}
 static float Clamp(float t){return Math.Max(0,Math.Min(1,t));}
 static float Ease(float t){t=Clamp(t);return t*t*(3-2*t);}
 static PointF At(float t,int v){double a=(-90+3.6*v*t)*Math.PI/180;return new PointF(28*(float)Math.Cos(a),28*Sin(a));}
 static void Daisy(Graphics g,PointF pos,float scale,float angle,bool peach){
  if(scale<.16f)return;
  var state=g.Save();g.TranslateTransform(pos.X,pos.Y);g.RotateTransform(angle);g.ScaleTransform(scale,scale);
  for(int k=0;k<5;k++){
   g.RotateTransform(72);
   Dot(g,0,-3.35f,2.85f,peach?C(0xffc3d8):Color.White);
  }
  Dot(g,0,0,2.6f,C(0xffb632));Dot(g,-.6f,-.65f,1,C(0xffef9c));
  g.Restore(state);
 }
 static void Petal(Graphics g, float x,float y,float size,float angle,Color c){
  if(size<.06f)return;
  var save=g.Save();g.TranslateTransform(x,y);g.RotateTransform(angle);g.ScaleTransform(size,size);
  using(var b=new SolidBrush(c))using(var path=new GraphicsPath()){
   path.AddBezier(0,3,-7,-4,-1,-5,0,-3);path.AddBezier(0,-3,1,-5,7,-4,0,3);
   g.FillPath(b,path);
  }g.Restore(save);
 }
 static void Spark(Graphics g,float x,float y,float z,Color c){
  if(z<.03)return;
  var st=g.Save();g.TranslateTransform(x,y);g.ScaleTransform(z,z);
  using(var b=new SolidBrush(c))g.FillPolygon(b,new PointF[]{new PointF(0,-4),new PointF(1,-1),new PointF(3,0),new PointF(1,1),new PointF(0,4),new PointF(-1,1),new PointF(-3,0),new PointF(-1,-1)});
  g.Restore(st);
 }

 static void Charge(Graphics g,int v,float t,int strength){
  if(v<=0||v>=100||strength==0)return;
  var end=At(1,v);
  if(strength==1){
   float light=Wave(t);
   Daisy(g,end,1+.19f*light,7*light,false);
   Spark(g,end.X+8,end.Y-5,.72f*Wave(Clamp((t-.24f)/.56f)),Color.White);
   return;
  }
  bool lively=strength==3;
  int count=Math.Max(1,Math.Min(lively?7:6,(int)Math.Round(v/(lively?10f:13f))));
  for(int i=0;i<count;i++){
   float f=Clamp((t-.035f-i*.512f/count)/.38f);
   float h=Ease(f/.38f)*(1-Ease((f-.54f)/.46f));
   PointF pt=At((.32f+i)*.96f/count,v);
   Petal(g,pt.X,pt.Y,h*.85f,40+i*58,C(0x58b884));
   Daisy(g,pt,(lively?.88f:.75f)*h,42*f,i%2==0);
  }
  float bloom=Wave(Clamp((t-.59f)/.36f));
  Daisy(g,end,1+(lively?.38f:.27f)*bloom,12*bloom,false);
  float dir=(float)((3.6*v-90)*Math.PI/180)+3.14159f;
  for(int i=0;i<count;i++){
   float f=Clamp((t-.60f-i*.025f)/.32f);
   float r=7+f*7,theta=dir+(i-1)*1.14f;
   Spark(g,end.X+r*(float)Math.Cos(theta),end.Y+r*Sin(theta),Wave(f)*(i==1?.8f:.6f),i==1?Color.White:C(0xffce38));
  }
  if(lively)for(int i=0;i<4;i++){
   float f=Clamp((t-.57f-i*.022f)/.36f);
   float theta=dir+(i<2?-1:1)*(1.04f+.24f*(i%2)+.46f*f);
   float r=5+Ease(f)*(12+3*(i%2));
   Petal(g,end.X+r*(float)Math.Cos(theta),end.Y+r*Sin(theta)-3*f,Wave(f)*.96f,110*i+180*f,i%2==0?C(0xff87b3):Color.White);
  }
 }

 }
 internal static partial class WidgetArt {
  internal static void GardenGlyph(Graphics g,WidgetTile tile,WidgetUiPreferences ui,Color ink){
     DrawDeviceGlyph(g,tile.Device.Kind,null,PointF.Empty,ui.IconStyle==0?1.25f:1.14f,1,ui,ui.IconStyle==0?Color.White:ink,false);
  }
 }
}